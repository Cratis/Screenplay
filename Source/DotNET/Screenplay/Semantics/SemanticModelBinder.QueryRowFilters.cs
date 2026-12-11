// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing;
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
            var conditions = new List<SemanticCondition>();
            foreach (var filter in query.RowFilters)
            {
                if (BindToneCondition(filter.Condition, readModel.Properties, fixedFilter: true) is not { } condition) return null;
                conditions.Add(condition);
            }
            return conditions.Count == 0 ? null : Conjoin([.. conditions], 0, conditions.Count);
        }

        bool ValidateRowFilterComparison(ComparisonConditionSyntax comparison, SemanticProperty? property)
        {
            if (comparison.Right is LiteralExpressionSyntax { Value: not (null or bool or double or string) })
            {
                Error(DiagnosticCodes.InvalidQueryRowFilter, "Query filter literal is not a portable value", comparison.Right.Location);
                return false;
            }

            var field = property is null ? null : CommandValidationSubject(property.Name, property.Type);
            if (QueryRowFilterValidator.CheckComparison(comparison, field is null ? null : (field.IsCollection, field.Primitive.ToString())) is not { } diagnostic)
                return true;

            Error(diagnostic.Code, diagnostic.Message, comparison.Location);
            return false;
        }
    }
}
