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
        SemanticIdentity? _boundIdentity;

        static SemanticCodeIdentitySource? IdentityCode(SemanticImplementationRequirement? requirement) =>
            requirement is null ? null : new(requirement.RequirementId);

        static bool IsIdentityPath(SemanticIdentityDetail detail, string path) =>
            detail.Name == path || (detail.Type.Kind == SemanticTypeReferenceKind.IdentityReadModel && path.StartsWith($"{detail.Name}.", StringComparison.Ordinal));

        SemanticIdentity? BindIdentity()
        {
            if (syntax.Identity is not { } identity) return null;
            var details = ImmutableArray.CreateBuilder<SemanticIdentityDetail>();
            foreach (var detail in identity.Details)
            {
                if (BindIdentityDetail(detail) is { } bound) details.Add(bound);
            }

            return new(identity.Description, details.ToImmutable());
        }

        SemanticIdentityDetail? BindIdentityDetail(IdentityDetailSyntax detail)
        {
            if (detail.Source is QueryIdentitySourceSyntax query) return BindIdentityQuery(detail, query);
            var type = BindTypeReference(detail.Type);
            var owner = SemanticAddress.ForApplication(_applicationIdentity);
            SemanticIdentitySource? source = detail.Source switch
            {
                ClaimIdentitySourceSyntax claim => new SemanticClaimIdentitySource(claim.Claim),
                CodeIdentitySourceSyntax code => IdentityCode(RequireImplementation(SemanticImplementationRole.IdentityDetailValue, owner, null, code.Code, detail.Name)),
                FileIdentitySourceSyntax file => IdentityCode(RequireImplementation(SemanticImplementationRole.IdentityDetailValue, owner, file.File, null, detail.Name)),
                _ => null
            };
            if (source is not null) return new(detail.Name, type, source);
            Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Identity detail '{detail.Name}' does not have an executable source (decision 0204).", detail.Location);
            return null;
        }

        SemanticIdentityDetail? BindIdentityQuery(IdentityDetailSyntax detail, QueryIdentitySourceSyntax source)
        {
            var declarations = new ConsistencyDeclarations(syntax, ScreenplayValidator.ScopedSlices(syntax).ToArray());
            if (declarations.Resolve(source.Query, new([]), slice => slice.Queries, query => query.Name) is not { } resolved ||
                resolved.Node.Performer is not null ||
                !_queryDeclarations.TryGetValue(resolved.Node, out var query) ||
                query.Argument is null || query.Cardinality != SemanticQueryCardinality.ZeroOrOne || !query.KeyParts.IsDefaultOrEmpty)
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Identity detail '{detail.Name}' requires a declarative keyed query that returns at most one row; '{source.Query}' is not such a query (decision 0204).", source.Location);
                return null;
            }

            if (SemanticIdentityQueryKey.FromSyntax(source.By) is not { } by || !SemanticIdentityQueryKey.IsScalar(by) ||
                (resolved.Node.By is { } argument && !IdentityValidator.FitsKey(syntax, by, argument.Type)))
            {
                Error(DiagnosticCodes.InvalidIdentityQueryKey, $"Identity detail '{detail.Name}' query key must be a scalar token value or lossless literal compatible with the query argument type", source.By.Location);
                return null;
            }

            if (!_readModels.TryGetValue(ShortName(detail.Type.Name), out var model) || model.Model.Id != query.ReadModel ||
                detail.Type.IsCollection || !detail.Type.IsOptional)
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Identity detail '{detail.Name}' must match query '{source.Query}' and use a claim, built-in identity value or literal as its key (decision 0204).", source.Location);
                return null;
            }

            return new(detail.Name, new(SemanticTypeReferenceKind.IdentityReadModel, SemanticPrimitiveType.Unknown, query.ReadModel, false, true), new SemanticQueryIdentitySource(query.Id, by));
        }

        SemanticIdentityDetailExpression? BindIdentityMember(IdentityExpressionSyntax identity, SemanticIdentityDetail detail, SemanticTypeReference target)
        {
            var (name, model) = _readModels.First(entry => entry.Value.Model.Id == detail.Type.Target);
            if (identity.Path == detail.Name)
            {
                var example = model.Model.Properties.FirstOrDefault(property => SemanticModelValidator.IsIdentityMemberType(property.Type)) is { } first
                    ? $", such as '$identity.{detail.Name}.{first.Name}'"
                    : string.Empty;
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Identity detail '{detail.Name}' is a read model and cannot be mapped to an event property. Map one of its members{example} (decision 0222).", identity.Location);
                return null;
            }

            var memberName = identity.Path[(detail.Name.Length + 1)..];
            if (!model.Properties.TryGetValue(memberName, out var member))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Identity detail '{detail.Name}' has no member '{memberName}' on read model '{name}'.", identity.Location);
                return null;
            }

            if (!SemanticModelValidator.IsIdentityMemberType(member.Type))
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Identity detail path '{identity.Path}' must name one primitive or concept member that is not a collection (decision 0222).", identity.Location);
                return null;
            }

            if (!SemanticTypeCompatibility.IsCompatibleSource(member.Type, target))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Identity detail '{identity.Path}' of type '{DescribeType(member.Type)}' cannot map to event property type '{DescribeType(target)}'.", identity.Location);
                return null;
            }

            return new(detail.Name, member.Type) { Member = member.Id };
        }
    }
}
