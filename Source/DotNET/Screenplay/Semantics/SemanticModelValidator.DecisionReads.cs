// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    private sealed partial class ValidationContext
    {
        readonly Dictionary<string, SemanticReadModel> _validatedDecisionReads = new(StringComparer.Ordinal);
        bool _allowDecisionReadPaths;

        void ValidateDecisionReads(SemanticCommand command)
        {
            _validatedDecisionReads.Clear();
            RequireObjects(command.Reads, nameof(command.Reads), "decision read");
            if (command.Reads.IsEmpty) return;
            if (!_semanticVersion.IsAtLeast(SemanticVersion.V25) || _eventRoutesApplication.CommandReadMode != SemanticCommandReadMode.Protected)
                throw new InvalidSemanticContract("Command reads require ESM v25 and protected command read mode.");
            RejectDuplicateNames(command.Reads.Select(read => read.Name), "decision read");
            var slices = AllSlices(_eventRoutesApplication).ToArray();
            foreach (var read in command.Reads)
            {
                if (read.Presence != SemanticDecisionReadPresence.Required || !_readModels.TryGetValue(read.ReadModel, out var view))
                    throw new InvalidSemanticContract("A decision read requires one known read model and required presence.");
                var key = command.Properties.SingleOrDefault(property => property.Id == read.Key)
                    ?? throw new InvalidSemanticContract("A decision read key must be a declared command input property.");
                if (SemanticDecisionReadAdmission.Key(key, _concepts) is { } keyRefusal)
                    throw new InvalidSemanticContract($"Decision read '{read.Name}' is unprotectable: {keyRefusal}.");
                var identifiers = view.Properties.Where(property => property.IsIdentifier).ToArray();
                if (identifiers.Length != 1) throw new InvalidSemanticContract("A decision read view must have one event-source instance key.");
                RequireCompatible(key.Type, identifiers[0].Type, "decision read key");
                if (DecisionReadRefusal(command, read, view, slices) is { } refusal)
                    throw new InvalidSemanticContract($"Decision read '{read.Name}' is unprotectable: {refusal}.");
                if (command.Reads.Count(other => other.ReadModel == read.ReadModel) > 1 && read.Name == view.Name)
                    throw new InvalidSemanticContract("Repeated reads of a view require distinguishing aliases on every read.");
                if (command.Properties.Any(property => property.Name == read.Name))
                    throw new InvalidSemanticContract("A read alias cannot collide with a command property.");
                _validatedDecisionReads.Add(read.Name, view);
            }
        }

        void ValidateReadModelStream(SemanticReadModel readModel)
        {
            if (readModel.Stream is not { } route) return;
            if (!_semanticVersion.IsAtLeast(SemanticVersion.V75) || _eventRoutesApplication.CommandReadMode != SemanticCommandReadMode.Protected || route.Stream is null)
                throw new InvalidSemanticContract("A per-stream read model requires ESM v75, protected command read mode and a declared source and stream.");
            ValidateObserverFilter(route);
            if (AllSlices(_eventRoutesApplication).Any(slice => slice.Queries.Any(query => query.ReadModel == readModel.Id)))
                throw new InvalidSemanticContract("A per-stream read model cannot be queried directly.");
        }

        SemanticDecisionReadRefusal? DecisionReadRefusal(SemanticCommand command, SemanticDecisionRead read, SemanticReadModel view, SemanticSlice[] slices)
        {
            var projections = slices.SelectMany(slice => slice.Projections).Where(projection => projection.Target == SemanticProjectionTargetKind.ReadModel && projection.ReadModel == view.Id).ToArray();
            var reducers = slices.SelectMany(slice => slice.Reducers).Where(reducer => reducer.Target == SemanticProjectionTargetKind.ReadModel && reducer.ReadModel == view.Id).ToArray();
            if (!_semanticVersion.IsAtLeast(SemanticVersion.V75) && (read.Stream is not null || read.Reducer is not null || view.Stream is not null))
                throw new InvalidSemanticContract("Stream and reducer protected read members require ESM v75.");
            if (reducers.Length > 0)
            {
                var reducer = reducers[0];
                if (read.Reducer != reducer.Name || !_semanticVersion.IsAtLeast(SemanticVersion.V75)) return SemanticDecisionReadRefusal.Reducer;
                return SemanticDecisionReadAdmission.Reducer(
                    reducers.Length,
                    projections.Length > 0,
                    view.Stream is not null || read.Stream is not null,
                    reducer.From?.Stream is not null,
                    reducer.From is not null,
                    !reducer.Transitions.IsEmpty);
            }
            if (read.Reducer is not null) return SemanticDecisionReadRefusal.Reducer;
            if (read.Stream is not null) ValidateBoundRoute(command, read.Stream);
            var route = SemanticDecisionReadAdmission.Scope(read.Stream);
            if (SemanticDecisionReadAdmission.StreamScope(view.Stream, route, false, false) is { } scopeRefusal) return scopeRefusal;
            var producers = SemanticDecisionReadAdmission.ProducerRoutes(slices);
            var routed = SemanticDecisionReadAdmission.Routed(command.Route is not null, SemanticDecisionReadAdmission.HasPossibleEventRoute(command), projections, producers, route);
            if (SemanticDecisionReadAdmission.View(projections, routed) is { } refusal) return refusal;
            return route is not null && SemanticDecisionReadAdmission.HasOtherProducers(projections, producers, route)
                ? SemanticDecisionReadRefusal.StreamScopeMismatch : null;
        }

        SemanticTypeReference ResolveDecisionReadProperty(string read, SemanticId property)
        {
            if (!_allowDecisionReadPaths || !_semanticVersion.IsAtLeast(SemanticVersion.V25) ||
                !_validatedDecisionReads.TryGetValue(read, out var view) || view.Properties.SingleOrDefault(value => value.Id == property) is not { } member)
            {
                throw new InvalidSemanticContract("A read path requires ESM v25, a declared command read and a view property, and is only admitted in requirements and produced-event mappings.");
            }
            return member.Type;
        }

        void WithDecisionReadPaths(Action validate)
        {
            var previous = _allowDecisionReadPaths;
            _allowDecisionReadPaths = true;
            try { validate(); }
            finally { _allowDecisionReadPaths = previous; }
        }
    }
}
