// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    private sealed partial class ValidationContext
    {
        void ValidateAutomationSpecification(SemanticSpecification specification)
        {
            var actions = new object?[] { specification.When, specification.WhenAppended, specification.WhenClock, specification.WhenTrigger, specification.WhenCapture, specification.WhenRedelivered }
                .Count(action => action is not null);
            if (actions > 1)
            {
                throw new InvalidSemanticContract($"Specification '{specification.Name}' states more than one action.");
            }

            ValidateSpecificationClocks(specification);
            if (specification.WhenTrigger is { } fired) ValidateSpecificationTrigger(specification.Name, fired);
            ValidatePinnedGeneratedValues(specification);
            ValidateSpecificationInvocations(specification);
            ValidateSpecificationCaptureRecords(specification);
        }

        static void ValidateSpecificationClocks(SemanticSpecification specification)
        {
            if (!IsOptionalRoundTripInstant(specification.GivenClock) || !IsOptionalRoundTripInstant(specification.WhenClock))
            {
                throw new InvalidSemanticContract($"Specification '{specification.Name}' states a clock that is not a round-trip UTC instant.");
            }

            if (specification.WhenClock is null) return;
            if (specification.GivenClock is null || string.CompareOrdinal(specification.WhenClock, specification.GivenClock) <= 0)
            {
                throw new InvalidSemanticContract($"Specification '{specification.Name}' advances the clock without a given clock it moves forward from.");
            }
        }

        static bool IsOptionalRoundTripInstant(string? clock) => clock is null || IsRoundTripInstant(clock);

        void ValidateSpecificationTrigger(string specification, SemanticSpecificationTrigger fired)
        {
            RequireObjects(fired.Values, nameof(fired.Values), "trigger value");
            if (fired.Kind == SemanticReactionTriggerKind.ApplicationTrigger && _triggers.TryGetValue(fired.Trigger, out var trigger))
            {
                ValidatePropertyValues(fired.Values, trigger.Properties, true);
                return;
            }

            if (fired is not { Kind: SemanticReactionTriggerKind.Startup or SemanticReactionTriggerKind.Shutdown, Trigger.IsSet: false, Values.IsEmpty: true })
            {
                throw new InvalidSemanticContract($"Specification '{specification}' fires an unresolved trigger or gives a built-in trigger values.");
            }
        }

        void ValidatePinnedGeneratedValues(SemanticSpecification specification)
        {
            RequireObjects(specification.GivenGenerated, nameof(specification.GivenGenerated), "pinned generated value");
            if (!specification.GivenGenerated.IsDefaultOrEmpty && !_semanticVersion.IsAtLeast(SemanticVersion.V30))
            {
                throw new InvalidSemanticContract($"Specification '{specification.Name}' pins generated values, which requires ESM v30.");
            }

            foreach (var pinned in specification.GivenGenerated)
            {
                if (FindPinnedProperty(pinned) is not { IsGenerated: true } generated)
                {
                    throw new InvalidSemanticContract($"Specification '{specification.Name}' pins a value for something that is not a generated command property.");
                }

                ValidateValue(pinned.Value, generated.Type, "pinned generated value");
            }
        }

        SemanticProperty? FindPinnedProperty(SemanticSpecificationGeneratedValue pinned) =>
            _commands.TryGetValue(pinned.Command, out var command)
                ? command.Properties.SingleOrDefault(property => property.Id == pinned.Property)
                : null;

        void ValidateSpecificationInvocations(SemanticSpecification specification)
        {
            RequireObjects(specification.ThenInvocations, nameof(specification.ThenInvocations), "specification invocation");
            if (!specification.ThenInvocations.IsDefaultOrEmpty && !_semanticVersion.IsAtLeast(SemanticVersion.V34))
            {
                throw new InvalidSemanticContract($"Specification '{specification.Name}' states invocations, which requires ESM v34.");
            }

            ValidateAbilityAnswers(specification);
            foreach (var invocation in specification.ThenInvocations)
            {
                ValidateSpecificationInvocation(specification, invocation);
            }
        }

        void ValidateSpecificationInvocation(SemanticSpecification specification, SemanticSpecificationInvocation invocation)
        {
            if (invocation.Ability is not null)
            {
                ValidateAbilityInvocationStep(specification, invocation);
                return;
            }

            if (!_commands.TryGetValue(invocation.Command, out var invoked))
            {
                throw new InvalidSemanticContract($"Specification '{specification.Name}' states an invocation of an unresolved command.");
            }

            ValidatePropertyValues(invocation.Values, [.. invoked.Properties.Where(property => !property.IsGenerated)], false);
        }

        void ValidateSpecificationCaptureRecords(SemanticSpecification specification)
        {
            RequireObjects(specification.GivenCaptures, nameof(specification.GivenCaptures), "given capture record");
            var seen = new HashSet<(SemanticId, SemanticValue)>();
            foreach (var record in specification.GivenCaptures)
            {
                var (capture, key) = ValidatePresentedRecord(specification.Name, record);
                if (!seen.Add((record.Capture, key)))
                {
                    throw new InvalidSemanticContract($"Specification '{specification.Name}' gives capture '{capture.Name}' two records for one key.");
                }
            }

            if (specification.WhenCapture is { } presented) ValidatePresentedRecord(specification.Name, presented);
        }

        (SemanticCapture Capture, SemanticValue Key) ValidatePresentedRecord(string specification, SemanticSpecificationCapture record)
        {
            if (!_captures.TryGetValue(record.Capture, out var capture))
            {
                throw new InvalidSemanticContract($"Specification '{specification}' presents a record to an unresolved capture.");
            }

            ValidateCaptureRecord(record.Record, 0);
            var key = record.Record.Fields.SingleOrDefault(field => field.Name == capture.Key);
            if (key is not { Kind: SemanticCaptureFieldKind.Value, Value: SemanticTextValue or SemanticNumberValue })
            {
                throw new InvalidSemanticContract($"A record presented to capture '{capture.Name}' must carry its key '{capture.Key}' as text or a number.");
            }

            return (capture, key.Value);
        }

        void ValidateCaptureRecord(SemanticCaptureRecord record, int depth)
        {
            RejectNull(record, "capture record");
            if (depth > 16)
            {
                throw new InvalidSemanticContract("A capture record nests deeper than the portable limit of 16.");
            }

            RequireObjects(record.Fields, nameof(record.Fields), "capture record field");
            RejectDuplicateNames(record.Fields.Select(_ => _.Name), "capture record field");
            foreach (var field in record.Fields)
            {
                ValidateCaptureRecordField(field, depth + 1);
            }
        }

        void ValidateCaptureRecordField(SemanticCaptureField field, int childDepth)
        {
            RequireObjects(field.Records, nameof(field.Records), "capture child record");
            if (field.Value is not null) ValidateValueVariant(field.Value);
            if (!HasCaptureFieldShape(field))
            {
                throw new InvalidSemanticContract($"Capture record field '{field.Name}' is malformed.");
            }

            if (field.Record is not null) ValidateCaptureRecord(field.Record, childDepth);
            foreach (var child in field.Records) ValidateCaptureRecord(child, childDepth);
        }

        static bool HasCaptureFieldShape(SemanticCaptureField field) => field switch
        {
            { Kind: SemanticCaptureFieldKind.Value, Record: null, Records.IsEmpty: true } =>
                field.Value is SemanticNullValue or SemanticTextValue or SemanticNumberValue or SemanticBooleanValue,
            { Kind: SemanticCaptureFieldKind.Record, Value: null, Record: not null, Records.IsEmpty: true } => true,
            { Kind: SemanticCaptureFieldKind.Records, Value: null, Record: null } => true,
            _ => false
        };
    }
}
