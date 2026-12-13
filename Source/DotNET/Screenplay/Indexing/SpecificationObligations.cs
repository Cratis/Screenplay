// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Syntax.Specifications;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Indexing;

internal static partial class SpecificationObligations
{
    internal static List<SpecificationObligation> Evaluate(AuthoringSnapshot snapshot, AuthoredDeclaration[]? selection = null, string? document = null)
    {
        var selected = selection ?? [.. snapshot.Index.Declarations];
        var index = snapshot.Index;
        var expanded = snapshot.Compilation.Value is { } application ? SpecificationExamples.Expand(application) : null;
        if (expanded?.Diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && diagnostic.Code != DiagnosticCodes.UnsynthesizablePersonaCaller) == true)
        {
            throw new InvalidWorkspaceAuthoring("SpecificationExampleExpansionFailed: obligations require unambiguous example expansion.");
        }

        var specifications = index.Declarations.Where(declaration => declaration.Syntax is SpecificationSyntax)
            .Select(declaration => (Declaration: declaration, Syntax: expanded?.Specifications.FirstOrDefault(value => value.Authored.Location == declaration.Location && value.Authored.Name == declaration.Name)?.Effective ?? (SpecificationSyntax)declaration.Syntax)).ToArray();
        return new Obligations(index, selected, document, specifications).Collect();
    }

    internal static bool Resolves(AuthoringIndex index, AuthoredDeclaration from, string name, string kind, AuthoredDeclaration target)
    {
        var candidates = index.Resolve(new(name, [kind], from.Scope, from.Location, "review", from.Owner));
        return candidates is [var candidate] && candidate.Address == target.Address && candidate.Kind == target.Kind;
    }

    sealed record ObligationRule(string Id, string Subject, string Description, string? Reason = null);

    sealed class Obligations(AuthoringIndex index, AuthoredDeclaration[] selected, string? document, (AuthoredDeclaration Declaration, SpecificationSyntax Syntax)[] specifications)
    {
        readonly List<SpecificationObligation> _items = [];

        internal List<SpecificationObligation> Collect()
        {
            foreach (var command in selected.Where(declaration => declaration.Syntax is CommandSyntax))
            {
                AddCommand(command);
            }

            foreach (var query in selected.Where(declaration => declaration.Syntax is QuerySyntax))
            {
                AddQuery(query);
            }

            foreach (var concept in index.Declarations.Where(declaration => declaration.Syntax is ConceptSyntax))
            {
                AddConcept(concept);
            }

            foreach (var model in selected.Where(declaration => declaration.Kind == "ReadModel"))
            {
                Add(model, model.Location, new("SPEC006", "view", "A specification asserting this read model"), (spec, value) => AssertsReadModel(model, spec, value));
            }

            foreach (var projection in selected.Where(declaration => declaration.Kind == "Projection"))
            {
                AddProjection(projection);
            }

            foreach (var reaction in selected.Where(declaration => declaration.Syntax is ReactionSyntax))
            {
                AddReaction(reaction);
            }

            foreach (var constraint in index.Declarations.Where(declaration => declaration.Syntax is ConstraintSyntax))
            {
                AddConstraint(constraint);
            }

            return _items;
        }

        static bool Error(SpecificationSyntax syntax, string? message) => syntax.ThenErrors.Any(error => message is not null && error.Name == message);

        static bool Asserted(SpecificationSyntax syntax) =>
            syntax.ThenEvents.Any() || syntax.ThenReturns is not null || AssertsReadOrQuery(syntax) || syntax.ThenNoEvents;

        static bool AssertsReadOrQuery(SpecificationSyntax syntax) =>
            (syntax.ThenReadModels?.Any() ?? false) || syntax.ThenAbsentReadModels.Any() || syntax.ThenQueries.Any() ||
            syntax.ThenResults.Any() || syntax.ThenNoResult is not null;

        static string? RejectionReason(string? message) => message is null
            ? "No explicit rejection message identifies this rule; a generic then error cannot attribute coverage."
            : null;

        static bool DrivesBuiltInReaction(ReactionSyntax reaction, SpecificationSyntax syntax) =>
            syntax.WhenTrigger is { } builtIn && IsBuiltInTrigger(builtIn.Trigger) &&
            reaction.Triggers.Any(trigger => trigger.Source is NamedTriggerSourceSyntax named && named.Name == builtIn.Trigger);

        static bool IsBuiltInTrigger(string name) => name == "Startup" || name == "Shutdown";

        static bool DrivesScheduledReaction(AuthoredDeclaration reaction, AuthoredDeclaration spec, SpecificationSyntax syntax) =>
            syntax.WhenClock is not null && spec.Scope.SequenceEqual(reaction.Scope, StringComparer.Ordinal) &&
            ((ReactionSyntax)reaction.Syntax).Triggers.Any(trigger => trigger.Source is IntervalTriggerSourceSyntax or ScheduleTriggerSourceSyntax);

        void Add(AuthoredDeclaration owner, SourceLocation location, ObligationRule rule, Func<AuthoredDeclaration, SpecificationSyntax, bool> matches)
        {
            if (document is not null && !owner.Locations.Any(value => value.Path == document))
            {
                return;
            }

            var reason = rule.Reason ?? index.Readiness.ExecutionReadiness(owner.Syntax, null);
            var metBy = specifications.Where(value => matches(value.Declaration, value.Syntax)).Select(value => value.Declaration.Owner).ToArray();
            _items.Add(new(rule.Id, owner.Owner, location, rule.Subject, rule.Description, reason, metBy));
        }

        void AddCommand(AuthoredDeclaration command)
        {
            var syntax = (CommandSyntax)command.Syntax;
            Add(
                command,
                syntax.Location,
                new("SPEC001", "success", "A successful command specification with an outcome assertion"),
                (spec, value) => Action(spec, value, command) && !value.ThenErrors.Any() && value.ThenDenied is null && Asserted(value));
            AddValidation(command, syntax.Validations, (spec, value) => Action(spec, value, command));
            if (syntax.Authorize is not null || command.Hierarchy.Any(owner => Authorized(index, owner)))
            {
                Add(
                    command,
                    syntax.Location,
                    new("SPEC004", "denial", "An authorization denial specification for this command"),
                    (spec, value) => Action(spec, value, command) && value.ThenDenied is not null);
            }
        }

        void AddQuery(AuthoredDeclaration query)
        {
            var syntax = (QuerySyntax)query.Syntax;
            if (syntax.Authorize is not null || query.Hierarchy.Any(owner => Authorized(index, owner)))
            {
                Add(
                    query,
                    syntax.Location,
                    new("SPEC004", "denial", "An authorization denial specification for this query"),
                    (spec, value) => DeniedQuery(value) is { } name && Resolves(index, spec, name, "Query", query));
            }
        }

        void AddConcept(AuthoredDeclaration concept)
        {
            var commands = index.Declarations.Where(declaration => declaration.Syntax is CommandSyntax command && command.Properties.Any(property => Resolves(index, declaration, property.Type.Name, "Concept", concept))).ToArray();
            if (commands.Any(selected.Contains) || selected.Contains(concept))
            {
                AddValidation(concept, ((ConceptSyntax)concept.Syntax).Validations ?? [], (spec, value) => commands.Any(command => Action(spec, value, command)));
            }
        }

        void AddValidation(AuthoredDeclaration owner, IEnumerable<ValidateSyntax> validations, Func<AuthoredDeclaration, SpecificationSyntax, bool> action)
        {
            var ordinal = 0;
            foreach (var validation in validations)
            {
                if (validation is not DeclarativeValidateSyntax declarative)
                {
                    Add(
                        owner,
                        validation.Location,
                        new("SPEC003", $"validation[{ordinal++}]", "A rejection specification for the opaque validation block", "Inline validation code is not inspected; individual rules cannot be derived."),
                        (spec, syntax) => action(spec, syntax) && syntax.ThenErrors.Any());
                    continue;
                }

                foreach (var requirement in declarative.Requirements ?? [])
                {
                    Add(
                        owner,
                        requirement.Location,
                        new("SPEC002", $"require[{ordinal++}]", "A rejection specification for this require rule", RejectionReason(requirement.Message)),
                        (spec, syntax) => action(spec, syntax) && Error(syntax, requirement.Message));
                }

                foreach (var rule in declarative.Rules)
                {
                    Add(
                        owner,
                        rule.Location,
                        new("SPEC003", $"{rule.Property}:{rule.Rule}[{ordinal++}]", "A rejection specification for this validation rule", RejectionReason(rule.Message)),
                        (spec, syntax) => action(spec, syntax) && Error(syntax, rule.Message));
                }
            }
        }

        void AddProjection(AuthoredDeclaration projection)
        {
            var models = index.Outgoing(projection.Owner).Where(reference => reference.Role == "builds" || reference.Role == "buildsVariant").SelectMany(index.Resolve).Where(declaration => declaration.Kind == "ReadModel").ToArray();
            foreach (var (removal, path, variant) in Removals(((ProjectionSyntax)projection.Syntax).Blocks))
            {
                var events = index.Resolve(new(removal.Event, ["Event"], projection.Scope, removal.Location, "remove", projection.Owner));
                var affected = variant is null ? models : [.. models.Where(model => Resolves(index, projection, variant, "ReadModel", model))];
                var description = path.Length == 0
                    ? "A removal specification asserting an absent instance of the affected view after the removal event"
                    : $"A removal specification asserting the affected view's '{path}' collection or nested state after the removal event";
                Add(
                    projection,
                    removal.Location,
                    new("SPEC007", removal.Event, description),
                    (spec, value) => events is [var @event] && DrivesEvent(index, spec, value, @event) && AssertsRemoval(affected, path, spec, value));
            }
        }

        void AddReaction(AuthoredDeclaration reaction)
        {
            var syntax = (ReactionSyntax)reaction.Syntax;
            var triggers = index.Outgoing(reaction.Owner).Where(reference => reference.Role == "trigger").SelectMany(index.Resolve).ToArray();
            Add(
                reaction,
                syntax.Location,
                new("SPEC008", "reaction", "A specification driving this reaction with an outcome assertion"),
                (spec, value) => ReactionOutcome(index, reaction, spec, value) && DrivesReaction(reaction, triggers, spec, value));
        }

        void AddConstraint(AuthoredDeclaration constraint)
        {
            var body = (ConstraintSyntax)constraint.Syntax;
            var rules = new[] { body }.Concat(body.AdditionalRules).ToArray();
            var events = index.Outgoing(constraint.Owner).Where(reference => reference.Role == "uniqueProperty" || reference.Role == "interval").SelectMany(index.Resolve).ToArray();
            if (!selected.Contains(constraint) && !events.Any(@event => selected.Contains(@event)))
            {
                return;
            }

            foreach (var rule in rules.OfType<UniquePropertyConstraintSyntax>())
            {
                Add(
                    constraint,
                    rule.Location,
                    new("SPEC005", rule.Event + ":" + string.Join(',', new[] { rule.Property }.Concat(rule.AdditionalProperties)), "A competing claim specification: prior equal claim, a different destination and rejection"),
                    (spec, value) => CompetingClaim(index, spec, value, constraint, rule.Event, rule.Location, new[] { rule.Property }.Concat(rule.AdditionalProperties)));
            }

            foreach (var rule in rules.OfType<IntervalConstraintSyntax>())
            {
                Add(
                    constraint,
                    rule.Location,
                    new("SPEC005", rule.Event + ":" + string.Join(',', rule.Scope), "A competing interval specification: prior claim in the same scope, a different destination and rejection"),
                    (spec, value) => CompetingClaim(index, spec, value, constraint, rule.Event, rule.Location, rule.Scope));
            }
        }

        bool Action(AuthoredDeclaration spec, SpecificationSyntax syntax, AuthoredDeclaration command) =>
            syntax.When is { } when && Resolves(index, spec, when.CommandType, "Command", command);

        bool AssertsReadModel(AuthoredDeclaration model, AuthoredDeclaration spec, SpecificationSyntax syntax) =>
            (syntax.ThenReadModels ?? []).Any(view => Resolves(index, spec, view.Name, "ReadModel", model)) ||
            syntax.ThenAbsentReadModels.Any(view => Resolves(index, spec, view.Name, "ReadModel", model)) || AssertsQueryResult(model, spec, syntax);

        bool AssertsQueryResult(AuthoredDeclaration model, AuthoredDeclaration spec, SpecificationSyntax syntax) =>
            (DeniedQuery(syntax) is null && syntax.ThenQueries.Any(query => QueryReturns(index, spec, query.Query, model))) ||
            (syntax.WhenQuery is { } when && (syntax.ThenResults.Any() || syntax.ThenNoResult is not null) && QueryReturns(index, spec, when.Query, model));

        bool AssertsRemoval(AuthoredDeclaration[] affected, string path, AuthoredDeclaration spec, SpecificationSyntax syntax) => path.Length == 0
            ? syntax.ThenAbsentReadModels.Any(view => affected.Any(model => Resolves(index, spec, view.Name, "ReadModel", model)))
            : (syntax.ThenReadModels ?? []).Any(view => affected.Any(model => Resolves(index, spec, view.Name, "ReadModel", model)) && view.Properties.Any(property => AssertsPath(property, path)));

        bool DrivesReaction(AuthoredDeclaration reaction, AuthoredDeclaration[] triggers, AuthoredDeclaration spec, SpecificationSyntax syntax) =>
            (syntax.WhenRedelivered is { } redelivery && Resolves(index, spec, redelivery.Reaction, "Reaction", reaction)) ||
            triggers.Any(trigger => DrivesTrigger(trigger, spec, syntax)) ||
            DrivesBuiltInReaction((ReactionSyntax)reaction.Syntax, syntax) || DrivesScheduledReaction(reaction, spec, syntax);

        bool DrivesTrigger(AuthoredDeclaration trigger, AuthoredDeclaration spec, SpecificationSyntax syntax) =>
            (trigger.Kind == "Event" && DrivesEvent(index, spec, syntax, trigger)) ||
            (syntax.WhenTrigger is { } when && trigger.Kind == "Trigger" && Resolves(index, spec, when.Trigger, "Trigger", trigger));
    }
}
