// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        SemanticCommand BindCommand(
            SemanticAddress slice,
            CommandSyntax command,
            Dictionary<string, BoundEvent> events,
            DeclarationScope scope)
        {
            if (command.Documentation is not null)
            {
                Information(DiagnosticCodes.ReportOnlySemanticSyntax, $"Command '{command.Name}' documentation is authoring metadata.", command.Location);
            }

            if (command.Description is not null)
            {
                Information(DiagnosticCodes.ReportOnlySemanticSyntax, $"Command '{command.Name}' description is authoring metadata.", command.Location);
            }

            foreach (var reads in syntax.CommandReadMode is null ? command.Reads ?? [] : [])
            {
                Error(
                    DiagnosticCodes.PreservedLegacySemanticSyntax,
                    $"Command '{command.Name}' reads '{reads.ReadModel}' with legacy semantics that cannot imply decision consistency.",
                    reads.Location);
            }

            if (command.Concurrency is not null && (syntax.CommandReadMode is null || !(command.Reads?.Any() ?? false)))
            {
                Error(
                    DiagnosticCodes.PreservedLegacySemanticSyntax,
                    $"Command '{command.Name}' concurrency metadata cannot bind: no executable model version includes it. Without the block, Chronicle's default concurrency check applies on append. To protect a decision, use protected command reads or a constraint.",
                    command.Concurrency.Location);
            }

            var address = SemanticAddress.ForCommand(slice, command.Name);
            var handler = BindCommandHandler(address, command, scope);
            var id = Resolve(address, command.Location);
            var properties = command.Properties.Select(property => BindProperty(address, property, property.IsIdentifier, commandProperty: true) with { IsGenerated = property.IsGenerated }).ToImmutableArray();
            var propertiesByName = properties.ToDictionary(_ => _.Name, StringComparer.Ordinal);
            handler = BindPossibleEventsContract(handler, command, propertiesByName, events);
            var boundReads = BindDecisionReads(command, propertiesByName, scope);
            if (properties.Any(property => property.IsGenerated) || command.Response is not null) UsesV7 = true;
            if (properties.Any(property => property.IsGenerated)) ValidateGeneratedProperties(command, propertiesByName);
            var validations = BindValidations(address, command, propertiesByName, out var codeValidations);
            var requirements = command.Validations.OfType<DeclarativeValidateSyntax>()
                .SelectMany(_ => _.Requirements ?? [])
                .Select(requirement => (requirement, condition: BindPreGenerationCondition(command, requirement.Condition, propertiesByName), validMessage: ValidateStringKey(requirement.Message, requirement.Location)))
                .Where(_ => _.condition is not null)
                .Select(_ => new SemanticRequirement(_.condition!, _.requirement.Message) { Severity = Severity(_.requirement.Severity) })
                .ToImmutableArray();

            // Binding a parsed tree directly must not silently promote an inline default onto a plain sibling.
            if (command.Produces.Any(value => value.InlineEvent is not null && value.For is null))
            {
                foreach (var plain in command.Produces.Where(value => value.InlineEvent is null && value.For is null))
                {
                    Error(DiagnosticCodes.ExplicitProducesTargetsRequired, $"Production '{plain.Event}' in command '{command.Name}' must state 'for' explicitly - every production must state 'for' when destinations differ", plain.Location);
                }
            }

            // Resolve the identifier once, and only when an inline omission needs it.
            var identifier = command.Produces.Any(value => value.InlineEvent is not null && value.For is null)
                ? command.Properties.SingleOrDefault(property => property.IsIdentifier)
                : null;
            var productions = command.Produces.Select(value => value.InlineEvent is not null && value.For is null
                ? value with
                {
                    For = identifier is not null
                    ? new PathExpressionSyntax(identifier.Name, value.Location)
                    : null
                }
                : value).ToArray();
            foreach (var production in productions.Where(value => value.InlineEvent is not null && value.For is null))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Inline event '{production.Event}' requires a command identifier or an explicit 'for'", production.Location);
            }

            var produced = productions
                .Select(value => BindProducedEvent(command, value, propertiesByName, events))
                .Where(_ => _ is not null)
                .Select(_ => _!)
                .ToImmutableArray();
            var typedDestination = productions.Any(value => value.For is PathExpressionSyntax source &&
                events.TryGetValue(value.Event, out var @event) && !@event.Properties.ContainsKey(source.Path));
            if (typedDestination) UsesV2 = true;
            var routedDestinations = produced.Where(value => value.Route is null).Select(value => value.Destination).OfType<SemanticResolvedExpression>().ToArray();

            // With several event sources the command's own identifier stays the default destination.
            var routed = routedDestinations.FirstOrDefault(value => properties.Any(property => property.Id == value.Target && property.IsIdentifier)) ?? routedDestinations.FirstOrDefault();
            var allocatedProduction = properties.Any(property => property.IsGenerated && property.IsIdentifier) && produced.Any(value => value.Destination is null);
            var defaultDestination = !allocatedProduction && routed is not null && (typedDestination || UsesV2 || UsesV7)
                ? properties.FirstOrDefault(property => property.IsGenerated && property.IsIdentifier) ??
                    properties.Single(property => property.Id == routed.Target)
                : null;
            return new(id, command.Name, properties, validations, produced)
            {
                Handler = handler,
                Reads = boundReads,
                Response = BindResponse(command, propertiesByName),
                Route = BindCommandRoute(command, propertiesByName, CommandResults(handler, produced)),
                CodeValidations = codeValidations,
                Requirements = requirements,
                Calendar = BindCalendar(command.Calendar, $"command '{command.Name}'", DiagnosticCodes.InvalidCommandCalendar),
                Destination = defaultDestination is null ? null : new(defaultDestination.Type, SemanticExpression.Property(SemanticExpressionRootKind.Command, defaultDestination.Id))
            };
        }

        ImmutableArray<SemanticValidationRule> BindValidations(
            SemanticAddress address,
            CommandSyntax command,
            Dictionary<string, SemanticProperty> properties,
            out ImmutableArray<SemanticCodeValidation> codeValidations)
        {
            var validations = ImmutableArray.CreateBuilder<SemanticValidationRule>();
            var blocks = ImmutableArray.CreateBuilder<SemanticCodeValidation>();
            var codeValidationOrdinal = 0;
            foreach (var validation in command.Validations)
            {
                if (validation is not DeclarativeValidateSyntax declarative)
                {
                    if (IsImperativeValidation(validation))
                    {
                        var requirement = RequireValidationImplementation(SemanticImplementationRole.CommandValidation, address, validation, $"code validation {codeValidationOrdinal++}");
                        if (requirement is not null)
                        {
                            UsesV3 = true;
                            blocks.Add(new(requirement.RequirementId));
                        }
                    }

                    continue;
                }

                foreach (var rule in declarative.Rules)
                {
                    if (ImplementationInvariants.NamedRuleError(rule, true) is { } wrapperError)
                    {
                        Error(DiagnosticCodes.UnsupportedSemanticSyntax, wrapperError, rule.Location);
                        continue;
                    }

                    var requirement = rule.Rule == ValidationRuleKind.Rule
                        ? RequireImplementation(SemanticImplementationRole.RulePredicate, address, rule.File, rule.Code, $"{rule.Property}/{(rule.Value as PathExpressionSyntax)?.Path}")
                        : null;

                    if (properties.GetValueOrDefault(rule.Property.Split('.')[0]) is { IsGenerated: true } generated)
                    {
                        GeneratedReference(command.Name, generated.Name, "property validation rule", rule.Location);
                        continue;
                    }

                    if (rule.Property.Contains('.', StringComparison.Ordinal))
                    {
                        Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Validation rule on '{rule.Property}' is not admitted: ESM v1 validates command properties, not nested paths - declare the rule on the nested value's concept instead.", rule.Location);
                        continue;
                    }

                    if (!properties.TryGetValue(rule.Property, out var property))
                    {
                        Error(DiagnosticCodes.InvalidSemanticBinding, $"Validation rule property '{rule.Property}' is unresolved on command '{command.Name}'.", rule.Location);
                        continue;
                    }

                    var subject = CommandValidationSubject(rule.Property, property.Type, address);
                    if (rule.Rule is not (ValidationRuleKind.Rule or ValidationRuleKind.Matches) &&
                        rule.Value is PathExpressionSyntax path && !subject.Values.Contains(path.Path, StringComparer.Ordinal) &&
                        properties.GetValueOrDefault(path.Path.Split('.')[0]) is { IsGenerated: true } operand)
                    {
                        GeneratedReference(command.Name, operand.Name, "property validation rule", path.Location);
                        continue;
                    }

                    if (BindRule(rule, subject, properties, requirement?.RequirementId) is { } bound)
                    {
                        validations.Add(bound);
                    }
                }
            }

            codeValidations = blocks.ToImmutable();
            return validations.ToImmutable();
        }

        SemanticProducedEvent? BindProducedEvent(
            CommandSyntax command,
            ProducesSyntax produced,
            Dictionary<string, SemanticProperty> commandProperties,
            Dictionary<string, BoundEvent> events)
        {
            if (!events.TryGetValue(produced.Event, out var @event))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Produced event '{produced.Event}' is not declared in slice '{command.Name}'.", produced.Location);
                return null;
            }

            var when = produced.When is null ? null : BindCondition(produced.When, commandProperties, position: "produces when", allowPresence: true);
            var tags = BindTags(produced.Tags);

            if (produced.For is PathExpressionSyntax path && commandProperties.TryGetValue(path.Path, out var targetProperty))
            {
                // From ESM v30 a command appends to several event sources: 'for' may name any required scalar command property
                // (decision 0098), and the events of one accepted command are appended together.
                if (targetProperty.Type.IsCollection || targetProperty.Type.IsOptional)
                {
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"Produced event destination '{path.Path}' must be a required scalar command property.", produced.For.Location);
                }
            }

            var destination = produced.For is null
                ? null
                : BindPropertyExpression(produced.For, commandProperties, "produced event destination");
            var mappingSources = SemanticPresence.Narrow(commandProperties, when);
            var mappings = ImmutableArray.CreateBuilder<SemanticPropertyMapping>();
            foreach (var mapping in produced.Mappings)
            {
                if (!@event.Properties.TryGetValue(mapping.Property, out var target))
                {
                    if (@event.Contract.PriorRevisions.Any(revision => revision.Properties.Any(property => property.Name == mapping.Property)))
                    {
                        var revision = @event.Contract.PriorRevisions.Last(value => value.Properties.Any(property => property.Name == mapping.Property));
                        Error(
                            DiagnosticCodes.InvalidSemanticBinding,
                            $"Produced event mapping target '{mapping.Property}' is unresolved on current revision {@event.Contract.Revision.Value} of '{@event.Syntax.Name}' (last declared in revision {revision.Revision.Value}).",
                            mapping.Location);
                    }
                    else
                    {
                        Error(
                            DiagnosticCodes.InvalidSemanticBinding,
                            @event.Contract.PriorRevisions.IsEmpty
                                ? $"Produced event mapping target '{mapping.Property}' is unresolved on '{@event.Syntax.Name}'."
                                : $"Produced event mapping target '{mapping.Property}' is unresolved on current revision {@event.Contract.Revision.Value} of '{@event.Syntax.Name}'.",
                            mapping.Location);
                    }
                    continue;
                }

                if (!IsCompatibleMapping(mapping, mappingSources, target, $"event '{@event.Syntax.Name}'", admitsPresence: true))
                {
                    continue;
                }

                var source = mapping.Source switch
                {
                    ContextExpressionSyntax context => BindOccurrence(context, target.Type),
                    IdentityExpressionSyntax identity => BindProducedIdentity(identity, target.Type),
                    ClockOffsetExpressionSyntax or DateOfExpressionSyntax => BindClockMapping(mapping, commandProperties, target),
                    PathExpressionSyntax clockPath when IsBareClock(clockPath, commandProperties) => BindClockMapping(mapping, commandProperties, target),
                    _ => BindExpression(CanonicalTimeSource(mapping.Source, target.Type), commandProperties, SemanticExpressionRootKind.Command, "produced event mapping", allowReadPaths: true)
                };
                if (source is not null)
                {
                    mappings.Add(new(target.Id, source));
                }
            }

            var bound = new SemanticProducedEvent(@event.Contract.Id, null, destination, mappings.ToImmutable()) { When = when, Tags = tags };
            if (produced.Stream is { } route)
            {
                UsesV10 = true;
                bound = bound with { Route = BindRoute(command, route, commandProperties, [bound]) };
            }

            return bound;
        }

        SemanticExpression? BindProducedIdentity(IdentityExpressionSyntax identity, SemanticTypeReference target)
        {
            if (_boundIdentity?.Details.FirstOrDefault(detail => IsIdentityPath(detail, identity.Path)) is not { } detail)
                return BindOccurrence(identity, target);

            if (detail.Type.Kind == SemanticTypeReferenceKind.IdentityReadModel) return BindIdentityMember(identity, detail, target);

            if (detail.Type.IsCollection || detail.Type.Kind is not (SemanticTypeReferenceKind.Primitive or SemanticTypeReferenceKind.Concept))
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Identity detail '{detail.Name}' is not admitted in an event mapping unless its type is scalar (decision 0204).", identity.Location);
                return null;
            }

            if (!SemanticTypeCompatibility.IsCompatibleSource(detail.Type, target))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Identity detail '{detail.Name}' of type '{DescribeType(detail.Type)}' cannot map to event property type '{DescribeType(target)}'.", identity.Location);
                return null;
            }

            return new SemanticIdentityDetailExpression(detail.Name, detail.Type);
        }

        SemanticEventContextExpression? BindOccurrence(ContextExpressionSyntax context, SemanticTypeReference target) =>
            BindOccurrence(context.Path, $"$context.{context.Path}", context.Location, target);

        SemanticEventContextExpression? BindOccurrence(IdentityExpressionSyntax identity, SemanticTypeReference target) =>
            BindOccurrence($"identity.{identity.Path}", $"$identity.{identity.Path}", identity.Location, target);

        SemanticEventContextExpression? BindOccurrence(string path, string authored, SourceLocation location, SemanticTypeReference target)
        {
            // Decision: 0001. Chronicle EventContext carries Occurred and CausedBy, not command tenant or claims.
            var kind = path switch
            {
                "occurred" => SemanticEventContextValueKind.Occurred,
                "identity.id" or "causedBy.subject" => SemanticEventContextValueKind.CausedBySubject,
                "identity.name" or "causedBy.name" => SemanticEventContextValueKind.CausedByName,
                "identity.userName" or "causedBy.userName" => SemanticEventContextValueKind.CausedByUserName,
                _ => SemanticEventContextValueKind.Unknown
            };
            if (kind == SemanticEventContextValueKind.Unknown)
            {
                if (path.StartsWith("occurred ", StringComparison.Ordinal))
                {
                    AddError(Diagnostic.Error(
                        DiagnosticCodes.UnsupportedSemanticSyntax,
                        "Date arithmetic on $context.occurred is not supported; map 'occurredAt = $context.occurred' for a DateTime target, use 'dueDate = today + 14 days' for a clock-relative date, or take the value as a command property.",
                        location) with
                    { Guidance = new("occurredAt = $context.occurred", null) });
                }
                else
                {
                    Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"{authored} has no scalar counterpart on Chronicle EventContext (tenant is not namespace; causation, roles and claims are collections or unbounded).", location);
                }

                return null;
            }

            UsesV2 = true;
            return new SemanticEventContextExpression(kind, target);
        }
    }
}
