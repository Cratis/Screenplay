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
        static char? ValidateTemplatePartBoundary(SemanticProjectionTemplatePart part, char? previousTextEnd)
        {
            if (part.Text is { } text)
            {
                if (previousTextEnd == '$' && text.StartsWith('{'))
                    throw new InvalidSemanticContract("Adjacent template text parts cannot form an interpolation opener.");
                return text.Length == 0 ? previousTextEnd : text[^1];
            }

            if (previousTextEnd == '\\')
                throw new InvalidSemanticContract("A template hole cannot follow a backslash.");
            return null;
        }

        void ValidateProjectionTemplate(SemanticProjectionTemplate template, SemanticTypeReference target, Dictionary<SemanticId, SemanticProperty>? sources)
        {
            if (!_semanticVersion.IsAtLeast(SemanticVersion.V68) || template.Kind != SemanticProjectionValueKind.Template)
                throw new InvalidSemanticContract("Projection templates require ESM v68 or later and the template discriminator.");
            if (sources is null || !IsProjectionTemplateTarget(target))
                throw new InvalidSemanticContract("A projection template assigns scalar text from a single event contract.");
            RequireObjects(template.Parts, nameof(template.Parts), "projection template part");
            if (template.Parts.IsEmpty) throw new InvalidSemanticContract("A projection template needs at least one part.");
            char? previousTextEnd = null;
            foreach (var part in template.Parts)
            {
                ValidateProjectionTemplatePart(part, sources);
                previousTextEnd = ValidateTemplatePartBoundary(part, previousTextEnd);
            }
        }

        bool IsProjectionTemplateTarget(SemanticTypeReference target) =>
            !target.IsCollection && UnderlyingPrimitive(target) == SemanticPrimitiveType.Text && !IsEnumeration(target);

        void ValidateProjectionTemplatePart(SemanticProjectionTemplatePart part, Dictionary<SemanticId, SemanticProperty> sources)
        {
            if (part is { Text: { } text, Value: null } && ProjectionTemplateAdmission.AdmitsText(text)) return;
            if (part is { Text: null, Value: SemanticProjectionEventProperty or SemanticProjectionEventContextValue or SemanticProjectionEventSourceIdentity })
            {
                var type = ResolveProjectionValue(part.Value, sources, out var untyped, inTemplate: true);
                if (untyped || (type is { IsCollection: false } && ProjectionTemplateAdmission.AdmitsPrimitive(UnderlyingPrimitive(type)))) return;
            }

            throw new InvalidSemanticContract("A projection template part must be literal text without backticks or interpolation openers, or an admitted scalar event or context value other than a date-time.");
        }
    }
}
