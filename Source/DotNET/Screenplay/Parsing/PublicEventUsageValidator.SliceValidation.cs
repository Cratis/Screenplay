// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Screenplay.Parsing;

internal static partial class PublicEventUsageValidator
{
    private sealed partial class SliceValidation(ApplicationSyntax application, SliceSyntax slice, DeclarationScope scope, (AuthoringProductionResolver All, AuthoringProductionResolver Events) resolvers, ParserContext context)
    {
        readonly SliceSyntax _slice = slice;
        readonly ParserContext _context = context;
        readonly List<(EventContract Contract, bool Output)> _contracts = [];

        bool IsOutbound => _slice.Type == SliceType.Translate && _slice.Direction == TranslationDirection.Outbound;
        bool IsInbound => _slice.Type == SliceType.Translate && _slice.Direction == TranslationDirection.Inbound;

        bool IsEffectivelyInbound => _slice.Type == SliceType.Translate && _slice.EffectiveDirection == TranslationDirection.Inbound;

        internal void Validate()
        {
            var collector = new PublicEventUsageCollector();
            collector.VisitSlice(_slice);
            ValidateProjectionTargets(collector);
            ValidateEventSources(collector);
            ValidateUses(collector);
            CaptureEventFixturesValidator.Validate(application, _slice, scope, resolvers.Events, _context);
            foreach (var all in collector.AllEvents) ValidateAllEvents(all);
            ValidateDirection();
        }

        void ValidateProjectionTargets(PublicEventUsageCollector collector)
        {
            var readModels = (_slice.ReadModels ?? []).Select(readModel => readModel.Name).ToHashSet(StringComparer.Ordinal);
            foreach (var (target, node) in collector.ProjectionTargets)
            {
                if (readModels.Contains(target) || Resolve(application, (resolvers.Events, scope.Segments), (target, node, false), _context) is not { } contract) continue;
                if (IsOutbound)
                {
                    RecordUse((target, node), contract, output: true, command: false);
                }
                else
                {
                    _context.Error(DiagnosticCodes.EventTargetOutsideOutboundTranslation, $"'{target}' is an event: a projection or reducer may only target an event in an explicitly outbound Translate slice.", node.Location);
                }
            }
        }

        void ValidateEventSources(PublicEventUsageCollector collector)
        {
            // An outbound slice with a capture is already refused as a whole by the translation-direction check below.
            if (IsInbound || IsOutbound) return;
            foreach (var source in collector.EventSources)
            {
                _context.Error(DiagnosticCodes.EventsSourceOutsideInboundTranslation, $"'source events' reads another application's public events and belongs to a Translate slice with 'direction inbound', not '{_slice.Name}'.", source.Location);
            }
        }

        void ValidateUses(PublicEventUsageCollector collector)
        {
            var captureOrigins = new Dictionary<SyntaxNode, string>(ReferenceEqualityComparer.Instance);
            foreach (var use in collector.Uses)
            {
                // Only 'produces' is an event/operation union. Subscriptions and capture appends name events.
                var candidates = use.Node is ProducesSyntax ? resolvers.All : resolvers.Events;
                var target = Resolve(application, (candidates, scope.Segments), (use.Name, use.Node, use.Output), _context);
                if (target is not { } contract) continue;
                RecordUse((use.Name, use.Node), contract, use.Output, use.Command);
                RecordCaptureOrigin(use.Node, contract, captureOrigins);
            }

            ValidateCaptureOrigins(_slice, captureOrigins, _context);
        }

        // 'all' really subscribes to every event type, unlike 'every', which only maps the projection's inputs.
        void ValidateAllEvents(AllSyntax all)
        {
            foreach (var @event in resolvers.All.Declarations.Select(declaration => declaration.Node).OfType<EventSyntax>())
            {
                RecordUse((@event.Name, all), new EventContract(@event, @event.Visibility, @event.Origin), output: false, command: false);
            }

            foreach (var import in application.Imports.Where(import => import.Visibility == EventVisibility.Public))
            {
                RecordUse((import.QualifiedName, all), new EventContract(import, import.Visibility, import.Origin), output: false, command: false);
            }
        }
    }
}
