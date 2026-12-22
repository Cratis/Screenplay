// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Parsing;

internal sealed class SpecificationStreamValidator
{
    readonly ApplicationSyntax _application;
    readonly ConsistencyDeclarations _declarations;
    readonly ParserContext _context;
    readonly EventSourceCatalog _catalog;
    readonly ResponseValueTypes _values;

    SpecificationStreamValidator(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context)
    {
        _application = application;
        _declarations = declarations;
        _context = context;
        _catalog = new(application);
        _values = new(application);
    }

    internal static string? CanonicalStreamId(ExpressionSyntax? expression, TypeRefSyntax type, ApplicationSyntax application, ResponseValueTypes values) => FormatStreamId(expression, type, application, values);

    internal static void Validate(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context, EffectiveSpecificationApplication expansion)
    {
        var rows = expansion.Specifications.Where(specification => specification.Case is not null).Select(specification => specification.Case!).ToArray();
        if (rows.Length == 0)
        {
            new SpecificationStreamValidator(application, declarations, context).ValidateRoutes(expansion);
            return;
        }

        var sink = ParserContext.ForDiagnostics();
        new SpecificationStreamValidator(application, declarations, sink).ValidateRoutes(expansion);
        var reported = new HashSet<SourceLocation>();
        foreach (var diagnostic in sink.Diagnostics.DistinctBy(diagnostic => (diagnostic.Code, diagnostic.Location, diagnostic.Message)))
        {
            var row = diagnostic.Code == DiagnosticCodes.InvalidSpecificationStreamRoute ? rows.FirstOrDefault(row => row.Values.Any(value => value.Source.Location == diagnostic.Location)) : null;
            if (row is null) context.Add(diagnostic);
            else if (reported.Add(diagnostic.Location)) context.Add(diagnostic with { Message = $"Case '{row.Name}': {diagnostic.Message}" });
        }
    }

    // Only known portable scalar types prove equality. Paths and unavailable imported types defer
    // to execution; a UUID's authored case, hyphens and wrappers are not part of its stream identity.
    static string? FormatStreamId(ExpressionSyntax? expression, TypeRefSyntax type, ApplicationSyntax application, ResponseValueTypes values)
    {
        if (expression is not LiteralExpressionSyntax literal || !values.Compatible(literal, type)) return null;
        if (EventSourceValidator.Primitive(type, application) is not ("String" or "Uuid" or "Int")) return null;

        return EventSourceValidator.FormatLiteral(literal, type, application, out _);
    }

    static TypeRefSyntax? InferIdentifier(Producer[] producers)
    {
        var types = producers.Select(producer => producer.Type).ToArray();
        if (types.Length == 0 || types.Any(type => type is null)) return null;
        var distinct = types.OfType<TypeRefSyntax>().Select(type => (type.Name, type.IsOptional, type.IsCollection)).Distinct().ToArray();
        return distinct.Length == 1 ? types[0] : null;
    }

    static bool OnlyProducedBy(Producer[] producers, CommandSyntax? command) =>
        command is not null && producers.Length > 0 && producers.All(producer => ReferenceEquals(producer.Command, command));

    static bool IsSameStream(SpecificationStreamSyntax expected, CommandStreamSyntax actual) =>
        actual.EventSource == expected.EventSource && actual.Stream == expected.Stream;

    static bool HasCompositeMapping(CommandStreamSyntax route) => route.StreamId is null && route.StreamIdParts.Any();

    static bool HasCompositeExpectation(SpecificationStreamSyntax route) => route.StreamId is null && route.StreamIdParts.Any();

    void ValidateRoutes(EffectiveSpecificationApplication expansion)
    {
        // Preserve the existing fixture-route boundary: only commands supply destination types here.
        var producers = AuthoringProducers.In(_application, _declarations)
            .Where(producer => producer.Kind is AuthoringProducerKind.Command or AuthoringProducerKind.Reaction or AuthoringProducerKind.Refusal or AuthoringProducerKind.Capture)
            .Select(producer => new Producer(producer.Event, producer.Command, producer.Kind == AuthoringProducerKind.Command ? producer.Type : null, producer.Route)).ToArray();
        foreach (var occurrence in SpecificationRouteOccurrence.In(_declarations, expansion))
        {
            ValidateOccurrence(occurrence, producers);
        }
    }

    void ValidateOccurrence(SpecificationRouteOccurrence occurrence, Producer[] producers)
    {
        var node = occurrence.Node;
        if (node.Stream is null && node.NoStream is null) return;
        if (occurrence.Required && node.NoStream is { } noStream)
        {
            occurrence.ContextualError(_context, DiagnosticCodes.InvalidSpecificationStream, "Expected 'stream Source.Stream', or 'no stream' on a then event.", noStream.Location);
        }

        var eventProducers = producers.Where(producer => ReferenceEquals(producer.Event, occurrence.Event)).ToArray();
        TypeRefSyntax? identifier = null;
        if (node.Stream is { } route && !TryValidateStream(occurrence, route, eventProducers, out identifier)) return;
        if (occurrence.Expected && OnlyProducedBy(eventProducers, occurrence.Command))
        {
            ValidateExpected(occurrence, eventProducers, identifier);
        }
    }

    bool TryValidateStream(SpecificationRouteOccurrence occurrence, SpecificationStreamSyntax route, Producer[] producers, out TypeRefSyntax? identifier)
    {
        identifier = null;
        var resolution = _catalog.Resolve(route.EventSource, route.Stream);
        if (resolution.Kind != EventSourceResolutionKind.Unique)
        {
            if (occurrence.ValidateRoute) _context.Error(DiagnosticCodes.InvalidSpecificationStreamRoute, $"Stream '{route.EventSource}.{route.Stream}' is {resolution.Kind}; routing requires one physical source and stream.", route.Location);
            return false;
        }

        if (occurrence.ValidateRoute) ValidateMappings(resolution.Streams[0], route);
        var source = resolution.Sources[0];
        identifier = source.Identifier ?? InferIdentifier(producers);
        if (identifier is null && occurrence.ValidateRoute)
        {
            _context.Error(DiagnosticCodes.InvalidSpecificationStreamEventSource, $"Declare an identifier on source '{source.Name}'; the event's producers do not supply one unambiguous destination type.", route.Location);
        }

        ValidateIdentity(occurrence, route, producers, identifier);
        return true;
    }

    void ValidateMappings(EventStreamSyntax stream, SpecificationStreamSyntax route)
    {
        if (stream.StreamIdParts.Any())
        {
            EventSourceValidator.ValidateParts(stream, route.StreamIdParts, route.StreamId is not null, route.Location, DiagnosticCodes.InvalidSpecificationStreamRoute, _context, (mapping, target, index) => ValidateLiteral(mapping, target, stream.Prefix, index));
            return;
        }
        if (route.StreamIdParts.Any())
        {
            _context.Error(DiagnosticCodes.InvalidSpecificationStreamRoute, "A streamId part block requires a composite stream.", route.Location);
            return;
        }
        if ((stream.StreamId is null) != (route.StreamId is null))
        {
            _context.Error(DiagnosticCodes.InvalidSpecificationStreamRoute, stream.StreamId is null ? "An unkeyed stream cannot take a streamId mapping." : "This keyed stream requires a streamId mapping.", route.Location);
        }
        if (route.StreamId is { } mapping) ValidateLiteral(mapping, stream.StreamId, stream.Prefix);
    }

    void ValidateIdentity(SpecificationRouteOccurrence occurrence, SpecificationStreamSyntax route, Producer[] producers, TypeRefSyntax? identifier)
    {
        var identity = occurrence.Node.For;
        if (occurrence.Required && identity is null)
        {
            occurrence.ContextualError(_context, DiagnosticCodes.InvalidSpecificationStreamEventSource, "A routed given or when append event requires 'for <literal>'.", route.Location);
            return;
        }
        if (!occurrence.ValidateFor || occurrence.InheritedIdentityIsInvalid(_catalog, _values, producers.Select(producer => producer.Type))) return;
        if (identity is not null && !IsConcreteIdentity(identity, identifier))
        {
            occurrence.ContextualError(_context, DiagnosticCodes.InvalidSpecificationStreamEventSource, "A routed event's for value must be a concrete literal compatible with the source's identifier type.", identity.Location);
        }
    }

    bool IsConcreteIdentity(ExpressionSyntax identity, TypeRefSyntax? identifier) =>
        identity is LiteralExpressionSyntax { Value: not null } && (identifier is null || IsScalarIdentity(identity, identifier));

    bool IsScalarIdentity(ExpressionSyntax identity, TypeRefSyntax identifier) =>
        identifier is { IsCollection: false, IsOptional: false } && _values.Compatible(identity, identifier);

    void ValidateExpected(SpecificationRouteOccurrence occurrence, Producer[] producers, TypeRefSyntax? identifier)
    {
        var node = occurrence.Node;
        var contradicts = producers.All(producer => Contradicts(node, producer.Route));
        if (node.For is LiteralExpressionSyntax identity && producers.All(producer => ContradictsIdentity(producer, identity, identifier)))
        {
            contradicts = true;
        }
        if (contradicts)
        {
            occurrence.ContextualError(_context, DiagnosticCodes.SpecificationStreamContradictsCommand, "The expected event route contradicts its only producer, the command under test.", node.Stream?.Location ?? node.NoStream!.Location);
        }
    }

    bool ContradictsIdentity(Producer producer, LiteralExpressionSyntax identity, TypeRefSyntax? identifier) =>
        producer.Type is { } type && (identifier is not null ? _declarations.Compatible(type, identifier) == false : !_values.Compatible(identity, type));

    void ValidateLiteral(PropertyMappingSyntax mapping, TypeRefSyntax? target, string? prefix, int? partIndex = null)
    {
        var failure = EventSourceValidator.CheckLiteral(mapping.Source, target, _application, prefix, partIndex);
        if (failure != StreamIdFormatFailure.None)
        {
            _context.Error(DiagnosticCodes.InvalidSpecificationStreamRoute, SemanticStreamIdFormatter.FailureMessage(failure), mapping.Source.Location);
        }
        else if (!IsCompatibleLiteral(mapping.Source, target))
        {
            _context.Error(DiagnosticCodes.InvalidSpecificationStreamRoute, "A specification stream id needs a nonempty concrete scalar literal compatible with the stream's declared type.", mapping.Source.Location);
        }
    }

    bool IsCompatibleLiteral(ExpressionSyntax source, TypeRefSyntax? target) =>
        source is LiteralExpressionSyntax { Value: not null } && (target is null || _values.Compatible(source, target));

    bool Contradicts(SpecificationEventSyntax occurrence, CommandStreamSyntax? route)
    {
        if (route?.PropertyCandidate is not null) route = null;
        if (occurrence.NoStream is not null) return route is not null;
        var expected = occurrence.Stream!;
        if (route is null || !IsSameStream(expected, route)) return true;
        var resolution = _catalog.Resolve(expected.EventSource, expected.Stream);
        if (resolution.Kind != EventSourceResolutionKind.Unique) return false;
        var stream = resolution.Streams[0];
        return stream.StreamIdParts.Any() ? ContradictsCompositeId(route, expected, stream) : ContradictsScalarId(route, expected, stream);
    }

    bool ContradictsCompositeId(CommandStreamSyntax route, SpecificationStreamSyntax expected, EventStreamSyntax stream) =>
        HasCompositeMapping(route) && HasCompositeExpectation(expected) && stream.StreamIdParts.Any(part => ContradictsPart(route, expected, part));

    bool ContradictsPart(CommandStreamSyntax route, SpecificationStreamSyntax expected, EventStreamIdPartSyntax part)
    {
        var actualParts = route.StreamIdParts.Where(mapping => mapping.Property == part.Name).ToArray();
        var expectedParts = expected.StreamIdParts.Where(mapping => mapping.Property == part.Name).ToArray();
        if (actualParts.Length != 1 || expectedParts.Length != 1) return false;
        return StreamIdsDiffer(actualParts[0].Source, expectedParts[0].Source, part.Type);
    }

    bool ContradictsScalarId(CommandStreamSyntax route, SpecificationStreamSyntax expected, EventStreamSyntax stream)
    {
        if (route.StreamIdParts.Any() || expected.StreamIdParts.Any()) return false;
        return stream.StreamId is { } type && StreamIdsDiffer(route.StreamId?.Source, expected.StreamId?.Source, type);
    }

    bool StreamIdsDiffer(ExpressionSyntax? actual, ExpressionSyntax? expected, TypeRefSyntax type)
    {
        var actualId = FormatStreamId(actual, type, _application, _values);
        var expectedId = FormatStreamId(expected, type, _application, _values);
        return actualId is not null && expectedId is not null && actualId != expectedId;
    }

    sealed record Producer(EventSyntax Event, CommandSyntax? Command, TypeRefSyntax? Type, CommandStreamSyntax? Route = null);
}
