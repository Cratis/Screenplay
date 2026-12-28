// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    internal static bool UsesQueryFilters(SemanticApplication application) => application.Modules.Any(module => module.Features.Any(UsesQueryFilters));

    internal static bool UsesMatchingQueryFilters(SemanticApplication application) => application.Modules.Any(module => module.Features.Any(UsesMatchingQueryFilters));

    internal static bool UsesMembershipQueryFilters(SemanticApplication application)
    {
        var collections = application.Modules.SelectMany(module => module.Features).SelectMany(Slices)
            .SelectMany(slice => slice.ReadModels).SelectMany(model => model.Properties)
            .Where(property => property.Type.IsCollection).Select(property => property.Id).ToHashSet();
        return application.Modules.SelectMany(module => module.Features).SelectMany(Slices).SelectMany(slice => slice.Queries)
            .SelectMany(query => query.Filters).Any(filter => UsesMembership(filter.Match, collections));
    }

    static bool UsesMembership(SemanticCondition? condition, HashSet<SemanticId> collections) => condition switch
    {
        SemanticComparison comparison => comparison.Left.Member is not null || collections.Contains(comparison.Left.Property),
        SemanticLogicalCondition logical => UsesMembership(logical.Left, collections) || UsesMembership(logical.Right, collections),
        _ => false
    };

    static bool UsesQueryFilters(SemanticFeature feature) => feature.Slices.Any(slice => slice.Queries.Any(query => !query.Filters.IsDefaultOrEmpty)) || feature.Features.Any(UsesQueryFilters);

    static bool UsesMatchingQueryFilters(SemanticFeature feature) => feature.Slices.Any(slice => slice.Queries.Any(query => query.Filters.Any(filter => filter.Match is not null))) || feature.Features.Any(UsesMatchingQueryFilters);

    static void ValidateQueryFilterVersion(SemanticApplication application, SemanticVersion version)
    {
        var uses = UsesQueryFilters(application);
        if (uses && !version.IsAtLeast(SemanticVersion.V14)) throw new InvalidSemanticContract("Query filters require ESM v14 or later.");
        if (!uses && version == SemanticVersion.V14) throw new InvalidSemanticContract("An ESM v14 model must use query filters.");
        var usesMatch = UsesMatchingQueryFilters(application);
        if (usesMatch && !version.IsAtLeast(SemanticVersion.V61)) throw new InvalidSemanticContract("Matching query filters require ESM v61 or later.");
        if (!usesMatch && version == SemanticVersion.V61) throw new InvalidSemanticContract("An ESM v61 model must use matching query filters.");
    }

    private sealed partial class ValidationContext
    {
        static bool IsMatchOperand(SemanticConditionOperand? operand) =>
            operand is { Property.IsSet: true, Value: null, Read: null, Clock: null, DateOf: false, CallerId: false, CallerUserName: false };

        void ValidateQueryFilters(SemanticKeyedQuery query, SemanticReadModel readModel)
        {
            RequireObjects(query.Filters, nameof(query.Filters), "query filter");
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var filter in query.Filters)
            {
                ValidateTypeReference(filter.Type);
                if (query.Cardinality != SemanticQueryCardinality.Many) throw new InvalidSemanticContract($"Query '{query.Name}' filter '{filter.Name}' requires a collection.");
                if (!names.Add(filter.Name) || filter.Name == query.Argument?.Name) throw new InvalidSemanticContract($"Query '{query.Name}' filter '{filter.Name}' has a duplicate argument name.");
                if (filter.Match is { } match) ValidateMatch(query, filter, match, readModel);
                else ValidateEqualityFilter(query, filter, readModel);
            }
        }

        void ValidateEqualityFilter(SemanticKeyedQuery query, SemanticQueryFilter filter, SemanticReadModel readModel)
        {
            var property = readModel.Properties.SingleOrDefault(property => property.Id == filter.Property);
            if (property is null || property.Name != filter.Name) throw new InvalidSemanticContract($"Query '{query.Name}' filter '{filter.Name}' requires a same-named property.");
            if (filter.Type.IsCollection || property.Type.IsCollection || property.Type.Kind is not (SemanticTypeReferenceKind.Primitive or SemanticTypeReferenceKind.Concept)) throw new InvalidSemanticContract($"Query '{query.Name}' filter '{filter.Name}' requires a primitive, concept or enum scalar property.");
            if (!SameValueType(filter.Type, property.Type)) throw new InvalidSemanticContract($"Query '{query.Name}' filter '{filter.Name}' must have the property type, ignoring optionality.");
        }

        void ValidateMatch(SemanticKeyedQuery query, SemanticQueryFilter filter, SemanticCondition match, SemanticReadModel readModel)
        {
            if (filter.Property.IsSet || !ValidMatch(match, filter, readModel))
                throw new InvalidSemanticContract($"Query '{query.Name}' filter '{filter.Name}' has an invalid matching condition or type.");
        }

        bool ValidMatch(SemanticCondition condition, SemanticQueryFilter filter, SemanticReadModel readModel) => condition switch
        {
            SemanticLogicalCondition { Operator: SemanticLogicalOperator.And or SemanticLogicalOperator.Or } logical =>
                ValidMatch(logical.Left, filter, readModel) && ValidMatch(logical.Right, filter, readModel),
            SemanticComparison { Operator: SemanticComparisonOperator.Contains or SemanticComparisonOperator.StartsWith } comparison =>
                IsMatchOperand(comparison.Left) && IsMatchOperand(comparison.Right) && comparison.Right.Property == filter.Id &&
                comparison.Right.Member is null && readModel.Properties.SingleOrDefault(property => property.Id == comparison.Left.Property) is { } subject &&
                (subject.Type.IsCollection ? ValidMembership(comparison, subject.Type, filter.Type) :
                    comparison.Left.Member is null && IsMatchingText(subject.Type) && IsMatchingText(filter.Type)),
            _ => false
        };

        bool ValidMembership(SemanticComparison comparison, SemanticTypeReference collection, SemanticTypeReference filter)
        {
            if (comparison.Operator != SemanticComparisonOperator.Contains || collection.IsOptional || filter.IsCollection ||
                filter.Kind is not (SemanticTypeReferenceKind.Primitive or SemanticTypeReferenceKind.Concept))
            {
                return false;
            }

            if (comparison.Left.Member is not { } member) return SameValueType(collection with { IsCollection = false }, filter);
            return collection.Kind == SemanticTypeReferenceKind.CompositeType && _types.TryGetValue(collection.Target, out var type) &&
                type.Properties.SingleOrDefault(property => property.Id == member) is { } property && SameValueType(property.Type, filter);
        }

        bool IsMatchingText(SemanticTypeReference type) => !type.IsCollection && UnderlyingPrimitive(type) == SemanticPrimitiveType.Text &&
            (type.Kind == SemanticTypeReferenceKind.Primitive || (_concepts.TryGetValue(type.Target, out var concept) && concept.Values.IsDefaultOrEmpty));
    }
}
