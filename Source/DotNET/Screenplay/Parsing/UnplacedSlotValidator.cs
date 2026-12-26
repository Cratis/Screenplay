// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Warns when content goes into a slot whose layout or template has an arrangement that never places it, so the content is never shown.
/// </summary>
/// <remarks>
/// A slot that any part of the arrangement places, or that a variant hides on purpose, is not reported. A structure without an arrangement
/// leaves placement to the renderer. The document does not say which structure of several with a matching slot becomes the parent of a
/// template, so a template is only reported when none of them places the slot.
/// </remarks>
internal static class UnplacedSlotValidator
{
    /// <summary>
    /// Validates the slots that screen templates fit and screens fill.
    /// </summary>
    /// <param name="application">The <see cref="ApplicationSyntax"/> to validate.</param>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    public static void Validate(ApplicationSyntax application, ParserContext context)
    {
        var structures = Structures(application).ToList();
        foreach (var template in application.Modules.SelectMany(module => module.ScreenTemplates))
        {
            if (template.FitsSlot is { } slot &&
                Unplaced(structures.Where(structure => structure.Name != template.Name), slot) is { } parent)
            {
                context.Warning(
                    DiagnosticCodes.SlotNeverPlaced,
                    $"Screen template '{template.Name}' fits slot '{slot}', but the arrangement of {parent.Kind} '{parent.Name}' never places it, so its content is not shown - place '{slot}' in the arrangement or fit a slot it places",
                    template.FitsSlotLocation ?? template.Location);
            }
        }

        new FilledSlots(structures, context).VisitApplication(application);
    }

    static Structure? Unplaced(IEnumerable<Structure> structures, string slot)
    {
        var declaring = structures.Where(structure => structure.Slots.Contains(slot)).ToList();
        return declaring.TrueForAll(structure => structure.Mentioned.Count > 0 && !structure.Mentioned.Contains(slot))
            ? declaring.FirstOrDefault()
            : null;
    }

    static IEnumerable<Structure> Structures(ApplicationSyntax application) =>
        (application.Layouts ?? []).Select(layout => Create("layout", layout.Name, layout.Slots, layout.Arrangement))
            .Concat(application.Modules.SelectMany(module => module.ScreenTemplates
                .Select(template => Create("screen template", template.Name, template.Slots, template.Arrangement))
                .Concat((module.DialogTemplates ?? [])
                    .Select(template => Create("dialog template", template.Name, template.Slots, template.Arrangement)))));

    static Structure Create(string kind, string name, IEnumerable<SlotSyntax> slots, ArrangementSyntax? arrangement) =>
        new(kind, name, slots.Select(slot => slot.Name).ToHashSet(StringComparer.Ordinal), Mentioned(arrangement).ToHashSet(StringComparer.Ordinal));

    static IEnumerable<string> Mentioned(ArrangementSyntax? arrangement) =>
        arrangement is null
            ? []
            : Leaves(arrangement.Root)
                .Concat((arrangement.Overrides ?? []).SelectMany(replacement => Leaves(replacement.Root)))
                .Concat((arrangement.Variants ?? []).SelectMany(variant => variant.Places).Select(place => place.SlotName));

    static IEnumerable<string> Leaves(ArrangementNodeSyntax? node) => node switch
    {
        ArrangementSlotSyntax slot => [slot.Name],
        ArrangementContainerSyntax container => container.Children.SelectMany(Leaves),
        _ => []
    };

    sealed record Structure(string Kind, string Name, HashSet<string> Slots, HashSet<string> Mentioned);

    sealed class FilledSlots(IReadOnlyList<Structure> structures, ParserContext context) : ScreenplaySyntaxWalker
    {
        /// <inheritdoc/>
        public override void VisitScreenTemplateReference(ScreenTemplateReferenceSyntax syntax)
        {
            // A template from a blueprint is not declared in the document, even when a local one has its name.
            if (syntax.Blueprint is null)
            {
                var named = structures.Where(structure => structure.Name == syntax.Name).ToList();
                foreach (var slot in syntax.Slots)
                {
                    if (Unplaced(named, slot.Name) is { } structure)
                    {
                        context.Warning(
                            DiagnosticCodes.SlotNeverPlaced,
                            $"The screen fills slot '{slot.Name}', but the arrangement of {structure.Kind} '{structure.Name}' never places it, so its content is not shown - place '{slot.Name}' in the arrangement or fill a slot it places",
                            slot.Location);
                    }
                }
            }

            base.VisitScreenTemplateReference(syntax);
        }
    }
}
