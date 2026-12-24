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
