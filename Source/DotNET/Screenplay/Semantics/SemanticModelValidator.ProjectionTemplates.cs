// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    internal static bool UsesProjectionTemplates(SemanticApplication application) => application.Modules
        .SelectMany(module => module.Features).SelectMany(Slices).SelectMany(slice => slice.Projections)
        .Any(projection => HasTemplates(projection.Scope));

    static bool HasTemplates(SemanticProjectionScope? scope) => scope is not null &&
        (scope.From.Any(from => HasTemplate(from.Mappings)) || scope.Joins.Any(join => HasTemplate(join.Mappings)) ||
            scope.Children.Any(child => HasTemplates(child.Scope)) || scope.Nested.Any(nested => HasTemplates(nested.Scope)));

    static bool HasTemplate(IEnumerable<SemanticProjectionMapping> mappings) => mappings.Any(mapping => mapping.Source is SemanticProjectionTemplate);

    private sealed partial class ValidationContext
    {
        void ValidateProjectionTemplate(SemanticProjectionTemplate template, SemanticTypeReference target, Dictionary<SemanticId, SemanticProperty>? sources)
        {
            if (!_semanticVersion.IsAtLeast(SemanticVersion.V68) || template.Kind != SemanticProjectionValueKind.Template)
                throw new InvalidSemanticContract("Projection templates require ESM v68 or later and the template discriminator.");
            if (sources is null || target.IsCollection || UnderlyingPrimitive(target) != SemanticPrimitiveType.Text)
                throw new InvalidSemanticContract("A projection template assigns scalar text from a single event contract.");
            RequireObjects(template.Parts, nameof(template.Parts), "projection template part");
            if (template.Parts.IsEmpty) throw new InvalidSemanticContract("A projection template needs at least one part.");
            foreach (var part in template.Parts)
            {
                ValidateProjectionTemplatePart(part, sources);
            }
        }

        void ValidateProjectionTemplatePart(SemanticProjectionTemplatePart part, Dictionary<SemanticId, SemanticProperty> sources)
        {
            if (part is { Text: { } text, Value: null } && !text.Contains('`')) return;
            if (part is { Text: null, Value: SemanticProjectionEventProperty or SemanticProjectionEventContextValue or SemanticProjectionEventSourceIdentity })
            {
                var type = ResolveProjectionValue(part.Value, sources, out var untyped);
                if (untyped || (type is { IsCollection: false } && UnderlyingPrimitive(type) != SemanticPrimitiveType.Unknown)) return;
            }

            throw new InvalidSemanticContract("A projection template part is either text without backticks or a scalar event value.");
        }
    }
}
