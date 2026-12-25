// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    private sealed partial class ValidationContext
    {
        static bool HasUnassignedRequiredProperty(ImmutableArray<SemanticProperty> properties, HashSet<SemanticId> assigned) =>
            properties.Any(property => !property.Type.IsOptional && !assigned.Contains(property.Id));

        void ValidateSpecificationEvent(SemanticSpecificationEvent value, bool then = false)
        {
            if (value.EventSource is not null && _semanticVersion == SemanticVersion.V1)
            {
                throw new InvalidSemanticContract("A specification event source requires ESM v2.");
            }

            if (!_events.TryGetValue(value.EventContract, out var eventContract))
            {
                throw new InvalidSemanticContract($"Specification event '{value.EventContract}' is unresolved.");
            }

            ValidatePropertyValues(value.Values, eventContract.Properties, true);
            ValidateFixtureRoute(value.Route, value.Unrouted, then, value.EventSource, value.EventContract);
            ValidateExpectedTags(value, then);
            if (value.EventSource is not null)
            {
                ValidateForeignFixtureSource(value.EventSource, value.EventContract);
                ValidateEventSource(value.EventSource, FixtureEventSourceType(value.Route, value.EventContract), _events[value.EventContract].Name);
            }
        }

        void ValidateExpectedTags(SemanticSpecificationEvent value, bool then)
        {
            if (value.ExpectedTags is not { } expectedTags) return;
            if (!then)
            {
                throw new InvalidSemanticContract("An expected tag set is allowed only on a then event.");
            }

            if (expectedTags.IsDefault || expectedTags.Any(string.IsNullOrWhiteSpace))
            {
                throw new InvalidSemanticContract("An expected tag must be non-empty text.");
            }
        }

        void ValidateForeignFixtureSource(SemanticEventSourceIdentity source, SemanticId eventContract)
        {
            if (_events[eventContract].Origin is not null && (source.Value is not SemanticTextValue text || string.IsNullOrWhiteSpace(text.Value)))
            {
                throw new InvalidSemanticContract("A foreign event source fixture requires non-empty text.");
            }
        }

        void ValidateEventSource(SemanticEventSourceIdentity source, SemanticTypeReference? requiredType, string? eventName = null)
        {
            if (source.Type.IsCollection || source.Type.IsOptional || (requiredType is not null && source.Type != requiredType))
            {
                throw new InvalidSemanticContract(requiredType is not null && eventName is not null
                    ? _valueValidator.EventSourceMismatch(requiredType, eventName, $"'{_valueValidator.DescribeType(source.Type)}'")
                    : _valueValidator.EventSourceTypeRequirement(requiredType));
            }

            _valueValidator.ValidateSpecificationEventSource(source.Value, source.Type, eventName);
            UsesExactNumberLiterals = UsesExactNumberLiterals || ContainsExactNumberLiteral(source.Value);
        }

        void ValidateSpecificationReadModel(SemanticSpecificationReadModel state, bool requireExact, bool requireIdentifier, SemanticKeyedQuery? query = null)
        {
            if (!_readModels.TryGetValue(state.ReadModel, out var readModel))
            {
                throw new InvalidSemanticContract($"Specification read model '{state.ReadModel}' is unresolved.");
            }

            var properties = query?.Tones is { } tone
                ? readModel.Properties.Add(tone.WordsProperty(query.Id)).Add(tone.ToneProperty(query.Id))
                : readModel.Properties;
            if (query is not null) properties = properties.AddRange(query.ComputedFields.Select(field => field.ResultProperty(query.Id, readModel)));
            var keys = ReadModelKeyProperties(readModel);
            if (keys.Length > 1)
            {
                ValidateReadModelKeyValue(readModel, state.Key, "specification read model key");
                ValidatePropertyValues(state.Values, properties, requireExact);
                foreach (var part in SemanticKeyPartValues.Require(state.Key, keys.Select(property => property.Id)))
                {
                    var value = state.Values.SingleOrDefault(value => value.TargetProperty == part.TargetProperty)?.Value;
                    if (IsInconsistentIdentifier(part.Value, value, requireIdentifier))
                    {
                        throw new InvalidSemanticContract("A specification read model key must equal its identifier property value.");
                    }
                }
                return;
            }
            var identifier = keys[0];
            ValidateValue(state.Key, identifier.Type, "specification read model key");
            ValidatePropertyValues(state.Values, properties, requireExact);
            var identifierValue = state.Values.SingleOrDefault(_ => _.TargetProperty == identifier.Id)?.Value;
            if (IsInconsistentIdentifier(state.Key, identifierValue, requireIdentifier))
            {
                throw new InvalidSemanticContract("A specification read model key must equal its identifier property value.");
            }
        }

        bool IsInconsistentIdentifier(SemanticValue key, SemanticValue? identifierValue, bool requireIdentifier) =>
            identifierValue is null ? requireIdentifier : !SemanticValueRules.AreEqual(key, identifierValue);

        void ValidateSpecificationQuery(SemanticSpecificationQueryResult result, bool rejectsQuery, SemanticCaller? caller, bool denied)
        {
            if (!_queries.TryGetValue(result.Query, out var query))
            {
                throw new InvalidSemanticContract($"Specification query '{result.Query}' is unresolved.");
            }

            if (!SemanticCallerQueryKeys.HasSource(query) || SemanticCallerQueryKeys.Fill(query, result.Key, caller) is not null)
            {
                if (!query.KeyParts.IsEmpty) ValidateReadModelKeyValue(_readModels[query.ReadModel], result.Key, "specification query key");
                if (query.Argument is not null) ValidateValue(result.Key, query.Argument.Type, "specification query key");
            }
            else if (!denied || caller is null)
            {
                throw new InvalidSemanticContract("A query specification must provide a caller with the required identity value or assert denial.");
            }
            SemanticQueryFilterRules.ValidateValues(query, result.Filters, (value, type, description) => ValidateValue(value, type, description));
            RequireObjects(result.Results, nameof(result.Results), "specification query result state");
            if (!rejectsQuery && !IsValidResultCount(query.Cardinality, result.Results.Length))
            {
                throw new InvalidSemanticContract("A specification query result count does not match its cardinality.");
            }

            var keyProperty = query.KeyProperty is { } queryKeyProperty
                ? _readModels[query.ReadModel].Properties.Single(_ => _.Id == queryKeyProperty)
                : null;
            foreach (var state in result.Results)
            {
                ValidateQueryResultState(query, keyProperty, result, state);
            }

            RejectDuplicateReadModelStates(result.Results, "query result read model");
        }

        bool IsValidResultCount(SemanticQueryCardinality cardinality, int count) => cardinality switch
        {
            SemanticQueryCardinality.One => count == 1,
            SemanticQueryCardinality.ZeroOrOne => count <= 1,
            SemanticQueryCardinality.Many => true,
            _ => false
        };

        void ValidateQueryResultState(
            SemanticKeyedQuery query,
            SemanticProperty? keyProperty,
            SemanticSpecificationQueryResult result,
            SemanticSpecificationReadModel state)
        {
            if (state.ReadModel != query.ReadModel)
            {
                throw new InvalidSemanticContract("A specification query result uses the wrong read model or key.");
            }

            ValidateSpecificationReadModel(state, false, false, query);
            if (keyProperty is null)
            {
                return;
            }

            var queryKeyValue = state.Values.SingleOrDefault(_ => _.TargetProperty == keyProperty.Id)?.Value;
            if (queryKeyValue is null && keyProperty.IsIdentifier)
            {
                queryKeyValue = QueryResultIdentifierValue(state, keyProperty);
            }

            if (!MatchesQueryKey(state, keyProperty, queryKeyValue, result.Key))
            {
                throw new InvalidSemanticContract("A specification query result uses the wrong read model or key.");
            }
        }

        bool MatchesQueryKey(SemanticSpecificationReadModel state, SemanticProperty keyProperty, SemanticValue? queryKeyValue, SemanticValue resultKey) =>
            queryKeyValue is not null && SemanticValueRules.AreEqual(queryKeyValue, resultKey) &&
            (!keyProperty.IsIdentifier || SemanticValueRules.AreEqual(QueryResultIdentifierValue(state, keyProperty), resultKey));

        SemanticValue QueryResultIdentifierValue(SemanticSpecificationReadModel state, SemanticProperty property)
        {
            var keys = ReadModelKeyProperties(_readModels[state.ReadModel]);

            return keys.Length == 1
                ? state.Key
                : SemanticKeyPartValues.Require(state.Key, keys.Select(key => key.Id)).Single(part => part.TargetProperty == property.Id).Value;
        }

        void ValidateSpecificationError(SemanticSpecificationError error)
        {
            if (!IsAdmittedRejection(error))
            {
                throw new InvalidSemanticContract("A specification rejection must be bare, message-only, or contain both a non-empty code and message.");
            }
        }

        bool IsAdmittedRejection(SemanticSpecificationError error) => error.Code is null
            ? error.Message is null || error.Message.Length > 0
            : error.Code.Length > 0 && !string.IsNullOrEmpty(error.Message);

        void ValidatePropertyValues(
            ImmutableArray<SemanticPropertyValue> values,
            ImmutableArray<SemanticProperty> targetProperties,
            bool requireExact,
            HashSet<SemanticId>? routedInputs = null)
        {
            RequireObjects(values, nameof(values), "property value");
            var targets = Properties(targetProperties);
            var assigned = new HashSet<SemanticId>();
            foreach (var value in values)
            {
                RejectNull(value.Value, "semantic value");
                if (!assigned.Add(value.TargetProperty))
                {
                    throw new InvalidSemanticContract($"Property value target '{value.TargetProperty}' is duplicated.");
                }

                if (!targets.TryGetValue(value.TargetProperty, out var target))
                {
                    throw new InvalidSemanticContract($"Property value target '{value.TargetProperty}' is unresolved.");
                }

                ValidateValue(value.Value, target.Type, "property value", routedInputs?.Contains(target.Id) == true);
            }

            if (requireExact && HasUnassignedRequiredProperty(targetProperties, assigned))
            {
                throw new InvalidSemanticContract("A specification property value shape must assign every target exactly once.");
            }
        }

        void RejectDuplicateReadModelStates(
            ImmutableArray<SemanticSpecificationReadModel> states,
            string description) =>
            RejectDuplicateKeys(states, state => state.ReadModel, state => state.Key, $"A specification contains a duplicated {description} state key.");

        void RejectDuplicateAbsentReadModels(ImmutableArray<SemanticSpecificationAbsentReadModel> states) =>
            RejectDuplicateKeys(states, state => state.ReadModel, state => state.Key, "A specification contains a duplicated absent read model key.");

        void RejectDuplicateQueryExpectations(ImmutableArray<SemanticSpecificationQueryResult> results)
        {
            for (var first = 0; first < results.Length; first++)
            {
                for (var second = first + 1; second < results.Length; second++)
                {
                    if (results[first].Query == results[second].Query &&
                        SemanticValueRules.AreEqual(results[first].Key, results[second].Key) &&
                        SemanticQueryFilterRules.SameValues(results[first].Filters, results[second].Filters))
                    {
                        throw new InvalidSemanticContract("A specification contains a duplicated query expectation key.");
                    }
                }
            }
        }

        void RejectDuplicateKeys<T>(ImmutableArray<T> items, Func<T, SemanticId> owner, Func<T, SemanticValue> key, string message)
        {
            for (var first = 0; first < items.Length; first++)
            {
                for (var second = first + 1; second < items.Length; second++)
                {
                    if (owner(items[first]) == owner(items[second]) &&
                        SemanticValueRules.AreEqual(key(items[first]), key(items[second])))
                    {
                        throw new InvalidSemanticContract(message);
                    }
                }
            }
        }

        void RequireSpecificationArrays(SemanticSpecification specification)
        {
            RequireObjects(specification.GivenEvents, nameof(specification.GivenEvents), "specification event");
            RequireObjects(specification.GivenReadModels, nameof(specification.GivenReadModels), "specification read model");
            if (specification.When is not null)
            {
                RequireObjects(specification.When.Values, nameof(specification.When.Values), "property value");
            }
            if (specification.WhenAppended is not null) RequireObjects(specification.WhenAppended.Values, nameof(specification.WhenAppended.Values), "property value");
            RequireObjects(specification.ThenEvents, nameof(specification.ThenEvents), "specification event");
            RequireObjects(specification.ThenReadModels, nameof(specification.ThenReadModels), "specification read model");
            RequireObjects(specification.ThenAbsentReadModels, nameof(specification.ThenAbsentReadModels), "specification absent read model");
            RequireObjects(specification.ThenQueries, nameof(specification.ThenQueries), "specification query result");
            RequireObjects(specification.ThenErrors, nameof(specification.ThenErrors), "specification error");
        }
    }
}
