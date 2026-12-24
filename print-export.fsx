// Prints a human readable interpretation of each line of a Lean 4 NDJSON export.
//
// Usage: dotnet fsi print-export.fsx <file.ndjson>
//
// Expressions are exported bottom-up, so most lines describe a fragment whose variables
// are bound by a later line. Such variables are shown as #0, #1, ... where #0 refers to the
// innermost binder enclosing the fragment. All arguments are shown, including implicit ones.

open System
open System.Collections.Generic
open System.IO
open System.Text
open System.Text.Json

type Level =
    | Zero
    | Succ of Level
    | Max of Level * Level
    | IMax of Level * Level
    | Param of string

type ExprKind =
    | BVar of int
    | Sort of Level
    | Const of string * Level list
    | App of Expr * Expr
    | Lam of Binder * Expr
    | Pi of Binder * Expr
    | Let of string * Expr * Expr * Expr
    | Proj of string * int * Expr
    | NatLit of string
    | StrLit of string
    | MData of (string * string) list * Expr

and Binder = { Name: string; Type: Expr; Info: string }

/// Loose holds the de Bruijn indices that are not bound within the expression.
and Expr = { Kind: ExprKind; Loose: Set<int> }

let mkExpr kind =
    let underBinder e = e.Loose |> Set.remove 0 |> Set.map (fun i -> i - 1)

    let loose =
        match kind with
        | BVar i -> Set.singleton i
        | Sort _ | Const _ | NatLit _ | StrLit _ -> Set.empty
        | App (f, a) -> Set.union f.Loose a.Loose
        | Lam (b, body) | Pi (b, body) -> Set.union b.Type.Loose (underBinder body)
        | Let (_, ty, value, body) -> Set.unionMany [ ty.Loose; value.Loose; underBinder body ]
        | Proj (_, _, e) | MData (_, e) -> e.Loose

    { Kind = kind; Loose = loose }

// ---- Rendering ----

/// Shared subexpressions can expand to enormous text, so rendering stops after this many nodes.
let maxNodes = 2000

let rec levelText level =
    let rec peel n = function
        | Succ l -> peel (n + 1) l
        | l -> n, l

    match peel 0 level with
    | n, Zero -> string n
    | 0, Param p -> p
    | 0, Max (a, b) -> sprintf "max %s %s" (levelAtom a) (levelAtom b)
    | 0, IMax (a, b) -> sprintf "imax %s %s" (levelAtom a) (levelAtom b)
    | n, l -> sprintf "%s+%d" (levelAtom l) n

and levelAtom level =
    let text = levelText level
    if text.IndexOfAny [| ' '; '+' |] >= 0 then "(" + text + ")" else text

let universes names =
    if List.isEmpty names then "" else ".{" + String.concat ", " names + "}"

let quote (s: string) =
    JsonSerializer.Serialize(s, JsonSerializerOptions(Encoder = Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping))

let binderText name ty info =
    let left, right =
        match info with
        | "implicit" -> "{", "}"
        | "strictImplicit" -> "⦃", "⦄"
        | "instImplicit" -> "[", "]"
        | _ -> "(", ")"

    sprintf "%s%s : %s%s" left name ty right

let exprText expr =
    let budget = ref maxNodes

    let rec fresh ctx name =
        if List.contains name ctx then fresh ctx (name + "'") else name

    // prec: 0 = anything goes, 1 = left of an arrow, 2 = function or argument position
    let rec go ctx prec e =
        if budget.Value <= 0 then
            "…"
        else
            budget.Value <- budget.Value - 1
            let paren limit text = if prec > limit then "(" + text + ")" else text

            match e.Kind with
            | BVar i ->
                match List.tryItem i ctx with
                | Some name -> name
                | None -> sprintf "#%d" (i - List.length ctx)
            | Sort Zero -> "Prop"
            | Sort (Succ Zero) -> "Type"
            | Sort (Succ l) -> paren 1 ("Type " + levelAtom l)
            | Sort l -> paren 1 ("Sort " + levelAtom l)
            | Const (name, us) -> name + universes (List.map levelText us)
            | App _ ->
                let rec spine args e =
                    match e.Kind with
                    | App (f, a) -> spine (a :: args) f
                    | _ -> e :: args

                spine [] e |> List.map (go ctx 2) |> String.concat " " |> paren 1
            | Lam _ ->
                let rec telescope ctx binders e =
                    match e.Kind with
                    | Lam (b, body) when budget.Value > 0 ->
                        let name = fresh ctx b.Name
                        telescope (name :: ctx) (binderText name (go ctx 0 b.Type) b.Info :: binders) body
                    | _ -> sprintf "fun %s => %s" (binders |> List.rev |> String.concat " ") (go ctx 0 e)

                paren 0 (telescope ctx [] e)
            | Pi (b, body) when isArrow b body ->
                let domain = go ctx 1 b.Type
                paren 0 (sprintf "%s → %s" domain (go ("_" :: ctx) 0 body))
            | Pi _ ->
                let rec telescope ctx binders e =
                    match e.Kind with
                    | Pi (b, body) when budget.Value > 0 && not (isArrow b body) ->
                        let name = fresh ctx b.Name
                        telescope (name :: ctx) (binderText name (go ctx 0 b.Type) b.Info :: binders) body
                    | _ -> sprintf "∀ %s, %s" (binders |> List.rev |> String.concat " ") (go ctx 0 e)

                paren 0 (telescope ctx [] e)
            | Let (name, ty, value, body) ->
                let name = fresh ctx name
                let ty = go ctx 0 ty
                let value = go ctx 0 value
                paren 0 (sprintf "let %s : %s := %s; %s" name ty value (go (name :: ctx) 0 body))
            | Proj (_, idx, e) -> sprintf "%s.%d" (go ctx 2 e) (idx + 1)
            | NatLit n -> n
            | StrLit s -> quote s
            | MData (_, e) -> go ctx prec e

    and isArrow b body =
        b.Info = "default" && not (body.Loose.Contains 0)

    go [] 0 expr

// ---- Reading ----

let (|Has|_|) (key: string) (json: JsonElement) =
    if json.ValueKind <> JsonValueKind.Object then
        None
    else
        match json.TryGetProperty key with
        | true, value -> Some value
        | _ -> None

let field (key: string) (json: JsonElement) = json.GetProperty key
let int key json = (field key json).GetInt32()
let str key json = (field key json).GetString()
let flag key json = (field key json).GetBoolean()
let items (json: JsonElement) = json.EnumerateArray() |> List.ofSeq

let names = Dictionary<int, string>()
let levels = Dictionary<int, Level>()
let exprs = Dictionary<int, Expr>()
names[0] <- "[anonymous]"
levels[0] <- Zero

let lookup kind (table: Dictionary<int, 'T>) index =
    match table.TryGetValue index with
    | true, value -> value
    | _ -> failwithf "%s %d is used before it is defined" kind index

let nameRef (json: JsonElement) = lookup "name" names (json.GetInt32())
let levelRef (json: JsonElement) = lookup "level" levels (json.GetInt32())
let exprRef (json: JsonElement) = lookup "expr" exprs (json.GetInt32())
let nameAt key json = nameRef (field key json)
let exprAt key json = exprRef (field key json)
let namesAt key json = field key json |> items |> List.map nameRef

let readName json =
    let append (json: JsonElement) part =
        match int "pre" json with
        | 0 -> part
        | pre -> lookup "name" names pre + "." + part

    match json with
    | Has "str" s ->
        let part = str "str" s
        append s (if part |> Seq.exists (fun c -> c = '.' || Char.IsWhiteSpace c) then "«" + part + "»" else part)
    | Has "num" n -> append n ((field "i" n).GetRawText())
    | _ -> failwith "unknown kind of name"

let readLevel json =
    let pair json =
        match items json with
        | [ a; b ] -> levelRef a, levelRef b
        | _ -> failwith "expected exactly two levels"

    match json with
    | Has "succ" l -> "successor", Succ (levelRef l)
    | Has "max" ls -> "maximum", Max (pair ls)
    | Has "imax" ls -> "impredicative maximum", IMax (pair ls)
    | Has "param" n -> "parameter", Param (nameRef n)
    | _ -> failwith "unknown kind of level"

let readExpr json =
    let binder b =
        { Name = nameAt "name" b; Type = exprAt "type" b; Info = str "binderInfo" b }

    let description, kind =
        match json with
        | Has "bvar" i -> "bound variable", BVar (i.GetInt32())
        | Has "sort" l -> "sort", Sort (levelRef l)
        | Has "const" c -> "constant", Const (nameAt "name" c, field "us" c |> items |> List.map levelRef)
        | Has "app" a -> "application", App (exprAt "fn" a, exprAt "arg" a)
        | Has "lam" l -> "function", Lam (binder l, exprAt "body" l)
        | Has "forallE" p -> "function type", Pi (binder p, exprAt "body" p)
        | Has "letE" l -> "let", Let (nameAt "name" l, exprAt "type" l, exprAt "value" l, exprAt "body" l)
        | Has "proj" p -> "field of " + nameAt "typeName" p, Proj (nameAt "typeName" p, int "idx" p, exprAt "struct" p)
        | Has "natVal" n -> "number", NatLit (n.GetString())
        | Has "strVal" s -> "string", StrLit (s.GetString())
        | Has "mdata" m ->
            let data = [ for p in (field "data" m).EnumerateObject() -> p.Name, p.Value.ToString() ]
            let shown = data |> List.map (fun (k, v) -> k + "=" + v) |> String.concat ", "
            sprintf "annotated {%s}" shown, MData (data, exprAt "expr" m)
        | _ -> failwith "unknown kind of expression"

    description, mkExpr kind

let signature json =
    nameAt "name" json + universes (namesAt "levelParams" json) + " : " + exprText (exprAt "type" json)

let withValue json = [ signature json; "  := " + exprText (exprAt "value" json) ]
let unsafePrefix json = if flag "isUnsafe" json then "unsafe " else ""

let describeInductive json =
    [ for t in field "types" json |> items do
          let traits =
              [ sprintf "%d parameters" (int "numParams" t)
                sprintf "%d indices" (int "numIndices" t)
                if int "numNested" t > 0 then sprintf "%d nested" (int "numNested" t)
                if flag "isRec" t then "recursive"
                if flag "isReflexive" t then "reflexive" ]

          unsafePrefix t + signature t
          "  (" + String.concat ", " traits + ")"

      for c in field "ctors" json |> items do
          sprintf "constructor %s  (%d fields)" (signature c) (int "numFields" c)

      for r in field "recs" json |> items do
          "recursor " + signature r
          if flag "k" r then "  (supports K-like reduction)"

          for rule in field "rules" r |> items do
              sprintf "  on %s: %s" (nameAt "ctor" rule) (exprText (exprAt "rhs" rule)) ]

/// Returns a label for the line and one or more lines of text.
let interpret (json: JsonElement) =
    match json with
    | Has "meta" m ->
        let exporter, lean = field "exporter" m, field "lean" m

        "metadata",
        [ sprintf "exported by %s %s from Lean %s (commit %s), format %s"
              (str "name" exporter) (str "version" exporter)
              (str "version" lean) (str "githash" lean)
              (field "format" m |> str "version") ]
    | Has "in" i ->
        let name = readName json
        names[i.GetInt32()] <- name
        sprintf "name %d" (i.GetInt32()), [ name ]
    | Has "il" i ->
        let description, level = readLevel json
        levels[i.GetInt32()] <- level
        sprintf "level %d" (i.GetInt32()), [ sprintf "%s: %s" description (levelText level) ]
    | Has "ie" i ->
        let description, expr = readExpr json
        exprs[i.GetInt32()] <- expr
        sprintf "expr %d" (i.GetInt32()), [ sprintf "%s: %s" description (exprText expr) ]
    | Has "axiom" a -> "axiom", [ unsafePrefix a + signature a ]
    | Has "thm" t -> "theorem", withValue t
    | Has "opaque" o -> "opaque", (match withValue o with s :: rest -> (unsafePrefix o + s) :: rest | [] -> [])
    | Has "quot" q -> "quotient", [ sprintf "(%s) %s" (str "kind" q) (signature q) ]
    | Has "def" d ->
        let hints =
            match field "hints" d with
            | Has "regular" height -> sprintf "regular, height %s" (height.GetRawText())
            | h -> h.GetString()

        "definition", withValue d @ [ sprintf "  (%s, reducibility: %s)" (str "safety" d) hints ]
    | Has "inductive" i -> "inductive", describeInductive i
    | _ -> failwith "unknown kind of line"

// ---- Main ----

let run path =
    let mutable lineNumber = 0

    try
        for line in File.ReadLines path do
            lineNumber <- lineNumber + 1

            if not (String.IsNullOrWhiteSpace line) then
                use document = JsonDocument.Parse line
                let label, text = interpret document.RootElement

                text
                |> List.iteri (fun i part ->
                    if i = 0 then
                        printfn "%5d  %-10s  %s" lineNumber label part
                    else
                        printfn "%19s%s" "" part)

        0
    with e ->
        eprintfn "%s, line %d: %s" path lineNumber e.Message
        1

Console.OutputEncoding <- UTF8Encoding false

match fsi.CommandLineArgs with
| [| _; path |] when File.Exists path -> exit (run path)
| [| _; path |] ->
    eprintfn "File not found: %s" path
    exit 1
| _ ->
    eprintfn "Usage: dotnet fsi print-export.fsx <file.ndjson>"
    exit 1
