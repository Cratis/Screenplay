// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Enforces public contract boundaries after the complete application has been assembled.
/// </summary>
internal static partial class PublicEventUsageValidator
{
    internal static void Validate(ApplicationSyntax application, ParserContext context)
    {
        var resolver = new AuthoringProductionResolver(application);
        var slices = ScreenplayValidator.ScopedSlices(application).ToArray();
        var events = new AuthoringProductionResolver(resolver.Declarations.Where(declaration => declaration.Kind == AuthoringProductionKind.Event));
        foreach (var (slice, scope) in slices)
        {
            ValidateOwnCaptureReactions(application, (slice, scope), events, context);
            CaptureEventFixturesValidator.ValidateEventSourceKeys(slice, context);
        }
        if (!HasPublicContracts(resolver, application, slices))
        {
            return;
        }

        foreach (var (slice, scope) in slices)
        {
            new SliceValidation(application, slice, scope, (resolver, events), context).Validate();
        }
        ValidateSeeds(application, events, context);
    }

    /// <summary>
    /// Finds the projections and reducers whose <c lang="screenplay">=&gt;</c> target resolves to an event rather than a read model.
    /// </summary>
    /// <param name="application">The assembled <see cref="ApplicationSyntax"/>.</param>
    /// <returns>The projection and reducer nodes that publish an event.</returns>
    internal static IReadOnlyList<SyntaxNode> EventTargets(ApplicationSyntax application)
    {
        var resolver = new AuthoringProductionResolver(application);
        var events = new AuthoringProductionResolver(resolver.Declarations.Where(declaration => declaration.Kind == AuthoringProductionKind.Event));
        var found = new List<SyntaxNode>();
        var diagnostics = ParserContext.ForDiagnostics();
        foreach (var (slice, scope) in ScreenplayValidator.ScopedSlices(application))
        {
            var readModels = (slice.ReadModels ?? []).Select(readModel => readModel.Name).ToHashSet(StringComparer.Ordinal);
            var targets = slice.Projections.Where(projection => projection.ReadModel is not null).Select(projection => (Target: projection.ReadModel!, Node: (SyntaxNode)projection))
                .Concat((slice.Reducers ?? []).Select(reducer => (Target: reducer.ReadModel, Node: (SyntaxNode)reducer)));
            found.AddRange(targets.Where(item => !readModels.Contains(item.Target) &&
                Resolve(application, (events, scope.Segments), (item.Target, item.Node, false), diagnostics) is not null).Select(item => item.Node));
        }

        return found;
    }

    static void ValidateSeeds(ApplicationSyntax application, AuthoringProductionResolver events, ParserContext context)
    {
        foreach (var seed in (application.Seeds ?? []).SelectMany(seed => seed.Groups).SelectMany(group => group.Events))
        {
            if (Resolve(application, (events, []), (seed.Event, seed, true), context) is not { IsPublic: true } contract) continue;
            var code = contract.IsForeign ? DiagnosticCodes.ForeignPublicEventProduced : DiagnosticCodes.PublicEventRequiresOutboundTranslation;
            context.Error(code, $"Seed cannot append public event '{seed.Event}'; public production belongs to outbound translation, and foreign contracts cannot be produced locally.", seed.Location);
        }
    }

    static void ValidateOwnCaptureReactions(ApplicationSyntax application, (SliceSyntax Slice, DeclarationScope Scope) scopedSlice, AuthoringProductionResolver events, ParserContext context)
    {
        var (slice, scope) = scopedSlice;
        if (slice.Type != SliceType.Translate || slice.Direction is not null) return;
        var collector = new PublicEventUsageCollector();
        collector.VisitSlice(slice);

        // Resolution diagnostics belong to the existing reference validators, not this co-location warning.
        var resolutionContext = ParserContext.ForDiagnostics();
        var appended = collector.Uses.Where(use => use.Node is CaptureAppendSyntax)
            .Select(use => Resolve(application, (events, scope.Segments), (use.Name, use.Node, true), resolutionContext)?.Node)
            .Where(node => node is not null).ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var reaction in slice.Reactions.Where(reaction => reaction.From is null))
        {
            var matching = reaction.Triggers.Select(trigger => trigger.Source).OfType<NamedTriggerSourceSyntax>()
                .Select(source => (source.Name, Resolve(application, (events, scope.Segments), (source.Name, source, false), resolutionContext)?.Node))
                .Where(item => item.Node is not null && appended.Contains(item.Node))
                .DistinctBy(item => item.Node, ReferenceEqualityComparer.Instance).Select(item => item.Name).ToArray();
            if (matching.Length == 0) continue;
            var message = $"Reaction '{reaction.Name}' reacts to events appended by a capture in the same directionless Translate slice ({string.Join(", ", matching)}); keep the capture in this Translate slice and move the reaction to an Automation slice.";
            context.Warning(DiagnosticCodes.DirectionlessTranslationReactsToOwnCapture, message, reaction.Location);
        }
    }

    static void RecordCaptureOrigin(SyntaxNode node, EventContract contract, Dictionary<SyntaxNode, string> captureOrigins)
    {
        if (node is CaptureSourceSettingSyntax && contract.PublicOrigin is { } origin)
        {
            captureOrigins[node] = origin;
        }
    }

    static void ValidateCaptureOrigins(SliceSyntax slice, Dictionary<SyntaxNode, string> captureOrigins, ParserContext context)
    {
        foreach (var capture in slice.Captures)
        {
            if (capture.Source is not { } source || !CaptureEventsSource.IsEvents(source)) continue;
            var origins = CaptureEventsSource.Events(source).Where(captureOrigins.ContainsKey)
                .Select(setting => captureOrigins[setting]).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            if (origins.Length < 2) continue;
            context.Error(DiagnosticCodes.CaptureEventsFromSeveralOrigins, $"The 'from' events of capture '{capture.Name}' originate from several event stores ({string.Join(", ", origins)}); a capture reads one event store - split it into one capture per origin.", source.Location);
        }
    }

    static bool HasPublicContracts(AuthoringProductionResolver resolver, ApplicationSyntax application, (SliceSyntax Slice, DeclarationScope Scope)[] slices) =>
        resolver.Declarations.Any(declaration => declaration.Node is EventSyntax { Visibility: EventVisibility.Public } or EventSyntax { Origin: not null }) ||
        application.Imports.Any(import => import.Visibility == EventVisibility.Public || import.Origin is not null) ||
        slices.Any(item => item.Slice.Direction is not null || UsesEventSource(item.Slice) || TargetsEvent(item.Slice, resolver));

    static bool TargetsEvent(SliceSyntax slice, AuthoringProductionResolver resolver) =>
        slice.Projections.Select(projection => projection.ReadModel).Concat((slice.Reducers ?? []).Select(reducer => reducer.ReadModel))
            .Any(target => target is not null && resolver.Declarations.Any(declaration => declaration.Kind == AuthoringProductionKind.Event && declaration.Name == target));

    static bool UsesEventSource(SliceSyntax slice) => slice.Captures.Any(capture => capture.Source is { } source && CaptureEventsSource.IsEvents(source));
}
