// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    internal static void ValidateIdentityAttachments(
        SemanticApplication application,
        ApplicationIdentity applicationIdentity,
        ImmutableArray<SemanticImplementationRequirement> requirements)
    {
        var codeDetails = (application.Identity?.Details ?? []).Where(detail => detail.Source is SemanticCodeIdentitySource).ToArray();
        var attachments = requirements.Where(requirement => requirement.Role == SemanticImplementationRole.IdentityDetailValue).ToLookup(requirement => requirement.RequirementId);
        foreach (var detail in codeDetails)
        {
            var id = IdentityRequirementId(application, detail);
            if (detail.Source is not SemanticCodeIdentitySource code || code.RequirementId != id ||
                attachments[id].Take(2).ToArray() is not [var attachment] || attachment.Source.SemanticId != application.Id ||
                !attachment.Owner.Equals(SemanticAddress.ForApplication(applicationIdentity)) || attachment.Member != detail.Name)
            {
                throw new InvalidSemanticContract($"The attachment for identity detail '{detail.Name}' does not match its implementation requirement.");
            }
        }

        if (attachments.Count != codeDetails.Length)
            throw new InvalidSemanticContract("An identity detail attachment has no matching detail.");
    }

    // ESM v93 construct: an event mapping that reads one member of a query-sourced identity detail.
    internal static bool UsesIdentityDetailMembers(SemanticApplication application) =>
        application.Modules.SelectMany(module => module.Features).SelectMany(Slices).Any(slice =>
            slice.Commands.SelectMany(command => command.Produces).Any(UsesIdentityDetailMember) ||
            slice.Reactions.SelectMany(reaction => reaction.Triggers).SelectMany(trigger => trigger.Produces).Any(UsesIdentityDetailMember));

    internal static bool IsIdentityMemberType(SemanticTypeReference type) =>
        !type.IsCollection && type.Kind is (SemanticTypeReferenceKind.Primitive or SemanticTypeReferenceKind.Concept);

    static bool UsesIdentityDetailMember(SemanticProducedEvent produced) =>
        produced.Mappings.Any(mapping => mapping.Source is SemanticIdentityDetailExpression { Member: not null });

    static void ValidateIdentityDetailMemberVersion(SemanticApplication application, SemanticVersion version) =>
        ValidateFeatureVersion(
            UsesIdentityDetailMembers(application),
            version,
            EsmSchemaV93Support.Semantic,
            "An ESM v93 model must map a member of an identity detail to an event property.",
            "Mapping a member of an identity detail requires ESM v93.");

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
            case SemanticQueryIdentitySource query when IsIdentityQueryType(detail.Type, query, queries, application):
            case SemanticCodeIdentitySource code when code.RequirementId == IdentityRequirementId(application, detail) && IsIdentityValueType(detail.Type, application):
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

    static bool IsIdentityQueryType(
        SemanticTypeReference type,
        SemanticQueryIdentitySource source,
        ILookup<SemanticId, SemanticKeyedQuery> queries,
        SemanticApplication application) =>
        type is { Kind: SemanticTypeReferenceKind.IdentityReadModel, Primitive: SemanticPrimitiveType.Unknown, IsCollection: false, IsOptional: true } &&
        queries[source.Query].Take(2).ToArray() is [var query] &&
        query is { Argument: not null, KeyProperty: not null, Cardinality: SemanticQueryCardinality.ZeroOrOne } &&
        query.KeyParts.IsDefaultOrEmpty && query.ReadModel == type.Target && IdentityKeyFits(source.By, query.Argument.Type, application);

    static bool IdentityKeyFits(SemanticContextOperand key, SemanticTypeReference type, SemanticApplication application)
    {
        var concept = type.Kind == SemanticTypeReferenceKind.Concept ? application.Concepts.FirstOrDefault(concept => concept.Id == type.Target) : null;
        var primitive = type.Kind == SemanticTypeReferenceKind.Primitive ? type.Primitive : concept?.Primitive ?? SemanticPrimitiveType.Unknown;
        return !type.IsCollection && SemanticIdentityQueryKey.Fits(key, primitive, concept is { Values.IsEmpty: false } ? concept.Values : null);
    }

    static string IdentityRequirementId(SemanticApplication application, SemanticIdentityDetail detail) =>
        ImplementationRequirementIdentity.Create(application.Id, SemanticImplementationRole.IdentityDetailValue, detail.Name);

    static HashSet<string> IdentityDetailNames(SemanticApplication application) =>
        (application.Identity?.Details ?? []).Where(detail => detail is not null).Select(detail => detail.Name).ToHashSet(StringComparer.Ordinal);

    static void RejectIdentityDetailPath(string path, HashSet<string> identityDetails, string position)
    {
        if (identityDetails.Count == 0) return;
        var offset = path switch
        {
            _ when path.StartsWith("identity.", StringComparison.Ordinal) || path.StartsWith("$identity.", StringComparison.Ordinal) => 1,
            _ when path.StartsWith("$context.identity.", StringComparison.Ordinal) => 2,
            _ => -1
        };
        if (offset < 0) return;
        var detail = path.Split('.')[offset];
        if (identityDetails.Contains(detail) && !ContextExpressionSyntax.KnownIdentityProperties.Contains(detail))
            throw new InvalidSemanticContract($"PLAY1237: Identity detail '{detail}' cannot decide {position}; authorization uses claims (decision 0204).");
    }

    static IEnumerable<SemanticKeyedQuery> IdentityQueries(SemanticFeature feature) =>
        feature.Slices.SelectMany(slice => slice.Queries).Concat(feature.Features.SelectMany(IdentityQueries));
}
