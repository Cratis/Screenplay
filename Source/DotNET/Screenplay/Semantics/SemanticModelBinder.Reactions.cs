// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        readonly Dictionary<SemanticId, (SemanticAddress Address, SliceSyntax Slice)> _automationSlices = [];

        internal bool UsesV6 { get; set; }

        internal bool UsesReactionIdentity { get; private set; }

        static string ReactionReadsDiagnostic(string reaction, string readModel, bool hasBody) => hasBody
            ? $"Reaction '{reaction}' has an implementation body and reads '{readModel}', but ESM v6 cannot protect that decision dependency (decision 0006). A reaction body has no read access (decision 0121): return or invoke a command and put the decision in that command's declarative 'require' or mappings."
            : $"Reaction '{reaction}' reads '{readModel}' before producing directly, but ESM v6 cannot protect that decision dependency (decision 0006). Invoke a command from the reaction and put the decision in that command's declarative 'require' or mappings.";

        static IEnumerable<SemanticSlice> AllBoundSlices(SemanticFeature feature) =>
            feature.Slices.Concat(feature.Features.SelectMany(AllBoundSlices));

        static string ReactionTriggerSource(ReactionTriggerSyntax trigger) => trigger.Source switch
        {
            NamedTriggerSourceSyntax named => $"when {named.Name}",
            IntervalTriggerSourceSyntax interval => $"every {interval.Amount.ToString(CultureInfo.InvariantCulture)} {interval.Unit}",
            ScheduleTriggerSourceSyntax schedule => $"at {schedule.Time.ToString("HH':'mm", CultureInfo.InvariantCulture)}/{schedule.DayOfWeek}/{schedule.DayOfMonth?.ToString(CultureInfo.InvariantCulture)}",
            _ => throw new InvalidSemanticContract("An unknown reaction trigger source cannot identify an implementation.")
        };

        static bool HasInvalidReactionRoles(ImmutableArray<string> roles) =>
            roles.Any(string.IsNullOrWhiteSpace) || roles.Distinct(StringComparer.Ordinal).Count() != roles.Length;

        // Reactions invoke commands of any slice, so they bind once every command has.
        ImmutableArray<SemanticModule> AttachAutomation(ImmutableArray<SemanticModule> modules)
        {
            if (_automationSlices.Count == 0)
            {
                return modules;
            }

            var commands = modules.SelectMany(module => module.Features).SelectMany(AllBoundSlices).SelectMany(slice => slice.Commands)
                .GroupBy(command => command.Name, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Count() == 1 ? group.Single() : null, StringComparer.Ordinal);
            return [.. modules.Select(module => module with { Features = [.. module.Features.Select(feature => AttachAutomation(feature, commands))] })];
        }

        SemanticFeature AttachAutomation(SemanticFeature feature, Dictionary<string, SemanticCommand?> commands) => feature with
        {
            Features = [.. feature.Features.Select(nested => AttachAutomation(nested, commands))],
            Slices = [.. feature.Slices.Select(slice => _automationSlices.TryGetValue(slice.Id, out var declared)
                ? slice with
                {
                    Reactions = [.. declared.Slice.Reactions.Select(reaction => BindReaction(declared.Address, reaction, commands))],
                    Captures = [.. declared.Slice.Captures.Select(capture => BindCapture(declared.Address, capture)).OfType<SemanticCapture>()]
                }
                : slice)]
        };

        SemanticReaction BindReaction(SemanticAddress slice, ReactionSyntax reaction, Dictionary<string, SemanticCommand?> commands)
        {
            UsesV6 = true;
            var runsAs = BindReactionIdentity(reaction);
            if (reaction.Documentation is not null)
            {
                Information(DiagnosticCodes.ReportOnlySemanticSyntax, $"Reaction '{reaction.Name}' documentation is authoring metadata.", reaction.Location);
            }

            if (reaction.Description is not null)
            {
                Information(DiagnosticCodes.ReportOnlySemanticSyntax, $"Reaction '{reaction.Name}' description is authoring metadata.", reaction.Location);
            }

            var id = Resolve(SemanticAddress.ForReaction(slice, reaction.Name), reaction.Location);
            var triggers = reaction.Triggers.Select(trigger => BindReactionTrigger(slice, reaction, trigger, commands)).OfType<SemanticReactionTrigger>();
            var boundTriggers = triggers.ToImmutableArray();
            if (reaction.From is not null && boundTriggers.Any(trigger => trigger.Kind != SemanticReactionTriggerKind.Event))
            {
                Error(DiagnosticCodes.InvalidObserverFilter, "A filtered reaction requires only declared event triggers.", reaction.From.Location);
            }

            return new(id, reaction.Name, boundTriggers) { From = BindObserverFilter(reaction.From), RunsAs = runsAs };
        }

        SemanticReactionIdentity? BindReactionIdentity(ReactionSyntax reaction)
        {
            if (reaction.RunsAs is not { } identity) return null;

            var roles = identity.Roles.ToImmutableArray();
            if (identity.Kind != "system" || HasInvalidReactionRoles(roles))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, "A reaction identity must be system with non-blank, distinct roles.", identity.Location);
                return null;
            }

            UsesReactionIdentity = true;
            return new(SemanticReactionIdentityKind.System, [.. roles.Order(StringComparer.Ordinal)]);
        }

        SemanticReactionTrigger? BindReactionTrigger(
            SemanticAddress slice,
            ReactionSyntax reaction,
            ReactionTriggerSyntax trigger,
            Dictionary<string, SemanticCommand?> commands)
        {
            var source = ReactionTriggerSource(trigger);
            var requirement = RequireImplementation(SemanticImplementationRole.ReactionEffect, slice, trigger.File, trigger.Code, $"{reaction.Name}/{source}");
            if (trigger.Description is not null)
            {
                Information(DiagnosticCodes.ReportOnlySemanticSyntax, $"Reaction '{reaction.Name}' trigger description is authoring metadata.", trigger.Location);
            }

            ReportReactionReads(reaction, trigger, requirement is not null);
            if (OccurrenceOf(reaction, trigger) is not { } occurrence) return null;

            var (bound, root, values) = occurrence;
            foreach (var data in trigger.Data.Where(data => !values.ContainsKey(data.Name)))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Reaction '{reaction.Name}' takes '{data.Name}', which its trigger does not carry.", data.Location);
            }

            var scope = new ReactionOccurrence(reaction, bound.Kind, root, values);
            var where = reaction.Where is null ? null : BindCondition(reaction.Where, values);
            var produces = (trigger.Produces ?? []).Select(produced => BindReactionProduces(scope, produced)).OfType<SemanticProducedEvent>();
            var invokes = (trigger.Invokes ?? []).Select(invoked => BindInvocation(scope, invoked, commands)).OfType<SemanticInvocation>();
            return bound with
            {
                Where = where,
                Produces = [.. produces],
                Invokes = [.. invokes],
                RequirementId = requirement?.RequirementId
            };
        }

        void ReportReactionReads(ReactionSyntax reaction, ReactionTriggerSyntax trigger, bool hasBody)
        {
            foreach (var reads in trigger.Reads ?? [])
            {
                if ((trigger.Produces ?? []).Any() || hasBody)
                {
                    Error(DiagnosticCodes.UnsupportedSemanticSyntax, ReactionReadsDiagnostic(reaction.Name, reads.ReadModel, hasBody), reads.Location);
                }
                else
                {
                    Information(DiagnosticCodes.ReportOnlySemanticSyntax, $"Reaction '{reaction.Name}' invokes commands; the invoked commands must declare and protect their own decision reads (decision 0006).", reads.Location);
                }
            }
        }

        readonly record struct ReactionOccurrence(
            ReactionSyntax Reaction,
            SemanticReactionTriggerKind Kind,
            SemanticExpressionRootKind Root,
            Dictionary<string, SemanticProperty> Values);
    }
}
