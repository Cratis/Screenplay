// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax.Serialization;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Syntax;

internal static partial class EventSourceInvariants
{
    internal static void Validate(SyntaxNode node)
    {
        switch (node)
        {
            case ApplicationSyntax { EventSources: null }:
                throw new InvalidSyntaxJson("Event sources must be a collection.");
            case CommandSyntax command:
                if (command.Stream?.PropertyCandidate is not null) throw new InvalidSyntaxJson("The authoritative command stream cannot contain an ambiguous property candidate.");
                if (command.StreamCandidates is null) throw new InvalidSyntaxJson("Command stream candidates must be a collection.");
                foreach (var rejected in command.StreamCandidates)
                {
                    if (rejected is null) throw new InvalidSyntaxJson("Command stream candidates cannot contain null.");
                    Validate(rejected);
                    if (rejected.PropertyCandidate is null && command.Stream is null) throw new InvalidSyntaxJson("A duplicate route candidate requires an authoritative route.");
                    if (rejected.PropertyCandidate is { } property && command.Properties.Any(member => ReferenceEquals(member, property))) throw new InvalidSyntaxJson("An ambiguous property is owned only by its stream candidate.");
                }
                if (command.Stream is not null) Validate(command.Stream);
                break;
            case ObserverFilterSyntax filter:
                Name(filter.EventSource);
                if (filter.Stream is not null) Name(filter.Stream);
                break;
            case ProducesSyntax { Stream: { } route }:
                if (route.PropertyCandidate is not null) throw new InvalidSyntaxJson("A production route cannot contain a property candidate.");
                Validate(route);
                break;
            case EventSourceSyntax source:
                Name(source.Name);
                Pin(source.Id);
                Scalar(source.Identifier);
                if (source.Streams is null) throw new InvalidSyntaxJson("Event streams must be a collection.");
                foreach (var child in source.Streams)
                {
                    if (child is null) throw new InvalidSyntaxJson("Event streams cannot contain null.");
                    Validate(child);
                }
                break;
            case EventStreamSyntax stream:
                Name(stream.Name);
                Pin(stream.Id);
                Scalar(stream.StreamId);
                if (stream.StreamIdParts is null) throw new InvalidSyntaxJson("Stream id parts must be a collection.");
                if (stream.StreamId is not null && stream.StreamIdParts.Any()) throw new InvalidSyntaxJson("A stream cannot declare both scalar and composite stream ids.");
                if (stream.Prefix is not null && ((stream.StreamId is null && !stream.StreamIdParts.Any()) || !SemanticStreamIdFormatter.IsValidPrefix(stream.Prefix)))
                    throw new InvalidSyntaxJson("A stream id prefix requires a streamId and nonempty Unicode NFC text without control characters.");
                foreach (var part in stream.StreamIdParts)
                {
                    if (part is null) throw new InvalidSyntaxJson("Stream id parts cannot contain null.");
                    Validate(part);
                }
                break;
            case EventStreamIdPartSyntax part:
                Name(part.Name);
                if (part.Type is null) throw new InvalidSyntaxJson("A stream id part requires a type.");
                Scalar(part.Type);
                break;
            case SpecificationEventSyntax occurrence:
                if (occurrence.Stream is not null && occurrence.NoStream is not null) throw new InvalidSyntaxJson("An event occurrence cannot declare both stream and no stream.");
                break;
            case SpecificationExampleSyntax example:
                if (example.Stream is not null && example.NoStream is not null) throw new InvalidSyntaxJson("An event occurrence cannot declare both stream and no stream.");
                break;
            case SpecificationRedeliverySyntax locator:
                if (locator.Stream is not null && locator.NoStream is not null) throw new InvalidSyntaxJson("An event occurrence cannot declare both stream and no stream.");
                break;
            case SpecificationStreamSyntax specificationRoute:
                Name(specificationRoute.EventSource);
                Name(specificationRoute.Stream);
                if (specificationRoute.StreamId is { Property: not "streamId" }) throw new InvalidSyntaxJson("A specification stream maps only streamId.");
                Mappings(specificationRoute.StreamId, specificationRoute.StreamIdParts);
                break;
            case CommandStreamSyntax route:
                Name(route.EventSource);
                Name(route.Stream);
                if (route.StreamId is { Property: not "streamId" }) throw new InvalidSyntaxJson("A command stream maps only streamId.");
                Mappings(route.StreamId, route.StreamIdParts);
                if (route.PropertyCandidate is { } candidate && (candidate.Name != "stream" || candidate.Type.Name != $"{route.EventSource}.{route.Stream}" || candidate.Type.IsCollection || candidate.Type.IsOptional || candidate.IsGenerated || candidate.IsIdentifier || route.StreamId is not null || route.StreamIdParts.Any()))
                {
                    throw new InvalidSyntaxJson("An ambiguous route must retain its exact unmodified property candidate, without selecting nested routing.");
                }
                break;
        }
    }

    static void Mappings(PropertyMappingSyntax? scalar, IEnumerable<PropertyMappingSyntax> parts)
    {
        if (parts is null) throw new InvalidSyntaxJson("Stream id part mappings must be a collection.");
        if (scalar is not null && parts.Any()) throw new InvalidSyntaxJson("A route cannot map both scalar and composite stream ids.");
        foreach (var part in parts)
        {
            if (part is null) throw new InvalidSyntaxJson("Stream id part mappings cannot contain null.");
            Name(part.Property);
        }
    }

    static void Name(string name)
    {
        if (name is null || !NameRegex().IsMatch(name)) throw new InvalidSyntaxJson("Event source and stream names must be identifiers.");
    }

    static void Pin(string? pin)
    {
        if (pin is not null && string.IsNullOrWhiteSpace(pin)) throw new InvalidSyntaxJson("A rename pin must be nonempty.");
    }

    static void Scalar(TypeRefSyntax? type)
    {
        if (type is { IsOptional: true } or { IsCollection: true }) throw new InvalidSyntaxJson("Source identifiers and stream ids require nonoptional scalar type references.");
        if (type is not null && (type.Name is null || !TypeNameRegex().IsMatch(type.Name))) throw new InvalidSyntaxJson("Source identifiers and stream ids require an exact type reference name.");
    }

    [GeneratedRegex(@"^[A-Za-z_]\w*\z", RegexOptions.NonBacktracking)]
    private static partial Regex NameRegex();

    [GeneratedRegex(@"^[\w.]+\z", RegexOptions.NonBacktracking)]
    private static partial Regex TypeNameRegex();
}
