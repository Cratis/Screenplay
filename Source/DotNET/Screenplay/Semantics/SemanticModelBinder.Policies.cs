// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        readonly Dictionary<string, SemanticPolicyRead> _policyReads = new(StringComparer.Ordinal);

        static SemanticLogicalOperator PolicyOperator(LogicalOperator op) => op == LogicalOperator.And
            ? SemanticLogicalOperator.And : SemanticLogicalOperator.Or;

        static bool PersonaSatisfies(SemanticPolicy? policy, SemanticCaller caller) =>
            policy is { Condition: not SemanticOpaquePolicyCondition } && SemanticPolicyEvaluation.AllowsCaller(policy.Condition, caller);

        void VerifyPersonaCallers(ImmutableArray<SemanticPolicy> policies)
        {
            foreach (var specification in expansion.Specifications.Where(specification => specification.Authored.GivenCallerPersona is not null))
            {
                var reference = specification.Authored.GivenCallerPersona!;
                var persona = syntax.Personas!.Single(persona => persona.Name == reference.Name);
                var fixture = specification.Effective.GivenCaller!;
                var caller = new SemanticCaller(fixture.Authenticated, [.. fixture.Roles], [.. fixture.Claims.Select(claim => new SemanticCallerClaim(claim.Type, claim.Value))]) { Id = fixture.Id };
                VerifyPersonaPolicies(policies, persona, caller, reference.Location);
            }
        }

        void VerifyPersonaPolicies(ImmutableArray<SemanticPolicy> policies, PersonaSyntax persona, SemanticCaller caller, SourceLocation location)
        {
            foreach (var name in persona.Policies)
            {
                var policy = policies.FirstOrDefault(policy => policy.Name == name);
                if (PersonaSatisfies(policy, caller)) continue;
                Error(DiagnosticCodes.UnsynthesizablePersonaCaller, $"Persona '{persona.Name}' caller does not satisfy policy '{name}'; use an explicit 'given caller'.", location);
            }
        }

        ImmutableArray<SemanticPolicy> BindPolicies() => [.. syntax.Policies.Select(BindPolicy).OfType<SemanticPolicy>()];

        SemanticPolicy? BindPolicy(PolicySyntax policy)
        {
            if (policy.Description is not null) Information(DiagnosticCodes.ReportOnlySemanticSyntax, $"Policy '{policy.Name}' description is authoring metadata.", policy.Location);
            var hasImplementation = policy.Code is not null || policy.File is not null;
            if (policy.Condition is not null && hasImplementation)
            {
                Error(DiagnosticCodes.MixedPolicyImplementation, $"Policy '{policy.Name}' cannot combine 'require' with a file or inline code block", policy.Location);
                return null;
            }

            if (hasImplementation && BindPolicyImplementation(policy) is { } implemented) return implemented;

            return BindDeclaredPolicy(policy);
        }

        SemanticPolicy? BindDeclaredPolicy(PolicySyntax policy)
        {
            var inputs = BindPolicyInputs(policy);
            var reads = BindPolicyReads(policy);
            var condition = policy.Condition is null ? null : BindPolicyCondition(policy.Condition);
            return condition is null ? null : new SemanticPolicy(policy.Name, condition) { Reads = reads, Inputs = inputs };
        }

        SemanticPolicy? BindPolicyImplementation(PolicySyntax policy)
        {
            var requirement = RequireImplementation(SemanticImplementationRole.PolicyPredicate, SemanticAddress.ForApplication(_applicationIdentity), policy.File, policy.Code, policy.Name);
            if (requirement is null) return null;
            UsesV3 = true;
            return new SemanticPolicy(policy.Name, new SemanticOpaquePolicyCondition(requirement.RequirementId));
        }

        SemanticPolicyCondition? BindPolicyCondition(PolicyConditionSyntax syntaxCondition) => syntaxCondition switch
        {
            LogicalPolicyConditionSyntax logical => BindLogicalPolicy(logical),
            NotPolicyConditionSyntax not => BindNotPolicy(not),
            StateConditionSyntax state => BindStatePolicyCondition(state),
            _ => BindCallerPolicyCondition(syntaxCondition)
        };

        SemanticPolicyCondition? BindCallerPolicyCondition(PolicyConditionSyntax condition) => condition switch
        {
            AuthenticatedConditionSyntax => new SemanticAuthenticatedCondition(),
            AnonymousConditionSyntax => new SemanticAnonymousCondition(),
            RoleConditionSyntax role => new SemanticRoleCondition(role.Role),
            GroupConditionSyntax group => new SemanticGroupCondition(group.Group),
            ClaimConditionSyntax claim => BindClaimCondition(claim),
            _ => UnsupportedPolicyCondition(condition)
        };

        SemanticPolicyCondition? BindClaimCondition(ClaimConditionSyntax claim) => claim switch
        {
            { MatchesSubject: true } => new SemanticClaimCondition(claim.Claim, SemanticClaimTargetKind.Subject, null),
            { Matches: LiteralExpressionSyntax { Value: string value } } =>
                new SemanticClaimCondition(claim.Claim, SemanticClaimTargetKind.Literal, value),
            { Matches: PathExpressionSyntax path } =>
                new SemanticClaimCondition(claim.Claim, SemanticClaimTargetKind.Artifact, path.Path),
            _ => UnsupportedPolicyCondition(claim)
        };

        ImmutableArray<SemanticPolicyInput> BindPolicyInputs(PolicySyntax policy)
        {
            var inputs = ImmutableArray.CreateBuilder<SemanticPolicyInput>();
            foreach (var input in policy.Inputs ?? [])
            {
                if (input.From is not null)
                {
                    Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Policy '{policy.Name}' input '{input.Name}' declares a default source ('from {input.From}'); a default source is not yet part of the executable model, map the input under 'authorize' instead.", input.Location);
                    continue;
                }

                if (inputs.Any(existing => existing.Name == input.Name))
                {
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"Policy '{policy.Name}' declares input '{input.Name}' twice.", input.Location);
                    continue;
                }

                inputs.Add(new(input.Name, BindTypeReference(new TypeRefSyntax(input.Type, false, false, input.Location))));
            }

            return inputs.ToImmutable();
        }

        ImmutableArray<SemanticPolicyRead> BindPolicyReads(PolicySyntax policy)
        {
            _policyReads.Clear();
            var reads = ImmutableArray.CreateBuilder<SemanticPolicyRead>();
            foreach (var read in policy.Reads ?? [])
            {
                if (BindPolicyRead(policy, read) is not { } bound) continue;
                if (_policyReads.TryAdd(bound.Name, bound)) reads.Add(bound);
                else Error(DiagnosticCodes.DuplicateReadsAlias, $"Read alias '{bound.Name}' is duplicated in policy '{policy.Name}'.", read.Location);
            }

            return reads.ToImmutable();
        }

        SemanticPolicyRead? BindPolicyRead(PolicySyntax policy, ReadsSyntax read)
        {
            if (read.ByParts.Any() || read.By is null)
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Policy '{policy.Name}' read '{read.ReadModel}' must name its key with a single 'by <property>'.", read.Location);
                return null;
            }

            if (!_readModels.TryGetValue(read.ReadModel, out var view))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Policy '{policy.Name}' reads read model '{read.ReadModel}', which is unresolved.", read.Location);
                return null;
            }

            return new(read.Alias ?? read.ReadModel, view.Model.Id, read.By);
        }

        SemanticNotPolicyCondition? BindNotPolicy(NotPolicyConditionSyntax not)
        {
            UsesV7 = true;
            var operand = BindPolicyCondition(not.Operand);
            return operand is null ? null : new SemanticNotPolicyCondition(operand);
        }

        SemanticLogicalPolicyCondition? BindLogicalPolicy(LogicalPolicyConditionSyntax logical)
        {
            var left = BindPolicyCondition(logical.Left);
            var right = BindPolicyCondition(logical.Right);
            return left is null || right is null ? null :
                new SemanticLogicalPolicyCondition(left, PolicyOperator(logical.Operator), right);
        }

        SemanticPolicyCondition? UnsupportedPolicyCondition(PolicyConditionSyntax condition)
        {
            Error(DiagnosticCodes.UnsupportedSemanticSyntax, "Policy claim target is not a portable literal, subject, or artifact path.", condition.Location);
            return null;
        }

        SemanticAuthorization? EffectiveAuthorization(AuthorizeSyntax? own, IEnumerable<SemanticProperty> artifactProperties, string moduleName, ImmutableArray<string> featurePath, string? commandName = null, IEnumerable<string>? queryFilterNames = null)
        {
            var module = syntax.Modules.Single(value => value.Name == moduleName);
            var scopes = EffectiveAuthorizationScopes.For(module, featurePath, own);
            SemanticAuthorization? result = null;
            foreach (var scope in scopes)
            {
                var bound = BindAuthorization(scope, artifactProperties, commandName, queryFilterNames);
                if (bound is not null)
                {
                    result = result is null ? bound : new SemanticLogicalAuthorization(result, SemanticLogicalOperator.And, bound);
                }
            }

            return result;
        }
    }
}
