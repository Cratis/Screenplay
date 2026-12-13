// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        static bool HasRoutedCommand(CommandSyntax command) => command.Stream is not null || command.Handler?.PossibleEvents?.Events.Any(entry => entry.Stream is not null) == true;

        // Capture syntax, like its ESM append, has no output route; source filters do not route appends.
        IEnumerable<(SemanticId EventContract, SemanticObserverFilter? Route)> DecisionReadProducers() =>
            AllSlices().SelectMany(entry => entry.Slice.Commands.SelectMany(DecisionReadCommandProducers)
                .Concat((entry.Slice.Reactions ?? []).SelectMany(reaction => reaction.Triggers).SelectMany(trigger =>
                    (trigger.Produces ?? []).Concat((trigger.Invokes ?? []).SelectMany(invocation => invocation.OnRefused).SelectMany(branch => branch.Produces)))
                    .Select(produced => (DecisionReadEvent(produced.Event), DecisionReadProducerScope(produced.Stream))))
                .Concat((entry.Slice.Captures ?? []).SelectMany(capture => capture.Appends.Concat(capture.Children.SelectMany(child => child.Appends)).Concat(capture.Nested.SelectMany(nested => nested.Appends)))
                    .Select(append => (DecisionReadEvent(append.Event), (SemanticObserverFilter?)null))));

        IEnumerable<(SemanticId EventContract, SemanticObserverFilter? Route)> DecisionReadCommandProducers(CommandSyntax command) =>
            command.Produces.Select(produced => (DecisionReadEvent(produced.Event), DecisionReadProducerScope(produced.Stream ?? command.Stream)))
                .Concat((command.Handler?.PossibleEvents?.Events ?? []).Select(possible => (DecisionReadEvent(possible.Event), DecisionReadProducerScope(possible.Stream ?? command.Stream))));

        SemanticObserverFilter? DecisionReadProducerScope(CommandStreamSyntax? route)
        {
            if (route is null) return null;
            if (_eventSources.TryGetValue(route.EventSource, out var source) && source.Streams.FirstOrDefault(stream => stream.Name == route.Stream) is { } stream)
                return new(source.Id, stream.Id);

            // Keep invalid routes distinct from unrouted writes; the route binder reports the invalid declaration.
            return new(default);
        }

        SemanticId DecisionReadEvent(string name) => _events.TryGetValue(name, out var fact) ? fact.Contract.Id : default;
    }
}
