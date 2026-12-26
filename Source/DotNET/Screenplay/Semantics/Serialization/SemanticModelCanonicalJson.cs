// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

public static partial class SemanticModelCanonicalJson
{
    public const string Schema = "cratis.screenplay.esm";
    internal const uint SchemaVersion = 1;

    static readonly FrozenDictionary<SemanticPrimitiveType, string> _primitiveNames = new Dictionary<SemanticPrimitiveType, string>
    {
        [SemanticPrimitiveType.Uuid] = "uuid",
        [SemanticPrimitiveType.Text] = "string",
        [SemanticPrimitiveType.WholeNumber] = "integer",
        [SemanticPrimitiveType.DecimalNumber] = "decimal",
        [SemanticPrimitiveType.Boolean] = "boolean",
        [SemanticPrimitiveType.Date] = "date",
        [SemanticPrimitiveType.DateTime] = "dateTime",
        [SemanticPrimitiveType.Time] = "time"
    }.ToFrozenDictionary();

    static readonly FrozenDictionary<SemanticExpressionKind, string> _expressionKindNames = new Dictionary<SemanticExpressionKind, string>
    {
        [SemanticExpressionKind.Value] = "value",
        [SemanticExpressionKind.Resolved] = "resolved",
        [SemanticExpressionKind.EventContext] = "eventContext",
        [SemanticExpressionKind.Clock] = "clock",
        [SemanticExpressionKind.IdentityDetail] = "identityDetail",
        [SemanticExpressionKind.Refusal] = "refusal",
        [SemanticExpressionKind.ReadPath] = "readPath",
        [SemanticExpressionKind.InvocationValue] = "invocationValue",
        [SemanticExpressionKind.OneOf] = "oneOf"
    }.ToFrozenDictionary();

    static readonly FrozenDictionary<SemanticValueKind, string> _valueKindNames = new Dictionary<SemanticValueKind, string>
    {
        [SemanticValueKind.Null] = "null",
        [SemanticValueKind.Text] = "string",
        [SemanticValueKind.Number] = "number",
        [SemanticValueKind.Boolean] = "boolean",
        [SemanticValueKind.Array] = "array",
        [SemanticValueKind.Composite] = "object"
    }.ToFrozenDictionary();

    static readonly FrozenDictionary<SemanticValidationRuleKind, string> _validationKindNames = new Dictionary<SemanticValidationRuleKind, string>
    {
        [SemanticValidationRuleKind.NotEmpty] = "notEmpty",
        [SemanticValidationRuleKind.Maximum] = "maximum",
        [SemanticValidationRuleKind.Minimum] = "minimum",
        [SemanticValidationRuleKind.Equal] = "equal",
        [SemanticValidationRuleKind.NotEqual] = "notEqual",
        [SemanticValidationRuleKind.GreaterThan] = "greaterThan",
        [SemanticValidationRuleKind.GreaterThanOrEqual] = "greaterThanOrEqual",
        [SemanticValidationRuleKind.LessThan] = "lessThan",
        [SemanticValidationRuleKind.LessThanOrEqual] = "lessThanOrEqual",
        [SemanticValidationRuleKind.Length] = "length",
        [SemanticValidationRuleKind.AllGreaterThan] = "allGreaterThan",
        [SemanticValidationRuleKind.AllGreaterThanOrEqual] = "allGreaterThanOrEqual",
        [SemanticValidationRuleKind.Matches] = "matches",
        [SemanticValidationRuleKind.Checksum] = "checksum",
        [SemanticValidationRuleKind.Contains] = "contains",
        [SemanticValidationRuleKind.NotContains] = "notContains",
        [SemanticValidationRuleKind.StartsWith] = "startsWith",
        [SemanticValidationRuleKind.EndsWith] = "endsWith",
        [SemanticValidationRuleKind.DecimalPlaces] = "decimalPlaces",
        [SemanticValidationRuleKind.RulePredicate] = "rulePredicate",
        [SemanticValidationRuleKind.CodeValidation] = "codeValidation"
    }.ToFrozenDictionary();

    internal static byte[] Serialize(ExecutableSemanticModel model)
    {
        if (!model.SemanticVersion.IsAtLeast(EsmSchemaV89Support.Semantic) && EsmSchemaV89Support.UsesStreamIdPrefixes(model.Application))
        {
            throw new InvalidSemanticContract("A stream id prefix requires ESM v89.");
        }

        SemanticModelValidator.Validate(model.Application, model.SemanticVersion);
        var expected = SemanticRevision.Compute(SerializeWithoutRevision(model.LanguageVersion, model.SemanticVersion, model.Application));
        if (model.Revision != expected)
        {
            throw new InvalidSemanticContract($"Semantic revision '{model.Revision}' does not match computed revision '{expected}'.");
        }

        return Write(model.LanguageVersion, model.SemanticVersion, model.Revision, model.Application);
    }

    internal static byte[] SerializeWithoutRevision(
        LanguageVersion languageVersion,
        SemanticVersion semanticVersion,
        SemanticApplication application) =>
        Write(languageVersion, semanticVersion, null, application);

#if DEBUG
    internal static byte[] SerializeExpressionVector(ImmutableArray<SemanticExpression> expressions)
    {
        try
        {
            var buffer = new ArrayBufferWriter<byte>();
            using var writer = new Utf8JsonWriter(buffer, CanonicalJson.WriterOptions);
            writer.WriteStartArray();
            foreach (var expression in expressions)
            {
                WriteExpression(writer, expression);
            }

            writer.WriteEndArray();
            writer.Flush();
            return buffer.WrittenSpan.ToArray();
        }
        catch (InvalidOperationException)
        {
            throw new InvalidSemanticContract($"The semantic expression vector exceeds the canonical maximum depth of {CanonicalJson.MaximumDepth}.");
        }
    }
#endif

    static byte[] Write(
        LanguageVersion languageVersion,
        SemanticVersion semanticVersion,
        SemanticRevision? revision,
        SemanticApplication application)
    {
        RefuseUnpublishedClock(application, semanticVersion);
        if (!semanticVersion.IsAtLeast(SemanticVersion.V73) && EsmSchemaV73Support.UsesIntervalConstraints(application))
            throw new InvalidSemanticContract("Interval constraints need ESM v73 or later.");
        if (!semanticVersion.IsAtLeast(SemanticVersion.V72) && EsmSchemaV72Support.UsesQueryCalendars(application))
            throw new InvalidSemanticContract("Query calendars need ESM v72 or later.");
        if (!semanticVersion.IsAtLeast(SemanticVersion.V71) && EsmSchemaV71Support.UsesRowFilters(application))
            throw new InvalidSemanticContract("Query row filters require ESM v71 or later.");
        if (!semanticVersion.IsAtLeast(SemanticVersion.V65) && SemanticModelValidator.UsesScreenTitleBindings(application))
            throw new InvalidSemanticContract("A data-bound screen title requires ESM v65 or later.");
        if (!semanticVersion.IsAtLeast(SemanticVersion.V64) && EsmSchemaV64Support.UsesReadMessages(application))
            throw new InvalidSemanticContract("A reads message requires ESM v64 or later.");
        if (!semanticVersion.IsAtLeast(SemanticVersion.V63) && EsmSchemaV63Support.UsesQueryTones(application))
            throw new InvalidSemanticContract("Query tones require ESM v63 or later.");
        if (!semanticVersion.IsAtLeast(SemanticVersion.V62) && SemanticClockUsage.UsesMappings(application))
            throw new InvalidSemanticContract("Clock mappings require ESM v62 or later.");
        if (!semanticVersion.IsAtLeast(EsmSchemaV86Support.Semantic) && EsmSchemaV86Support.UsesTimeOfDay(application))
            throw new InvalidSemanticContract("The Time primitive requires ESM v86.");
        if (!semanticVersion.IsAtLeast(EsmSchemaV87Support.Semantic) && SemanticModelValidator.UsesCallerUserName(application))
            throw new InvalidSemanticContract("A policy state condition that compares with the caller's user name requires ESM v87.");
        if (!semanticVersion.IsAtLeast(EsmSchemaV88Support.Semantic) && SemanticModelValidator.UsesPresenceTests(application))
            throw new InvalidSemanticContract("A production condition that tests whether an optional command property was supplied requires ESM v88.");
        if (!semanticVersion.IsAtLeast(EsmSchemaV90Support.Semantic) && SemanticModelValidator.UsesIdentityDetailMembers(application))
            throw new InvalidSemanticContract("Mapping a member of an identity detail requires ESM v90.");
        if (!semanticVersion.IsAtLeast(EsmSchemaV91Support.Semantic) && EsmSchemaV91Support.UsesQueryComputedFields(application))
            throw new InvalidSemanticContract("Computed query fields require ESM v91.");
        try
        {
            var buffer = new ArrayBufferWriter<byte>();
            using var writer = new Utf8JsonWriter(buffer, CanonicalJson.WriterOptions);
            writer.WriteStartObject();
            writer.WriteString("schema", Schema);
            writer.WriteNumber("schemaVersion", languageVersion.Major);
            writer.WriteString("languageVersion", languageVersion.ToString());
            writer.WriteString("semanticVersion", semanticVersion.ToString());
            if (revision is not null)
            {
                writer.WriteString("revision", revision.Value.ToString());
            }

            writer.WritePropertyName("application");
            WriteApplication(writer, application, semanticVersion);
            writer.WriteEndObject();
            writer.Flush();
            return buffer.WrittenSpan.ToArray();
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidSemanticContract($"The semantic model could not be serialized: {exception.Message}");
        }
    }

    static void WriteApplication(Utf8JsonWriter writer, SemanticApplication application, SemanticVersion version)
    {
        writer.WriteStartObject();
        WriteId(writer, application.Id);
        CanonicalJson.WriteString(writer, "name", application.Name);
        WriteArray(writer, "concepts", application.Concepts.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), WriteConcept);
        WriteArray(writer, "types", application.Types.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), WriteCompositeType);
        var queries = application.Modules.SelectMany(module => module.Features).SelectMany(QueryDeclarations).ToDictionary(query => query.Id);
        WriteArray(writer, "modules", application.Modules.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), (output, module) => WriteModule(output, module, version, queries));
        WriteAudiencesAndAvailabilities(writer, application, version);
        if (application.Identity is { } identity) WriteIdentity(writer, identity);
        if (!application.Policies.IsDefaultOrEmpty) WriteArray(writer, "policies", application.Policies.OrderBy(_ => _.Name, StringComparer.Ordinal), (output, policy) => WritePolicy(output, policy, version));
        if (!application.Triggers.IsDefaultOrEmpty) WriteArray(writer, "triggers", application.Triggers.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), WriteTrigger);
        WriteLifecycles(writer, application, version);
        WriteGraphs(writer, application, version);
        if (!application.EventSources.IsDefaultOrEmpty) WriteArray(writer, "eventSources", application.EventSources.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), WriteEventSourceDeclaration);
        if (application.ReactionProductionMode is not null) writer.WriteString("reactionProductionMode", "atomic");
        if (application.CommandReadMode is not null) writer.WriteString("commandReadMode", "protected");
        WriteApplicationTimeZone(writer, application, version);
        WriteAgents(writer, application.Agents);
        WriteSystems(writer, application.Systems);
        WriteFreeScreens(writer, application, version, queries);
        writer.WriteEndObject();
    }

    static void WriteConcept(Utf8JsonWriter writer, SemanticConcept concept)
    {
        writer.WriteStartObject();
        WriteId(writer, concept.Id);
        CanonicalJson.WriteString(writer, "name", concept.Name);
        writer.WriteString("primitive", Primitive(concept.Primitive));
        WriteStringArray(writer, "values", concept.Values);
        WriteArray(writer, "validations", concept.Validations, WriteValidation);
        if (concept.Numbers is { } numbers) WriteArray(writer, "numbers", numbers, (output, number) => output.WriteNumberValue(number));
        if (concept.Compliance is { } compliance) WriteCompliance(writer, compliance);
        if (concept.Generation is { } generation) WriteGeneration(writer, generation);
        writer.WriteEndObject();
    }

    static void WriteCompliance(Utf8JsonWriter writer, SemanticConceptCompliance compliance)
    {
        writer.WriteStartObject("compliance");
        if (compliance.Personal is { } personal) WritePersonalData(writer, personal);
        if (compliance.Secret is { } secret) WriteSecret(writer, secret);
        writer.WriteEndObject();
    }

    static void WritePersonalData(Utf8JsonWriter writer, SemanticPersonalData personal)
    {
        writer.WriteStartObject("personal");
        if (personal.Special is { } special) CanonicalJson.WriteString(writer, "special", special);
        if (personal.Criminal) writer.WriteBoolean("criminal", true);
        writer.WriteEndObject();
    }

    static void WriteSecret(Utf8JsonWriter writer, SemanticSecret secret)
    {
        writer.WriteStartObject("secret");
        if (secret.Scope is { } scope) CanonicalJson.WriteString(writer, "scope", scope);
        writer.WriteEndObject();
    }

    static void WriteCompositeType(Utf8JsonWriter writer, SemanticCompositeType type)
    {
        writer.WriteStartObject();
        WriteId(writer, type.Id);
        CanonicalJson.WriteString(writer, "name", type.Name);
        WriteArray(writer, "properties", type.Properties.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), WriteProperty);
        writer.WriteEndObject();
    }

    static IEnumerable<SemanticKeyedQuery> QueryDeclarations(SemanticFeature feature) => feature.Slices.SelectMany(slice => slice.Queries).Concat(feature.Features.SelectMany(QueryDeclarations));

    static void WriteModule(Utf8JsonWriter writer, SemanticModule module, SemanticVersion version, IReadOnlyDictionary<SemanticId, SemanticKeyedQuery> queries)
    {
        writer.WriteStartObject();
        WriteId(writer, module.Id);
        CanonicalJson.WriteString(writer, "name", module.Name);
        WriteArray(writer, "features", module.Features.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), (output, feature) => WriteFeature(output, feature, version, queries));
        WriteProvides(writer, module.Provides, version);
        WriteAvailable(writer, module.Available, version);
        writer.WriteEndObject();
    }

    static void WriteFeature(Utf8JsonWriter writer, SemanticFeature feature, SemanticVersion version, IReadOnlyDictionary<SemanticId, SemanticKeyedQuery> queries)
    {
        writer.WriteStartObject();
        WriteId(writer, feature.Id);
        CanonicalJson.WriteString(writer, "name", feature.Name);
        WriteArray(writer, "features", feature.Features.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), (output, nested) => WriteFeature(output, nested, version, queries));
        WriteArray(writer, "slices", feature.Slices.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), (output, slice) => WriteSlice(output, slice, version, queries));
        WriteProvides(writer, feature.Provides, version);
        WriteAvailable(writer, feature.Available, version);
        writer.WriteEndObject();
    }

    static void WriteSlice(Utf8JsonWriter writer, SemanticSlice slice, SemanticVersion version, IReadOnlyDictionary<SemanticId, SemanticKeyedQuery> queries)
    {
        writer.WriteStartObject();
        WriteId(writer, slice.Id);
        CanonicalJson.WriteString(writer, "name", slice.Name);
        writer.WriteString("kind", SliceKind(slice.Kind));
        WriteArray(writer, "events", slice.Events.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), (output, @event) => WriteEvent(output, @event, version));
        WriteArray(writer, "commands", slice.Commands.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), (output, command) => WriteCommand(output, command, version));
        WriteArray(writer, "readModels", slice.ReadModels.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), (output, model) => WriteReadModel(output, model, version));
        WriteArray(writer, "projections", slice.Projections.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), (output, projection) => WriteProjection(output, projection, version));
        if (!slice.Reducers.IsEmpty) WriteArray(writer, "reducers", slice.Reducers.OrderBy(_ => _.Name, StringComparer.Ordinal), WriteReducer);
        WriteArray(writer, "queries", slice.Queries.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), (output, query) => WriteQuery(output, query, version));
        WriteArray(writer, "specifications", slice.Specifications.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), (output, specification) => WriteSpecification(output, specification, version, queries));
        WriteConstraints(writer, slice.Constraints);
        if (!slice.Reactions.IsDefaultOrEmpty) WriteArray(writer, "reactions", slice.Reactions.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), (output, reaction) => WriteReaction(output, reaction, version));
        if (!slice.Captures.IsDefaultOrEmpty) WriteArray(writer, "captures", slice.Captures.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), WriteCapture);
        if (slice.Direction is { } direction) writer.WriteString("direction", direction == SemanticTranslationDirection.Outbound ? "outbound" : "inbound");
        WriteScreens(writer, slice, version, queries);
        WriteAdoptions(writer, slice);
        WriteProvides(writer, slice.Provides, version);
        WriteAvailable(writer, slice.Available, version);
        if (!slice.PerformedQueries.IsDefaultOrEmpty) WriteArray(writer, "performedQueries", slice.PerformedQueries.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), WritePerformedQuery);
        writer.WriteEndObject();
    }

    static void WritePerformedQuery(Utf8JsonWriter writer, SemanticPerformedQuery query)
    {
        writer.WriteStartObject();
        WriteId(writer, query.Id);
        CanonicalJson.WriteString(writer, "name", query.Name);
        writer.WriteString("readModel", query.ReadModel.ToString());
        writer.WriteString("cardinality", QueryCardinality(query.Cardinality));
        writer.WriteString("delivery", QueryDelivery(query.Delivery));
        WriteArray(writer, "arguments", query.Arguments, (output, argument) =>
        {
            output.WriteStartObject();
            CanonicalJson.WriteString(output, "name", argument.Name);
            output.WriteString("kind", argument.Kind == SemanticPerformedQueryArgumentKind.Key ? "key" : "filter");
            output.WritePropertyName("type");
            WriteTypeReference(output, argument.Type!);
            output.WriteBoolean("optional", argument.IsOptional);
            output.WriteEndObject();
        });
        if (query.Authorization is not null)
        {
            writer.WritePropertyName("authorization");
            WriteAuthorization(writer, query.Authorization);
        }

        writer.WriteEndObject();
    }

    static void WriteReducer(Utf8JsonWriter writer, SemanticReducer reducer)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "name", reducer.Name);
        writer.WriteString(reducer.Target == SemanticProjectionTargetKind.Event ? "event" : "readModel", reducer.ReadModel.ToString());
        writer.WriteString("key", "eventSourceId");
        writer.WriteNull("initialState");
        writer.WriteString("result", "stateOrDelete");
        WriteArray(writer, "transitions", reducer.Transitions.OrderBy(_ => _.EventContract.ToString(), StringComparer.Ordinal), (output, transition) =>
        {
            output.WriteStartObject();
            output.WriteString("eventContract", transition.EventContract.ToString());
            CanonicalJson.WriteString(output, "requirementId", transition.RequirementId);
            output.WriteEndObject();
        });
        if (reducer.From is not null) WriteObserverFilter(writer, reducer.From);
        writer.WriteEndObject();
    }

    static void WriteProperty(Utf8JsonWriter writer, SemanticProperty property) => WriteProperty(writer, property, false);

    static void WriteProperty(Utf8JsonWriter writer, SemanticProperty property, bool command)
    {
        writer.WriteStartObject();
        WriteId(writer, property.Id);
        CanonicalJson.WriteString(writer, "name", property.Name);
        writer.WritePropertyName("type");
        WriteTypeReference(writer, property.Type);
        writer.WriteBoolean("identifier", property.IsIdentifier);
        if (command && property.IsGenerated) writer.WriteBoolean("generated", true);
        writer.WriteEndObject();
    }

    static void WriteTypeReference(Utf8JsonWriter writer, SemanticTypeReference type)
    {
        writer.WriteStartObject();
        writer.WriteString("kind", TypeReferenceKind(type.Kind));
        if (type.Kind == SemanticTypeReferenceKind.Primitive)
        {
            writer.WriteString("primitive", Primitive(type.Primitive));
            writer.WriteNull("target");
        }
        else
        {
            writer.WriteNull("primitive");
            writer.WriteString("target", type.Target.ToString());
        }

        writer.WriteBoolean("collection", type.IsCollection);
        writer.WriteBoolean("optional", type.IsOptional);
        writer.WriteEndObject();
    }

    static void WriteValidation(Utf8JsonWriter writer, SemanticValidationRule validation)
    {
        writer.WriteStartObject();
        WriteOptionalSemanticId(writer, "property", validation.Property);
        writer.WriteString("kind", ValidationKind(validation.Kind));
        WriteOptionalValue(writer, "operand", validation.Operand);
        WriteOptionalString(writer, "message", validation.Message);
        WriteSeverity(writer, validation.Severity);
        if (validation.Kind is SemanticValidationRuleKind.RulePredicate or SemanticValidationRuleKind.CodeValidation)
        {
            CanonicalJson.WriteString(writer, "name", validation.Name!);
            CanonicalJson.WriteString(writer, "requirementId", validation.RequirementId!);
        }
        WriteClockOperand(writer, validation.ClockOperand);
        writer.WriteEndObject();
    }

    static void WriteStoredName(Utf8JsonWriter writer, SemanticEventContract eventContract)
    {
        if (eventContract.StoredName is { } storedName && storedName != eventContract.Name) CanonicalJson.WriteString(writer, "storedName", storedName);
    }

    static void WriteEvent(Utf8JsonWriter writer, SemanticEventContract eventContract, SemanticVersion version)
    {
        writer.WriteStartObject();
        WriteId(writer, eventContract.Id);
        writer.WriteString("contractId", eventContract.ContractId.ToString());
        writer.WriteNumber("contractRevision", eventContract.Revision.Value);
        CanonicalJson.WriteString(writer, "name", eventContract.Name);
        WriteStoredName(writer, eventContract);
        WriteArray(writer, "properties", eventContract.Properties.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), WriteProperty);
        if (!eventContract.Tags.IsDefaultOrEmpty) WriteStringArray(writer, "tags", eventContract.Tags);
        if (eventContract.Visibility == SemanticEventVisibility.Public) writer.WriteString("visibility", "public");
        if (eventContract.Origin is not null) CanonicalJson.WriteString(writer, "origin", eventContract.Origin);
        if (version.IsAtLeast(SemanticVersion.V4) && !eventContract.PriorRevisions.IsDefaultOrEmpty)
        {
            writer.WriteNumber("predecessor", eventContract.Predecessor!.Value.Value);
            WriteArray(writer, "priorRevisions", eventContract.PriorRevisions, (output, prior) =>
            {
                output.WriteStartObject();
                output.WriteNumber("contractRevision", prior.Revision.Value);
                if (prior.Predecessor is { } predecessor) output.WriteNumber("predecessor", predecessor.Value);
                else output.WriteNull("predecessor");
                WriteArray(output, "properties", prior.Properties.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), WriteProperty);
                if (!prior.Tags.IsDefaultOrEmpty) WriteStringArray(output, "tags", prior.Tags);
                output.WriteEndObject();
            });
        }
        writer.WriteEndObject();
    }

    static void WriteCommand(Utf8JsonWriter writer, SemanticCommand command, SemanticVersion version)
    {
        writer.WriteStartObject();
        WriteId(writer, command.Id);
        CanonicalJson.WriteString(writer, "name", command.Name);
        WriteArray(writer, "properties", command.Properties.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), (output, property) => WriteProperty(output, property, version.IsAtLeast(SemanticVersion.V7)));
        WriteArray(writer, "validations", command.Validations, WriteValidation);
        WriteCodeValidations(writer, command.CodeValidations);
        WriteArray(writer, "produces", command.Produces, (output, produced) => WriteProducedEvent(output, produced, version, false));
        if (!command.Requirements.IsDefaultOrEmpty) WriteArray(writer, "requirements", command.Requirements, WriteRequirement);
        if (command.Authorization is not null)
        {
            writer.WritePropertyName("authorization");
            WriteAuthorization(writer, command.Authorization);
        }
        WriteAvailable(writer, command.Available, version);
        WriteCommandDestination(writer, command.Destination);
        if (command.Response is not null)
        {
            writer.WritePropertyName("response");
            WriteResponse(writer, command.Response);
        }
        if (command.Route is not null) WriteCommandRoute(writer, command.Route);
        if (command.Handler is { } handler)
        {
            writer.WritePropertyName("handler");
            WriteCommandHandler(writer, handler, version);
        }
        if (!command.Reads.IsDefaultOrEmpty) WriteArray(writer, "reads", command.Reads, (output, read) => WriteDecisionRead(output, read, version));
        WriteCommandCalendar(writer, command.Calendar);
        writer.WriteEndObject();
    }

    static void WriteCodeValidations(Utf8JsonWriter writer, ImmutableArray<SemanticCodeValidation> validations)
    {
        if (!validations.IsEmpty)
        {
            WriteArray(writer, "codeValidations", validations, WriteCodeValidation);
        }
    }

    static void WriteCodeValidation(Utf8JsonWriter writer, SemanticCodeValidation validation)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "requirementId", validation.RequirementId);
        writer.WriteEndObject();
    }

    static void WriteCommandDestination(Utf8JsonWriter writer, SemanticStateChangeDestination? destination)
    {
        if (destination is null)
        {
            return;
        }

        writer.WritePropertyName("destination");
        writer.WriteStartObject();
        writer.WritePropertyName("type");
        WriteTypeReference(writer, destination.Type);
        WriteOptionalExpression(writer, "value", destination.Value);
        writer.WriteEndObject();
    }

    static void WriteDecisionRead(Utf8JsonWriter writer, SemanticDecisionRead read, SemanticVersion version)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "name", read.Name);
        writer.WriteString("readModel", read.ReadModel.ToString());
        writer.WriteString("key", read.Key.ToString());
        writer.WriteString("presence", "required");
        if (read.Message is not null) CanonicalJson.WriteString(writer, "message", read.Message);
        if (version.IsAtLeast(SemanticVersion.V75))
        {
            if (read.Stream is not null) WriteCommandRoute(writer, read.Stream, "stream");
            if (read.Reducer is not null) CanonicalJson.WriteString(writer, "reducer", read.Reducer);
        }
        writer.WriteEndObject();
    }

    static void WriteProducedEvent(Utf8JsonWriter writer, SemanticProducedEvent produced, SemanticVersion version, bool reaction) =>
        WriteProducedEvent(writer, produced, new ProducedEventWriteContext(version, reaction, false));

    static void WriteProducedEvent(Utf8JsonWriter writer, SemanticProducedEvent produced, ProducedEventWriteContext context)
    {
        if (produced.DestinationType is not null && !CanWriteProductionDestinationType(context))
        {
            throw new InvalidSemanticContract("A production destination type requires an ESM v6 reaction.");
        }

        writer.WriteStartObject();
        writer.WriteString("eventContract", produced.EventContract.ToString());
        WriteProductionPayload(writer, produced, context.PossibleEvent);
        if (produced.When is not null)
        {
            writer.WritePropertyName("when");
            WriteCondition(writer, produced.When);
        }

        if (!produced.Tags.IsDefaultOrEmpty) WriteStringArray(writer, "tags", produced.Tags);
        if (produced.DestinationType is not null)
        {
            writer.WritePropertyName("destinationType");
            WriteTypeReference(writer, produced.DestinationType);
        }

        if (produced.Route is not null) WriteCommandRoute(writer, produced.Route);
        writer.WriteEndObject();
    }

    static bool CanWriteProductionDestinationType(ProducedEventWriteContext context) =>
        context.Reaction && context.Version.IsAtLeast(SemanticVersion.V6);

    static void WriteProductionPayload(Utf8JsonWriter writer, SemanticProducedEvent produced, bool possibleEvent)
    {
        if (possibleEvent)
        {
            WritePossibleEventDestination(writer, produced.Destination);
        }
        else
        {
            WriteOptionalExpression(writer, "condition", produced.Condition);
            WriteOptionalExpression(writer, "destination", produced.Destination);
            WriteArray(writer, "mappings", produced.Mappings, WriteMapping);
        }
    }

    static void WritePossibleEventDestination(Utf8JsonWriter writer, SemanticExpression? destination)
    {
        if (destination is null) return;
        writer.WritePropertyName("destination");
        WriteExpression(writer, destination, true);
    }

    static void WriteMapping(Utf8JsonWriter writer, SemanticPropertyMapping mapping)
    {
        writer.WriteStartObject();
        writer.WriteString("targetProperty", mapping.TargetProperty.ToString());
        writer.WritePropertyName("source");
        WriteExpression(writer, mapping.Source);
        writer.WriteEndObject();
    }

    static void WriteReadModel(Utf8JsonWriter writer, SemanticReadModel readModel, SemanticVersion version)
    {
        writer.WriteStartObject();
        WriteId(writer, readModel.Id);
        CanonicalJson.WriteString(writer, "name", readModel.Name);
        WriteArray(writer, "properties", readModel.Properties.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), WriteProperty);
        if (!readModel.PropertyOrder.IsDefaultOrEmpty)
        {
            writer.WriteStartArray("propertyOrder");
            foreach (var id in readModel.PropertyOrder) writer.WriteStringValue(id.ToString());
            writer.WriteEndArray();
        }
        if (version.IsAtLeast(SemanticVersion.V75) && readModel.Stream is not null) WriteObserverFilter(writer, readModel.Stream, "stream");
        writer.WriteEndObject();
    }

    static void WriteProjection(Utf8JsonWriter writer, SemanticProjection projection, SemanticVersion version)
    {
        writer.WriteStartObject();
        WriteId(writer, projection.Id);
        CanonicalJson.WriteString(writer, "name", projection.Name);
        writer.WriteString(projection.Target == SemanticProjectionTargetKind.Event ? "event" : "readModel", projection.ReadModel.ToString());
        WriteArray(writer, "transitions", projection.Transitions, (output, transition) => WriteTransition(output, transition, version));
        WriteProjectionScope(writer, projection.Scope);
        writer.WriteEndObject();
    }

    static void WriteTransition(Utf8JsonWriter writer, SemanticProjectionTransition transition, SemanticVersion version)
    {
        writer.WriteStartObject();
        writer.WriteString("eventContract", transition.EventContract.ToString());
        writer.WritePropertyName("affectedInstance");
        writer.WriteStartObject();
        if (!version.IsAtLeast(SemanticVersion.V4)) writer.WriteString("cardinality", AffectedCardinality(transition.AffectedInstance.Cardinality));
        writer.WritePropertyName("key");
        WriteExpression(writer, transition.AffectedInstance.Key);
        writer.WriteEndObject();
        WriteArray(writer, "mappings", transition.Mappings, WriteMapping);
        writer.WriteEndObject();
    }

    static void WriteQuery(Utf8JsonWriter writer, SemanticKeyedQuery query, SemanticVersion version)
    {
        writer.WriteStartObject();
        WriteId(writer, query.Id);
        CanonicalJson.WriteString(writer, "name", query.Name);
        writer.WriteString("readModel", query.ReadModel.ToString());
        if (query.Argument is not null && query.KeyProperty is { } keyProperty)
        {
            writer.WritePropertyName("argument");
            writer.WriteStartObject();
            WriteQueryParameter(writer, query.Argument.Id, query.Argument.Name, query.Argument.Type);
            if (query.Argument.Source is { } source) writer.WriteString("source", SemanticCallerQueryKeys.Token(source));
            writer.WriteEndObject();
            writer.WriteString("keyProperty", keyProperty.ToString());
        }
        if (!query.KeyParts.IsDefaultOrEmpty)
        {
            WriteArray(writer, "keyParts", query.KeyParts.OrderBy(part => part.KeyProperty.ToString(), StringComparer.Ordinal), WriteQueryKeyPart);
        }
        if (!query.Filters.IsDefaultOrEmpty) WriteArray(writer, "filters", query.Filters, WriteQueryFilter);
        writer.WriteString("cardinality", QueryCardinality(query.Cardinality));
        writer.WriteString("delivery", QueryDelivery(query.Delivery));
        if (query.Authorization is not null)
        {
            writer.WritePropertyName("authorization");
            WriteAuthorization(writer, query.Authorization);
        }
        if (query.Narrowing is not null)
        {
            writer.WritePropertyName("narrowing");
            WriteAuthorization(writer, query.Narrowing);
        }
        WriteAvailable(writer, query.Available, version);
        if (query.Tones is { } tone) WriteQueryTones(writer, tone);
        if (query.Where is { } where)
        {
            writer.WritePropertyName("where");
            WriteCondition(writer, where);
        }
        WriteCommandCalendar(writer, query.Calendar);
        if (!query.ComputedFields.IsDefaultOrEmpty) WriteArray(writer, "computedFields", query.ComputedFields, WriteQueryComputedField);
        writer.WriteEndObject();
    }

    static void WriteQueryKeyPart(Utf8JsonWriter writer, SemanticQueryKeyPart part)
    {
        writer.WriteStartObject();
        WriteQueryParameter(writer, part.Id, part.Name, part.Type);
        writer.WriteString("keyProperty", part.KeyProperty.ToString());
        if (part.Source is { } source) writer.WriteString("source", SemanticCallerQueryKeys.Token(source));
        writer.WriteEndObject();
    }

    static void WriteQueryFilter(Utf8JsonWriter writer, SemanticQueryFilter filter)
    {
        writer.WriteStartObject();
        WriteQueryParameter(writer, filter.Id, filter.Name, filter.Type);
        writer.WriteString("property", filter.Property.ToString());
        if (filter.Match is { } match)
        {
            writer.WritePropertyName("match");
            WriteCondition(writer, match);
        }
        writer.WriteEndObject();
    }

    static void WriteQueryParameter(Utf8JsonWriter writer, SemanticId id, string name, SemanticTypeReference type)
    {
        WriteId(writer, id);
        CanonicalJson.WriteString(writer, "name", name);
        writer.WritePropertyName("type");
        WriteTypeReference(writer, type);
    }

    static void WriteQueryFilterValue(Utf8JsonWriter writer, SemanticQueryFilterValue value)
    {
        writer.WriteStartObject();
        writer.WriteString("filter", value.Filter.ToString());
        writer.WritePropertyName("value");
        WriteValue(writer, value.Value);
        writer.WriteEndObject();
    }

    static void WriteSpecification(Utf8JsonWriter writer, SemanticSpecification specification, SemanticVersion version, IReadOnlyDictionary<SemanticId, SemanticKeyedQuery> queries)
    {
        writer.WriteStartObject();
        WriteId(writer, specification.Id);
        CanonicalJson.WriteString(writer, "name", specification.Name);
        WriteArray(writer, "givenEvents", specification.GivenEvents, WriteSpecificationEvent);
        WriteArray(writer, "givenReadModels", specification.GivenReadModels, WriteSpecificationReadModel);
        if (specification.GivenCaller is not null)
        {
            writer.WritePropertyName("givenCaller");
            WriteCaller(writer, specification.GivenCaller);
        }
        WriteSpecificationWhen(writer, specification);
        WriteRecoverySpecification(writer, specification);
        if (specification.ThenEventsInAnyOrder) writer.WriteBoolean("thenEventsInAnyOrder", true);
        WriteArray(writer, "thenReadModels", specification.ThenReadModels, WriteSpecificationReadModel);
        if (version.IsAtLeast(SemanticVersion.V5)) WriteArray(writer, "thenAbsentReadModels", specification.ThenAbsentReadModels, WriteSpecificationAbsentReadModel);
        WriteArray(writer, "thenQueries", specification.ThenQueries, (output, value) => WriteSpecificationQuery(output, value, queries[value.Query]));
        WriteArray(writer, "thenErrors", specification.ThenErrors, WriteSpecificationError);
        if (specification.ThenDenied) writer.WriteBoolean("thenDenied", true);
        if (specification.ThenReturns is not null)
        {
            writer.WritePropertyName("thenReturns");
            WriteThenReturns(writer, specification.ThenReturns);
        }
        WriteAutomationSpecification(writer, specification);
        if (specification.GivenTimeZone is not null) CanonicalJson.WriteString(writer, "givenTimeZone", specification.GivenTimeZone);
        if (!specification.GivenAbilityAnswers.IsDefaultOrEmpty) WriteArray(writer, "givenAbilityAnswers", specification.GivenAbilityAnswers, WriteAbilityAnswer);
        if (specification.GivenIdentity is { } identity) WriteSpecificationIdentity(writer, identity);
        writer.WriteEndObject();
    }

    static void WriteSpecificationIdentity(Utf8JsonWriter writer, SemanticSpecificationIdentity identity)
    {
        writer.WriteStartObject("givenIdentity");
        CanonicalJson.WriteString(writer, "subject", identity.Subject);
        CanonicalJson.WriteString(writer, "name", identity.Name);
        CanonicalJson.WriteString(writer, "userName", identity.UserName);
        writer.WriteEndObject();
    }

    static void WriteSpecificationWhen(Utf8JsonWriter writer, SemanticSpecification specification)
    {
        if (specification.When is not null)
        {
            writer.WritePropertyName("when");
            WriteSpecificationCommand(writer, specification.When);
        }
        if (specification.WhenAppended is not null)
        {
            writer.WritePropertyName("whenAppended");
            WriteSpecificationAppend(writer, specification.WhenAppended);
        }
    }

    static void WriteRecoverySpecification(Utf8JsonWriter writer, SemanticSpecification specification)
    {
        if (specification.WhenRedelivered is { } redelivered)
        {
            writer.WritePropertyName("whenRedelivered");
            writer.WriteStartObject();
            writer.WriteString("reaction", redelivered.Reaction.ToString());
            writer.WriteNumber("given", redelivered.Given);
            writer.WriteEndObject();
        }

        WriteArray(writer, "thenEvents", specification.ThenEvents, WriteSpecificationEvent);
        if (specification.ThenNoEvents) writer.WriteBoolean("thenNoEvents", true);
    }

    static void WriteSpecificationAppend(Utf8JsonWriter writer, SemanticSpecificationAppend value)
    {
        writer.WriteStartObject();
        writer.WriteString("eventContract", value.EventContract.ToString());
        WriteArray(writer, "values", value.Values.OrderBy(_ => _.TargetProperty.ToString(), StringComparer.Ordinal), WritePropertyValue);
        if (value.EventSource is not null) WriteEventSource(writer, value.EventSource);
        if (value.Route is not null) WriteFixtureRoute(writer, value.Route);
        writer.WriteEndObject();
    }

    static void WriteSpecificationEvent(Utf8JsonWriter writer, SemanticSpecificationEvent value)
    {
        writer.WriteStartObject();
        writer.WriteString("eventContract", value.EventContract.ToString());
        WriteArray(writer, "values", value.Values.OrderBy(_ => _.TargetProperty.ToString(), StringComparer.Ordinal), WritePropertyValue);
        if (value.EventSource is not null) WriteEventSource(writer, value.EventSource);
        if (value.Route is not null) WriteFixtureRoute(writer, value.Route);
        if (value.Unrouted) writer.WriteBoolean("unrouted", true);
        if (value.ExpectedTags is { IsDefault: false } expectedTags) WriteStringArray(writer, "expectedTags", expectedTags);
        writer.WriteEndObject();
    }

    static void WriteEventSource(Utf8JsonWriter writer, SemanticEventSourceIdentity source)
    {
        writer.WritePropertyName("eventSource");
        writer.WriteStartObject();
        writer.WritePropertyName("type");
        WriteTypeReference(writer, source.Type);
        writer.WritePropertyName("value");
        WriteValue(writer, source.Value);
        writer.WriteEndObject();
    }

    static void WriteSpecificationCommand(Utf8JsonWriter writer, SemanticSpecificationCommand value)
    {
        writer.WriteStartObject();
        writer.WriteString("command", value.Command.ToString());
        WriteArray(writer, "values", value.Values.OrderBy(_ => _.TargetProperty.ToString(), StringComparer.Ordinal), WritePropertyValue);
        if (!value.GeneratedValues.IsDefaultOrEmpty)
        {
            WriteArray(writer, "generatedValues", value.GeneratedValues.OrderBy(_ => _.TargetProperty.ToString(), StringComparer.Ordinal), WritePropertyValue);
        }
        if (value.EventSource is not null) WriteEventSource(writer, value.EventSource);
        writer.WriteEndObject();
    }

    static void WriteSpecificationReadModel(Utf8JsonWriter writer, SemanticSpecificationReadModel value)
    {
        writer.WriteStartObject();
        writer.WriteString("readModel", value.ReadModel.ToString());
        writer.WritePropertyName("key");
        WriteValue(writer, value.Key);
        WriteArray(writer, "values", value.Values.OrderBy(_ => _.TargetProperty.ToString(), StringComparer.Ordinal), WritePropertyValue);
        if (value.Exactly) writer.WriteBoolean("exactly", true);
        writer.WriteEndObject();
    }

    static void WriteSpecificationAbsentReadModel(Utf8JsonWriter writer, SemanticSpecificationAbsentReadModel value)
    {
        writer.WriteStartObject();
        writer.WriteString("readModel", value.ReadModel.ToString());
        writer.WritePropertyName("key");
        WriteValue(writer, value.Key);
        writer.WriteEndObject();
    }

    static void WriteSpecificationQuery(Utf8JsonWriter writer, SemanticSpecificationQueryResult value, SemanticKeyedQuery query)
    {
        writer.WriteStartObject();
        writer.WriteString("query", value.Query.ToString());
        writer.WritePropertyName("key");
        WriteValue(writer, value.Key);
        if (!value.Filters.IsDefaultOrEmpty) WriteArray(writer, "filters", query.Filters.Select(filter => value.Filters.SingleOrDefault(supplied => supplied.Filter == filter.Id)).OfType<SemanticQueryFilterValue>(), WriteQueryFilterValue);
        WriteArray(writer, "results", value.Results, WriteSpecificationReadModel);
        if (value.Exactly) writer.WriteBoolean("exactly", true);
        writer.WriteEndObject();
    }

    static void WriteSpecificationError(Utf8JsonWriter writer, SemanticSpecificationError value)
    {
        writer.WriteStartObject();
        WriteOptionalString(writer, "code", value.Code);
        WriteOptionalString(writer, "message", value.Message);
        writer.WriteEndObject();
    }

    static void WritePropertyValue(Utf8JsonWriter writer, SemanticPropertyValue value)
    {
        writer.WriteStartObject();
        writer.WriteString("targetProperty", value.TargetProperty.ToString());
        writer.WritePropertyName("value");
        WriteValue(writer, value.Value);
        writer.WriteEndObject();
    }

    static void WriteExpression(Utf8JsonWriter writer, SemanticExpression expression, bool possibleEventDestination = false)
    {
        writer.WriteStartObject();
        writer.WriteString("kind", ExpressionKind(expression.Kind));
        if (expression is SemanticOneOfExpression oneOf) WriteOneOf(writer, oneOf, possibleEventDestination);
        else WriteExpressionMembers(writer, expression);
        writer.WriteEndObject();
    }

    static void WriteOneOf(Utf8JsonWriter writer, SemanticOneOfExpression oneOf, bool possibleEventDestination)
    {
        if (!CanWriteOneOf(oneOf, possibleEventDestination)) throw new InvalidSemanticContract("A semantic expression variant is malformed or unknown.");
        writer.WriteString("property", oneOf.CollectionProperty.ToString());
    }

    static bool CanWriteOneOf(SemanticOneOfExpression oneOf, bool possibleEventDestination) =>
        possibleEventDestination && oneOf.Kind == SemanticExpressionKind.OneOf && oneOf.CollectionProperty.IsSet;

    static void WriteExpressionMembers(Utf8JsonWriter writer, SemanticExpression expression)
    {
        switch (expression)
        {
            case SemanticValueExpression value:
                writer.WritePropertyName("value");
                WriteValue(writer, value.Value);
                break;
            case SemanticIdentityDetailExpression detail:
                CanonicalJson.WriteString(writer, "detail", detail.Detail);
                if (detail.Member is { } identityMember) writer.WriteString("property", identityMember.ToString());
                writer.WritePropertyName("type");
                WriteTypeReference(writer, detail.Type);
                break;
            case SemanticClockExpression clock:
                WriteClockOperand(writer, clock.Operand);
                writer.WritePropertyName("type");
                WriteTypeReference(writer, clock.Type);
                break;
            case SemanticEventContextExpression context:
                writer.WriteString("contextValue", ContextValue(context.Value));
                writer.WritePropertyName("type");
                WriteTypeReference(writer, context.Type);
                break;
            case SemanticRefusalExpression refusal:
                writer.WriteString("member", refusal.Member);
                writer.WritePropertyName("type");
                WriteTypeReference(writer, refusal.Type);
                break;
            case SemanticInvocationValueExpression invocationValue:
                writer.WriteString("member", InvocationMember(invocationValue));
                writer.WritePropertyName("type");
                WriteTypeReference(writer, invocationValue.Type);
                break;
            case SemanticReadPathExpression readPath:
                CanonicalJson.WriteString(writer, "read", readPath.Read);
                writer.WriteString("property", readPath.PropertyId.ToString());
                break;
            case SemanticResolvedExpression resolved:
                writer.WriteString("root", ExpressionRoot(resolved.Root));
                writer.WriteString("source", ExpressionSource(resolved.Source));
                writer.WriteString("target", resolved.Target.ToString());
                break;
            default:
                throw new InvalidSemanticContract("A semantic expression variant is malformed or unknown.");
        }
    }

    static string InvocationMember(SemanticInvocationValueExpression expression) =>
        expression.Member.Length == 0 ? expression.Source : $"{expression.Source}.{expression.Member}";

    static void WriteValue(Utf8JsonWriter writer, SemanticValue value)
    {
        writer.WriteStartObject();
        writer.WriteString("kind", ValueKind(value.Kind));
        switch (value)
        {
            case SemanticNullValue:
                break;
            case SemanticTextValue text:
                CanonicalJson.WriteString(writer, "value", text.Value);
                break;
            case SemanticNumberValue number:
                CanonicalJson.WriteDecimal(writer, "value", number.Value);
                break;
            case SemanticBooleanValue boolean:
                writer.WriteBoolean("value", boolean.Value);
                break;
            case SemanticArrayValue array:
                WriteArrayValue(writer, array);
                break;
            case SemanticCompositeValue objectValue:
                WriteCompositeValue(writer, objectValue);
                break;
            default:
                throw new InvalidSemanticContract("A semantic value variant is malformed or unknown.");
        }

        writer.WriteEndObject();
    }

    static void WriteArrayValue(Utf8JsonWriter writer, SemanticArrayValue array)
    {
        if (array.Values.IsDefault || array.Values.Any(_ => _ is null))
        {
            throw new InvalidSemanticContract("A semantic array value is malformed.");
        }

        WriteArray(writer, "values", array.Values, WriteValue);
    }

    static void WriteCompositeValue(Utf8JsonWriter writer, SemanticCompositeValue objectValue)
    {
        if (HasMalformedCompositeProperties(objectValue.Properties) || HasDuplicateCompositeTargets(objectValue.Properties))
        {
            throw new InvalidSemanticContract("A semantic object value is malformed.");
        }

        WriteArray(
            writer,
            "properties",
            objectValue.Properties.OrderBy(_ => _.TargetProperty.ToString(), StringComparer.Ordinal),
            WritePropertyValue);
    }

    static bool HasMalformedCompositeProperties(ImmutableArray<SemanticPropertyValue> properties) =>
        properties.IsDefault || properties.Any(property => property is not { TargetProperty.IsSet: true, Value: not null });

    static bool HasDuplicateCompositeTargets(ImmutableArray<SemanticPropertyValue> properties) =>
        properties.Select(property => property.TargetProperty).Distinct().Count() != properties.Length;

    static void WriteOptionalExpression(Utf8JsonWriter writer, string name, SemanticExpression? expression) =>
        WriteOptionalObject(writer, name, expression, static (output, value) => WriteExpression(output, value));

    static void WriteOptionalValue(Utf8JsonWriter writer, string name, SemanticValue? value) =>
        WriteOptionalObject(writer, name, value, WriteValue);

    static void WriteOptionalObject<T>(Utf8JsonWriter writer, string name, T? value, Action<Utf8JsonWriter, T> write)
        where T : class
    {
        writer.WritePropertyName(name);
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            write(writer, value);
        }
    }

    static void WriteId(Utf8JsonWriter writer, SemanticId id) => writer.WriteString("id", id.ToString());

    static void WriteOptionalSemanticId(Utf8JsonWriter writer, string name, SemanticId id)
    {
        if (id.IsSet)
        {
            writer.WriteString(name, id.ToString());
        }
        else
        {
            writer.WriteNull(name);
        }
    }

    static void WriteOptionalString(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null)
        {
            writer.WriteNull(name);
        }
        else
        {
            CanonicalJson.WriteString(writer, name, value);
        }
    }

    static void WriteStringArray(Utf8JsonWriter writer, string name, ImmutableArray<string> values) =>
        WriteArray(writer, name, EnumerateStrings(values), CanonicalJson.WriteStringValue);

    static IEnumerable<string> EnumerateStrings(ImmutableArray<string> values)
    {
        // Use the concrete enumerator so a default array fails as before.
        foreach (var value in values)
        {
            yield return value;
        }
    }

    static void WriteArray<T>(Utf8JsonWriter writer, string name, IEnumerable<T> values, Action<Utf8JsonWriter, T> write)
    {
        writer.WritePropertyName(name);
        writer.WriteStartArray();
        foreach (var value in values)
        {
            write(writer, value);
        }

        writer.WriteEndArray();
    }

    static string SliceKind(SemanticSliceKind value) => value switch
    {
        SemanticSliceKind.StateChange => "stateChange",
        SemanticSliceKind.StateView => "stateView",
        SemanticSliceKind.Automation => "automation",
        SemanticSliceKind.Translate => "translate",
        _ => throw Unknown(nameof(SemanticSliceKind), value)
    };

    static string Primitive(SemanticPrimitiveType value) => DiscriminatorName(_primitiveNames, value);

    static string TypeReferenceKind(SemanticTypeReferenceKind value) => value switch
    {
        SemanticTypeReferenceKind.Primitive => "primitive",
        SemanticTypeReferenceKind.Concept => "concept",
        SemanticTypeReferenceKind.CompositeType => "compositeType",
        SemanticTypeReferenceKind.IdentityReadModel => "readModel",
        _ => throw Unknown(nameof(SemanticTypeReferenceKind), value)
    };

    static void WriteSeverity(Utf8JsonWriter writer, SemanticValidationSeverity severity)
    {
        switch (severity)
        {
            case SemanticValidationSeverity.Error: break;
            case SemanticValidationSeverity.Warning: writer.WriteString("severity", "warning"); break;
            case SemanticValidationSeverity.Information: writer.WriteString("severity", "information"); break;
            default: throw Unknown(nameof(SemanticValidationSeverity), severity);
        }
    }

    static string ValidationKind(SemanticValidationRuleKind value) => DiscriminatorName(_validationKindNames, value);

    static string ContextValue(SemanticEventContextValueKind kind) => kind switch
    {
        SemanticEventContextValueKind.EventSourceIdentity => "eventSourceIdentity",
        SemanticEventContextValueKind.Occurred => "occurred",
        SemanticEventContextValueKind.CausedBySubject => "causedBySubject",
        SemanticEventContextValueKind.CausedByName => "causedByName",
        SemanticEventContextValueKind.CausedByUserName => "causedByUserName",
        _ => throw Unknown(nameof(SemanticEventContextValueKind), kind)
    };

    static string ExpressionKind(SemanticExpressionKind value) => DiscriminatorName(_expressionKindNames, value);

    static string ExpressionRoot(SemanticExpressionRootKind value) => value switch
    {
        SemanticExpressionRootKind.Command => "command",
        SemanticExpressionRootKind.Event => "event",
        SemanticExpressionRootKind.Trigger => "trigger",
        _ => throw Unknown(nameof(SemanticExpressionRootKind), value)
    };

    static string ExpressionSource(SemanticExpressionSourceKind value) => value switch
    {
        SemanticExpressionSourceKind.Property => "property",
        _ => throw Unknown(nameof(SemanticExpressionSourceKind), value)
    };

    static string ValueKind(SemanticValueKind value) => DiscriminatorName(_valueKindNames, value);

    static string AffectedCardinality(AffectedInstanceCardinality value) => value switch
    {
        AffectedInstanceCardinality.One => "one",
        AffectedInstanceCardinality.ZeroOrOne => "zeroOrOne",
        AffectedInstanceCardinality.Many => "many",
        _ => throw Unknown(nameof(AffectedInstanceCardinality), value)
    };

    static string QueryCardinality(SemanticQueryCardinality value) => value switch
    {
        SemanticQueryCardinality.One => "one",
        SemanticQueryCardinality.ZeroOrOne => "zeroOrOne",
        SemanticQueryCardinality.Many => "many",
        _ => throw Unknown(nameof(SemanticQueryCardinality), value)
    };

    static string QueryDelivery(SemanticQueryDelivery value) => value switch
    {
        SemanticQueryDelivery.Snapshot => "snapshot",
        SemanticQueryDelivery.Live => "live",
        _ => throw Unknown(nameof(SemanticQueryDelivery), value)
    };

    static string DiscriminatorName<T>(FrozenDictionary<T, string> names, T value)
        where T : struct, Enum =>
        names.TryGetValue(value, out var name) ? name : throw Unknown(typeof(T).Name, value);

    static InvalidSemanticContract Unknown<T>(string name, T value) =>
        new($"Unknown {name} value '{value}'.");
}
