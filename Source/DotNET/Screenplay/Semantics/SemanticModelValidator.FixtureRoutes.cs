// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    private sealed partial class ValidationContext
    {
        void ValidateFixtureRoute(SemanticFixtureRoute? route, bool unrouted, bool then, SemanticEventSourceIdentity? eventSource, SemanticId eventContract)
        {
            if (unrouted && (!then || route is not null))
            {
                throw new InvalidSemanticContract("unrouted is true-only, then-only and exclusive with route.");
            }

            if (route is null)
            {
                return;
            }

            if (!then && eventSource is null)
            {
                throw new InvalidSemanticContract("A routed history or append fixture requires an event source identity.");
            }

            var (source, stream) = SemanticEventRouting.Resolve(_eventRoutesApplication, route.Source, route.Stream);
            ValidateFixtureStreamIdentity(route, source, stream);

            // Even a then fixture without 'for' must resolve the source type rather than guess.
            _ = FixtureEventSourceType(route, eventContract);
        }

        void ValidateFixtureStreamIdentity(SemanticFixtureRoute route, SemanticEventSource source, SemanticEventStream stream)
        {
            RequireObjects(route.StreamIdParts, nameof(route.StreamIdParts), "fixture stream identity part");
            ValidateRouteShape(stream, route.StreamId is not null, [.. route.StreamIdParts.Select(part => part.Part)]);
            if (route.StreamId is { } scalar)
            {
                _valueValidator.ValidateVariant(scalar);
            }

            foreach (var part in route.StreamIdParts)
            {
                _valueValidator.ValidateVariant(part.Value);
            }

            if (!SemanticEventRouting.TryFormat(source, stream, route.StreamId, route.StreamIdParts, _eventRoutesApplication.Concepts, out _, out _))
            {
                throw new InvalidSemanticContract("A fixture route must carry valid portable stream identity literals.");
            }
        }

        SemanticTypeReference UnroutedFixtureSourceType(SemanticId eventContract)
        {
            var type = _events[eventContract].Origin is not null
                ? SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Text)
                : DeclaredFixtureEventSourceType(_commands.Values, _reactions, _captures.Values, AllSlices(_eventRoutesApplication).SelectMany(slice => slice.Projections), _readModels.Values, eventContract);
            ValidateComplianceIdentity(type);
            return type;
        }

        SemanticTypeReference FixtureEventSourceType(SemanticFixtureRoute? route, SemanticId eventContract) => route is null
            ? UnroutedFixtureSourceType(eventContract)
            : SemanticEventRouting.FixtureSourceType(_eventRoutesApplication, route, eventContract, out _) ??
                throw new InvalidSemanticContract("A routed fixture requires an identifier on its source or one unambiguous producer destination type.");
    }
}
