// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        ImmutableArray<SemanticQueryComputedField> BindQueryComputedFields(QuerySyntax query, BoundReadModel readModel)
        {
            var fields = ImmutableArray.CreateBuilder<SemanticQueryComputedField>();
            foreach (var field in query.ComputedFields)
            {
                var from = BindDateOperand(query, field, field.From, readModel);
                var to = BindDateOperand(query, field, field.To, readModel);
                if (from is not null && to is not null) fields.Add(new(field.Field, from, to));
            }
            return fields.ToImmutable();
        }

        SemanticQueryDateOperand? BindDateOperand(QuerySyntax query, QueryComputedFieldSyntax field, string operand, BoundReadModel readModel)
        {
            if (operand == "today") return new(null);
            if (readModel.Properties.TryGetValue(operand, out var property)) return new(property.Id);
            Error(DiagnosticCodes.InvalidSemanticBinding, $"Query '{query.Name}' computed field '{field.Field}' date '{operand}' is unresolved.", field.Location);
            return null;
        }
    }
}
