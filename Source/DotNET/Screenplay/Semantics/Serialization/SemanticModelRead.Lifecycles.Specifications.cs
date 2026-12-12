// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    static SemanticLifecycleSpecification LifecycleSpecification(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "lifecycle specification");
        var state = new LifecycleSpecificationReadState(schemaVersion);
        LifecycleSpecificationReadState.Fields.Read(ref reader, state);

        Required(state.Name is not null && !state.Given.IsDefault && !state.Outcomes.IsDefault && !state.Then.IsDefault, "lifecycle specification");
        return new(state.Name!, state.Given) { WhenAppended = state.WhenAppended, WhenStarted = state.WhenStarted, Outcomes = state.Outcomes, Then = state.Then };
    }

    static SemanticSpecificationEvent LifecycleEvent(ref Utf8JsonReader reader) => SpecificationEvent(ref reader, 36, false);

    static SemanticLifecycleOutcome LifecycleOutcome(ref Utf8JsonReader reader)
    {
        Object(ref reader, "lifecycle outcome");
        var seen = NewSeen();
        string? node = null;
        string? outlet = null;
        while (NextProperty(ref reader, seen, "lifecycle outcome") is { } property)
        {
            switch (property)
            {
                case "node": node = String(ref reader, property); break;
                case "outlet": outlet = String(ref reader, property); break;
                default: throw Unknown(property, "lifecycle outcome");
            }
        }

        Required(node is not null && outlet is not null, "lifecycle outcome");
        return new(node!, outlet!);
    }

    static SemanticLifecycleExpectation LifecycleExpectation(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "lifecycle expectation");
        var seen = NewSeen();
        SemanticLifecycleExpectationKind? kind = null;
        string? target = null;
        SemanticId command = default;
        while (NextProperty(ref reader, seen, "lifecycle expectation") is { } property)
        {
            switch (property)
            {
                case "kind":
                    kind = ParseLifecycleExpectationKind(String(ref reader, property), schemaVersion);
                    break;
                case "target": target = String(ref reader, property); break;
                case "command": command = SemanticId.Parse(String(ref reader, property)); break;
                default: throw Unknown(property, "lifecycle expectation");
            }
        }

        Required(kind is not null, "lifecycle expectation");
        return new(kind!.Value, target) { Command = command };
    }

    static SemanticLifecycleExpectationKind ParseLifecycleExpectationKind(string value, uint schemaVersion) => value switch
    {
        "state" => SemanticLifecycleExpectationKind.State,
        "sends" => SemanticLifecycleExpectationKind.Sends,
        "starts" => SemanticLifecycleExpectationKind.Starts,
        "completes" => SemanticLifecycleExpectationKind.Completes,
        "fails" => SemanticLifecycleExpectationKind.Fails,
        "waits" => SemanticLifecycleExpectationKind.Waits,
        "invokes" when schemaVersion >= 51 => SemanticLifecycleExpectationKind.Invokes,
        var other => throw DiscriminatorError(other, "lifecycle expectation kind")
    };

    sealed class LifecycleSpecificationReadState(uint schemaVersion) : ReadState(schemaVersion)
    {
        public static readonly FieldTable<LifecycleSpecificationReadState> Fields = new FieldTable<LifecycleSpecificationReadState>("lifecycle specification")
            .Add("name", (ref Utf8JsonReader reader, LifecycleSpecificationReadState state, string property) => state.Name = String(ref reader, property))
            .Add("given", (ref Utf8JsonReader reader, LifecycleSpecificationReadState state, string property) => state.Given = Array(ref reader, LifecycleEvent, property))
            .Add("whenAppended", (ref Utf8JsonReader reader, LifecycleSpecificationReadState state, string property) => state.WhenAppended = Nested(ref reader, LifecycleEvent, property))
            .Add("whenStarted", (ref Utf8JsonReader reader, LifecycleSpecificationReadState state, string property) => state.WhenStarted = Nested(ref reader, Value, property))
            .Add("outcomes", (ref Utf8JsonReader reader, LifecycleSpecificationReadState state, string property) => state.Outcomes = Array(ref reader, LifecycleOutcome, property))
            .Add("then", (ref Utf8JsonReader reader, LifecycleSpecificationReadState state, string property) => state.Then = Array(ref reader, (ref Utf8JsonReader item) => LifecycleExpectation(ref item, state.SchemaVersion), property));

        public string? Name { get; set; }

        public ImmutableArray<SemanticSpecificationEvent> Given { get; set; }

        public SemanticSpecificationEvent? WhenAppended { get; set; }

        public SemanticValue? WhenStarted { get; set; }

        public ImmutableArray<SemanticLifecycleOutcome> Outcomes { get; set; }

        public ImmutableArray<SemanticLifecycleExpectation> Then { get; set; }
    }
}
#pragma warning restore IDE0350
