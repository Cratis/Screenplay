// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses the body shared by <c>layout</c>, <c>screen template</c> and <c>dialog template</c> - the slots
/// they declare and the <c>arrangement</c> block arranging those slots.
/// </summary>
/// <remarks>
/// The three declarations differ only in where they sit and what they may say about their parent, so the
/// body they hold is parsed once here. Slots are declared by plain name lines; the <c>arrangement</c> block
/// then positions them, either as a responsive <c>flow</c> tree or as pixel-precise <c>freeform</c> variants.
/// </remarks>
internal static partial class ArrangementParser
{
    /// <summary>
    /// Parses the body of a layout, screen template or dialog template from its already consumed header line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="header">The consumed <see cref="SourceLine"/> holding the declaration's header.</param>
    /// <param name="keyword">The construct being parsed, used in diagnostics.</param>
    /// <param name="name">The name of the construct, used in diagnostics.</param>
    /// <param name="allowsFitsSlot">Whether the construct may declare <c>fits slot</c>.</param>
    /// <returns>The parsed <see cref="Body"/>.</returns>
    public static Body ParseBody(ParserContext context, SourceLine header, string keyword, string name, bool allowsFitsSlot) =>
        new StructureBody(context, new(keyword, name), allowsFitsSlot).Parse(header);

    static ArrangementSyntax ParseArrangement(ParserContext context, SourceLine header, StructureName structure, List<SlotSyntax> slots)
    {
        var match = ArrangementRegex().Match(header.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidArrangementDeclaration, $"Invalid arrangement declaration '{header.Content}' - expected 'arrangement flow' or 'arrangement freeform'", header.Location);
            context.SkipBlock(header.Indent);
            return new(ArrangementMode.Flow, header.Location, new ArrangementContainerSyntax(ArrangementContainerKind.Flat, [], header.Location), []);
        }

        return match.Groups[1].Value == "freeform"
            ? ParseFreeform(context, header, structure, slots)
            : ParseFlow(context, header, structure, slots);
    }

    [GeneratedRegex(@"^arrangement\s+(flow|freeform)$", RegexOptions.NonBacktracking)]
    private static partial Regex ArrangementRegex();

    readonly record struct StructureName(string Keyword, string Name);

    /// <summary>
    /// Holds what the body of a layout, screen template or dialog template declares.
    /// </summary>
    /// <param name="Slots">The slots declared, in declaration order.</param>
    /// <param name="Arrangement">The <c>arrangement</c> block, or <c>null</c> when the body only names slots.</param>
    /// <param name="FitsSlot">The slot named by <c>fits slot</c>, or <c>null</c> when the body does not say.</param>
    /// <param name="FitsSlotLocation">The source position of <c>fits slot</c>, or <c>null</c> when absent.</param>
    /// <param name="Behaviors"></param>
    /// <param name="UsedBehaviors"></param>
    /// <param name="Category"></param>
    /// <param name="TemplateType"></param>
    /// <param name="Exposes"></param>
    /// <param name="RecursiveSlots"></param>
    internal sealed record Body(
        IReadOnlyList<SlotSyntax> Slots,
        ArrangementSyntax? Arrangement,
        string? FitsSlot,
        SourceLocation? FitsSlotLocation,
        IReadOnlyList<BehaviorSyntax> Behaviors,
        IReadOnlyList<UsesBehaviorSyntax> UsedBehaviors,
        string? Category,
        string? TemplateType,
        IReadOnlyList<TemplateExposedValueSyntax> Exposes,
        IReadOnlyList<TemplateSlotSyntax> RecursiveSlots)
    {
        /// <summary>
        /// Gets the source position of the directives whose printed line a comment can follow, keyed by directive.
        /// </summary>
        public IReadOnlyDictionary<string, SourceLocation> DirectiveLocations { get; init; } = new Dictionary<string, SourceLocation>();

        /// <summary>
        /// Gets a value indicating whether the body restricts the template's scopes.
        /// </summary>
        public bool RestrictsScopes { get; init; }

        /// <summary>
        /// Gets the scopes the template may be used at when <see cref="RestrictsScopes"/> is set.
        /// </summary>
        public IReadOnlyList<string> Scopes { get; init; } = [];

        /// <summary>
        /// Gets the slice kinds the template is restricted to at <c>slice</c> scope.
        /// </summary>
        public IReadOnlyList<string> SliceKinds { get; init; } = [];

        /// <summary>
        /// Gets the template picker display name, or <c>null</c>.
        /// </summary>
        public string? DisplayName { get; init; }

        /// <summary>
        /// Gets the navigation regions a layout declares.
        /// </summary>
        public IReadOnlyList<OutletSyntax> Outlets { get; init; } = [];

        /// <summary>
        /// Gets the forms an earlier Screenplay version wrote in the body, kept for a migration.
        /// </summary>
        public IReadOnlyList<RetiredForm> RetiredForms { get; init; } = [];

        /// <summary>
        /// Gets the template picker description, or <c>null</c>.
        /// </summary>
        public string? Description { get; init; }

        /// <summary>
        /// Gets the content the template provides for its own slots.
        /// </summary>
        public IReadOnlyList<TemplateSlotContentSyntax> Content { get; init; } = [];
    }
}
