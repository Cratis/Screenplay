// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Validates refusal selectors and the scope and type of refusal values without executing reactions.
/// </summary>
internal static partial class ReactionRefusalValidator
{
    internal static void Validate(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context)
    {
        new ValueWalker(application, declarations, context).VisitApplication(application);
        var checks = new InvocationChecks(application, declarations, context);
        foreach (var (slice, scope) in declarations.Slices)
        {
            WarnUnusedIdentities(slice.Reactions, context);
            foreach (var reaction in slice.Reactions)
            {
                foreach (var invocation in CommandInvocations(reaction))
                {
                    checks.Validate(reaction, invocation, scope);
                }
            }
        }
    }

    static IEnumerable<InvokesSyntax> CommandInvocations(ReactionSyntax reaction) =>
        reaction.Triggers.SelectMany(trigger => (trigger.Invokes ?? []).Where(invoked => !invoked.IsAbility));

    static bool HasInvocationOrBody(ReactionSyntax reaction) =>
        reaction.Triggers.Any(trigger => (trigger.Invokes ?? []).Any() || trigger.File is not null || trigger.Code is not null);

    static void WarnUnusedIdentities(IEnumerable<ReactionSyntax> reactions, ParserContext context)
    {
        foreach (var reaction in reactions.Where(reaction => reaction.RunsAs is not null && !HasInvocationOrBody(reaction)))
        {
            context.Warning(DiagnosticCodes.UnusedReactionIdentity, $"Reaction '{reaction.Name}' declares an identity but has no invocations or implementation body.", reaction.RunsAs!.Location);
        }
    }

    static Dictionary<CommandSyntax, bool> CollectAuthorizationGates(ApplicationSyntax application)
    {
        var gates = new Dictionary<CommandSyntax, bool>(ReferenceEqualityComparer.Instance);
        foreach (var module in application.Modules)
        {
            foreach (var feature in module.Features) Collect(feature, module.Authorize is not null);
        }

        return gates;

        void Collect(FeatureSyntax feature, bool inherited)
        {
            var gated = inherited || feature.Authorize is not null;
            foreach (var command in feature.Slices.SelectMany(slice => slice.Commands))
            {
                gates[command] = gated || command.Authorize is not null;
            }

            foreach (var child in feature.Features) Collect(child, gated);
        }
    }

    sealed class InvocationChecks(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context)
    {
        Dictionary<CommandSyntax, bool>? _authorizationGates;

        internal void Validate(ReactionSyntax reaction, InvokesSyntax invocation, DeclarationScope scope)
        {
            var command = declarations.Resolve(invocation.Command, scope, owner => owner.Commands, node => node.Name);
            var authorizationGated = IsAuthorizationGated(command?.Node);
            var authorizationBranch = invocation.OnRefused.FirstOrDefault(branch => branch.Selector == "authorization");
            var needsIdentity = reaction.RunsAs is null && authorizationGated;
            if (needsIdentity && authorizationBranch is null)
            {
                context.Warning(DiagnosticCodes.GatedInvocationWithoutIdentity, $"Command '{invocation.Command}' is authorization-gated, but reaction '{reaction.Name}' has no declared identity. Declare 'runs as system role \"<Role>\"'.", invocation.Location);
            }

            var earlier = new List<InvocationRefusalSyntax>();
            foreach (var branch in invocation.OnRefused)
            {
                WarnIfCovered(earlier, branch, scope);
                earlier.Add(branch);
                if (needsIdentity) WarnAuthorizationRefusal(invocation, branch, authorizationBranch);
                ValidateConstraint(branch, invocation, command, scope);
            }
        }

        static bool EventsAreDisjoint(EventSyntax?[] targets, EventSyntax?[] productions) =>
            targets.All(target => target is not null) && productions.All(production => production is not null) && !targets.Intersect(productions).Any();

        bool IsAuthorizationGated(CommandSyntax? command) =>
            command is not null && (_authorizationGates ??= CollectAuthorizationGates(application))[command];

        void WarnAuthorizationRefusal(InvokesSyntax invocation, InvocationRefusalSyntax branch, InvocationRefusalSyntax? authorizationBranch)
        {
            if (ReferenceEquals(branch, authorizationBranch))
            {
                context.Warning(
                    DiagnosticCodes.AuthorizationRefusalWithoutIdentity,
                    $"Command '{invocation.Command}' is authorization-gated, but this invocation has no declared identity. This authorization refusal branch always fires in the reference runner because there is no caller. Declare 'runs as system role \"<Role>\"'; Arc runs commands as the system only for a reactor carrying [ExecuteCommandsAsSystem].",
                    branch.Location);
            }
        }

        void WarnIfCovered(List<InvocationRefusalSyntax> earlier, InvocationRefusalSyntax branch, DeclarationScope scope)
        {
            if (earlier.Exists(previous => Covers(previous, branch, scope)))
            {
                context.Warning(DiagnosticCodes.UnreachableRefusalBranch, "This refusal selector is covered by an earlier branch; the first matching branch wins.", branch.Location);
            }
        }

        bool Covers(InvocationRefusalSyntax previous, InvocationRefusalSyntax branch, DeclarationScope scope)
        {
            if (previous.Selector == "any")
            {
                return branch.Selector == "any" || branch.Selector == "validation" || branch.Selector == "constraint";
            }

            if (previous.Selector != branch.Selector) return false;
            if (previous.Selector != "constraint" || previous.Constraint is null) return true;
            return branch.Constraint is not null && SameConstraint(previous.Constraint, branch.Constraint, scope);
        }

        bool SameConstraint(string left, string right, DeclarationScope scope)
        {
            if (left == right) return true;
            if (ResolveConstraint(left, scope) is not { } first) return false;
            return ResolveConstraint(right, scope) is { } second && ReferenceEquals(first.Node, second.Node);
        }

        (ConstraintSyntax Node, DeclarationScope Scope)? ResolveConstraint(string name, DeclarationScope scope) =>
            declarations.Resolve(name, scope, owner => owner.Constraints, node => node.Name);

        void ValidateConstraint(
            InvocationRefusalSyntax branch,
            InvokesSyntax invocation,
            (CommandSyntax Node, DeclarationScope Scope)? command,
            DeclarationScope scope)
        {
            if (branch.Constraint is not { } name) return;
            if (ResolveConstraint(name, scope) is not { } resolved)
            {
                context.Error(DiagnosticCodes.UnknownRefusalConstraint, $"Unknown or ambiguous refusal constraint '{name}'.", branch.Location);
                return;
            }

            if (command is not { } invoked || invoked.Node.Handler is not null) return;
            var rules = new[] { resolved.Node }.Concat(resolved.Node.AdditionalRules).ToArray();
            if (rules.Any(rule => rule is FileConstraintSyntax)) return;
            var targets = rules.Select(rule => ConstraintEvent(rule, resolved.Scope)).ToArray();
            var productions = invoked.Node.Produces.Select(production => declarations.Event(production.Event, invoked.Scope)).ToArray();
            if (EventsAreDisjoint(targets, productions))
            {
                context.Warning(DiagnosticCodes.UnreachableRefusalBranch, $"Constraint '{name}' targets none of the events produced by '{invocation.Command}'.", branch.Location);
            }
        }

        EventSyntax? ConstraintEvent(ConstraintSyntax rule, DeclarationScope scope) => rule switch
        {
            IntervalConstraintSyntax value => declarations.Event(value.Event, scope),
            UniqueEventConstraintSyntax unique => declarations.Event(unique.Event, scope),
            UniquePropertyConstraintSyntax unique => declarations.Event(unique.Event, scope),
            _ => null
        };
    }
}
