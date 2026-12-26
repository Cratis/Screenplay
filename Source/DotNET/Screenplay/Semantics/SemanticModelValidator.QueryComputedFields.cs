// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    static void ValidateQueryComputedFieldVersion(SemanticApplication application, SemanticVersion version) =>
        ValidateFeatureVersion(
            EsmSchemaV91Support.UsesQueryComputedFields(application),
            version,
            EsmSchemaV91Support.Semantic,
            "An ESM v91 model must use a computed query field.",
            "Computed query fields require ESM v91 or later.");

    private sealed partial class ValidationContext
    {
        void ValidateQueryComputedFields(SemanticKeyedQuery query, SemanticReadModel readModel)
        {
            RequireObjects(query.ComputedFields, nameof(query.ComputedFields), "computed query field");
            if (query.ComputedFields.IsEmpty) return;

            var keyed = query.Argument is not null || !query.KeyParts.IsEmpty;
            if (query.Cardinality != SemanticQueryCardinality.Many && (query.Cardinality != SemanticQueryCardinality.ZeroOrOne || !keyed))
                throw new InvalidSemanticContract("Computed query fields require a collection query or a keyed query with an optional result.");

            var names = readModel.Properties.Select(property => property.Name).ToHashSet(StringComparer.Ordinal);
            if (query.Tones is { } tone) names.UnionWith([tone.Field, tone.ToneField]);
            foreach (var field in query.ComputedFields)
            {
                if (!IsToneField(field.Field)) throw new InvalidSemanticContract("A computed query field needs a valid field name.");
                if (!names.Add(field.Field)) throw new InvalidSemanticContract($"Computed query field '{field.Field}' conflicts with a read model field, tone or another computed field.");
                if (field.From.Property is null && field.To.Property is null)
                    throw new InvalidSemanticContract($"Computed query field '{field.Field}' needs at least one Date field; both operands cannot be 'today'.");
                ValidateDateOperand(field, field.From, readModel);
                ValidateDateOperand(field, field.To, readModel);
            }
        }

        void ValidateDateOperand(SemanticQueryComputedField field, SemanticQueryDateOperand operand, SemanticReadModel readModel)
        {
            if (operand.Property is not { } id) return;
            var property = readModel.Properties.SingleOrDefault(candidate => candidate.Id == id)
                ?? throw new InvalidSemanticContract($"Computed query field '{field.Field}' date operand '{id}' is unresolved.");
            if (property.Type.IsCollection || UnderlyingPrimitive(property.Type) != SemanticPrimitiveType.Date)
                throw new InvalidSemanticContract($"Computed query field '{field.Field}' needs a scalar Date field or 'today', not '{property.Name}'.");
        }
    }
}
