namespace LeanExport

/// Index referencing an exported Name (0 represents Name.anonymous).
type NameIndex = bigint
/// Index referencing an exported Level (0 represents Level.zero).
type LevelIndex = bigint
/// Index referencing an exported Expr.
type ExprIndex = bigint

/// Binder information for lambda and forall expressions.
[<RequireQualifiedAccess>]
type BinderInfo =
    | Default
    | Implicit
    | StrictImplicit
    | InstImplicit

/// Elaboration reducibility hints for definition evaluation.
[<RequireQualifiedAccess>]
type ReducibilityHints =
    | Opaque
    | Abbrev
    | Regular of order: bigint

/// Kind of quotient constant declaration.
[<RequireQualifiedAccess>]
type QuotKind =
    | Type
    | Ctor
    | Lift
    | Ind

/// Safety level of a definition.
[<RequireQualifiedAccess>]
type DefinitionSafety =
    | Unsafe
    | Safe
    | Partial

/// Key-value metadata map represented as a string-to-string dictionary.
type KVMap = Map<string, string>

type ExporterMetadata =
    { Name: string
      Version: string }

type LeanMetadata =
    { Version: string
      Githash: string }

type FormatMetadata =
    { Version: string }

/// Metadata describing the Lean version, git commit hash, and export format version.
type Metadata =
    { Exporter: ExporterMetadata
      Lean: LeanMetadata
      Format: FormatMetadata }

/// Initial line emitted by the exporter providing environment metadata.
type MetadataEntry =
    { Meta: Metadata }

/// A hierarchical Name component with a string label.
type NameStr =
    { Pre: NameIndex
      Str: string }

/// A hierarchical Name component with a numeric index.
type NameNum =
    { Pre: NameIndex
      I: bigint }

/// Export entry registering a string-component Name.
type NameStrEntry =
    { In: NameIndex
      Str: NameStr }

/// Export entry registering a numeric-component Name.
type NameNumEntry =
    { In: NameIndex
      Num: NameNum }

/// An export line defining a Name.
[<RequireQualifiedAccess>]
type NameEntry =
    | String of NameStrEntry
    | Numeric of NameNumEntry

/// Export entry registering a successor universe level (Level.succ).
type LevelSuccEntry =
    { Il: LevelIndex
      Succ: LevelIndex }

/// Export entry registering a maximum universe level (Level.max).
type LevelMaxEntry =
    { Il: LevelIndex
      Max: LevelIndex * LevelIndex }

/// Export entry registering an imax universe level (Level.imax).
type LevelImaxEntry =
    { Il: LevelIndex
      Imax: LevelIndex * LevelIndex }

/// Export entry registering a universe level parameter (Level.param).
type LevelParamEntry =
    { Il: LevelIndex
      Param: NameIndex }

/// An export line defining a universe Level.
[<RequireQualifiedAccess>]
type LevelEntry =
    | Succ of LevelSuccEntry
    | Max of LevelMaxEntry
    | Imax of LevelImaxEntry
    | Param of LevelParamEntry

/// A constant expression with universe level arguments.
type ExprConst =
    { Name: NameIndex
      Us: LevelIndex list }

/// Function application expression.
type ExprApp =
    { Fn: ExprIndex
      Arg: ExprIndex }

/// Lambda abstraction expression.
type ExprLam =
    { Name: NameIndex
      Type: ExprIndex
      Body: ExprIndex
      BinderInfo: BinderInfo }

/// Dependent function type (forall/Pi) expression.
type ExprForallE =
    { Name: NameIndex
      Type: ExprIndex
      Body: ExprIndex
      BinderInfo: BinderInfo }

/// Let-binding expression.
type ExprLetE =
    { Name: NameIndex
      Type: ExprIndex
      Value: ExprIndex
      Body: ExprIndex
      Nondep: bool }

/// Structure projection expression.
type ExprProj =
    { TypeName: NameIndex
      Idx: bigint
      Struct: ExprIndex }

/// Expression annotated with metadata.
type ExprMData =
    { Data: KVMap
      Expr: ExprIndex }

/// Export entry registering a bound variable (Expr.bvar).
type ExprBVarEntry =
    { Ie: ExprIndex
      Bvar: bigint }

/// Export entry registering a sort expression (Expr.sort).
type ExprSortEntry =
    { Ie: ExprIndex
      Sort: LevelIndex }

/// Export entry registering a constant expression (Expr.const).
type ExprConstEntry =
    { Ie: ExprIndex
      Const: ExprConst }

/// Export entry registering an application expression (Expr.app).
type ExprAppEntry =
    { Ie: ExprIndex
      App: ExprApp }

/// Export entry registering a lambda expression (Expr.lam).
type ExprLamEntry =
    { Ie: ExprIndex
      Lam: ExprLam }

/// Export entry registering a forall expression (Expr.forallE).
type ExprForallEEntry =
    { Ie: ExprIndex
      ForallE: ExprForallE }

/// Export entry registering a let binding expression (Expr.letE).
type ExprLetEEntry =
    { Ie: ExprIndex
      LetE: ExprLetE }

/// Export entry registering a structure projection expression (Expr.proj).
type ExprProjEntry =
    { Ie: ExprIndex
      Proj: ExprProj }

/// Export entry registering a natural number literal (Expr.lit (.natVal i)).
type ExprNatLitEntry =
    { Ie: ExprIndex
      NatVal: string }

/// Export entry registering a string literal (Expr.lit (.strVal s)).
type ExprStrLitEntry =
    { Ie: ExprIndex
      StrVal: string }

/// Export entry registering an annotated expression (Expr.mdata).
type ExprMDataEntry =
    { Ie: ExprIndex
      Mdata: ExprMData }

/// An export line defining an Expr.
[<RequireQualifiedAccess>]
type ExprEntry =
    | BVar of ExprBVarEntry
    | Sort of ExprSortEntry
    | Const of ExprConstEntry
    | App of ExprAppEntry
    | Lam of ExprLamEntry
    | ForallE of ExprForallEEntry
    | LetE of ExprLetEEntry
    | Proj of ExprProjEntry
    | NatLit of ExprNatLitEntry
    | StrLit of ExprStrLitEntry
    | MData of ExprMDataEntry

/// Information about an exported axiom declaration.
type AxiomVal =
    { Name: NameIndex
      LevelParams: NameIndex list
      Type: ExprIndex
      IsUnsafe: bool }

/// Export entry for an axiom declaration.
type AxiomEntry =
    { Axiom: AxiomVal }

/// Information about an exported definition declaration.
type DefnVal =
    { Name: NameIndex
      LevelParams: NameIndex list
      Type: ExprIndex
      Value: ExprIndex
      Hints: ReducibilityHints
      Safety: DefinitionSafety
      All: NameIndex list }

/// Export entry for a definition declaration.
type DefnEntry =
    { Def: DefnVal }

/// Information about an exported opaque constant declaration.
type OpaqueVal =
    { Name: NameIndex
      LevelParams: NameIndex list
      Type: ExprIndex
      Value: ExprIndex
      All: NameIndex list
      IsUnsafe: bool }

/// Export entry for an opaque constant declaration.
type OpaqueEntry =
    { Opaque: OpaqueVal }

/// Information about an exported theorem declaration.
type ThmVal =
    { Name: NameIndex
      LevelParams: NameIndex list
      Type: ExprIndex
      Value: ExprIndex
      All: NameIndex list }

/// Export entry for a theorem declaration.
type ThmEntry =
    { Thm: ThmVal }

/// Information about an exported quotient primitive declaration.
type QuotVal =
    { Name: NameIndex
      LevelParams: NameIndex list
      Type: ExprIndex
      Kind: QuotKind }

/// Export entry for a quotient constant declaration.
type QuotEntry =
    { Quot: QuotVal }

/// Information about an inductive type definition within an inductive block.
type InductiveVal =
    { Name: NameIndex
      LevelParams: NameIndex list
      Type: ExprIndex
      NumParams: bigint
      NumIndices: bigint
      All: NameIndex list
      Ctors: NameIndex list
      NumNested: bigint
      IsRec: bool
      IsReflexive: bool
      IsUnsafe: bool }

/// Information about an inductive constructor definition within an inductive block.
type ConstructorVal =
    { Name: NameIndex
      LevelParams: NameIndex list
      Type: ExprIndex
      Induct: NameIndex
      Cidx: bigint
      NumParams: bigint
      NumFields: bigint
      IsUnsafe: bool }

/// Reduction rule for a recursor corresponding to a specific constructor.
type RecursorRule =
    { Ctor: NameIndex
      Nfields: bigint
      Rhs: ExprIndex }

/// Information about an inductive recursor definition within an inductive block.
type RecursorVal =
    { Name: NameIndex
      LevelParams: NameIndex list
      Type: ExprIndex
      All: NameIndex list
      NumParams: bigint
      NumIndices: bigint
      NumMotives: bigint
      NumMinors: bigint
      Rules: RecursorRule list
      K: bool
      IsUnsafe: bool }

/// A mutually defined inductive block containing types, constructors, and recursors.
type InductiveBlock =
    { Types: InductiveVal list
      Ctors: ConstructorVal list
      Recs: RecursorVal list }

/// Export entry for an inductive block declaration.
type InductiveEntry =
    { Inductive: InductiveBlock }

/// An export line defining a constant declaration in the environment.
[<RequireQualifiedAccess>]
type ConstantEntry =
    | Axiom of AxiomEntry
    | Definition of DefnEntry
    | Opaque of OpaqueEntry
    | Theorem of ThmEntry
    | Quotient of QuotEntry
    | Inductive of InductiveEntry

/// A single line item in the Lean 4 NDJSON export format.
[<RequireQualifiedAccess>]
type ExportItem =
    | Metadata of MetadataEntry
    | Name of NameEntry
    | Level of LevelEntry
    | Expr of ExprEntry
    | Constant of ConstantEntry

/// The complete sequence of export items when loaded as a JSON array.
type ExportFile = ExportItem list

module ExportFile =
    open System
    open System.Globalization
    open System.IO
    open System.Text
    open System.Text.Json

    let private (|Has|_|) (key: string) (json: JsonElement) =
        match json.TryGetProperty key with
        | true, value -> Some value
        | _ -> None

    let private field (key: string) (json: JsonElement) =
        match json with
        | Has key value -> value
        | _ -> failwithf "missing field '%s'" key

    let private toNat (json: JsonElement) =
        bigint.Parse(json.GetRawText(), NumberStyles.None, CultureInfo.InvariantCulture)

    let private toList read (json: JsonElement) =
        [ for item in json.EnumerateArray() -> read item ]

    let private toPair json =
        match toList toNat json with
        | [ a; b ] -> a, b
        | items -> failwithf "expected 2 levels but found %d" items.Length

    let private nat key json = field key json |> toNat
    let private nats key json = field key json |> toList toNat
    let private str key json = (field key json).GetString()
    let private flag key json = (field key json).GetBoolean()

    let private readBinderInfo json =
        match str "binderInfo" json with
        | "default" -> BinderInfo.Default
        | "implicit" -> BinderInfo.Implicit
        | "strictImplicit" -> BinderInfo.StrictImplicit
        | "instImplicit" -> BinderInfo.InstImplicit
        | other -> failwithf "unknown binder info '%s'" other

    let private readHints json =
        let hints = field "hints" json

        if hints.ValueKind = JsonValueKind.Object then
            ReducibilityHints.Regular(nat "regular" hints)
        else
            match hints.GetString() with
            | "opaque" -> ReducibilityHints.Opaque
            | "abbrev" -> ReducibilityHints.Abbrev
            | other -> failwithf "unknown reducibility hints '%s'" other

    let private readSafety json =
        match str "safety" json with
        | "unsafe" -> DefinitionSafety.Unsafe
        | "safe" -> DefinitionSafety.Safe
        | "partial" -> DefinitionSafety.Partial
        | other -> failwithf "unknown definition safety '%s'" other

    let private readQuotKind json =
        match str "kind" json with
        | "type" -> QuotKind.Type
        | "ctor" -> QuotKind.Ctor
        | "lift" -> QuotKind.Lift
        | "ind" -> QuotKind.Ind
        | other -> failwithf "unknown quotient kind '%s'" other

    let private readMetadata json : Metadata =
        let exporter = field "exporter" json
        let lean = field "lean" json

        { Exporter = { Name = str "name" exporter; Version = str "version" exporter }
          Lean = { Version = str "version" lean; Githash = str "githash" lean }
          Format = { Version = field "format" json |> str "version" } }

    let private readName index json =
        match json with
        | Has "str" s -> NameEntry.String { In = index; Str = { Pre = nat "pre" s; Str = str "str" s } }
        | Has "num" n -> NameEntry.Numeric { In = index; Num = { Pre = nat "pre" n; I = nat "i" n } }
        | _ -> failwith "unknown kind of name"

    let private readLevel index json =
        match json with
        | Has "succ" l -> LevelEntry.Succ { Il = index; Succ = toNat l }
        | Has "max" ls -> LevelEntry.Max { Il = index; Max = toPair ls }
        | Has "imax" ls -> LevelEntry.Imax { Il = index; Imax = toPair ls }
        | Has "param" n -> LevelEntry.Param { Il = index; Param = toNat n }
        | _ -> failwith "unknown kind of level"

    let private readExpr index json =
        match json with
        | Has "bvar" i -> ExprEntry.BVar { Ie = index; Bvar = toNat i }
        | Has "sort" l -> ExprEntry.Sort { Ie = index; Sort = toNat l }
        | Has "const" c -> ExprEntry.Const { Ie = index; Const = { Name = nat "name" c; Us = nats "us" c } }
        | Has "app" a -> ExprEntry.App { Ie = index; App = { Fn = nat "fn" a; Arg = nat "arg" a } }
        | Has "lam" l ->
            ExprEntry.Lam
                { Ie = index
                  Lam =
                    { Name = nat "name" l
                      Type = nat "type" l
                      Body = nat "body" l
                      BinderInfo = readBinderInfo l } }
        | Has "forallE" p ->
            ExprEntry.ForallE
                { Ie = index
                  ForallE =
                    { Name = nat "name" p
                      Type = nat "type" p
                      Body = nat "body" p
                      BinderInfo = readBinderInfo p } }
        | Has "letE" l ->
            ExprEntry.LetE
                { Ie = index
                  LetE =
                    { Name = nat "name" l
                      Type = nat "type" l
                      Value = nat "value" l
                      Body = nat "body" l
                      Nondep = flag "nondep" l } }
        | Has "proj" p ->
            ExprEntry.Proj
                { Ie = index
                  Proj =
                    { TypeName = nat "typeName" p
                      Idx = nat "idx" p
                      Struct = nat "struct" p } }
        | Has "natVal" n -> ExprEntry.NatLit { Ie = index; NatVal = n.GetString() }
        | Has "strVal" s -> ExprEntry.StrLit { Ie = index; StrVal = s.GetString() }
        | Has "mdata" m ->
            let data = Map [ for p in (field "data" m).EnumerateObject() -> p.Name, p.Value.GetString() ]
            ExprEntry.MData { Ie = index; Mdata = { Data = data; Expr = nat "expr" m } }
        | _ -> failwith "unknown kind of expression"

    let private readInductiveVal json : InductiveVal =
        { Name = nat "name" json
          LevelParams = nats "levelParams" json
          Type = nat "type" json
          NumParams = nat "numParams" json
          NumIndices = nat "numIndices" json
          All = nats "all" json
          Ctors = nats "ctors" json
          NumNested = nat "numNested" json
          IsRec = flag "isRec" json
          IsReflexive = flag "isReflexive" json
          IsUnsafe = flag "isUnsafe" json }

    let private readConstructorVal json : ConstructorVal =
        { Name = nat "name" json
          LevelParams = nats "levelParams" json
          Type = nat "type" json
          Induct = nat "induct" json
          Cidx = nat "cidx" json
          NumParams = nat "numParams" json
          NumFields = nat "numFields" json
          IsUnsafe = flag "isUnsafe" json }

    let private readRecursorRule json : RecursorRule =
        { Ctor = nat "ctor" json
          Nfields = nat "nfields" json
          Rhs = nat "rhs" json }

    let private readRecursorVal json : RecursorVal =
        { Name = nat "name" json
          LevelParams = nats "levelParams" json
          Type = nat "type" json
          All = nats "all" json
          NumParams = nat "numParams" json
          NumIndices = nat "numIndices" json
          NumMotives = nat "numMotives" json
          NumMinors = nat "numMinors" json
          Rules = field "rules" json |> toList readRecursorRule
          K = flag "k" json
          IsUnsafe = flag "isUnsafe" json }

    let private readConstant json =
        match json with
        | Has "axiom" a ->
            ConstantEntry.Axiom
                { Axiom =
                    { Name = nat "name" a
                      LevelParams = nats "levelParams" a
                      Type = nat "type" a
                      IsUnsafe = flag "isUnsafe" a } }
        | Has "def" d ->
            ConstantEntry.Definition
                { Def =
                    { Name = nat "name" d
                      LevelParams = nats "levelParams" d
                      Type = nat "type" d
                      Value = nat "value" d
                      Hints = readHints d
                      Safety = readSafety d
                      All = nats "all" d } }
        | Has "opaque" o ->
            ConstantEntry.Opaque
                { Opaque =
                    { Name = nat "name" o
                      LevelParams = nats "levelParams" o
                      Type = nat "type" o
                      Value = nat "value" o
                      All = nats "all" o
                      IsUnsafe = flag "isUnsafe" o } }
        | Has "thm" t ->
            ConstantEntry.Theorem
                { Thm =
                    { Name = nat "name" t
                      LevelParams = nats "levelParams" t
                      Type = nat "type" t
                      Value = nat "value" t
                      All = nats "all" t } }
        | Has "quot" q ->
            ConstantEntry.Quotient
                { Quot =
                    { Name = nat "name" q
                      LevelParams = nats "levelParams" q
                      Type = nat "type" q
                      Kind = readQuotKind q } }
        | Has "inductive" i ->
            ConstantEntry.Inductive
                { Inductive =
                    { Types = field "types" i |> toList readInductiveVal
                      Ctors = field "ctors" i |> toList readConstructorVal
                      Recs = field "recs" i |> toList readRecursorVal } }
        | _ -> failwith "unknown kind of item"

    let private readItem json =
        match json with
        | Has "meta" m -> ExportItem.Metadata { Meta = readMetadata m }
        | Has "in" i -> ExportItem.Name(readName (toNat i) json)
        | Has "il" i -> ExportItem.Level(readLevel (toNat i) json)
        | Has "ie" i -> ExportItem.Expr(readExpr (toNat i) json)
        | _ -> ExportItem.Constant(readConstant json)

    let private readLine lineNumber (line: string) =
        try
            use document = JsonDocument.Parse line
            readItem document.RootElement
        with e ->
            raise (InvalidDataException(sprintf "Invalid export item on line %d: %s" lineNumber e.Message, e))

    /// Lazily reads an export in NDJSON format, with one item per line. Blank lines are skipped.
    /// The stream is read as the sequence is enumerated, so it must stay open until then and
    /// the sequence can only be enumerated once. The stream is left open.
    /// Enumeration raises InvalidDataException, giving the line number, if a line is not a valid item.
    let readSeq (stream: Stream) : ExportItem seq =
        seq {
            use reader = new StreamReader(stream, Encoding.UTF8, true, 4096, true)
            let lineNumber = ref 0

            while not reader.EndOfStream do
                let line = reader.ReadLine()
                lineNumber.Value <- lineNumber.Value + 1

                if not (String.IsNullOrWhiteSpace line) then
                    readLine lineNumber.Value line
        }

    /// Reads a whole export in NDJSON format into memory, with one item per line. Blank lines are skipped.
    /// The stream is read to its end and left open.
    /// Raises InvalidDataException, giving the line number, if a line is not a valid item.
    let read (stream: Stream) : ExportFile = readSeq stream |> List.ofSeq
