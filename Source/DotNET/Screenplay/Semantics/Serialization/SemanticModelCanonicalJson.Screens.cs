// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

/// <summary>
/// Writes the ESM v42 screens of a slice. Screens keep the order of their data, actions, navigation and regions as declared,
/// because that order is what a screen shows.
/// </summary>
public static partial class SemanticModelCanonicalJson
{
    static void WriteScreens(Utf8JsonWriter writer, SemanticSlice slice, SemanticVersion version, IReadOnlyDictionary<SemanticId, SemanticKeyedQuery> queries)
    {
        if (slice.Screens.IsDefaultOrEmpty) return;
        if (version.Major < 42) throw new InvalidSemanticContract("Screens require ESM v42 or later.");
        if (version.Major < 52 && slice.Screens.Any(screen => !screen.Components.IsDefaultOrEmpty || !screen.Extensions.IsDefaultOrEmpty)) throw new InvalidSemanticContract("Extension components on screens require ESM v52 or later.");
        WriteArray(writer, "screens", slice.Screens.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), (output, screen) => WriteScreen(output, screen, version, queries));
    }

    static void WriteAdoptions(Utf8JsonWriter writer, SemanticSlice slice)
    {
        if (slice.Adoptions.IsDefaultOrEmpty) return;
        WriteArray(writer, "adoptions", slice.Adoptions.OrderBy(_ => _.Screen.ToString(), StringComparer.Ordinal), WriteScreenAdoption);
    }

    static void WriteFreeScreens(Utf8JsonWriter writer, SemanticApplication application, SemanticVersion version, IReadOnlyDictionary<SemanticId, SemanticKeyedQuery> queries)
    {
        if (application.Screens.IsDefaultOrEmpty) return;
        if (version.Major < 56) throw new InvalidSemanticContract("Free screens require ESM v56 or later.");
        WriteArray(writer, "screens", application.Screens.OrderBy(_ => _.Id.ToString(), StringComparer.Ordinal), (output, screen) => WriteScreen(output, screen, version, queries));
    }

    static void WriteScreenAdoption(Utf8JsonWriter writer, SemanticScreenAdoption adoption)
    {
        writer.WriteStartObject();
        writer.WriteString("screen", adoption.Screen.ToString());
        WriteArray(writer, "provisions", adoption.Provisions, WriteScreenProvision);
        writer.WriteEndObject();
    }

    static void WriteScreenProvision(Utf8JsonWriter writer, SemanticScreenProvision provision)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "need", provision.Need);
        writer.WriteString("query", provision.Query.ToString());
        if (provision.By is { } by) CanonicalJson.WriteString(writer, "by", by);
        WriteArray(writer, "fields", provision.Fields, (output, field) =>
        {
            output.WriteStartObject();
            CanonicalJson.WriteString(output, "field", field.Field);
            CanonicalJson.WriteString(output, "path", field.Path);
            output.WriteEndObject();
        });
        writer.WriteEndObject();
    }

    static void WriteScreenNeed(Utf8JsonWriter writer, SemanticScreenNeed need)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "name", need.Name);
        CanonicalJson.WriteString(writer, "shape", need.Shape);
        writer.WriteBoolean("many", need.Many);
        WriteArray(writer, "fields", need.Fields, WriteScreenField);
        writer.WriteEndObject();
    }

    static void WriteScreen(Utf8JsonWriter writer, SemanticScreen screen, SemanticVersion version, IReadOnlyDictionary<SemanticId, SemanticKeyedQuery> queries)
    {
        writer.WriteStartObject();
        WriteId(writer, screen.Id);
        CanonicalJson.WriteString(writer, "name", screen.Name);
        CanonicalJson.WriteString(writer, "title", screen.Title);
        if (screen.TitleFrom is { } title)
        {
            writer.WriteStartObject("titleFrom");
            writer.WriteString("data", title.Data.ToString());
            CanonicalJson.WriteString(writer, "property", title.Property);
            writer.WriteEndObject();
        }

        if (screen.Description is { } description) CanonicalJson.WriteString(writer, "description", description);
        if (screen.Scope is { } scope) CanonicalJson.WriteString(writer, "scope", scope);
        WriteArray(writer, "data", screen.Data, (output, data) => WriteScreenData(output, data, version, queries));
        if (!screen.Needs.IsDefaultOrEmpty) WriteArray(writer, "needs", screen.Needs, WriteScreenNeed);
        WriteArray(writer, "actions", screen.Actions, (output, action) => WriteScreenAction(output, action, version));
        WriteArray(writer, "navigation", screen.Navigation, (output, navigation) => WriteScreenNavigation(output, navigation, version));
        if (!screen.Extensions.IsDefaultOrEmpty) WriteArray(writer, "extensions", screen.Extensions, WriteScreenExtension);
        if (!screen.Components.IsDefaultOrEmpty) WriteArray(writer, "components", screen.Components, WriteScreenComponent);
        WriteAvailable(writer, screen.Available, version);
        writer.WritePropertyName("layout");
        writer.WriteStartObject();
        WriteStringArray(writer, "fits", screen.Layout.Fits);
        WriteArray(writer, "regions", screen.Layout.Regions, WriteScreenRegion);
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    static void WriteScreenExtension(Utf8JsonWriter writer, SemanticScreenExtension extension)
    {
        writer.WriteStartObject();
        writer.WriteString("system", extension.System.ToString());
        CanonicalJson.WriteString(writer, "reference", extension.Reference);
        writer.WriteEndObject();
    }

    static void WriteScreenComponent(Utf8JsonWriter writer, SemanticScreenComponent component)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "name", component.Name);
        writer.WriteString("system", component.System.ToString());
        CanonicalJson.WriteString(writer, "component", component.Component);
        WriteStringArray(writer, "properties", component.Properties);
        WriteArray(writer, "handles", component.Handles, WriteScreenSignalHandler);
        writer.WriteEndObject();
    }

    static void WriteScreenSignalHandler(Utf8JsonWriter writer, SemanticScreenSignalHandler handler)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "signal", handler.Signal);
        WriteStringArray(writer, "commands", [.. handler.Commands.Select(command => command.ToString())]);
        writer.WriteEndObject();
    }

    static void WriteScreenData(Utf8JsonWriter writer, SemanticScreenData data, SemanticVersion version, IReadOnlyDictionary<SemanticId, SemanticKeyedQuery> queries)
    {
        writer.WriteStartObject();
        writer.WriteString("query", data.Query.ToString());
        if (data.By is { } by) CanonicalJson.WriteString(writer, "by", by);
        WriteArray(writer, "fields", data.Fields, WriteScreenField);
        if (!data.Filters.IsDefaultOrEmpty)
        {
            if (!version.IsAtLeast(SemanticVersion.V66)) throw new InvalidSemanticContract("Constant screen data filters require ESM v66 or later.");
            var values = data.Filters.ToDictionary(value => value.Filter);
            var supplied = queries[data.Query].Filters.Where(filter => values.ContainsKey(filter.Id)).Select(filter => values[filter.Id]).ToArray();
            if (supplied.Length != values.Count) throw new InvalidSemanticContract("A screen sets a filter that its query does not declare.");
            WriteArray(writer, "filters", supplied, WriteQueryFilterValue);
        }

        WriteElementAvailable(writer, data.Available, version);
        writer.WriteEndObject();
    }

    static void WriteScreenField(Utf8JsonWriter writer, SemanticScreenField field)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "path", field.Property);
        if (field.Label is { } label) CanonicalJson.WriteString(writer, "label", label);
        writer.WriteEndObject();
    }

    static void WriteElementAvailable(Utf8JsonWriter writer, ImmutableArray<SemanticAvailabilityRequirement> gates, SemanticVersion version)
    {
        if (gates.IsDefaultOrEmpty) return;
        if (version.Major < 59) throw new InvalidSemanticContract("Availability gates on screen elements require ESM v59 or later.");
        WriteArray(writer, "available", gates, WriteAvailabilityRequirement);
    }

    static void WriteScreenAction(Utf8JsonWriter writer, SemanticScreenAction action, SemanticVersion version)
    {
        writer.WriteStartObject();
        writer.WriteString("command", action.Command.ToString());
        CanonicalJson.WriteString(writer, "label", action.Label);
        CanonicalJson.WriteString(writer, "subject", action.Subject);
        WriteArray(writer, "inputs", action.Inputs, WriteScreenInput);
        if (action.When is { } when) CanonicalJson.WriteString(writer, "when", when);
        if (action.Then is { } then) writer.WriteString("then", then.ToString());
        WriteElementAvailable(writer, action.Available, version);
        writer.WriteEndObject();
    }

    static void WriteScreenInput(Utf8JsonWriter writer, SemanticScreenInput input)
    {
        writer.WriteStartObject();
        writer.WriteString("property", input.Property.ToString());
        if (input.From is { } from) CanonicalJson.WriteString(writer, "from", from);
        writer.WriteEndObject();
    }

    static void WriteScreenNavigation(Utf8JsonWriter writer, SemanticScreenNavigation navigation, SemanticVersion version)
    {
        writer.WriteStartObject();
        writer.WriteString("screen", navigation.Screen.ToString());
        CanonicalJson.WriteString(writer, "trigger", navigation.Trigger);
        if (navigation.By is { } by) CanonicalJson.WriteString(writer, "by", by);
        if (navigation.Opens is { } opens) CanonicalJson.WriteString(writer, "opens", opens);
        if (version.IsAtLeast(SemanticVersion.V84) && !navigation.Parameters.IsDefaultOrEmpty)
        {
            WriteArray(writer, "parameters", navigation.Parameters, WriteScreenNavigationParameter);
        }
        writer.WriteEndObject();
    }

    static void WriteScreenNavigationParameter(Utf8JsonWriter writer, SemanticScreenNavigationParameter parameter)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "name", parameter.Name);
        writer.WriteString("argument", parameter.Argument.ToString());
        CanonicalJson.WriteString(writer, "from", parameter.From);
        writer.WriteEndObject();
    }

    static void WriteScreenRegion(Utf8JsonWriter writer, SemanticScreenRegion region)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "kind", region.Kind);
        if (region.Name is { } name) CanonicalJson.WriteString(writer, "name", name);
        if (region.Shows is { } shows) CanonicalJson.WriteString(writer, "shows", shows);
        if (region.Title is { } title) CanonicalJson.WriteString(writer, "title", title);
        if (!region.Actions.IsDefaultOrEmpty) WriteStringArray(writer, "actions", region.Actions);
        WriteArray(writer, "regions", region.Regions, WriteScreenRegion);
        writer.WriteEndObject();
    }
}
