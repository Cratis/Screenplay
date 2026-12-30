// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Diagnostics;

/// <summary>
/// Holds the stable codes every <see cref="Diagnostic"/> is identified by.
/// </summary>
/// <remarks>
/// A code is the only part of a diagnostic a consumer can rely on. Message text is written for a reader and gets
/// reworded whenever a clearer wording is found, so anything matching on it breaks on a copy edit - which is why
/// every diagnostic the compiler produces carries one of these.
/// <para>
/// The prefix is <c>PLAY</c>, after the <c>.play</c> documents this compiler reads. It deliberately shares nothing
/// with the <c>SP</c> codes Cratis Arc reports while <em>generating</em> a document: the two run one after the
/// other and their diagnostics land in one log, so a reader seeing <c>PLAY0034</c> beside <c>SP0034</c> can tell
/// at a glance which tool said it.
/// </para>
/// <para>
/// Codes are permanent. A number is never reused and never renumbered, and a code that is retired leaves its
/// number behind as a gap rather than closing the sequence up - a consumer suppresses and groups on a code, so
/// handing a retired number to something else would silently change what an existing suppression means. New codes
/// are appended at the end of the sequence whatever they are about, because the number says when a code was added
/// rather than where it belongs.
/// </para>
/// </remarks>
public static class DiagnosticCodes
{
    /// <summary>Malformed, duplicate or inapplicable action subject clause.</summary>
    [DiagnosticHint("Remove the subject clause from non-actions; on an action, use at most one 'for item' or 'for screen' before any inline 'label'.")]
    public const string InvalidActionSubjectClause = "PLAY0817";

    /// <summary>The inferred subject of an action without an authored clause.</summary>
    public const string InferredActionSubject = "PLAY0818";

    /// <summary>An inferred action subject differs from legacy row-name matching.</summary>
    public const string ChangedActionSubject = "PLAY0819";

    /// <summary>Several declared keys are eligible for an action input.</summary>
    public const string AmbiguousActionInputBinding = "PLAY0820";

    /// <summary>A guarded screen action cannot obtain an item from a collection.</summary>
    public const string UnsupportedActionSubjectContext = "PLAY0821";

    /// <summary>Malformed, duplicate or empty action presentation value.</summary>
    public const string InvalidActionPresentation = "PLAY1166";

    // The document and its top level.

    /// <summary>
    /// A line at the top level of a document opens with a word nothing at that level is declared by.
    /// </summary>
    [DiagnosticHint("Use the root declaration this compiler entry point expects, or in an application document move the line into a module or feature that accepts it.")]
    public const string UnknownTopLevelConstruct = "PLAY0001";

    /// <summary>
    /// A <c>domain</c> line is not <c>domain &lt;Qualified.Name&gt;</c>.
    /// </summary>
    public const string InvalidDomainDeclaration = "PLAY0002";

    /// <summary>
    /// A document declares a domain more than once, and a document has at most one.
    /// </summary>
    public const string DuplicateDomain = "PLAY0003";

    /// <summary>
    /// <c>domain</c> is declared after another construct, and it names what the whole document is about.
    /// </summary>
    public const string DomainNotFirst = "PLAY0004";

    /// <summary>
    /// An <c>import</c> line is not <c>import &lt;Qualified.Name&gt;</c>.
    /// </summary>
    [DiagnosticHint("Write 'import <Qualified.Name>', or for a public contract 'import <Qualified.Name> from \"<origin>\"' with a nonblank origin.")]
    public const string InvalidImportDeclaration = "PLAY0005";

    /// <summary>
    /// A line is indented with tabs, and Screenplay decides nesting from spaces.
    /// </summary>
    public const string TabIndentation = "PLAY0006";

    // Concepts.

    /// <summary>
    /// A <c>concept</c> line is not <c>concept &lt;Name&gt; : &lt;Type&gt;</c>.
    /// </summary>
    public const string InvalidConceptDeclaration = "PLAY0007";

    /// <summary>
    /// A concept is declared over a primitive the language does not have.
    /// </summary>
    public const string UnknownPrimitiveType = "PLAY0008";

    /// <summary>
    /// A value of an enumeration concept is not an identifier.
    /// </summary>
    public const string InvalidEnumerationValue = "PLAY0009";

    /// <summary>
    /// A line in a concept body opens with a word a concept declares nothing by.
    /// </summary>
    public const string UnknownConceptDirective = "PLAY0010";

    /// <summary>
    /// A value of an enumeration is called <c>validate</c>, which the concept body reads as an empty validate block.
    /// </summary>
    public const string ValidateReadAsEnumerationBlock = "PLAY0011";

    /// <summary>
    /// A concept gives the reason for an attribute it does not carry.
    /// </summary>
    public const string AttributeReasonWithoutAttribute = "PLAY0012";

    /// <summary>
    /// A concept gives the reason for one attribute more than once.
    /// </summary>
    public const string DuplicateAttributeReason = "PLAY0013";

    // Types.

    /// <summary>
    /// A <c>type</c> line is not <c>type &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidTypeDeclaration = "PLAY0014";

    /// <summary>
    /// A type declares no properties, and a type is the properties it holds.
    /// </summary>
    public const string TypeWithoutProperties = "PLAY0015";

    /// <summary>
    /// A property line is not <c>&lt;name&gt; &lt;Type&gt;</c>.
    /// </summary>
    public const string InvalidPropertyDeclaration = "PLAY0016";

    /// <summary>
    /// A property outside a command is marked as the identifier, which only a command property can be.
    /// </summary>
    public const string IdentifierOutsideCommand = "PLAY0017";

    // Events.

    /// <summary>
    /// An <c>event</c> line is not <c>event &lt;Name&gt;</c>.
    /// </summary>
    [DiagnosticHint("Write '[public] event <Name> [generation <N>] [from \"<origin>\"]', with a nonblank origin whenever 'from' is present.")]
    public const string InvalidEventDeclaration = "PLAY0018";

    /// <summary>
    /// A property of an event is marked as the identifier, and an event never carries its event source id.
    /// </summary>
    public const string IdentifierOnEventProperty = "PLAY0019";

    /// <summary>
    /// A property called <c>tag</c> is read by the event body as a static tag rather than as a property.
    /// </summary>
    public const string TagPropertyReadAsTag = "PLAY0020";

    // Modules, features, slices and layouts.

    /// <summary>
    /// A <c>module</c> line is not <c>module &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidModuleDeclaration = "PLAY0021";

    /// <summary>
    /// A line in a module body opens with a word a module declares nothing by.
    /// </summary>
    public const string UnknownModuleDirective = "PLAY0022";

    /// <summary>
    /// A <c>feature</c> line is not <c>feature &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidFeatureDeclaration = "PLAY0023";

    /// <summary>
    /// A line in a feature body opens with a word a feature declares nothing by.
    /// </summary>
    public const string UnknownFeatureDirective = "PLAY0024";

    /// <summary>
    /// A slot declared by a layout, screen template or dialog template is not an identifier optionally followed by <c>contributes</c>.
    /// </summary>
    public const string InvalidLayoutSlotName = "PLAY0025";

    /// <summary>
    /// A line in a layout, screen template or dialog template body opens a block none of them declares anything by.
    /// </summary>
    public const string UnknownLayoutDirective = "PLAY0026";

    /// <summary>
    /// A <c>slice</c> line is not <c>slice &lt;Type&gt; &lt;Name&gt;</c>.
    /// </summary>
    [DiagnosticHint("Use 'slice <Type> <Name>' with a valid slice type, and keep a 'direction inbound' or 'direction outbound' line only once and only in a Translate slice.")]
    public const string InvalidSliceDeclaration = "PLAY0027";

    /// <summary>
    /// A slice is declared with a type the language does not have.
    /// </summary>
    [DiagnosticHint("Use StateChange, StateView, Automation or Translate as the slice type.")]
    public const string UnknownSliceType = "PLAY0028";

    /// <summary>
    /// A line in a slice body opens with a word a slice declares nothing by.
    /// </summary>
    public const string UnknownSliceDirective = "PLAY0029";

    // Personas.

    /// <summary>
    /// A <c>persona</c> line is not <c>persona &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidPersonaDeclaration = "PLAY0030";

    /// <summary>
    /// A policy line in a persona body is not <c>policy &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidPersonaPolicyReference = "PLAY0031";

    /// <summary>
    /// A line in a persona body opens with a word a persona declares nothing by.
    /// </summary>
    public const string UnknownPersonaDirective = "PLAY0032";

    // Commands.

    /// <summary>
    /// A <c>command</c> line is not <c>command &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidCommandDeclaration = "PLAY0033";

    /// <summary>
    /// A line in a command body opens with a word a command declares nothing by.
    /// </summary>
    [DiagnosticHint("Correct the property declaration or command directive, and put a misplaced validation predicate under 'validate' as '<property> <predicate>'.")]
    public const string UnknownCommandDirective = "PLAY0034";

    /// <summary>
    /// No longer reported. A handler may declare unconditional <c>produces</c> as its result contract. Retained for compatibility.
    /// </summary>
    [DiagnosticReservation(DiagnosticSeverity.Error, retired: true)]
    public const string CommandWithProducesAndHandler = "PLAY0035";

    /// <summary>
    /// A command marks more than one property as its identifier.
    /// </summary>
    public const string DuplicateCommandIdentifier = "PLAY0036";

    /// <summary>
    /// A <c>concurrency</c> line carries anything beyond the keyword.
    /// </summary>
    [DiagnosticHint("Write 'concurrency' alone on its line and indent its dimensions beneath it.")]
    public const string InvalidConcurrencyDeclaration = "PLAY0037";

    /// <summary>
    /// A command declares more than one concurrency block, and a command has at most one.
    /// </summary>
    [DiagnosticHint("Keep one 'concurrency' block in the command and move the dimensions of the others into it.")]
    public const string DuplicateConcurrencyBlock = "PLAY0038";

    /// <summary>
    /// A line in a concurrency block names a dimension the block does not have.
    /// </summary>
    [DiagnosticHint("Write only 'eventSource', 'sourceType <Name>', 'streamType <Name>', 'streamId <Name>' or 'events <EventType>[, <EventType>]*' inside a concurrency block.")]
    public const string UnknownConcurrencyDimension = "PLAY0039";

    /// <summary>
    /// A dimension of a concurrency block is not written the way that dimension is written.
    /// </summary>
    [DiagnosticHint("Write 'eventSource' alone, 'sourceType <Name>', 'streamType <Name>' or 'streamId <Name>' with one identifier, or 'events <EventType>[, <EventType>]*'.")]
    public const string InvalidConcurrencyDimension = "PLAY0040";

    /// <summary>
    /// A concurrency block states one dimension more than once.
    /// </summary>
    [DiagnosticHint("State each concurrency dimension once and remove the repeat.")]
    public const string DuplicateConcurrencyDimension = "PLAY0041";

    /// <summary>
    /// A <c>produces</c> line is neither <c>produces &lt;EventType&gt;</c> nor <c>produces when &lt;condition&gt;</c>.
    /// </summary>
    [DiagnosticHint("Write 'produces <EventType>', or 'produces when <condition>' with the event name on the next indented line.")]
    public const string InvalidProducesDeclaration = "PLAY0042";

    /// <summary>
    /// A <c>produces when</c> condition is followed by no event to produce.
    /// </summary>
    [DiagnosticHint("Indent the event name on the line below 'produces when <condition>'.")]
    public const string ProducesWhenWithoutEvent = "PLAY0043";

    /// <summary>
    /// A mapping line is not <c>&lt;property&gt; = &lt;source&gt;</c>.
    /// </summary>
    [DiagnosticArgumentDefinitions("text:text;The authored mapping line that could not be read.")]
    [DiagnosticHint("Write '<property> = <source>' in the enclosing mapping block, or '<property> <Type> = <source>' for an inline event field, with a source that block accepts.")]
    public const string InvalidPropertyMapping = "PLAY0044";

    /// <summary>
    /// A handler names neither a <c>file</c> nor an inline code block.
    /// </summary>
    public const string HandlerWithoutImplementation = "PLAY0045";

    /// <summary>
    /// A line in a handler body opens with a word a handler declares nothing by.
    /// </summary>
    public const string UnknownHandlerDirective = "PLAY0046";

    // Queries.

    /// <summary>
    /// A <c>query</c> line is not <c>query &lt;Name&gt; =&gt; [observable] &lt;ReadModel&gt;</c>.
    /// </summary>
    public const string InvalidQueryDeclaration = "PLAY0047";

    /// <summary>
    /// A line in a query body opens with a word a query declares nothing by.
    /// </summary>
    public const string UnknownQueryDirective = "PLAY0048";

    /// <summary>
    /// A <c>by</c> or <c>filter</c> parameter is not <c>&lt;keyword&gt; &lt;name&gt; &lt;Type&gt; [from &lt;source&gt;]</c>.
    /// </summary>
    public const string InvalidQueryParameter = "PLAY0049";

    /// <summary>
    /// A <c>performer</c> line carries anything beyond the keyword.
    /// </summary>
    public const string InvalidPerformerDeclaration = "PLAY0050";

    /// <summary>
    /// A query declares more than one performer, and a query has at most one.
    /// </summary>
    public const string DuplicatePerformer = "PLAY0051";

    /// <summary>
    /// A performer names neither a <c>file</c> nor an inline code block.
    /// </summary>
    public const string PerformerWithoutImplementation = "PLAY0052";

    /// <summary>
    /// A line in a performer body opens with a word a performer declares nothing by.
    /// </summary>
    public const string UnknownPerformerDirective = "PLAY0053";

    // Projections.

    /// <summary>
    /// A projection document holds a top level line that does not open a <c>projection</c>.
    /// </summary>
    [DiagnosticHint("Start every top-level line of a projection document with 'projection <Name>'.")]
    public const string ExpectedProjection = "PLAY0054";

    /// <summary>
    /// A projection document declares no projection at all.
    /// </summary>
    public const string ProjectionDocumentWithoutProjection = "PLAY0055";

    /// <summary>
    /// A <c>projection</c> line is not <c>projection &lt;Name&gt; [=&gt; &lt;ReadModel&gt;]</c>.
    /// </summary>
    public const string InvalidProjectionDeclaration = "PLAY0056";

    /// <summary>
    /// A projection declares no directives, so it builds nothing.
    /// </summary>
    public const string EmptyProjection = "PLAY0057";

    /// <summary>
    /// A line in a projection body opens with a word a projection declares nothing by.
    /// </summary>
    public const string UnknownProjectionDirective = "PLAY0058";

    /// <summary>
    /// A projection declares more than one key.
    /// </summary>
    [DiagnosticHint("Declare one 'key' directive in the projection and remove the extra.")]
    public const string DuplicateProjectionKey = "PLAY0059";

    /// <summary>
    /// A <c>from</c> block declares more than one key.
    /// </summary>
    [DiagnosticHint("Declare one 'key' directive in the 'from' block and remove the extra.")]
    public const string DuplicateFromKey = "PLAY0060";

    /// <summary>
    /// A <c>from</c> line names no event to read from.
    /// </summary>
    public const string FromWithoutEvent = "PLAY0061";

    /// <summary>
    /// An event reference is not a name the language can read as one.
    /// </summary>
    public const string InvalidEventReference = "PLAY0062";

    /// <summary>
    /// A <c>join</c> line is not <c>join &lt;property&gt; on &lt;key&gt;</c>.
    /// </summary>
    public const string InvalidJoinDeclaration = "PLAY0063";

    /// <summary>
    /// A join block holds a line that is not <c>with &lt;EventType&gt;</c>.
    /// </summary>
    public const string JoinWithoutEvent = "PLAY0064";

    /// <summary>
    /// A <c>children</c> line is not <c>children &lt;collection&gt; identified by &lt;key&gt;</c>.
    /// </summary>
    public const string InvalidChildrenDeclaration = "PLAY0065";

    /// <summary>
    /// A <c>nested</c> line is not <c>nested &lt;property&gt;</c>.
    /// </summary>
    public const string InvalidNestedDeclaration = "PLAY0066";

    /// <summary>
    /// A nested block reads from no event, so nothing ever fills it.
    /// </summary>
    public const string NestedBlockWithoutFrom = "PLAY0067";

    /// <summary>
    /// A <c>remove</c> line is neither <c>remove with &lt;EventType&gt;</c> nor <c>remove via join on &lt;EventType&gt;</c>.
    /// </summary>
    public const string InvalidRemoveDeclaration = "PLAY0068";

    /// <summary>
    /// A remove block holds a line other than <c>parent</c>.
    /// </summary>
    public const string UnknownRemoveDirective = "PLAY0069";

    /// <summary>
    /// A <c>clear</c> line is not <c>clear with &lt;EventType&gt;</c>.
    /// </summary>
    public const string InvalidClearDeclaration = "PLAY0070";

    /// <summary>
    /// <c>clear with</c> is written where there is nothing to clear.
    /// </summary>
    public const string ClearWithOutsideNestedBlock = "PLAY0071";

    /// <summary>
    /// A part of a composite key is not <c>&lt;property&gt; = &lt;expression&gt;</c>.
    /// </summary>
    public const string InvalidCompositeKeyPart = "PLAY0072";

    /// <summary>
    /// A composite key part is a template expression, which a key cannot be.
    /// </summary>
    public const string TemplateInCompositeKey = "PLAY0073";

    /// <summary>
    /// A composite key declares no parts.
    /// </summary>
    public const string EmptyCompositeKey = "PLAY0074";

    /// <summary>
    /// A mapping line in a projection is not one the language can read.
    /// </summary>
    [DiagnosticArgumentDefinitions("text:text;The authored projection mapping line that could not be read.")]
    public const string InvalidProjectionMapping = "PLAY0075";

    // Captures.

    /// <summary>
    /// A capture document holds a top level line that does not open a <c>capture</c>.
    /// </summary>
    [DiagnosticHint("Start every top-level line of a capture document with 'capture <Name>'.")]
    public const string ExpectedCapture = "PLAY0076";

    /// <summary>
    /// A capture document declares no capture at all.
    /// </summary>
    public const string CaptureDocumentWithoutCapture = "PLAY0077";

    /// <summary>
    /// A <c>capture</c> line is not <c>capture &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidCaptureDeclaration = "PLAY0078";

    /// <summary>
    /// A line in a capture body opens with a word a capture declares nothing by.
    /// </summary>
    public const string UnknownCaptureDirective = "PLAY0079";

    /// <summary>
    /// A map entry is not <c>&lt;property&gt; = &lt;source&gt; [translate]</c>.
    /// </summary>
    public const string InvalidMapEntry = "PLAY0080";

    /// <summary>
    /// A translation is not <c>"&lt;source&gt;" =&gt; &lt;target&gt;</c>.
    /// </summary>
    public const string InvalidTranslation = "PLAY0081";

    /// <summary>
    /// A <c>split</c> line is not <c>split &lt;property&gt; by "&lt;separator&gt;"</c>.
    /// </summary>
    public const string InvalidSplitDeclaration = "PLAY0082";

    /// <summary>
    /// A target of a split is not a property path.
    /// </summary>
    public const string InvalidSplitTarget = "PLAY0083";

    /// <summary>
    /// An <c>append</c> line is not <c>append &lt;EventType&gt;</c>.
    /// </summary>
    public const string InvalidAppendDeclaration = "PLAY0084";

    /// <summary>
    /// A line in an append body opens with a word an append declares nothing by.
    /// </summary>
    public const string UnknownAppendDirective = "PLAY0085";

    /// <summary>
    /// A <c>when</c> line names no trigger.
    /// </summary>
    public const string WhenWithoutTrigger = "PLAY0086";

    /// <summary>
    /// A <c>when</c> clause is not one of the shapes a trigger is written in.
    /// </summary>
    public const string InvalidWhenClause = "PLAY0087";

    /// <summary>
    /// A value transition is not <c>when &lt;Path&gt; from &lt;value&gt; to &lt;value&gt;</c>.
    /// </summary>
    public const string InvalidWhenTransitionClause = "PLAY0088";

    /// <summary>
    /// A <c>when</c> clause combines properties with both <c>and</c> and <c>or</c>.
    /// </summary>
    public const string MixedWhenCombinators = "PLAY0089";

    /// <summary>
    /// A <c>when</c> combinator is followed by no property.
    /// </summary>
    public const string WhenCombinatorWithoutProperty = "PLAY0090";

    /// <summary>
    /// A line in a children or nested block is neither <c>map</c> nor <c>append</c>.
    /// </summary>
    public const string UnknownCaptureBlockDirective = "PLAY0091";

    // Specifications.

    /// <summary>
    /// A specification document holds a top level line that does not open a <c>specification</c>.
    /// </summary>
    [DiagnosticHint("Start every top-level line of a specification document with 'specification <Name>'.")]
    public const string ExpectedSpecification = "PLAY0092";

    /// <summary>
    /// A specification document declares no specification at all.
    /// </summary>
    public const string SpecificationDocumentWithoutSpecification = "PLAY0093";

    /// <summary>
    /// A <c>specification</c> line is not <c>specification &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidSpecificationDeclaration = "PLAY0094";

    /// <summary>
    /// A line in a specification body opens with a word a specification declares nothing by.
    /// </summary>
    public const string UnknownSpecificationDirective = "PLAY0095";

    /// <summary>
    /// A <c>when</c> line is not <c>when &lt;CommandType&gt;</c>.
    /// </summary>
    public const string InvalidSpecificationWhen = "PLAY0096";

    /// <summary>
    /// A specification issues more than one command, and a specification is one example.
    /// </summary>
    public const string DuplicateSpecificationWhen = "PLAY0097";

    /// <summary>
    /// A <c>then error</c> line is neither <c>then error</c> nor <c>then error "&lt;reason&gt;"</c>.
    /// </summary>
    public const string InvalidThenError = "PLAY0098";

    /// <summary>
    /// A <c>given readmodel</c> or <c>then readmodel</c> line does not name a read model type.
    /// </summary>
    public const string InvalidReadModelStep = "PLAY0099";

    /// <summary>
    /// A <c>given</c> or <c>then</c> line does not name an event type.
    /// </summary>
    public const string InvalidEventStep = "PLAY0100";

    /// <summary>
    /// A value a specification step states is not <c>&lt;property&gt; = &lt;value&gt;</c>.
    /// </summary>
    [DiagnosticArgumentDefinitions("text:text;The authored mapping line or concrete value that could not be read.")]
    [DiagnosticExample("name = \"Ada Lovelace\"\nquantity = 3")]
    public const string InvalidSpecificationValue = "PLAY0101";

    // Screens.

    /// <summary>
    /// A <c>screen</c> line is not <c>screen &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidScreenDeclaration = "PLAY0102";

    /// <summary>
    /// A line in a screen body opens with a word a screen declares nothing by.
    /// </summary>
    [DiagnosticHint("Correct the screen directive or binding at the reported location, remove unsupported modifiers, and make a toolbar item with 'choose' resolve to a single command.")]
    public const string UnknownScreenDirective = "PLAY0103";

    /// <summary>
    /// A <c>data</c> line is not <c>data &lt;ReadModel&gt; via query &lt;Query&gt; [by &lt;param&gt;]</c>.
    /// </summary>
    [DiagnosticExample("data LoanView[] via query ListLoans\ndata LoanView via query GetLoan by loanId")]
    public const string InvalidDataDirective = "PLAY0104";

    /// <summary>
    /// An <c>action</c> line is not <c>action &lt;Command&gt;</c>.
    /// </summary>
    public const string InvalidActionDirective = "PLAY0105";

    /// <summary>
    /// A line in an action body is neither <c>label</c> nor <c>navigate to</c>.
    /// </summary>
    public const string UnknownActionDirective = "PLAY0106";

    /// <summary>
    /// A navigation is not <c>navigate to &lt;Screen&gt; [by &lt;param&gt;]</c>.
    /// </summary>
    public const string InvalidNavigation = "PLAY0107";

    /// <summary>
    /// A line under a screen layout does not name a slot.
    /// </summary>
    public const string InvalidScreenLayoutSlot = "PLAY0108";

    /// <summary>
    /// A <c>title</c> line is not <c>title "&lt;text&gt;"</c>.
    /// </summary>
    public const string InvalidTitleDirective = "PLAY0109";

    /// <summary>
    /// A line in a table body is neither <c>column</c> nor <c>on row-click navigate to</c>.
    /// </summary>
    public const string UnknownTableDirective = "PLAY0110";

    /// <summary>
    /// A line in a summary body is not <c>field &lt;property&gt; label "&lt;text&gt;"</c>.
    /// </summary>
    public const string UnknownSummaryDirective = "PLAY0111";

    // Policies and authorization.

    /// <summary>
    /// A <c>policy</c> line is not <c>policy &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidPolicyDeclaration = "PLAY0112";

    /// <summary>
    /// A line in a policy body is neither <c>require</c> nor an inline code block.
    /// </summary>
    public const string UnknownPolicyDirective = "PLAY0113";

    /// <summary>
    /// A policy states nothing it requires of the caller.
    /// </summary>
    public const string PolicyWithoutRequirement = "PLAY0114";

    /// <summary>
    /// A policy condition holds a token the language has no reading for.
    /// </summary>
    public const string UnexpectedTokenInPolicyCondition = "PLAY0115";

    /// <summary>
    /// A policy requirement states no condition.
    /// </summary>
    public const string ExpectedPolicyCondition = "PLAY0116";

    /// <summary>
    /// A group opened in a policy condition is never closed.
    /// </summary>
    public const string UnclosedPolicyConditionGroup = "PLAY0117";

    /// <summary>
    /// A <c>role</c> requirement names no role.
    /// </summary>
    public const string ExpectedRoleName = "PLAY0118";

    /// <summary>
    /// A <c>claim</c> requirement names no claim.
    /// </summary>
    public const string ExpectedClaimName = "PLAY0119";

    /// <summary>
    /// A claim requirement does not say what the claim is matched against.
    /// </summary>
    public const string ExpectedClaimMatches = "PLAY0120";

    /// <summary>
    /// A claim match states nothing to match the claim to.
    /// </summary>
    public const string ExpectedClaimMatchTarget = "PLAY0121";

    /// <summary>
    /// An <c>authorize</c> clause names no policy.
    /// </summary>
    public const string AuthorizeWithoutPolicy = "PLAY0122";

    /// <summary>
    /// A policy is referred to by something that is not a policy name.
    /// </summary>
    public const string InvalidPolicyReference = "PLAY0123";

    // Authentication.

    /// <summary>
    /// An <c>authentication</c> line carries anything beyond the keyword.
    /// </summary>
    public const string InvalidAuthenticationDeclaration = "PLAY0124";

    /// <summary>
    /// A document declares more than one authentication block, and a document has at most one.
    /// </summary>
    public const string DuplicateAuthentication = "PLAY0125";

    /// <summary>
    /// A <c>provider</c> line is not <c>provider &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidProviderDeclaration = "PLAY0126";

    /// <summary>
    /// Retired: an authentication provider with a configuration body is reported as PLAY0183.
    /// </summary>
    [DiagnosticReservation(DiagnosticSeverity.Error, retired: true)]
    public const string InvalidProviderSetting = "PLAY0127";

    // Event seeding.

    /// <summary>
    /// A <c>seed</c> line carries anything beyond the keyword.
    /// </summary>
    public const string InvalidSeedDeclaration = "PLAY0128";

    /// <summary>
    /// A seed group is not <c>for "&lt;event source id&gt;"</c>.
    /// </summary>
    public const string InvalidSeedGroup = "PLAY0129";

    /// <summary>
    /// A line in a seed group does not name an event type.
    /// </summary>
    public const string InvalidSeedEvent = "PLAY0130";

    /// <summary>
    /// A value a seeded event carries is not <c>&lt;property&gt; = &lt;value&gt;</c>.
    /// </summary>
    public const string InvalidSeedPropertyAssignment = "PLAY0131";

    // Constraints.

    /// <summary>
    /// A <c>constraint</c> line is not <c>constraint &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidConstraintDeclaration = "PLAY0132";

    /// <summary>
    /// A constraint states nothing it holds the application to.
    /// </summary>
    public const string ConstraintWithoutRule = "PLAY0133";

    /// <summary>
    /// A line in a constraint body is not one the language can read.
    /// </summary>
    public const string InvalidConstraintBody = "PLAY0134";

    /// <summary>
    /// A constraint states more than one rule, and a constraint states one.
    /// </summary>
    public const string DuplicateConstraintBody = "PLAY0135";

    // Reactions.

    /// <summary>
    /// A <c>reaction</c> line is not <c>reaction &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidReactionDeclaration = "PLAY0136";

    /// <summary>
    /// A line in a reaction body is not a trigger the language reads.
    /// </summary>
    public const string InvalidReactionTrigger = "PLAY0137";

    /// <summary>
    /// A reaction states no trigger, so nothing ever sets it off.
    /// </summary>
    public const string ReactionWithoutTrigger = "PLAY0138";

    /// <summary>
    /// Retired: never reported; the number remains reserved.
    /// </summary>
    [DiagnosticReservation(DiagnosticSeverity.Error, retired: true)]
    public const string UnknownReactionTriggerDirective = "PLAY0139";

    // Validation rules.

    /// <summary>
    /// A <c>validate</c> line is neither <c>validate</c> nor <c>validate csharp</c>.
    /// </summary>
    public const string InvalidValidateDeclaration = "PLAY0140";

    /// <summary>
    /// A validation rule is not one the language can read.
    /// </summary>
    [DiagnosticExample("name not empty message \"Name is required\"\nquantity > 0 message \"Quantity must be positive\"")]
    [DiagnosticHint("Use 'not empty', 'min', 'max', a comparison (==, !=, >, >=, < or <=), 'length ==', 'matches', 'contains', 'not contains', 'starts with', 'ends with', 'decimals <=', 'all >', 'all >=', 'checksum' or 'rule <Name>'.")]
    public const string InvalidValidationRule = "PLAY0141";

    /// <summary>
    /// A validation rule names a rule the language does not have.
    /// </summary>
    [DiagnosticHint("Use a rule the language has: 'not empty', 'max', 'min', 'matches', 'contains', 'not contains', 'starts with', 'ends with', 'length ==', 'decimals <=', 'all >', 'all >=', a comparison ('>', '>=', '<', '<=', '==', '!='), 'checksum' or 'rule <Name>'.")]
    public const string UnknownValidationRule = "PLAY0142";

    /// <summary>
    /// A <c>rule</c> line does not name the rule with an identifier.
    /// </summary>
    public const string InvalidRuleName = "PLAY0143";

    /// <summary>
    /// A named rule names neither a <c>file</c> nor an inline code block.
    /// </summary>
    public const string UnknownRuleImplementationDirective = "PLAY0144";

    // Descriptions and tags.

    /// <summary>
    /// A <c>description</c> line is not <c>description "&lt;text&gt;"</c>.
    /// </summary>
    [DiagnosticHint("Write 'description \"<text>\"', or a description block holding text.")]
    public const string InvalidDescription = "PLAY0145";

    /// <summary>
    /// A fenced description holds no text.
    /// </summary>
    [DiagnosticHint("Put text inside the fenced description block, or remove the block.")]
    public const string EmptyDescription = "PLAY0146";

    /// <summary>
    /// Something is described more than once, and a description is given once.
    /// </summary>
    [DiagnosticHint("Keep one description for each declaration and remove the other.")]
    public const string DuplicateDescription = "PLAY0147";

    /// <summary>
    /// A <c>tag</c> line carries no value.
    /// </summary>
    public const string TagWithoutValue = "PLAY0148";

    /// <summary>
    /// A tag value is neither an identifier, a string literal nor a context expression.
    /// </summary>
    public const string InvalidTagValue = "PLAY0149";

    // Expressions.

    /// <summary>
    /// A <c>literal</c> expression carries no value.
    /// </summary>
    public const string ExpectedLiteralValue = "PLAY0150";

    /// <summary>
    /// A $causedBy expression names a property the cause does not carry.
    /// </summary>
    [DiagnosticHint("Write '$causedBy.subject', '$causedBy.name' or '$causedBy.userName', with nothing after the member.")]
    public const string UnknownCausedByProperty = "PLAY0151";

    /// <summary>
    /// An expression is not one the language can read.
    /// </summary>
    public const string InvalidExpression = "PLAY0152";

    /// <summary>
    /// A $context path opens with a root the context does not have.
    /// </summary>
    public const string UnknownContextPath = "PLAY0153";

    /// <summary>
    /// A $context.causedBy path names a property the cause does not carry.
    /// </summary>
    public const string UnknownContextCausedByProperty = "PLAY0154";

    /// <summary>
    /// A $identity or $context.identity path names a property the caller identity does not carry.
    /// </summary>
    public const string UnknownContextIdentityProperty = "PLAY0155";

    /// <summary>
    /// A template expression is never closed.
    /// </summary>
    public const string UnterminatedTemplateExpression = "PLAY0156";

    /// <summary>
    /// An interpolation inside a template expression is never closed.
    /// </summary>
    public const string UnterminatedInterpolation = "PLAY0157";

    // Conditions.

    /// <summary>
    /// A condition holds a token the language has no reading for.
    /// </summary>
    public const string UnexpectedTokenInCondition = "PLAY0158";

    /// <summary>
    /// A condition is expected and nothing is written.
    /// </summary>
    public const string ExpectedCondition = "PLAY0159";

    /// <summary>
    /// A group opened in a condition is never closed.
    /// </summary>
    public const string UnclosedConditionGroup = "PLAY0160";

    /// <summary>
    /// A comparison states what is compared and not how.
    /// </summary>
    public const string ExpectedComparisonOperator = "PLAY0161";

    /// <summary>
    /// A comparison states nothing to compare against.
    /// </summary>
    public const string ExpectedComparisonValue = "PLAY0162";

    // Inline code.

    /// <summary>
    /// A construct opening an inline code block is followed by no fence.
    /// </summary>
    [DiagnosticHint("Use the fence the block requires: ```text for a description, or the expected registered language for inline code.")]
    public const string ExpectedCodeFence = "PLAY0163";

    /// <summary>
    /// An inline code block is never closed.
    /// </summary>
    public const string UnclosedCodeBlock = "PLAY0164";

    // Names the document does not resolve.

    /// <summary>
    /// A property names a type nothing in the document or its imports declares.
    /// </summary>
    [DiagnosticHint("Correct the reference to a type that position supports, declaring its shape locally when required, such as 'concept <Name> : Uuid' for a subject identity or stream id.")]
    public const string UnknownType = "PLAY0165";

    /// <summary>
    /// An event is referred to that nothing in the document or its imports declares.
    /// </summary>
    [DiagnosticHint("Declare the event with 'event <Name>' in this application or an import, or correct the name to a declared event.")]
    public const string UnknownEvent = "PLAY0166";

    /// <summary>
    /// A policy is referred to that nothing in the document declares.
    /// </summary>
    public const string UnknownPolicy = "PLAY0167";

    /// <summary>
    /// A concept and a type, or two of either, are declared under one name, or an inline event repeats a payload property name.
    /// </summary>
    [DiagnosticHint("Rename or remove the duplicate within its declaring scope, keeping one handler per command.")]
    public const string DuplicateDeclaration = "PLAY0168";

    /// <summary>
    /// An authentication block declares two providers under one name.
    /// </summary>
    public const string DuplicateProvider = "PLAY0169";

    /// <summary>
    /// A seed block seeds nothing.
    /// </summary>
    public const string EmptySeed = "PLAY0170";

    /// <summary>
    /// A concurrency block narrows nothing.
    /// </summary>
    [DiagnosticHint("Declare at least one dimension ('eventSource', 'sourceType', 'streamType', 'streamId' or 'events') in the concurrency block, or remove the block.")]
    public const string EmptyConcurrency = "PLAY0171";

    // A folder compiled as one application.

    /// <summary>
    /// Two files of a folder each declare something the application has at most one of.
    /// </summary>
    public const string RepeatedSingularDeclarationAcrossFiles = "PLAY0172";

    /// <summary>
    /// Two files of a folder declare the same name.
    /// </summary>
    [DiagnosticHint("Declare the name in one file of the folder; rename or remove the other declaration.")]
    public const string RepeatedDeclarationAcrossFiles = "PLAY0173";

    /// <summary>
    /// Two files of a folder describe the same thing differently, and the first description is kept.
    /// </summary>
    public const string ConflictingDescriptionAcrossFiles = "PLAY0174";

    // What a command or reaction trigger reads to decide.

    /// <summary>
    /// A <c>reads</c> line is not <c>reads &lt;ReadModel&gt; [as &lt;alias&gt;] [by &lt;value&gt;]</c>, or uses a reserved alias.
    /// </summary>
    [DiagnosticHint("Write 'reads <ReadModel> [as <alias>] [by <value>]' without 'as', 'by' or 'reads' as the alias; in a reaction trigger, write a value named 'reads' as '@reads'.")]
    public const string InvalidReadsDeclaration = "PLAY0175";

    /// <summary>
    /// No longer reported. Repeated reads without aliases are reported as <c>PLAY0410</c>. Retained for compatibility.
    /// </summary>
    [DiagnosticReservation(DiagnosticSeverity.Error, retired: true)]
    public const string DuplicateReads = "PLAY0176";

    /// <summary>
    /// A command or reaction trigger reads a read model no projection in the document produces.
    /// </summary>
    public const string UnknownReadModel = "PLAY0177";

    /// <summary>
    /// The <c>by</c> of a <c>reads</c> declaration does not name a property of the command.
    /// </summary>
    public const string UnknownReadsKey = "PLAY0178";

    // Rules about the whole artifact rather than one of its properties.

    /// <summary>
    /// A <c>require</c> rule carries no condition.
    /// </summary>
    [DiagnosticHint("Write 'require <condition>' with the condition on the same line.")]
    public const string InvalidRequirement = "PLAY0179";

    /// <summary>
    /// The body of a <c>require</c> rule holds something other than its <c>message</c>.
    /// </summary>
    [DiagnosticHint("Put only 'message \"<text>\"', 'message $strings.<key>' or one 'severity information', 'severity warning' or 'severity error' line in the body of a require rule.")]
    public const string UnknownRequirementDirective = "PLAY0180";

    /// <summary>
    /// A <c>require</c> operand is qualified by something the command does not read.
    /// </summary>
    public const string UnknownRequirementOperandSource = "PLAY0181";

    /// <summary>
    /// A <c>require</c> operand names neither a property of the artifact nor state it reads.
    /// </summary>
    public const string UnknownRequirementOperand = "PLAY0182";

    // How an application signs its users in.

    /// <summary>
    /// An authentication provider carries a configuration body, which belongs where the application runs.
    /// </summary>
    public const string ProviderWithConfiguration = "PLAY0183";

    // What an authorize requires.

    /// <summary>
    /// Tokens are left over after the requirement of an <c>authorize</c>.
    /// </summary>
    public const string UnexpectedTokenInAuthorize = "PLAY0184";

    /// <summary>
    /// A parenthesised group in an <c>authorize</c> is never closed.
    /// </summary>
    public const string UnclosedAuthorizeGroup = "PLAY0185";

    // Read models and the reducers that build them.

    /// <summary>
    /// A <c>readmodel</c> line is not <c>readmodel &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidReadModelDeclaration = "PLAY0186";

    /// <summary>
    /// A <c>reducer</c> line is not <c>reducer &lt;Name&gt; =&gt; &lt;ReadModel&gt;</c>.
    /// </summary>
    public const string InvalidReducerDeclaration = "PLAY0187";

    /// <summary>
    /// A line in a reducer body is not an <c>on &lt;EventType&gt;</c> rule.
    /// </summary>
    public const string InvalidReducerRule = "PLAY0188";

    /// <summary>
    /// A reducer declares no rule, so nothing it observes is stated.
    /// </summary>
    public const string ReducerWithoutRule = "PLAY0189";

    /// <summary>
    /// The body of a reducer rule holds something other than a description, a file or inline code.
    /// </summary>
    public const string UnknownReducerRuleDirective = "PLAY0190";

    /// <summary>
    /// More than one projection or reducer builds the same read model.
    /// </summary>
    [DiagnosticHint("Build each read model with either one projection or one reducer and remove the other builder.")]
    public const string ReadModelBuiltMoreThanOnce = "PLAY0191";

    /// <summary>
    /// A document declares the same read model more than once.
    /// </summary>
    [DiagnosticHint("Declare each read model once; remove the duplicate or rename it.")]
    public const string DuplicateReadModel = "PLAY0192";

    // Where a produced event lands, and what a reaction does as a consequence.

    /// <summary>
    /// A <c>produces</c> declares more than one <c>for</c>, and an event is appended to one event source.
    /// </summary>
    [DiagnosticHint("Remove the extra 'for' line, keeping only the intended explicit destination.")]
    public const string DuplicateProducesTarget = "PLAY0193";

    /// <summary>
    /// An <c>invokes</c> line is not <c>invokes &lt;Command&gt;</c>.
    /// </summary>
    public const string InvalidInvokesDeclaration = "PLAY0194";

    /// <summary>
    /// A reaction invokes a command the document does not declare.
    /// </summary>
    public const string UnknownCommand = "PLAY0195";

    // What a screen binds to.

    /// <summary>
    /// A screen binds data to a query nothing in scope declares.
    /// </summary>
    public const string UnknownQuery = "PLAY0196";

    /// <summary>
    /// A screen navigates to a screen nothing in scope declares.
    /// </summary>
    public const string UnknownScreen = "PLAY0197";

    /// <summary>
    /// A bare name matches more than one declaration at the same depth, so which one it means is undecided.
    /// </summary>
    [DiagnosticHint("Qualify the reference where supported, give colliding declarations distinct names, or correct the unresolved key member.")]
    public const string AmbiguousReference = "PLAY0198";

    // What a query's results are narrowed to.

    /// <summary>
    /// A <c>scoped</c> line is not <c>scoped to &lt;scope&gt;</c>.
    /// </summary>
    public const string InvalidScopeDeclaration = "PLAY0199";

    /// <summary>
    /// A query declares more than one scope, and results are narrowed one way.
    /// </summary>
    public const string DuplicateScope = "PLAY0200";

    // ui profile - the platform/size/package vocabulary a build targets.

    /// <summary>
    /// A <c>ui profile</c> line is not <c>ui profile &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidUiProfileDeclaration = "PLAY0201";

    /// <summary>
    /// Two <c>ui profile</c> blocks in the same document declare the same name.
    /// </summary>
    public const string DuplicateUiProfile = "PLAY0202";

    /// <summary>
    /// A <c>target</c> line under a <c>ui profile</c> is neither <c>target platform ...</c> nor <c>target size ...</c>.
    /// </summary>
    public const string InvalidTargetDeclaration = "PLAY0203";

    /// <summary>
    /// A <c>ui profile</c> declares <c>target platform</c> or <c>target size</c> more than once.
    /// </summary>
    public const string DuplicateTargetDeclaration = "PLAY0204";

    /// <summary>
    /// A line under a <c>packages</c> block is not a valid package name.
    /// </summary>
    public const string InvalidPackageName = "PLAY0205";

    /// <summary>
    /// A <c>ui profile</c>'s <c>packages</c> block lists the same package more than once.
    /// </summary>
    public const string DuplicatePackageDeclaration = "PLAY0206";

    /// <summary>
    /// A line in a <c>ui profile</c> body is not <c>target</c> or <c>packages</c>, or <c>packages</c> is declared more than once.
    /// </summary>
    public const string UnknownUiProfileDirective = "PLAY0207";

    // form - a named, command-bound input surface declared at module level.

    /// <summary>
    /// A <c>form</c> line is not <c>form &lt;Name&gt; for &lt;Command&gt;</c>.
    /// </summary>
    public const string InvalidFormDeclaration = "PLAY0208";

    /// <summary>
    /// Two <c>form</c> blocks in the same document declare the same name.
    /// </summary>
    [DiagnosticHint("Give each form a unique name or remove the duplicate declaration.")]
    public const string DuplicateForm = "PLAY0209";

    /// <summary>
    /// A line in a <c>form</c> body is not <c>populate</c>, <c>field</c> or <c>on submit</c>.
    /// </summary>
    public const string UnknownFormDirective = "PLAY0210";

    /// <summary>
    /// A <c>populate</c> line is neither <c>populate via query ...</c> nor <c>populate from item</c>.
    /// </summary>
    public const string InvalidPopulateDeclaration = "PLAY0211";

    /// <summary>
    /// A <c>form</c> declares <c>populate</c> more than once.
    /// </summary>
    public const string DuplicatePopulate = "PLAY0212";

    /// <summary>
    /// A <c>field</c> line is not <c>field &lt;property&gt; [from &lt;source&gt;|compose using &lt;Callback&gt;] [label "..."]</c>.
    /// </summary>
    public const string InvalidFormField = "PLAY0213";

    /// <summary>
    /// An <c>on submit</c> line is not <c>on submit navigate to &lt;Screen&gt; [by &lt;param&gt;]</c>.
    /// </summary>
    public const string InvalidFormSubmit = "PLAY0214";

    /// <summary>
    /// A <c>form</c> declares <c>on submit</c> more than once.
    /// </summary>
    public const string DuplicateFormSubmit = "PLAY0215";

    /// <summary>
    /// A <c>field</c> binds to a property its form's command does not declare.
    /// </summary>
    public const string UnknownFormFieldProperty = "PLAY0216";

    // contribute to - one item contributed into a named contribution point.

    /// <summary>
    /// A <c>contribute</c> line is not <c>contribute to &lt;ContributionPoint&gt;</c>.
    /// </summary>
    public const string InvalidContributionDeclaration = "PLAY0217";

    /// <summary>
    /// A line in a <c>contribute to</c> body is not <c>navigate</c>, <c>label</c> or <c>order</c>.
    /// </summary>
    public const string UnknownContributionDirective = "PLAY0218";

    /// <summary>
    /// A contribution declares <c>navigate to</c> more than once.
    /// </summary>
    public const string DuplicateContributionNavigate = "PLAY0219";

    /// <summary>
    /// A contribution declares <c>label</c> more than once.
    /// </summary>
    public const string DuplicateContributionLabel = "PLAY0220";

    /// <summary>
    /// A contribution declares <c>order</c> more than once.
    /// </summary>
    public const string DuplicateContributionOrder = "PLAY0221";

    /// <summary>
    /// A contribution's <c>label</c> line is not <c>label "..."</c> or <c>label $strings....</c>.
    /// </summary>
    public const string InvalidContributionLabel = "PLAY0222";

    /// <summary>
    /// A contribution's <c>order</c> line is not <c>order &lt;number&gt;</c>.
    /// </summary>
    public const string InvalidOrderDeclaration = "PLAY0223";

    /// <summary>
    /// Retired: a contribution to an outlet nothing declares is PLAY0903 since Screenplay 6.
    /// </summary>
    [DiagnosticReservation(DiagnosticSeverity.Warning, retired: true)]
    public const string UnknownContributionPoint = "PLAY0224";

    // theme - a named visual theme and the component packages it is compatible with.

    /// <summary>
    /// A <c>theme</c> line is not <c>theme &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidThemeDeclaration = "PLAY0225";

    /// <summary>
    /// Two <c>theme</c> blocks in the same document declare the same name.
    /// </summary>
    public const string DuplicateTheme = "PLAY0226";

    /// <summary>
    /// A line in a <c>theme</c> body is not <c>compatible with &lt;Package&gt;</c>.
    /// </summary>
    public const string InvalidCompatibleWithDeclaration = "PLAY0227";

    /// <summary>
    /// A <c>theme</c> declares compatibility with the same package more than once.
    /// </summary>
    public const string DuplicateCompatibleWith = "PLAY0228";

    /// <summary>
    /// A <c>ui profile</c>'s <c>theme</c> line is not <c>theme &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidProfileTheme = "PLAY0229";

    /// <summary>
    /// A <c>ui profile</c> declares <c>theme</c> more than once.
    /// </summary>
    public const string DuplicateProfileTheme = "PLAY0230";

    /// <summary>
    /// A <c>ui profile</c> selects a theme nothing in the document declares.
    /// </summary>
    public const string UnknownTheme = "PLAY0231";

    /// <summary>
    /// A <c>ui profile</c> selects a theme not declared compatible with one of the profile's own packages.
    /// </summary>
    public const string ThemeNotCompatibleWithPackage = "PLAY0232";

    // arrangement - flow (responsive row/column/grid) vs. freeform (pixel-precise) placement.

    /// <summary>
    /// An <c>arrangement</c> line is not <c>arrangement flow</c> or <c>arrangement freeform</c>.
    /// </summary>
    public const string InvalidArrangementDeclaration = "PLAY0233";

    /// <summary>
    /// A layout, screen template or dialog template declares <c>arrangement</c> more than once.
    /// </summary>
    public const string DuplicateArrangement = "PLAY0234";

    /// <summary>
    /// A <c>row</c>, <c>column</c> or <c>grid</c> line in an arrangement is malformed.
    /// </summary>
    public const string InvalidArrangementContainer = "PLAY0235";

    /// <summary>
    /// A slot leaf within an arrangement tree has malformed sizing attributes.
    /// </summary>
    public const string InvalidArrangementSlotAttributes = "PLAY0236";

    /// <summary>
    /// A <c>when</c> override line in an arrangement is not a valid width/height size-class condition.
    /// </summary>
    public const string InvalidArrangementOverride = "PLAY0237";

    /// <summary>
    /// An arrangement declares more than one <c>when</c> override for the same width/height size-class combination.
    /// </summary>
    public const string DuplicateArrangementOverride = "PLAY0238";

    /// <summary>
    /// An <c>arrangement</c> block's body does not match its mode - a <c>flow</c> arrangement declares a
    /// <c>variant</c>, or a <c>freeform</c> arrangement declares anything other than one.
    /// </summary>
    public const string ArrangementDirectiveMismatch = "PLAY0239";

    /// <summary>
    /// A <c>variant</c> line is not <c>variant width &lt;compact|regular&gt;, height &lt;compact|regular&gt;</c>.
    /// </summary>
    public const string InvalidVariantDeclaration = "PLAY0240";

    /// <summary>
    /// An arrangement declares more than one <c>variant</c> for the same width/height size-class combination.
    /// </summary>
    public const string DuplicateVariant = "PLAY0241";

    /// <summary>
    /// A <c>place</c> line is not <c>place &lt;Slot&gt; hidden</c> or <c>place &lt;Slot&gt; at x,y size w,h</c>.
    /// </summary>
    public const string InvalidPlaceDeclaration = "PLAY0242";

    /// <summary>
    /// A <c>variant</c> places (or hides) the same slot more than once.
    /// </summary>
    public const string DuplicatePlaceInVariant = "PLAY0243";

    /// <summary>
    /// A <c>freeform</c> arrangement's <c>variant</c> does not mention (place or hide) a slot another variant of the same arrangement places.
    /// </summary>
    public const string VariantMissingSlot = "PLAY0244";

    // Triggers.

    /// <summary>
    /// A <c>trigger</c> line is not <c>trigger &lt;Name&gt;</c>.
    /// </summary>
    [DiagnosticHint("Write 'trigger <Name>' with a single identifier.")]
    public const string InvalidTriggerDeclaration = "PLAY0245";

    /// <summary>
    /// A line in a trigger body is neither a description nor a value the trigger provides.
    /// </summary>
    public const string InvalidTriggerData = "PLAY0246";

    /// <summary>
    /// The document declares two triggers by the same name, leaving no answer to which one a reaction means.
    /// </summary>
    [DiagnosticHint("Give each trigger a unique name or remove the duplicate declaration.")]
    public const string DuplicateTrigger = "PLAY0247";

    /// <summary>
    /// A <c>when</c> line names neither an event nor a trigger the document or the compiler knows.
    /// </summary>
    public const string UnknownTrigger = "PLAY0248";

    /// <summary>
    /// An <c>every</c> line is not <c>every &lt;n&gt; &lt;seconds|minutes|hours|days&gt;</c>.
    /// </summary>
    public const string InvalidIntervalTrigger = "PLAY0249";

    /// <summary>
    /// An <c>at</c> line is not <c>at &lt;HH:mm&gt;</c>, optionally followed by <c>on &lt;Weekday&gt;</c> or <c>on day &lt;n&gt;</c>.
    /// </summary>
    public const string InvalidScheduleTrigger = "PLAY0250";

    /// <summary>
    /// A reaction takes a value from an occurrence that the trigger does not provide.
    /// </summary>
    public const string UnknownTriggerData = "PLAY0251";

    /// <summary>
    /// A reaction states more than one <c>where</c>, and a reaction is narrowed by one condition.
    /// </summary>
    [DiagnosticHint("Write one 'where' condition in the reaction and combine conditions with 'and' or 'or'.")]
    public const string DuplicateReactionCondition = "PLAY0252";

    /// <summary>
    /// A reaction declares the same trigger more than once, so the second says nothing the first did not.
    /// </summary>
    public const string DuplicateReactionTrigger = "PLAY0253";

    // The application's layout, and the screen and dialog templates that go inside it.

    /// <summary>
    /// A <c>screen template</c> line is not <c>screen template &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidScreenTemplateDeclaration = "PLAY0254";

    /// <summary>
    /// A <c>dialog template</c> line is not <c>dialog template &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidDialogTemplateDeclaration = "PLAY0255";

    /// <summary>
    /// A <c>fits slot</c> line is not <c>fits slot &lt;name&gt;</c>.
    /// </summary>
    public const string InvalidFitsSlotDeclaration = "PLAY0256";

    /// <summary>
    /// A screen template declares <c>fits slot</c> more than once.
    /// </summary>
    public const string DuplicateFitsSlot = "PLAY0257";

    /// <summary>
    /// A layout or a dialog template declares <c>fits slot</c> - neither fills a slot of a parent structure.
    /// </summary>
    public const string FitsSlotNotAllowed = "PLAY0258";

    /// <summary>
    /// A top level <c>layout</c> line is not <c>layout &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidLayoutDeclaration = "PLAY0259";

    /// <summary>
    /// A document declares more than one layout by the same name.
    /// </summary>
    public const string DuplicateLayout = "PLAY0260";

    /// <summary>
    /// A <c>ui profile</c>'s <c>layout</c> line is not <c>layout &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidProfileLayout = "PLAY0261";

    /// <summary>
    /// A <c>ui profile</c> declares <c>layout</c> more than once.
    /// </summary>
    public const string DuplicateProfileLayout = "PLAY0262";

    /// <summary>
    /// A <c>ui profile</c> selects a layout nothing in the document declares.
    /// </summary>
    public const string UnknownLayout = "PLAY0263";

    /// <summary>
    /// A <c>file</c> directive names an absolute path, and a file reference is relative to the repository root.
    /// </summary>
    public const string AbsoluteFileReference = "PLAY0264";

    /// <summary>
    /// A <c>then query</c> line does not name a query.
    /// </summary>
    public const string InvalidSpecificationQuery = "PLAY0265";

    /// <summary>
    /// A line in a <c>then query</c> body is neither <c>arguments</c> nor <c>result</c>.
    /// </summary>
    public const string UnknownSpecificationQueryDirective = "PLAY0266";

    /// <summary>
    /// A <c>then query</c> assertion declares its <c>arguments</c> block more than once.
    /// </summary>
    public const string DuplicateSpecificationQueryArguments = "PLAY0267";

    /// <summary>
    /// Source syntax carries portable behavior that ESM v1 cannot represent.
    /// </summary>
    [DiagnosticArgumentDefinitions("subject:declaration?;The innermost declaration that contains the refused construct; absent for document-level refusals.", "issue:text?;The tracking issue named by the refusal, such as Cratis/Screenplay#600, when it cites one.", AttachedByBinder = true)]
    [DiagnosticHint("The executable model cannot run this form yet. If source compilation succeeds, you can still visualize the model. Follow the issue if one is cited, or check the diagnostics reference for a supported alternative.")]
    public const string UnsupportedSemanticSyntax = "PLAY0268";

    /// <summary>
    /// Source syntax is explicitly deferred from the current backend semantic profile.
    /// </summary>
    public const string DeferredSemanticSyntax = "PLAY0269";

    /// <summary>
    /// Source syntax is realization or operational metadata rather than portable behavior.
    /// </summary>
    public const string ReportOnlySemanticSyntax = "PLAY0270";

    /// <summary>
    /// Command reads without 'command reads protected' and concurrency blocks cannot be part of an executable model.
    /// </summary>
    public const string PreservedLegacySemanticSyntax = "PLAY0271";

    /// <summary>
    /// Retired: never reported; the number remains reserved.
    /// </summary>
    [DiagnosticReservation(DiagnosticSeverity.Error, retired: true)]
    public const string SemanticMigrationRequired = "PLAY0272";

    /// <summary>
    /// A read-model member references an unsupported value type, or the source syntax and identity catalog
    /// could not produce a coherent semantic compilation.
    /// </summary>
    public const string InvalidSemanticBinding = "PLAY0273";

    /// <summary>
    /// A syntax location cannot be mapped to one of the supplied semantic source documents.
    /// </summary>
    public const string UnknownSemanticSourceDocument = "PLAY0274";

    /// <summary>
    /// A specification event-source assertion is missing or malformed.
    /// </summary>
    public const string InvalidSpecificationEventSource = "PLAY0275";

    /// <summary>
    /// A specification step declares its event-source assertion more than once.
    /// </summary>
    public const string DuplicateSpecificationEventSource = "PLAY0276";

    // Projection variants - mutually exclusive named read models sharing one projection identity.

    /// <summary>
    /// A <c>variant</c> line is not <c>variant &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidProjectionVariantDeclaration = "PLAY0277";

    /// <summary>
    /// Retired: a projection variant without an <c>enters on</c> event is reported as PLAY0382.
    /// </summary>
    [DiagnosticReservation(DiagnosticSeverity.Error, retired: true)]
    public const string ProjectionVariantWithoutEntersOn = "PLAY0278";

    /// <summary>
    /// An <c>enters on</c> line is not <c>enters on &lt;EventType&gt; [key &lt;expression&gt;]</c>.
    /// </summary>
    public const string InvalidEntersOnDeclaration = "PLAY0279";

    /// <summary>
    /// A <c>variant</c> is declared inside another variant, and variants do not nest.
    /// </summary>
    public const string NestedProjectionVariantNotAllowed = "PLAY0280";

    /// <summary>
    /// Retired: duplicate variant names in one projection are reported as PLAY0384.
    /// </summary>
    [DiagnosticReservation(DiagnosticSeverity.Error, retired: true)]
    public const string DuplicateProjectionVariantName = "PLAY0281";

    /// <summary>
    /// A declarative validation rule targets no declared command field.
    /// </summary>
    [DiagnosticHint("Validate a property the command declares, or declare the property on the command.")]
    public const string UnknownValidationTarget = "PLAY0282";

    /// <summary>
    /// A read key's type is incompatible with every declared query parameter of its view.
    /// </summary>
    [DiagnosticHint("Read by a property whose type matches the key of a declared query of that view, or change the 'by' value.")]
    public const string IncompatibleReadsKey = "PLAY0283";

    /// <summary>
    /// No mapping in a child or nested projection populates a declared element field.
    /// </summary>
    [DiagnosticHint("Map the field in the child or nested projection block, or remove it from the element type.")]
    public const string UnpopulatedProjectionField = "PLAY0284";

    /// <summary>
    /// A specification outcome contradicts every applicable declared producer mapping.
    /// </summary>
    [DiagnosticHint("Change the 'when' values so the mapping that produces the outcome applies, or expect an event the command produces from them.")]
    public const string UnreachableSpecificationOutcome = "PLAY0285";

    /// <summary>
    /// A specification supplies a value outside its field's declared enumeration.
    /// </summary>
    [DiagnosticHint("Use one of the members the enumeration declares, quoted, as the value.")]
    public const string UnknownSpecificationEnumMember = "PLAY0286";

    /// <summary>
    /// A producer or specification assigns a field the referenced event does not declare.
    /// </summary>
    [DiagnosticHint("Assign only fields the event declares, or declare the field on the event.")]
    public const string UnknownEventField = "PLAY0287";

    /// <summary>
    /// A typed authoring change canonicalizes a document and may discard source comments or trivia.
    /// </summary>
    public const string AuthoringSourceNormalization = "PLAY0288";

    /// <summary>
    /// An empty authoring workspace has no source documents and is not executable.
    /// </summary>
    public const string EmptyAuthoringWorkspace = "PLAY0289";

    /// <summary>
    /// An <c>import</c> names something the application declares itself, so it has no effect.
    /// </summary>
    public const string RedundantImport = "PLAY0290";

    /// <summary>
    /// A structured value written as an indented block is malformed.
    /// </summary>
    public const string InvalidStructuredValue = "PLAY0291";

    /// <summary>
    /// A structured value names no property in its declared composite target.
    /// </summary>
    [DiagnosticHint("Name only properties the declared composite type has in the structured value.")]
    public const string UnknownStructuredValueMember = "PLAY0292";

    /// <summary>
    /// A structured value has the wrong shape for its declared target.
    /// </summary>
    [DiagnosticHint("Write the value in the shape its declared type needs: 'member = value' lines for an object, 'item' lines for a list and a single value for a scalar.")]
    public const string IncompatibleStructuredValue = "PLAY0293";

    /// <summary>
    /// An inline object declares the same property name more than once.
    /// </summary>
    public const string DuplicateStructuredValueMember = "PLAY0294";

    // Event context paths, checked against Syntax.EventContextCatalog.

    /// <summary>
    /// An <c>$eventContext.&lt;path&gt;</c> opens with a member the event context does not have.
    /// </summary>
    public const string UnknownEventContextMember = "PLAY0295";

    /// <summary>
    /// An <c>$eventContext.&lt;path&gt;</c> continues into something the member before it does not have.
    /// </summary>
    public const string UnknownEventContextPath = "PLAY0296";

    /// <summary>
    /// An <c>$eventContext.&lt;path&gt;</c> continues below a collection - <c>causation</c> or <c>tags</c> - which has
    /// no addressing grammar and never resolves.
    /// </summary>
    public const string EventContextPathBelowCollection = "PLAY0297";

    /// <summary>
    /// An <c>$eventContext</c> reference names no member, or has an empty segment.
    /// </summary>
    public const string MissingEventContextPath = "PLAY0298";

    /// <summary>
    /// A dynamic dictionary key names a <c>$</c> source other than <c>$eventContext</c>, <c>$eventContent</c> or <c>$causedBy</c>, which the runtime never resolves.
    /// </summary>
    public const string UnresolvedDynamicKeySource = "PLAY0299";

    // PLAY0300-PLAY0349 is reserved for the interaction model - behaviors, interaction triggers, actions and
    // continuations. The range is contiguous and allocated up front so the constructs land as one coherent
    // revision rather than accreting codes in three places.

    /// <summary>
    /// A behavior declaration is not of the form <c>behavior &lt;Name&gt;</c>.
    /// </summary>
    [DiagnosticHint("Write 'behavior <Name>' with a single identifier.")]
    public const string InvalidBehaviorDeclaration = "PLAY0300";

    /// <summary>
    /// A behavior name is declared more than once.
    /// </summary>
    [DiagnosticHint("Give each behavior a unique name or remove the duplicate declaration.")]
    public const string DuplicateBehavior = "PLAY0301";

    /// <summary>
    /// A line in a behavior body is not one of description, parameter, order or an <c>on</c> binding.
    /// </summary>
    [DiagnosticHint("Write only 'description', 'parameter <name> [<Type>]', 'order <number>' or 'on <trigger>' lines in a behavior body.")]
    public const string UnknownBehaviorDirective = "PLAY0302";

    /// <summary>
    /// A behavior parameter declaration is not of the form <c>parameter &lt;name&gt; [&lt;Type&gt;]</c>.
    /// </summary>
    [DiagnosticHint("Write 'parameter <name> [<Type>]'.")]
    public const string InvalidBehaviorParameter = "PLAY0303";

    /// <summary>
    /// A behavior declares the same parameter name more than once.
    /// </summary>
    [DiagnosticHint("Give each parameter of a behavior a unique name or remove the duplicate.")]
    public const string DuplicateBehaviorParameter = "PLAY0304";

    /// <summary>
    /// A behavior <c>order</c> is not an integer.
    /// </summary>
    [DiagnosticHint("Write 'order' followed by an integer, as in 'order 10'.")]
    public const string InvalidBehaviorOrder = "PLAY0305";

    /// <summary>
    /// A behavior declares no bindings, so nothing can ever run.
    /// </summary>
    public const string BehaviorWithoutBindings = "PLAY0306";

    /// <summary>
    /// An <c>on</c> clause does not name a built-in interaction kind, an event, an interval or a declared application trigger.
    /// </summary>
    public const string InvalidInteractionTrigger = "PLAY0307";

    /// <summary>
    /// An interaction binding declares no actions, so its trigger has nothing to do.
    /// </summary>
    [DiagnosticHint("Write at least one action beneath the 'on <trigger>' line, or remove the binding.")]
    public const string InteractionBindingWithoutActions = "PLAY0308";

    /// <summary>
    /// An interaction binding declares <c>where</c> more than once.
    /// </summary>
    [DiagnosticHint("Keep one 'where' guard in the binding and remove the other.")]
    public const string RepeatedInteractionCondition = "PLAY0309";

    /// <summary>
    /// A line where an action was expected does not name one of the action kinds.
    /// </summary>
    [DiagnosticHint("Start each action with execute, navigate, open dialog, close dialog, refresh, set, notify, confirm or raise; beneath an action write only 'with <name> from <binding>', 'on success', 'on failure' or 'on result'.")]
    public const string UnknownInteractionAction = "PLAY0310";

    /// <summary>
    /// An <c>execute</c> action is not of the form <c>execute &lt;Command&gt;</c>.
    /// </summary>
    [DiagnosticHint("Write 'execute <Command>'.")]
    public const string InvalidExecuteAction = "PLAY0311";

    /// <summary>
    /// A <c>navigate</c> action is neither <c>navigate to &lt;Screen&gt;</c> nor <c>navigate back</c>.
    /// </summary>
    [DiagnosticHint("Write 'navigate to <Screen>' or 'navigate back'.")]
    public const string InvalidNavigateAction = "PLAY0312";

    /// <summary>
    /// An <c>open dialog</c> action does not name a dialog template.
    /// </summary>
    [DiagnosticHint("Write 'open dialog <DialogTemplate>' or 'open dialog screen <Screen>', and 'close dialog' to close one.")]
    public const string InvalidOpenDialogAction = "PLAY0313";

    /// <summary>
    /// A <c>refresh</c> action does not name a query.
    /// </summary>
    [DiagnosticHint("Write 'refresh <Query>'.")]
    public const string InvalidRefreshAction = "PLAY0314";

    /// <summary>
    /// A <c>set</c> action is not of the form <c>set &lt;target&gt; to &lt;value&gt;</c>.
    /// </summary>
    [DiagnosticHint("Write 'set <target> to <value>'.")]
    public const string InvalidSetAction = "PLAY0315";

    /// <summary>
    /// A <c>notify</c> action is not of the form <c>notify &lt;info|warning|error&gt; "&lt;text&gt;"</c>.
    /// </summary>
    [DiagnosticHint("Write 'notify info', 'notify warning' or 'notify error' followed by a quoted text, a '$strings.<key>' or a name.")]
    public const string InvalidNotifyAction = "PLAY0316";

    /// <summary>
    /// A <c>confirm</c> action does not carry a message.
    /// </summary>
    [DiagnosticHint("Write 'confirm' followed by a quoted text, a '$strings.<key>' or a name.")]
    public const string InvalidConfirmAction = "PLAY0317";

    /// <summary>
    /// A <c>raise</c> action does not name an application trigger.
    /// </summary>
    [DiagnosticHint("Write 'raise <ApplicationTrigger>' naming a trigger the application declares.")]
    public const string InvalidRaiseAction = "PLAY0318";

    /// <summary>
    /// An action argument is not of the form <c>with &lt;name&gt; from &lt;binding&gt;</c>.
    /// </summary>
    public const string InvalidInteractionArgument = "PLAY0319";

    /// <summary>
    /// A continuation is attached to an action that cannot fail, so it could never run.
    /// </summary>
    public const string ContinuationOnNonFailableAction = "PLAY0320";

    /// <summary>
    /// An <c>on result</c> continuation is attached to something other than <c>open dialog</c>.
    /// </summary>
    [DiagnosticHint("Attach 'on result' only to an 'open dialog' action; the other actions have no result.")]
    public const string ResultContinuationOnNonDialogAction = "PLAY0321";

    /// <summary>
    /// A <c>uses</c> clause is not of the form <c>uses &lt;Behavior&gt;</c>.
    /// </summary>
    public const string InvalidUsesDeclaration = "PLAY0322";

    /// <summary>
    /// An argument at a <c>uses</c> site is not of the form <c>&lt;parameter&gt; &lt;value&gt;</c>.
    /// </summary>
    [DiagnosticHint("Write each argument beneath 'uses <Behavior>' as '<parameter> <value>'.")]
    public const string InvalidBehaviorArgument = "PLAY0323";

    /// <summary>
    /// Interaction nesting went deeper than the compiler admits.
    /// </summary>
    public const string InteractionNestingTooDeep = "PLAY0324";

    /// <summary>
    /// An <c>interval</c> trigger is below the floor a client can honour.
    /// </summary>
    public const string IntervalBelowFloor = "PLAY0325";

    /// <summary>
    /// An application trigger is declared with a name reserved as a built-in interaction kind.
    /// </summary>
    [DiagnosticHint("Rename the trigger so it differs from the built-in interaction kinds: click, double click, select, submit, change, load, unload, enter and leave.")]
    public const string ApplicationTriggerCollidesWithInteractionKind = "PLAY0326";

    /// <summary>
    /// An action names a command the document does not declare.
    /// </summary>
    public const string UnknownActionCommand = "PLAY0330";

    /// <summary>
    /// A <c>navigate to</c> action names a screen the document does not declare.
    /// </summary>
    public const string UnknownActionScreen = "PLAY0331";

    /// <summary>
    /// A <c>refresh</c> action names a query the document does not declare.
    /// </summary>
    public const string UnknownActionQuery = "PLAY0332";

    /// <summary>
    /// An <c>open dialog</c> action names a dialog template the document does not declare.
    /// </summary>
    public const string UnknownActionDialogTemplate = "PLAY0333";

    /// <summary>
    /// A <c>raise</c> action or an <c>on</c> clause names an application trigger the document does not declare.
    /// </summary>
    public const string UnknownActionTrigger = "PLAY0334";

    /// <summary>
    /// An <c>on event</c> clause names an event the document does not declare.
    /// </summary>
    public const string UnknownInteractionEvent = "PLAY0335";

    /// <summary>
    /// A <c>uses</c> clause names a behavior the document does not declare.
    /// </summary>
    public const string UnknownUsedBehavior = "PLAY0336";

    /// <summary>
    /// A <c>uses</c> site supplies an argument the behavior does not declare a parameter for.
    /// </summary>
    [DiagnosticHint("Supply only arguments for parameters the behavior declares, or declare the parameter on the behavior.")]
    public const string UnknownBehaviorArgument = "PLAY0337";

    /// <summary>
    /// A <c>uses</c> site leaves a behavior parameter without an argument.
    /// </summary>
    [DiagnosticHint("Supply an argument '<parameter> <value>' for every parameter the behavior declares.")]
    public const string MissingBehaviorArgument = "PLAY0338";

    /// <summary>
    /// Actions follow an unconditional navigation, so they could never run.
    /// </summary>
    public const string UnreachableInteractionContinuation = "PLAY0339";

    /// <summary>
    /// Another file of a folder repeats an attachment of a module or feature - the same behavior with the same
    /// arguments, or an identical inline behavior - so the repeat is ignored.
    /// </summary>
    public const string DuplicateBehaviorAttachment = "PLAY0340";

    /// <summary>
    /// A guarded action child is not an alternative, fallback or navigation.
    /// </summary>
    [DiagnosticHint("Use 'when <condition> execute <Command>' alternatives, at most one 'navigate to', and at most one 'otherwise hidden' or 'otherwise execute <Command>'; put command arguments under the executing branch.")]
    public const string InvalidActionAlternative = "PLAY0341";

    /// <summary>
    /// A guarded action declares no condition alternatives.
    /// </summary>
    [DiagnosticHint("Add at least one 'when <condition>' alternative to the guarded action.")]
    public const string GuardedActionWithoutAlternatives = "PLAY0342";

    /// <summary>
    /// A guarded action repeats its fallback or declares an alternative after it.
    /// </summary>
    [DiagnosticHint("Put all 'when' alternatives before the optional single 'otherwise'; in an interaction, write 'otherwise' on its own line above an indented action list.")]
    public const string MisplacedActionOtherwise = "PLAY0343";

    /// <summary>
    /// A guarded action condition uses an unsupported operand or operator value type.
    /// </summary>
    [DiagnosticHint("Compare 'item.<field>' with a literal, using ordering operators only on numbers and text operators only on strings.")]
    public const string UnsupportedActionConditionOperand = "PLAY0344";

    /// <summary>
    /// An item path names no subject field or crosses a collection field.
    /// </summary>
    public const string UnknownActionSubjectField = "PLAY0345";

    /// <summary>
    /// A guarded action has no unambiguous data subject in its enclosing containers.
    /// </summary>
    public const string UnresolvedActionSubject = "PLAY0346";

    /// <summary>
    /// Earlier guarded alternatives provably shadow an alternative.
    /// </summary>
    public const string UnreachableActionAlternative = "PLAY0347";

    /// <summary>
    /// An explicit action argument names no property of the chosen command or has mismatched collection cardinality.
    /// </summary>
    public const string UnknownActionArgumentProperty = "PLAY0348";

    /// <summary>
    /// A command or event specification value uses null instead of modeling an optional fact as a separate event.
    /// </summary>
    public const string NullSpecificationFact = "PLAY0350";

    /// <summary>
    /// A read model state does not state its identifier property.
    /// </summary>
    [DiagnosticArgumentDefinitions("readmodel:text;The read model named by the fixture.", "property:text;The missing identifier or key-part property.")]
    [DiagnosticExample("then readmodel LoanView\n  loanId = \"9c858901-8a57-4791-81fe-4c455b099bc9\"")]
    public const string MissingSpecificationReadModelIdentifier = "PLAY0351";

    /// <summary>
    /// A specification without a command has an incompatible or missing outcome.
    /// </summary>
    public const string InvalidWhenlessSpecification = "PLAY0352";

    /// <summary>
    /// A specification value is null where its declared type or role disallows null.
    /// </summary>
    public const string InvalidSpecificationNull = "PLAY0353";

    /// <summary>
    /// A specification composite value omits a required declared property.
    /// </summary>
    public const string MissingStructuredValueMember = "PLAY0354";

    /// <summary>
    /// The declared composite target of a specification value could not be resolved.
    /// </summary>
    public const string UnresolvedStructuredValueType = "PLAY0355";

    /// <summary>
    /// A specification composite value declares the same member more than once in typed syntax.
    /// </summary>
    public const string DuplicateSemanticValueMember = "PLAY0356";

    /// <summary>
    /// A localized semantic message does not name a valid dotted string key.
    /// </summary>
    public const string InvalidSemanticStringKey = "PLAY0357";

    /// <summary>A specification declares more than one action.</summary>
    public const string ConflictingSpecificationActions = "PLAY0358";

    /// <summary>An event-order comparison qualifier is malformed or repeated.</summary>
    public const string InvalidSpecificationEventOrder = "PLAY0359";

    /// <summary>
    /// A named match pattern has no portable definition.
    /// </summary>
    public const string UnknownMatchPattern = "PLAY0366";

    /// <summary>
    /// A quoted match pattern is not a valid ECMAScript regular expression.
    /// </summary>
    [DiagnosticArgumentDefinitions("subject:declaration;The command or concept that owns the match rule.", "property:text?;The constrained command property; absent for a concept's own value.", "pattern:text;The decoded match pattern.", "offset:index;The zero-based UTF-16 offset in the pattern where the problem starts.")]
    public const string InvalidMatchPattern = "PLAY0367";

    /// <summary>
    /// A match pattern uses a construct outside the portable linear dialect.
    /// </summary>
    [DiagnosticArgumentDefinitions("subject:declaration;The command or concept that owns the match rule.", "property:text?;The constrained command property; absent for a concept's own value.", "pattern:text;The decoded match pattern.", "offset:index;The zero-based UTF-16 offset in the pattern where the problem starts.")]
    public const string PatternOutsidePortableMatchDialect = "PLAY0699";

    /// <summary>
    /// An admitted match pattern has exponentially ambiguous browser backtracking paths.
    /// </summary>
    [DiagnosticArgumentDefinitions("subject:declaration;The command or concept that owns the match rule.", "property:text?;The constrained command property; absent for a concept's own value.", "pattern:text;The decoded match pattern.", "offset:index;The zero-based UTF-16 offset of the ambiguous subexpression.")]
    public const string AmbiguousMatchPattern = "PLAY0803";

    /// <summary>
    /// A Studio text-rule pattern has an equivalent first-class ordinal rule.
    /// </summary>
    [DiagnosticArgumentDefinitions("subject:declaration;The command or concept that owns the match rule.", "property:text?;The constrained command property; absent for a concept's own value.", "pattern:text;The decoded match pattern.")]
    public const string DeprecatedStudioTextRulePattern = "PLAY0787";

    /// <summary>
    /// A validation rule names a severity other than information, warning or error.
    /// </summary>
    public const string InvalidValidationSeverity = "PLAY0368";

    /// <summary>
    /// A command requirement has an invalid or repeated severity directive.
    /// </summary>
    [DiagnosticHint("Write at most one 'severity information', 'severity warning' or 'severity error' line in a requirement.")]
    public const string InvalidRequirementSeverity = "PLAY0369";

    /// <summary>
    /// A projection construct binds, but Chronicle's projection lowering drops part of it: <c>all</c> inside a
    /// <c>children</c> or <c>nested</c> block loses its subscription to every event type.
    /// </summary>
    public const string PartiallyLoweredProjectionSyntax = "PLAY0380";

    /// <summary>
    /// A projection-level key is accepted by the parser but is not used to route events by Chronicle.
    /// </summary>
    public const string UnusedProjectionKey = "PLAY0381";

    /// <summary>
    /// A projection variant has no entering event.
    /// </summary>
    public const string VariantRequiresEnteringEvent = "PLAY0382";

    /// <summary>
    /// A shared projection handler maps a member absent from a known variant shape.
    /// </summary>
    [DiagnosticHint("Map in a shared handler only properties that every variant declares, or declare the property on the variant.")]
    public const string GlobalHandlerPropertyNotOnVariant = "PLAY0383";

    /// <summary>
    /// Two variants of the same projection use the same name.
    /// </summary>
    public const string DuplicateProjectionVariant = "PLAY0384";

    /// <summary>
    /// An entering event activates more than one variant of the same projection.
    /// </summary>
    public const string DuplicateVariantEnteringEvent = "PLAY0385";

    /// <summary>A given caller fixture line is malformed.</summary>
    public const string InvalidSpecificationCaller = "PLAY0386";

    /// <summary>A specification declares more than one caller or denied outcome.</summary>
    public const string DuplicateSpecificationCallerOrDenied = "PLAY0387";

    /// <summary>A denied outcome has an invalid shape or conflicts with another outcome.</summary>
    public const string InvalidSpecificationDenied = "PLAY0388";

    /// <summary>An authorized specification has no explicitly supplied caller fixture.</summary>
    public const string MissingSpecificationCaller = "PLAY0389";

    // Constraints in the semantic model.

    /// <summary>
    /// A <c>unique</c> constraint names an event the application does not declare.
    /// </summary>
    public const string UnknownConstraintEvent = "PLAY0390";

    /// <summary>
    /// A <c>unique &lt;property&gt; on &lt;Event&gt;</c> constraint names a property the event does not declare.
    /// </summary>
    [DiagnosticHint("Use properties the event declares in the constraint, or declare the missing property on the event.")]
    public const string UnknownConstraintProperty = "PLAY0391";

    /// <summary>
    /// Two constraints share a name. The name is a constraint's identity in the event store, so it is unique
    /// across the whole application.
    /// </summary>
    public const string DuplicateConstraintName = "PLAY0392";

    /// <summary>
    /// Ignoring casing is only meaningful for unique property values, not unique event occurrences.
    /// </summary>
    public const string InvalidConstraintCasing = "PLAY0393";

    /// <summary>
    /// Another file repeats an identical authorization gate on the same module or feature.
    /// </summary>
    public const string DuplicateAuthorizationAcrossFiles = "PLAY0394";

    /// <summary>
    /// A file-backed Chronicle constraint can only declare uniqueness; use portable unique syntax instead.
    /// </summary>
    public const string FileConstraintOnlySupportsUniqueness = "PLAY0396";

    /// <summary>
    /// A deprecated form is used: an inline code block with a legacy language line, a description with a bare fence, or a lifecycle verb that <c>invokes</c> and <c>starts</c> replace (<c>sends</c>, <c>entering send</c>, <c>entering start</c>).
    /// </summary>
    public const string LegacyInlineCodeFence = "PLAY0397";

    /// <summary>
    /// A reducer contains both implemented and unimplemented event transitions.
    /// </summary>
    public const string IncompleteReducerTransitions = "PLAY0398";

    /// <summary>
    /// A reducer observes the same resolved event more than once.
    /// </summary>
    public const string DuplicateReducerEvent = "PLAY0399";

    /// <summary>
    /// Multiple reads of one view require an alias on every instance.
    /// </summary>
    [DiagnosticHint("Give every read of the same view an alias, as in 'reads <ReadModel> as <alias>'.")]
    public const string MissingReadsAlias = "PLAY0410";

    /// <summary>
    /// Two reads in one command or reaction trigger use the same alias.
    /// </summary>
    [DiagnosticHint("Give each read in the command or reaction trigger its own alias.")]
    public const string DuplicateReadsAlias = "PLAY0411";

    /// <summary>
    /// A reads alias has the same name as a command property or reaction trigger value.
    /// </summary>
    [DiagnosticHint("Rename the reads alias so it differs from every property of the command or value of the reaction trigger.")]
    public const string ReadsAliasConflictsWithProperty = "PLAY0412";

    /// <summary>An implementation file path is absolute, escapes the root, or is not portable.</summary>
    public const string AttachmentPathRefused = "PLAY0430";

    /// <summary>An implementation file or one of its parent directories is a symbolic link or reparse point.</summary>
    public const string AttachmentLinkRefused = "PLAY0431";

    /// <summary>An implementation file does not exist beneath the root.</summary>
    public const string AttachmentMissing = "PLAY0432";

    /// <summary>An implementation file exceeds the per-file or aggregate size limit.</summary>
    public const string AttachmentTooLarge = "PLAY0433";

    /// <summary>An implementation file cannot safely be read as UTF-8 text.</summary>
    public const string AttachmentUnreadable = "PLAY0434";

    /// <summary>A policy combines a require condition with a file or inline code implementation.</summary>
    public const string MixedPolicyImplementation = "PLAY0440";

    /// <summary>A policy declares more than one require line.</summary>
    public const string RepeatedPolicyRequirement = "PLAY0441";

    /// <summary>A policy combines the <c>anonymous</c> condition with another condition in its <c>require</c> line.</summary>
    public const string AnonymousPolicyCombined = "PLAY0804";

    /// <summary>A policy negates the <c>anonymous</c> condition.</summary>
    public const string NegatedAnonymousPolicy = "PLAY0805";

    /// <summary>An <c>authorize</c> line combines an anonymous policy with another policy.</summary>
    public const string AnonymousPolicyInCompositeGate = "PLAY0806";

    /// <summary>An anonymous gate is under, or above, another gate on a command's or query's authorization path.</summary>
    public const string AnonymousPolicyUnderEnclosingGate = "PLAY0807";

    /// <summary>
    /// A reaction reads by a value its trigger does not take.
    /// </summary>
    public const string UnknownReactionReadsKey = "PLAY0442";

    /// <summary>
    /// A clock trigger reads by a value, but clock triggers take no values.
    /// </summary>
    [DiagnosticHint("Remove the 'by' value from the read of a clock trigger, which takes no values.")]
    public const string ClockTriggerReadsKey = "PLAY0443";

    /// <summary>
    /// A trigger read uses a primitive type name that could be a trigger value named <c>reads</c>.
    /// </summary>
    public const string AmbiguousReactionReadsValue = "PLAY0444";

    /// <summary>A flat ESM projection transition uses a deprecated optional or many affected-instance cardinality.</summary>
    public const string DeprecatedProjectionTransitionCardinality = "PLAY0445";

    /// <summary>An event generation is zero, out of range, or uses Chronicle's reserved unspecified value.</summary>
    public const string InvalidEventGeneration = "PLAY0446";

    /// <summary>An event declares the same generation twice in one slice.</summary>
    [DiagnosticHint("Declare each event generation once in a slice, as 'event <Name> generation <N>', and remove or renumber the repeat.")]
    public const string DuplicateEventGeneration = "PLAY0447";

    /// <summary>An event does not declare every generation from 1 to its current generation in one slice.</summary>
    [DiagnosticHint("Declare every generation of the event in the slice from 1 up to the highest one, each as 'event <Name> generation <N>'.")]
    public const string MissingEventGeneration = "PLAY0448";

    /// <summary>The executable model does not yet admit event generations without migration semantics.</summary>
    public const string UnsupportedEventGenerationSemantics = "PLAY0449";

    /// <summary>A clock trigger takes a value, but clock occurrences have no values.</summary>
    [DiagnosticHint("Remove the values from the clock trigger, because clock occurrences have none.")]
    public const string ClockTriggerValue = "PLAY0450";

    /// <summary>A reads declaration has child lines, but reads takes no body.</summary>
    public const string ReadsWithChildren = "PLAY0451";

    /// <summary>More than one automap setting appears in a projection block; only the last setting applies.</summary>
    public const string RepeatedProjectionAutoMap = "PLAY0452";

    /// <summary>An absent read-model assertion is malformed or has child mappings.</summary>
    [DiagnosticHint("Write 'then no readmodel <ReadModelType> for <key>' with one concrete inline key and no children, or end the line at 'for' and indent the composite key members.")]
    public const string InvalidAbsentReadModelStep = "PLAY0453";

    /// <summary>An <c>import</c> inside a module or feature does not name files as <c>import "&lt;path or glob&gt;"</c>.</summary>
    public const string InvalidFileImport = "PLAY0454";

    /// <summary>A file import pattern with wildcards matches no <c>.play</c> file.</summary>
    [DiagnosticHint("Change the pattern to match at least one other .play file relative to the importer, or remove the import.")]
    public const string FileImportMatchesNothing = "PLAY0455";

    /// <summary>A file import names one file, without wildcards, and that file does not exist.</summary>
    [DiagnosticHint("Point the import at a different .play file relative to the importer, creating the file if needed, or remove the import.")]
    public const string ImportedFileNotFound = "PLAY0456";

    /// <summary>Two imports place the same file in scopes where neither lies inside the other.</summary>
    [DiagnosticHint("Import the file into one scope only, or into scopes where one lies inside the other.")]
    public const string ConflictingImportPlacement = "PLAY0457";

    /// <summary>Imports place a file inside itself, so its placement never settles.</summary>
    [DiagnosticHint("Break the placement cycle, or shorten the import chain so it places files no deeper than 32 levels.")]
    public const string ImportCycle = "PLAY0458";

    /// <summary>A file imported into a module or feature declares a module other than the one it is placed in.</summary>
    [DiagnosticHint("Import the file at the top level of a document, or remove the module declaration from it.")]
    public const string ModuleInPlacedFile = "PLAY0459";

    /// <summary>The top level of a file imported into a module or feature holds something that scope cannot.</summary>
    [DiagnosticHint("Move the rejected declaration to a file or scope that accepts it, such as a feature for a 'slice' or the application root for an application-only directive.")]
    public const string UnexpectedInPlacedFile = "PLAY0460";

    /// <summary>A <c>given clock</c> or <c>when clock</c> does not state one ISO 8601 instant, or <c>given clock</c> is repeated.</summary>
    public const string InvalidSpecificationClock = "PLAY0461";

    /// <summary>A <c>when trigger</c> line is not <c>when trigger &lt;Trigger&gt;</c>.</summary>
    public const string InvalidSpecificationTrigger = "PLAY0462";

    /// <summary>A <c>given capture</c> or <c>when capture</c> line is not <c>&lt;given|when&gt; capture &lt;Capture&gt;</c>.</summary>
    public const string InvalidSpecificationCapture = "PLAY0463";

    /// <summary>A <c>when query</c> line is not <c>when query &lt;Query&gt;</c>, or a <c>then result</c> line is not <c>then result [exactly]</c>.</summary>
    public const string InvalidSpecificationQueryAction = "PLAY0464";

    /// <summary>
    /// A query result lacks a performed query, a query asserts no outcome, or query rejection expectations conflict
    /// with an action, multiple calls or errors, results, no result, denial or another outcome.
    /// </summary>
    [DiagnosticHint("Pair 'when query' with 'then result', 'then no result', 'then denied' or one 'then error'; for a query error assert exactly one query and one 'then error', with no other action or outcome.")]
    public const string MismatchedSpecificationQueryResult = "PLAY0465";

    /// <summary>A <c>when trigger</c> names a trigger nothing declares or registers, or a value its declaration does not carry.</summary>
    public const string UnknownSpecificationTrigger = "PLAY0466";

    /// <summary>A <c>given capture</c> or <c>when capture</c> names a capture the application does not declare.</summary>
    public const string UnknownSpecificationCapture = "PLAY0467";

    /// <summary>
    /// A specification query argument is unknown or repeated, or a required by or filter argument is missing.
    /// </summary>
    [DiagnosticArgumentDefinitions("query:text?;The query reference when known at the reporting site.", "argument:text;The unknown, repeated or missing argument name.")]
    [DiagnosticHint("Give each required 'by' and 'filter' parameter of the query one value under its declared name, and leave out names the query does not declare and values it takes from the caller.")]
    public const string UnknownSpecificationQueryArgument = "PLAY0468";

    /// <summary>
    /// The command identifier is also copied into its same-source event payload.
    /// </summary>
    public const string EventSourceIdInPayload = "PLAY0469";

    /// <summary>
    /// Mixed event sources require explicit destinations on every production.
    /// </summary>
    [DiagnosticHint("Give every event production in the command that lacks a destination an explicit 'for <property>' naming its required scalar command property.")]
    public const string ExplicitProducesTargetsRequired = "PLAY0470";

    /// <summary>
    /// An event identity pin repeats the current name.
    /// </summary>
    public const string RedundantEventId = "PLAY0471";

    /// <summary>
    /// An event identity pin is malformed or duplicated.
    /// </summary>
    [DiagnosticHint("If pinning the stored name, use one 'id' with a valid event-name identifier, keep the effective name the same across generations, and ensure no other event uses it.")]
    public const string InvalidEventId = "PLAY0472";

    /// <summary>
    /// An inline event collides with another declaration or import.
    /// </summary>
    [DiagnosticHint("Rename the inline event so no declared or imported event has the same name.")]
    public const string InlineEventCollision = "PLAY0473";

    /// <summary>
    /// An inline event is declared outside a command.
    /// </summary>
    [DiagnosticHint("Declare the event inside the command that produces it, or declare it as an ordinary event.")]
    public const string InlineEventOutsideCommand = "PLAY0474";

    /// <summary>
    /// An inline event declares a generation instead of being extracted first.
    /// </summary>
    [DiagnosticHint("Remove the explicit generation from the inline event, or extract it into an ordinary event before declaring generations.")]
    public const string InlineEventGeneration = "PLAY0475";

    /// <summary>
    /// A production supplies system-assigned metadata or an inline origin.
    /// </summary>
    [DiagnosticHint("Remove system-assigned metadata from the production, and do not declare 'origin' on an inline event.")]
    public const string ReservedProductionMetadata = "PLAY0476";

    /// <summary>
    /// Event documentation is not a single nonempty fenced Markdown block.
    /// </summary>
    [DiagnosticHint("Write the event documentation as one nonempty fenced Markdown block.")]
    public const string InvalidEventDocumentation = "PLAY0477";

    /// <summary>A plain production omits its destination although the command has an identifier.</summary>
    public const string OmittedProductionDestination = "PLAY0478";

    /// <summary>
    /// A type reference uses the legacy optional suffix.
    /// </summary>
    public const string LegacyOptionalSuffix = "PLAY0479";

    /// <summary>
    /// The optional modifier follows identifier instead of the type.
    /// </summary>
    [DiagnosticHint("Write 'optional' before 'identifier': '<name> <Type> optional identifier'.")]
    public const string InvalidOptionalModifierOrder = "PLAY0480";

    /// <summary>
    /// An optional read requests absence semantics that are not yet supported.
    /// </summary>
    [DiagnosticHint("Remove 'optional' from the 'reads' declaration if a required read is intended; otherwise remodel the lookup, because optional reads are not supported (#308).")]
    public const string OptionalReadsNotSupported = "PLAY0481";

    /// <summary>
    /// A generated property is declared outside a command.
    /// </summary>
    [DiagnosticHint("Declare the generated property on the command, not on an event, trigger or reaction.")]
    public const string GeneratedPropertyOutsideCommand = "PLAY0482";

    /// <summary>
    /// A generated property is not a required scalar generatable concept.
    /// </summary>
    [DiagnosticExample("loanId LoanId generated identifier")]
    [DiagnosticHint("A generated property needs a Uuid concept or a concept with a 'generate' strategy; take dates and computed values as command properties.")]
    public const string InvalidGeneratedType = "PLAY0483";

    /// <summary>
    /// Property modifiers are repeated or out of order.
    /// </summary>
    [DiagnosticHint("Write each modifier once in order: '<name> <Type> optional generated identifier'.")]
    public const string InvalidGeneratedModifierOrder = "PLAY0484";

    /// <summary>
    /// A generated property is supplied as request or form input.
    /// </summary>
    [DiagnosticHint("Do not supply a generated property as input; use 'for' for its generated identifier or 'generated' for another generated value in specifications.")]
    public const string GeneratedPropertySuppliedAsInput = "PLAY0485";

    /// <summary>
    /// A response is malformed, empty, repeated or conditional.
    /// </summary>
    [DiagnosticHint("Keep one unconditional response: a childless 'returns <property>', or a 'returns' block of childless '<field> [<Type>] = <property>' lines.")]
    public const string InvalidCommandResponse = "PLAY0486";

    /// <summary>
    /// A response source is unknown or is not a direct command property.
    /// </summary>
    [DiagnosticHint("Point the response source at one direct property of the command.")]
    public const string InvalidResponseSource = "PLAY0487";

    /// <summary>
    /// A record response repeats a field name.
    /// </summary>
    [DiagnosticHint("Give each field of the record response a distinct name.")]
    public const string DuplicateResponseField = "PLAY0488";

    /// <summary>
    /// A response has an unsupported shape or mismatched explicit type.
    /// </summary>
    [DiagnosticHint("Return a non-collection value or a record of non-collection fields, not whole read models, and match each explicit field type and optionality to its source.")]
    public const string InvalidResponseShape = "PLAY0489";

    /// <summary>
    /// A generated fixture is invalid.
    /// </summary>
    [DiagnosticHint("Supply each nonidentifier fixture once with a compatible concrete value in 'given generated <Command>.<property> = <value>', and pin a generated identifier with 'for \"<uuid>\"'.")]
    public const string InvalidGeneratedFixture = "PLAY0490";

    /// <summary>
    /// A return expectation is invalid or conflicts with another outcome.
    /// </summary>
    [DiagnosticHint("Assert one 'then returns' only for a command action without an expected error or denial, with a shape and concrete values matching the command's response.")]
    public const string InvalidReturnExpectation = "PLAY0491";

    /// <summary>
    /// Implementation wrapper syntax is invalid.
    /// </summary>
    public const string InvalidImplementationBlock = "PLAY0492";

    /// <summary>
    /// An implementation hint is not one nonblank quoted string.
    /// </summary>
    public const string InvalidImplementationHint = "PLAY0493";

    /// <summary>
    /// Wrapped and direct sources conflict, or multiple payloads were supplied.
    /// </summary>
    [DiagnosticHint("Keep one implementation declaration, wrapped or direct, with at most one file or tagged fence.")]
    public const string ConflictingImplementationSources = "PLAY0494";

    /// <summary>
    /// A system declaration is malformed.
    /// </summary>
    [DiagnosticHint("Keep one 'system <Name>' declaration, correct its configuration lines, and fix the reported ability member, including any empty or repeated 'returns'.")]
    public const string InvalidSystemDeclaration = "PLAY0495";

    /// <summary>
    /// An operation declaration is malformed.
    /// </summary>
    [DiagnosticHint("Use 'operation <Name>' or 'produces operation <Name>', declare plain inputs, keep event metadata out, and write each 'execute' or 'compensate' phase at most once using supported phase directives.")]
    public const string InvalidOperationDeclaration = "PLAY0496";

    /// <summary>
    /// A production reference is unresolved, ambiguous or qualifies an event.
    /// </summary>
    [DiagnosticHint("Name an event or declared operation that resolves to exactly one declaration, and qualify a production only for an explicitly declared operation.")]
    public const string InvalidProductionReference = "PLAY0497";

    /// <summary>
    /// Event and operation declarations collide in a slice.
    /// </summary>
    [DiagnosticHint("Give each operation a name no event or other operation in the slice uses.")]
    public const string ProductionDeclarationCollision = "PLAY0498";

    /// <summary>
    /// An operation production appears outside a command.
    /// </summary>
    [DiagnosticHint("Produce an operation only from a command.")]
    public const string OperationOutsideCommand = "PLAY0499";

    /// <summary>
    /// An operation's system reference is missing, repeated or unknown.
    /// </summary>
    [DiagnosticHint("Write exactly one 'uses <System>' that resolves to a declared system, with no indented children.")]
    public const string InvalidSystemReference = "PLAY0500";

    /// <summary>
    /// An operation input mapping is invalid.
    /// </summary>
    [DiagnosticHint("Supply every required operation input with a compatible value, without duplicate or overlapping whole-input and member mappings.")]
    public const string InvalidOperationMapping = "PLAY0501";

    /// <summary>
    /// An operation specification step is invalid.
    /// </summary>
    [DiagnosticHint("Put 'given operation <Name> fails' before 'when <Command>' and operation assertions after it; use each step once per operation, supply only concrete assertion values, and assert compensation only for an operation with a 'compensate' phase.")]
    public const string InvalidOperationSpecification = "PLAY0502";

    /// <summary>
    /// A numeric mode directive has an unknown or malformed spelling.
    /// </summary>
    public const string InvalidNumericDirective = "PLAY0508";

    /// <summary>
    /// A document repeats its numeric preamble.
    /// </summary>
    public const string DuplicateNumericDirective = "PLAY0509";

    /// <summary>
    /// A numeric preamble follows domain, imports or declarations.
    /// </summary>
    public const string LateNumericDirective = "PLAY0510";

    /// <summary>
    /// A complete numeric literal is outside the exact Decimal domain.
    /// </summary>
    public const string InexactNumericLiteral = "PLAY0511";

    /// <summary>
    /// Physical documents disagree on their numeric interpretation.
    /// </summary>
    public const string MixedNumericModes = "PLAY0512";

    /// <summary>
    /// Syntax options or inserted numeric values disagree with the owning mode.
    /// </summary>
    public const string IncompatibleNumericSource = "PLAY0513";

    /// <summary>
    /// A slice uses an event or reads a read model from a slice drawn after it on the timeline.
    /// Reads built from events produced on the reader's side of the lowest common container are excluded.
    /// </summary>
    public const string EventFromLaterSlice = "PLAY0516";

    /// <summary>
    /// A timeline group depends on each other's events or non-feedback read models;
    /// reordering cannot make every dependency flow left to right.
    /// </summary>
    public const string TimelineCycleGroup = "PLAY0517";

    /// <summary>
    /// A typed specification example declaration is malformed.
    /// </summary>
    [DiagnosticArgumentDefinitions("text:text;The authored example declaration line.")]
    [DiagnosticHint("Write 'example <Name> : <EventOrCommandOrReadModel>' followed by the example's values.")]
    public const string InvalidSpecificationExample = "PLAY0518";

    /// <summary>
    /// A specification fixture assigns the same property more than once.
    /// </summary>
    [DiagnosticArgumentDefinitions("property:text;The property assigned more than once.")]
    [DiagnosticHint("Assign each property once in the fixture, inline or indented.")]
    public const string DuplicateSpecificationAssignment = "PLAY0519";

    /// <summary>
    /// A specification example type or reference is unknown, ambiguous, or unsupported.
    /// </summary>
    [DiagnosticArgumentDefinitions("example:text;The example declaration name or authored example reference.", "type:text?;The example's authored type reference when resolving its declaration.", "kind:keyword?=event|command|readmodel|concept|type|example;The resolved but unsupported declaration kind.")]
    public const string UnresolvedSpecificationExampleType = "PLAY0520";

    /// <summary>
    /// A specification example name collides with a type or another example in its scope.
    /// </summary>
    [DiagnosticArgumentDefinitions("example:text;The colliding example name.")]
    public const string SpecificationExampleNameCollision = "PLAY0521";

    /// <summary>
    /// A specification step uses an example of another kind.
    /// </summary>
    [DiagnosticArgumentDefinitions("example:text;The authored example reference.", "kind:keyword=event|command|readmodel;The example's actual declaration kind.", "expectedKind:keyword=event|command|readmodel;The declaration kind required by the step.")]
    public const string SpecificationExampleKindMismatch = "PLAY0522";

    /// <summary>
    /// A specification example supplies a value not allowed by its current type.
    /// </summary>
    [DiagnosticArgumentDefinitions("example:text;The example declaration name.", "type:text;The example's authored type reference.", "property:text?;The invalid property when the failure concerns a property.")]
    [DiagnosticExample("example AdaLoan : LendBook\n  name = \"Ada Lovelace\"")]
    public const string InvalidSpecificationExampleValue = "PLAY0523";

    /// <summary>
    /// An exact-shape specification step omits a required property after example expansion.
    /// </summary>
    [DiagnosticArgumentDefinitions("specification:declaration;The authored specification declaration, before case expansion.", "step:keyword=given|given readmodel|when|when append|then;The step's language keyword spelling.", "stepIndex:index;The zero-based position among all authored step clauses in source order.", "property:text;The required property missing from the effective fixture.", "type:text;The effective step's type reference.", "example:text?;The example used by the step.", "case:text?;The named case supplying this expanded specification.", "parameter:text?;The case parameter supplying the failing value when known.")]
    public const string MissingSpecificationProperty = "PLAY0524";

    /// <summary>
    /// A stated example value or destination cannot be admitted by its semantic type, even if unused.
    /// </summary>
    [DiagnosticArgumentDefinitions("example:text;The example whose value or destination cannot be admitted.")]
    public const string UnadmittedSpecificationExampleValue = "PLAY0525";

    /// <summary>
    /// A command or read-model example declares a route; only event examples carry routes.
    /// </summary>
    [DiagnosticArgumentDefinitions("example:text;The non-event example declaring a route.")]
    public const string InvalidSpecificationExampleBody = "PLAY0526";

    /// <summary>
    /// A specification routing directive is malformed, duplicated or misplaced.
    /// </summary>
    [DiagnosticHint("Write at most one route per occurrence as 'stream <Source>.<Stream>' with only the id form that stream requires, or a childless 'no stream' on a then event, redelivery or event example.")]
    public const string InvalidSpecificationStream = "PLAY0547";

    /// <summary>
    /// A command occurrence cannot declare its own route.
    /// </summary>
    [DiagnosticHint("Remove the route from the command fixture and put it under 'then <EventType>'.")]
    public const string SpecificationStreamOnCommand = "PLAY0548";

    /// <summary>
    /// A specification route or stream id cannot resolve or is incompatible.
    /// </summary>
    [DiagnosticHint("Select one declared 'Source.Stream' and give one compatible concrete 'streamId' for a scalar key, a block of all named parts for a composite key, or none for an unkeyed stream.")]
    public const string InvalidSpecificationStreamRoute = "PLAY0549";

    /// <summary>
    /// A routed occurrence lacks a concrete compatible source identity.
    /// </summary>
    [DiagnosticHint("Declare 'identifier <Type>' on the source when its producers do not give one unambiguous type, then give a compatible concrete 'for' value where required.")]
    public const string InvalidSpecificationStreamEventSource = "PLAY0550";

    /// <summary>
    /// An exclusive producer contradicts its expected occurrence route.
    /// </summary>
    [DiagnosticHint("Expect the route the command under test actually produces, or remove the route.")]
    public const string SpecificationStreamContradictsCommand = "PLAY0551";

    /// <summary>An event source or stream declaration is invalid or ambiguous.</summary>
    [DiagnosticHint("Write 'eventsource <Name>' and 'stream <Name>' once each, with 'streamId' as one 'streamId <Type>' line or a block of two or more distinct '<part> <Type>' lines of required scalar types.")]
    public const string InvalidEventSourceDeclaration = "PLAY0503";

    /// <summary>A command stream reference or mapping is invalid.</summary>
    [DiagnosticHint("Keep one route that resolves to a declared source and stream with matching identifier types, use 'stream <Source>' on a read model, and map no stream id there.")]
    public const string InvalidCommandStream = "PLAY0504";

    /// <summary>A command header has viable property and route interpretations.</summary>
    [DiagnosticHint("Rename the declared property type or the source stream so that only one reading of the header applies.")]
    public const string AmbiguousCommandStream = "PLAY0505";

    /// <summary>A stream id type is neither text/UUID (or their concepts) nor an integer-backed concept.</summary>
    [DiagnosticHint("Use a String or Uuid stream id, a concept over one of them, or an integer-backed concept.")]
    public const string UnsupportedStreamIdType = "PLAY0506";

    /// <summary>A rename pin repeats a source or stream's current name.</summary>
    public const string RedundantSourceStreamId = "PLAY0507";

    /// <summary>A projection maps to a property absent from the declared read-model shape.</summary>
    [DiagnosticArgumentDefinitions("property:text;The authored projection target path.")]
    public const string UnknownReadModelProperty = "PLAY0514";

    /// <summary>
    /// A concept marked @pii or @sensitive is used as an event source identifier.
    /// </summary>
    [DiagnosticHint("Use a nonprotected surrogate at the flagged identifier, stream id, key part, mapping or event destination, and keep the protected value as ordinary data.")]
    public const string PiiNotSupportedOnIdentifier = "PLAY0515";

    /// <summary>
    /// A no-event assertion is malformed or conflicts with another outcome or an append action.
    /// </summary>
    [DiagnosticHint("Write one childless 'then no events', without event, event-order, error or denial expectations.")]
    public const string InvalidNoEventsExpectation = "PLAY0545";

    /// <summary>
    /// A refusal branch header is malformed or appears outside a command invocation.
    /// </summary>
    [DiagnosticHint("Write 'on refused', optionally 'by validation', 'by constraint [<Name>]' or 'by authorization', inside 'invokes <Command>'.")]
    public const string InvalidRefusalBranch = "PLAY0538";

    /// <summary>
    /// A refusal branch does not contain either acknowledge alone or event productions.
    /// </summary>
    [DiagnosticHint("In a refusal branch use 'acknowledge' alone without children, or one or more 'produces <Event>' blocks; other outcome branches require production.")]
    public const string InvalidRefusalBranchBody = "PLAY0539";

    /// <summary>
    /// A refusal branch is shadowed by an earlier branch or cannot target the invoked command's events.
    /// </summary>
    public const string UnreachableRefusalBranch = "PLAY0540";

    /// <summary>
    /// A refusal value has an invalid member, scope or target type.
    /// </summary>
    [DiagnosticHint("Use '$refusal.<member>' only in a refusal branch's event mapping, map it to a String target, and use 'by constraint' for the constraint member.")]
    public const string InvalidRefusalValue = "PLAY0541";

    /// <summary>
    /// A named refusal constraint is not declared.
    /// </summary>
    [DiagnosticHint("Name a declared constraint that matches exactly one declaration.")]
    public const string UnknownRefusalConstraint = "PLAY0542";

    /// <summary>
    /// A redelivery action is malformed or does not identify exactly one given event occurrence.
    /// </summary>
    [DiagnosticHint("Provide a matching 'given <Event>' and use concrete identity, values or route selectors so 'when redelivered <Event> to <Reaction>' matches exactly one occurrence.")]
    public const string UnmatchedRedeliveredOccurrence = "PLAY0543";

    /// <summary>
    /// A redelivery reaction is unknown, ambiguous or does not observe the stated event.
    /// </summary>
    [DiagnosticHint("Name a declared reaction that observes the redelivered event.")]
    public const string UnknownRedeliveryReaction = "PLAY0544";

    /// <summary>
    /// A negated claim comparison uses a target that can be absent, null, or is not a string type.
    /// </summary>
    public const string IndeterminateNegatedClaimTarget = "PLAY0546";

    /// <summary>
    /// Visible screen data bindings share a name but disagree on query, cardinality or parameter.
    /// </summary>
    public const string ConflictingScreenDataBinding = "PLAY0530";

    /// <summary>
    /// A screen data binding disagrees with the resolved query return shape.
    /// </summary>
    public const string ScreenDataQueryMismatch = "PLAY0531";

    /// <summary>
    /// A screen action has no command-bound input surface.
    /// </summary>
    public const string ActionWithoutInputSurface = "PLAY0532";

    /// <summary>
    /// A StateChange command has no UI issuer and is not reaction-invoked.
    /// </summary>
    public const string CommandWithoutInputSurface = "PLAY0533";

    /// <summary>
    /// A read model has no builder or a declared field has no projection origin.
    /// </summary>
    public const string ReadModelFieldWithoutOrigin = "PLAY0534";

    /// <summary>
    /// A query parameter cannot be held by its view's structurally known identity or fields.
    /// </summary>
    public const string QueryParameterNotHeldByView = "PLAY0535";

    /// <summary>
    /// A locally declared event has no declared application consumer.
    /// </summary>
    public const string UnconsumedEvent = "PLAY0536";

    /// <summary>
    /// A screen is unreachable from contributions or attached shell-level behaviors.
    /// </summary>
    public const string UnreachableScreen = "PLAY0537";

    /// <summary>
    /// A declared dependency target is unresolved, self, an ancestor, or a descendant.
    /// </summary>
    public const string InvalidDependencyTarget = "PLAY0554";

    /// <summary>
    /// A dependency is declared more than once on the same container.
    /// </summary>
    public const string RepeatedDependencyDeclaration = "PLAY0555";

    /// <summary>
    /// An opted-in container uses a producer it did not declare.
    /// </summary>
    public const string UndeclaredDependency = "PLAY0552";

    /// <summary>
    /// No counted explicit reference uses a declared dependency.
    /// </summary>
    public const string UnusedDependencyDeclaration = "PLAY0553";

    /// <summary>
    /// Two containers declare each other as dependencies.
    /// </summary>
    public const string MutualDependencyDeclarations = "PLAY0556";

    /// <summary>
    /// An authorization refusal branch invokes an authorization-gated command without a declared identity.
    /// </summary>
    public const string AuthorizationRefusalWithoutIdentity = "PLAY0557";

    /// <summary>
    /// A documentation directive requires one nonempty fenced markdown block.
    /// </summary>
    public const string InvalidDocumentation = "PLAY0558";

    /// <summary>
    /// Files give conflicting documentation for the same module or feature.
    /// </summary>
    public const string ConflictingDocumentationAcrossFiles = "PLAY0559";

    /// <summary>
    /// A persona caller reference is malformed, has a body, or names an unknown persona.
    /// </summary>
    public const string InvalidSpecificationCallerPersona = "PLAY0572";

    /// <summary>
    /// A persona cannot synthesize a portable specification caller.
    /// </summary>
    public const string UnsynthesizablePersonaCaller = "PLAY0573";

    /// <summary>
    /// None of a persona's policies gates an application entry point.
    /// </summary>
    public const string PersonaWithoutGate = "PLAY0574";

    /// <summary>
    /// Every synthesizable persona is definitely denied by an effective gate.
    /// </summary>
    public const string GateWithoutPersona = "PLAY0575";

    /// <summary>
    /// Required atoms do not pin a persona's buildable alternatives.
    /// </summary>
    public const string AmbiguousPersonaCaller = "PLAY0576";

    /// <summary>
    /// A specification parameter requires a name and a property-line type.
    /// </summary>
    public const string InvalidSpecificationParameter = "PLAY0577";

    /// <summary>
    /// A case requires an identifier and concrete assignments.
    /// </summary>
    public const string InvalidSpecificationCase = "PLAY0578";

    /// <summary>
    /// A specification repeats a parameter name.
    /// </summary>
    public const string DuplicateSpecificationParameter = "PLAY0579";

    /// <summary>
    /// A specification repeats a case name.
    /// </summary>
    public const string DuplicateSpecificationCase = "PLAY0580";

    /// <summary>
    /// A table requires both parameters and cases.
    /// </summary>
    public const string IncompleteSpecificationTable = "PLAY0581";

    /// <summary>
    /// A case must assign every declared parameter exactly once.
    /// </summary>
    public const string InvalidSpecificationCaseAssignment = "PLAY0582";

    /// <summary>
    /// A case value is not concrete or cannot be normalized to its parameter type.
    /// </summary>
    [DiagnosticArgumentDefinitions("case:text?;The named case when known at the reporting site.", "parameter:text?;The parameter assigned by the case when known.", "type:text?;The declared parameter type when available.", "text:text?;The authored value or nested line that could not be read.")]
    public const string InvalidSpecificationCaseValue = "PLAY0583";

    /// <summary>
    /// A case reference is unknown or used outside an allowed table value position.
    /// </summary>
    public const string InvalidSpecificationCaseReference = "PLAY0584";

    /// <summary>
    /// An optional parameter supplies a required target.
    /// </summary>
    public const string OptionalSpecificationParameterTarget = "PLAY0585";

    /// <summary>
    /// An expanded specification name collides in its owning scope.
    /// </summary>
    public const string SpecificationCaseNameCollision = "PLAY0586";

    /// <summary>
    /// A parameter and its target have incompatible types.
    /// </summary>
    public const string IncompatibleSpecificationParameterType = "PLAY0587";

    /// <summary>
    /// A declared table parameter is never referenced.
    /// </summary>
    public const string UnusedSpecificationParameter = "PLAY0588";

    /// <summary>
    /// The singular expansion API cannot represent a specification table.
    /// </summary>
    public const string SingularSpecificationTableExpansion = "PLAY0589";

    /// <summary>
    /// A legacy compliance marker spelling should be migrated to bare pii or secret.
    /// </summary>
    public const string LegacyComplianceMarker = "PLAY0565";

    /// <summary>
    /// A concept marker is not recognized.
    /// </summary>
    public const string UnknownComplianceMarker = "PLAY0566";

    /// <summary>
    /// A scope is not on secret or does not name subject, namespace or global.
    /// </summary>
    public const string InvalidSecretScope = "PLAY0567";

    /// <summary>
    /// A concept declares secret scope more than once.
    /// </summary>
    public const string DuplicateSecretScope = "PLAY0568";

    /// <summary>
    /// A pii secret concept declares a secret scope that cannot render.
    /// </summary>
    public const string SecretScopeIgnoredForPii = "PLAY0569";

    /// <summary>
    /// A personal data qualifier has an invalid marker or category.
    /// </summary>
    public const string InvalidPersonalDataQualifier = "PLAY0570";

    /// <summary>
    /// A concept declares more than one special category.
    /// </summary>
    public const string DuplicateSpecialCategory = "PLAY0571";

    /// <summary>
    /// A purpose declaration or field has invalid syntax.
    /// </summary>
    public const string InvalidPurposeDeclaration = "PLAY0596";

    /// <summary>
    /// A purpose uses a value outside a statutory vocabulary.
    /// </summary>
    public const string InvalidPurposeVocabulary = "PLAY0597";

    /// <summary>
    /// A purpose repeats a singleton field.
    /// </summary>
    public const string DuplicatePurposeField = "PLAY0598";

    /// <summary>
    /// A purpose name is declared more than once.
    /// </summary>
    public const string DuplicatePurposeDeclaration = "PLAY0599";

    /// <summary>
    /// A purpose reference does not resolve.
    /// </summary>
    public const string UnknownPurpose = "PLAY0600";

    /// <summary>
    /// A legitimate-interest statement and basis do not agree.
    /// </summary>
    public const string PurposeInterestMismatch = "PLAY0601";

    /// <summary>
    /// An opt-in check found personal data without purpose coverage.
    /// </summary>
    public const string PersonalDataWithoutPurpose = "PLAY0602";

    /// <summary>
    /// An opt-in check found special data without a processing condition.
    /// </summary>
    public const string SpecialDataWithoutCondition = "PLAY0603";

    /// <summary>
    /// An opt-in check found criminal data without authorization.
    /// </summary>
    public const string CriminalDataWithoutAuthorization = "PLAY0604";

    /// <summary>
    /// An opt-in check found a purpose without a lawful basis.
    /// </summary>
    public const string PurposeWithoutBasis = "PLAY0605";

    /// <summary>
    /// An opt-in check found an unreferenced purpose.
    /// </summary>
    public const string UnusedPurpose = "PLAY0606";

    /// <summary>
    /// Interaction alternatives require a click, double click, select or change trigger.
    /// </summary>
    public const string UnsupportedInteractionAlternatives = "PLAY0560";

    /// <summary>
    /// Interaction alternatives cannot mix with plain actions or an opaque guard.
    /// </summary>
    public const string MixedInteractionAlternatives = "PLAY0561";

    /// <summary>
    /// An interaction alternative or fallback has no actions.
    /// </summary>
    public const string InteractionAlternativeWithoutActions = "PLAY0562";

    /// <summary>
    /// An interaction alternative uses the label-headed one-line spelling instead of a block.
    /// </summary>
    public const string InlineInteractionAlternative = "PLAY0563";

    /// <summary>
    /// An item interaction uses a deprecated opaque where guard.
    /// </summary>
    public const string LegacyInteractionWhere = "PLAY0564";

    /// <summary>
    /// An event marks more than one property as its data subject.
    /// </summary>
    public const string DuplicateEventSubject = "PLAY0590";

    /// <summary>
    /// A subject property has an optional, collection, composite or unsupported identity type.
    /// </summary>
    public const string InvalidSubjectType = "PLAY0591";

    /// <summary>
    /// A subject property uses a personal data or secret concept rather than a surrogate identity.
    /// </summary>
    public const string ProtectedSubjectType = "PLAY0592";

    /// <summary>
    /// A subject modifier is used on a command, type or response instead of an event.
    /// </summary>
    public const string InvalidSubjectOwner = "PLAY0593";

    /// <summary>
    /// A read model subject modifier is not yet supported.
    /// </summary>
    public const string ReadModelSubjectNotSupported = "PLAY0594";

    /// <summary>
    /// The subject property modifier is duplicated or is not last in modifier order.
    /// </summary>
    public const string InvalidSubjectModifierOrder = "PLAY0595";

    /// <summary>
    /// A command produces a public event.
    /// </summary>
    [DiagnosticHint("Produce a private event from the command and publish it through an outbound Translate slice.")]
    public const string CommandProducesPublicEvent = "PLAY0607";

    /// <summary>
    /// A local public event is produced outside an explicit outbound translation.
    /// </summary>
    [DiagnosticHint("Produce a local public event only from a Translate slice declared 'direction outbound'.")]
    public const string PublicEventRequiresOutboundTranslation = "PLAY0608";

    /// <summary>
    /// An outbound translation does not produce exactly one local public event type.
    /// </summary>
    [DiagnosticHint("Make the outbound Translate slice produce exactly one local public event type.")]
    public const string OutboundPublicEventCount = "PLAY0609";

    /// <summary>
    /// A foreign public event is consumed outside an explicit inbound translation.
    /// </summary>
    [DiagnosticHint("Consume a foreign public event only from a Translate slice declared 'direction inbound'.")]
    public const string ForeignPublicEventConsumer = "PLAY0610";

    /// <summary>
    /// An outbound translation consumes an event that is not private and local.
    /// </summary>
    [DiagnosticHint("Have the outbound Translate slice consume private local events only.")]
    public const string OutboundTranslationInput = "PLAY0611";

    /// <summary>
    /// An inbound translation produces an event that is not private and local.
    /// </summary>
    [DiagnosticHint("Have the inbound Translate slice produce private local events only.")]
    public const string InboundTranslationOutput = "PLAY0612";

    /// <summary>
    /// A foreign public event is produced locally.
    /// </summary>
    [DiagnosticHint("Translate the foreign public event into a private local event instead of producing it.")]
    public const string ForeignPublicEventProduced = "PLAY0613";

    /// <summary>
    /// A translation using public events omits explicit direction.
    /// </summary>
    [DiagnosticHint("Add 'direction inbound' or 'direction outbound' once inside the Translate slice.")]
    public const string PublicTranslationRequiresDirection = "PLAY0614";

    /// <summary>
    /// A translation construct does not fit its direction.
    /// </summary>
    [DiagnosticHint("Move the external-data capture to a Translate slice declared 'direction inbound'.")]
    public const string TranslationConstructDirection = "PLAY0615";

    /// <summary>
    /// An explicitly inbound translation consumes an event that is not public and foreign.
    /// </summary>
    [DiagnosticHint("Have the inbound Translate slice consume foreign public events only.")]
    public const string InboundTranslationInput = "PLAY0616";

    /// <summary>
    /// An outbound translation produces a private event.
    /// </summary>
    [DiagnosticHint("Produce the one local public event from the outbound Translate slice, not a private event.")]
    public const string OutboundTranslationOutput = "PLAY0617";

    /// <summary>
    /// A projection or reducer targets an event outside an explicitly outbound Translate slice.
    /// </summary>
    [DiagnosticHint("Target an event from a projection or reducer only inside a Translate slice declared 'direction outbound'.")]
    public const string EventTargetOutsideOutboundTranslation = "PLAY0618";

    /// <summary>
    /// A capture reads <c>source events</c> outside an explicitly inbound Translate slice.
    /// </summary>
    [DiagnosticHint("Move 'source events' into a Translate slice declared 'direction inbound'.")]
    public const string EventsSourceOutsideInboundTranslation = "PLAY0619";

    /// <summary>
    /// A <c>source events</c> block does not consist of one or more <c>from &lt;Event&gt;</c> lines.
    /// </summary>
    [DiagnosticHint("Give 'source events' one or more distinct 'from <Event>' lines naming foreign public events from the same origin.")]
    public const string InvalidCaptureEventsSource = "PLAY0620";

    /// <summary>
    /// An <c>exposure for &lt;Owner&gt;</c> declaration, or one of its <c>property</c> lines, is malformed.
    /// </summary>
    public const string InvalidExposureDeclaration = "PLAY0621";

    /// <summary>
    /// An <c>exposure for &lt;Owner&gt;</c> names something that is not a layout, screen template or dialog template.
    /// </summary>
    public const string UnknownExposureOwner = "PLAY0622";

    /// <summary>
    /// Re-exposures of one component property form a cycle.
    /// </summary>
    public const string ReExposureCycle = "PLAY0623";

    /// <summary>
    /// A <c>reexposes &lt;Owner&gt;</c> names an owner that does not expose the same component property.
    /// </summary>
    public const string ReExposureBroken = "PLAY0624";

    /// <summary>
    /// An <c>instance &lt;Instance&gt;</c> block, or one of its <c>set</c>, <c>items</c> or <c>item</c> lines, is malformed.
    /// </summary>
    public const string InvalidInstanceContribution = "PLAY0625";

    /// <summary>
    /// An <c>instance &lt;Instance&gt;</c> names something that is not a screen, screen template or dialog template.
    /// </summary>
    public const string UnknownContributionInstance = "PLAY0626";

    /// <summary>
    /// An instance stores a value for a component property no exposure exposes.
    /// </summary>
    public const string ContributionNotExposed = "PLAY0627";

    /// <summary>
    /// An instance sets a single value on a collection exposure, or adds items to a property not exposed as a collection.
    /// </summary>
    public const string ContributionTypeMismatch = "PLAY0628";

    /// <summary>
    /// A template's <c>content &lt;slot&gt;</c> names a slot the template does not declare.
    /// </summary>
    public const string UnknownTemplateContentSlot = "PLAY0629";

    /// <summary>
    /// A navigation's <c>slot &lt;name&gt;</c> names a slot no layout, template or component declares.
    /// </summary>
    public const string UnknownNavigationSlot = "PLAY0630";

    /// <summary>
    /// A screen uses a template whose <c>scopes</c> do not include the screen's scope.
    /// </summary>
    public const string TemplateScopeMismatch = "PLAY0631";

    /// <summary>
    /// A component's package is not declared by any <c>ui profile</c>.
    /// </summary>
    public const string IncompatibleComponentPackage = "PLAY0632";

    /// <summary>
    /// A key modifier has an invalid owner, type or modifier combination.
    /// </summary>
    public const string InvalidReadModelKey = "PLAY0660";

    /// <summary>
    /// A single-instance lookup omits declared read-model key parts.
    /// </summary>
    [DiagnosticHint("Provide every key part in the lookup or untyped projection key block, and use a single-key query for a screen dialog.")]
    public const string IncompleteReadModelKey = "PLAY0661";

    /// <summary>
    /// A read-model lookup has invalid parts, shape or sources.
    /// </summary>
    [DiagnosticHint("Keep one key declaration: matching '<part> <Type>' lines in a composite query's 'by' block, or '<part> = <source>' lines in a composite read's 'by' block.")]
    public const string InvalidReadModelKeyLookup = "PLAY0662";

    /// <summary>
    /// A route is declared on a production outside a command.
    /// </summary>
    public const string ProductionRouteOutsideCommand = "PLAY0663";

    /// <summary>
    /// A production route repeats its command's route.
    /// </summary>
    public const string RedundantProductionRoute = "PLAY0664";

    /// <summary>
    /// An observer filter is malformed, unresolved or used with a non-event trigger.
    /// </summary>
    public const string InvalidObserverFilter = "PLAY0665";

    /// <summary>
    /// An observer filter excludes every statically known producer.
    /// </summary>
    public const string ObserverFilterExcludesEveryProducer = "PLAY0666";

    /// <summary>
    /// An identity block has an invalid header.
    /// </summary>
    public const string InvalidIdentityDeclaration = "PLAY0633";

    /// <summary>
    /// A document declares more than one identity block.
    /// </summary>
    public const string DuplicateIdentity = "PLAY0634";

    /// <summary>
    /// An identity detail or its implementation is malformed.
    /// </summary>
    public const string InvalidIdentityDetail = "PLAY0635";

    /// <summary>
    /// An identity detail names an unknown source kind.
    /// </summary>
    public const string UnknownIdentitySource = "PLAY0636";

    /// <summary>
    /// An identity detail has no source.
    /// </summary>
    public const string IdentityDetailWithoutSource = "PLAY0637";

    /// <summary>
    /// A claim or query identity source has a body.
    /// </summary>
    public const string IdentitySourceWithBody = "PLAY0638";

    /// <summary>
    /// Identity detail names are duplicated.
    /// </summary>
    public const string DuplicateIdentityDetail = "PLAY0639";

    /// <summary>
    /// An identity detail redeclares a built-in caller property.
    /// </summary>
    public const string BuiltInIdentityDetail = "PLAY0640";

    /// <summary>
    /// An identity source names an unknown or ambiguous query.
    /// </summary>
    public const string UnknownIdentityQuery = "PLAY0641";

    /// <summary>
    /// An identity source query is not keyed or returns a collection.
    /// </summary>
    public const string InvalidIdentityQuery = "PLAY0642";

    /// <summary>
    /// An identity query source omits its by expression.
    /// </summary>
    public const string IdentityQueryWithoutKey = "PLAY0643";

    /// <summary>
    /// An identity query key depends on something other than token built-ins or literals.
    /// </summary>
    public const string InvalidIdentityQueryKey = "PLAY0644";

    /// <summary>
    /// An identity source query's authorization depends on additional caller details.
    /// </summary>
    public const string IdentityQueryAuthorizationDependency = "PLAY0645";

    /// <summary>
    /// An identity detail's type does not match its query result type or nullability.
    /// </summary>
    public const string IdentityQueryTypeMismatch = "PLAY0646";

    /// <summary>
    /// A runs as declaration is malformed, repeated, misplaced, or has empty or duplicate roles.
    /// </summary>
    public const string InvalidReactionIdentity = "PLAY0647";

    /// <summary>
    /// A reaction invokes a gated command without declaring a command identity.
    /// </summary>
    public const string GatedInvocationWithoutIdentity = "PLAY0648";

    /// <summary>
    /// A declared reaction identity has neither invocations nor an implementation body.
    /// </summary>
    public const string UnusedReactionIdentity = "PLAY0649";

    /// <summary>
    /// A declared reaction role is referenced by no invoked command's effective gate.
    /// </summary>
    public const string UnusedReactionRole = "PLAY0650";

    /// <summary>
    /// A declared reaction identity definitely cannot satisfy an invoked command's effective gate.
    /// </summary>
    public const string UnsatisfiedReactionIdentity = "PLAY0651";

    /// <summary>
    /// A trigger producer does not require every role of an elevated reaction, or its gate is opaque.
    /// </summary>
    public const string ReactionPrivilegeEscalation = "PLAY0652";

    /// <summary>
    /// A concept header repeats a compliance marker with the same wire identity.
    /// </summary>
    public const string DuplicateComplianceMarker = "PLAY0653";

    /// <summary>
    /// A navigation contribution's <c>destination slot</c> or <c>destination dialog</c> names a slot or dialog template nothing declares.
    /// </summary>
    public const string UnknownNavigationDestination = "PLAY0654";

    /// <summary>
    /// A screen's <c>contribute to &lt;Point&gt;</c> names a contribution point no layout or template slot declares.
    /// </summary>
    public const string UnknownScreenContributionPoint = "PLAY0655";

    /// <summary>
    /// Template content nests templates in a cycle - a template's content uses itself, directly or through other templates.
    /// </summary>
    public const string TemplateNestingCycle = "PLAY0656";

    /// <summary>
    /// An enum mixes explicitly numbered and positional members.
    /// </summary>
    public const string MixedEnumerationNumbering = "PLAY0667";

    /// <summary>
    /// An enum declares the same number for more than one member.
    /// </summary>
    public const string DuplicateEnumerationNumber = "PLAY0668";

    /// <summary>
    /// An enum member number is outside the int32 range.
    /// </summary>
    public const string EnumerationNumberOutsideInt32 = "PLAY0669";

    /// <summary>
    /// An enum member number is not an optionally negative decimal integer without leading zeros.
    /// </summary>
    public const string MalformedEnumerationNumber = "PLAY0670";

    /// <summary>
    /// A positional enum used by an event property can be pinned to its current numbers.
    /// </summary>
    public const string UnpinnedStoredEnumeration = "PLAY0671";

    /// <summary>
    /// A generation strategy is unknown.
    /// </summary>
    public const string UnknownGenerationStrategy = "PLAY0672";

    /// <summary>
    /// A generation strategy argument is missing or malformed.
    /// </summary>
    public const string InvalidGenerationArgument = "PLAY0673";

    /// <summary>
    /// A generation modifier is not allowed for this strategy or primitive.
    /// </summary>
    public const string InvalidGenerationModifier = "PLAY0674";

    /// <summary>
    /// A generation modifier is repeated.
    /// </summary>
    public const string DuplicateGenerationModifier = "PLAY0675";

    /// <summary>
    /// A concept declares generation more than once.
    /// </summary>
    public const string DuplicateGeneration = "PLAY0676";

    /// <summary>
    /// A strategy cannot generate this concept primitive.
    /// </summary>
    public const string InvalidGenerationPrimitive = "PLAY0677";

    /// <summary>
    /// A generation prefix is not printable ASCII or exceeds 32 characters.
    /// </summary>
    public const string InvalidGenerationPrefix = "PLAY0678";

    /// <summary>
    /// A NanoID alphabet is not distinct printable ASCII of the required size.
    /// </summary>
    public const string InvalidGenerationAlphabet = "PLAY0679";

    /// <summary>
    /// A TypeID prefix does not satisfy TypeID 0.3.
    /// </summary>
    public const string InvalidTypeIdPrefix = "PLAY0680";

    /// <summary>
    /// A NanoID size or byte count is outside its supported range.
    /// </summary>
    public const string GenerationSizeOutsideRange = "PLAY0681";

    /// <summary>
    /// Sequence generation remains reserved until its design is admitted.
    /// </summary>
    public const string ReservedSequenceGeneration = "PLAY0682";

    /// <summary>
    /// A generated value has fewer than 64 random bits without uniqueness enforcement.
    /// </summary>
    public const string LowGenerationEntropy = "PLAY0683";

    /// <summary>
    /// A generated identifier has fewer than 64 random bits.
    /// </summary>
    public const string LowGeneratedIdentifierEntropy = "PLAY0684";

    /// <summary>
    /// A command response name is used in that command's failure continuation.
    /// </summary>
    public const string ResponseNameUsedOnFailure = "PLAY0685";

    /// <summary>
    /// Retired: event identity pins are carried to renderers by ESM v16 (decision 0075).
    /// </summary>
    [DiagnosticReservation(DiagnosticSeverity.Warning, retired: true)]
    public const string EventIdPinNotCarriedToRenderers = "PLAY0686";

    /// <summary>
    /// A capture's source events originate from several event stores.
    /// </summary>
    [DiagnosticHint("Split the capture into one capture per event store its source events come from.")]
    public const string CaptureEventsFromSeveralOrigins = "PLAY0687";

    /// <summary>
    /// A generated concept's strategy can produce a value violating a concept rule.
    /// </summary>
    public const string RefutedGeneratedConceptRule = "PLAY0688";

    /// <summary>
    /// A generated concept's rule cannot be proven for every generated value.
    /// </summary>
    public const string UnprovenGeneratedConceptRule = "PLAY0689";

    /// <summary>
    /// A reducer observes incompatible nominal instance identity domains or disagrees with a single-instance query.
    /// </summary>
    public const string ReducerIdentityMismatch = "PLAY0690";

    /// <summary>
    /// Generation support assessment exceeded a hard construction or counting budget.
    /// </summary>
    public const string GenerationSupportBudgetExceeded = "PLAY0691";

    /// <summary>
    /// A generation pattern has no admissible support on an assessed UTC date.
    /// </summary>
    public const string EmptyGenerationSupport = "PLAY0692";

    /// <summary>
    /// A reaction batches declaration is repeated, conflicting or outside the application root.
    /// </summary>
    public const string InvalidReactionBatchesDeclaration = "PLAY0693";

    /// <summary>
    /// A command reads declaration is repeated, conflicting or outside the application root.
    /// </summary>
    public const string InvalidCommandReadsDeclaration = "PLAY0780";

    /// <summary>
    /// A command decision read cannot be protected, with a closed refusal reason describing its shape or key.
    /// </summary>
    [DiagnosticArgumentDefinitions("command:declaration;The command declaring the read.", "read:text;The read model name or alias as the command reads it.", "readModel:declaration;The read model declaration that cannot be protected.", "reason:keyword=reducer|join|children|open-subscription|payload-key|by-parts|no-removal|empty-handled-set|named-source-or-stream|singleton|key-type|generated-key|optional-key|collection-key|stream-scope-required|all-streams|stream-id-required|stream-scope-mismatch|reducer-dependencies|reducer-filters|stream-reducer;The closed refusal reason, the name of the decision-read refusal.")]
    public const string UnprotectableDecisionRead = "PLAY0781";

    /// <summary>
    /// A protected command read omits its lookup property and the command has no declared identifier.
    /// </summary>
    [DiagnosticArgumentDefinitions("command:declaration;The command declaring the read.", "read:text;The read model name or alias as the command reads it.")]
    public const string DecisionReadWithoutIdentifier = "PLAY0782";

    /// <summary>
    /// A command declares both protected reads and concurrency, making its consistency boundary ambiguous.
    /// </summary>
    [DiagnosticArgumentDefinitions("command:declaration;The command declaring both reads and concurrency.")]
    public const string DecisionReadsWithConcurrency = "PLAY0783";

    /// <summary>
    /// A read path does not name a declared command read or alias.
    /// </summary>
    [DiagnosticArgumentDefinitions("path:text;The authored read path that resolves to no declared read and view property.", "read:text;The first path segment, the read name or alias that resolves to no declared read.", "command:declaration;The command whose read path is unknown.")]
    public const string UnknownReadPath = "PLAY0784";

    /// <summary>
    /// A read path names a view read more than once instead of a distinguishing alias.
    /// </summary>
    [DiagnosticArgumentDefinitions("path:text;The authored read path that names a repeated read model.", "read:text;The read model name read more than once.", "command:declaration;The command whose read path is ambiguous.")]
    public const string AmbiguousReadPath = "PLAY0785";

    /// <summary>
    /// A legacy command read has a typed repair offering the explicit protected-read preamble.
    /// </summary>
    public const string LegacyCommandReadsRepairAvailable = "PLAY0786";

    /// <summary>
    /// A directionless Translate slice reacts to an event its own capture appends.
    /// </summary>
    public const string DirectionlessTranslationReactsToOwnCapture = "PLAY0694";

    /// <summary>
    /// A pending command handler intent coexists with another handler occurrence.
    /// </summary>
    public const string PendingIntentWithOtherHandler = "PLAY0698";

    /// <summary>
    /// A command handler requires a constrained implementation attachment.
    /// </summary>
    [DiagnosticArgumentDefinitions("subject:declaration;The command whose handler requires a constrained implementation attachment.")]
    public const string CommandHandlerRequiresAttachment = "PLAY0800";

    /// <summary>A described command requires a target implementation.</summary>
    public const string DescribedCommandNotImplemented = "PLAY0695";

    /// <summary>A described command must declare at least one production.</summary>
    public const string DescribedCommandWithoutProductions = "PLAY0696";

    /// <summary>A described command's result contract requires unconditional productions.</summary>
    public const string DescribedCommandCardinalityNotAdmitted = "PLAY0697";

    /// <summary>
    /// A capture over events requires its key as a required property on every source event.
    /// </summary>
    [DiagnosticHint("Use 'key <property>' with a required payload property present on every source event, not a '$' context key.")]
    public const string CaptureEventsKeyNotRequired = "PLAY0700";

    /// <summary>
    /// A capture over events must be presented with event fixtures, not capture records.
    /// </summary>
    [DiagnosticHint("Present the capture with 'given <Event>' or 'when append <Event>' instead of a capture record.")]
    public const string CaptureEventsRecordFixture = "PLAY0701";

    /// <summary>
    /// A layout, screen template or dialog template declares no <c>category</c>. A blueprint package build treats it as an error (warnings as errors); an own template only warns.
    /// </summary>
    public const string TemplateCategoryMissing = "PLAY0720";

    /// <summary>
    /// A template reference's <c>version</c> is not a range Scene understands.
    /// </summary>
    public const string InvalidTemplateVersionRange = "PLAY0721";

    /// <summary>
    /// A <c>template blueprint</c> reference names a blueprint no <c>ui profile</c> lists in its <c>packages</c>.
    /// </summary>
    public const string UnknownTemplateBlueprint = "PLAY0722";

    // Navigation regions - topbar and sidebar of the application shell, with module level inherit, extend and override.

    /// <summary>
    /// Retired: navigation regions are outlets since Screenplay 6; a malformed outlet is PLAY0897.
    /// </summary>
    [DiagnosticReservation(DiagnosticSeverity.Error, retired: true)]
    public const string InvalidNavigationRegionDeclaration = "PLAY0740";

    /// <summary>
    /// A line in a navigation region is not a well formed <c>item &lt;id&gt; title "..." [icon X] [target Module[.Feature]] [slot name]</c> or <c>logo</c> line.
    /// </summary>
    [DiagnosticHint("Give the item one quoted or $strings title, no repeated options or invalid children, and pair any 'screen <Screen>' with 'target <Module>.<Feature>'.")]
    public const string InvalidNavigationItem = "PLAY0741";

    /// <summary>
    /// Retired: navigation regions are outlets since Screenplay 6; an outlet declared twice is PLAY0904.
    /// </summary>
    [DiagnosticReservation(DiagnosticSeverity.Error, retired: true)]
    public const string DuplicateNavigationRegion = "PLAY0742";

    /// <summary>
    /// A <c>logo</c> line is not <c>logo image "..." title "..."</c>.
    /// </summary>
    public const string InvalidNavigationLogo = "PLAY0743";

    /// <summary>
    /// A <c>logo</c> is declared in a module's navigation, or twice in one layout. The logo belongs to the application and is declared once.
    /// </summary>
    public const string NavigationLogoNotAllowed = "PLAY0744";

    /// <summary>
    /// Retired: navigation regions are outlets since Screenplay 6; a misplaced mode is PLAY0897.
    /// </summary>
    [DiagnosticReservation(DiagnosticSeverity.Error, retired: true)]
    public const string NavigationRegionModeNotAllowed = "PLAY0745";

    /// <summary>
    /// Retired: navigation regions are outlets since Screenplay 6, and any navigation outlet nests items.
    /// </summary>
    [DiagnosticReservation(DiagnosticSeverity.Error, retired: true)]
    public const string NavigationChildrenNotAllowed = "PLAY0746";

    /// <summary>
    /// Retired: navigation regions are outlets since Screenplay 6; a repeated item id is PLAY0905.
    /// </summary>
    [DiagnosticReservation(DiagnosticSeverity.Error, retired: true)]
    public const string NavDuplicateId = "PLAY0747";

    /// <summary>
    /// A navigation item has neither a target nor sub-items, or targets a module or feature that does not exist (Scene <c>navTargetMissing</c>).
    /// </summary>
    public const string NavTargetMissing = "PLAY0748";

    /// <summary>
    /// A navigation item renders into a slot no layout declares (Scene <c>navSlotUnknown</c>).
    /// </summary>
    public const string NavSlotUnknown = "PLAY0749";

    /// <summary>
    /// A module's own navigation item targets a different module; a module's items may only target the module itself (Scene <c>navTargetOutOfScope</c>).
    /// </summary>
    public const string NavTargetOutOfScope = "PLAY0750";

    /// <summary>
    /// A navigation item targets a module that has no feature to go to (Scene <c>navModuleWithoutFeatures</c>).
    /// </summary>
    public const string NavModuleWithoutFeatures = "PLAY0751";

    /// <summary>
    /// A module region that <c>overrides</c> the application's declares no items, so the region is empty in that module.
    /// </summary>
    public const string NavOverrideWithoutItems = "PLAY0752";

    // Toolbar buttons that invoke State Change slices.

    /// <summary>
    /// A toolbar <c>button</c> line is not <c>button &lt;id&gt; title "..." [slice &lt;Slice&gt;] [emphasis primary|secondary|quiet] [icon X]</c>: no or an unquoted title, an unknown or repeated part, or an unknown emphasis.
    /// </summary>
    public const string InvalidToolbarButton = "PLAY0760";

    /// <summary>
    /// A toolbar button's <c>slice</c> names no slice the document declares (Scene <c>toolbarButtonSliceNotFound</c>).
    /// </summary>
    public const string ToolbarButtonSliceNotFound = "PLAY0761";

    /// <summary>
    /// A toolbar button's <c>slice</c> is a State View, Automation or Translate slice. A button invokes State Change slices only (Scene <c>toolbarButtonSliceNotStateChange</c>).
    /// </summary>
    public const string ToolbarButtonSliceNotStateChange = "PLAY0762";

    /// <summary>
    /// A toolbar button names no <c>slice</c>. Legal while designing, but it invokes nothing (Scene <c>toolbarButtonSliceEmpty</c>).
    /// </summary>
    public const string ToolbarButtonWithoutSlice = "PLAY0763";

    /// <summary>
    /// A toolbar button's <c>slice</c> matches slices in more than one feature; qualify it with the feature or module.
    /// </summary>
    public const string ToolbarButtonSliceAmbiguous = "PLAY0764";

    /// <summary>
    /// Two buttons, or a button and an item, of one toolbar share an id.
    /// </summary>
    public const string DuplicateToolbarButton = "PLAY0765";

    /// <summary>
    /// Retired: feature and module toolbars are outlets since Screenplay 6, whose buttons name slices (PLAY0761).
    /// </summary>
    [DiagnosticReservation(DiagnosticSeverity.Warning, retired: true)]
    public const string FeatureToolbarCommandNotFound = "PLAY0808";

    /// <summary>
    /// A capture declares <c>is event source</c> on its key, but is not a <c>source events</c> capture with a single property key.
    /// </summary>
    public const string CaptureEventSourceKeyOutsideEvents = "PLAY0809";

    // sample data - design and preview time demo rows; the active pack is chosen once in the ui profile.

    /// <summary>
    /// A sample data line is not sample data &lt;Name&gt;.
    /// </summary>
    public const string InvalidSampleDataDeclaration = "PLAY0702";

    /// <summary>
    /// Two sample data blocks in the same document declare the same pack name.
    /// </summary>
    public const string DuplicateSampleDataPack = "PLAY0703";

    /// <summary>
    /// A line in a sample data block or one of its shape blocks is not title, locale, shape or row as it should be there, or repeats title or locale.
    /// </summary>
    public const string UnknownSampleDataDirective = "PLAY0704";

    /// <summary>
    /// A locale line in a sample data block is not locale &lt;BCP 47 tag&gt; such as nb-NO.
    /// </summary>
    public const string InvalidSampleDataLocale = "PLAY0705";

    /// <summary>
    /// A line in a row is not &lt;field&gt; = &lt;literal&gt;, or the value is not a string, number, true, false or null literal.
    /// </summary>
    public const string InvalidSampleDataValue = "PLAY0706";

    /// <summary>
    /// A sample data pack declares the same shape more than once.
    /// </summary>
    public const string DuplicateSampleDataShape = "PLAY0707";

    /// <summary>
    /// A row sets the same field more than once.
    /// </summary>
    public const string DuplicateSampleDataField = "PLAY0708";

    /// <summary>
    /// A pack shape names no read model, neither by name nor through a shape ... maps to ... line of a ui profile. Reported as a warning, because a blueprint may supply the read model.
    /// </summary>
    public const string UnknownSampleDataShape = "PLAY0709";

    /// <summary>
    /// A row field is not a property of the read model its shape supplies rows for.
    /// </summary>
    public const string UnknownSampleDataField = "PLAY0710";

    /// <summary>
    /// A row literal does not fit the type of the read model property: a string for a number, a number for text, null for a property that is not optional, and so on.
    /// </summary>
    public const string SampleDataTypeMismatch = "PLAY0711";

    /// <summary>
    /// A line in a ui profile sample data block is not active &lt;pack&gt;, active blueprint &lt;id&gt;, shape &lt;Shape&gt; maps to &lt;ReadModel&gt; or bind &lt;ReadModel&gt; to &lt;pack&gt;.
    /// </summary>
    public const string InvalidSampleDataSelection = "PLAY0712";

    /// <summary>
    /// A ui profile declares more than one sample data block or more than one active line, or repeats a shape ... maps to ... or bind ... to ... line.
    /// </summary>
    public const string DuplicateSampleDataSelection = "PLAY0713";

    /// <summary>
    /// A ui profile sample data block names a pack the document does not declare. A blueprint &lt;id&gt; pack is resolved by the build against its packages and is not checked here.
    /// </summary>
    public const string UnknownSampleDataPack = "PLAY0714";

    /// <summary>
    /// A shape ... maps to ... or bind ... to ... line names a read model the document does not declare.
    /// </summary>
    public const string UnknownSampleDataReadModel = "PLAY0715";

    /// <summary>
    /// A ui profile root template, shell option or new screens use template line is malformed, an option is repeated, or new screens use template is repeated.
    /// </summary>
    public const string InvalidProfileRootTemplate = "PLAY0788";

    /// <summary>
    /// A line in a ui profile identity or appearance block is not one the block accepts (color scheme &lt;word&gt;, accent "&lt;colour&gt;", corners &lt;word&gt;, font &lt;id&gt;, name "&lt;text&gt;", logo initials|icon|image &lt;value&gt;, show name &lt;true|false&gt;), a line is repeated, or a profile declares more than one identity or appearance block.
    /// </summary>
    public const string InvalidProfileAppearance = "PLAY0789";

    /// <summary>
    /// A ui profile declares more than one root template.
    /// </summary>
    public const string DuplicateProfileRootTemplate = "PLAY0798";

    /// <summary>
    /// A ui profile's root template, or its new screens use template default, names an own template the document does not declare.
    /// </summary>
    [DiagnosticArgumentDefinitions("profile:text;The ui profile that names the template.", "template:text;The template name that nothing declares, or the blueprint does not ship.", "blueprint:text?;The blueprint a template was expected from.")]
    public const string UnknownRootTemplate = "PLAY0790";

    /// <summary>
    /// A ui profile selects its shell with the legacy layout line instead of root template.
    /// </summary>
    [DiagnosticArgumentDefinitions("profile:text;The ui profile that uses the legacy `layout` line.", "template:text;The layout name the line selects.")]
    public const string LegacyProfileLayout = "PLAY0791";

    /// <summary>
    /// A ui profile's root template, or its new screens use template default, comes from a blueprint the profile does not list in its packages, or one the host's installed catalog does not contain.
    /// </summary>
    [DiagnosticArgumentDefinitions("profile:text;The ui profile that names the blueprint.", "template:text;The template that was taken from the blueprint.", "blueprint:text;The blueprint the profile does not list or the host has not installed.")]
    public const string UnknownRootBlueprint = "PLAY0792";

    /// <summary>
    /// A ui profile's root template pins a blueprint version range the installed blueprint does not satisfy.
    /// </summary>
    [DiagnosticArgumentDefinitions("profile:text;The ui profile that names the root template.", "template:text;The root template.", "blueprint:text;The blueprint whose installed version does not satisfy the pin.", "version:text;The version range that is pinned, or the default `^` pin of the installed version.")]
    public const string RootTemplateVersionNotSatisfied = "PLAY0793";

    /// <summary>
    /// A ui profile's root template cannot be the application's shell: it is not a layout or an application-scope root screen template.
    /// </summary>
    [DiagnosticArgumentDefinitions("profile:text;The ui profile that names the root template.", "template:text;The template that cannot be the application's shell.", "blueprint:text?;The blueprint the template comes from.")]
    public const string RootTemplateNotApplicable = "PLAY0794";

    /// <summary>
    /// A ui profile's root template has no slot for the screens' content.
    /// </summary>
    [DiagnosticArgumentDefinitions("profile:text;The ui profile that names the root template.", "template:text;The root template that has no content slot.", "blueprint:text?;The blueprint the template comes from.", "slot:text;The slot the screens' content is placed in.")]
    public const string RootTemplateWithoutContentSlot = "PLAY0795";

    /// <summary>
    /// A ui profile sets a shell option the root template does not expose.
    /// </summary>
    [DiagnosticArgumentDefinitions("profile:text;The ui profile that sets the option.", "template:text;The root template that does not expose the option.", "blueprint:text?;The blueprint the template comes from.", "option:text;The option name.")]
    public const string UnknownShellOption = "PLAY0796";

    /// <summary>
    /// The appearance color scheme is not light, dark or system, the accent is not a hex colour, the corners are not sharp, default or round, or an identity value is outside Scene's rules (a blank name, a logo of initials longer than two characters, an unknown logo icon, or an image that is not a PNG, JPG, SVG or WebP data URI of at most 400 KB).
    /// </summary>
    [DiagnosticArgumentDefinitions("profile:text;The ui profile whose appearance is invalid.", "value:text;The color scheme, accent, corners or identity value as authored.")]
    public const string InvalidAppearanceValue = "PLAY0797";

    /// <summary>
    /// A ui profile's new screens use template default names a template that cannot start a screen in a feature.
    /// </summary>
    [DiagnosticArgumentDefinitions("profile:text;The ui profile that names the template.", "template:text;The template that cannot start a screen in a feature.", "blueprint:text?;The blueprint the template comes from.")]
    public const string NewScreenTemplateNotApplicable = "PLAY0799";

    /// <summary>
    /// An event is used more than once in one projection level's event or join set.
    /// </summary>
    public const string DuplicateEventInProjectionScope = "PLAY0801";

    /// <summary>
    /// An event source has the reserved stored name Default, or an event stream has the reserved stored name All, including through an id pin.
    /// </summary>
    public const string ReservedStoredName = "PLAY0802";

    /// <summary>
    /// A performer query argument is sourced from context, which is not supported.
    /// </summary>
    [DiagnosticArgumentDefinitions("query:text;The performer query that declares the argument.", "argument:text;The context-sourced argument that cannot be supplied to the performer.")]
    public const string ContextSourcedPerformedQueryArgument = "PLAY0810";

    /// <summary>
    /// A <c>time zone</c> declaration is repeated, malformed or outside the application root.
    /// </summary>
    public const string InvalidTimeZoneDeclaration = "PLAY0812";

    /// <summary>
    /// A command <c>calendar</c> declaration is repeated or malformed.
    /// </summary>
    public const string InvalidCommandCalendar = "PLAY0813";

    /// <summary>
    /// A specification <c>given time zone</c> declaration is repeated or malformed.
    /// </summary>
    public const string InvalidSpecificationTimeZone = "PLAY0814";

    /// <summary>
    /// A specification <c>then invokes</c> declaration is malformed.
    /// </summary>
    public const string InvalidSpecificationInvocation = "PLAY0815";

    /// <summary>
    /// A specification states <c>then invokes</c> a command no reaction of its own slice invokes.
    /// </summary>
    [DiagnosticHint("State 'then invokes' only for a command that a reaction of the same slice invokes, or add that reaction.")]
    public const string UnreachableSpecificationInvocation = "PLAY0816";

    /// <summary>A handler possible-event declaration is malformed.</summary>
    public const string InvalidPossibleEventsDeclaration = "PLAY0822";

    /// <summary>A handler possible-event set violates its result contract.</summary>
    public const string InvalidPossibleEventSet = "PLAY0823";

    /// <summary>
    /// A composite key is written with braces that the indented form already makes redundant.
    /// </summary>
    public const string RedundantCompositeKeyBraces = "PLAY0824";

    /// <summary>
    /// An <c>authorize</c> declaration writes adjacent policies without the <c>and</c> they mean.
    /// </summary>
    public const string ImplicitAuthorizationConjunction = "PLAY0825";

    // The onboarding block - how people get into the application.

    /// <summary>
    /// An <c>onboarding</c> line carries anything beyond the keyword.
    /// </summary>
    public const string InvalidOnboardingDeclaration = "PLAY0826";

    /// <summary>
    /// A document or folder declares more than one onboarding block, and an application has at most one.
    /// </summary>
    public const string DuplicateOnboarding = "PLAY0827";

    /// <summary>
    /// An onboarding block is declared by an application that declares no <c>authentication</c> block.
    /// </summary>
    public const string OnboardingWithoutAuthentication = "PLAY0828";

    /// <summary>
    /// A line of an onboarding block is not one of its directives, or one of them is malformed or incomplete.
    /// </summary>
    public const string InvalidOnboardingDirective = "PLAY0829";

    /// <summary>
    /// An onboarding block states the same thing twice: a second <c>signup</c>, <c>legal terms</c>, <c>offering</c>,
    /// <c>emails</c> or <c>images</c>, a second invitation of one kind, or a second template for one email.
    /// </summary>
    public const string DuplicateOnboardingDirective = "PLAY0830";

    /// <summary>
    /// An invitation's <c>by</c>, <c>grant</c> or <c>as</c> names a persona nothing in the application declares.
    /// </summary>
    public const string UnknownOnboardingPersona = "PLAY0831";

    /// <summary>
    /// The <c>emails</c> block names an email onboarding does not send.
    /// </summary>
    public const string UnknownOnboardingEmail = "PLAY0832";

    /// <summary>
    /// A value is written as inline JSON (<c>{...}</c> or <c>[...]</c>). Screenplay has no JSON: objects and lists are indented blocks.
    /// </summary>
    public const string InlineJsonValue = "PLAY0833";

    /// <summary>A <c>statemachine</c> declaration is malformed: a bad header or an unexpected line, a missing or repeated <c>follows</c>, or a repeated state.</summary>
    [DiagnosticHint("Use 'statemachine <Name>' with one 'follows <ReadModel>' and uniquely named states, and correct the reported transition, entering clause or lifecycle specification.")]
    public const string InvalidStateMachineDeclaration = "PLAY0834";

    /// <summary>A state machine has no <c>initial</c> state, or more than one.</summary>
    [DiagnosticHint("Mark exactly one state 'initial'.")]
    public const string StateMachineInitialState = "PLAY0835";

    /// <summary>A state can never be reached from the initial state.</summary>
    [DiagnosticHint("Add a transition into this state from a reachable state, or remove it.")]
    public const string UnreachableState = "PLAY0836";

    /// <summary>A state that is not <c>final</c> has no transition out.</summary>
    [DiagnosticHint("Add a transition out of this state, or mark it 'final' if it ends the lifecycle.")]
    public const string StateWithNoWayOut = "PLAY0837";

    /// <summary>A <c>final</c> state declares transitions out.</summary>
    [DiagnosticHint("Remove the outgoing transitions, or remove 'final' if the lifecycle should continue from this state.")]
    public const string FinalStateWithTransitions = "PLAY0838";

    /// <summary>A transition, or a workflow trigger that names a state machine state, targets a state the state machine does not declare.</summary>
    [DiagnosticHint("Declare the target state in the state machine, or correct the state name.")]
    public const string UnknownState = "PLAY0839";

    /// <summary>A state machine names an event, read model, command or workflow that is not declared.</summary>
    [DiagnosticHint("Declare the read model, event, command or workflow the state machine names, or correct its name.")]
    public const string UnknownStateMachineReference = "PLAY0840";

    /// <summary>A state machine or workflow condition reads a property the subject read model does not have.</summary>
    [DiagnosticHint("Read only properties the subject read model has, and iterate only a collection property.")]
    public const string UnknownConditionProperty = "PLAY0841";

    /// <summary>Two unguarded transitions on the same event leave one state, so the second can never be taken.</summary>
    [DiagnosticHint("Guard one of the transitions on the same event, or remove the duplicate.")]
    public const string AmbiguousStateTransitions = "PLAY0842";

    /// <summary>A <c>workflow</c> declaration is malformed: a bad header or node line, a missing <c>for</c>, a repeated node name or an unreadable duration.</summary>
    [DiagnosticHint("Use 'workflow <Name>' with one 'for <ReadModel>' and uniquely named nodes, and correct the reported node, duration, edge or lifecycle specification.")]
    public const string InvalidWorkflowDeclaration = "PLAY0843";

    /// <summary>A workflow declares no <c>trigger</c> node.</summary>
    [DiagnosticHint("Add a trigger node so something starts a run.")]
    public const string WorkflowWithoutTrigger = "PLAY0844";

    /// <summary>A workflow node can never be reached from a trigger.</summary>
    public const string UnreachableWorkflowNode = "PLAY0845";

    /// <summary>A workflow edge points at a node the workflow does not declare.</summary>
    [DiagnosticHint("Point the edge at a node the workflow declares, or declare the node.")]
    public const string UnknownWorkflowNode = "PLAY0846";

    /// <summary>A workflow edge leaves a node by an outlet its node kind does not have.</summary>
    [DiagnosticHint("Use an outlet supported by the node kind, or choose a non-reserved name for a 'decide' outlet.")]
    public const string UnknownWorkflowOutlet = "PLAY0847";

    /// <summary>A <c>decide</c> node does not name exactly two outlets, or an outlet leads nowhere.</summary>
    [DiagnosticHint("Give the decide node exactly two outlets, the first for when the condition holds, and point each at a node.")]
    public const string WorkflowDecisionOutletWithoutTarget = "PLAY0848";

    /// <summary>A <c>wait</c> for an event or an <c>approval</c> has no expiry, so a run can wait forever.</summary>
    public const string WorkflowWithoutExpiry = "PLAY0849";

    /// <summary>A <c>join</c> node has a single incoming branch, so it joins nothing.</summary>
    public const string WorkflowJoinWithOneBranch = "PLAY0850";

    /// <summary>A workflow names a command, event, role, state machine, state, read model or property that is not declared.</summary>
    [DiagnosticHint("Correct the named reference, use a persona or policy for 'by', and ensure a referenced state machine follows the workflow subject and 'foreach' names a collection on that subject.")]
    public const string UnknownWorkflowReference = "PLAY0851";

    /// <summary>
    /// An application <c>time zone</c>, a command or query <c>calendar</c> or a specification <c>given time zone</c> names an id that is not a known IANA time zone.
    /// </summary>
    public const string UnknownTimeZone = "PLAY0852";

    /// <summary>
    /// A command or query <c>calendar from $context.&lt;member&gt;</c> names neither the trusted <c>timeZone</c> member nor a declared time-zone member.
    /// </summary>
    public const string InvalidCalendarContextMember = "PLAY0853";

    /// <summary>A context block is malformed, repeated or outside the application root.</summary>
    public const string InvalidContextDeclaration = "PLAY0854";

    /// <summary>A context member has a type other than <c>time zone</c>.</summary>
    public const string UnknownContextMemberType = "PLAY0855";

    /// <summary>A context block declares the same member name more than once.</summary>
    public const string DuplicateContextMember = "PLAY0856";

    /// <summary>A context member uses a reserved built-in context name.</summary>
    public const string ReservedContextMemberName = "PLAY0857";

    /// <summary>A read model repeats the idempotent <c>passive</c> directive.</summary>
    public const string RepeatedPassiveDirective = "PLAY0858";

    /// <summary>A query or screen consumes a passive read model, which only commands may read.</summary>
    [DiagnosticHint("Query and show only read models that are not passive, because a passive read model is replayed for command decisions only.")]
    public const string PassiveReadModelObserved = "PLAY0859";

    /// <summary>A passive read model is not read by any command.</summary>
    public const string PassiveReadModelNotRead = "PLAY0860";

    /// <summary>A condition exceeds the supported nesting or constructed expression depth of 128.</summary>
    public const string ConditionDepthExceeded = "PLAY0861";

    /// <summary>A <c>graph</c>, its <c>node</c> or <c>edge</c> declaration, or one of their body lines is malformed.</summary>
    public const string InvalidGraphDeclaration = "PLAY0862";

    /// <summary>A graph property is not a primitive, a concept over a primitive, or an array of those.</summary>
    public const string InvalidGraphPropertyType = "PLAY0863";

    /// <summary>A graph node declares no <c>key</c> property or more than one.</summary>
    public const string InvalidGraphNodeKey = "PLAY0864";

    /// <summary>A graph edge names a source or target label the graph does not declare.</summary>
    public const string UnknownGraphEdgeEndpoint = "PLAY0865";

    /// <summary>A graph projection names a graph that is not declared.</summary>
    public const string UnknownGraphProjectionTarget = "PLAY0866";

    /// <summary>A graph projection builds a node or edge its graph does not declare.</summary>
    public const string UnknownGraphProjectionElement = "PLAY0867";

    /// <summary>A graph projection or specification names a property the declared node or edge does not have.</summary>
    public const string UnknownGraphProperty = "PLAY0868";

    /// <summary><c>detach</c> is written on an edge removal.</summary>
    public const string InvalidGraphEdgeRemoval = "PLAY0869";

    /// <summary>A node removal omits <c>detach</c> although edges attach to the label.</summary>
    public const string MissingGraphDetach = "PLAY0870";

    /// <summary>An edge's <c>identified by</c> names an undeclared property.</summary>
    public const string UnknownGraphEdgeIdentity = "PLAY0871";

    /// <summary>A graph projection uses a read-model-only construct.</summary>
    public const string UnsupportedGraphProjectionConstruct = "PLAY0872";

    /// <summary>A graph projection block or handler is malformed.</summary>
    public const string InvalidGraphProjection = "PLAY0873";

    /// <summary>A graph, node label, edge type or element property is declared twice.</summary>
    public const string DuplicateGraphElement = "PLAY0874";

    /// <summary>A <c>given graph</c> or <c>then graph</c> step is malformed.</summary>
    public const string InvalidGraphSpecification = "PLAY0875";

    /// <summary>A graph specification step names an undeclared graph, node label or edge type.</summary>
    public const string UnknownGraphSpecificationReference = "PLAY0876";

    /// <summary>A graph projection is declared outside a slice.</summary>
    public const string GraphProjectionOutsideSlice = "PLAY0877";

    /// <summary>A graph query is malformed: its header, a pattern, a condition or a return.</summary>
    public const string InvalidGraphQuery = "PLAY0878";

    /// <summary>A graph query names an undeclared graph, node label, edge type, alias or property.</summary>
    public const string UnknownGraphQueryReference = "PLAY0879";

    /// <summary>A graph query hop names an edge that does not connect the two labels in that direction.</summary>
    public const string GraphQueryEdgeMismatch = "PLAY0880";

    /// <summary>A graph query does not return exactly the properties of its read model, or returns a property of an incompatible type.</summary>
    public const string GraphQueryReturnMismatch = "PLAY0881";

    /// <summary>A graph query condition names an argument the query does not declare, or compares incompatible types.</summary>
    public const string GraphQueryArgumentMismatch = "PLAY0882";

    /// <summary>A property returned from an optional match is assigned to a read-model property that is not optional.</summary>
    public const string GraphQueryOptionalReturn = "PLAY0883";

    /// <summary>A graph query uses an alias twice.</summary>
    public const string DuplicateGraphQueryAlias = "PLAY0884";

    /// <summary>A graph query uses a construct this version does not have: variable-length paths, or, ranges, functions and aggregates.</summary>
    public const string UnsupportedGraphQueryConstruct = "PLAY0885";

    /// <summary>A graph handler iterates something this version cannot iterate: a nested collection, an item of another collection, or a collection that is not a list of a composite type.</summary>
    public const string UnsupportedGraphForEach = "PLAY0886";

    /// <summary>
    /// A <c>user</c> declaration is not <c>user &lt;name&gt; ["&lt;display name&gt;"] [as &lt;Persona&gt;, ...]</c>.
    /// </summary>
    public const string InvalidUserDeclaration = "PLAY0887";

    /// <summary>
    /// A <c>user</c> plays a persona no <c>persona</c> declaration names.
    /// </summary>
    [DiagnosticHint("Declare the persona with 'persona <Name>' or give the user a persona that is declared.")]
    public const string UnknownUserPersona = "PLAY0888";

    /// <summary>
    /// Two <c>user</c> declarations carry the same name.
    /// </summary>
    [DiagnosticHint("Give each user a unique name or remove the duplicate declaration.")]
    public const string DuplicateUser = "PLAY0889";

    /// <summary>
    /// A component declares <c>outlet &lt;name&gt;</c>, which Screenplay 6 writes <c>slot &lt;name&gt;</c>.
    /// </summary>
    public const string RemovedComponentOutlet = "PLAY0890";

    /// <summary>
    /// A navigation contribution declares <c>destination outlet &lt;name&gt;</c>, which Screenplay 6 writes <c>destination slot &lt;name&gt;</c>.
    /// </summary>
    public const string RemovedDestinationOutlet = "PLAY0891";

    /// <summary>
    /// A navigation declares <c>outlet &lt;name&gt;</c>, which Screenplay 6 writes <c>slot &lt;name&gt;</c>.
    /// </summary>
    public const string RemovedNavigationOutlet = "PLAY0892";

    /// <summary>
    /// A layout, screen template or dialog template declares <c>outlet &lt;name&gt;</c> with no kind, which Screenplay 6 writes <c>slot &lt;name&gt;</c>.
    /// An outlet with a kind - <c>outlet &lt;name&gt; of actions</c> - is an item list.
    /// </summary>
    public const string RemovedTemplateOutlet = "PLAY0893";

    /// <summary>
    /// A layout or module declares <c>navigation topbar|sidebar</c>, which Screenplay 6 writes <c>outlet &lt;name&gt; of navigation</c> on the layout
    /// and <c>outlet &lt;name&gt; inherits|extends|overrides</c> on a module.
    /// </summary>
    public const string RemovedNavigationRegion = "PLAY0894";

    /// <summary>
    /// A slot declares <c>contributes &lt;Point&gt;</c>, which Screenplay 6 writes <c>outlet &lt;Point&gt; of navigation</c>.
    /// </summary>
    public const string RemovedSlotContribution = "PLAY0895";

    /// <summary>
    /// A feature or module declares <c>toolbar &lt;name&gt;</c>, which Screenplay 6 writes <c>outlet &lt;name&gt; extends</c>.
    /// </summary>
    public const string RemovedFeatureToolbar = "PLAY0896";

    /// <summary>
    /// An <c>outlet</c> line is malformed, names an unknown kind, declares a kind below a layout or template, states a mode on a layout or
    /// template, or lists items under <c>inherits</c>.
    /// </summary>
    public const string InvalidOutletDeclaration = "PLAY0897";

    /// <summary>
    /// A line inside an outlet or a contribution is not an item form - <see langword="default"/>, <c>button</c>, <c>group</c>, <c>filter</c>, <c>tab</c>,
    /// <c>stat</c>, <c>item</c>, <c>hide</c>, <c>before</c> or <c>after</c> - or one of those is malformed.
    /// </summary>
    public const string InvalidOutletItem = "PLAY0898";

    /// <summary>
    /// A <c>hide</c>, <c>before</c> or <c>after</c> names an item the inherited outlet does not have.
    /// </summary>
    public const string OutletItemNotInherited = "PLAY0899";

    /// <summary>
    /// An outlet item is of the wrong kind for its outlet - a tab in an actions outlet, a button in a filters outlet.
    /// </summary>
    public const string OutletItemWrongKind = "PLAY0900";

    /// <summary>
    /// A filter sets a parameter the query does not have.
    /// </summary>
    public const string OutletFilterParameterUnknown = "PLAY0901";

    /// <summary>
    /// A stat reads its value from a query that returns a list - a stat needs a single result.
    /// </summary>
    public const string OutletStatFromListQuery = "PLAY0902";

    /// <summary>
    /// A <c>contribute to</c>, or a lower level's <c>outlet &lt;name&gt; inherits|extends|overrides</c>, names an outlet no layout or template declares.
    /// </summary>
    public const string UnknownOutlet = "PLAY0903";

    /// <summary>
    /// A layout, template, module, feature or screen declares the same outlet twice.
    /// </summary>
    public const string DuplicateOutlet = "PLAY0904";

    /// <summary>
    /// Two items of one outlet share an id, or a lower level's item repeats the id of an inherited one.
    /// </summary>
    public const string DuplicateOutletItem = "PLAY0905";

    /// <summary>
    /// A screen's <c>fits</c> line is malformed: it names a place other than dialog, drawer, pane, panel or page, names one twice, the screen has two, or it is a template's <c>fits slot</c>.
    /// </summary>
    public const string InvalidScreenFits = "PLAY0906";

    /// <summary>
    /// A hook <c>runs</c> a slice whose command has an input nothing supplies without a form.
    /// </summary>
    public const string RunsHookNeedsForm = "PLAY0907";

    /// <summary>
    /// A hook opens a State Change slice that has no screen and cannot run - an input needs a form, or the hook names a place to open it in.
    /// </summary>
    public const string HookToScreenlessSlice = "PLAY0908";

    /// <summary>
    /// A hook <c>opens in slot</c> a slot the template that offers its outlet does not declare.
    /// </summary>
    public const string HookSlotNotDeclared = "PLAY0909";

    /// <summary>
    /// A hook <c>opens in slot</c> a slot the screen it is on already fills.
    /// </summary>
    public const string HookSlotAlreadyFilled = "PLAY0910";

    /// <summary>
    /// A hook <c>opens in slot</c> a slot whose role the slice's screen does not list in what it <c>fits</c>.
    /// </summary>
    public const string HookSlotRoleNotFitted = "PLAY0911";

    /// <summary>
    /// A component on a screen is bound to nothing and given no value, so all it can show is sample text.
    /// </summary>
    public const string UnboundScreenText = "PLAY0912";

    /// <summary>
    /// A form field's <c>choose from query</c> line is malformed, names a query that is not a list query, or shows a field its rows do not have.
    /// </summary>
    public const string InvalidFormFieldChoices = "PLAY0913";

    /// <summary>
    /// A <c>show &lt;Screen&gt; by &lt;param&gt; from &lt;element&gt;.selection</c> line is malformed, stands outside a template slot, or names a screen or element that does not exist.
    /// </summary>
    public const string InvalidScreenShow = "PLAY0914";

    /// <summary>
    /// A button or item's <c>enabled when</c> reads <c>item</c>, but it acts <c>for screen</c>, so there is no item to read.
    /// </summary>
    public const string EnabledWhenWithoutItem = "PLAY0915";

    /// <summary>
    /// A <c>design system</c> line or block is malformed: an unknown section, an unknown token category, a bad line shape, or a repeated section.
    /// </summary>
    public const string InvalidDesignSystemDeclaration = "PLAY0916";

    /// <summary>
    /// The application declares a second <c>design system</c>; an application has exactly one.
    /// </summary>
    public const string DuplicateDesignSystem = "PLAY0917";

    /// <summary>
    /// A theme block or a design system names a mode the design system's <c>modes</c> does not declare.
    /// </summary>
    public const string UnknownDesignMode = "PLAY0918";

    /// <summary>
    /// The same token, component, variant, state, palette entry or value is declared twice.
    /// </summary>
    public const string DuplicateDesignToken = "PLAY0919";

    /// <summary>
    /// A theme assigns a value to a token the design system does not declare.
    /// </summary>
    public const string ThemeValueForUndeclaredToken = "PLAY0920";

    /// <summary>
    /// A theme implementing a design system gives a color token no value in a declared mode.
    /// </summary>
    public const string ColorTokenMissingModeValue = "PLAY0921";

    /// <summary>
    /// A design reference (<c>palette.&lt;name&gt;</c>, <c>&lt;category&gt;.&lt;name&gt;</c>) names nothing that is declared.
    /// </summary>
    public const string UnresolvedDesignReference = "PLAY0922";

    /// <summary>
    /// Design references refer to each other in a loop, so no value can be resolved.
    /// </summary>
    public const string DesignReferenceCycle = "PLAY0923";

    /// <summary>
    /// A component part references a token of a category it cannot take, for example <c>background = space.sm</c>.
    /// </summary>
    public const string DesignPartCategoryMismatch = "PLAY0924";

    /// <summary>
    /// A theme <c>implements</c> a design system the application does not declare.
    /// </summary>
    public const string ThemeImplementsUnknownDesignSystem = "PLAY0925";

    /// <summary>
    /// A ui profile's theme does not implement the application's design system.
    /// </summary>
    public const string ProfileThemeDoesNotImplementDesignSystem = "PLAY0926";

    /// <summary>
    /// The design system's <c>default theme</c> is missing, names no theme, or names a theme that does not implement the design system.
    /// </summary>
    public const string InvalidDefaultTheme = "PLAY0927";

    /// <summary>
    /// A component's text and background resolve, in some theme and mode, to a pair below the design system's contrast rule.
    /// </summary>
    public const string ContrastBelowRule = "PLAY0928";

    /// <summary>
    /// The <c>accent</c>, <c>corners</c> or <c>font</c> line of a ui profile's <c>appearance</c> is deprecated; the value belongs in the selected theme.
    /// </summary>
    public const string DeprecatedAppearanceMember = "PLAY0929";

    /// <summary>
    /// A theme's <c>implements</c>, <c>palette</c>, <c>values</c> or mode block is malformed or repeated.
    /// </summary>
    public const string InvalidThemeBlock = "PLAY0930";

    /// <summary>
    /// A <c>sink &lt;Name&gt; for readmodels|graphs</c> declaration, or a <c>sink &lt;Name&gt;</c> directive in a read model or graph, is malformed.
    /// </summary>
    public const string InvalidSinkDeclaration = "PLAY0931";

    /// <summary>
    /// Two sinks share a name. Sink names are unique application-wide, compared ordinally and ignoring case.
    /// </summary>
    public const string DuplicateSink = "PLAY0932";

    /// <summary>
    /// A graph names a sink the application does not declare. A read model's <c>sink &lt;Name&gt;</c> line naming no declared
    /// sink is a property named <c>sink</c>, not this diagnostic.
    /// </summary>
    public const string UnknownSink = "PLAY0933";

    /// <summary>
    /// A read model names a <c>for graphs</c> sink, or a graph names a <c>for readmodels</c> sink.
    /// </summary>
    public const string SinkKindMismatch = "PLAY0934";

    /// <summary>
    /// A passive read model names a sink; a passive read model is never materialized, so it has no sink.
    /// </summary>
    public const string PassiveReadModelSink = "PLAY0935";

    /// <summary>
    /// A read model or graph names two different sinks.
    /// </summary>
    public const string ConflictingSinkDirective = "PLAY0936";

    /// <summary>
    /// A read model or graph repeats the same <c>sink</c> directive; the repeat changes nothing.
    /// </summary>
    public const string RepeatedSinkDirective = "PLAY0937";

    /// <summary>
    /// A declared sink is named by no read model or graph.
    /// </summary>
    public const string UnusedSink = "PLAY0938";

    /// <summary>
    /// A read model's line <c>sink &lt;Type&gt;</c> stays a property named <c>sink</c>, but its type differs only in case
    /// from a declared sink, so the author probably meant the sink directive.
    /// </summary>
    public const string SinkNameCaseMismatch = "PLAY0939";

    /// <summary>
    /// A <c>storyline</c> declaration is not <c>storyline &lt;Name&gt; ["&lt;title&gt;"]</c>.
    /// </summary>
    public const string InvalidStorylineDeclaration = "PLAY0940";

    /// <summary>
    /// A line in a storyline body is not <c>&lt;kind&gt; &lt;reference&gt; ["&lt;note&gt;"]</c> or <c>description</c>, or a step has a nested line.
    /// </summary>
    public const string InvalidStorylineStep = "PLAY0941";

    /// <summary>
    /// A storyline step names an element no declaration of that kind matches.
    /// </summary>
    public const string UnknownStorylineElement = "PLAY0942";

    /// <summary>
    /// Two <c>storyline</c> declarations carry the same name.
    /// </summary>
    [DiagnosticHint("Give each storyline a unique name or remove the duplicate declaration.")]
    public const string DuplicateStoryline = "PLAY0943";

    /// <summary>An agents declaration is malformed.</summary>
    public const string InvalidAgentsDeclaration = "PLAY0964";

    /// <summary>The application declares more than one agents block.</summary>
    public const string DuplicateAgentsDeclaration = "PLAY0965";

    /// <summary>An exposed operation does not resolve to an existing operation of its kind.</summary>
    public const string UnknownAgentOperation = "PLAY0966";

    /// <summary>An exposed operation reference has multiple candidates.</summary>
    public const string AmbiguousAgentOperation = "PLAY0967";

    /// <summary>An operation is exposed more than once.</summary>
    public const string DuplicateAgentOperation = "PLAY0968";

    /// <summary>An exposed operation needs a nonempty literal description.</summary>
    public const string AgentOperationMissingDescription = "PLAY0969";

    /// <summary>An exposed operation needs exactly one explicit scope.</summary>
    public const string AgentOperationMissingScope = "PLAY0970";

    /// <summary>A command cannot be exposed with read scope.</summary>
    public const string AgentCommandRequiresWriteScope = "PLAY0971";

    /// <summary>An agents block needs exactly one tokens declaration.</summary>
    public const string AgentTokensMissing = "PLAY0972";

    /// <summary>The agent token kind is not supported.</summary>
    public const string UnsupportedAgentTokenKind = "PLAY0973";

    /// <summary>Agent approval is not supported.</summary>
    public const string AgentApprovalNotSupported = "PLAY0974";

    /// <summary>A block-wide scope is not allowed.</summary>
    public const string GlobalAgentScope = "PLAY0975";

    /// <summary>Some model operations are not in the explicit agent allowlist.</summary>
    public const string UnexposedAgentOperations = "PLAY0976";

    /// <summary>The agents block explicitly exposes no operations.</summary>
    public const string AgentsExposeNothing = "PLAY0977";

    /// <summary>Comparison found a newly exposed operation.</summary>
    [DiagnosticReservation(DiagnosticSeverity.Warning)]
    public const string NewlyExposedAgentOperation = "PLAY0978";

    /// <summary>Comparison found a loosened agent token requirement.</summary>
    [DiagnosticReservation(DiagnosticSeverity.Warning)]
    public const string WidenedAgentOperation = "PLAY0979";

    /// <summary>An exposed operation has no applicable model authorization gate.</summary>
    public const string UngatedAgentOperation = "PLAY0980";

    /// <summary>A global query cannot be exposed to agents.</summary>
    public const string AgentGlobalQueryRefused = "PLAY0981";

    /// <summary>
    /// No longer reported: ESM v79 gives performed and graph queries operation identities, so agents may expose them. The number stays reserved.
    /// </summary>
    [DiagnosticReservation(DiagnosticSeverity.Error, retired: true)]
    public const string UnsupportedAgentQueryKind = "PLAY0982";

    /// <summary>A system declares two abilities whose names are equal ignoring case.</summary>
    public const string DuplicateAbility = "PLAY0983";

    /// <summary>An ability's effect class is not <c>safe</c>, <c>idempotent</c> or <c>once</c>.</summary>
    public const string InvalidAbilityEffectClass = "PLAY0984";

    /// <summary>An ability outcome is named like a reserved outlet (<c>next</c>, <c>refused</c>, <c>failed</c>, <c>returned</c> or <c>expired</c>).</summary>
    public const string ReservedAbilityOutcomeName = "PLAY0985";

    /// <summary>An ability input or returned field names a type that is not declared.</summary>
    public const string UnknownAbilityType = "PLAY0986";

    /// <summary>An invocation names a system or ability that is not declared.</summary>
    public const string UnknownInvocationTarget = "PLAY1001";

    /// <summary>An invocation branch or workflow outlet names an outcome the ability does not declare.</summary>
    public const string UnknownInvocationOutcome = "PLAY1002";

    /// <summary>An invocation leaves a declared ability input unmapped.</summary>
    public const string MissingAbilityInput = "PLAY1003";

    /// <summary>An invocation maps an input the ability does not declare, or maps one twice.</summary>
    public const string UnknownAbilityInput = "PLAY1004";

    /// <summary>An invocation maps an input from a source whose type is incompatible.</summary>
    public const string IncompatibleAbilityInputMapping = "PLAY1005";

    /// <summary>An invocation declares two branches or outlets for the same selector.</summary>
    public const string DuplicateInvocationBranch = "PLAY1006";

    /// <summary>An outlet or branch can never be taken, such as <c>expired</c> on an ability that does not answer later.</summary>
    public const string UnreachableInvocationOutlet = "PLAY1007";

    /// <summary><c>$result</c>, <c>$outcome</c> or <c>$failure</c> is read where no matching branch is in scope.</summary>
    public const string InvocationValueOutsideBranch = "PLAY1008";

    /// <summary>A workflow reads a node's returned value through a path not guaranteed to have passed that node.</summary>
    public const string NonDominatingNodeRead = "PLAY1009";

    /// <summary>An <c>answers later</c> ability is invoked from a reaction, which has no place to wait.</summary>
    public const string AnswersLaterInReaction = "PLAY1010";

    /// <summary>An <c>answers later</c> ability is invoked from a state machine, which has no data to hold the answer.</summary>
    public const string AnswersLaterInStateMachine = "PLAY1011";

    /// <summary>An approval's <c>via</c> ability does not answer later with <c>approved</c> and <c>rejected</c> outcomes.</summary>
    public const string ApprovalViaAbilityLacksOutcomes = "PLAY1012";

    /// <summary>A <c>compute</c> node is malformed: it has no returns, no body, or an invalid outlet set.</summary>
    public const string InvalidComputeDeclaration = "PLAY1013";

    /// <summary>A reaction trigger combines <c>invokes</c> with an attached body.</summary>
    public const string InvocationWithAttachedBody = "PLAY1014";

    /// <summary>A <c>once</c> ability is invoked with <c>attempts</c> greater than one.</summary>
    public const string OnceAbilityRetried = "PLAY1015";

    /// <summary>Result branches are not allowed on this invocation: a workflow node, state machine or operation phase handles results elsewhere.</summary>
    public const string InvocationBranchesNotAllowed = "PLAY1016";

    /// <summary>A <c>given &lt;System&gt;.&lt;Ability&gt; returns|answers|fails</c> step names an ability, outcome or returned field the system does not declare.</summary>
    public const string InvalidAbilityAnswer = "PLAY1017";

    /// <summary>A <c>secret</c> declaration is not <c>secret &lt;Name&gt;</c> with an optional description, or is not at the top level.</summary>
    public const string InvalidSecretDeclaration = "PLAY0990";

    /// <summary>Two <c>secret</c> declarations have names that are equal ignoring case.</summary>
    public const string DuplicateSecret = "PLAY0991";

    /// <summary>A system setting maps <c>from secret</c> a name that no <c>secret</c> declaration provides.</summary>
    public const string UnknownSecret = "PLAY0992";

    /// <summary>A declared <c>secret</c> is not mapped by any system setting.</summary>
    public const string UnusedSecret = "PLAY0993";

    /// <summary>A system maps the same setting more than once for production, or more than once for the same rehearsal.</summary>
    public const string DuplicateSystemSetting = "PLAY0994";

    /// <summary>A system maps a setting that its extension's contract does not declare.</summary>
    public const string UnknownSystemSetting = "PLAY0995";

    /// <summary>A system gives a literal value to a setting its extension's contract declares as secret.</summary>
    public const string SecretSettingLiteral = "PLAY0996";

    /// <summary>A system maps a secret to a setting its extension's contract declares as public, which would reach the browser.</summary>
    public const string SecretOnPublicSetting = "PLAY0997";

    /// <summary>An extension contract file is malformed: an unknown line, a bad shape or no <c>extension</c> declaration.</summary>
    public const string InvalidExtensionContract = "PLAY0998";

    /// <summary>An extension contract does not declare its <c>display name</c>, <c>description</c> or <c>icon</c>.</summary>
    public const string MissingExtensionManifestField = "PLAY0999";

    /// <summary>A component declares a <c>kind</c> other than <c>react</c>, <c>mount</c> or <c>screenplay</c>.</summary>
    public const string UnknownComponentKind = "PLAY1100";

    /// <summary>A component or requirement names a platform other than <c>web</c>, <c>ios</c>, <c>android</c> or <c>desktop</c>.</summary>
    public const string UnknownComponentPlatform = "PLAY1101";

    /// <summary>A component with a frontend declares no <c>placeholder</c> for design tools to draw.</summary>
    public const string ComponentWithoutPlaceholder = "PLAY1102";

    /// <summary>A contract setting is declared both <c>public</c> and <c>secret</c>.</summary>
    public const string SettingBothPublicAndSecret = "PLAY1103";

    /// <summary>A component <c>invokes</c> an ability the contract does not declare.</summary>
    public const string ComponentInvokesUnknownAbility = "PLAY1104";

    /// <summary>A contract declares two members of the same kind with the same name.</summary>
    public const string DuplicateExtensionMember = "PLAY1105";

    /// <summary>A system declares abilities beside an <c>extension</c> line; the contract is the only source of its abilities.</summary>
    public const string SystemAbilitiesBesideExtension = "PLAY1106";

    /// <summary>A system's <c>extension</c> reference has no entry in the lock file.</summary>
    public const string ExtensionNotLocked = "PLAY1107";

    /// <summary>A locked extension's contract is not in the local cache yet, so its contract could not be read.</summary>
    public const string ExtensionNotRestored = "PLAY1108";

    /// <summary>A cached contract does not match the contract hash the lock pins.</summary>
    public const string ExtensionContractHashMismatch = "PLAY1109";

    /// <summary>A lock entry was written for a different version range than the model now asks for.</summary>
    public const string ExtensionLockStale = "PLAY1110";

    /// <summary>The lock file is malformed.</summary>
    public const string InvalidExtensionLock = "PLAY1111";

    /// <summary>A system uses an ability, trigger or component its extension's contract does not offer, or offers with a different shape.</summary>
    public const string ExtensionIncompatibleUse = "PLAY1112";

    /// <summary>A placeholder is not a static HTML file: it has script, an external reference or an inline event handler.</summary>
    public const string InvalidExtensionPlaceholder = "PLAY1113";

    /// <summary>A screen places <c>&lt;System&gt;.&lt;Component&gt;</c>, but the extension's contract declares no component of that name.</summary>
    public const string UnknownExtensionComponent = "PLAY1114";

    /// <summary>A screen gives an extension component a property its contract does not declare.</summary>
    public const string UnknownExtensionComponentProperty = "PLAY1115";

    /// <summary>An <c>on</c> line of an extension component names something its contract does not raise.</summary>
    public const string UnknownExtensionSignal = "PLAY1116";

    /// <summary>A binding reads <c>signal.&lt;value&gt;</c> from a signal that does not carry that value.</summary>
    public const string UnknownExtensionSignalValue = "PLAY1117";

    /// <summary>An extension component does not support a platform a <c>ui profile</c> targets.</summary>
    public const string ExtensionComponentPlatformUnsupported = "PLAY1118";

    /// <summary>
    /// An opt-in check found a screen whose bound commands and queries are definitely denied to every declared persona.
    /// </summary>
    public const string ScreenWithoutPersona = "PLAY1143";

    /// <summary>
    /// A screen's <c>sketch</c>, <c>mockup</c> or <c>image</c> line names no file.
    /// </summary>
    public const string InvalidScreenVisual = "PLAY0950";

    /// <summary>
    /// A screen's <c>image</c> is not a PNG, JPG, GIF, SVG or WebP file, or its <c>mockup</c> is not an HTML page.
    /// </summary>
    public const string UnexpectedScreenVisualFile = "PLAY0951";

    /// <summary>
    /// A screen's sketch, mockup or image file does not exist beside the model.
    /// </summary>
    public const string ScreenVisualMissing = "PLAY0952";

    /// <summary>
    /// A slice's <c>shows</c> line is not <c>shows event &lt;Name&gt;</c> or <c>shows readmodel &lt;Name&gt;</c>.
    /// </summary>
    public const string InvalidSlicePlacement = "PLAY0953";

    /// <summary>
    /// A slice shows an event or read model the application does not declare.
    /// </summary>
    public const string UnknownPlacedElement = "PLAY0954";

    /// <summary>
    /// A slice shows an element it already declares, or shows the same element twice.
    /// </summary>
    public const string RedundantSlicePlacement = "PLAY0955";

    /// <summary>
    /// A projection <c>remove &lt;target&gt;</c> line names a target without a dynamic dictionary key, so there is no entry to remove.
    /// </summary>
    public const string RemoveKeyWithoutDynamicKey = "PLAY0956";

    /// <summary>
    /// A dynamic dictionary key is malformed: <c>$eventContent</c> names no event property, or <c>$causedBy</c> names a member other than <c>subject</c>, <c>name</c> or <c>userName</c>.
    /// </summary>
    public const string InvalidDynamicKey = "PLAY0957";

    /// <summary>
    /// A children ordering line is not <c>insert first</c>, <c>insert last</c> or <c>sort by &lt;property&gt; [ascending|descending]</c>, or it is outside a <c>children</c> block.
    /// </summary>
    public const string InvalidChildrenOrdering = "PLAY0958";

    /// <summary>
    /// A <c>children</c> block declares more than one ordering line.
    /// </summary>
    public const string DuplicateChildrenOrdering = "PLAY0959";

    /// <summary>
    /// A children <c>sort by</c> names a property the child element type does not declare.
    /// </summary>
    public const string UnknownChildrenSortProperty = "PLAY0960";

    /// <summary>
    /// A <c>$eventContent.&lt;path&gt;</c> dynamic dictionary key names a path the event the mapping handles does not have.
    /// </summary>
    public const string UnknownEventContentKey = "PLAY0961";

    /// <summary>
    /// A dynamic dictionary key writes into a declared read-model property, which Screenplay cannot type as a dictionary, so Chronicle refuses the projection.
    /// </summary>
    public const string DynamicKeyOnNonDictionaryProperty = "PLAY0962";

    /// <summary>
    /// A <c>clear</c> line names a target with a dynamic dictionary key; clearing would keep the entry with no value, so the entry is removed with <c>remove</c>.
    /// </summary>
    public const string ClearDynamicKey = "PLAY0963";

    /// <summary>
    /// A <c>provide</c> line is not <c>provide &lt;name&gt; &lt;Type&gt; [optional] from &lt;source&gt;</c>.
    /// </summary>
    public const string InvalidProvideDeclaration = "PLAY1119";

    /// <summary>
    /// A <c>provide</c> source is not <c>query</c>, <c>host</c>, a literal, an expression over <c>$context</c> values, a <c>file</c> reference or an inline code block.
    /// </summary>
    public const string InvalidProvideSource = "PLAY1120";

    /// <summary>
    /// A <c>provide</c> has neither <c>from &lt;source&gt;</c> nor a <c>file</c> reference or inline code block beneath it.
    /// </summary>
    public const string ProvideWithoutSource = "PLAY1121";

    /// <summary>
    /// A <c>provide</c> that states <c>from &lt;source&gt;</c> also has a body beneath it.
    /// </summary>
    public const string ProvideSourceWithBody = "PLAY1122";

    /// <summary>
    /// The same value is provided twice at one level (application, module, feature or slice).
    /// </summary>
    public const string DuplicateProvide = "PLAY1123";

    /// <summary>
    /// A <c>provide</c> redeclares a built-in <c>$context</c> name, which no level may change.
    /// </summary>
    public const string ReservedProvideName = "PLAY1124";

    /// <summary>
    /// A <c>provide</c> overrides a value declared higher up with a different type; an override keeps the type.
    /// </summary>
    public const string ProvideTypeMismatch = "PLAY1125";

    /// <summary>
    /// A <c>provide ... from query</c> names a query that is not declared, or is declared more than once.
    /// </summary>
    public const string UnknownProvideQuery = "PLAY1126";

    /// <summary>
    /// A <c>provide ... from query</c> names an observable query; a value is resolved once per request.
    /// </summary>
    public const string ObservableProvideQuery = "PLAY1127";

    /// <summary>
    /// The type of a <c>provide ... from query</c> differs from what the query returns, or the query key is missing.
    /// </summary>
    public const string ProvideQueryTypeMismatch = "PLAY1128";

    /// <summary>
    /// Provided values read each other in a cycle.
    /// </summary>
    public const string ProvideCycle = "PLAY1129";

    /// <summary>
    /// An <c>audience</c> declaration is not <c>audience &lt;Name&gt;</c>, or its body holds a line other than <c>description</c>.
    /// </summary>
    public const string InvalidAudienceDeclaration = "PLAY1130";

    /// <summary>
    /// An <c>availability</c> declaration is not <c>availability &lt;Name&gt;</c>, or its body holds a line other than <c>description</c>, <c>for</c>, <c>when</c> or <c>with</c>.
    /// </summary>
    public const string InvalidAvailabilityDeclaration = "PLAY1131";

    /// <summary>
    /// An <c>available</c> gate is not <c>available for &lt;audiences&gt;</c>, <c>available when &lt;condition&gt;</c> or <c>available with &lt;Availability&gt;</c>, or an <c>availability</c> line is not <c>for</c>, <c>when</c> or <c>with</c> with something after it.
    /// </summary>
    public const string InvalidAvailableGate = "PLAY1132";

    /// <summary>
    /// The same audience is declared more than once.
    /// </summary>
    public const string DuplicateAudience = "PLAY1133";

    /// <summary>
    /// The same availability is declared more than once.
    /// </summary>
    public const string DuplicateAvailability = "PLAY1134";

    /// <summary>
    /// An <c>available for</c> gate, an <c>availability</c> or a persona names an audience that is not declared.
    /// </summary>
    public const string UnknownAudience = "PLAY1135";

    /// <summary>
    /// An <c>available with</c> gate or an <c>availability</c> names an availability that is not declared.
    /// </summary>
    public const string UnknownAvailability = "PLAY1136";

    /// <summary>
    /// Availabilities build on each other with <c>with</c> in a cycle.
    /// </summary>
    public const string AvailabilityCycle = "PLAY1137";

    /// <summary>
    /// An <c>available when</c> condition reads a <c>$context</c> value that nothing provides at that place.
    /// </summary>
    public const string UnprovidedAvailabilityValue = "PLAY1138";

    /// <summary>
    /// A screen action, form or reaction <c>invokes</c> a command whose audiences can be off while the invoker's are on; the invocation can be refused as not available.
    /// </summary>
    public const string AvailabilityHidesInvokedCommand = "PLAY1139";

    /// <summary>
    /// An <c>available for</c> or <c>available with</c> line holds a token that is not an audience or availability name, <c>and</c>, <c>or</c> or a parenthesis.
    /// </summary>
    public const string UnexpectedTokenInAvailable = "PLAY1140";

    /// <summary>
    /// A parenthesis in an <c>available</c> line is never closed.
    /// </summary>
    public const string UnclosedAvailableGroup = "PLAY1141";

    /// <summary>
    /// A <c>not</c> in an <c>available</c> line negates something other than one audience name: a group, another <c>not</c>, nothing, or an availability in <c>available with</c>.
    /// </summary>
    public const string MisplacedNotInAvailable = "PLAY1171";

    /// <summary>
    /// An <c>available</c> gate on a screen <c>action</c> or <c>data</c> element can be on while the command or query it binds is not available; an element's own gate can only narrow what its bound part allows.
    /// </summary>
    public const string ElementGateBroaderThanPart = "PLAY1172";

    /// <summary>
    /// A projection mapping, an auto-mapped property or a reducer copies a value whose concept is marked <c>secret</c>
    /// into a read-model property, so the value becomes part of the read model and its query results.
    /// </summary>
    public const string SecretConceptProjected = "PLAY1142";

    /// <summary>
    /// A graph query <c>collect</c> is malformed: its line is not <c>&lt;property&gt; = collect &lt;root&gt; -[alias:]TYPE-&gt; [alias:]Label</c>, it does not start at the query's root, or a row line is not <c>&lt;property&gt; = &lt;alias&gt;.&lt;property&gt;</c> naming the collected node or edge.
    /// </summary>
    public const string InvalidGraphCollect = "PLAY1144";

    /// <summary>
    /// A graph query <c>collect</c> does not fit the read model: its property is not a list of a composite type or an optional composite type, or its row does not assign exactly the properties of that type with compatible types.
    /// </summary>
    public const string GraphCollectTargetMismatch = "PLAY1145";

    /// <summary>
    /// A graph query <c>collect</c> is nested inside another <c>collect</c>; this version collects one level of rows.
    /// </summary>
    public const string NestedGraphCollect = "PLAY1146";

    /// <summary>
    /// A graph query that collects does not have the shape of a view: one <c>match</c> of its root node alone, scalar returns from the root, and conditions on the root or a collected node only.
    /// </summary>
    public const string GraphCollectQueryShape = "PLAY1147";

    /// <summary>
    /// An event tag expectation - <c>tag &lt;value&gt;</c> or <c>no tags</c> - is misplaced, repeated, mixed or not a literal.
    /// </summary>
    public const string InvalidEventTagExpectation = "PLAY1148";

    /// <summary>
    /// A <c>shape</c> declaration is malformed: it is not <c>shape &lt;Name&gt;</c> at the top level of a document, or a field line is not <c>&lt;name&gt; &lt;Type&gt;</c> without a key, identifier, subject or generated modifier.
    /// </summary>
    public const string InvalidShapeDeclaration = "PLAY1149";

    /// <summary>
    /// A <c>uses screen</c> adoption is malformed: it is not <c>uses screen &lt;Name&gt;</c> in a slice, a provision is not <c>data &lt;Need&gt; via query &lt;Query&gt; [by &lt;param&gt;]</c>, or a mapping is not <c>&lt;field&gt; from &lt;path&gt;</c>.
    /// </summary>
    public const string InvalidScreenAdoption = "PLAY1150";

    /// <summary>
    /// A <c>shape</c> is declared more than once; a shape is declared once at the top level of the model.
    /// </summary>
    [DiagnosticHint("Declare each shape once at the top level of the model and remove or rename the duplicate.")]
    public const string DuplicateShape = "PLAY1151";

    /// <summary>
    /// A screen is declared more than once in the same scope, at the top level of the document, in a module or in a feature.
    /// </summary>
    [DiagnosticHint("Declare each screen once in its scope (the document, a module or a feature) and remove or rename the duplicate.")]
    public const string DuplicateScreen = "PLAY1152";

    /// <summary>
    /// A screen needs the same shape twice without telling the needs apart with <c>as &lt;alias&gt;</c>, or two needs share an alias.
    /// </summary>
    [DiagnosticHint("Tell the needs of one shape apart with 'data <Shape>[] as <alias>', using a different alias for each.")]
    public const string DuplicateScreenNeed = "PLAY1153";

    /// <summary>
    /// A slice adopts the same screen with <c>uses screen</c> more than once.
    /// </summary>
    [DiagnosticHint("Adopt each screen once per slice with 'uses screen <Screen>' and put every provision under that line.")]
    public const string DuplicateScreenAdoption = "PLAY1154";

    /// <summary>
    /// A screen a slice adopts, or declares, needs data no <c>uses screen</c> provision of the slice provides. A warning until the model arrives; the release gate and executable screen admission refuse it.
    /// </summary>
    public const string UnprovidedScreenNeed = "PLAY1155";

    /// <summary>
    /// A provision names a shape or alias that the adopted screen does not need.
    /// </summary>
    [DiagnosticHint("Provide only needs the adopted screen declares, naming the shape or its alias.")]
    public const string UnknownScreenNeed = "PLAY1156";

    /// <summary>
    /// A provision names data the adopted screen already sources with <c>data &lt;ReadModel&gt; via query</c>; a provision never overrides a source the screen resolves.
    /// </summary>
    [DiagnosticHint("Remove the provision, because a screen that sources the need with 'data <ReadModel> via query' already resolves it.")]
    public const string ProvisionOverridesScreenSource = "PLAY1157";

    /// <summary>
    /// One <c>uses screen</c> provides the same need more than once.
    /// </summary>
    [DiagnosticHint("Provide each need once under 'uses screen'.")]
    public const string DuplicateScreenProvision = "PLAY1158";

    /// <summary>
    /// A provision's query returns a list where the screen needs a single value, or a single value where it needs a list.
    /// </summary>
    [DiagnosticHint("Provide a query that returns a list for a need that is a list and a single value for a need that is single.")]
    public const string ScreenNeedCardinalityMismatch = "PLAY1159";

    /// <summary>
    /// A field the adopted screen reads, or its shape declares, is not a property of the providing query's read model - by the same name or by a <c>from</c> mapping.
    /// </summary>
    [DiagnosticHint("Add the field to the read model of the query, or map it with '<field> from <path>' under the provision.")]
    public const string ProvisionFieldMissing = "PLAY1160";

    /// <summary>
    /// A read model property that provides a shape field has another type than the explicit <c>shape</c> declares for it.
    /// </summary>
    [DiagnosticHint("Give the read model property the type the shape declares for the field (a concept standing for that primitive is accepted), or change the shape.")]
    public const string ProvisionFieldTypeMismatch = "PLAY1161";

    /// <summary>
    /// A provision's <c>by</c> names a parameter the providing query does not declare.
    /// </summary>
    [DiagnosticHint("Name a parameter the providing query declares in 'by <parameter>'.")]
    public const string UnknownProvisionParameter = "PLAY1162";

    /// <summary>
    /// A provision maps a field that the adopted screen does not read and the shape does not declare.
    /// </summary>
    [DiagnosticHint("Map only fields the adopted screen reads or its shape declares.")]
    public const string UnknownProvisionMapping = "PLAY1163";

    /// <summary>
    /// A screen declared outside any slice that no slice adopts: it is design-only, and never blocks the rest of the model.
    /// </summary>
    public const string DesignOnlyScreen = "PLAY1164";

    /// <summary>
    /// A reaction invocation mapping names an unknown field or traverses a collection as a record.
    /// </summary>
    public const string InvalidInvocationMapping = "PLAY1165";

    /// <summary>
    /// An agents block exposes more than the recommended number of distinct operations.
    /// </summary>
    [DiagnosticArgumentDefinitions("count:text;The number of distinct resolved exposed operations, in decimal.", "recommendedMaximum:text;The recommended maximum number of exposed operations, in decimal.")]
    public const string AgentToolCountExceedsRecommendation = "PLAY1167";

    /// <summary>Navigation names no executable screen in the exact target feature.</summary>
    public const string UnknownNavigationScreen = "PLAY1168";

    /// <summary>Navigation names competing executable screens in the exact target feature.</summary>
    public const string AmbiguousNavigationScreen = "PLAY1169";

    /// <summary>Navigation selects a screen that cannot fit a page.</summary>
    public const string NonPageNavigationScreen = "PLAY1170";

    /// <summary>
    /// A <c>default locale</c> declaration at the application root is repeated or malformed.
    /// </summary>
    public const string InvalidDefaultLocaleDeclaration = "PLAY1173";

    /// <summary>
    /// A <c>default locale</c> declaration names a locale that no <c>.strings</c> file of the model carries.
    /// </summary>
    public const string UnknownDefaultLocale = "PLAY1174";

    /// <summary>
    /// A host supplies a default locale that differs from the model's <c>default locale</c> declaration.
    /// </summary>
    public const string ConflictingDefaultLocale = "PLAY1175";

    /// <summary>A matching query filter needs a scalar String or String concept.</summary>
    public const string MatchingFilterNeedsText = "PLAY1176";

    /// <summary>A matching filter comparison is not a row text property compared to the filter argument.</summary>
    public const string MatchingFilterComparisonUnsupported = "PLAY1177";

    /// <summary>A table search names a parameter that is not a matching filter.</summary>
    public const string TableSearchFilterUnknown = "PLAY1178";

    /// <summary>A table search names a different query than the one supplying the table's rows.</summary>
    public const string TableSearchQueryMismatch = "PLAY1179";

    /// <summary>A table declares search more than once.</summary>
    public const string DuplicateTableSearch = "PLAY1180";

    /// <summary>A clock mapping does not match the produced property's type.</summary>
    [DiagnosticArgumentDefinitions("property:text;The mapped event property.", "clock:text;The authored clock form.", "expected:text;The required scalar primitive.")]
    public const string ClockMappingTypeMismatch = "PLAY1181";

    /// <summary>A query tone declaration or case is invalid.</summary>
    public const string InvalidQueryTone = "PLAY1184";

    /// <summary>A table over a toned query does not show its status words.</summary>
    public const string TonedTableWithoutStatusColumn = "PLAY1185";

    /// <summary>A query tone uses a localized label rather than literal status words.</summary>
    public const string LocalizedQueryToneLabelUnsupported = "PLAY1186";

    /// <summary>A strings catalog lacks a key defined in another locale of its family.</summary>
    [DiagnosticArgumentDefinitions(
        "key:text;The key the catalog lacks.",
        "locale:text;The locale of the catalog that lacks the key.",
        "definedIn:text;The locale of the first catalog in the family, in ordinal locale order, that defines the key.")]
    public const string MissingStringsKey = "PLAY1187";

    /// <summary>A translated value uses a different set of placeholders than its reference value.</summary>
    [DiagnosticArgumentDefinitions(
        "key:text;The translated key.",
        "locale:text;The locale whose value differs.",
        "reference:text;The locale the placeholders are compared with.",
        "missing:text?;Comma-separated placeholder names the reference uses and this value does not.",
        "extra:text?;Comma-separated placeholder names this value uses and the reference does not.")]
    public const string MismatchedStringsPlaceholders = "PLAY1188";

    /// <summary>A strings value uses invalid message syntax.</summary>
    [DiagnosticArgumentDefinitions(
        "key:text;The key whose value is invalid.",
        "locale:text?;The catalog's locale, when its file name has one.",
        "offset:index;The zero-based UTF-16 offset in the value where the problem starts.",
        "reason:text;What is wrong at that offset.")]
    public const string InvalidStringsValueSyntax = "PLAY1189";

    /// <summary>A strings line is not blank, a comment or a valid assignment.</summary>
    [DiagnosticArgumentDefinitions(
        "locale:text?;The catalog's locale, when its file name has one.",
        "key:text?;The key the line starts with, when it starts with a key and '='.",
        "text:text;The trimmed line.")]
    public const string MalformedStringsLine = "PLAY1190";

    /// <summary>A reads message is empty, unquoted or not a strings reference.</summary>
    public const string InvalidReadsMessage = "PLAY1191";

    /// <summary>A reads message is written where no protected command read can refuse with it.</summary>
    public const string ReadsMessageWithoutRefusal = "PLAY1192";

    /// <summary>A bound title does not name an unambiguous data source of its screen.</summary>
    public const string TitleBindingSourceNotScreenData = "PLAY1193";

    /// <summary>A bound title names an unknown property of its screen data.</summary>
    public const string TitleBindingUnknownProperty = "PLAY1194";

    /// <summary>A bound title does not read a single item from screen data.</summary>
    public const string TitleBindingNeedsSingleItem = "PLAY1195";

    /// <summary>A screen sets an argument that is not a caller-supplied query filter.</summary>
    public const string ScreenDataFilterUnknown = "PLAY1196";

    /// <summary>A screen filter value is not a compatible non-null literal.</summary>
    public const string ScreenDataFilterValueMismatch = "PLAY1197";

    /// <summary>A screen sets the same query filter more than once.</summary>
    public const string ScreenDataFilterRepeated = "PLAY1198";

    /// <summary>A bare filter can explicitly match a value in a child collection.</summary>
    public const string QueryFilterTargetsChildCollection = "PLAY1199";

    /// <summary>The matching filter does not specify supported collection membership.</summary>
    public const string MatchingFilterMembershipUnsupported = "PLAY1200";

    /// <summary>No longer reported. Use the diagnostics for specific refused template targets, placements and parts. Retained for compatibility.</summary>
    [DiagnosticReservation(DiagnosticSeverity.Error, retired: true)]
    public const string ProjectionTemplateNotBound = "PLAY1201";

    /// <summary>A projection template does not assign a scalar text property with set or set once.</summary>
    [DiagnosticArgumentDefinitions("subject:declaration?;The projection that contains the template.", AttachedByBinder = true)]
    public const string ProjectionTemplateTargetNotText = "PLAY1202";

    /// <summary>A projection key reaching the executable model contains a template.</summary>
    [DiagnosticArgumentDefinitions("subject:declaration?;The projection that contains the template.", AttachedByBinder = true)]
    public const string ProjectionTemplateInKey = "PLAY1203";

    /// <summary>A graph projection mapping contains a template.</summary>
    [DiagnosticArgumentDefinitions("subject:declaration?;The projection that contains the template.", AttachedByBinder = true)]
    public const string ProjectionTemplateInGraphMapping = "PLAY1204";

    /// <summary>An every or all projection mapping contains a template.</summary>
    [DiagnosticArgumentDefinitions("subject:declaration?;The projection that contains the template.", AttachedByBinder = true)]
    public const string ProjectionTemplateInEveryBlock = "PLAY1205";

    /// <summary>A projection template part is not an admitted scalar event value or literal text.</summary>
    [DiagnosticArgumentDefinitions("subject:declaration?;The projection that contains the template.", AttachedByBinder = true)]
    public const string ProjectionTemplatePartNotAdmitted = "PLAY1206";

    /// <summary>A template contains a literal interpolation opener or an attempted backslash escape for a hole.</summary>
    public const string LiteralTemplateInterpolationOpener = "PLAY1207";

    /// <summary>A fixed query row filter has an invalid shape or comparison.</summary>
    public const string InvalidQueryRowFilter = "PLAY1208";

    /// <summary>A query calendar is malformed, duplicated, has a nested declaration or has no effect because the query does not read the clock.</summary>
    public const string InvalidQueryCalendar = "PLAY1209";

    /// <summary>Malformed interval constraint directive.</summary>
    public const string InvalidIntervalConstraint = "PLAY1210";

    /// <summary>Invalid interval constraint property types.</summary>
    public const string InvalidIntervalConstraintType = "PLAY1211";

    /// <summary>An interval constraint scopes claims by their event source.</summary>
    public const string IntervalScopeIsEventSource = "PLAY1212";

    /// <summary>A <c>rehearsal</c> declaration is malformed: an unexpected line, a <c>grants</c> or <c>suspends</c> line without a name, more than one description, <c>authorize</c> or <c>overrides</c>, an <c>authorize</c> naming more than one policy, or a malformed <c>overrides</c> line.</summary>
    public const string InvalidRehearsalDeclaration = "PLAY1213";

    /// <summary>A rehearsal name does not start with a letter followed by up to 31 letters, digits or hyphens.</summary>
    public const string InvalidRehearsalName = "PLAY1214";

    /// <summary>A rehearsal is named <c>Production</c> or <c>Main</c>; production is the absence of a rehearsal.</summary>
    public const string ReservedRehearsalName = "PLAY1215";

    /// <summary>The same rehearsal is declared more than once; rehearsal names compare ignoring case.</summary>
    public const string DuplicateRehearsal = "PLAY1216";

    /// <summary>A rehearsal <c>grants</c> an audience that is not declared.</summary>
    public const string UnknownRehearsalAudience = "PLAY1217";

    /// <summary>A rehearsal <c>suspends</c> a path that names no module, feature or slice.</summary>
    public const string UnknownRehearsalPart = "PLAY1218";

    /// <summary>A system <c>setting ... in &lt;Rehearsal&gt;</c> names a rehearsal that is not declared.</summary>
    public const string UnknownRehearsal = "PLAY1219";

    /// <summary>A raw expression or condition carries a host-language operator or call outside an admitted context.</summary>
    public const string HostLanguageExpression = "PLAY1220";

    /// <summary>A rehearsal's <c>authorize</c>, or the <c>authorize</c> of its <c>overrides</c>, names a policy that is not declared.</summary>
    public const string UnknownRehearsalPolicy = "PLAY1221";

    /// <summary>A rehearsal's <c>authorize</c> names a policy with inputs or reads, which only a command or query can supply.</summary>
    public const string RehearsalPolicyRequiresArtifact = "PLAY1222";

    /// <summary>A rehearsal declares neither <c>available</c> nor <c>authorize</c>, so nobody may select it outside Development.</summary>
    public const string RehearsalNotSelectable = "PLAY1223";

    /// <summary>A <c>role</c> declaration is malformed: a header without one role name, a line other than <c>description</c>, <c>carries &lt;Role&gt;</c> or <c>operator only</c>, or a repeated <c>operator only</c>.</summary>
    public const string InvalidRoleDeclaration = "PLAY1224";

    /// <summary>The same role is declared more than once; role names compare case-sensitively.</summary>
    public const string DuplicateRole = "PLAY1225";

    /// <summary>A role carries itself, directly or through other declared roles.</summary>
    public const string RoleCarriesItself = "PLAY1226";

    /// <summary>A policy requires, or a role carries, a role that is not declared while the application declares roles, and the role is not owned by another system (<c>prefix:name</c>).</summary>
    public const string UndeclaredRole = "PLAY1227";

    /// <summary>A host choice names an unknown or generated command input.</summary>
    public const string UnknownChosenInput = "PLAY1228";

    /// <summary>An action item both chooses and explicitly binds a command input.</summary>
    public const string ConflictingInputChoice = "PLAY1229";

    /// <summary>A navigation logo image is neither a supported URL nor a safe model asset path.</summary>
    public const string UnsupportedNavigationLogoImage = "PLAY1230";

    /// <summary>A navigation logo asset is missing or cannot be served from the model root.</summary>
    public const string NavigationLogoAssetUnavailable = "PLAY1231";

    /// <summary>A graph query has the same name as an ordinary query in its slice; both are operations in one name space.</summary>
    public const string GraphQueryNameClash = "PLAY1232";

    /// <summary>A policy group condition is missing its quoted name.</summary>
    public const string ExpectedGroupName = "PLAY1233";

    /// <summary>A group declaration has an invalid header or body.</summary>
    public const string InvalidGroupDeclaration = "PLAY1234";

    /// <summary>An application declares the same group more than once.</summary>
    public const string DuplicateGroup = "PLAY1235";

    /// <summary>A policy requires a group the application does not declare and no other system owns.</summary>
    public const string UndeclaredGroup = "PLAY1236";

    /// <summary>A declared identity detail is used to decide authorization or availability rather than reading a claim.</summary>
    [DiagnosticArgumentDefinitions("detail:text;The declared identity detail.", "position:text;The authorization or availability position.")]
    [DiagnosticHint("Use a token claim instead of an identity detail to decide access.")]
    public const string IdentityDetailInAuthorization = "PLAY1237";

    /// <summary>An update-only projection handler does not declare exactly one event with an inline payload key and no key or parent child.</summary>
    [DiagnosticHint("Use one event and put its payload key in the from header; remove any key or parent child.")]
    public const string InvalidUpdateOnlyHandler = "PLAY1238";

    /// <summary>An update-only handler is declared outside the root projection scope.</summary>
    [DiagnosticHint("Move the update-only from handler directly into the projection body.")]
    public const string UpdateOnlyOutsideProjectionRoot = "PLAY1239";

    /// <summary>A query key part uses a source other than the authenticated caller identifier or user name.</summary>
    [DiagnosticArgumentDefinitions("query:text;The query name.", "part:text;The query key part.", "source:text;The authored value source.")]
    [DiagnosticHint("Use $identity.id or $identity.userName on a declarative read-model query, or remove the source.")]
    public const string UnsupportedCallerSourcedQueryPart = "PLAY1240";

    /// <summary>A caller-sourced query key part is not a String or String concept.</summary>
    [DiagnosticArgumentDefinitions("query:text;The query name.", "part:text;The query key part.", "type:text;The authored part type.")]
    [DiagnosticHint("Use String or a String concept for a caller-sourced query key part.")]
    public const string CallerSourcedQueryPartType = "PLAY1241";

    /// <summary>A screen dialog target does not resolve to exactly one screen.</summary>
    [DiagnosticHint("Name a declared screen; qualify the name if more than one screen matches.")]
    public const string UnknownDialogScreen = "PLAY1242";

    /// <summary>A screen explicitly lists fits but does not fit a dialog.</summary>
    [DiagnosticHint("Include dialog in the target screen’s fits list, or choose a screen that fits a dialog.")]
    public const string DialogScreenNotFitted = "PLAY1243";

    /// <summary>A bound screen dialog parameter is not a target key or is bound more than once.</summary>
    [DiagnosticHint("Bind each key of the target screen once, using its data or provision by name.")]
    public const string UnknownDialogScreenParameter = "PLAY1244";

    /// <summary>An opener omits a required screen dialog key.</summary>
    [DiagnosticExample("open dialog screen InvoiceDetails\n  with invoiceId from item.invoiceId")]
    public const string MissingDialogScreenParameter = "PLAY1245";

    /// <summary>A screen dialog cannot have an on result continuation.</summary>
    [DiagnosticHint("Remove on result. Only a dialog template can return a result.")]
    public const string DialogScreenReturnsPayload = "PLAY1246";

    /// <summary>A specification identity contains no fields.</summary>
    [DiagnosticHint("Add at least one subject, name or userName string literal.")]
    public const string EmptySpecificationIdentity = "PLAY1247";

    /// <summary>A specification contains more than one audit identity fixture.</summary>
    [DiagnosticHint("Keep one given identity block per specification.")]
    public const string DuplicateSpecificationIdentity = "PLAY1248";

    /// <summary>An audit identity field appears more than once.</summary>
    [DiagnosticHint("State each subject, name and userName at most once.")]
    public const string DuplicateSpecificationIdentityMember = "PLAY1249";

    /// <summary>An audit identity field is not a string literal, or the header has an inline value.</summary>
    [DiagnosticHint("Use a bare given identity header and put quoted string literals on the indented field lines.")]
    public const string InvalidSpecificationIdentityLiteral = "PLAY1250";

    /// <summary>An audit identity block contains an unknown child.</summary>
    [DiagnosticHint("Use only subject, name and userName in given identity.")]
    public const string UnknownSpecificationIdentityMember = "PLAY1251";

    /// <summary>A command approval clause is malformed or has a body.</summary>
    [DiagnosticHint("Write approve by followed by one policy or persona name, without an indented body.")]
    public const string InvalidCommandApproval = "PLAY1252";

    /// <summary>A command declares more than one approval clause.</summary>
    [DiagnosticHint("Keep one approve by clause on the command.")]
    public const string DuplicateCommandApproval = "PLAY1253";

    /// <summary>A command approval names an undeclared policy or persona.</summary>
    [DiagnosticHint("Name a declared policy requiring a role, or a persona with such a policy.")]
    public const string UnknownCommandApprover = "PLAY1254";

    /// <summary>A command approver does not resolve to one role-based policy or persona.</summary>
    [DiagnosticHint("Use a policy whose requirement is a role, or a persona with such a policy.")]
    public const string CommandApproverRequiresRole = "PLAY1255";

    /// <summary>Command approval is not admitted by any supported executable model version.</summary>
    [DiagnosticArgumentDefinitions("issue:text;The tracking issue for command approval.")]
    public const string CommandApprovalNotAdmitted = "PLAY1256";

    /// <summary>A read-model property uses a name Chronicle reserves for compliance-subject tracking.</summary>
    [DiagnosticHint("Rename the property; Chronicle reserves _subject, __subject and __subjects in stored read-model documents (CHR0035).")]
    public const string ReservedReadModelSubjectProperty = "PLAY1257";

    /// <summary>A role that is not operator only carries an operator-only role.</summary>
    public const string AssignableRoleCarriesOperatorOnlyRole = "PLAY1258";

    /// <summary>A rehearsal or its overrides names a policy whose condition needs a subject, artifact or recorded state.</summary>
    [DiagnosticHint("Name a policy that decides from the caller alone; a rehearsal has no subject, command or query.")]
    public const string RehearsalPolicyRequiresCommandOrQuery = "PLAY1259";

    /// <summary>A platform declaration is malformed or repeated in the application.</summary>
    [DiagnosticHint("Declare 'platform standard' once at the application root, without a body.")]
    public const string InvalidPlatformDeclaration = "PLAY1260";

    /// <summary>The standard platform profile lacks an explicit agents block with personal tokens.</summary>
    [DiagnosticHint("Declare an explicit agents block with 'tokens personal' or remove the platform marker.")]
    public const string PlatformRequiresPersonalAgentTokens = "PLAY1261";

    /// <summary>The reserved standard OAuth platform profile is not yet supported.</summary>
    [DiagnosticHint("Use 'platform standard'; OAuth agent tokens are not supported.")]
    public const string UnsupportedPlatformPreset = "PLAY1262";

    /// <summary>A query with a performer declares its own availability gate.</summary>
    [DiagnosticHint("Move the 'available' lines from the query to its slice, feature or module.")]
    public const string PerformedQueryAvailabilityNotSupported = "PLAY1263";

    /// <summary>The unmatched-join directive is repeated or is not in a projection's root <c>all</c> block.</summary>
    [DiagnosticHint("Keep one 'include unmatched joins' line, in the 'all' block at the root of the projection.")]
    public const string InvalidIncludeUnmatchedJoins = "PLAY1264";

    /// <summary>No supplied navigation parameter names an address key of the destination screen.</summary>
    public const string NavigationParameterMissesScreenKey = "PLAY1265";

    /// <summary>The selected table row lacks the property that keys the shown screen.</summary>
    public const string ScreenSelectionMissingKey = "PLAY1266";

    /// <summary>A screen or form lookup names neither a query argument nor a read-model key.</summary>
    public const string UnknownScreenLookupParameter = "PLAY1267";

    /// <summary>A computed query field is malformed or not supported by the query.</summary>
    public const string InvalidQueryComputedField = "PLAY1268";

    /// <summary>A stream id prefix is malformed, repeated or declared on an unkeyed stream.</summary>
    [DiagnosticHint("Declare one nonempty prefix \"<text>\" on a stream that has a streamId.")]
    public const string InvalidStreamIdPrefix = "PLAY1269";

    /// <summary>An invalid or misplaced scenario or step declaration.</summary>
    public const string InvalidScenarioDeclaration = "PLAY1270";

    /// <summary>A scenario or step name repeated within its owner.</summary>
    public const string DuplicateScenarioName = "PLAY1271";

    /// <summary>A scenario without any step.</summary>
    public const string ScenarioNeedsStep = "PLAY1272";

    /// <summary>A scenario step without exactly one action.</summary>
    public const string ScenarioStepNeedsOneAction = "PLAY1273";

    /// <summary>A screen template fits, or a screen fills, a slot that the arrangement of its layout or template never places.</summary>
    [DiagnosticHint("Place the slot in the arrangement, or use a slot the arrangement places.")]
    public const string SlotNeverPlaced = "PLAY1274";

    /// <summary>A state starts a workflow that has no trigger for that start.</summary>
    [DiagnosticHint("Add 'trigger when <StateMachine> enters <State>' or a manual trigger to the workflow.")]
    public const string WorkflowStartWithoutTrigger = "PLAY1275";

    /// <summary>A value is passed to a dialog template, which declares no key that receives it, so the UI contract leaves the value out.</summary>
    [DiagnosticHint("To pass a key, open a screen with 'open dialog screen <Screen>' or 'item <name> dialog screen <Screen>'. Otherwise remove the argument or parameter.")]
    public const string DialogTemplateParameterNotExported = "PLAY1276";

    /// <summary>A <c>service</c> declaration, one of its lines or one of its operations is malformed or incomplete for its protocol.</summary>
    [DiagnosticHint("Write 'service <Name> http|grpc' with 'allow writes' and 'operation <Name> upsert|remove|read <target>' lines; an HTTP route holds {key}, a gRPC operation names its 'key' field.")]
    public const string InvalidExternalService = "PLAY1277";

    /// <summary>Two external services share a name, ignoring case, or a service declares two operations with the same name.</summary>
    [DiagnosticHint("Rename one of them; service names are unique application-wide and operation names are unique within their service, ignoring case.")]
    public const string DuplicateExternalService = "PLAY1278";

    /// <summary>The <c>external</c> block of a sink is malformed or leaves out the <c>upsert</c> operation or the <c>read</c> operation.</summary>
    [DiagnosticHint("Name 'upsert <Operation>' and 'read <Operation>' under 'external <Service>'; add 'remove <Operation>' to allow removals and 'replay allowed|none' to state the replay policy.")]
    public const string InvalidExternalSink = "PLAY1279";

    /// <summary>A sink names an external service the application does not declare.</summary>
    [DiagnosticHint("Declare the service with 'service <Name> http|grpc' or name an existing one.")]
    public const string UnknownExternalService = "PLAY1280";

    /// <summary>A sink names an operation its external service does not declare.</summary>
    [DiagnosticHint("Name one of the operations the service declares, or add the operation to the service.")]
    public const string UnknownServiceOperation = "PLAY1281";

    /// <summary>A sink uses an operation for a role it does not play, such as a <c>read</c> operation named as <c>upsert</c>.</summary>
    [DiagnosticHint("Name an operation declared with the same role, or change the operation's role.")]
    public const string ServiceOperationRoleMismatch = "PLAY1282";

    /// <summary>A sink writes to an external service that does not say <c>allow writes</c>.</summary>
    [DiagnosticHint("Add 'allow writes' to the service, which grants the write permission, or store the read model elsewhere.")]
    public const string ExternalServiceWritesNotAllowed = "PLAY1283";

    /// <summary>A sink declared <c>for graphs</c> names an external service; only read models can be stored externally.</summary>
    [DiagnosticHint("Declare the sink 'for readmodels', or remove the 'external' block.")]
    public const string ExternalSinkNotForReadModels = "PLAY1284";

    /// <summary>A read model stored in an external service has a property typed with a concept marked personal or secret.</summary>
    [DiagnosticHint("Compliance-bearing read models are refused by external services; keep them in a database sink or remove the marked property.")]
    public const string ExternalSinkComplianceReadModel = "PLAY1285";

    /// <summary>A projection removes read model instances that an external sink without a <c>remove</c> operation stores.</summary>
    [DiagnosticHint("Add 'remove <Operation>' to the sink's external block and declare the operation on the service, or stop removing instances.")]
    public const string ExternalSinkRemovalRefused = "PLAY1286";

    /// <summary>An external service is both polled by a capture and written by a sink, so a change can return as an event.</summary>
    [DiagnosticHint("The compiler compares the computed state with the read-back state and parks a partition whose causation chain repeats the same service and key; check the capture still ends the loop.")]
    public const string ServiceCapturedAndWritten = "PLAY1287";

    /// <summary>An external service is declared but no sink names it.</summary>
    [DiagnosticHint("Name the service in a sink's 'external' block or remove the declaration.")]
    public const string UnusedExternalService = "PLAY1288";

    /// <summary>A read model's identifier is inferred only because its lists are looked up by its other '*Id' properties.</summary>
    [DiagnosticHint("Mark the property that identifies the read model with 'key'.")]
    public const string DoubtfulReadModelIdentifier = "PLAY1289";

    /// <summary>An <c>upsert</c> or <c>remove</c> operation of a gRPC service does not say <c>idempotent</c> or <c>not idempotent</c>; gRPC has no verb to derive it from.</summary>
    [DiagnosticHint("Add 'idempotent' under the operation when the service honors the idempotency key every write carries or the write is naturally repeatable, otherwise add 'not idempotent'.")]
    public const string GrpcWriteOperationNeedsIdempotency = "PLAY1290";

    /// <summary>A sink says <c>replay allowed</c> over a write operation that is not idempotent, so replaying it would repeat a write that does not leave the same result.</summary>
    [DiagnosticHint("Mark the operation 'idempotent' if the service honors the idempotency key, or say 'replay none' on the sink. A sink can only narrow what its operations allow.")]
    public const string SinkReplayOverNonIdempotentWrite = "PLAY1291";

    /// <summary>A sink does not state <c>replay</c> and uses a write operation that is not idempotent, so its observer is not replayable.</summary>
    [DiagnosticHint("State 'replay none' to accept that the observer is not replayable, or mark the operation 'idempotent' when the service honors the idempotency key.")]
    public const string NonIdempotentWriteReplayUnstated = "PLAY1292";

    /// <summary>A request value of an external service operation reads the Chronicle server's environment with <c>{env:NAME}</c>. That form is retired: Chronicle no longer reads application values from its own environment.</summary>
    [DiagnosticHint("Use a fixed value in the model, or a stored secret: 'header <Name> secret \"<name>\"' or 'body <property> secret \"<name>\"'. A secret that differs per instance can hold '{key}' in its name.")]
    public const string RetiredExternalServiceEnvironmentValue = "PLAY1293";

    /// <summary>The name of a stored secret an operation uses is empty or has characters a secret name cannot hold.</summary>
    [DiagnosticHint("Name the stored secret with letters, digits and '.', '_', '-' or '/', for example 'customers-api-key' or 'customer-{key}-token'. The secret value is registered with Chronicle, never written in the model.")]
    public const string InvalidStoredSecretName = "PLAY1294";

    /// <summary>The name of a stored secret misuses the <c>{key}</c> placeholder: another placeholder, an unbalanced brace or more than one <c>{key}</c>.</summary>
    [DiagnosticHint("Use '{key}' once, spelled exactly like that, to name a per-instance secret such as 'customer-{key}-token'; remove other braces.")]
    public const string InvalidStoredSecretKeyPlaceholder = "PLAY1295";

    /// <summary>The <c>response</c> setting of an API capture source is not a dot-separated path or is stated more than once.</summary>
    [DiagnosticHint("Write 'response <path>' once with a dot-separated path to the list in each response, for example 'response data.items'.")]
    public const string InvalidCaptureApiResponse = "PLAY1296";

    /// <summary>The <c>paging</c> setting of an API capture source is not <c>url &lt;path&gt;</c>, <c>token &lt;path&gt; as &lt;parameter&gt;</c> or <c>link</c>, or is stated more than once.</summary>
    [DiagnosticHint("Write one of 'paging url <path>', 'paging token <path> as <parameter>' or 'paging link'. A token needs the query parameter it is sent as.")]
    public const string InvalidCapturePaging = "PLAY1297";

    /// <summary>The <c>pages</c> setting of an API capture source is not a positive whole number or is stated more than once.</summary>
    [DiagnosticHint("Write 'pages <n>' once with a whole number of one or more, the most pages a poll follows.")]
    public const string InvalidCapturePages = "PLAY1298";

    /// <summary>A <c>response</c>, <c>paging</c> or <c>pages</c> setting is used on a capture source that is not an HTTP API: another kind of source, or an API that names a gRPC service.</summary>
    [DiagnosticHint("Keep these settings on 'source api' over an HTTP service; a gRPC method returns its messages as they are.")]
    public const string CaptureApiSettingNotForSource = "PLAY1299";

    /// <summary>An API capture source limits <c>pages</c> but states no <c>paging</c>, so there is no next page to limit.</summary>
    [DiagnosticHint("Add 'paging url <path>', 'paging token <path> as <parameter>' or 'paging link', or remove 'pages'.")]
    public const string CapturePagesWithoutPaging = "PLAY1300";
}
