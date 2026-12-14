// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    static void ValidateIdentityVersion(SemanticApplication application, SemanticVersion version)
    {
        ValidateFeatureVersion(application.Identity is not null, version, SemanticVersion.V81, "An ESM v81 model must declare an identity block.", "Identity details require ESM v81.");
        if (application.Identity is not { } identity) return;
        if (identity.Details.IsDefault) throw new InvalidSemanticContract("Identity details must be declared as an array.");
        var names = new HashSet<string>(StringComparer.Ordinal);
        var queries = application.Modules.SelectMany(module => module.Features).SelectMany(IdentityQueries).ToLookup(query => query.Id);
        foreach (var detail in identity.Details)
        {
            if (detail is null || string.IsNullOrEmpty(detail.Name) || ContextExpressionSyntax.KnownIdentityProperties.Contains(detail.Name) || detail.Type is null || !names.Add(detail.Name))
                throw new InvalidSemanticContract("Invalid or duplicate identity detail name or type.");
            ValidateIdentitySource(detail, queries, application);
        }
    }

    static void ValidateIdentitySource(SemanticIdentityDetail detail, ILookup<SemanticId, SemanticKeyedQuery> queries, SemanticApplication application)
    {
        switch (detail.Source)
        {
            case SemanticQueryIdentitySource query when IsIdentityQueryType(detail.Type, query, queries):
            case SemanticCodeIdentitySource { RequirementId.Length: > 0 } when IsIdentityValueType(detail.Type, application):
            case SemanticClaimIdentitySource { Claim.Length: > 0 } when IsIdentityValueType(detail.Type, application):
                return;
            default:
                throw new InvalidSemanticContract($"Invalid source or type for identity detail '{detail.Name}'.");
        }
    }

    static bool IsIdentityValueType(SemanticTypeReference type, SemanticApplication application) => type.Kind switch
    {
        SemanticTypeReferenceKind.Primitive => Enum.IsDefined(type.Primitive) && type.Primitive != SemanticPrimitiveType.Unknown && !type.Target.IsSet,
        SemanticTypeReferenceKind.Concept => type.Primitive == SemanticPrimitiveType.Unknown && application.Concepts.Any(concept => concept.Id == type.Target),
        SemanticTypeReferenceKind.CompositeType => type.Primitive == SemanticPrimitiveType.Unknown && application.Types.Any(composite => composite.Id == type.Target),
        _ => false
    };

    static bool IsIdentityQueryType(SemanticTypeReference type, SemanticQueryIdentitySource source, ILookup<SemanticId, SemanticKeyedQuery> queries) =>
        type is { Kind: SemanticTypeReferenceKind.IdentityReadModel, Primitive: SemanticPrimitiveType.Unknown, IsCollection: false, IsOptional: true } &&
        queries[source.Query].Take(2).ToArray() is [var query] &&
        query is { Argument: not null, KeyProperty: not null, Cardinality: SemanticQueryCardinality.ZeroOrOne } &&
        query.KeyParts.IsDefaultOrEmpty && query.ReadModel == type.Target && IsIdentityKey(source.By);

    static bool IsIdentityKey(SemanticContextOperand? operand) => operand switch
    {
        { Path: null, Value: { } value } => value.Kind is SemanticValueKind.Text or SemanticValueKind.Boolean or SemanticValueKind.Number,
        { Path: { } path, Value: null } => path.StartsWith("identity.", StringComparison.Ordinal) &&
            ContextExpressionSyntax.KnownIdentityProperties.Contains(path.Split('.')[1]),
        _ => false
    };

    static IEnumerable<SemanticKeyedQuery> IdentityQueries(SemanticFeature feature) =>
        feature.Slices.SelectMany(slice => slice.Queries).Concat(feature.Features.SelectMany(IdentityQueries));
}
