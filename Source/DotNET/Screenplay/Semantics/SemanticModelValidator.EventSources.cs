// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    static void ValidateStreamIdPrefixVersion(SemanticApplication application, SemanticVersion version) => ValidateFeatureVersion(
        EsmSchemaV87Support.UsesStreamIdPrefixes(application),
        version,
        EsmSchemaV87Support.Semantic,
        "An ESM v87 model must declare a stream id prefix.",
        "A stream id prefix requires ESM v87.");

    private sealed partial class ValidationContext
    {
        void RegisterEventSources(SemanticApplication application)
        {
            RequireObjects(application.EventSources, nameof(application.EventSources), "event source");
            RejectDuplicateNames(application.EventSources.Select(source => source.Name), "event source");
            RejectDuplicateNames(application.EventSources.Select(source => source.SourceKind), "stored event source");
            foreach (var source in application.EventSources)
            {
                RegisterEventSource(source);
            }
        }

        void RegisterEventSource(SemanticEventSource source)
        {
            Register(source.Id, source.Name, "event source");
            if (string.IsNullOrWhiteSpace(source.SourceKind) || source.SourceKind == "Default")
            {
                throw new InvalidSemanticContract("A stored event source name must be non-empty and cannot be Default.");
            }

            RequireObjects(source.Streams, nameof(source.Streams), "event stream");
            RejectDuplicateNames(source.Streams.Select(stream => stream.Name), "event stream");
            RejectDuplicateNames(source.Streams.Select(stream => stream.StreamKind), "stored event stream");
            foreach (var stream in source.Streams)
            {
                RegisterEventStream(stream);
            }
        }

        void RegisterEventStream(SemanticEventStream stream)
        {
            Register(stream.Id, stream.Name, "event stream");
            if (string.IsNullOrWhiteSpace(stream.StreamKind))
            {
                throw new InvalidSemanticContract("A stored stream name cannot be empty.");
            }

            RequireObjects(stream.StreamIdParts, nameof(stream.StreamIdParts), "stream identity part");
            if ((stream.StreamIdType is not null && !stream.StreamIdParts.IsEmpty) || stream.StreamIdParts.Length == 1)
            {
                throw new InvalidSemanticContract("A stream identity must be unkeyed, scalar or composed of at least two parts, never mixed.");
            }

            RejectDuplicateNames(stream.StreamIdParts.Select(part => part.Name), "stream identity part");
            if (stream.StreamIdParts.Any(part => string.IsNullOrWhiteSpace(part.Name)))
            {
                throw new InvalidSemanticContract("A stream identity part name cannot be empty.");
            }
        }

        void ValidateEventSources()
        {
            foreach (var source in _eventRoutesApplication.EventSources)
            {
                ValidateEventSourceIdentifier(source.IdentifierType);
                foreach (var stream in source.Streams)
                {
                    ValidateStreamIdentity(stream);
                }
            }
        }

        void ValidateEventSourceIdentifier(SemanticTypeReference? identifier)
        {
            if (identifier is null)
            {
                return;
            }

            ValidateTypeReference(identifier);
            ValidateComplianceIdentity(identifier);
            if (identifier.IsOptional || identifier.IsCollection || identifier.Kind == SemanticTypeReferenceKind.CompositeType)
            {
                throw new InvalidSemanticContract("An event source identifier must be a required scalar type.");
            }
        }

        void ValidateStreamIdentity(SemanticEventStream stream)
        {
            if (stream.StreamIdPrefix is { } prefix && ((stream.StreamIdType is null && stream.StreamIdParts.IsEmpty) || !SemanticStreamIdFormatter.IsValidPrefix(prefix)))
            {
                throw new InvalidSemanticContract("A stream id prefix requires a stream key and nonempty Unicode NFC text without control characters.");
            }

            if (stream.StreamIdType is { } type)
            {
                ValidateStreamIdType(type);
            }

            foreach (var part in stream.StreamIdParts)
            {
                ValidateStreamIdType(part.Type);
            }
        }

        void ValidateStreamIdType(SemanticTypeReference type)
        {
            ValidateTypeReference(type);
            ValidateComplianceIdentity(type);
            _ = SemanticEventRouting.ScalarKind(type, _eventRoutesApplication.Concepts);
        }

        void ValidateObserverFilter(SemanticObserverFilter? filter)
        {
            if (filter is null) return;
            if (!_semanticVersion.IsAtLeast(SemanticVersion.V10)) throw new InvalidSemanticContract("Observer filters require ESM v10.");
            var source = _eventRoutesApplication.EventSources.SingleOrDefault(source => source.Id == filter.Source) ??
                throw new InvalidSemanticContract("An observer filter requires a declared event source.");
            if (filter.Stream is { } stream && !source.Streams.Any(value => value.Id == stream))
            {
                throw new InvalidSemanticContract("An observer filter stream must belong to its event source.");
            }
        }
    }
}
