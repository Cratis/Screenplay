// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class PublicEventUsageValidator
{
    private sealed partial class SliceValidation
    {
        void ValidateDirection()
        {
            if (_slice.Type != SliceType.Translate) return;
            ValidateImplicitDirection();
            if (IsOutbound) ValidateOutboundDirection();
        }

        void ValidateImplicitDirection()
        {
            if (_slice.Direction is null && UsesPublicEvents())
            {
                _context.Error(DiagnosticCodes.PublicTranslationRequiresDirection, "A Translate slice using public events requires an explicit 'direction inbound' or 'direction outbound'. Legacy translations without public metadata remain inbound.", _slice.Location);
            }
        }

        bool UsesPublicEvents() => EventDeclarations.In(_slice).Any(@event => @event.Visibility == EventVisibility.Public) ||
            _contracts.Exists(use => use.Contract.IsPublic);

        void ValidateOutboundDirection()
        {
            var outputs = CountLocalPublicOutputs();
            if (outputs != 1)
            {
                _context.Error(DiagnosticCodes.OutboundPublicEventCount, $"Outbound Translate slice '{_slice.Name}' must produce exactly one local public event type; found {outputs}.", _slice.Location);
            }

            foreach (var capture in _slice.Captures)
            {
                _context.Error(DiagnosticCodes.TranslationConstructDirection, "An outbound translation consumes private local events, not an external-data capture. Capture belongs to inbound translation.", capture.Location);
            }
        }

        int CountLocalPublicOutputs() => _contracts.Where(use => use.Output && use.Contract.IsLocalPublic)
            .Select(use => use.Contract.Node).Distinct(ReferenceEqualityComparer.Instance).Count();

        void RecordUse((string Name, SyntaxNode Node) reference, EventContract contract, bool output, bool command)
        {
            _contracts.Add((contract, output));
            var (name, node) = reference;
            if (output) ValidateOutput(name, node.Location, contract, command);
            else ValidateInput(name, node.Location, contract);
        }

        void ValidateOutput(string name, SourceLocation location, EventContract contract, bool command)
        {
            if (command && contract.IsPublic) _context.Error(DiagnosticCodes.CommandProducesPublicEvent, $"Command cannot produce public event '{name}'; publish through an outbound Translate slice.", location);
            if (IsOutbound && !contract.IsPublic)
            {
                _context.Error(DiagnosticCodes.OutboundTranslationOutput, $"Outbound translation must produce its one local public event, not private event '{name}'.", location);
            }
            ValidatePublication(name, location, contract);
            if (IsEffectivelyInbound && !contract.IsLocalPrivate)
            {
                _context.Error(DiagnosticCodes.InboundTranslationOutput, $"Inbound translation must produce private local events, not '{name}'.", location);
            }
        }

        void ValidatePublication(string name, SourceLocation location, EventContract contract)
        {
            if (contract.IsForeign) _context.Error(DiagnosticCodes.ForeignPublicEventProduced, $"Foreign public event '{name}' cannot be produced locally; translate it into a private local event.", location);
            if (contract.IsLocalPublic && !IsOutbound)
            {
                _context.Error(DiagnosticCodes.PublicEventRequiresOutboundTranslation, $"Local public event '{name}' may only be produced by an explicitly outbound Translate slice.", location);
            }
        }

        void ValidateInput(string name, SourceLocation location, EventContract contract)
        {
            if (contract.IsForeign && !IsInbound)
            {
                _context.Error(DiagnosticCodes.ForeignPublicEventConsumer, $"Foreign public event '{name}' may only be consumed by an explicitly inbound Translate slice.", location);
            }
            if (IsOutbound && !contract.IsLocalPrivate)
            {
                _context.Error(DiagnosticCodes.OutboundTranslationInput, $"Outbound translation must consume private local events, not '{name}'.", location);
            }
            if (IsInbound && !contract.IsForeignPublic)
            {
                _context.Error(DiagnosticCodes.InboundTranslationInput, $"Explicitly inbound translation must consume foreign public events, not '{name}'.", location);
            }
        }
    }
}
