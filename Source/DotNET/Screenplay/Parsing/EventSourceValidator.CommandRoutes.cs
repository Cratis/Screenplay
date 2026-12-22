// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class EventSourceValidator
{
    sealed class CommandRoutes(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context)
    {
        readonly EventSourceCatalog _catalog = new(application);
        readonly ResponseValueTypes _values = new(application);

        internal void Validate()
        {
            ValidateDecisionRoutes();
            foreach (var (slice, _) in declarations.Slices)
            {
                foreach (var command in slice.Commands) ValidateCommandRoutes(slice, command);
            }
        }

        static bool IsAllocatedDestination(ProducesSyntax production, CommandSyntax command) =>
            production is { For: null, InlineEvent: null } && !command.Properties.Any(property => property is { IsGenerated: true, IsIdentifier: true });

        static bool IsDestinationCovered(ProducesSyntax production, ProducesSyntax? routeOverride) =>
            routeOverride is null ? production.Stream is null : ReferenceEquals(production, routeOverride);

        void ValidateDecisionRoutes()
        {
            var routes = declarations.Slices.SelectMany(entry => (entry.Slice.ReadModels ?? []).Select(model => model.Stream)
                .Concat(entry.Slice.Commands.SelectMany(command => command.Reads ?? []).Select(read => read.Stream)));
            foreach (var route in routes.OfType<CommandStreamSyntax>())
            {
                var resolution = _catalog.Resolve(route.EventSource, route.Stream);
                if (resolution.Kind != EventSourceResolutionKind.Unique)
                    context.Error(DiagnosticCodes.InvalidCommandStream, $"Stream '{route.EventSource}.{route.Stream}' is {resolution.Kind}; routing requires one physical source and stream.", route.Location);
            }
        }

        void ValidateCommandRoutes(SliceSyntax slice, CommandSyntax command)
        {
            if (command.Stream is { } route) ValidateRoute(slice, command, route, null);
            foreach (var produced in command.Produces.Where(produced => produced.Stream is not null))
            {
                ValidateRoute(slice, command, produced.Stream!, produced);
            }
        }

        void ValidateRoute(SliceSyntax slice, CommandSyntax command, CommandStreamSyntax route, ProducesSyntax? overrideProduction)
        {
            if (route.PropertyCandidate is not null) return;
            if (overrideProduction is not null) WarnIfRouteRepeated(command, route);
            var resolution = _catalog.Resolve(route.EventSource, route.Stream);
            if (resolution.Kind != EventSourceResolutionKind.Unique)
            {
                context.Error(DiagnosticCodes.InvalidCommandStream, $"Stream '{route.EventSource}.{route.Stream}' is {resolution.Kind}; routing requires one physical source and stream.", route.Location);
                return;
            }
            var source = resolution.Sources[0];
            if (overrideProduction is null && source.Identifier is { } expected) ValidateIdentifier(command, expected);
            ValidateDestinations(slice, command, source, overrideProduction);
            ValidateStreamId(resolution.Streams[0], route, command);
        }

        void WarnIfRouteRepeated(CommandSyntax command, CommandStreamSyntax route)
        {
            if (command.Stream is { } inherited && SameRoute(route, inherited))
            {
                context.Warning(DiagnosticCodes.RedundantProductionRoute, "The production route repeats its command route; omit the override.", route.Location);
            }
        }

        void ValidateIdentifier(CommandSyntax command, TypeRefSyntax expected)
        {
            if (command.Properties.Where(property => property.IsIdentifier).ToArray() is [var identifier] && declarations.Compatible(identifier.Type, expected) == false)
            {
                context.Error(DiagnosticCodes.InvalidCommandStream, $"Command identifier '{identifier.Name}' does not have the source's nominal identifier type '{expected.Name}'. The stream does not supply a destination.", identifier.Location);
            }
        }

        void ValidateDestinations(SliceSyntax slice, CommandSyntax command, EventSourceSyntax source, ProducesSyntax? overrideProduction)
        {
            var productions = command.Produces.Where(produced => declarations.Productions.IsEventProduction(produced, slice)).ToArray();
            foreach (var produced in productions.Where(produced => IsDestinationCovered(produced, overrideProduction)))
            {
                if (source.Identifier is not { } expected) continue;
                ValidateDestination(command, produced, productions, (expected, overrideProduction));
            }
        }

        void ValidateDestination(CommandSyntax command, ProducesSyntax produced, ProducesSyntax[] productions, (TypeRefSyntax Expected, ProducesSyntax? Override) route)
        {
            var destination = CommandDestinationTypes.DestinationType(command, produced, productions, declarations);
            if (destination is null) return;
            if (UsesIncompatibleImplicitIdentifier(command, produced, route)) return;
            if (DestinationCompatible(command, produced, destination, route.Expected) == false)
            {
                context.Error(DiagnosticCodes.InvalidCommandStream, $"Command production destination does not have the source's nominal identifier type '{route.Expected.Name}'. The stream does not supply a destination.", route.Override?.Stream?.Location ?? produced.For?.Location ?? produced.Location);
            }
        }

        bool UsesIncompatibleImplicitIdentifier(CommandSyntax command, ProducesSyntax production, (TypeRefSyntax Expected, ProducesSyntax? Override) route)
        {
            var identifiers = command.Properties.Where(property => property.IsIdentifier).ToArray();
            if (route.Override is not null || production is not { For: null, InlineEvent: not null }) return false;

            return identifiers is [var identifier] && declarations.Compatible(identifier.Type, route.Expected) == false;
        }

        bool? DestinationCompatible(CommandSyntax command, ProducesSyntax production, TypeRefSyntax destination, TypeRefSyntax expected)
        {
            var allocated = IsAllocatedDestination(production, command);
            var compatible = declarations.Compatible(destination, expected);
            if (!allocated) return compatible;
            var primitive = Primitive(expected, application);

            return primitive is null ? null : primitive == "Uuid";
        }

        void ValidateStreamId(EventStreamSyntax stream, CommandStreamSyntax route, CommandSyntax command)
        {
            if (stream.StreamIdParts.Any())
            {
                ValidateParts(
                    stream,
                    route.StreamIdParts,
                    route.StreamId is not null,
                    route.Location,
                    DiagnosticCodes.InvalidCommandStream,
                    context,
                    (mapping, target, index) => ValidateMapping(command, mapping, target, stream.Prefix, index));
                return;
            }
            if (route.StreamIdParts.Any())
            {
                context.Error(DiagnosticCodes.InvalidCommandStream, "A streamId part block requires a composite stream.", route.Location);
                return;
            }
            ValidateScalarStreamId(stream, route, command);
        }

        void ValidateScalarStreamId(EventStreamSyntax stream, CommandStreamSyntax route, CommandSyntax command)
        {
            switch (stream.StreamId, route.StreamId)
            {
                case (null, not null):
                    context.Error(DiagnosticCodes.InvalidCommandStream, "An unkeyed stream cannot take a streamId mapping.", route.Location);
                    break;
                case (not null, null):
                    context.Error(DiagnosticCodes.InvalidCommandStream, "This keyed stream requires a streamId mapping.", route.Location);
                    break;
                case ({ } target, { } mapping):
                    ValidateMapping(command, mapping, target, stream.Prefix);
                    break;
            }
        }

        void ValidateMapping(CommandSyntax command, PropertyMappingSyntax mapping, TypeRefSyntax target, string? prefix, int? partIndex = null)
        {
            switch (mapping.Source)
            {
                case PathExpressionSyntax path:
                    ValidatePath(command, path, target);
                    break;
                case LiteralExpressionSyntax { Value: not null } literal:
                    ValidateLiteral(literal, target, prefix, partIndex);
                    break;
                case RawExpressionSyntax or ObjectExpressionSyntax or ListExpressionSyntax or LiteralExpressionSyntax { Value: null }:
                    var hint = mapping.Source is RawExpressionSyntax && Primitive(target, application) == "String"
                        ? " Declare 'prefix \"<text>\"' on the stream when every id shares fixed text." : string.Empty;
                    context.Error(DiagnosticCodes.InvalidCommandStream, "A stream id needs a scalar value source, not a raw expression, collection or absence." + hint, mapping.Source.Location);
                    break;
            }
        }

        void ValidatePath(CommandSyntax command, PathExpressionSyntax path, TypeRefSyntax target)
        {
            var property = declarations.Property(command.Properties, path.Path, out var missing);
            var source = property is null ? null : WithAncestorCardinality(command, path, property.Type);
            if (missing || IsIncompatible(source, target))
            {
                context.Error(DiagnosticCodes.InvalidCommandStream, $"Stream id source '{path.Path}' is absent or incompatible with nominal type '{target.Name}'.", path.Location);
            }
        }

        bool IsIncompatible(TypeRefSyntax? source, TypeRefSyntax target) =>
            source is not null && declarations.Compatible(source, target) == false;

        TypeRefSyntax WithAncestorCardinality(CommandSyntax command, PathExpressionSyntax path, TypeRefSyntax source)
        {
            var segments = path.Path.Split('.');
            for (var depth = 1; depth < segments.Length; depth++)
            {
                if (declarations.Property(command.Properties, string.Join('.', segments.Take(depth)), out _) is not { } parent) continue;
                source = source with { IsCollection = source.IsCollection || parent.Type.IsCollection, IsOptional = source.IsOptional || parent.Type.IsOptional };
            }

            return source;
        }

        void ValidateLiteral(LiteralExpressionSyntax literal, TypeRefSyntax target, string? prefix, int? partIndex)
        {
            var failure = CheckLiteral(literal, target, application, prefix, partIndex);
            if (failure != StreamIdFormatFailure.None) context.Error(DiagnosticCodes.InvalidCommandStream, SemanticStreamIdFormatter.FailureMessage(failure), literal.Location);
            else if (!_values.Compatible(literal, target)) context.Error(DiagnosticCodes.InvalidCommandStream, $"Stream id value is incompatible with nominal type '{target.Name}'.", literal.Location);
        }
    }
}
