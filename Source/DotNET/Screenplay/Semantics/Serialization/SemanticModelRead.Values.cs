// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    internal static SemanticExpression Expression(ref Utf8JsonReader reader) => Expression(ref reader, 0);

    internal static SemanticExpression Expression(ref Utf8JsonReader reader, uint schemaVersion, bool possibleEventDestination = false)
    {
        var state = new ExpressionState(schemaVersion, possibleEventDestination);
        ExpressionState.Fields.Read(ref reader, state);
        return state.Build();
    }

    internal static SemanticValue Value(ref Utf8JsonReader reader) => ReadValue(ref reader, false);

    internal static SemanticValue ValueElement(ref Utf8JsonReader reader)
    {
        Object(ref reader, "semantic array element");
        return Value(ref reader);
    }

    internal static SemanticExpression? NullableExpression(ref Utf8JsonReader reader, string name) =>
        NullableObject(ref reader, name, Expression);

    internal static SemanticValue? NullableValue(ref Utf8JsonReader reader, string name) =>
        NullableObject(ref reader, name, Value);

    internal static SemanticInvocationValueExpression InvocationValue(string member, SemanticTypeReference type)
    {
        var dot = member.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? new(member, string.Empty, type) : new(member[..dot], member[(dot + 1)..], type);
    }

    static SemanticValue LosslessScalarValue(ref Utf8JsonReader reader) => ReadValue(ref reader, true);

    static SemanticValue ReadValue(ref Utf8JsonReader reader, bool losslessNumber)
    {
        var state = new ValueState(losslessNumber);
        ValueState.Fields.Read(ref reader, state);
        return state.Build();
    }

    static decimal LosslessNumber(ref Utf8JsonReader reader, string property)
    {
        RequiredRead(ref reader, property);
        if (reader.TokenType != JsonTokenType.Number ||
            !Syntax.ExactNumber.TryParse(Encoding.UTF8.GetString(reader.ValueSpan), out var number))
        {
            throw Malformed(property, "a losslessly representable decimal number");
        }

        return number.Value;
    }

    sealed class ExpressionState(uint schemaVersion, bool possibleEventDestination) : ReadState(schemaVersion)
    {
        public static readonly FieldTable<ExpressionState> Fields = new FieldTable<ExpressionState>("expression")
            .Add("kind", (ref Utf8JsonReader reader, ExpressionState state, string property) => state.ReadKind(String(ref reader, property)))
            .Add("value", (ref Utf8JsonReader reader, ExpressionState state, string property) => state.ReadValue(ref reader, property))
            .Add("root", (ref Utf8JsonReader reader, ExpressionState state, string property) => state.Root = ParseExpressionRoot(String(ref reader, property)))
            .Add("source", (ref Utf8JsonReader reader, ExpressionState state, string property) => state.Source = ParseExpressionSource(String(ref reader, property)))
            .Add("target", (ref Utf8JsonReader reader, ExpressionState state, string property) => state.ReadTarget(ref reader, property))
            .Add("contextValue", (ref Utf8JsonReader reader, ExpressionState state, string property) => state.ContextValue = ParseContextValue(String(ref reader, property)))
            .Add("type", (ref Utf8JsonReader reader, ExpressionState state, string property) => state.Type = Nested(ref reader, TypeReference, property))
            .Add("member", (ref Utf8JsonReader reader, ExpressionState state, string property) => state.Member = String(ref reader, property))
            .Add("read", LanguageVersion.V25.Major, (ref Utf8JsonReader reader, ExpressionState state, string property) => state.Read = String(ref reader, property))
            .Add("property", LanguageVersion.V25.Major, (ref Utf8JsonReader reader, ExpressionState state, string property) => state.ReadProperty = Identifier(ref reader, property))
            .Add("clock", LanguageVersion.V62.Major, (ref Utf8JsonReader reader, ExpressionState state, string property) => state.Clock = Nested(ref reader, (ref Utf8JsonReader item) => ClockOperand(ref item, state.SchemaVersion), property))
            .Add("detail", LanguageVersion.V81.Major, (ref Utf8JsonReader reader, ExpressionState state, string property) => state.Detail = String(ref reader, property));

        public SemanticExpressionKind? Kind { get; set; }

        public SemanticValue? Content { get; set; }

        public bool ContentRead { get; set; }

        public SemanticExpressionRootKind? Root { get; set; }

        public SemanticExpressionSourceKind? Source { get; set; }

        public SemanticId Target { get; set; }

        public bool TargetRead { get; set; }

        public SemanticEventContextValueKind? ContextValue { get; set; }

        public SemanticTypeReference? Type { get; set; }

        public string? Member { get; set; }

        public string? Read { get; set; }

        public SemanticId ReadProperty { get; set; }

        public SemanticClockOperand? Clock { get; set; }

        public string? Detail { get; set; }

        bool IsOneOfShape => Clock is null && possibleEventDestination && Read is null && ReadProperty.IsSet && !ContentRead && Root is null && Source is null && !TargetRead && ContextValue is null && Type is null && Member is null;

        bool HasNoReadPath => Read is null && !ReadProperty.IsSet;

        bool HasNoResolvedTarget => Root is null && Source is null && !TargetRead;

        bool IsValueShape => ContentRead && Content is not null && Root is null && Source is null && !TargetRead && Member is null;

        bool IsResolvedShape => !ContentRead && Root is not null && Source is not null && TargetRead && Target.IsSet && Type is null && ContextValue is null && Member is null;

        bool IsEventContextShape => !ContentRead && Root is null && Source is null && !TargetRead && ContextValue is not null && Type is not null && Member is null;

        public void ReadKind(string value)
        {
            Kind = ParseExpressionKind(value);
            if (Kind == SemanticExpressionKind.IdentityDetail && SchemaVersion < LanguageVersion.V81.Major)
                throw Malformed("expression kind", "identityDetail requires schema v81");
            if (Kind == SemanticExpressionKind.Clock && SchemaVersion < LanguageVersion.V62.Major)
                throw Malformed("expression kind", "clock requires schema v62");
            if (Kind == SemanticExpressionKind.ReadPath && SchemaVersion < LanguageVersion.V25.Major)
                throw Malformed("expression kind", "readPath requires schema v25");
            if (Kind == SemanticExpressionKind.OneOf && SchemaVersion < LanguageVersion.V35.Major)
                throw Malformed("expression kind", "oneOf requires schema v35");
            if (Kind == SemanticExpressionKind.OneOf && !possibleEventDestination)
                throw Malformed("expression kind", "oneOf requires a possible-event destination");
        }

        public void ReadValue(ref Utf8JsonReader reader, string property)
        {
            ContentRead = true;
            Content = Nested(ref reader, Value, property);
        }

        public void ReadTarget(ref Utf8JsonReader reader, string property)
        {
            TargetRead = true;
            Target = Identifier(ref reader, property);
        }

        public SemanticExpression Build() => Kind switch
        {
            SemanticExpressionKind.IdentityDetail => BuildIdentityDetail(),
            _ when Detail is not null => throw Malformed("expression", "one exact expression variant"),
            SemanticExpressionKind.OneOf => BuildOneOf(),
            _ => BuildScalar()
        };

        SemanticIdentityDetailExpression BuildIdentityDetail() =>
            Detail is { Length: > 0 } && Clock is null && Read is null && (!ReadProperty.IsSet || SchemaVersion >= EsmSchemaV91Support.Language.Major) && HasNoResolvedTarget && !ContentRead && ContextValue is null && Type is not null && Member is null
                ? new(Detail, Type) { Member = ReadProperty.IsSet ? ReadProperty : null }
                : throw Malformed("expression", "one exact expression variant");

        SemanticOneOfExpression BuildOneOf() => IsOneOfShape ? new SemanticOneOfExpression(ReadProperty) : throw Malformed("expression", "one exact expression variant");

        SemanticExpression BuildScalar() => Clock is { } operand ? BuildClock(operand) : BuildOrdinaryScalar();

        SemanticClockExpression BuildClock(SemanticClockOperand operand) => Kind == SemanticExpressionKind.Clock && HasNoReadPath && HasNoResolvedTarget && !ContentRead && ContextValue is null && Type is not null && Member is null
            ? new SemanticClockExpression(operand, Type)
            : throw Malformed("expression", "one exact expression variant");

        SemanticExpression BuildOrdinaryScalar() => Kind switch
        {
            SemanticExpressionKind.Value when IsValueShape && HasNoReadPath => new SemanticValueExpression(Content!),
            SemanticExpressionKind.Resolved when IsResolvedShape && HasNoReadPath => new SemanticResolvedExpression(Root!.Value, Source!.Value, Target),
            SemanticExpressionKind.EventContext when IsEventContextShape && HasNoReadPath => new SemanticEventContextExpression(ContextValue!.Value, Type!),
            SemanticExpressionKind.InvocationValue when HasNoReadPath && !ContentRead && Root is null && Source is null && !TargetRead && ContextValue is null && Type is not null && Member is not null => InvocationValue(Member, Type),
            SemanticExpressionKind.Refusal when HasNoReadPath && !ContentRead && Root is null && Source is null && !TargetRead && ContextValue is null && Type is not null && Member is not null => new SemanticRefusalExpression(Member, Type),
            SemanticExpressionKind.ReadPath when Read is not null && ReadProperty.IsSet && !ContentRead && Root is null && Source is null && !TargetRead && ContextValue is null && Type is null && Member is null => new SemanticReadPathExpression(Read, ReadProperty),
            _ => throw Malformed("expression", "one exact expression variant")
        };
    }

    sealed class ValueState(bool losslessNumber) : ReadState(0)
    {
        public static readonly FieldTable<ValueState> Fields = new FieldTable<ValueState>("value")
            .Add("kind", (ref Utf8JsonReader reader, ValueState state, string property) => state.Kind = ParseValueKind(String(ref reader, property)))
            .Add("value", (ref Utf8JsonReader reader, ValueState state, string property) => state.ReadScalar(ref reader, property))
            .Add("values", (ref Utf8JsonReader reader, ValueState state, string property) => state.ReadItems(ref reader, property))
            .Add("properties", (ref Utf8JsonReader reader, ValueState state, string property) => state.ReadMembers(ref reader, property));

        public SemanticValueKind? Kind { get; set; }

        public SemanticValue? Scalar { get; set; }

        public bool ScalarRead { get; set; }

        public ImmutableArray<SemanticValue> Items { get; set; }

        public bool ItemsRead { get; set; }

        public ImmutableArray<SemanticPropertyValue> Members { get; set; }

        public bool MembersRead { get; set; }

        bool IsNullShape => !ScalarRead && !ItemsRead && !MembersRead;

        bool IsScalarShape => ScalarRead && Scalar is not null && !ItemsRead && !MembersRead;

        bool IsArrayShape => !ScalarRead && ItemsRead && !MembersRead;

        bool IsCompositeShape => !ScalarRead && !ItemsRead && MembersRead;

        public void ReadScalar(ref Utf8JsonReader reader, string property)
        {
            ScalarRead = true;
            Scalar = Kind switch
            {
                SemanticValueKind.Text => new SemanticTextValue(String(ref reader, property)),
                SemanticValueKind.Number => new SemanticNumberValue(losslessNumber ? LosslessNumber(ref reader, property) : Decimal(ref reader, property)),
                SemanticValueKind.Boolean => new SemanticBooleanValue(Boolean(ref reader, property)),
                _ => throw Malformed("value", "a kind discriminator before its typed value")
            };
        }

        public void ReadItems(ref Utf8JsonReader reader, string property)
        {
            if (Kind != SemanticValueKind.Array)
            {
                throw Malformed("value", "an array kind discriminator before its values");
            }

            ItemsRead = true;
            Items = Array(ref reader, ValueElement, property);
        }

        public void ReadMembers(ref Utf8JsonReader reader, string property)
        {
            if (Kind != SemanticValueKind.Composite)
            {
                throw Malformed("value", "an object kind discriminator before its properties");
            }

            MembersRead = true;
            Members = Array(ref reader, PropertyValue, property);
        }

        public SemanticValue Build() => Kind switch
        {
            SemanticValueKind.Null when IsNullShape => SemanticValue.Null,
            SemanticValueKind.Text or SemanticValueKind.Number or SemanticValueKind.Boolean when IsScalarShape => Scalar!,
            SemanticValueKind.Array when IsArrayShape => new SemanticArrayValue(Items),
            SemanticValueKind.Composite when IsCompositeShape => new SemanticCompositeValue(Members),
            _ => throw Malformed("value", "one exact value variant")
        };
    }
}
#pragma warning restore IDE0350
