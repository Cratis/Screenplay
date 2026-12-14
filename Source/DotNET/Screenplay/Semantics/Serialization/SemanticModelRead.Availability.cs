// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

/// <summary>
/// Reads the audiences, availabilities, availability gates and provided values of ESM v53.
/// </summary>
internal static partial class SemanticModelRead
{
    internal static SemanticAudience Audience(ref Utf8JsonReader reader)
    {
        Object(ref reader, "audience");
        var seen = NewSeen();
        string? name = null;
        while (NextProperty(ref reader, seen, "audience") is { } property)
        {
            switch (property)
            {
                case "name": name = String(ref reader, property); break;
                default: throw Unknown(property, "audience");
            }
        }

        Required(!string.IsNullOrEmpty(name), "audience");
        return new(name!);
    }

    internal static SemanticRehearsal Rehearsal(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "rehearsal");
        var state = new RehearsalState(schemaVersion);
        RehearsalState.Fields.Read(ref reader, state);
        Required(!string.IsNullOrEmpty(state.Name) && !state.Grants.IsDefault && !state.Suspends.IsDefault, "rehearsal");
        return new(state.Name!, state.Grants, state.Suspends)
        {
            Description = state.Description,
            Availability = state.Availability.IsDefault ? [] : state.Availability,
            Policy = state.Policy,
            Overrides = state.Overrides
        };
    }

    internal static SemanticRehearsalOverrides RehearsalOverrides(ref Utf8JsonReader reader)
    {
        Object(ref reader, "rehearsal overrides");
        var state = new RehearsalOverridesState();
        RehearsalOverridesState.Fields.Read(ref reader, state);
        Required(state.Permission is not null && !state.Availability.IsDefaultOrEmpty, "rehearsal overrides");
        return new(state.Permission!.Value, state.Availability) { Policy = state.Policy };
    }

    internal static SemanticAvailabilityOverridePermission ReadOverridePermission(ref Utf8JsonReader reader, string property) => String(ref reader, property) switch
    {
        "narrow" => SemanticAvailabilityOverridePermission.Narrow,
        "widen" => SemanticAvailabilityOverridePermission.Widen,
        var other => throw new InvalidSemanticContract($"Unknown availability override permission '{other}'.")
    };

    internal static SemanticAvailability Availability(ref Utf8JsonReader reader)
    {
        Object(ref reader, "availability");
        var seen = NewSeen();
        string? name = null;
        ImmutableArray<SemanticAvailabilityRequirement> requirements = default;
        while (NextProperty(ref reader, seen, "availability") is { } property)
        {
            switch (property)
            {
                case "name": name = String(ref reader, property); break;
                case "requirements": requirements = Array(ref reader, AvailabilityRequirement, property); break;
                default: throw Unknown(property, "availability");
            }
        }

        Required(!string.IsNullOrEmpty(name) && !requirements.IsDefault, "availability");
        return new(name!, requirements);
    }

    internal static SemanticAvailabilityRequirement AvailabilityRequirement(ref Utf8JsonReader reader)
    {
        Object(ref reader, "availability requirement");
        var state = new AvailabilityRequirementState();
        AvailabilityRequirementState.Fields.Read(ref reader, state);
        return state.Build();
    }

    internal static SemanticAvailabilityCondition AvailabilityCondition(ref Utf8JsonReader reader)
    {
        Object(ref reader, "availability condition");
        var state = new AvailabilityConditionState();
        AvailabilityConditionState.Fields.Read(ref reader, state);
        return state.Build();
    }

    internal static SemanticContextOperand ContextOperand(ref Utf8JsonReader reader) => ReadContextOperand(ref reader, Value);

    internal static SemanticContextOperand IdentityQueryKey(ref Utf8JsonReader reader) => ReadContextOperand(ref reader, LosslessScalarValue);

    internal static SemanticProvidedValue ProvidedValue(ref Utf8JsonReader reader)
    {
        Object(ref reader, "provided value");
        var state = new ProvidedValueState();
        ProvidedValueState.Fields.Read(ref reader, state);
        return state.Build();
    }

    static SemanticContextOperand ReadContextOperand(ref Utf8JsonReader reader, ValueReader<SemanticValue> readValue)
    {
        Object(ref reader, "context operand");
        var seen = NewSeen();
        string? path = null;
        SemanticValue? value = null;
        while (NextProperty(ref reader, seen, "context operand") is { } property)
        {
            switch (property)
            {
                case "path": path = String(ref reader, property); break;
                case "value": value = Nested(ref reader, readValue, property); break;
                default: throw Unknown(property, "context operand");
            }
        }

        Required((path is not null) != (value is not null), "context operand");
        return new(path, value);
    }

    static SemanticProvideSource ProvideSource(ref Utf8JsonReader reader)
    {
        Object(ref reader, "provided value source");
        var state = new ProvideSourceState();
        ProvideSourceState.Fields.Read(ref reader, state);
        return state.Build();
    }

    static SemanticLogicalOperator ReadAvailabilityLogicalOperator(string op) => op == "and" ? SemanticLogicalOperator.And : SemanticLogicalOperator.Or;

    sealed class RehearsalState(uint schemaVersion) : ReadState(schemaVersion)
    {
        public static readonly FieldTable<RehearsalState> Fields = new FieldTable<RehearsalState>("rehearsal")
            .Add("name", (ref reader, state, property) => state.Name = String(ref reader, property))
            .Add("description", (ref reader, state, property) => state.Description = String(ref reader, property))
            .Add("available", LanguageVersion.V77.Major, (ref reader, state, property) => state.Availability = Array(ref reader, AvailabilityRequirement, property))
            .Add("policy", LanguageVersion.V77.Major, (ref reader, state, property) => state.Policy = String(ref reader, property))
            .Add("overrides", LanguageVersion.V77.Major, (ref reader, state, property) => state.Overrides = Nested(ref reader, RehearsalOverrides, property))
            .Add("grants", (ref reader, state, property) => state.Grants = StringArray(ref reader, property))
            .Add("suspends", (ref reader, state, property) => state.Suspends = StringArray(ref reader, property));

        public string? Name { get; private set; }

        public string? Description { get; private set; }

        public ImmutableArray<SemanticAvailabilityRequirement> Availability { get; private set; }

        public string? Policy { get; private set; }

        public SemanticRehearsalOverrides? Overrides { get; private set; }

        public ImmutableArray<string> Grants { get; private set; }

        public ImmutableArray<string> Suspends { get; private set; }
    }

    sealed class RehearsalOverridesState() : ReadState(0)
    {
        public static readonly FieldTable<RehearsalOverridesState> Fields = new FieldTable<RehearsalOverridesState>("rehearsal overrides")
            .Add("permission", (ref reader, state, property) => state.Permission = ReadOverridePermission(ref reader, property))
            .Add("available", (ref reader, state, property) => state.Availability = Array(ref reader, AvailabilityRequirement, property))
            .Add("policy", (ref reader, state, property) => state.Policy = String(ref reader, property));

        public SemanticAvailabilityOverridePermission? Permission { get; private set; }

        public ImmutableArray<SemanticAvailabilityRequirement> Availability { get; private set; }

        public string? Policy { get; private set; }
    }

    sealed class AvailabilityRequirementState() : ReadState(0)
    {
        public static readonly FieldTable<AvailabilityRequirementState> Fields = new FieldTable<AvailabilityRequirementState>("availability requirement")
            .Add("kind", (ref reader, state, property) => state.Kind = String(ref reader, property))
            .Add("audience", (ref reader, state, property) => state.Audience = String(ref reader, property))
            .Add("negated", (ref reader, state, property) => state.Negated = ReadNegated(ref reader, property))
            .Add("availability", (ref reader, state, property) => state.Availability = String(ref reader, property))
            .Add("operator", (ref reader, state, property) => state.Operator = String(ref reader, property))
            .Add("condition", (ref reader, state, property) => state.Condition = Nested(ref reader, AvailabilityCondition, property))
            .Add("left", (ref reader, state, property) => state.Left = Nested(ref reader, AvailabilityRequirement, property))
            .Add("right", (ref reader, state, property) => state.Right = Nested(ref reader, AvailabilityRequirement, property));

        public bool HasNoLogicalOperands => Operator is null && Left is null && Right is null;

        string? Kind { get; set; }

        string? Audience { get; set; }

        bool Negated { get; set; }

        string? Availability { get; set; }

        string? Operator { get; set; }

        SemanticAvailabilityCondition? Condition { get; set; }

        SemanticAvailabilityRequirement? Left { get; set; }

        SemanticAvailabilityRequirement? Right { get; set; }

        public SemanticAvailabilityRequirement Build() => this switch
        {
            { Kind: "audience", Audience: { Length: > 0 } audience, Availability: null, Condition: null, HasNoLogicalOperands: true } =>
                new SemanticAudienceRequirement(audience, Negated),
            { Kind: "availability", Negated: false, Availability: { Length: > 0 } availability, Audience: null, Condition: null, HasNoLogicalOperands: true } =>
                new SemanticAvailabilityReference(availability),
            { Kind: "condition", Negated: false, Condition: { } condition, Audience: null, Availability: null, HasNoLogicalOperands: true } =>
                new SemanticConditionRequirement(condition),
            { Kind: "logical", Negated: false, Operator: ("and" or "or") and var op, Left: { } left, Right: { } right, Audience: null, Availability: null, Condition: null } =>
                new SemanticLogicalAvailability(left, ReadAvailabilityLogicalOperator(op), right),
            _ => throw Malformed("availability requirement", "an audience, an availability, a condition or a logical requirement")
        };

        static bool ReadNegated(ref Utf8JsonReader reader, string property) => Boolean(ref reader, property)
            ? true
            : throw Malformed("availability requirement", "a negated audience written as true, or no negated member");
    }

    sealed class AvailabilityConditionState() : ReadState(0)
    {
        public static readonly FieldTable<AvailabilityConditionState> Fields = new FieldTable<AvailabilityConditionState>("availability condition")
            .Add("kind", (ref reader, state, property) => state.Kind = String(ref reader, property))
            .Add("path", (ref reader, state, property) => state.Path = String(ref reader, property))
            .Add("operator", (ref reader, state, property) => state.Operator = String(ref reader, property))
            .Add("operand", (ref reader, state, property) => state.Operand = Nested(ref reader, ContextOperand, property))
            .Add("left", (ref reader, state, property) => state.Left = Nested(ref reader, AvailabilityCondition, property))
            .Add("right", (ref reader, state, property) => state.Right = Nested(ref reader, AvailabilityCondition, property));

        string? Kind { get; set; }

        string? Path { get; set; }

        string? Operator { get; set; }

        SemanticContextOperand? Operand { get; set; }

        SemanticAvailabilityCondition? Left { get; set; }

        SemanticAvailabilityCondition? Right { get; set; }

        public SemanticAvailabilityCondition Build() => this switch
        {
            { Kind: "comparison", Path: { Length: > 0 } path, Operand: { } operand, Left: null, Right: null } =>
                new SemanticAvailabilityComparison(path, ReadComparisonOperator(Operator), operand),
            { Kind: ("and" or "or") and var kind, Left: { } left, Right: { } right, Path: null, Operator: null, Operand: null } =>
                new SemanticLogicalAvailabilityCondition(left, ReadAvailabilityLogicalOperator(kind), right),
            _ => throw Malformed("availability condition", "a comparison or a logical condition")
        };

        static SemanticComparisonOperator ReadComparisonOperator(string? op) => op switch
        {
            "==" => SemanticComparisonOperator.Equal,
            "!=" => SemanticComparisonOperator.NotEqual,
            ">" => SemanticComparisonOperator.GreaterThan,
            ">=" => SemanticComparisonOperator.GreaterThanOrEqual,
            "<" => SemanticComparisonOperator.LessThan,
            "<=" => SemanticComparisonOperator.LessThanOrEqual,
            _ => throw new InvalidSemanticContract("Unknown availability comparison operator.")
        };
    }

    sealed class ProvidedValueState() : ReadState(0)
    {
        public static readonly FieldTable<ProvidedValueState> Fields = new FieldTable<ProvidedValueState>("provided value")
            .Add("name", (ref reader, state, property) => state.Name = String(ref reader, property))
            .Add("type", (ref reader, state, property) => state.Type = Nested(ref reader, TypeReference, property))
            .Add("readModel", (ref reader, state, property) => state.ReadModel = Identifier(ref reader, property))
            .Add("optional", (ref reader, state, property) => state.Optional = Boolean(ref reader, property))
            .Add("collection", (ref reader, state, property) => state.Collection = Boolean(ref reader, property))
            .Add("source", (ref reader, state, property) => state.Source = Nested(ref reader, ProvideSource, property));

        string? Name { get; set; }

        SemanticTypeReference? Type { get; set; }

        SemanticId ReadModel { get; set; }

        bool Optional { get; set; }

        bool Collection { get; set; }

        SemanticProvideSource? Source { get; set; }

        public SemanticProvidedValue Build()
        {
            Required(!string.IsNullOrEmpty(Name) && Source is not null && (Type is not null) != ReadModel.IsSet, "provided value");
            return new(Name!, Source!) { Type = Type, ReadModel = ReadModel.IsSet ? ReadModel : null, Optional = Optional, Collection = Collection };
        }
    }

    sealed class ProvideSourceState() : ReadState(0)
    {
        public static readonly FieldTable<ProvideSourceState> Fields = new FieldTable<ProvideSourceState>("provided value source")
            .Add("kind", (ref reader, state, property) => state.Kind = String(ref reader, property))
            .Add("query", (ref reader, state, property) => state.Query = Identifier(ref reader, property))
            .Add("by", (ref reader, state, property) => state.By = Array(ref reader, ContextOperand, property))
            .Add("value", (ref reader, state, property) => state.Value = Nested(ref reader, ContextOperand, property))
            .Add("requirementId", (ref reader, state, property) => state.RequirementId = String(ref reader, property));

        public bool HasNoQuery => !Query.IsSet && By.IsEmpty;

        string? Kind { get; set; }

        SemanticId Query { get; set; }

        ImmutableArray<SemanticContextOperand> By { get; set; } = [];

        SemanticContextOperand? Value { get; set; }

        string? RequirementId { get; set; }

        public SemanticProvideSource Build() => this switch
        {
            { Kind: "query", Query.IsSet: true, Value: null, RequirementId: null } => new SemanticQueryProvideSource(Query, By),
            { Kind: "host", HasNoQuery: true, Value: null, RequirementId: null } => new SemanticHostProvideSource(),
            { Kind: "value", HasNoQuery: true, Value: { } value, RequirementId: null } => new SemanticValueProvideSource(value),
            { Kind: "code", HasNoQuery: true, Value: null, RequirementId: { Length: > 0 } requirementId } => new SemanticCodeProvideSource(requirementId),
            _ => throw Malformed("provided value source", "a query, host, value or code source")
        };
    }
}
