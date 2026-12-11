// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        static SemanticCondition Conjoin(SemanticCondition[] conditions, int start, int count)
        {
            if (count == 1) return conditions[start];
            var half = count / 2;
            return new SemanticLogicalCondition(Conjoin(conditions, start, half), SemanticLogicalOperator.And, Conjoin(conditions, start + half, count - half));
        }

        SemanticCondition? BindQueryRowFilters(QuerySyntax query, BoundReadModel readModel)
        {
            var conditions = query.RowFilters.Select(filter => BindToneCondition(filter.Condition, readModel.Properties, fixedFilter: true)).OfType<SemanticCondition>().ToArray();
            return conditions.Length == 0 ? null : Conjoin(conditions, 0, conditions.Length);
        }
    }
}
