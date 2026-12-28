// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics;

static class SemanticValueRules
{
    internal static bool ValidProperties(ImmutableArray<SemanticPropertyValue> properties) =>
        !properties.IsDefault &&
        properties.All(_ => _ is { TargetProperty.IsSet: true, Value: not null }) &&
        properties.Select(_ => _.TargetProperty).Distinct().Count() == properties.Length;

    internal static bool ValidateText(string value, SemanticPrimitiveType primitive) => primitive switch
    {
        SemanticPrimitiveType.Text => true,
        SemanticPrimitiveType.Uuid => Guid.TryParseExact(value, "D", out var uuid) && uuid.ToString("D", CultureInfo.InvariantCulture) == value,
        SemanticPrimitiveType.Date => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
        SemanticPrimitiveType.DateTime => DateTimeOffset.TryParseExact(value, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _),
        SemanticPrimitiveType.Time => SemanticTimeOfDay.IsCanonical(value),
        _ => false
    };

    internal static bool AreEqual(SemanticValue left, SemanticValue right) => (left, right) switch
    {
        (SemanticNullValue, SemanticNullValue) => true,
        (SemanticTextValue leftText, SemanticTextValue rightText) =>
            string.Equals(leftText.Value, rightText.Value, StringComparison.Ordinal),
        (SemanticNumberValue leftNumber, SemanticNumberValue rightNumber) => leftNumber.Value == rightNumber.Value,
        (SemanticBooleanValue leftBoolean, SemanticBooleanValue rightBoolean) => leftBoolean.Value == rightBoolean.Value,
        (SemanticArrayValue leftArray, SemanticArrayValue rightArray) =>
            leftArray.Values.Length == rightArray.Values.Length &&
            leftArray.Values.Zip(rightArray.Values).All(_ => AreEqual(_.First, _.Second)),
        (SemanticCompositeValue leftObject, SemanticCompositeValue rightObject) =>
            leftObject.Properties.Length == rightObject.Properties.Length &&
            leftObject.Properties.All(leftProperty => rightObject.Properties.Any(rightProperty =>
                leftProperty.TargetProperty == rightProperty.TargetProperty && AreEqual(leftProperty.Value, rightProperty.Value))),
        _ => false
    };

    // v6 capture text operations use the same numeric grammar as semantic serialization. Other versions' text
    // behavior is not promoted to a new numeric mode.
    internal static string CaptureText(SemanticValue? value) => value is SemanticNumberValue number
        ? CanonicalJson.DecimalText(number.Value)
        : Text(value);

    // The legacy text representation of a scalar.
    internal static string Text(SemanticValue? value) => value switch
    {
        SemanticTextValue text => text.Value,
        SemanticNumberValue number => number.Value.ToString(CultureInfo.InvariantCulture),
        SemanticBooleanValue boolean => boolean.Value ? "true" : "false",
        _ => string.Empty
    };

    internal static InvalidSemanticContract Malformed() => new("A semantic value variant is malformed or unknown.");
}

sealed class SemanticValueValidator(
    IReadOnlyDictionary<SemanticId, SemanticConcept> concepts,
    IReadOnlyDictionary<SemanticId, SemanticCompositeType> types,
    bool memoize = false)
{
    const string SpecificationEventSource = "specification event source";

    readonly HashSet<ValidatedComposite>? _validated = memoize ? [] : null;

    public void Validate(SemanticValue value, SemanticTypeReference target, string description) =>
        Validate(value, target, new(description), 0);

    public void ValidateProperty(SemanticValue value, SemanticProperty property, string owner) =>
        Validate(value, property.Type, new($"{owner} property '{property.Name}'", property.Name), 0);

    public void ValidateSpecificationEventSource(SemanticValue value, SemanticTypeReference target, string? eventName) =>
        Validate(value, target, new(SpecificationEventSource, EventName: eventName), 0);

    public void ValidateVariant(SemanticValue value) => ValidateVariant(value, 0);

    public string DescribeType(SemanticTypeReference type) => SemanticTypeDisplay.Describe(
        type,
        id => concepts.GetValueOrDefault(id)?.Name,
        id => types.GetValueOrDefault(id)?.Name);

    public string EventSourceTypeRequirement(SemanticTypeReference? requiredType) => requiredType is null
        ? "A specification event source must have the required scalar destination type."
        : $"A specification event source must be a single '{DescribeType(requiredType)}' value; write 'for' with one value of that type.";

    public string EventSourceMismatch(SemanticTypeReference requiredType, string eventName, string found) =>
        $"The event source of '{eventName}' must be a single '{DescribeType(requiredType)}' value, but found {found}; write 'for' with one value of that type.";

    public SemanticTypeReference? TypeOf(SemanticValue value)
    {
        ValidateVariant(value);
        return value switch
        {
            SemanticNullValue => null,
            SemanticTextValue => SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Text),
            SemanticNumberValue => SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.DecimalNumber),
            SemanticBooleanValue => SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Boolean),
            SemanticArrayValue or SemanticCompositeValue => throw new InvalidSemanticContract("A collection or composite literal requires a declared target type."),
            _ => throw SemanticValueRules.Malformed()
        };
    }

    static bool IsScalarType(SemanticTypeReference target) =>
        !target.IsCollection && target.Kind is SemanticTypeReferenceKind.Primitive or SemanticTypeReferenceKind.Concept;

    void Validate(SemanticValue value, SemanticTypeReference target, SemanticValueLocation location, int depth)
    {
        if (value is SemanticCompositeValue composite && _validated?.Contains(new(composite, target, depth)) == true)
        {
            return;
        }

        ValidateNode(value, depth);
        if (value is SemanticNullValue)
        {
            if (!target.IsOptional) throw RequiredValueMismatch(target, location);
            return;
        }

        if (target.IsCollection)
        {
            if (value is not SemanticArrayValue array)
            {
                throw new InvalidSemanticContract($"A scalar {location.Description} is incompatible with a collection target.");
            }

            var elementType = target with { IsCollection = false, IsOptional = false };
            var elementLocation = location with { Description = $"element of {location.Description}" };
            foreach (var element in array.Values)
            {
                Validate(element, elementType, elementLocation, depth + 1);
            }

            return;
        }

        if (value is SemanticArrayValue)
        {
            throw new InvalidSemanticContract($"A collection {location.Description} is incompatible with a scalar target.");
        }

        if (target.Kind == SemanticTypeReferenceKind.CompositeType)
        {
            ValidateObject(value, target, location, depth);
            return;
        }

        ValidateScalar(value, target, location);
    }

    void ValidateScalar(SemanticValue value, SemanticTypeReference target, SemanticValueLocation location)
    {
        var primitive = UnderlyingPrimitive(target);
        var compatible = value switch
        {
            SemanticTextValue text => SemanticValueRules.ValidateText(text.Value, primitive),
            SemanticNumberValue number => primitive == SemanticPrimitiveType.DecimalNumber ||
                (primitive == SemanticPrimitiveType.WholeNumber && decimal.Truncate(number.Value) == number.Value),
            SemanticBooleanValue => primitive == SemanticPrimitiveType.Boolean,
            _ => false
        };
        if (!compatible)
        {
            if (location.Member is not null) throw PropertyMismatch(value, target, location, primitive);
            throw new InvalidSemanticContract(location.Description == SpecificationEventSource
                ? EventSourceValueMismatch(value, target, location)
                : $"A {location.Description} is incompatible with its target type.");
        }

        if (target.Kind == SemanticTypeReferenceKind.Concept &&
            concepts[target.Target].Values is { IsEmpty: false } declaredValues &&
            (value is not SemanticTextValue enumeratedText || !declaredValues.Contains(enumeratedText.Value, StringComparer.Ordinal)))
        {
            if (location.Member is not null) throw PropertyMismatch(value, target, location, primitive);
            throw new InvalidSemanticContract($"A {location.Description} targets an enumeration concept but is not a declared value.");
        }
    }

    string EventSourceValueMismatch(SemanticValue value, SemanticTypeReference target, SemanticValueLocation location) => location.EventName is { } eventName
        ? EventSourceMismatch(target, eventName, SemanticPropertyTypeMismatch.Received(value, target.Kind == SemanticTypeReferenceKind.Concept ? concepts.GetValueOrDefault(target.Target) : null))
        : EventSourceTypeRequirement(target);

    InvalidSemanticContract RequiredValueMismatch(SemanticTypeReference target, SemanticValueLocation location) =>
        location.Member is not null && IsScalarType(target)
            ? PropertyMismatch(SemanticValue.Null, target, location, UnderlyingPrimitive(target))
            : new($"A null {location.Description} is incompatible with a required target.");

    InvalidSemanticContract PropertyMismatch(SemanticValue value, SemanticTypeReference target, SemanticValueLocation location, SemanticPrimitiveType primitive) =>
        SemanticPropertyTypeMismatch.Create(location, value, primitive, target.Kind == SemanticTypeReferenceKind.Concept ? concepts.GetValueOrDefault(target.Target) : null);

    void ValidateObject(
        SemanticValue value,
        SemanticTypeReference target,
        SemanticValueLocation location,
        int depth)
    {
        if (value is not SemanticCompositeValue objectValue || !types.TryGetValue(target.Target, out var compositeType))
        {
            throw new InvalidSemanticContract($"A {location.Description} is incompatible with its composite target type.");
        }

        var declared = compositeType.Properties.ToDictionary(_ => _.Id);
        var assigned = new HashSet<SemanticId>();
        foreach (var propertyValue in objectValue.Properties)
        {
            if (!assigned.Add(propertyValue.TargetProperty))
            {
                throw new InvalidSemanticContract($"Composite value property '{propertyValue.TargetProperty}' is duplicated.");
            }

            if (!declared.TryGetValue(propertyValue.TargetProperty, out var property))
            {
                throw new InvalidSemanticContract($"Composite value property '{propertyValue.TargetProperty}' is unknown for '{compositeType.Name}'.");
            }

            Validate(
                propertyValue.Value,
                property.Type,
                location with { Description = $"property '{property.Name}' of {location.Description}" },
                depth + 1);
        }

        if (compositeType.Properties.Any(_ => !_.Type.IsOptional && !assigned.Contains(_.Id)))
        {
            throw new InvalidSemanticContract($"A {location.Description} is missing one or more required properties of '{compositeType.Name}'.");
        }

        _validated?.Add(new(objectValue, target, depth));
    }

    void ValidateVariant(SemanticValue value, int depth)
    {
        ValidateNode(value, depth);
        switch (value)
        {
            case SemanticArrayValue array:
                foreach (var element in array.Values)
                {
                    ValidateVariant(element, depth + 1);
                }

                break;
            case SemanticCompositeValue objectValue:
                foreach (var property in objectValue.Properties)
                {
                    ValidateVariant(property.Value, depth + 1);
                }

                break;
        }
    }

    void ValidateNode(SemanticValue? value, int depth)
    {
        if (depth >= CanonicalJson.MaximumDepth)
        {
            throw new InvalidSemanticContract($"A semantic value exceeds the canonical maximum depth of {CanonicalJson.MaximumDepth}.");
        }

        if (value is null || !Enum.IsDefined(value.Kind) || value.Kind == SemanticValueKind.Unknown)
        {
            throw SemanticValueRules.Malformed();
        }

        var valid = value switch
        {
            SemanticNullValue => value.Kind == SemanticValueKind.Null,
            SemanticTextValue textValue => value.Kind == SemanticValueKind.Text && textValue.Value is not null,
            SemanticNumberValue => value.Kind == SemanticValueKind.Number,
            SemanticBooleanValue => value.Kind == SemanticValueKind.Boolean,
            SemanticArrayValue array => value.Kind == SemanticValueKind.Array && !array.Values.IsDefault && array.Values.All(_ => _ is not null),
            SemanticCompositeValue objectValue => value.Kind == SemanticValueKind.Composite && SemanticValueRules.ValidProperties(objectValue.Properties),
            _ => false
        };
        if (!valid)
        {
            throw SemanticValueRules.Malformed();
        }

        if (value is SemanticTextValue text)
        {
            CanonicalJson.RequireNfc(text.Value, "semantic text value");
        }
    }

    SemanticPrimitiveType UnderlyingPrimitive(SemanticTypeReference type) => type.Kind switch
    {
        SemanticTypeReferenceKind.Primitive => type.Primitive,
        SemanticTypeReferenceKind.Concept when concepts.TryGetValue(type.Target, out var concept) => concept.Primitive,
        _ => SemanticPrimitiveType.Unknown
    };

    readonly record struct ValidatedComposite(SemanticCompositeValue Value, SemanticTypeReference Target, int Depth)
    {
        public bool Equals(ValidatedComposite other) =>
            ReferenceEquals(Value, other.Value) && Target == other.Target && Depth == other.Depth;

        public override int GetHashCode() => HashCode.Combine(RuntimeHelpers.GetHashCode(Value), Target, Depth);
    }
}
