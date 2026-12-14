// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    const int SecondsPerDay = 86_400;

    internal static bool IsRoundTripInstant(string? value) =>
        value is not null &&
        DateTimeOffset.TryParseExact(value, "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out _);

    // ESM v6 constructs: triggers, reactions, captures, the automation and translate slice kinds and the
    // specification clock, trigger and capture forms. A v6 model contains one; a model before v6 contains none.
    static bool UsesAutomation(SemanticApplication application) =>
        !application.Triggers.IsDefaultOrEmpty ||
        application.Modules.SelectMany(module => module.Features).SelectMany(AllSlices).Any(SliceUsesAutomation);

    static bool SliceUsesAutomation(SemanticSlice slice) =>
        slice.Kind is SemanticSliceKind.Automation or SemanticSliceKind.Translate ||
        !slice.Reactions.IsDefaultOrEmpty || !slice.Captures.IsDefaultOrEmpty ||
        slice.Specifications.Any(SpecificationUsesAutomation);

    static bool SpecificationUsesAutomation(SemanticSpecification specification) => specification is
    { GivenClock: not null } or { WhenClock: not null } or { WhenTrigger: not null } or { WhenCapture: not null } ||
        !specification.GivenCaptures.IsDefaultOrEmpty;

    static void ValidateAutomationVersion(SemanticApplication application, SemanticVersion semanticVersion)
    {
        var automation = UsesAutomation(application);
        if (semanticVersion == SemanticVersion.V6 && !automation)
        {
            throw new InvalidSemanticContract("An ESM v6 model must contain a trigger, a reaction, a capture, or a specification clock, trigger or capture.");
        }

        if (!semanticVersion.IsAtLeast(SemanticVersion.V6) && automation)
        {
            throw new InvalidSemanticContract("Triggers, reactions, captures and specification clocks require ESM v6.");
        }
    }

    private sealed partial class ValidationContext
    {
        readonly Dictionary<SemanticId, SemanticApplicationTrigger> _triggers = [];
        readonly List<SemanticReaction> _reactions = [];
        readonly Dictionary<SemanticId, SemanticCapture> _captures = [];
        bool _occurrenceRoots;

        static bool HasMisplacedAutomation(SemanticSlice slice) => slice.Kind switch
        {
            SemanticSliceKind.Translate => false,
            SemanticSliceKind.Automation => !slice.Captures.IsEmpty,
            _ => !slice.Reactions.IsEmpty || !slice.Captures.IsEmpty
        };

        static bool HasClockFields(SemanticReactionTrigger trigger) => trigger is
        { Every: not null } or { At: not null } or { OnDayOfWeek: not null } or { OnDayOfMonth: not null };

        static bool IsBuiltInTrigger(SemanticReactionTrigger trigger)
        {
            if (trigger.Source.IsSet) return false;

            return trigger switch
            {
                { Kind: SemanticReactionTriggerKind.Startup or SemanticReactionTriggerKind.Shutdown } => true,
                { Kind: SemanticReactionTriggerKind.Interval, Every: > 0, At: null, OnDayOfWeek: null, OnDayOfMonth: null } => true,
                { Kind: SemanticReactionTriggerKind.Schedule, Every: null, At: >= 0 and < SecondsPerDay } => HasValidScheduleDay(trigger),
                _ => false
            };
        }

        static bool HasValidScheduleDay(SemanticReactionTrigger trigger) => trigger is
        { OnDayOfWeek: null, OnDayOfMonth: null or (>= 1 and <= 31) } or { OnDayOfWeek: >= 0 and <= 6, OnDayOfMonth: null };

        static void RequireEventMappings(SemanticEventContract eventContract, HashSet<SemanticId> mapped)
        {
            if (eventContract.Properties.Any(_ => !_.Type.IsOptional && !mapped.Contains(_.Id)))
            {
                throw new InvalidSemanticContract("A produced event must map every required event property.");
            }
        }

        static bool HasCaptureMapShape(SemanticCaptureMap operation) => operation switch
        {
            { Kind: SemanticCaptureMapKind.Value, Targets.Length: 1, Source.Length: > 0, Template.IsEmpty: true, Separator: null } => true,
            { Kind: SemanticCaptureMapKind.Template, Targets.Length: 1, Source: null, Separator: null, Template.IsEmpty: false } =>
                operation.Template.All(part => (part.Text is null) != (part.Field is null)),
            { Kind: SemanticCaptureMapKind.Split, Targets.Length: >= 1, Source.Length: > 0, Separator.Length: > 0, Template.IsEmpty: true, Translations.IsEmpty: true } => true,
            _ => false
        };

        void RegisterTriggers(SemanticApplication application)
        {
            RequireObjects(application.Triggers, nameof(application.Triggers), "trigger");
            RejectDuplicateNames(application.Triggers.Select(_ => _.Name), "trigger");
            foreach (var trigger in application.Triggers)
            {
                Register(trigger.Id, trigger.Name, "trigger");
                RegisterProperties(trigger.Properties, $"trigger '{trigger.Name}'");
                _triggers.Add(trigger.Id, trigger);
            }
        }

        void RegisterAutomation(SemanticSlice slice)
        {
            RequireObjects(slice.Reactions, nameof(slice.Reactions), "reaction");
            RequireObjects(slice.Captures, nameof(slice.Captures), "capture");
            RejectDuplicateNames(slice.Reactions.Select(_ => _.Name), $"reaction in slice '{slice.Name}'");
            RejectDuplicateNames(slice.Captures.Select(_ => _.Name), $"capture in slice '{slice.Name}'");
            if (HasMisplacedAutomation(slice))
            {
                throw new InvalidSemanticContract($"Slice '{slice.Name}' holds reactions outside an automation or translate slice, or captures outside a translate slice.");
            }

            foreach (var reaction in slice.Reactions)
            {
                Register(reaction.Id, reaction.Name, "reaction");
                _reactions.Add(reaction);
            }

            foreach (var capture in slice.Captures)
            {
                Register(capture.Id, capture.Name, "capture");
                _captures.Add(capture.Id, capture);
            }
        }

        void ValidateTriggers()
        {
            foreach (var trigger in _triggers.Values)
            {
                ValidateOwner(trigger.Id, () => ValidateProperties(trigger.Properties));
            }
        }

        void ValidateAutomation(SemanticSlice slice)
        {
            foreach (var reaction in slice.Reactions)
            {
                ValidateOwner(reaction.Id, () => ValidateReaction(reaction));
            }

            foreach (var capture in slice.Captures)
            {
                ValidateOwner(capture.Id, () => ValidateCapture(capture));
            }
        }

        void ValidateReaction(SemanticReaction reaction)
        {
            ValidateObserverFilter(reaction.From);
            if (reaction.From is not null && reaction.Triggers.Any(trigger => trigger.Kind != SemanticReactionTriggerKind.Event))
            {
                throw new InvalidSemanticContract("A filtered reaction requires only event triggers.");
            }
            if (reaction.Triggers.SelectMany(trigger => trigger.Produces).Any(produced => produced.Route is not null))
            {
                throw new InvalidSemanticContract("Reaction productions cannot declare routes.");
            }
            if (reaction.Triggers.IsDefaultOrEmpty)
            {
                throw new InvalidSemanticContract($"Reaction '{reaction.Name}' must declare at least one trigger.");
            }

            foreach (var trigger in reaction.Triggers)
            {
                ValidateReactionTrigger(reaction, trigger);
            }
        }

        void ValidateReactionTrigger(SemanticReaction reaction, SemanticReactionTrigger trigger)
        {
            RejectNull(trigger, "reaction trigger");
            ValidateEnum(trigger.Kind, SemanticReactionTriggerKind.Unknown, "reaction trigger kind");
            var occurrence = OccurrenceValues(reaction, trigger);
            if (trigger.Where is not null) ValidateCondition(trigger.Where, occurrence.Values);
            RequireObjects(trigger.Produces, nameof(trigger.Produces), "produced event");
            RequireObjects(trigger.Invokes, nameof(trigger.Invokes), "invocation");
            if (trigger.RequirementId is { } requirement && string.IsNullOrWhiteSpace(requirement))
            {
                throw new InvalidSemanticContract($"Reaction '{reaction.Name}' has an empty implementation requirement.");
            }

            _occurrenceRoots = true;
            try
            {
                foreach (var produced in trigger.Produces)
                {
                    ValidateReactionProduces(reaction, trigger, produced, occurrence.Root, occurrence.Values);
                }

                foreach (var invocation in trigger.Invokes)
                {
                    ValidateReactionInvocation(reaction, trigger, invocation, occurrence);
                }
            }
            finally
            {
                _occurrenceRoots = false;
            }
        }

        void ValidateReactionInvocation(SemanticReaction reaction, SemanticReactionTrigger trigger, SemanticInvocation invocation, ReactionOccurrence occurrence)
        {
            var (root, values) = occurrence;
            if (invocation.Ability is not null)
            {
                ValidateAbilityInvocation(reaction, trigger, invocation, root, values);
                return;
            }

            if (!_commands.TryGetValue(invocation.Command, out var command))
            {
                throw new InvalidSemanticContract($"Reaction '{reaction.Name}' invokes an unresolved command.");
            }

            ValidateInvocationRefusals(reaction, trigger, invocation, command, root, values);
            var inputs = command.Properties.Where(property => !property.IsGenerated).ToArray();
            ValidateMappings(invocation.Mappings, Properties([.. inputs]), root, values, SemanticEventRouting.RoutedInputs(command));
            var mapped = invocation.Mappings.Select(_ => _.TargetProperty).ToHashSet();
            if (inputs.Any(property => !property.Type.IsOptional && !mapped.Contains(property.Id)))
            {
                throw new InvalidSemanticContract($"Reaction '{reaction.Name}' must give the command it invokes every required value.");
            }
        }

        ReactionOccurrence OccurrenceValues(SemanticReaction reaction, SemanticReactionTrigger trigger)
        {
            if (trigger.Kind is not (SemanticReactionTriggerKind.Interval or SemanticReactionTriggerKind.Schedule) && HasClockFields(trigger))
            {
                throw new InvalidSemanticContract($"Reaction '{reaction.Name}' states a schedule on a trigger that is not the clock.");
            }

            return trigger.Kind switch
            {
                SemanticReactionTriggerKind.Event when _events.TryGetValue(trigger.Source, out var eventContract) =>
                    new(SemanticExpressionRootKind.Event, Properties(eventContract.Properties)),
                SemanticReactionTriggerKind.ApplicationTrigger when _triggers.TryGetValue(trigger.Source, out var applicationTrigger) =>
                    new(SemanticExpressionRootKind.Trigger, Properties(applicationTrigger.Properties)),
                _ when IsBuiltInTrigger(trigger) => new(SemanticExpressionRootKind.Trigger, []),
                _ => throw new InvalidSemanticContract($"Reaction '{reaction.Name}' has an unresolved or malformed trigger.")
            };
        }

        void ValidateReactionProduces(
            SemanticReaction reaction,
            SemanticReactionTrigger trigger,
            SemanticProducedEvent produced,
            SemanticExpressionRootKind root,
            Dictionary<SemanticId, SemanticProperty> values)
        {
            if (!_events.TryGetValue(produced.EventContract, out var eventContract))
            {
                throw new InvalidSemanticContract($"Reaction '{reaction.Name}' produces an unresolved event contract.");
            }

            ValidateTags(produced.Tags);
            if (produced.Condition is not null || produced.When is not null)
            {
                throw new InvalidSemanticContract($"Reaction '{reaction.Name}' conditions its occurrences with 'where', not per produced event.");
            }

            ValidateReactionDestination(reaction, trigger, produced, new(root, values));
            ValidateMappings(produced.Mappings, Properties(eventContract.Properties), root, values);
            RequireEventMappings(eventContract, produced.Mappings.Select(_ => _.TargetProperty).ToHashSet());
        }

        void ValidateReactionDestination(SemanticReaction reaction, SemanticReactionTrigger trigger, SemanticProducedEvent produced, ReactionOccurrence occurrence)
        {
            if (produced.Destination is null)
            {
                if (trigger.Kind != SemanticReactionTriggerKind.Event || produced.DestinationType is not null)
                {
                    throw new InvalidSemanticContract($"Reaction '{reaction.Name}' must say with 'for' which event source it appends to, unless an event sets it off.");
                }

                return;
            }

            if (produced.DestinationType is not { IsCollection: false, IsOptional: false } destinationType)
            {
                throw new InvalidSemanticContract($"Reaction '{reaction.Name}' appends to an event source without a required scalar type.");
            }

            ValidateTypeReference(destinationType);
            ValidateComplianceIdentity(destinationType);
            if (produced.Destination is SemanticValueExpression { Kind: SemanticExpressionKind.Value } literal)
            {
                ValidateValue(literal.Value, destinationType, "reaction event source");
                return;
            }

            if (!IsOccurrenceDestination(produced.Destination, destinationType, occurrence))
            {
                throw new InvalidSemanticContract($"Reaction '{reaction.Name}' appends to an event source that is not a required scalar value of its occurrence.");
            }
        }

        bool IsOccurrenceDestination(SemanticExpression destination, SemanticTypeReference destinationType, ReactionOccurrence occurrence) =>
            destination is SemanticResolvedExpression && ResolveExpression(destination, occurrence.Root, occurrence.Values) is { } sourceType &&
            SameValueType(sourceType, destinationType) && IsRequiredScalar(sourceType);

        void ValidateCapture(SemanticCapture capture)
        {
            RequireName(capture.Key, $"key of capture '{capture.Name}'");
            ValidateCaptureLevel(capture.Name, capture.Map, capture.Appends);
            RequireObjects(capture.Children, nameof(capture.Children), "capture children");
            RequireObjects(capture.Nested, nameof(capture.Nested), "capture nested record");
            foreach (var children in capture.Children)
            {
                RequireName(children.Field, "capture children field");
                RequireName(children.IdentifiedBy, "capture children identity");
                ValidateCaptureLevel(capture.Name, children.Map, children.Appends);
            }

            foreach (var nested in capture.Nested)
            {
                RequireName(nested.Field, "capture nested field");
                ValidateCaptureLevel(capture.Name, nested.Map, nested.Appends);
            }

            RejectDuplicateNames(capture.Children.Select(_ => _.Field).Concat(capture.Nested.Select(_ => _.Field)), $"child or nested field of capture '{capture.Name}'");
        }

        void ValidateCaptureLevel(string capture, ImmutableArray<SemanticCaptureMap> map, ImmutableArray<SemanticCaptureAppend> appends)
        {
            RequireObjects(map, nameof(map), "capture map operation");
            RequireObjects(appends, nameof(appends), "capture append");
            foreach (var operation in map)
            {
                ValidateCaptureMap(capture, operation);
            }

            foreach (var append in appends)
            {
                ValidateCaptureAppend(capture, append);
            }
        }

        void ValidateCaptureMap(string capture, SemanticCaptureMap operation)
        {
            ValidateEnum(operation.Kind, SemanticCaptureMapKind.Unknown, "capture map kind");
            RequireObjects(operation.Targets, nameof(operation.Targets), "capture map target");
            RequireObjects(operation.Template, nameof(operation.Template), "capture template part");
            RequireObjects(operation.Translations, nameof(operation.Translations), "capture translation");
            foreach (var target in operation.Targets) RequireName(target, "capture map target");
            RejectDuplicateNames(operation.Translations.Select(_ => _.From), $"translation in capture '{capture}'");
            if (!HasCaptureMapShape(operation))
            {
                throw new InvalidSemanticContract($"Capture '{capture}' has a malformed {operation.Kind} map operation.");
            }
        }

        void ValidateCaptureAppend(string capture, SemanticCaptureAppend append)
        {
            if (!_events.TryGetValue(append.EventContract, out var eventContract))
            {
                throw new InvalidSemanticContract($"Capture '{capture}' appends an unresolved event contract.");
            }

            ValidateTypeReference(append.EventSourceType);
            ValidateComplianceIdentity(append.EventSourceType);
            if (!IsRequiredScalar(append.EventSourceType))
            {
                throw new InvalidSemanticContract($"Capture '{capture}' appends to an event source without a required scalar type.");
            }

            ValidateTags(append.Tags);
            if (append.When is { } when) ValidateCaptureCondition(capture, when);
            ValidateCaptureMappings(capture, append, eventContract);
        }

        void ValidateCaptureCondition(string capture, SemanticCaptureCondition when)
        {
            ValidateEnum(when.Kind, SemanticCaptureConditionKind.Unknown, "capture condition kind");
            RequireObjects(when.Fields, nameof(when.Fields), "capture condition field");
            var valid = when switch
            {
                { Kind: SemanticCaptureConditionKind.AnyChanged or SemanticCaptureConditionKind.AllChanged, Fields.IsEmpty: false, From: null, To: null, Expression: null } => true,
                { Kind: SemanticCaptureConditionKind.Transition, Fields.Length: 1, From: not null, To: not null, Expression: null } => true,
                { Kind: SemanticCaptureConditionKind.Added or SemanticCaptureConditionKind.Removed, Fields.IsEmpty: true, From: null, To: null, Expression: null } => true,
                { Kind: SemanticCaptureConditionKind.Expression, Fields.IsEmpty: true, From: null, To: null } =>
                    SemanticCaptureExpression.TryParse(when.Expression, out _),
                _ => false
            };
            if (!valid)
            {
                throw new InvalidSemanticContract($"Capture '{capture}' has a malformed {when.Kind} condition.");
            }
        }

        void ValidateCaptureMappings(string capture, SemanticCaptureAppend append, SemanticEventContract eventContract)
        {
            RequireObjects(append.Mappings, nameof(append.Mappings), "capture mapping");
            var targets = Properties(eventContract.Properties);
            var mapped = new HashSet<SemanticId>();
            foreach (var mapping in append.Mappings)
            {
                if (!mapped.Add(mapping.TargetProperty) || !targets.TryGetValue(mapping.TargetProperty, out var target))
                {
                    throw new InvalidSemanticContract($"Capture '{capture}' maps an unresolved or duplicated event property.");
                }

                ValidateCaptureMapping(capture, mapping, target);
            }

            RequireEventMappings(eventContract, mapped);
        }

        void ValidateCaptureMapping(string capture, SemanticCaptureMapping mapping, SemanticProperty target)
        {
            if (mapping.Value is SemanticEventContextExpression contextValue) ValidateTypeReference(contextValue.Type);
            switch (mapping.Field, mapping.Value)
            {
                case ({ Length: > 0 }, null):
                    return;
                case (null, SemanticValueExpression { Kind: SemanticExpressionKind.Value } literal):
                    ValidateValue(literal.Value, target.Type, "capture mapping");
                    return;
                case (null, SemanticEventContextExpression { Kind: SemanticExpressionKind.EventContext, Value: SemanticEventContextValueKind.Occurred } context)
                    when SameType(context.Type, target.Type) && UnderlyingPrimitive(target.Type) == SemanticPrimitiveType.DateTime:
                    return;
                default:
                    throw new InvalidSemanticContract($"Capture '{capture}' sets an event property from neither a field, a value nor the occurrence time.");
            }
        }

        readonly record struct ReactionOccurrence(SemanticExpressionRootKind Root, Dictionary<SemanticId, SemanticProperty> Values);
    }
}
