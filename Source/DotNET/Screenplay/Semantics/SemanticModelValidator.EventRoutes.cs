// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    static void ValidateEventRoutesVersion(SemanticApplication application, SemanticVersion version)
    {
        var uses = SemanticEventRouting.Uses(application);
        ValidateV10EventRoutesVersion(application, version);
        if (version == SemanticVersion.V8 && !uses)
        {
            throw new InvalidSemanticContract("An event routes model must declare an event source, command route or specification route.");
        }

        if (!version.IsAtLeast(SemanticVersion.V8) && uses)
        {
            throw new InvalidSemanticContract("Event sources and routes require ESM v8.");
        }
    }

    static void ValidateV10EventRoutesVersion(SemanticApplication application, SemanticVersion version)
    {
        var slices = application.Modules.SelectMany(module => module.Features).SelectMany(AllSlices);
        var usesV10 = slices.Any(UsesProductionRoutesOrObserverFilters);
        if (usesV10 && !version.IsAtLeast(SemanticVersion.V10))
        {
            throw new InvalidSemanticContract("Production routes and observer filters require ESM v10.");
        }

        var usesReactionIdentity = slices.Any(slice => slice.Reactions.Any(reaction => reaction.RunsAs is not null));
        if (!usesV10 && !usesReactionIdentity && version == SemanticVersion.V10)
        {
            throw new InvalidSemanticContract("An ESM v10 model must use a reaction system identity, production route or observer filter.");
        }
    }

    static bool UsesProductionRoutesOrObserverFilters(SemanticSlice slice) =>
        slice.Commands.Any(command => command.Produces.Any(produced => produced.Route is not null)) ||
        slice.Reactions.Any(reaction => reaction.From is not null) ||
        slice.Reducers.Any(reducer => reducer.From is not null);

    private sealed partial class ValidationContext
    {
        readonly SemanticApplication _eventRoutesApplication;

        void ValidateCommandRoute(SemanticCommand command)
        {
            foreach (var produced in command.Produces.Where(produced => produced.Route is not null))
            {
                ValidateProductionRoute(command, produced);
            }

            if (command.Route is not { } route)
            {
                return;
            }

            ValidateBoundRoute(command, route);
            var (source, stream) = SemanticEventRouting.Resolve(_eventRoutesApplication, route.Source, route.Stream);
            RequireObjects(route.StreamIdParts, nameof(route.StreamIdParts), "command stream identity part");
            ValidateRouteShape(stream, route.StreamId is not null, [.. route.StreamIdParts.Select(part => part.Part)]);
            if (source.IdentifierType is { } identifier && HasIncompatibleCommandSource(command, identifier))
            {
                throw new InvalidSemanticContract("A routed command identifier and production destinations must have the source's identifier type.");
            }
        }

        void ValidateProductionRoute(SemanticCommand command, SemanticProducedEvent produced)
        {
            var route = produced.Route!;
            ValidateBoundRoute(command, route);
            var (source, _) = SemanticEventRouting.Resolve(_eventRoutesApplication, route.Source, route.Stream);
            if (source.IdentifierType is { } type && ProducedEventSourceType(command, produced) != type)
            {
                throw new InvalidSemanticContract("A production destination must have its override source's identifier type.");
            }
        }

        bool HasIncompatibleCommandSource(SemanticCommand command, SemanticTypeReference identifier) =>
            command.Properties.Any(property => property.IsIdentifier && property.Type != identifier) ||
            (command.Destination is { } destination && destination.Type != identifier) ||
            command.Produces.Any(produced => HasIncompatibleInheritedSource(command, produced, identifier));

        bool HasIncompatibleInheritedSource(SemanticCommand command, SemanticProducedEvent produced, SemanticTypeReference identifier) =>
            produced.Route is null && ProducedEventSourceType(command, produced) is { } type && type != identifier;

        void ValidateBoundRoute(SemanticCommand command, SemanticCommandRoute route)
        {
            var (_, stream) = SemanticEventRouting.Resolve(_eventRoutesApplication, route.Source, route.Stream);
            RequireObjects(route.StreamIdParts, nameof(route.StreamIdParts), "production stream identity part");
            ValidateRouteShape(stream, route.StreamId is not null, [.. route.StreamIdParts.Select(part => part.Part)]);
            if (route.StreamId is { } expression) ValidateRouteMapping(command, expression, stream.StreamIdType!, stream.StreamIdPrefix);
            for (var index = 0; index < route.StreamIdParts.Length; index++)
            {
                ValidateRouteMapping(command, route.StreamIdParts[index].Value, stream.StreamIdParts[index].Type, stream.StreamIdPrefix, index);
            }
        }

        void ValidateRouteMapping(SemanticCommand command, SemanticExpression expression, SemanticTypeReference type, string? prefix, int? partIndex = null)
        {
            if (expression is SemanticValueExpression { Kind: SemanticExpressionKind.Value } literal)
            {
                ValidateRouteLiteral(type, literal.Value, prefix, partIndex);
                return;
            }
            if (expression is not SemanticResolvedExpression { Kind: SemanticExpressionKind.Resolved, Root: SemanticExpressionRootKind.Command, Source: SemanticExpressionSourceKind.Property } reference ||
                command.Properties.SingleOrDefault(property => property.Id == reference.Target) is not { IsGenerated: false, Type.IsOptional: false, Type.IsCollection: false } property || property.Type != type)
            {
                throw new InvalidSemanticContract("A stream identity mapping must read a direct required, non-generated scalar property of its command with the declared type, or a literal.");
            }
        }

        void ValidateRouteLiteral(SemanticTypeReference type, SemanticValue value, string? prefix, int? partIndex)
        {
            _valueValidator.ValidateVariant(value);
            var stream = new SemanticEventStream(default, "literal", "literal") { StreamIdType = type, StreamIdPrefix = partIndex is null ? prefix : null };
            var source = new SemanticEventSource(default, "literal", "literal", []);

            // A composite delimiter separates parts without affecting NFC, but escaped part text can compose.
            if (!SemanticEventRouting.TryFormat(source, stream, value, [], _eventRoutesApplication.Concepts, out var route, out _) ||
                (prefix is not null && partIndex is not null && !SemanticStreamIdFormatter.TryPrefixCompositePart(prefix, partIndex == 0, route!.StreamId!, out _)))
            {
                throw new InvalidSemanticContract("A stream identity literal must be a valid portable scalar value of its declared type.");
            }
        }

        void ValidateRouteShape(SemanticEventStream stream, bool scalar, ImmutableArray<string> parts)
        {
            if (stream.StreamIdType is not null)
            {
                ValidateScalarRouteShape(scalar, parts);
                return;
            }

            if (!stream.StreamIdParts.IsEmpty)
            {
                ValidateCompositeRouteShape(stream, scalar, parts);
                return;
            }

            if (scalar || !parts.IsEmpty)
            {
                throw new InvalidSemanticContract("An unkeyed stream cannot carry stream identity mappings.");
            }
        }

        void ValidateScalarRouteShape(bool scalar, ImmutableArray<string> parts)
        {
            if (!scalar || !parts.IsEmpty)
            {
                throw new InvalidSemanticContract("A scalar stream requires exactly one scalar stream identity mapping.");
            }
        }

        void ValidateCompositeRouteShape(SemanticEventStream stream, bool scalar, ImmutableArray<string> parts)
        {
            if (scalar || !parts.SequenceEqual(stream.StreamIdParts.Select(part => part.Name), StringComparer.Ordinal))
            {
                throw new InvalidSemanticContract("Composite stream identity mappings must cover all declared parts exactly once in declaration order.");
            }
        }
    }
}
