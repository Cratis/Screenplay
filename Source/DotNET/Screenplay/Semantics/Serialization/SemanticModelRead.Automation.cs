// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    internal static SemanticApplicationTrigger Trigger(ref Utf8JsonReader reader)
    {
        Object(ref reader, "trigger");
        var (id, name, properties) = NamedProperties(ref reader, "trigger");
        return new(id, name, properties);
    }

    internal static SemanticReaction Reaction(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "reaction");
        var state = new ReactionReadState(schemaVersion);
        ReactionReadState.Fields.Read(ref reader, state);
        return state.Build();
    }

    internal static SemanticReactionIdentity ReactionIdentity(ref Utf8JsonReader reader)
    {
        Object(ref reader, "reaction identity");
        var seen = NewSeen();
        SemanticReactionIdentityKind? kind = null;
        ImmutableArray<string> roles = default;
        while (NextProperty(ref reader, seen, "reaction identity") is { } property)
        {
            switch (property)
            {
                case "kind":
                    kind = String(ref reader, property) == "system" ? SemanticReactionIdentityKind.System : throw new InvalidSemanticContract("Unknown reaction identity kind.");
                    break;
                case "roles": roles = StringArray(ref reader, property); break;
                default: throw Unknown(property, "reaction identity");
            }
        }

        Required(kind is not null && !roles.IsDefault, "reaction identity");
        return new(kind!.Value, roles);
    }

    internal static SemanticReactionTrigger ReactionTrigger(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "reaction trigger");
        var state = new ReactionTriggerReadState(schemaVersion);
        ReactionTriggerReadState.Fields.Read(ref reader, state);
        return state.Build();
    }

    internal static SemanticInvocation Invocation(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "invocation");
        var state = new InvocationReadState(schemaVersion);
        InvocationReadState.Fields.Read(ref reader, state);
        return state.Build();
    }

    internal static SemanticAbilityInputMapping AbilityInput(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "ability input");
        var seen = NewSeen();
        string? input = null;
        SemanticExpression? source = null;
        while (NextProperty(ref reader, seen, "ability input") is { } property)
        {
            switch (property)
            {
                case "input": input = String(ref reader, property); break;
                case "source": source = Nested(ref reader, (ref Utf8JsonReader item) => Expression(ref item, schemaVersion), property); break;
                default: throw Unknown(property, "ability input");
            }
        }

        Required(input is not null && source is not null, "ability input");
        return new(input!, source!);
    }

    internal static SemanticInvocationBranch InvocationBranch(ref Utf8JsonReader reader, uint schemaVersion)
    {
        var state = ReadInvocationBranch(ref reader, schemaVersion, isRefusal: false);
        return new(state.Selector!, state.Produces);
    }

    internal static SemanticInvocationRefusal InvocationRefusal(ref Utf8JsonReader reader, uint schemaVersion)
    {
        var state = ReadInvocationBranch(ref reader, schemaVersion, isRefusal: true);
        return new(state.Selector!, state.Constraint, state.Produces);
    }

    internal static SemanticCapture Capture(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "capture");
        var state = new CaptureReadState(schemaVersion);
        CaptureReadState.Fields.Read(ref reader, state);
        return state.Build();
    }

    internal static SemanticCaptureChildren CaptureChildren(ref Utf8JsonReader reader)
    {
        var state = ReadCaptureLevel(ref reader, isChildren: true);
        Required(state.IdentifiedBy is not null, "capture children");
        return new(state.Field!, state.IdentifiedBy!, state.Map, state.Appends);
    }

    internal static SemanticCaptureNested CaptureNested(ref Utf8JsonReader reader)
    {
        var state = ReadCaptureLevel(ref reader, isChildren: false);
        return new(state.Field!, state.Map, state.Appends);
    }

    internal static SemanticCaptureMap CaptureMap(ref Utf8JsonReader reader)
    {
        Object(ref reader, "capture map operation");
        var state = new CaptureMapReadState();
        CaptureMapReadState.Fields.Read(ref reader, state);
        return state.Build();
    }

    internal static SemanticCaptureTemplatePart CaptureTemplatePart(ref Utf8JsonReader reader)
    {
        Object(ref reader, "capture template part");
        var seen = NewSeen();
        string? text = null;
        string? field = null;
        while (NextProperty(ref reader, seen, "capture template part") is { } property)
        {
            switch (property)
            {
                case "text": text = String(ref reader, property); break;
                case "field": field = String(ref reader, property); break;
                default: throw Unknown(property, "capture template part");
            }
        }

        Required((text is null) != (field is null), "capture template part");
        return new(text, field);
    }

    internal static SemanticCaptureTranslation CaptureTranslation(ref Utf8JsonReader reader)
    {
        Object(ref reader, "capture translation");
        var seen = NewSeen();
        string? from = null;
        string? to = null;
        while (NextProperty(ref reader, seen, "capture translation") is { } property)
        {
            switch (property)
            {
                case "from": from = String(ref reader, property); break;
                case "to": to = String(ref reader, property); break;
                default: throw Unknown(property, "capture translation");
            }
        }

        Required(from is not null && to is not null, "capture translation");
        return new(from!, to!);
    }

    internal static SemanticCaptureAppend CaptureAppend(ref Utf8JsonReader reader)
    {
        Object(ref reader, "capture append");
        var state = new CaptureAppendReadState();
        CaptureAppendReadState.Fields.Read(ref reader, state);
        return state.Build();
    }

    internal static SemanticCaptureCondition CaptureCondition(ref Utf8JsonReader reader)
    {
        var state = new CaptureConditionReadState();
        CaptureConditionReadState.PropertyTable.Read(ref reader, state);
        return state.Build();
    }

    internal static SemanticCaptureMapping CaptureMapping(ref Utf8JsonReader reader)
    {
        Object(ref reader, "capture mapping");
        var seen = NewSeen();
        SemanticId target = default;
        string? field = null;
        SemanticExpression? value = null;
        while (NextProperty(ref reader, seen, "capture mapping") is { } property)
        {
            switch (property)
            {
                case "targetProperty": target = SemanticId.Parse(String(ref reader, property)); break;
                case "field": field = String(ref reader, property); break;
                case "value": RequiredToken(ref reader, JsonTokenType.StartObject, property); value = Expression(ref reader); break;
                default: throw Unknown(property, "capture mapping");
            }
        }

        Required(target.IsSet && (field is null) != (value is null), "capture mapping");
        return new(target) { Field = field, Value = value };
    }

    internal static SemanticAbilityFieldValue AbilityFieldValue(ref Utf8JsonReader reader)
    {
        Object(ref reader, "ability field value");
        var seen = NewSeen();
        string? name = null;
        SemanticValue? value = null;
        while (NextProperty(ref reader, seen, "ability field value") is { } property)
        {
            switch (property)
            {
                case "name": name = String(ref reader, property); break;
                case "value": value = Nested(ref reader, Value, property); break;
                default: throw Unknown(property, "ability field value");
            }
        }

        Required(name is not null && value is not null, "ability field value");
        return new(name!, value!);
    }

    internal static SemanticAbilityAnswer AbilityAnswer(ref Utf8JsonReader reader)
    {
        Object(ref reader, "ability answer");
        var state = new AbilityAnswerReadState();
        AbilityAnswerReadState.Fields.Read(ref reader, state);
        return state.Build();
    }

    internal static SemanticSpecificationInvocation SpecificationInvocation(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "specification invocation");
        var state = new SpecificationInvocationReadState(schemaVersion);
        SpecificationInvocationReadState.Fields.Read(ref reader, state);
        return state.Build();
    }

    internal static SemanticSpecificationGeneratedValue SpecificationGeneratedValue(ref Utf8JsonReader reader)
    {
        Object(ref reader, "pinned generated value");
        var seen = NewSeen();
        SemanticId command = default;
        SemanticId target = default;
        SemanticValue? value = null;
        while (NextProperty(ref reader, seen, "pinned generated value") is { } property)
        {
            switch (property)
            {
                case "command": command = SemanticId.Parse(String(ref reader, property)); break;
                case "targetProperty": target = SemanticId.Parse(String(ref reader, property)); break;
                case "value": value = Nested(ref reader, Value, property); break;
                default: throw Unknown(property, "pinned generated value");
            }
        }

        Required(command.IsSet && target.IsSet && value is not null, "pinned generated value");
        return new(command, target, value!);
    }

    internal static SemanticSpecificationTrigger SpecificationTrigger(ref Utf8JsonReader reader)
    {
        Object(ref reader, "specification trigger");
        var state = new SpecificationTriggerReadState();
        SpecificationTriggerReadState.Fields.Read(ref reader, state);
        return state.Build();
    }

    internal static long Int64(ref Utf8JsonReader reader, string name)
    {
        RequiredRead(ref reader, name);
        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt64(out var value))
        {
            throw Malformed(name, "a 64-bit integer");
        }

        return value;
    }

    internal static int Int32(ref Utf8JsonReader reader, string name)
    {
        RequiredRead(ref reader, name);
        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out var value))
        {
            throw Malformed(name, "a 32-bit integer");
        }

        return value;
    }

    internal static SemanticReactionTriggerKind ParseReactionTriggerKind(string value) => value switch
    {
        "event" => SemanticReactionTriggerKind.Event,
        "applicationTrigger" => SemanticReactionTriggerKind.ApplicationTrigger,
        "startup" => SemanticReactionTriggerKind.Startup,
        "shutdown" => SemanticReactionTriggerKind.Shutdown,
        "interval" => SemanticReactionTriggerKind.Interval,
        "schedule" => SemanticReactionTriggerKind.Schedule,
        _ => throw DiscriminatorError(value, "reaction trigger kind")
    };

    internal static SemanticCaptureMapKind ParseCaptureMapKind(string value) => value switch
    {
        "value" => SemanticCaptureMapKind.Value,
        "template" => SemanticCaptureMapKind.Template,
        "split" => SemanticCaptureMapKind.Split,
        _ => throw DiscriminatorError(value, "capture map kind")
    };

    internal static SemanticCaptureConditionKind ParseCaptureConditionKind(string value) => value switch
    {
        "anyChanged" => SemanticCaptureConditionKind.AnyChanged,
        "allChanged" => SemanticCaptureConditionKind.AllChanged,
        "transition" => SemanticCaptureConditionKind.Transition,
        "added" => SemanticCaptureConditionKind.Added,
        "removed" => SemanticCaptureConditionKind.Removed,
        "expression" => SemanticCaptureConditionKind.Expression,
        _ => throw DiscriminatorError(value, "capture condition kind")
    };

    static InvocationBranchReadState ReadInvocationBranch(ref Utf8JsonReader reader, uint schemaVersion, bool isRefusal)
    {
        var owner = isRefusal ? "refusal branch" : "invocation branch";
        Object(ref reader, owner);
        var state = new InvocationBranchReadState(schemaVersion, isRefusal);
        InvocationBranchReadState.Fields.Read(ref reader, state, owner);
        Required(state.Selector is not null && !state.Produces.IsDefault, owner);
        return state;
    }

    static CaptureLevelReadState ReadCaptureLevel(ref Utf8JsonReader reader, bool isChildren)
    {
        var owner = isChildren ? "capture children" : "capture nested record";
        Object(ref reader, owner);
        var state = new CaptureLevelReadState(isChildren);
        CaptureLevelReadState.Fields.Read(ref reader, state, owner);
        Required(state.Field is not null && !state.Map.IsDefault && !state.Appends.IsDefault, owner);
        return state;
    }

    // A missing property leaves the state null; an explicit null has the model's unset identifier value.
    static SemanticId NullableIdentifier(ref Utf8JsonReader reader, string property) =>
        NullableString(ref reader, property) is { } value ? SemanticId.Parse(value) : default;

    static SemanticCaptureEventsSource? ApplyCaptureEventSourceKey(SemanticCaptureEventsSource? eventsSource, bool keyIsEventSource)
        => keyIsEventSource
            ? (eventsSource ?? throw new InvalidSemanticContract("A capture declares 'keyIsEventSource' without 'sourceEvents'.")) with { KeyIsEventSource = true }
            : eventsSource;

    sealed class ReactionReadState(uint schemaVersion) : IdentifiedReadState(schemaVersion)
    {
        public static readonly FieldTable<ReactionReadState> Fields = TableFor<ReactionReadState>("reaction")
            .Add("triggers", (ref Utf8JsonReader reader, ReactionReadState state, string property) => state.Triggers = Array(ref reader, (ref Utf8JsonReader item) => ReactionTrigger(ref item, state.SchemaVersion), property))
            .Add("from", 10, (ref Utf8JsonReader reader, ReactionReadState state, string property) => state.From = Nested(ref reader, ObserverFilter, property))
            .Add("runsAs", 10, (ref Utf8JsonReader reader, ReactionReadState state, string property) => state.RunsAs = Nested(ref reader, ReactionIdentity, property));

        public ImmutableArray<SemanticReactionTrigger> Triggers { get; set; }

        public SemanticObserverFilter? From { get; set; }

        public SemanticReactionIdentity? RunsAs { get; set; }

        public SemanticReaction Build()
        {
            Required(HasIdentity && !Triggers.IsDefault, "reaction");
            return new(Id, Name!, Triggers) { From = From, RunsAs = RunsAs };
        }
    }

    sealed class ReactionTriggerReadState(uint schemaVersion) : ReadState(schemaVersion)
    {
        public static readonly FieldTable<ReactionTriggerReadState> Fields = new FieldTable<ReactionTriggerReadState>("reaction trigger")
            .Add("kind", (ref Utf8JsonReader reader, ReactionTriggerReadState state, string property) => state.Kind = ParseReactionTriggerKind(String(ref reader, property)))
            .Add("source", (ref Utf8JsonReader reader, ReactionTriggerReadState state, string property) => state.Source = NullableIdentifier(ref reader, property))
            .Add("every", (ref Utf8JsonReader reader, ReactionTriggerReadState state, string property) => state.Every = Int64(ref reader, property))
            .Add("at", (ref Utf8JsonReader reader, ReactionTriggerReadState state, string property) => state.At = Int32(ref reader, property))
            .Add("onDayOfWeek", (ref Utf8JsonReader reader, ReactionTriggerReadState state, string property) => state.OnDayOfWeek = Int32(ref reader, property))
            .Add("onDayOfMonth", (ref Utf8JsonReader reader, ReactionTriggerReadState state, string property) => state.OnDayOfMonth = Int32(ref reader, property))
            .Add("where", (ref Utf8JsonReader reader, ReactionTriggerReadState state, string property) => state.Where = Nested(ref reader, Condition, property))
            .Add("produces", (ref Utf8JsonReader reader, ReactionTriggerReadState state, string property) => state.Produces = Array(ref reader, (ref Utf8JsonReader item) => ProducedEvent(ref item, state.SchemaVersion, true), property))
            .Add("invokes", (ref Utf8JsonReader reader, ReactionTriggerReadState state, string property) => state.Invokes = Array(ref reader, (ref Utf8JsonReader item) => Invocation(ref item, state.SchemaVersion), property))
            .Add("requirementId", (ref Utf8JsonReader reader, ReactionTriggerReadState state, string property) => state.RequirementId = String(ref reader, property));

        public SemanticReactionTriggerKind? Kind { get; set; }

        public SemanticId? Source { get; set; }

        public long? Every { get; set; }

        public int? At { get; set; }

        public int? OnDayOfWeek { get; set; }

        public int? OnDayOfMonth { get; set; }

        public SemanticCondition? Where { get; set; }

        public ImmutableArray<SemanticProducedEvent> Produces { get; set; }

        public ImmutableArray<SemanticInvocation> Invokes { get; set; }

        public string? RequirementId { get; set; }

        public SemanticReactionTrigger Build()
        {
            Required(Kind is not null && Source.HasValue && !Produces.IsDefault && !Invokes.IsDefault, "reaction trigger");
            return new(Kind!.Value)
            {
                Source = Source.GetValueOrDefault(),
                Every = Every,
                At = At,
                OnDayOfWeek = OnDayOfWeek,
                OnDayOfMonth = OnDayOfMonth,
                Where = Where,
                Produces = Produces,
                Invokes = Invokes,
                RequirementId = RequirementId
            };
        }
    }

    sealed class InvocationReadState(uint schemaVersion) : ReadState(schemaVersion)
    {
        public static readonly FieldTable<InvocationReadState> Fields = new FieldTable<InvocationReadState>("invocation")
            .Add("command", (ref Utf8JsonReader reader, InvocationReadState state, string property) => state.Command = Identifier(ref reader, property))
            .Add("mappings", (ref Utf8JsonReader reader, InvocationReadState state, string property) => state.Mappings = Array(ref reader, Mapping, property))
            .Add("system", 51, (ref Utf8JsonReader reader, InvocationReadState state, string property) => state.System = Identifier(ref reader, property))
            .Add("ability", 51, (ref Utf8JsonReader reader, InvocationReadState state, string property) => state.Ability = String(ref reader, property))
            .Add("inputs", 51, (ref Utf8JsonReader reader, InvocationReadState state, string property) => state.Inputs = Array(ref reader, (ref Utf8JsonReader item) => AbilityInput(ref item, state.SchemaVersion), property))
            .Add("branches", 51, (ref Utf8JsonReader reader, InvocationReadState state, string property) => state.ResultBranches = Array(ref reader, (ref Utf8JsonReader item) => InvocationBranch(ref item, state.SchemaVersion), property))
            .Add("onRefused", 19, (ref Utf8JsonReader reader, InvocationReadState state, string property) => state.Branches = Array(ref reader, (ref Utf8JsonReader item) => InvocationRefusal(ref item, state.SchemaVersion), property));

        public SemanticId Command { get; set; }

        public ImmutableArray<SemanticPropertyMapping> Mappings { get; set; }

        public ImmutableArray<SemanticInvocationRefusal> Branches { get; set; } = [];

        public SemanticId System { get; set; }

        public string? Ability { get; set; }

        public ImmutableArray<SemanticAbilityInputMapping> Inputs { get; set; } = [];

        public ImmutableArray<SemanticInvocationBranch> ResultBranches { get; set; } = [];

        public SemanticInvocation Build() => Ability is null ? BuildCommandInvocation() : BuildAbilityInvocation();

        SemanticInvocation BuildCommandInvocation()
        {
            Required(Command.IsSet && !Mappings.IsDefault && !System.IsSet && Inputs.IsEmpty && ResultBranches.IsEmpty, "invocation");
            return new(Command, Mappings) { OnRefused = Branches };
        }

        SemanticInvocation BuildAbilityInvocation()
        {
            Required(System.IsSet && !Command.IsSet && Mappings.IsDefault && Branches.IsEmpty, "invocation");
            return new(default, []) { System = System, Ability = Ability, Inputs = Inputs, Branches = ResultBranches };
        }
    }

    sealed class InvocationBranchReadState(uint schemaVersion, bool isRefusal) : ReadState(schemaVersion)
    {
        public static readonly FieldTable<InvocationBranchReadState> Fields = new FieldTable<InvocationBranchReadState>("invocation branch")
            .Add("selector", (ref Utf8JsonReader reader, InvocationBranchReadState state, string property) => state.Selector = String(ref reader, property))
            .Add("constraint", 0, (ref Utf8JsonReader reader, InvocationBranchReadState state, string property) => state.Constraint = String(ref reader, property), state => state.IsRefusal)
            .Add("produces", (ref Utf8JsonReader reader, InvocationBranchReadState state, string property) => state.Produces = Array(ref reader, (ref Utf8JsonReader item) => ProducedEvent(ref item, state.SchemaVersion, true), property));

        public bool IsRefusal { get; } = isRefusal;

        public string? Selector { get; set; }

        public string? Constraint { get; set; }

        public ImmutableArray<SemanticProducedEvent> Produces { get; set; }
    }

    sealed class CaptureReadState(uint schemaVersion) : IdentifiedReadState(schemaVersion)
    {
        public static readonly FieldTable<CaptureReadState> Fields = TableFor<CaptureReadState>("capture")
            .Add("key", (ref Utf8JsonReader reader, CaptureReadState state, string property) => state.Key = String(ref reader, property))
            .Add("map", (ref Utf8JsonReader reader, CaptureReadState state, string property) => state.Map = Array(ref reader, CaptureMap, property))
            .Add("appends", (ref Utf8JsonReader reader, CaptureReadState state, string property) => state.Appends = Array(ref reader, CaptureAppend, property))
            .Add("children", (ref Utf8JsonReader reader, CaptureReadState state, string property) => state.Children = Array(ref reader, CaptureChildren, property))
            .Add("nested", (ref Utf8JsonReader reader, CaptureReadState state, string property) => state.Nested = Array(ref reader, CaptureNested, property))
            .Add("sourceEvents", LanguageVersion.V9.Major, (ref Utf8JsonReader reader, CaptureReadState state, string property) => state.EventsSource = new([.. StringArray(ref reader, property).Select(SemanticId.Parse)]))
            .Add("keyIsEventSource", LanguageVersion.V33.Major, (ref Utf8JsonReader reader, CaptureReadState state, string property) => state.KeyIsEventSource = Boolean(ref reader, property));

        public string? Key { get; set; }

        public ImmutableArray<SemanticCaptureMap> Map { get; set; }

        public ImmutableArray<SemanticCaptureAppend> Appends { get; set; }

        public ImmutableArray<SemanticCaptureChildren> Children { get; set; }

        public ImmutableArray<SemanticCaptureNested> Nested { get; set; }

        public SemanticCaptureEventsSource? EventsSource { get; set; }

        public bool KeyIsEventSource { get; set; }

        public SemanticCapture Build()
        {
            var eventSource = ApplyCaptureEventSourceKey(EventsSource, KeyIsEventSource);

            Required(HasIdentity && Key is not null && !Map.IsDefault && !Appends.IsDefault && !Children.IsDefault && !Nested.IsDefault, "capture");
            return new(Id, Name!, Key!, Map, Appends) { Children = Children, Nested = Nested, EventsSource = eventSource };
        }
    }

    sealed class CaptureLevelReadState(bool isChildren) : ReadState(0)
    {
        public static readonly FieldTable<CaptureLevelReadState> Fields = new FieldTable<CaptureLevelReadState>("capture nested record")
            .Add("field", (ref Utf8JsonReader reader, CaptureLevelReadState state, string property) => state.Field = String(ref reader, property))
            .Add("identifiedBy", 0, (ref Utf8JsonReader reader, CaptureLevelReadState state, string property) => state.IdentifiedBy = String(ref reader, property), state => state.IsChildren)
            .Add("map", (ref Utf8JsonReader reader, CaptureLevelReadState state, string property) => state.Map = Array(ref reader, CaptureMap, property))
            .Add("appends", (ref Utf8JsonReader reader, CaptureLevelReadState state, string property) => state.Appends = Array(ref reader, CaptureAppend, property));

        public bool IsChildren { get; } = isChildren;

        public string? Field { get; set; }

        public string? IdentifiedBy { get; set; }

        public ImmutableArray<SemanticCaptureMap> Map { get; set; }

        public ImmutableArray<SemanticCaptureAppend> Appends { get; set; }
    }

    sealed class CaptureMapReadState() : ReadState(0)
    {
        public static readonly FieldTable<CaptureMapReadState> Fields = new FieldTable<CaptureMapReadState>("capture map operation")
            .Add("kind", (ref Utf8JsonReader reader, CaptureMapReadState state, string property) => state.Kind = ParseCaptureMapKind(String(ref reader, property)))
            .Add("targets", (ref Utf8JsonReader reader, CaptureMapReadState state, string property) => state.Targets = StringArray(ref reader, property))
            .Add("source", (ref Utf8JsonReader reader, CaptureMapReadState state, string property) => state.Source = String(ref reader, property))
            .Add("template", (ref Utf8JsonReader reader, CaptureMapReadState state, string property) => state.Template = Array(ref reader, CaptureTemplatePart, property))
            .Add("separator", (ref Utf8JsonReader reader, CaptureMapReadState state, string property) => state.Separator = String(ref reader, property))
            .Add("translations", (ref Utf8JsonReader reader, CaptureMapReadState state, string property) => state.Translations = Array(ref reader, CaptureTranslation, property));

        public SemanticCaptureMapKind? Kind { get; set; }

        public ImmutableArray<string> Targets { get; set; }

        public string? Source { get; set; }

        public ImmutableArray<SemanticCaptureTemplatePart> Template { get; set; } = [];

        public string? Separator { get; set; }

        public ImmutableArray<SemanticCaptureTranslation> Translations { get; set; } = [];

        public SemanticCaptureMap Build()
        {
            Required(Kind is not null && !Targets.IsDefault, "capture map operation");
            return new(Kind!.Value, Targets) { Source = Source, Template = Template, Separator = Separator, Translations = Translations };
        }
    }

    sealed class CaptureAppendReadState() : ReadState(0)
    {
        public static readonly FieldTable<CaptureAppendReadState> Fields = new FieldTable<CaptureAppendReadState>("capture append")
            .Add("eventContract", (ref Utf8JsonReader reader, CaptureAppendReadState state, string property) => state.EventContract = Identifier(ref reader, property))
            .Add("eventSourceType", (ref Utf8JsonReader reader, CaptureAppendReadState state, string property) => state.EventSourceType = Nested(ref reader, TypeReference, property))
            .Add("when", (ref Utf8JsonReader reader, CaptureAppendReadState state, string property) =>
            {
                state.WhenRead = true;
                state.When = NullableObject(ref reader, property, CaptureCondition);
            })
            .Add("mappings", (ref Utf8JsonReader reader, CaptureAppendReadState state, string property) => state.Mappings = Array(ref reader, CaptureMapping, property))
            .Add("tags", (ref Utf8JsonReader reader, CaptureAppendReadState state, string property) => state.Tags = StringArray(ref reader, property));

        public SemanticId EventContract { get; set; }

        public SemanticTypeReference? EventSourceType { get; set; }

        public SemanticCaptureCondition? When { get; set; }

        public bool WhenRead { get; set; }

        public ImmutableArray<SemanticCaptureMapping> Mappings { get; set; }

        public ImmutableArray<string> Tags { get; set; } = [];

        public SemanticCaptureAppend Build()
        {
            Required(EventContract.IsSet && EventSourceType is not null && WhenRead && !Mappings.IsDefault, "capture append");
            return new(EventContract, EventSourceType!, When, Mappings) { Tags = Tags };
        }
    }

    sealed class CaptureConditionReadState() : ReadState(0)
    {
        public static readonly FieldTable<CaptureConditionReadState> PropertyTable = new FieldTable<CaptureConditionReadState>("capture condition")
            .Add("kind", (ref Utf8JsonReader reader, CaptureConditionReadState state, string property) => state.Kind = ParseCaptureConditionKind(String(ref reader, property)))
            .Add("fields", (ref Utf8JsonReader reader, CaptureConditionReadState state, string property) => state.Fields = StringArray(ref reader, property))
            .Add("from", (ref Utf8JsonReader reader, CaptureConditionReadState state, string property) => state.From = String(ref reader, property))
            .Add("to", (ref Utf8JsonReader reader, CaptureConditionReadState state, string property) => state.To = String(ref reader, property))
            .Add("expression", (ref Utf8JsonReader reader, CaptureConditionReadState state, string property) => state.Expression = String(ref reader, property));

        public SemanticCaptureConditionKind? Kind { get; set; }

        public ImmutableArray<string> Fields { get; set; }

        public string? From { get; set; }

        public string? To { get; set; }

        public string? Expression { get; set; }

        public SemanticCaptureCondition Build()
        {
            Required(Kind is not null && !Fields.IsDefault, "capture condition");
            return new(Kind!.Value, Fields) { From = From, To = To, Expression = Expression };
        }
    }

    sealed class AbilityAnswerReadState() : ReadState(0)
    {
        public static readonly FieldTable<AbilityAnswerReadState> Fields = new FieldTable<AbilityAnswerReadState>("ability answer")
            .Add("system", (ref Utf8JsonReader reader, AbilityAnswerReadState state, string property) => state.System = Identifier(ref reader, property))
            .Add("ability", (ref Utf8JsonReader reader, AbilityAnswerReadState state, string property) => state.Ability = String(ref reader, property))
            .Add("kind", (ref Utf8JsonReader reader, AbilityAnswerReadState state, string property) => state.Kind = String(ref reader, property))
            .Add("outcome", (ref Utf8JsonReader reader, AbilityAnswerReadState state, string property) => state.Outcome = String(ref reader, property))
            .Add("reason", (ref Utf8JsonReader reader, AbilityAnswerReadState state, string property) => state.Reason = String(ref reader, property))
            .Add("values", (ref Utf8JsonReader reader, AbilityAnswerReadState state, string property) => state.Values = Array(ref reader, AbilityFieldValue, property));

        public SemanticId System { get; set; }

        public string? Ability { get; set; }

        public string? Kind { get; set; }

        public string? Outcome { get; set; }

        public string? Reason { get; set; }

        public ImmutableArray<SemanticAbilityFieldValue> Values { get; set; }

        public SemanticAbilityAnswer Build()
        {
            var answerKind = Kind switch
            {
                "returned" => SemanticAbilityAnswerKind.Returned,
                "outcome" => SemanticAbilityAnswerKind.Outcome,
                "failed" => SemanticAbilityAnswerKind.Failed,
                _ => throw new InvalidSemanticContract($"The ability answer kind '{Kind}' is unknown.")
            };
            Required(System.IsSet && Ability is not null && !Values.IsDefault, "ability answer");
            return new(System, Ability!, answerKind) { Outcome = Outcome, Reason = Reason, Values = Values };
        }
    }

    sealed class SpecificationInvocationReadState(uint schemaVersion) : ReadState(schemaVersion)
    {
        public static readonly FieldTable<SpecificationInvocationReadState> Fields = new FieldTable<SpecificationInvocationReadState>("specification invocation")
            .Add("command", (ref Utf8JsonReader reader, SpecificationInvocationReadState state, string property) => state.Command = Identifier(ref reader, property))
            .Add("values", (ref Utf8JsonReader reader, SpecificationInvocationReadState state, string property) => state.Values = Array(ref reader, PropertyValue, property))
            .Add("system", 51, (ref Utf8JsonReader reader, SpecificationInvocationReadState state, string property) => state.System = Identifier(ref reader, property))
            .Add("ability", 51, (ref Utf8JsonReader reader, SpecificationInvocationReadState state, string property) => state.Ability = String(ref reader, property))
            .Add("inputs", 51, (ref Utf8JsonReader reader, SpecificationInvocationReadState state, string property) => state.Inputs = Array(ref reader, AbilityFieldValue, property));

        public SemanticId Command { get; set; }

        public ImmutableArray<SemanticPropertyValue> Values { get; set; }

        public SemanticId System { get; set; }

        public string? Ability { get; set; }

        public ImmutableArray<SemanticAbilityFieldValue> Inputs { get; set; } = [];

        public SemanticSpecificationInvocation Build()
        {
            if (Ability is not null)
            {
                Required(System.IsSet && !Command.IsSet && Values.IsDefault, "specification invocation");
                return new(default, []) { System = System, Ability = Ability, Inputs = Inputs };
            }

            Required(Command.IsSet && !Values.IsDefault && !System.IsSet && Inputs.IsEmpty, "specification invocation");
            return new(Command, Values);
        }
    }

    sealed class SpecificationTriggerReadState() : ReadState(0)
    {
        public static readonly FieldTable<SpecificationTriggerReadState> Fields = new FieldTable<SpecificationTriggerReadState>("specification trigger")
            .Add("kind", (ref Utf8JsonReader reader, SpecificationTriggerReadState state, string property) => state.Kind = ParseReactionTriggerKind(String(ref reader, property)))
            .Add("trigger", (ref Utf8JsonReader reader, SpecificationTriggerReadState state, string property) => state.Trigger = NullableIdentifier(ref reader, property))
            .Add("values", (ref Utf8JsonReader reader, SpecificationTriggerReadState state, string property) => state.Values = Array(ref reader, PropertyValue, property));

        public SemanticReactionTriggerKind? Kind { get; set; }

        public SemanticId? Trigger { get; set; }

        public ImmutableArray<SemanticPropertyValue> Values { get; set; }

        public SemanticSpecificationTrigger Build()
        {
            Required(Kind is not null && Trigger.HasValue && !Values.IsDefault, "specification trigger");
            return new(Kind!.Value, Values) { Trigger = Trigger.GetValueOrDefault() };
        }
    }

    sealed class AutomationSpecification
    {
        public string? GivenClock { get; private set; }

        public ImmutableArray<SemanticSpecificationCapture> GivenCaptures { get; private set; } = [];

        public ImmutableArray<SemanticSpecificationGeneratedValue> GivenGenerated { get; private set; } = [];

        public string? WhenClock { get; private set; }

        public SemanticSpecificationTrigger? WhenTrigger { get; private set; }

        public SemanticSpecificationCapture? WhenCapture { get; private set; }

        public void Read(ref Utf8JsonReader reader, string property)
        {
            switch (property)
            {
                case "givenClock": GivenClock = String(ref reader, property); break;
                case "givenCaptures": GivenCaptures = Array(ref reader, SpecificationCapture, property); break;
                case "givenGenerated": GivenGenerated = Array(ref reader, SpecificationGeneratedValue, property); break;
                case "whenClock": WhenClock = String(ref reader, property); break;
                case "whenTrigger": RequiredToken(ref reader, JsonTokenType.StartObject, property); WhenTrigger = SpecificationTrigger(ref reader); break;
                default: RequiredToken(ref reader, JsonTokenType.StartObject, property); WhenCapture = SpecificationCapture(ref reader); break;
            }
        }
    }
}
#pragma warning restore IDE0350
