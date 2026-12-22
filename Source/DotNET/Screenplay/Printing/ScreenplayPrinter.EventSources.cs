// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Printing;

public sealed partial class ScreenplayPrinter
{
    static readonly IReadOnlySet<string> _streamPropertyWords = ReservedWords.CommandBody.Append("stream").ToHashSet(StringComparer.Ordinal);
    static readonly IReadOnlySet<string> _approvalPropertyWords = ReservedWords.CommandBody.Append("approve").ToHashSet(StringComparer.Ordinal);

    internal static void ValidateEventSourceExport(ApplicationSyntax application)
    {
        EventSourceInvariants.Validate(application);
        foreach (var source in application.EventSources)
        {
            if (source is null) throw new InvalidSyntaxJson("Event sources cannot contain null.");

            // The structural transport is the same boundary for metadata-free and programmatic
            // declarations. Validate all fields and children, without binding unknown value types.
            _ = SyntaxJson.Serialize(source);
        }
    }

    static IReadOnlySet<string> CommandPropertyReservedWords(PropertySyntax property) => property.Name switch
    {
        "approve" when CommandParser.IsApprovalClause($"approve {ScreenplaySyntaxText.TypeRef(property.Type)}{PropertyModifiers(property)}") => _approvalPropertyWords,
        "stream" when IsStreamRouteShapedProperty(property) => _streamPropertyWords,
        _ => ReservedWords.CommandBody
    };

    // A fragment may omit declarations, and syntax JSON deliberately omits source escapes.
    // Preserve the typed property meaning independently of either. Invalid candidates are
    // owned separately and refused before printing; no property can select their meaning.
    static bool IsStreamRouteShapedProperty(PropertySyntax property) =>
        !property.Type.IsOptional && !property.Type.IsCollection && !property.IsGenerated && !property.IsIdentifier &&
        property.Type.Name.Contains('.', StringComparison.Ordinal);

    void WriteCommandProperties(ScreenplayWriter writer, CommandSyntax command)
    {
        foreach (var property in command.Properties)
        {
            WriteProperties(writer, [property], CommandPropertyReservedWords(property));
        }
    }

    void WriteEventSource(ScreenplayWriter writer, EventSourceSyntax source)
    {
        using var anchor = writer.Anchor(source);
        writer.Line($"eventsource {source.Name}");
        using (writer.Indent())
        {
            WriteDescription(writer, source.Description, source);
            if (source.Id is not null) writer.DirectiveLine($"id {StringLiteral.Quote(source.Id)}", source, "id");
            if (source.Identifier is not null) writer.DirectiveLine($"identifier {ScreenplaySyntaxText.TypeRef(source.Identifier)}", source, "identifier");
            foreach (var stream in source.Streams) WriteEventStream(writer, stream);
            WriteCanvasPlacement(writer, source.X, source.Y, null, null);
        }
    }

    void WriteEventStream(ScreenplayWriter writer, EventStreamSyntax stream)
    {
        using var anchor = writer.Anchor(stream);
        writer.Line($"stream {stream.Name}");
        using (writer.Indent())
        {
            WriteDescription(writer, stream.Description, stream);
            if (stream.Id is not null) writer.DirectiveLine($"id {StringLiteral.Quote(stream.Id)}", stream, "id");
            if (stream.StreamId is not null) writer.DirectiveLine($"streamId {ScreenplaySyntaxText.TypeRef(stream.StreamId)}", stream, "streamId");
            if (stream.StreamIdParts.Any())
            {
                writer.DirectiveLine("streamId", stream, "streamId");
                using (writer.Indent())
                {
                    foreach (var part in stream.StreamIdParts) writer.FieldLine(part.Name, ScreenplaySyntaxText.TypeRef(part.Type), part);
                }
            }
            if (stream.Prefix is not null) writer.DirectiveLine($"prefix {StringLiteral.Quote(stream.Prefix)}", stream, "prefix");
        }
    }

    void WriteObserverFilter(ScreenplayWriter writer, ObserverFilterSyntax filter) =>
        writer.Line($"from {filter.EventSource}{(filter.Stream is null ? string.Empty : $".{filter.Stream}")}", filter);

    void WriteCommandStream(ScreenplayWriter writer, CommandStreamSyntax route)
    {
        EventSourceInvariants.Validate(route);
        if (route.PropertyCandidate is not null) throw new InvalidSyntaxJson("An ambiguous stream candidate cannot be exported as .play text.");
        using var anchor = writer.Anchor(route);
        writer.Line($"stream {route.EventSource}.{route.Stream}");
        using (writer.Indent())
        {
            if (route.StreamId is { } mapping) writer.AssignmentLine("streamId", writer.Expression(mapping.Source), mapping);
            WriteStreamIdParts(writer, route, route.StreamIdParts);
        }
    }

    void WriteStreamIdParts(ScreenplayWriter writer, SyntaxNode route, IEnumerable<PropertyMappingSyntax> parts)
    {
        if (!parts.Any()) return;
        writer.DirectiveLine("streamId", route, "streamId");
        using (writer.Indent())
        {
            foreach (var part in parts) writer.AssignmentLine(part.Property, writer.Expression(part.Source), part);
        }
    }
}
