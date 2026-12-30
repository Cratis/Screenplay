// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;

namespace Cratis.Screenplay.Syntax.Serialization;

internal static class SyntaxJsonDefaults
{
    internal static bool Omit(SyntaxNode node, string member, object? value) =>
        ClockSyntaxDefaults.Omit(node, member, value) ||
        (node is ConstraintSyntax && (member == "bufferBefore" || member == "bufferAfter") && value is null) ||
        InvocationSyntaxDefaults.Omit(node, member, value) ||
        CompositionDefaults.Omit(node, member, value) ||
        OmitScreenDefaults(node, member, value) ||
        OmitAbsentDefaultLocale(node, member, value) ||
        OmitAbsentPlatform(node, member, value) ||
        OmitRehearsalDefaults(node, member, value) ||
        OmitTagExpectations(node, member, value) ||
        OmitUnspecifiedIdempotency(node, member, value);

    // An operation that does not say whether it is idempotent writes no member, so every syntax that predates idempotency keeps its bytes.
    static bool OmitUnspecifiedIdempotency(SyntaxNode node, string member, object? value) =>
        node is ServiceOperationSyntax && member == "idempotency" && value is ServiceOperationIdempotency.Unspecified;

    static bool OmitScreenDefaults(SyntaxNode node, string member, object? value) =>
        OmitAbsentReference(node, member, value) || OmitInputs(node, member, value) || OmitPresentation(node, member, value) || OmitElementGates(node, member, value) ||
        (node is ScreenDataSyntax && member == "filters" && value is IEnumerable<ScreenDataFilterSyntax> filters && !filters.Any());

    // A screen action or data element with no gate of its own writes no member, so every syntax that predates element gates keeps its bytes.
    static bool OmitElementGates(SyntaxNode node, string member, object? value) =>
        node is ScreenActionSyntax or ScreenDataSyntax && member == "available" && value is IEnumerable<AvailableSyntax> gates && !gates.Any();

    static bool OmitPresentation(SyntaxNode node, string member, object? value) =>
        node is ScreenActionSyntax && member == "presentation" && value is IEnumerable<PresentationValueSyntax> presentation && !presentation.Any();

    static bool OmitAbsentReference(SyntaxNode node, string member, object? value) =>
        value is null && (node, member) is
            (ScreenActionSyntax or ScreenGuardedActionSyntax or ToolbarItemSyntax, "subject") or
            (NavigationTargetSyntax, "screen") or
            (ScreenTitleSyntax, "binding");

    // An application with no default locale writes no member, so every syntax that predates decision 0172 keeps its bytes.
    static bool OmitAbsentDefaultLocale(SyntaxNode node, string member, object? value) =>
        value is null && node is ApplicationSyntax && member == "defaultLocale";

    static bool OmitAbsentPlatform(SyntaxNode node, string member, object? value) =>
        value is null && node is ApplicationSyntax && member == "platform";

    // An application without rehearsals, a setting for production and a rehearsal without a description write no member, so every syntax that predates rehearsals keeps its bytes.
    // A rehearsal without access gates or overrides, and overrides without a policy, write no member, so every rehearsal that predates rehearsal access keeps its bytes.
    static bool OmitRehearsalDefaults(SyntaxNode node, string member, object? value) =>
        (node is ApplicationSyntax && member == "rehearsals" && value is IEnumerable<RehearsalSyntax> rehearsals && !rehearsals.Any()) ||
        (node is RehearsalSyntax && member == "available" && value is IEnumerable<AvailableSyntax> gates && !gates.Any()) ||
        (value is null && (node, member) is (SystemSettingSyntax, "rehearsal") or (RehearsalSyntax, "description" or "authorize" or "overrides") or (RehearsalOverridesSyntax, "authorize"));

    static bool OmitInputs(SyntaxNode node, string member, object? value) =>
        node is ScreenActionSyntax && member == "inputs" && value is IEnumerable<InteractionArgumentSyntax> inputs && !inputs.Any();

    static bool OmitTagExpectations(SyntaxNode node, string member, object? value)
    {
        if (node is not Specifications.SpecificationEventSyntax) return false;
        return member switch
        {
            "noTags" => value is null,
            "tags" => value is IEnumerable tags && !tags.Cast<object>().Any(),
            _ => false
        };
    }
}
