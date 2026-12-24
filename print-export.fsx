// Prints a human readable interpretation of each line of a Lean 4 NDJSON export.
//
// Usage: dotnet fsi print-export.fsx <file.ndjson> [--html <output.html>]
//
// With --html the same text is written as a web page, where hovering over any part of it
// shows the JSON it comes from.
//
// Expressions are exported bottom-up, so most lines describe a fragment whose variables
// are bound by a later line. Such variables are shown as #0, #1, ... where #0 refers to the
// innermost binder enclosing the fragment. All arguments are shown, including implicit ones.

open System
open System.Collections.Generic
open System.IO
open System.Net
open System.Text
open System.Text.Json

/// A value together with the index it was referenced by.
type Ref<'T> = { Index: int; Value: 'T }

type Level =
    | Zero
    | Succ of Ref<Level>
    | Max of Ref<Level> * Ref<Level>
    | IMax of Ref<Level> * Ref<Level>
    | Param of Ref<string>

type ExprKind =
    | BVar of int
    | Sort of Ref<Level>
    | Const of Ref<string> * Ref<Level> list
    | App of Ref<Expr> * Ref<Expr>
    | Lam of Binder * Ref<Expr>
    | Pi of Binder * Ref<Expr>
    | Let of Ref<string> * Ref<Expr> * Ref<Expr> * Ref<Expr>
    | Proj of Ref<string> * int * Ref<Expr>
    | NatLit of string
    | StrLit of string
    | MData of Ref<Expr>

and Binder = { Name: Ref<string>; Type: Ref<Expr>; Info: string }

/// Loose holds the de Bruijn indices that are not bound within the expression.
and Expr = { Kind: ExprKind; Loose: Set<int> }

let mkExpr kind =
    let underBinder e = e.Loose |> Set.remove 0 |> Set.map (fun i -> i - 1)

    let loose =
        match kind with
        | BVar i -> Set.singleton i
        | Sort _ | Const _ | NatLit _ | StrLit _ -> Set.empty
        | App (f, a) -> Set.union f.Value.Loose a.Value.Loose
        | Lam (b, body) | Pi (b, body) -> Set.union b.Type.Value.Loose (underBinder body.Value)
        | Let (_, ty, value, body) ->
            Set.unionMany [ ty.Value.Loose; value.Value.Loose; underBinder body.Value ]
        | Proj (_, _, e) | MData e -> e.Value.Loose

    { Kind = kind; Loose = loose }

// ---- Text with origins ----

type Text =
    | Str of string
    | Cat of Text list
    /// Text that comes from the described part of the JSON.
    | From of origin: string * Text

let source path (json: string) text = From(sprintf "%s: %s" path json, text)
let reference path kind ref text = From(sprintf "%s: %d → %s %d" path ref.Index kind ref.Index, text)
let nameText path (name: Ref<string>) = reference path "name" name (Str name.Value)

let join separator texts =
    texts
    |> List.mapi (fun i text -> if i = 0 then [ text ] else [ Str separator; text ])
    |> List.concat
    |> Cat

let plain text =
    let builder = StringBuilder()

    let rec go = function
        | Str s -> builder.Append s |> ignore
        | Cat parts -> List.iter go parts
        | From (_, inner) -> go inner

    go text
    builder.ToString()

let html text =
    let builder = StringBuilder()

    let rec go = function
        | Str s -> builder.Append(WebUtility.HtmlEncode s) |> ignore
        | Cat parts -> List.iter go parts
        | From (origin, inner) ->
            builder.Append("<span data-from=\"").Append(WebUtility.HtmlEncode origin).Append("\">") |> ignore
            go inner
            builder.Append "</span>" |> ignore

    go text
    builder.ToString()

// ---- Rendering ----

/// Shared subexpressions can expand to enormous text, so rendering stops after this many nodes.
let maxNodes = 2000

let rec levelText level =
    // Collects the references passed through, innermost first.
    let rec peel refs = function
        | Succ l -> peel (l :: refs) l.Value
        | l -> refs, l

    let refs, core = peel [] level
    let throughSuccs text = List.fold (fun text ref -> reference "succ" "level" ref text) text refs

    match core with
    | Zero -> throughSuccs (Str(string (List.length refs)))
    | _ when not (List.isEmpty refs) ->
        Cat [ throughSuccs (levelAtom core); Str(sprintf "+%d" (List.length refs)) ]
    | Max (a, b) -> levelPair "max" a b
    | IMax (a, b) -> levelPair "imax" a b
    | Param p -> nameText "param" p
    | Succ _ -> failwith "unreachable"

and levelPair key a b =
    Cat [ Str(key + " ")
          reference (key + "[0]") "level" a (levelAtom a.Value)
          Str " "
          reference (key + "[1]") "level" b (levelAtom b.Value) ]

and levelAtom level =
    let text = levelText level
    if (plain text).IndexOfAny [| ' '; '+' |] >= 0 then Cat [ Str "("; text; Str ")" ] else text

let universes texts =
    if List.isEmpty texts then Str "" else Cat [ Str ".{"; join ", " texts; Str "}" ]

let quote (s: string) =
    JsonSerializer.Serialize(s, JsonSerializerOptions(Encoder = Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping))

let binderText path (binder: Binder) name ty =
    let left, right =
        match binder.Info with
        | "implicit" -> "{", "}"
        | "strictImplicit" -> "⦃", "⦄"
        | "instImplicit" -> "[", "]"
        | _ -> "(", ")"

    let bracket text = source (path + ".binderInfo") (quote binder.Info) (Str text)

    Cat [ bracket left
          reference (path + ".name") "name" binder.Name (Str name)
          Str " : "
          reference (path + ".type") "expr" binder.Type ty
          bracket right ]

let exprText expr =
    let budget = ref maxNodes

    let rec fresh ctx name =
        if List.contains name ctx then fresh ctx (name + "'") else name

    // prec: 0 = anything goes, 1 = left of an arrow, 2 = function or argument position
    let rec go ctx prec e =
        if budget.Value <= 0 then
            Str "…"
        else
            budget.Value <- budget.Value - 1
            let paren limit text = if prec > limit then Cat [ Str "("; text; Str ")" ] else text
            let child path ctx prec (e: Ref<Expr>) = reference path "expr" e (go ctx prec e.Value)

            match e.Kind with
            | BVar i ->
                let name =
                    match List.tryItem i ctx with
                    | Some name -> name
                    | None -> sprintf "#%d" (i - List.length ctx)

                source "bvar" (string i) (Str name)
            | Sort l ->
                match l.Value with
                | Zero -> reference "sort" "level" l (Str "Prop")
                | Succ { Value = Zero } -> reference "sort" "level" l (Str "Type")
                | Succ inner ->
                    let argument = reference "succ" "level" inner (levelAtom inner.Value)
                    paren 1 (Cat [ Str "Type "; reference "sort" "level" l argument ])
                | level -> paren 1 (Cat [ Str "Sort "; reference "sort" "level" l (levelAtom level) ])
            | Const (name, us) ->
                let us = us |> List.mapi (fun i u -> reference (sprintf "const.us[%d]" i) "level" u (levelText u.Value))
                Cat [ nameText "const.name" name; universes us ]
            | App _ ->
                let rec spine e =
                    match e.Kind with
                    | App (f, a) ->
                        let fn = reference "app.fn" "expr" f (spine f.Value)
                        Cat [ fn; Str " "; child "app.arg" ctx 2 a ]
                    | _ -> go ctx 2 e

                paren 1 (spine e)
            | Lam (b, body) ->
                let rec telescope ctx (b: Binder) (body: Ref<Expr>) =
                    let name = fresh ctx b.Name.Value
                    let binder = binderText "lam" b name (go ctx 0 b.Type.Value)
                    let ctx = name :: ctx

                    match body.Value.Kind with
                    | Lam (b, inner) when budget.Value > 0 ->
                        Cat [ binder; Str " "; reference "lam.body" "expr" body (telescope ctx b inner) ]
                    | _ -> Cat [ binder; Str " => "; child "lam.body" ctx 0 body ]

                paren 0 (Cat [ Str "fun "; telescope ctx b body ])
            | Pi (b, body) when isArrow b body ->
                let domain = child "forallE.type" ctx 1 b.Type
                paren 0 (Cat [ domain; Str " → "; child "forallE.body" ("_" :: ctx) 0 body ])
            | Pi (b, body) ->
                let rec telescope ctx (b: Binder) (body: Ref<Expr>) =
                    let name = fresh ctx b.Name.Value
                    let binder = binderText "forallE" b name (go ctx 0 b.Type.Value)
                    let ctx = name :: ctx

                    match body.Value.Kind with
                    | Pi (b, inner) when budget.Value > 0 && not (isArrow b inner) ->
                        Cat [ binder; Str " "; reference "forallE.body" "expr" body (telescope ctx b inner) ]
                    | _ -> Cat [ binder; Str ", "; child "forallE.body" ctx 0 body ]

                paren 0 (Cat [ Str "∀ "; telescope ctx b body ])
            | Let (name, ty, value, body) ->
                let shown = fresh ctx name.Value

                paren 0 (Cat [ Str "let "
                               reference "letE.name" "name" name (Str shown)
                               Str " : "
                               child "letE.type" ctx 0 ty
                               Str " := "
                               child "letE.value" ctx 0 value
                               Str "; "
                               child "letE.body" (shown :: ctx) 0 body ])
            | Proj (_, idx, e) ->
                let field = source "proj.idx" (string idx) (Str(string (idx + 1)))
                Cat [ child "proj.struct" ctx 2 e; Str "."; field ]
            | NatLit n -> source "natVal" (quote n) (Str n)
            | StrLit s -> source "strVal" (quote s) (Str(quote s))
            | MData e -> child "mdata.expr" ctx prec e

    and isArrow b body =
        b.Info = "default" && not (body.Value.Loose.Contains 0)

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

let lookup kind (table: Dictionary<int, 'T>) (json: JsonElement) =
    let index = json.GetInt32()

    match table.TryGetValue index with
    | true, value -> { Index = index; Value = value }
    | _ -> failwithf "%s %d is used before it is defined" kind index

let nameRef json = lookup "name" names json
let levelRef json = lookup "level" levels json
let exprRef json = lookup "expr" exprs json
let nameAt key json = nameRef (field key json)
let exprAt key json = exprRef (field key json)

/// Text that comes from a field which is not an index.
let fieldText path key json text =
    source (path + "." + key) ((field key json).GetRawText()) (Str text)

let stringText path key json = fieldText path key json (str key json)
let countText path key json = fieldText path key json (string (int key json))

let nameAtText path key json = nameText (path + "." + key) (nameAt key json)

let exprAtText path key json =
    let expr = exprAt key json
    reference (path + "." + key) "expr" expr (exprText expr.Value)

let readName json =
    let append path (json: JsonElement) part =
        if int "pre" json = 0 then part else Cat [ nameAtText path "pre" json; Str "."; part ]

    match json with
    | Has "str" s ->
        let part = str "str" s
        let needsQuotes = part |> Seq.exists (fun c -> c = '.' || Char.IsWhiteSpace c)
        append "str" s (fieldText "str" "str" s (if needsQuotes then "«" + part + "»" else part))
    | Has "num" n -> append "num" n (fieldText "num" "i" n ((field "i" n).GetRawText()))
    | _ -> failwith "unknown kind of name"

/// Describes the kind of an item, which comes from the key holding its contents.
let described key (json: JsonElement) text = source key (json.GetRawText()) (Str text)

let readLevel json =
    let pair json =
        match items json with
        | [ a; b ] -> levelRef a, levelRef b
        | _ -> failwith "expected exactly two levels"

    match json with
    | Has "succ" l -> described "succ" l "successor", Succ(levelRef l)
    | Has "max" ls -> described "max" ls "maximum", Max(pair ls)
    | Has "imax" ls -> described "imax" ls "impredicative maximum", IMax(pair ls)
    | Has "param" n -> described "param" n "parameter", Param(nameRef n)
    | _ -> failwith "unknown kind of level"

let readExpr json =
    let binder b =
        { Name = nameAt "name" b; Type = exprAt "type" b; Info = str "binderInfo" b }

    let description, kind =
        match json with
        | Has "bvar" i -> described "bvar" i "bound variable", BVar(i.GetInt32())
        | Has "sort" l -> described "sort" l "sort", Sort(levelRef l)
        | Has "const" c ->
            described "const" c "constant", Const(nameAt "name" c, field "us" c |> items |> List.map levelRef)
        | Has "app" a -> described "app" a "application", App(exprAt "fn" a, exprAt "arg" a)
        | Has "lam" l -> described "lam" l "function", Lam(binder l, exprAt "body" l)
        | Has "forallE" p -> described "forallE" p "function type", Pi(binder p, exprAt "body" p)
        | Has "letE" l ->
            described "letE" l "let", Let(nameAt "name" l, exprAt "type" l, exprAt "value" l, exprAt "body" l)
        | Has "proj" p ->
            Cat [ described "proj" p "field of "; nameAtText "proj" "typeName" p ],
            Proj(nameAt "typeName" p, int "idx" p, exprAt "struct" p)
        | Has "natVal" n -> described "natVal" n "number", NatLit(n.GetString())
        | Has "strVal" s -> described "strVal" s "string", StrLit(s.GetString())
        | Has "mdata" m ->
            let data =
                [ for p in (field "data" m).EnumerateObject() ->
                      source ("mdata.data." + p.Name) (p.Value.GetRawText()) (Str(p.Name + "=" + p.Value.ToString())) ]

            Cat [ described "mdata" m "annotated"; Str " {"; join ", " data; Str "}" ], MData(exprAt "expr" m)
        | _ -> failwith "unknown kind of expression"

    description, mkExpr kind

let signature path json =
    let levelParams =
        field "levelParams" json
        |> items
        |> List.mapi (fun i name -> nameText (sprintf "%s.levelParams[%d]" path i) (nameRef name))

    Cat [ nameAtText path "name" json; universes levelParams; Str " : "; exprAtText path "type" json ]

let valueLine path json = Cat [ Str "  := "; exprAtText path "value" json ]

let unsafePrefix path json =
    if flag "isUnsafe" json then fieldText path "isUnsafe" json "unsafe " else Str ""

let describeInductive json =
    let indexed key json = field key json |> items |> List.indexed

    [ for i, t in indexed "types" json do
          let path = sprintf "inductive.types[%d]" i

          let traits =
              [ Cat [ countText path "numParams" t; Str " parameters" ]
                Cat [ countText path "numIndices" t; Str " indices" ]
                if int "numNested" t > 0 then Cat [ countText path "numNested" t; Str " nested" ]
                if flag "isRec" t then fieldText path "isRec" t "recursive"
                if flag "isReflexive" t then fieldText path "isReflexive" t "reflexive" ]

          Cat [ unsafePrefix path t; signature path t ]
          Cat [ Str "  ("; join ", " traits; Str ")" ]

      for i, c in indexed "ctors" json do
          let path = sprintf "inductive.ctors[%d]" i
          Cat [ Str "constructor "; signature path c; Str "  ("; countText path "numFields" c; Str " fields)" ]

      for i, r in indexed "recs" json do
          let path = sprintf "inductive.recs[%d]" i
          Cat [ Str "recursor "; signature path r ]
          if flag "k" r then Cat [ Str "  ("; fieldText path "k" r "supports K-like reduction"; Str ")" ]

          for j, rule in indexed "rules" r do
              let path = sprintf "%s.rules[%d]" path j
              Cat [ Str "  on "; nameAtText path "ctor" rule; Str ": "; exprAtText path "rhs" rule ] ]

/// Returns a label for the line and one or more lines of text.
let interpret (json: JsonElement) =
    let label kind key (index: JsonElement) =
        Cat [ Str(kind + " "); source key (index.GetRawText()) (Str(index.GetRawText())) ]

    match json with
    | Has "meta" m ->
        let part key name = stringText ("meta." + key) name (field key m)

        Str "metadata",
        [ Cat [ Str "exported by "; part "exporter" "name"; Str " "; part "exporter" "version"
                Str " from Lean "; part "lean" "version"
                Str " (commit "; part "lean" "githash"
                Str "), format "; part "format" "version" ] ]
    | Has "in" i ->
        let name = readName json
        names[i.GetInt32()] <- plain name
        label "name" "in" i, [ name ]
    | Has "il" i ->
        let description, level = readLevel json
        levels[i.GetInt32()] <- level
        label "level" "il" i, [ Cat [ description; Str ": "; levelText level ] ]
    | Has "ie" i ->
        let description, expr = readExpr json
        exprs[i.GetInt32()] <- expr
        label "expr" "ie" i, [ Cat [ description; Str ": "; exprText expr ] ]
    | Has "axiom" a -> Str "axiom", [ Cat [ unsafePrefix "axiom" a; signature "axiom" a ] ]
    | Has "thm" t -> Str "theorem", [ signature "thm" t; valueLine "thm" t ]
    | Has "opaque" o ->
        Str "opaque", [ Cat [ unsafePrefix "opaque" o; signature "opaque" o ]; valueLine "opaque" o ]
    | Has "quot" q -> Str "quotient", [ Cat [ Str "("; stringText "quot" "kind" q; Str ") "; signature "quot" q ] ]
    | Has "def" d ->
        let hints =
            match field "hints" d with
            | Has "regular" height -> sprintf "regular, height %s" (height.GetRawText())
            | h -> h.GetString()

        Str "definition",
        [ signature "def" d
          valueLine "def" d
          Cat [ Str "  ("; stringText "def" "safety" d
                Str ", reducibility: "; fieldText "def" "hints" d hints; Str ")" ] ]
    | Has "inductive" i -> Str "inductive", describeInductive i
    | _ -> failwith "unknown kind of line"

// ---- Main ----

/// Lays out an item in columns, giving one text for each line of output.
let layout (lineNumber: int) label text =
    let padding = String(' ', max 0 (10 - (plain label).Length))

    text
    |> List.mapi (fun i part ->
        if i = 0 then
            Cat [ Str(sprintf "%5d  " lineNumber); label; Str(padding + "  "); part ]
        else
            Cat [ Str(String(' ', 19)); part ])

/// Calls emit with the JSON and the interpretation of each line.
let run path emit =
    let mutable lineNumber = 0

    try
        for line in File.ReadLines path do
            lineNumber <- lineNumber + 1

            if not (String.IsNullOrWhiteSpace line) then
                use document = JsonDocument.Parse line
                let label, text = interpret document.RootElement
                emit line (layout lineNumber label text)

        0
    with e ->
        eprintfn "%s, line %d: %s" path lineNumber e.Message
        1

let printText _ lines =
    for line in lines do
        printfn "%s" (plain line)

let htmlStart = """<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width">
<title>{title}</title>
<style>
  :root { color-scheme: light dark; }
  body { margin: 1.5rem; font-family: system-ui, sans-serif; }
  main { font: 13px/1.6 ui-monospace, Consolas, monospace; width: max-content; min-width: 100%; }
  .item { white-space: pre; }
  .item:hover { background: light-dark(#f1f4f8, #23272e); }
  [data-from]:hover:not(:has([data-from]:hover)) { background: light-dark(#ffe08a, #6b5200); border-radius: 2px; }
  #hint {
    position: fixed; max-width: min(56rem, 90vw); padding: .5rem .7rem; pointer-events: none;
    font: 12px/1.5 ui-monospace, Consolas, monospace; white-space: pre-wrap; overflow-wrap: anywhere;
    color: #f5f5f5; background: #1b1f24; border: 1px solid #58606a; border-radius: 6px;
  }
</style>
</head>
<body>
<h1>{title}</h1>
<p>Point at any part of the text to see which JSON field it comes from. Indices are followed from
one item to the next, one per line. Point at the line number or the empty space to see the whole JSON.</p>
<main>
"""

let htmlEnd = """</main>
<div id="hint" hidden></div>
<script>
  const hint = document.getElementById("hint");

  function describe(target, item) {
    const chain = [];
    for (let part = target.closest("[data-from]"); part; part = part.parentElement.closest("[data-from]"))
      chain.unshift(part.dataset.from);
    if (chain.length === 0) return item.dataset.json;
    if (chain.length > 14) chain.splice(5, chain.length - 13, `… ${chain.length - 13} more …`);
    return chain.join("\n");
  }

  document.addEventListener("mousemove", event => {
    const item = event.target.closest(".item");
    hint.hidden = !item;
    if (!item) return;
    hint.textContent = describe(event.target, item);
    const { width, height } = hint.getBoundingClientRect();
    const below = event.clientY + 18;
    hint.style.left = Math.max(4, Math.min(event.clientX + 12, innerWidth - width - 8)) + "px";
    hint.style.top = (below + height < innerHeight ? below : Math.max(4, event.clientY - height - 12)) + "px";
  });
  document.addEventListener("scroll", () => hint.hidden = true);
  document.documentElement.addEventListener("mouseleave", () => hint.hidden = true);
</script>
</body>
</html>
"""

let writeHtml (input: string) (output: string) =
    use writer = new StreamWriter(output, false, UTF8Encoding false)
    writer.NewLine <- "\n"
    writer.Write(htmlStart.Replace("{title}", WebUtility.HtmlEncode(Path.GetFileName input)))

    let result =
        run input (fun json lines ->
            let text = lines |> List.map html |> String.concat "\n"
            writer.WriteLine("<div class=\"item\" data-json=\"" + WebUtility.HtmlEncode json + "\">" + text + "</div>"))

    writer.Write htmlEnd
    result

Console.OutputEncoding <- UTF8Encoding false

let fail message =
    eprintfn "%s" message
    1

let exitCode =
    match List.ofArray fsi.CommandLineArgs with
    | _ :: input :: _ when not (input.StartsWith "--") && not (File.Exists input) -> fail ("File not found: " + input)
    | [ _; input ] when not (input.StartsWith "--") -> run input printText
    | [ _; input; "--html"; output ] when Path.GetFullPath input = Path.GetFullPath output ->
        fail "The output file must differ from the input file"
    | [ _; input; "--html"; output ] -> writeHtml input output
    | _ -> fail "Usage: dotnet fsi print-export.fsx <file.ndjson> [--html <output.html>]"

exit exitCode
