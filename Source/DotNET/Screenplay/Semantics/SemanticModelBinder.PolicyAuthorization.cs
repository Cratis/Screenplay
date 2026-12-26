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
        static IEnumerable<string> PolicyPaths(PolicyConditionSyntax? condition) => condition switch
        {
            ClaimConditionSyntax { Matches: PathExpressionSyntax path } => [path.Path],
            LogicalPolicyConditionSyntax logical => PolicyPaths(logical.Left).Concat(PolicyPaths(logical.Right)),
            NotPolicyConditionSyntax not => PolicyPaths(not.Operand),
            _ => []
        };

        static bool PolicyUsesSubject(PolicyConditionSyntax? condition) => condition switch
        {
            ClaimConditionSyntax { MatchesSubject: true } => true,
            LogicalPolicyConditionSyntax logical => PolicyUsesSubject(logical.Left) || PolicyUsesSubject(logical.Right),
            NotPolicyConditionSyntax not => PolicyUsesSubject(not.Operand),
            _ => false
        };

        static bool DeclaresPolicyInput(PolicySyntax policy, string? name) =>
            (policy.Inputs ?? []).Any(input => input.Name == name);

        static string? MappedPolicyInput(ImmutableArray<SemanticPolicyInputMapping> mappings, string? name) =>
            mappings.FirstOrDefault(mapping => mapping.Input == name)?.Property ?? name;

        static bool IsPolicyInputProperty(Dictionary<string, SemanticProperty> properties, string name) =>
            properties.GetValueOrDefault(name) is { IsGenerated: false };

        // Supplied syntax may never have been validated, and binding joins the gates on a path into one expression,
        // so the rule about enclosing gates can only be judged on the gates as written.
        void ReportEnclosedAnonymousGates()
        {
            var gates = ParserContext.ForDiagnostics();
            AnonymousGateValidator.ValidateEnclosingGates(syntax, gates);
            foreach (var diagnostic in gates.Diagnostics) AddError(diagnostic);
        }

        // Only an effective authorization that is exactly one anonymous policy runs without a caller.
        bool RequiresCaller(SemanticAuthorization? authorization) =>
            authorization is not null &&
            !(authorization is SemanticPolicyReference reference &&
                syntax.Policies.Any(policy => policy.Name == reference.Name && policy is { Condition: AnonymousConditionSyntax, Code: null, File: null }));

        SemanticAuthorization? BindAuthorization(AuthorizeSyntax? authorize, IEnumerable<SemanticProperty> artifactProperties, string? commandName, IEnumerable<string>? queryFilterNames)
        {
            if (authorize is null) return null;
            var references = authorize.References().ToArray();
            var ownedMappings = references.Any(reference => reference.Mappings is not null);
            var flatMappings = authorize.Mappings?.ToArray() ?? [];
            if (ownedMappings && flatMappings.Length > 0 &&
                !flatMappings.Select(mapping => (mapping.Input, mapping.Property)).SequenceEqual(
                    references.SelectMany(reference => reference.Mappings ?? []).Select(mapping => (mapping.Input, mapping.Property))))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, "The gate's input mappings do not match the mappings on its policy references in order.", authorize.Location);
                return null;
            }

            if (!ownedMappings && references.Length > 1 && flatMappings.GroupBy(mapping => mapping.Input, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1) is { } duplicate)
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Input '{duplicate.Key}' is mapped more than once without a policy reference for each mapping.", duplicate.Skip(1).First().Location);
                return null;
            }

            var target = new AuthorizationTarget(artifactProperties.ToDictionary(property => property.Name, StringComparer.Ordinal), commandName, queryFilterNames, ownedMappings, flatMappings);
            return BindAuthorizationNode(authorize.Requirement, target);
        }

        SemanticAuthorization? BindAuthorizationNode(PolicyRequirementSyntax requirement, AuthorizationTarget target)
        {
            if (requirement is LogicalPolicyRequirementSyntax logical)
            {
                var left = BindAuthorizationNode(logical.Left, target);
                var right = BindAuthorizationNode(logical.Right, target);
                return left is null || right is null ? null :
                    new SemanticLogicalAuthorization(left, PolicyOperator(logical.Operator), right);
            }

            return requirement is PolicyReferenceSyntax reference ? BindPolicyReference(reference, target) : null;
        }

        SemanticPolicyReference? BindPolicyReference(PolicyReferenceSyntax reference, AuthorizationTarget target)
        {
            var policy = syntax.Policies.FirstOrDefault(policy => policy.Name == reference.Name);
            if (policy is null)
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Authorization policy '{reference.Name}' is unresolved.", reference.Location);
                return null;
            }

            VerifyPolicyPaths(policy, target, reference.Location);
            var mappings = BindPolicyMappings(policy, target, target.HasOwnedMappings ? reference.Mappings ?? [] : target.FlatMappings);
            VerifyPolicyReadKeys(policy, target.Properties, mappings, reference.Location);
            WarnAboutUnknownNegatedTargets(policy, target.Properties, target.CommandName, reference.Location);

            return new SemanticPolicyReference(reference.Name) { Mappings = mappings };
        }

        void VerifyPolicyPaths(PolicySyntax policy, AuthorizationTarget target, SourceLocation location)
        {
            VerifyPolicySubject(policy, target, location);
            foreach (var path in PolicyPaths(policy.Condition))
            {
                if (target.Properties.GetValueOrDefault(path.Split('.')[0]) is { IsGenerated: true } generated)
                {
                    GeneratedReference(target.CommandName!, generated.Name, $"authorization policy '{policy.Name}'", location);
                }
                else if (!ResolvesPolicyPath(path, target.Properties))
                {
                    var message = target.QueryFilters?.Contains(path, StringComparer.Ordinal) == true
                        ? $"Policy '{policy.Name}' artifact path '{path}' names query filter '{path}'. Policies read only the query's 'by' argument, not filters. Declare '{path}' with 'by' to authorize by it."
                        : $"Policy '{policy.Name}' artifact path '{path}' does not resolve against the authorized command properties or query arguments.";
                    Error(DiagnosticCodes.InvalidSemanticBinding, message, location);
                }
            }
        }

        void VerifyPolicySubject(PolicySyntax policy, AuthorizationTarget target, SourceLocation location)
        {
            if (PolicyUsesSubject(policy.Condition) && target.Properties.Values.FirstOrDefault(property => property is { IsGenerated: true, IsIdentifier: true }) is { } identifier)
            {
                GeneratedReference(target.CommandName!, identifier.Name, $"authorization policy '{policy.Name}' (implicit subject)", location);
            }
        }

        ImmutableArray<SemanticPolicyInputMapping> BindPolicyMappings(PolicySyntax policy, AuthorizationTarget target, IEnumerable<PolicyInputMappingSyntax> sourceMappings)
        {
            var mappings = ImmutableArray.CreateBuilder<SemanticPolicyInputMapping>();
            foreach (var mapping in sourceMappings)
            {
                if (!DeclaresPolicyInput(policy, mapping.Input))
                {
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"Policy '{policy.Name}' declares no input '{mapping.Input}'.", mapping.Location);
                }
                else if (!IsPolicyInputProperty(target.Properties, mapping.Property))
                {
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"Policy '{policy.Name}' input '{mapping.Input}' maps to '{mapping.Property}', which is not an input of the authorized command or query.", mapping.Location);
                }
                else
                {
                    mappings.Add(new(mapping.Input, mapping.Property));
                }
            }

            return mappings.ToImmutable();
        }

        void VerifyPolicyReadKeys(PolicySyntax policy, Dictionary<string, SemanticProperty> properties, ImmutableArray<SemanticPolicyInputMapping> mappings, SourceLocation location)
        {
            foreach (var read in policy.Reads ?? [])
            {
                var viaInput = read.By is not null && DeclaresPolicyInput(policy, read.By);
                var source = viaInput ? MappedPolicyInput(mappings, read.By) : read.By;
                if (source is null || !IsPolicyInputProperty(properties, source))
                {
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"Policy '{policy.Name}' read '{read.ReadModel}' takes its key from '{read.By}', which is not an input of the authorized command or query{(viaInput ? "; map the input under 'authorize'" : string.Empty)}.", location);
                }
            }
        }

        bool ResolvesPolicyPath(string path, Dictionary<string, SemanticProperty> properties)
        {
            var parts = path.Split('.');
            if (parts.Any(part => part.Length == 0) || !properties.TryGetValue(parts[0], out var property)) return false;
            foreach (var name in parts.Skip(1))
            {
                var member = PolicyPathMember(property.Type, name);
                if (member is null) return false;
                property = new(default, member.Name, BindTypeReference(member.Type), false);
            }

            return true;
        }

        PropertySyntax? PolicyPathMember(SemanticTypeReference propertyType, string name)
        {
            if (propertyType.Kind != SemanticTypeReferenceKind.CompositeType || propertyType.IsCollection) return null;
            var declaration = (syntax.Types ?? []).SingleOrDefault(type =>
                _types.TryGetValue(type.Name, out var registered) && registered.Id == propertyType.Target);
            return declaration?.Properties.SingleOrDefault(candidate => candidate.Name == name);
        }

        sealed record AuthorizationTarget(
            Dictionary<string, SemanticProperty> Properties,
            string? CommandName,
            IEnumerable<string>? QueryFilters,
            bool HasOwnedMappings,
            PolicyInputMappingSyntax[] FlatMappings);
    }
}
