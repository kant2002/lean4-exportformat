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

#load "export-schema.fs"

open System
open System.Collections.Generic
open System.IO
open System.Net
open System.Text
open System.Text.Json
open LeanExport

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

and Binder = { Name: Ref<string>; Type: Ref<Expr>; Info: BinderInfo }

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
    /// Text that comes from the described part of the JSON. Only HTML output needs the origin.
    | From of origin: Lazy<string> * Text

let source path (json: string) text = From(lazy (sprintf "%s: %s" path json), text)
let reference path kind ref text = From(lazy (sprintf "%s: %d → %s %d" path ref.Index kind ref.Index), text)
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
            builder.Append("<span data-from=\"").Append(WebUtility.HtmlEncode origin.Value).Append("\">") |> ignore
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
    let info, left, right =
        match binder.Info with
        | BinderInfo.Default -> "default", "(", ")"
        | BinderInfo.Implicit -> "implicit", "{", "}"
        | BinderInfo.StrictImplicit -> "strictImplicit", "⦃", "⦄"
        | BinderInfo.InstImplicit -> "instImplicit", "[", "]"

    let bracket text = source (path + ".binderInfo") (quote info) (Str text)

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
        b.Info = BinderInfo.Default && not (body.Value.Loose.Contains 0)

    go [] 0 expr

// ---- Reading ----

let names = Dictionary<int, string>()
let levels = Dictionary<int, Level>()
let exprs = Dictionary<int, Expr>()
names[0] <- "[anonymous]"
levels[0] <- Zero

let lookup kind (table: Dictionary<int, 'T>) (index: bigint) =
    let index = int index

    match table.TryGetValue index with
    | true, value -> { Index = index; Value = value }
    | _ -> failwithf "%s %d is used before it is defined" kind index

let nameRef index = lookup "name" names index
let levelRef index = lookup "level" levels index
let exprRef index = lookup "expr" exprs index

let stringText path (value: string) = source path (quote value) (Str value)
let numberText path (value: bigint) = source path (string value) (Str(string value))

/// Text that is only shown when a flag is set.
let flagText path text = source path "true" (Str text)

let nameIndexText path index = nameText path (nameRef index)

let exprIndexText path index =
    let expr = exprRef index
    reference path "expr" expr (exprText expr.Value)

/// Describes the kind of an item, which comes from the key holding its contents.
/// Items do not keep their JSON, so it is taken from the line when the origin is needed.
let described (line: string) (key: string) text =
    let origin =
        lazy
            (use document = JsonDocument.Parse line
             sprintf "%s: %s" key (document.RootElement.GetProperty(key).GetRawText()))

    From(origin, Str text)

let readName entry =
    let append path pre part =
        if pre = 0I then part else Cat [ nameIndexText (path + ".pre") pre; Str "."; part ]

    match entry with
    | NameEntry.String entry ->
        let part = entry.Str.Str
        let needsQuotes = part |> Seq.exists (fun c -> c = '.' || Char.IsWhiteSpace c)
        let shown = if needsQuotes then "«" + part + "»" else part
        entry.In, append "str" entry.Str.Pre (source "str.str" (quote part) (Str shown))
    | NameEntry.Numeric entry -> entry.In, append "num" entry.Num.Pre (numberText "num.i" entry.Num.I)

let readLevel line entry =
    let described = described line
    let pair (a, b) = levelRef a, levelRef b

    match entry with
    | LevelEntry.Succ l -> l.Il, described "succ" "successor", Succ(levelRef l.Succ)
    | LevelEntry.Max l -> l.Il, described "max" "maximum", Max(pair l.Max)
    | LevelEntry.Imax l -> l.Il, described "imax" "impredicative maximum", IMax(pair l.Imax)
    | LevelEntry.Param l -> l.Il, described "param" "parameter", Param(nameRef l.Param)

let readExpr line entry =
    let described = described line
    let binder name ty info = { Name = nameRef name; Type = exprRef ty; Info = info }

    let index, description, kind =
        match entry with
        | ExprEntry.BVar e -> e.Ie, described "bvar" "bound variable", BVar(int e.Bvar)
        | ExprEntry.Sort e -> e.Ie, described "sort" "sort", Sort(levelRef e.Sort)
        | ExprEntry.Const e ->
            e.Ie, described "const" "constant", Const(nameRef e.Const.Name, List.map levelRef e.Const.Us)
        | ExprEntry.App e -> e.Ie, described "app" "application", App(exprRef e.App.Fn, exprRef e.App.Arg)
        | ExprEntry.Lam e ->
            let l = e.Lam
            e.Ie, described "lam" "function", Lam(binder l.Name l.Type l.BinderInfo, exprRef l.Body)
        | ExprEntry.ForallE e ->
            let p = e.ForallE
            e.Ie, described "forallE" "function type", Pi(binder p.Name p.Type p.BinderInfo, exprRef p.Body)
        | ExprEntry.LetE e ->
            let l = e.LetE
            e.Ie, described "letE" "let", Let(nameRef l.Name, exprRef l.Type, exprRef l.Value, exprRef l.Body)
        | ExprEntry.Proj e ->
            let p = e.Proj

            e.Ie,
            Cat [ described "proj" "field of "; nameIndexText "proj.typeName" p.TypeName ],
            Proj(nameRef p.TypeName, int p.Idx, exprRef p.Struct)
        | ExprEntry.NatLit e -> e.Ie, described "natVal" "number", NatLit e.NatVal
        | ExprEntry.StrLit e -> e.Ie, described "strVal" "string", StrLit e.StrVal
        | ExprEntry.MData e ->
            let data =
                [ for KeyValue(key, value) in e.Mdata.Data ->
                      source ("mdata.data." + key) (quote value) (Str(key + "=" + value)) ]

            e.Ie,
            Cat [ described "mdata" "annotated"; Str " {"; join ", " data; Str "}" ],
            MData(exprRef e.Mdata.Expr)

    index, description, mkExpr kind

let signature path name levelParams ty =
    let levelParams =
        levelParams |> List.mapi (fun i name -> nameIndexText (sprintf "%s.levelParams[%d]" path i) name)

    Cat [ nameIndexText (path + ".name") name; universes levelParams; Str " : "; exprIndexText (path + ".type") ty ]

let valueLine path value = Cat [ Str "  := "; exprIndexText (path + ".value") value ]

let unsafePrefix path isUnsafe =
    if isUnsafe then flagText (path + ".isUnsafe") "unsafe " else Str ""

let describeInductive (block: InductiveBlock) =
    [ for i, t in List.indexed block.Types do
          let path = sprintf "inductive.types[%d]" i

          let traits =
              [ Cat [ numberText (path + ".numParams") t.NumParams; Str " parameters" ]
                Cat [ numberText (path + ".numIndices") t.NumIndices; Str " indices" ]
                if t.NumNested > 0I then Cat [ numberText (path + ".numNested") t.NumNested; Str " nested" ]
                if t.IsRec then flagText (path + ".isRec") "recursive"
                if t.IsReflexive then flagText (path + ".isReflexive") "reflexive" ]

          Cat [ unsafePrefix path t.IsUnsafe; signature path t.Name t.LevelParams t.Type ]
          Cat [ Str "  ("; join ", " traits; Str ")" ]

      for i, c in List.indexed block.Ctors do
          let path = sprintf "inductive.ctors[%d]" i

          Cat [ Str "constructor "; signature path c.Name c.LevelParams c.Type
                Str "  ("; numberText (path + ".numFields") c.NumFields; Str " fields)" ]

      for i, r in List.indexed block.Recs do
          let path = sprintf "inductive.recs[%d]" i
          Cat [ Str "recursor "; signature path r.Name r.LevelParams r.Type ]
          if r.K then Cat [ Str "  ("; flagText (path + ".k") "supports K-like reduction"; Str ")" ]

          for j, rule in List.indexed r.Rules do
              let path = sprintf "%s.rules[%d]" path j

              Cat [ Str "  on "; nameIndexText (path + ".ctor") rule.Ctor
                    Str ": "; exprIndexText (path + ".rhs") rule.Rhs ] ]

let describeConstant entry =
    match entry with
    | ConstantEntry.Axiom { Axiom = a } ->
        Str "axiom", [ Cat [ unsafePrefix "axiom" a.IsUnsafe; signature "axiom" a.Name a.LevelParams a.Type ] ]
    | ConstantEntry.Theorem { Thm = t } ->
        Str "theorem", [ signature "thm" t.Name t.LevelParams t.Type; valueLine "thm" t.Value ]
    | ConstantEntry.Opaque { Opaque = o } ->
        Str "opaque",
        [ Cat [ unsafePrefix "opaque" o.IsUnsafe; signature "opaque" o.Name o.LevelParams o.Type ]
          valueLine "opaque" o.Value ]
    | ConstantEntry.Quotient { Quot = q } ->
        let kind =
            match q.Kind with
            | QuotKind.Type -> "type"
            | QuotKind.Ctor -> "ctor"
            | QuotKind.Lift -> "lift"
            | QuotKind.Ind -> "ind"

        Str "quotient",
        [ Cat [ Str "("; stringText "quot.kind" kind; Str ") "; signature "quot" q.Name q.LevelParams q.Type ] ]
    | ConstantEntry.Definition { Def = d } ->
        let safety =
            match d.Safety with
            | DefinitionSafety.Unsafe -> "unsafe"
            | DefinitionSafety.Safe -> "safe"
            | DefinitionSafety.Partial -> "partial"

        let hints =
            match d.Hints with
            | ReducibilityHints.Opaque -> stringText "def.hints" "opaque"
            | ReducibilityHints.Abbrev -> stringText "def.hints" "abbrev"
            | ReducibilityHints.Regular height ->
                source "def.hints" (sprintf "{\"regular\":%O}" height) (Str(sprintf "regular, height %O" height))

        Str "definition",
        [ signature "def" d.Name d.LevelParams d.Type
          valueLine "def" d.Value
          Cat [ Str "  ("; stringText "def.safety" safety; Str ", reducibility: "; hints; Str ")" ] ]
    | ConstantEntry.Inductive { Inductive = block } -> Str "inductive", describeInductive block

/// Returns a label for the item on the given line and one or more lines of text.
let interpret line item =
    let label kind key index = Cat [ Str(kind + " "); numberText key index ]

    match item with
    | ExportItem.Metadata { Meta = m } ->
        Str "metadata",
        [ Cat [ Str "exported by "; stringText "meta.exporter.name" m.Exporter.Name
                Str " "; stringText "meta.exporter.version" m.Exporter.Version
                Str " from Lean "; stringText "meta.lean.version" m.Lean.Version
                Str " (commit "; stringText "meta.lean.githash" m.Lean.Githash
                Str "), format "; stringText "meta.format.version" m.Format.Version ] ]
    | ExportItem.Name entry ->
        let index, name = readName entry
        names[int index] <- plain name
        label "name" "in" index, [ name ]
    | ExportItem.Level entry ->
        let index, description, level = readLevel line entry
        levels[int index] <- level
        label "level" "il" index, [ Cat [ description; Str ": "; levelText level ] ]
    | ExportItem.Expr entry ->
        let index, description, expr = readExpr line entry
        exprs[int index] <- expr
        label "expr" "ie" index, [ Cat [ description; Str ": "; exprText expr ] ]
    | ExportItem.Constant entry -> describeConstant entry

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
        use stream = File.OpenRead path

        // Blank lines hold no item, so skipping them pairs each item with its own line.
        let lines =
            File.ReadLines path
            |> Seq.indexed
            |> Seq.filter (fun (_, line) -> not (String.IsNullOrWhiteSpace line))

        for (i, line), item in Seq.zip lines (ExportFile.readSeq stream) do
            lineNumber <- i + 1
            let label, text = interpret line item
            emit line (layout lineNumber label text)

        0
    with
    | :? InvalidDataException as e ->
        // The message already gives the line number.
        eprintfn "%s: %s" path e.Message
        1
    | e ->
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
