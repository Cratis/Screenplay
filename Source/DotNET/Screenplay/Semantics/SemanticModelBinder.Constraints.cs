// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        // The name is the constraint's identity in the event store, so it is claimed across every slice.
        readonly HashSet<string> _constraintNames = new(StringComparer.Ordinal);

        static SemanticIntervalLength? BindBuffer(IntervalBuffer? buffer) =>
            buffer is null ? null : new(buffer.Amount, null, ConstraintClockUnit(buffer.Unit));

        static SemanticClockUnit ConstraintClockUnit(string unit) => unit switch
        {
            "day" or "days" => SemanticClockUnit.Day,
            "hour" or "hours" => SemanticClockUnit.Hour,
            "minute" or "minutes" => SemanticClockUnit.Minute,
            _ => (SemanticClockUnit)(-1)
        };

        ImmutableArray<SemanticConstraint> BindConstraints(SemanticAddress owner, SliceSyntax slice) =>
            [.. slice.Constraints.Select(constraint => BindConstraint(owner, constraint)).Where(_ => _ is not null).Select(_ => _!)];

        SemanticConstraint? BindConstraint(SemanticAddress owner, ConstraintSyntax constraint)
        {
            if (constraint.Description is not null) Information(DiagnosticCodes.ReportOnlySemanticSyntax, $"Constraint '{constraint.Name}' description is authoring metadata.", constraint.Location);
            ValidateStringKey(constraint.Message, constraint.Location);
            if (constraint is FileConstraintSyntax attachment)
            {
                RequireImplementation(SemanticImplementationRole.ConstraintPredicate, owner, attachment.File, null, attachment.Name);
            }

            if (!_constraintNames.Add(constraint.Name))
            {
                Error(
                    DiagnosticCodes.DuplicateConstraintName,
                    $"Constraint '{constraint.Name}' is declared more than once. A constraint's name is its identity in the event store, so it must be unique across the application.",
                    constraint.Location);
                return null;
            }

            if (constraint is FileConstraintSyntax file)
            {
                Error(
                    DiagnosticCodes.UnsupportedSemanticSyntax,
                    $"Constraint '{file.Name}' file implementation is not admitted by the executable model: Chronicle file constraints can only declare uniqueness. Declare it with 'unique ...' for portability; put other rules in command validation or a 'require' condition.",
                    file.Location);
                return null;
            }

            var kind = constraint switch
            {
                IntervalConstraintSyntax => SemanticConstraintKind.NonOverlappingInterval,
                UniquePropertyConstraintSyntax => SemanticConstraintKind.UniquePropertyValue,
                _ => SemanticConstraintKind.UniqueEventOccurrence
            };
            var buffer = constraint.BufferBefore is not null || constraint.BufferAfter is not null
                ? new SemanticConstraintBuffer(BindBuffer(constraint.BufferBefore), BindBuffer(constraint.BufferAfter))
                : null;
            if (constraint.IgnoreCasing && kind is SemanticConstraintKind.UniqueEventOccurrence)
            {
                Error(
                    DiagnosticCodes.InvalidConstraintCasing,
                    $"Constraint '{constraint.Name}' can ignore casing only for unique properties, not unique events.",
                    constraint.Location);
                return null;
            }

            var targets = new List<SemanticConstraintTarget>();
            foreach (var rule in new[] { constraint }.Concat(constraint.AdditionalRules))
            {
                var target = BindConstraintTarget(rule, buffer);
                if (target is null)
                {
                    return null;
                }

                targets.Add(target);
            }

            if (constraint is IntervalConstraintSyntax interval && !ValidateIntervalTargets(interval, targets)) return null;

            var releasedBy = new List<SemanticId>();
            foreach (var name in constraint.ReleasedBy)
            {
                if (ConstrainedEvent(constraint.Name, name, constraint.Location) is not { } @event)
                {
                    return null;
                }

                releasedBy.Add(@event.Contract.Id);
            }

            return new(
                constraint.Name,
                kind,
                SemanticConstraintScope.EventSequence,
                [.. targets],
                [.. releasedBy],
                constraint.IgnoreCasing,
                constraint.Message)
            { Buffer = buffer };
        }

        SemanticConstraintTarget? BindConstraintTarget(ConstraintSyntax constraint, SemanticConstraintBuffer? buffer)
        {
            var eventName = constraint switch
            {
                IntervalConstraintSyntax overlap => overlap.Event,
                UniquePropertyConstraintSyntax property => property.Event,
                UniqueEventConstraintSyntax occurrence => occurrence.Event,
                _ => null
            };
            if (eventName is null)
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Constraint '{constraint.Name}' is not admitted by ESM v1.", constraint.Location);
                return null;
            }

            if (ConstrainedEvent(constraint.Name, eventName, constraint.Location) is not { } @event)
            {
                return null;
            }

            if (constraint is IntervalConstraintSyntax interval) return BindIntervalTarget(interval, @event, buffer);

            if (constraint is not UniquePropertyConstraintSyntax unique)
            {
                return new(@event.Contract.Id, []);
            }

            var properties = new List<SemanticId>();
            foreach (var name in new[] { unique.Property }.Concat(unique.AdditionalProperties))
            {
                if (name.Contains('.', StringComparison.Ordinal))
                {
                    Error(
                        DiagnosticCodes.UnsupportedSemanticSyntax,
                        $"Constraint '{constraint.Name}' property path '{name}' is not admitted by ESM v1; a unique constraint names a property the event declares directly.",
                        constraint.Location);
                    return null;
                }

                if (!@event.Properties.TryGetValue(name, out var property))
                {
                    var historical = @event.Contract.PriorRevisions.LastOrDefault(revision =>
                        revision.Properties.Any(prior => prior.Name == name));
                    if (historical is not null)
                    {
                        Error(
                            DiagnosticCodes.InvalidSemanticBinding,
                            $"Constraint '{constraint.Name}' references property '{name}' of event '{eventName}' revision {historical.Revision.Value}; current revision {@event.Contract.Revision.Value} does not declare it.",
                            constraint.Location);
                        return null;
                    }

                    Error(
                        DiagnosticCodes.UnknownConstraintProperty,
                        $"Constraint '{constraint.Name}' names property '{name}', which event '{eventName}' does not declare.",
                        constraint.Location);
                    return null;
                }

                properties.Add(property.Id);
            }

            return new(@event.Contract.Id, [.. properties]);
        }

        SemanticConstraintTarget? BindIntervalTarget(IntervalConstraintSyntax rule, BoundEvent @event, SemanticConstraintBuffer? buffer)
        {
            foreach (var name in rule.Properties.Where(name => !@event.Properties.ContainsKey(name)))
            {
                Error(DiagnosticCodes.UnknownConstraintProperty, $"Constraint '{rule.Name}' names property '{name}', which event '{rule.Event}' does not declare.", rule.Location);
                return null;
            }

            SemanticId? Identity(string? name) => name is null ? null : @event.Properties[name].Id;
            var start = @event.Properties[rule.Start].Id;
            var length = rule.LengthUnit is null ? null : new SemanticIntervalLength(rule.LengthAmount, Identity(rule.LengthProperty), ConstraintClockUnit(rule.LengthUnit));
            var target = new SemanticConstraintTarget(@event.Contract.Id, [.. rule.Scope.Select(name => @event.Properties[name].Id)])
            {
                Interval = new(start, Identity(rule.End), length)
            };
            var problem = SemanticIntervalContract.Problem(target, buffer, @event.Properties.Values.ToDictionary(property => property.Id), IntervalPrimitive);
            if (problem is null) return target;
            Error(DiagnosticCodes.InvalidIntervalConstraintType, $"Constraint '{rule.Name}' on event '{rule.Event}' {problem}.", rule.Location);
            return null;
        }

        bool ValidateIntervalTargets(IntervalConstraintSyntax constraint, List<SemanticConstraintTarget> targets)
        {
            SemanticPrimitiveType[] Shape(SemanticConstraintTarget target) => SemanticIntervalContract.Shape(
                target,
                _events.Values.First(@event => @event.Contract.Id == target.EventContract).Properties.Values.ToDictionary(property => property.Id),
                IntervalPrimitive);
            if (targets.Skip(1).Any(target => !Shape(target).SequenceEqual(Shape(targets[0]))))
            {
                Error(DiagnosticCodes.InvalidIntervalConstraintType, $"Constraint '{constraint.Name}' rules must agree on the interval primitive and the scope's arity and primitive types.", constraint.Location);
                return false;
            }

            var sourcePositions = ScopePositionsForEventSource(constraint);
            foreach (var rule in constraint.AdditionalRules.OfType<IntervalConstraintSyntax>())
            {
                sourcePositions = sourcePositions.Intersect(ScopePositionsForEventSource(rule));
            }
            if (sourcePositions.Any())
                Warning(DiagnosticCodes.IntervalScopeIsEventSource, $"Constraint '{constraint.Name}' cannot reject another booking: each booking must be its own event source; key the scope with `per resourceId`.", constraint.Location);
            return true;
        }

        IEnumerable<int> ScopePositionsForEventSource(IntervalConstraintSyntax rule)
        {
            var producers = AllSlices().SelectMany(entry => entry.Slice.Commands)
                .SelectMany(command => command.Produces.Where(production => production.Event == rule.Event).Select(production => (command, production)))
                .ToArray();
            if (producers.Length == 0) return [];
            return rule.Scope.Select((property, index) => (property, index)).Where(scope => producers.All(entry =>
                (entry.production.For ?? (entry.command.Properties.FirstOrDefault(property => property.IsIdentifier) is { } identifier
                    ? new PathExpressionSyntax(identifier.Name, identifier.Location)
                    : null)) is PathExpressionSyntax source &&
                entry.production.Mappings.Any(mapping => mapping.Property == scope.property && mapping.Source is PathExpressionSyntax path && path.Path == source.Path)))
                .Select(scope => scope.index);
        }

        SemanticPrimitiveType IntervalPrimitive(SemanticTypeReference type) => type.Kind switch
        {
            SemanticTypeReferenceKind.Primitive => type.Primitive,
            SemanticTypeReferenceKind.Concept => ConceptShape(type.Target).Primitive,
            _ => SemanticPrimitiveType.Unknown
        };

        BoundEvent? ConstrainedEvent(string constraint, string name, SourceLocation location)
        {
            if (_events.TryGetValue(name, out var @event))
            {
                return @event;
            }

            Error(
                DiagnosticCodes.UnknownConstraintEvent,
                $"Constraint '{constraint}' names event '{name}', which the application does not declare.",
                location);
            return null;
        }
    }
}
