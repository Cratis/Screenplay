// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Text.Json;

namespace Cratis.Screenplay.Syntax.Serialization;

internal sealed class SyntaxMember(PropertyInfo property, ParameterInfo? parameter)
{
    internal PropertyInfo Property { get; } = property;

    internal ParameterInfo? Parameter { get; } = parameter;

    // The discriminator reserves "kind"; some AST records also have a structural Kind member.
    internal string Name { get; } = property.Name == "Kind" ? "syntaxKind" : JsonNamingPolicy.CamelCase.ConvertName(property.Name);

    internal Type Type { get; } = property.PropertyType;

    internal bool Nullable { get; } = new NullabilityInfoContext().Create(property).ReadState == NullabilityState.Nullable;

    internal Type? ElementType { get; } = CollectionElement(property.PropertyType);

    internal bool Required => Type != typeof(SourceOptions) && ElementType is null && !Nullable && Parameter?.HasDefaultValue != true &&
        !(Property.DeclaringType == typeof(ReadModelSyntax) && Property.Name == nameof(ReadModelSyntax.IsPassive)) &&
        !IsProjectionFlag &&
        !(Property.DeclaringType == typeof(ConceptAttributeSyntax) && Property.Name == nameof(ConceptAttributeSyntax.Criminal)) &&
        !(Property.DeclaringType == typeof(PropertySyntax) && (Property.Name == nameof(PropertySyntax.IsGenerated) || Property.Name == nameof(PropertySyntax.IsSubject) || Property.Name == nameof(PropertySyntax.IsKey))) &&
        !(Property.DeclaringType == typeof(Specifications.SpecificationSyntax) && Property.Name == nameof(Specifications.SpecificationSyntax.ThenNoEvents)) &&
        !(Property.DeclaringType == typeof(EventSyntax) &&
          (Property.Name == nameof(EventSyntax.Generation) || Property.Name == nameof(EventSyntax.HasGenerationMarker) || Property.Name == nameof(EventSyntax.Visibility))) &&
        !(Property.DeclaringType == typeof(ImportSyntax) && Property.Name == nameof(ImportSyntax.Visibility)) &&
        !IsOperationIdempotency &&
        !CompositionDefaults.IsOptional(Property);

    internal object? MissingValue
    {
        get
        {
            if (Type == typeof(SourceOptions)) return SourceOptions.Legacy;
            if (Property.DeclaringType == typeof(ReadModelSyntax) && Property.Name == nameof(ReadModelSyntax.IsPassive)) return false;
            if (IsProjectionFlag) return false;
            if (IsOperationIdempotency) return ServiceOperationIdempotency.Unspecified;
            if (Property.DeclaringType == typeof(ConceptSyntax) && Property.Name == nameof(ConceptSyntax.ValueNumbers)) return null;
            if (Property.DeclaringType == typeof(ConceptAttributeSyntax) && Property.Name == nameof(ConceptAttributeSyntax.Criminal)) return false;
            if (Property.DeclaringType == typeof(Specifications.SpecificationSyntax) && Property.Name == nameof(Specifications.SpecificationSyntax.ThenNoEvents)) return false;
            if (CompositionDefaults.IsOptional(Property)) return false;

            if (Property.DeclaringType == typeof(PolicyReferenceSyntax) && Property.Name == nameof(PolicyReferenceSyntax.Mappings)) return null;

            if (ElementType is not null)
            {
                return Array.CreateInstance(ElementType, 0);
            }

            if (Property.DeclaringType == typeof(PropertySyntax) && (Property.Name == nameof(PropertySyntax.IsGenerated) || Property.Name == nameof(PropertySyntax.IsSubject) || Property.Name == nameof(PropertySyntax.IsKey))) return false;

            if (Property.Name == nameof(EventSyntax.Visibility) && Property.DeclaringType is { } owner && (owner == typeof(EventSyntax) || owner == typeof(ImportSyntax))) return EventVisibility.Private;

            if (Property.DeclaringType == typeof(EventSyntax))
            {
                if (Property.Name == nameof(EventSyntax.Generation)) return 1u;
                if (Property.Name == nameof(EventSyntax.HasGenerationMarker)) return false;
            }

            return Parameter?.HasDefaultValue == true ? Parameter.DefaultValue : null;
        }
    }

    // Syntax written before an operation could say whether it is idempotent has no member, and reads as unspecified.
    bool IsOperationIdempotency => Property.DeclaringType == typeof(ServiceOperationSyntax) && Property.Name == nameof(ServiceOperationSyntax.Idempotency);

    bool IsProjectionFlag =>
        (Property.DeclaringType == typeof(Projections.FromSyntax) && Property.Name == nameof(Projections.FromSyntax.UpdateOnly)) ||
        (Property.DeclaringType == typeof(Projections.AllSyntax) && Property.Name == nameof(Projections.AllSyntax.IncludeUnmatchedJoins));

    internal static Type? CollectionElement(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>) ? type.GetGenericArguments()[0] : null;
}
