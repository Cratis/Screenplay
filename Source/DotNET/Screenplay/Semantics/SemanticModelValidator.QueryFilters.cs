// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    internal static bool UsesQueryFilters(SemanticApplication application) => application.Modules.Any(module => module.Features.Any(UsesQueryFilters));

    internal static bool UsesMatchingQueryFilters(SemanticApplication application) => application.Modules.Any(module => module.Features.Any(UsesMatchingQueryFilters));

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
            operand is { Property.IsSet: true, Value: null, Read: null, Clock: null, DateOf: false, CallerId: false };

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
            if (filter.Property.IsSet || !IsMatchingText(filter.Type) || !ValidMatch(match, filter.Id, readModel))
                throw new InvalidSemanticContract($"Query '{query.Name}' filter '{filter.Name}' has an invalid matching condition or type.");
        }

        bool ValidMatch(SemanticCondition condition, SemanticId filter, SemanticReadModel readModel) => condition switch
        {
            SemanticLogicalCondition { Operator: SemanticLogicalOperator.And or SemanticLogicalOperator.Or } logical =>
                ValidMatch(logical.Left, filter, readModel) && ValidMatch(logical.Right, filter, readModel),
            SemanticComparison { Operator: SemanticComparisonOperator.Contains or SemanticComparisonOperator.StartsWith } comparison =>
                IsMatchOperand(comparison.Left) && IsMatchOperand(comparison.Right) && comparison.Right.Property == filter &&
                readModel.Properties.Any(property => property.Id == comparison.Left.Property && IsMatchingText(property.Type)),
            _ => false
        };

        bool IsMatchingText(SemanticTypeReference type) => !type.IsCollection && UnderlyingPrimitive(type) == SemanticPrimitiveType.Text &&
            (type.Kind == SemanticTypeReferenceKind.Primitive || (_concepts.TryGetValue(type.Target, out var concept) && concept.Values.IsDefaultOrEmpty));
    }
}
