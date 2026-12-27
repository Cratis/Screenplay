// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

/// <summary>
/// Frozen C(M.0) structural vocabulary for the shipped majors 1–38. The strict per-major
/// reader/writer supplies baseline field ordering, optionality, variants and array ordering.
/// These tables identify extension boundaries independently of future semantic knowledge.
/// The @major and @first-last annotations freeze the strict reader's sinceVersion gates
/// and the published writer's version-specific vocabulary, not the union of later majors.
/// Never add minor-promoted fields here: they remain in the opaque canonical region.
/// </summary>
internal static class EsmBaselineShapes
{
    internal static readonly ImmutableArray<uint> Majors = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56, 57, 58, 59, 60, 61, 62, 63, 64, 65, 66, 67, 68, 69, 70, 71, 72, 73, 74, 75, 76, 77, 78, 79, 80, 81, 82, 83, 84, 85, 86, 87, 88, 89, 90, 91, 94];

    static readonly ImmutableHashSet<EsmBaselineShape> _owners =
    [
        EsmBaselineShape.Application, EsmBaselineShape.Concept, EsmBaselineShape.Type, EsmBaselineShape.Property,
        EsmBaselineShape.Module, EsmBaselineShape.Feature, EsmBaselineShape.Slice, EsmBaselineShape.EventContract,
        EsmBaselineShape.Command, EsmBaselineShape.ReadModel, EsmBaselineShape.Projection, EsmBaselineShape.Reaction,
        EsmBaselineShape.Capture, EsmBaselineShape.Screen, EsmBaselineShape.Specification, EsmBaselineShape.Query, EsmBaselineShape.QueryArgument,
        EsmBaselineShape.QueryKeyPart, EsmBaselineShape.QueryFilter, EsmBaselineShape.Trigger, EsmBaselineShape.EventSourceDeclaration, EsmBaselineShape.EventStream,
        EsmBaselineShape.PerformedQuery, EsmBaselineShape.GraphQuery
    ];

    static readonly ImmutableDictionary<EsmBaselineShape, string> _definitions = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Envelope"] = "schema schemaVersion languageVersion semanticVersion revision application:Application",
        ["Application"] = "id name concepts:Concept types:Type modules:Module policies:Policy triggers@6:Trigger stateMachines@36:StateMachine workflows@36:Workflow graphs@38:Graph graphProjections@38:GraphProjection graphSpecifications@38:GraphSpecification graphQueries@40:GraphQuery eventSources@8:EventSourceDeclaration reactionProductionMode@22 commandReadMode@25 timeZone@37:ApplicationTimeZone contextMembers@37:ContextMember agents@48:Agents systems@50:System audiences@53:Audience availabilities@53:Availability provides@53:Provide screens@56:Screen rehearsals@74:Rehearsal roles@78:Role groups@80:Group identity@81:Identity",
        ["Agents"] = "tokenKind operations:AgentOperation",
        ["System"] = "id name abilities:Ability",
        ["Ability"] = "name effect inputs:AbilityField returns:AbilityField outcomes answersLater realization:AbilityRealization",
        ["AbilityField"] = "name type:TypeReference",
        ["AbilityRealization"] = "kind requirementId",
        ["AgentOperation"] = "kind operation scope description",
        ["Concept"] = "id name primitive values validations:Validation numbers@12 compliance@13:Compliance generation@15:Generation",
        ["Generation"] = "kind pattern checksum min max requirement size count encoding alphabet prefix case",
        ["Compliance"] = "personal:Personal secret:Secret",
        ["Personal"] = "special criminal",
        ["Secret"] = "scope",
        ["Type"] = "id name properties:Property",
        ["Property"] = "id name type:TypeReference identifier generated@7",
        ["TypeReference"] = "kind primitive target collection optional",
        ["Module"] = "id name features:Feature provides@53:Provide available@53:AvailabilityRequirement",
        ["Feature"] = "id name features:Feature slices:Slice provides@53:Provide available@53:AvailabilityRequirement",
        ["Slice"] = "id name kind events:EventContract commands:Command readModels:ReadModel projections:Projection reducers:Reducer queries:Query specifications:Specification constraints:Constraint reactions@6:Reaction captures@6:Capture direction@9 screens@42:Screen provides@53:Provide available@53:AvailabilityRequirement adoptions@56:ScreenAdoption performedQueries@79:PerformedQuery",
        ["EventContract"] = "id contractId contractRevision name storedName@16 properties:Property tags visibility@9 origin@9 predecessor@4 priorRevisions@4:PriorRevision",
        ["PriorRevision"] = "contractRevision predecessor properties:Property tags",
        ["Command"] = "id name properties:Property validations:Validation codeValidations:CodeValidation produces:ProducedEvent requirements:Requirement authorization:Authorization destination:Destination response@7:Response route@8:CommandRoute handler@23:Handler reads@25:DecisionRead calendar@37:CommandCalendar available@53:AvailabilityRequirement",
        ["CodeValidation"] = "requirementId",
        ["Handler"] = "requirementId resultVersion possibleEvents@35:ProducedEvent",
        ["DecisionRead"] = "name readModel key presence message@64 stream@75:CommandRoute reducer@75",
        ["ProducedEvent"] = "eventContract condition:Expression destination:Expression mappings:Mapping when:Condition tags destinationType@6:TypeReference route@10:CommandRoute",
        ["Destination"] = "type:TypeReference value:Expression",
        ["Mapping"] = "targetProperty source:Expression",
        ["ReadModel"] = "id name properties:Property propertyOrder@94 stream@75:ObserverFilter",
        ["Projection"] = "id name event@9 readModel transitions:Transition scope:Scope",
        ["Transition"] = "eventContract affectedInstance:AffectedInstance mappings:Mapping",
        ["AffectedInstance"] = "cardinality@1-3 key:Expression",
        ["Scope"] = "from:From join:Join children:Children nested:Nested every:Every removedWith:Removal removedWithJoin:JoinRemoval",
        ["From"] = "eventContract key:ProjectionKey parentKey:ProjectionKey mappings:ProjectionMapping updateOnly@82",
        ["Join"] = "eventContract on mappings:ProjectionMapping key:ProjectionKey",
        ["Children"] = "property identifiedBy ordering@43:ChildrenOrdering scope:Scope",
        ["ChildrenOrdering"] = "placement sortBy direction",
        ["Nested"] = "property scope:Scope",
        ["Every"] = "includeChildren subscribesToAllEvents mappings:ProjectionMapping",
        ["Removal"] = "eventContract key:ProjectionKey parentKey:ProjectionKey",
        ["JoinRemoval"] = "eventContract key:ProjectionKey",
        ["ProjectionKey"] = "kind value:ProjectionValue parts:KeyPart type",
        ["KeyPart"] = "property value:ProjectionValue",
        ["ProjectionMapping"] = "target operation source:ProjectionValue factor:ProjectionValue",
        ["ProjectionValue"] = "kind value:Value path parts@68:ProjectionTemplatePart",
        ["ProjectionTemplatePart"] = "text value:ProjectionValue",
        ["Reducer"] = "name event@9 readModel key initialState result transitions:ReducerTransition from@10:ObserverFilter",
        ["ReducerTransition"] = "eventContract requirementId",
        ["Query"] = "id name readModel argument:QueryArgument keyProperty keyParts@27:QueryKeyPart filters@14:QueryFilter cardinality delivery authorization:Authorization narrowing@47:Authorization available@53:AvailabilityRequirement tones@63:QueryTones where@71:Condition calendar@72:CommandCalendar computedFields@91:QueryComputedField",
        ["QueryComputedField"] = "field from:QueryDateOperand to:QueryDateOperand",
        ["QueryDateOperand"] = "property clock",
        ["QueryTones"] = "field cases:QueryToneCase otherwise:QueryToneOtherwise",
        ["QueryToneCase"] = "tone label condition:Condition",
        ["QueryToneOtherwise"] = "tone label",
        ["QueryArgument"] = "id name type:TypeReference source@83",
        ["QueryKeyPart"] = "id name type:TypeReference keyProperty source@83",
        ["QueryFilter"] = "id name type:TypeReference property match@61:Condition",
        ["QueryFilterValue"] = "filter value:Value",
        ["Specification"] = "id name givenEvents:SpecificationEvent givenReadModels:SpecificationReadModel givenCaller:Caller when:SpecificationCommand whenAppended:SpecificationEvent whenRedelivered@17:Redelivered thenEvents:SpecificationEvent thenNoEvents@17 thenEventsInAnyOrder thenReadModels:SpecificationReadModel thenAbsentReadModels@5:AbsentReadModel thenQueries:SpecificationQuery thenErrors:SpecificationError thenDenied thenReturns@7:ThenReturns givenClock@6 givenCaptures@6:SpecificationCapture givenGenerated@30:PinnedValue whenClock@6 whenTrigger@6:WhenTrigger whenCapture@6:SpecificationCapture thenInvocations@34:SpecificationCommand givenTimeZone@37 givenAbilityAnswers@51:AbilityAnswer givenIdentity@85:SpecificationIdentity",
        ["SpecificationIdentity"] = "subject name userName",
        ["SpecificationEvent"] = "eventContract values:PropertyValue eventSource:EventSource route@8:FixtureRoute unrouted@8 expectedTags@55",
        ["SpecificationCommand"] = "command values:PropertyValue generatedValues@7:PropertyValue eventSource:EventSource system@51 ability@51 inputs@51:AbilityFieldValue",
        ["AbilityFieldValue"] = "name value:Value",
        ["AbilityAnswer"] = "system ability kind outcome reason values:AbilityFieldValue",
        ["SpecificationReadModel"] = "readModel key:Value values:PropertyValue exactly",
        ["AbsentReadModel"] = "readModel key:Value",
        ["SpecificationQuery"] = "query key:Value filters@14:QueryFilterValue results:SpecificationReadModel exactly",
        ["SpecificationError"] = "code message",
        ["Redelivered"] = "reaction given",
        ["EventSource"] = "type:TypeReference value:Value",
        ["Validation"] = "property kind operand:Value message severity name requirementId clock@37:ClockOperand",
        ["Constraint"] = "name kind scope targets:ConstraintTarget releasedBy ignoreCasing message buffer@73:ConstraintBuffer",
        ["ConstraintTarget"] = "eventContract properties interval@73:ConstraintInterval",
        ["ConstraintInterval"] = "start end length:IntervalLength",
        ["ConstraintBuffer"] = "before:IntervalLength after:IntervalLength",
        ["IntervalLength"] = "amount property unit",
        ["Expression"] = "kind value:Value contextValue type:TypeReference member read@25 property@25 root source target clock@62:ClockOperand detail@81",
        ["Value"] = "kind value properties:PropertyValue values:Value",
        ["PropertyValue"] = "targetProperty value:Value",
        ["Requirement"] = "condition:Condition message severity",
        ["Condition"] = "kind left:ConditionOperand operator right:ConditionOperand",
        ["ConditionOperand"] = "clock@37:ClockOperand read@25 property dateOf@37 callerId@49 callerUserName@87 member@67 value:Value arithmetic@70:ArithmeticTerm",
        ["ArithmeticTerm"] = "sign operand:ConditionOperand",
        ["ClockOperand"] = "kind offset:ClockOffset dateOf",
        ["ClockOffset"] = "amount amountFrom@69:ClockAmountReference sign@69 unit",
        ["ClockAmountReference"] = "property read",
        ["CommandCalendar"] = "timeZone contextMember",
        ["ApplicationTimeZone"] = "id configurable",
        ["ContextMember"] = "name type",
        ["Response"] = "kind source type:TypeReference fields:ResponseField",
        ["ResponseField"] = "name source type:TypeReference",
        ["ThenReturns"] = "kind value:Value fields:ReturnField",
        ["ReturnField"] = "name value:Value",
        ["Policy"] = "name inputs@46:PolicyInput reads@44:PolicyRead condition:PolicyCondition requirementId",
        ["PolicyRead"] = "name readModel by",
        ["PolicyInput"] = "name type:TypeReference",
        ["PolicyInputMapping"] = "input property",
        ["PolicyCondition"] = "kind role group@80 claim targetKind value condition@44:Condition operand:PolicyCondition operator left:PolicyCondition right:PolicyCondition",
        ["Authorization"] = "kind name mappings@46:PolicyInputMapping operator left:Authorization right:Authorization",
        ["Caller"] = "authenticated id@49 userName@83 roles claims:CallerClaim",
        ["CallerClaim"] = "type value",
        ["EventSourceDeclaration"] = "id name sourceKind identifierType:TypeReference streams:EventStream",
        ["EventStream"] = "id name streamKind streamIdType:TypeReference streamIdParts:StreamIdPart streamIdPrefix@89",
        ["StreamIdPart"] = "name type:TypeReference",
        ["CommandRoute"] = "source stream streamId:Expression streamIdParts:RoutePart",
        ["RoutePart"] = "part value:Expression",
        ["FixtureRoute"] = "source stream streamId:Value streamIdParts:FixturePart",
        ["FixturePart"] = "part value:Value",
        ["ObserverFilter"] = "source stream",
        ["Trigger"] = "id name properties:Property",
        ["Graph"] = "name nodes:GraphNode edges:GraphEdge",
        ["GraphNode"] = "label properties:GraphProperty",
        ["GraphEdge"] = "type sourceLabel targetLabel identityProperty properties:GraphProperty",
        ["GraphProperty"] = "name type:TypeReference key",
        ["GraphProjection"] = "name graph nodes:GraphElementHandlers edges:GraphElementHandlers declaringSlice@60",
        ["GraphElementHandlers"] = "name handlers:GraphHandler",
        ["GraphHandler"] = "event key:ProjectionValue source:ProjectionValue target:ProjectionValue identity:ProjectionValue forEach@41 removes detach mappings:GraphMapping",
        ["GraphMapping"] = "name operation source:ProjectionValue factor:ProjectionValue",
        ["GraphSpecification"] = "owner name given:SpecificationEvent givenGraphs:GraphStep whenAppended:SpecificationEvent thenGraphs:GraphStep thenQueries@40:GraphQueryExpectation clock@40 givenCaller@83:Caller thenDenied@83",
        ["GraphQueryExpectation"] = "graphQuery exactly arguments:GraphPropertyValue rows:GraphRow",
        ["GraphRow"] = "values:GraphPropertyValue",
        ["GraphStep"] = "graph elements:GraphElementStep",
        ["GraphElementStep"] = "node absent name key:Value target:Value identity:Value values:GraphPropertyValue",
        ["GraphPropertyValue"] = "name value:Value",
        ["GraphQuery"] = "name graph readModel cardinality delivery arguments:GraphQueryArgument matches:GraphMatch conditions:GraphCondition returns:GraphReturn collects@54:GraphCollect authorization:Authorization id@79 declaringSlice@79",
        ["GraphQueryArgument"] = "name type:TypeReference key",
        ["GraphMatch"] = "optional start:GraphPatternNode hops:GraphHop",
        ["GraphPatternNode"] = "alias label",
        ["GraphHop"] = "alias type outgoing node:GraphPatternNode",
        ["GraphCondition"] = "alias name argument literal:Value",
        ["GraphReturn"] = "property alias source",
        ["GraphCollect"] = "property from hop:GraphHop cardinality row members:GraphCollectMember",
        ["GraphCollectMember"] = "property kind source",
        ["StateMachine"] = "name readModel states:State transitions:StateTransition specifications:LifecycleSpecification",
        ["State"] = "name initial final entering:StateEntry",
        ["StateEntry"] = "kind command workflow system@51 ability@51 inputs@51:AbilityInput requirement@51",
        ["StateTransition"] = "from event guard:Condition to",
        ["Workflow"] = "id@76 name subject nodes:WorkflowNode edges:WorkflowEdge specifications:LifecycleSpecification",
        ["LifecycleSpecification"] = "name given:SpecificationEvent whenAppended:SpecificationEvent whenStarted:Value outcomes:LifecycleOutcome then:LifecycleExpectation",
        ["LifecycleOutcome"] = "node outlet",
        ["LifecycleExpectation"] = "kind target command",
        ["WorkflowNode"] = "id@76 name kind trigger event stateMachine state every at onDayOfWeek onDayOfMonth command maxAttempts attemptTimeout retryDelay condition:Condition whenTrue whenFalse duration expiresAfter approverKind approver items maxParallel joinMode joinCount system@51 ability@51 inputs@51:AbilityInput returns@51:AbilityField requirement@51",
        ["WorkflowEdge"] = "from outlet to",
        ["Reaction"] = "id name triggers:ReactionTrigger runsAs@10:ReactionIdentity from@10:ObserverFilter",
        ["ReactionIdentity"] = "kind roles",
        ["ReactionTrigger"] = "kind source every at onDayOfWeek onDayOfMonth where:Condition produces:ProducedEvent invokes:Invocation requirementId",
        ["Invocation"] = "command mappings:Mapping onRefused@19:RefusalBranch system@51 ability@51 inputs@51:AbilityInput branches@51:InvocationBranch",
        ["AbilityInput"] = "input source:Expression",
        ["InvocationBranch"] = "selector produces:ProducedEvent",
        ["RefusalBranch"] = "selector constraint produces:ProducedEvent",
        ["Capture"] = "id name key map:CaptureMap appends:CaptureAppend children:CaptureChildren nested:CaptureNested sourceEvents@9 keyIsEventSource@33",
        ["CaptureChildren"] = "field identifiedBy map:CaptureMap appends:CaptureAppend",
        ["CaptureNested"] = "field map:CaptureMap appends:CaptureAppend",
        ["CaptureMap"] = "kind targets source template:TemplatePart separator translations:Translation",
        ["TemplatePart"] = "text field",
        ["Translation"] = "from to",
        ["CaptureAppend"] = "eventContract eventSourceType:TypeReference when:CaptureCondition mappings:CaptureMapping tags",
        ["CaptureCondition"] = "kind fields from to expression",
        ["CaptureMapping"] = "targetProperty field value:Expression",
        ["SpecificationCapture"] = "capture record:CaptureRecord",
        ["CaptureRecord"] = "fields:CaptureField",
        ["CaptureField"] = "name kind value:Value record:CaptureRecord records:CaptureRecord",
        ["PinnedValue"] = "command targetProperty value:Value",
        ["WhenTrigger"] = "kind trigger values:PropertyValue",
        ["Screen"] = "id name title description data:ScreenData actions:ScreenAction navigation:ScreenNavigation layout:ScreenLayout extensions@52:ScreenExtension components@52:ScreenComponent available@53:AvailabilityRequirement needs@56:ScreenNeed scope@56 titleFrom@65:ScreenTitleBinding",
        ["ScreenTitleBinding"] = "data property",
        ["ScreenData"] = "query by fields:ScreenField filters@66:QueryFilterValue available@59:AvailabilityRequirement",
        ["ScreenNeed"] = "name shape many fields:ScreenField",
        ["ScreenAdoption"] = "screen provisions:ScreenProvision",
        ["ScreenProvision"] = "need query by fields:ScreenProvisionField",
        ["ScreenProvisionField"] = "field path",
        ["ScreenField"] = "path label",
        ["ScreenAction"] = "command label subject inputs:ScreenInput when then available@59:AvailabilityRequirement",
        ["ScreenInput"] = "property from",
        ["ScreenNavigation"] = "screen trigger by opens parameters@84:ScreenNavigationParameter",
        ["ScreenNavigationParameter"] = "name argument from",
        ["ScreenLayout"] = "fits regions:ScreenRegion",
        ["ScreenRegion"] = "kind name shows title actions regions:ScreenRegion",
        ["Audience"] = "name",
        ["Rehearsal"] = "name description available@77:AvailabilityRequirement policy@77 overrides@77:RehearsalOverrides grants suspends",
        ["RehearsalOverrides"] = "permission available:AvailabilityRequirement policy",
        ["Role"] = "name description carries operatorOnly",
        ["Group"] = "name description",
        ["Identity"] = "description details:IdentityDetail",
        ["IdentityDetail"] = "name type:TypeReference source:IdentitySource",
        ["IdentitySource"] = "kind claim query by:ContextOperand requirementId",
        ["PerformedQuery"] = "id name readModel cardinality delivery arguments:PerformedQueryArgument authorization:Authorization",
        ["PerformedQueryArgument"] = "name kind type:TypeReference optional",
        ["Availability"] = "name requirements:AvailabilityRequirement",
        ["AvailabilityRequirement"] = "kind audience negated@58 availability condition:AvailabilityCondition operator left:AvailabilityRequirement right:AvailabilityRequirement",
        ["AvailabilityCondition"] = "kind path operator operand:ContextOperand left:AvailabilityCondition right:AvailabilityCondition",
        ["ContextOperand"] = "path value:Value",
        ["Provide"] = "name type:TypeReference readModel optional collection source:ProvideSource",
        ["ProvideSource"] = "kind query by:ContextOperand value:ContextOperand requirementId@57",
        ["ScreenExtension"] = "system reference",
        ["ScreenComponent"] = "name system component properties handles:ScreenSignalHandler",
        ["ScreenSignalHandler"] = "signal commands"
    }.ToImmutableDictionary(pair => Enum.Parse<EsmBaselineShape>(pair.Key), pair => pair.Value);

    static readonly ImmutableDictionary<uint, ImmutableDictionary<EsmBaselineShape, ImmutableDictionary<string, EsmBaselineShape>>> _baselines =
        Majors.ToImmutableDictionary(major => major, major => _definitions.ToImmutableDictionary(pair => pair.Key, pair => ParseFields(pair.Value, major)));

    internal static ImmutableDictionary<string, EsmBaselineShape> Fields(uint major, EsmBaselineShape shape) => _baselines[major][shape];

    // Operation-query shapes carry an identity only from the major that introduces `id` (v79); earlier majors keep the enclosing owner.
    internal static bool IsOwner(uint major, EsmBaselineShape shape) =>
        _owners.Contains(shape) && (shape is not (EsmBaselineShape.PerformedQuery or EsmBaselineShape.GraphQuery) || Fields(major, shape).ContainsKey("id"));

    internal static EsmBaselineShape Child(uint major, EsmBaselineShape shape, string field, JsonElement parent)
    {
        var child = Fields(major, shape)[field];
        if (shape != EsmBaselineShape.Condition || field is not ("left" or "right")) return child;
        if (IsLogicalCondition(parent))
        {
            return EsmBaselineShape.Condition;
        }

        return child;
    }

    internal static UnknownEsmCategory Category(EsmBaselineShape shape, JsonElement value, UnknownEsmCategory inherited) => shape switch
    {
        EsmBaselineShape.Policy or EsmBaselineShape.PolicyCondition or EsmBaselineShape.Authorization or EsmBaselineShape.Caller or EsmBaselineShape.CallerClaim => UnknownEsmCategory.Authorization,
        EsmBaselineShape.ReactionIdentity or EsmBaselineShape.EventSource or EsmBaselineShape.Destination or EsmBaselineShape.AffectedInstance or EsmBaselineShape.ProjectionKey => UnknownEsmCategory.IdentityMapping,
        EsmBaselineShape.Compliance => UnknownEsmCategory.Compliance,
        EsmBaselineShape.EventSourceDeclaration or EsmBaselineShape.EventStream or EsmBaselineShape.CommandRoute or EsmBaselineShape.FixtureRoute or EsmBaselineShape.ObserverFilter => UnknownEsmCategory.EventStreamRouting,
        EsmBaselineShape.Expression or EsmBaselineShape.ProjectionValue when IsIdentityValue(value) => UnknownEsmCategory.IdentityMapping,
        _ => inherited
    };

    static bool IsLogicalCondition(JsonElement value) => value.TryGetProperty("kind", out var kind) && kind.ValueKind == JsonValueKind.String && (kind.GetString() == "and" || kind.GetString() == "or");

    static bool IsIdentityValue(JsonElement value)
    {
        if (!value.TryGetProperty("kind", out var kind) || kind.ValueKind != JsonValueKind.String) return false;
        return kind.GetString() switch
        {
            "eventSourceIdentity" => true,
            "eventContext" => IsIdentityContext(value),
            _ => false
        };
    }

    static bool IsIdentityContext(JsonElement value) => value.TryGetProperty("contextValue", out var context) && context.ValueKind == JsonValueKind.String && context.GetString() == "eventSourceIdentity";

    static ImmutableDictionary<string, EsmBaselineShape> ParseFields(string fields, uint major) => fields.Split(' ')
        .Select(field => field.Split(':'))
        .Where(parts => IncludesMajor(parts[0], major))
        .ToImmutableDictionary(parts => parts[0].Split('@')[0], parts => parts.Length == 1 ? EsmBaselineShape.Atom : Enum.Parse<EsmBaselineShape>(parts[1]), StringComparer.Ordinal);

    static bool IncludesMajor(string field, uint major)
    {
        var gate = field.Split('@');
        if (gate.Length == 1) return true;
        var bounds = gate[1].Split('-');
        if (major < uint.Parse(bounds[0], CultureInfo.InvariantCulture)) return false;
        return bounds.Length == 1 || major <= uint.Parse(bounds[1], CultureInfo.InvariantCulture);
    }
}
