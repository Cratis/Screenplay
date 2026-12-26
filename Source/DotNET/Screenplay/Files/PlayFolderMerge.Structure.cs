// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Files;

/// <summary>
/// Combines the module, feature and slice structure the documents of a folder describe between them.
/// </summary>
/// <remarks>
/// Modules and features are the levels a folder structure spreads an application over, so they are the levels
/// that combine by name: every file that names <c>module Invoicing</c> is talking about the same module, and
/// every file that names <c>feature Invoices</c> within it about the same feature. Slices and templates are
/// leaves - they belong to exactly one file, and a second file claiming one is a duplicate.
/// </remarks>
internal static partial class PlayFolderMerge
{
    static IReadOnlyList<ModuleSyntax> MergeModules(IEnumerable<ModuleSyntax> modules, ParserContext context) =>
        [.. modules.GroupBy(module => module.Name, StringComparer.Ordinal).Select(group => Combine(group, context))];

    static ModuleSyntax Combine(IGrouping<string, ModuleSyntax> group, ParserContext context)
    {
        // Where the module is written comes before files merely placed in it, so the merged module is located
        // at its declaration and its members' first-line positions are judged against that document.
        // Within each kind, path order is kept.
        var parts = group.OrderBy(AuthoredPositions.IsWrapper).ToList();
        if (parts.Count == 1)
        {
            return parts[0] with { IsPlacement = false, Features = [.. parts[0].Features.Select(Unplaced)] };
        }

        return parts[0] with
        {
            IsPlacement = false,
            FileImports = [.. parts.SelectMany(part => part.FileImports)],
            SourceComments = CombineHeaderComments(parts, parts[0]),
            Examples = [.. parts.SelectMany(part => part.Examples)],
            Description = FirstDescription(parts.Select(part => (part.Description, part.Location)), $"module '{group.Key}'", context),
            Documentation = FirstDocumentation(parts.Select(part => (part.Documentation, part.Location)), $"module '{group.Key}'", context),
            Purposes = [.. parts.SelectMany(part => part.Purposes).DistinctBy(purpose => purpose.Name)],
            Provides = [.. parts.SelectMany(part => part.Provides)],
            Screens = [.. parts.SelectMany(part => part.Screens)],
            Available = [.. parts.SelectMany(part => part.Available)],
            Authorize = parts.Exists(part => AuthorizeParser.OwnerWasRefused(part.FileImports))
                ? null
                : CombineAuthorization(parts.Select(part => part.Authorize), $"module '{group.Key}'", context),
            DependsOn = [.. group.OrderBy(part => part.Location.Path, StringComparer.Ordinal).SelectMany(part => part.DependsOn)],
            ScreenTemplates = DeclaredInOneFile(
                parts.SelectMany(part => part.ScreenTemplates),
                template => template.Name,
                template => template.Location,
                "screen template",
                context,
                $"module '{group.Key}'"),
            DialogTemplates = DeclaredInOneFile(
                parts.SelectMany(part => part.DialogTemplates ?? []),
                template => template.Name,
                template => template.Location,
                "dialog template",
                context,
                $"module '{group.Key}'"),
            Forms = DeclaredInOneFile(
                parts.SelectMany(part => part.Forms ?? []),
                form => form.Name,
                form => form.Location,
                "form",
                context,
                $"module '{group.Key}'"),
            Contributions = [.. parts.SelectMany(part => part.Contributions ?? [])],
            Templates = TemplatesOnce(parts.SelectMany(part => part.Templates)),
            Outlets = [.. parts.SelectMany(part => part.Outlets)],
            Behaviors = InlineBehaviorsOnce(parts.SelectMany(part => part.Behaviors), $"module '{group.Key}'", context),
            UsedBehaviors = UsedBehaviorsOnce(parts.SelectMany(part => part.UsedBehaviors), $"module '{group.Key}'", context),
            Features = MergeFeatures(parts.SelectMany(part => part.Features), context)
        };
    }

    // A template assignment is written once on its owner, in whichever file says it. The same reference restated in a second file is one
    // assignment; two different ones stay, in path order, so the compiler judges them as it would in a single document.
    static IReadOnlyList<TemplateAssignmentSyntax> TemplatesOnce(IEnumerable<TemplateAssignmentSyntax> assignments) =>
        [.. assignments.DistinctBy(assignment => (assignment.Name, assignment.Blueprint, assignment.Version))];

    static IReadOnlyList<FeatureSyntax> MergeFeatures(IEnumerable<FeatureSyntax> features, ParserContext context) =>
        [.. features.GroupBy(feature => feature.Name, StringComparer.Ordinal).Select(group => Combine(group, context))];

    static FeatureSyntax Combine(IGrouping<string, FeatureSyntax> group, ParserContext context)
    {
        // Where the feature is written comes before files merely placed in it, so the merged feature is located
        // at its declaration and its members' first-line positions are judged against that document.
        // Within each kind, path order is kept.
        var parts = group.OrderBy(AuthoredPositions.IsWrapper).ToList();
        if (parts.Count == 1)
        {
            return Unplaced(parts[0]);
        }

        return parts[0] with
        {
            IsPlacement = false,
            FileImports = [.. parts.SelectMany(part => part.FileImports)],
            SourceComments = CombineHeaderComments(parts, parts[0]),
            Examples = [.. parts.SelectMany(part => part.Examples)],
            Description = FirstDescription(parts.Select(part => (part.Description, part.Location)), $"feature '{group.Key}'", context),
            Documentation = FirstDocumentation(parts.Select(part => (part.Documentation, part.Location)), $"feature '{group.Key}'", context),
            Purposes = [.. parts.SelectMany(part => part.Purposes).DistinctBy(purpose => purpose.Name)],
            Provides = [.. parts.SelectMany(part => part.Provides)],
            Screens = [.. parts.SelectMany(part => part.Screens)],
            Available = [.. parts.SelectMany(part => part.Available)],
            Authorize = parts.Exists(part => AuthorizeParser.OwnerWasRefused(part.FileImports))
                ? null
                : CombineAuthorization(parts.Select(part => part.Authorize), $"feature '{group.Key}'", context),
            DependsOn = [.. group.OrderBy(part => part.Location.Path, StringComparer.Ordinal).SelectMany(part => part.DependsOn)],
            Contributions = [.. parts.SelectMany(part => part.Contributions ?? [])],
            Templates = TemplatesOnce(parts.SelectMany(part => part.Templates)),
            Outlets = [.. parts.SelectMany(part => part.Outlets)],
            Behaviors = InlineBehaviorsOnce(parts.SelectMany(part => part.Behaviors), $"feature '{group.Key}'", context),
            UsedBehaviors = UsedBehaviorsOnce(parts.SelectMany(part => part.UsedBehaviors), $"feature '{group.Key}'", context),
            Features = MergeFeatures(parts.SelectMany(part => part.Features), context),
            Scenarios = MergeScenarios(parts, context),
            Slices = DeclaredInOneFile(
                parts.SelectMany(part => part.Slices),
                slice => slice.Name,
                slice => slice.Location,
                "slice",
                context,
                $"feature '{group.Key}'")
        };
    }

    static ScenarioSyntax[] MergeScenarios(IEnumerable<FeatureSyntax> parts, ParserContext context)
    {
        var scenarios = parts.SelectMany(part => part.Scenarios).ToArray();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var scenario in scenarios)
        {
            SpecificationParser.CheckScenarioName(context, names, scenario.Name, "scenario", scenario.Location);
        }

        return scenarios;
    }

    /// <summary>
    /// Combines distinct authorization gates across files without ever weakening an earlier gate.
    /// </summary>
    /// <param name="feature"></param>
    // Once merged, a feature is the feature - whether a file was placed in it no longer says anything.
    static FeatureSyntax Unplaced(FeatureSyntax feature) =>
        feature with { IsPlacement = false, Features = [.. feature.Features.Select(Unplaced)] };

    static AuthorizeSyntax? CombineAuthorization(IEnumerable<AuthorizeSyntax?> declarations, string owner, ParserContext context)
    {
        var authorizations = declarations.OfType<AuthorizeSyntax>().ToArray();
        if (authorizations.Length < 2)
        {
            return authorizations.SingleOrDefault();
        }

        var kept = new List<AuthorizeSyntax>();
        foreach (var authorization in authorizations)
        {
            var first = kept.Find(earlier =>
                !string.Equals(earlier.Location.Path, authorization.Location.Path, StringComparison.Ordinal) &&
                SameMappings(earlier.Mappings, authorization.Mappings) &&
                SameRequirement(earlier.Requirement, authorization.Requirement));
            if (first is not null)
            {
                context.Warning(
                    DiagnosticCodes.DuplicateAuthorizationAcrossFiles,
                    $"An identical authorization is already declared on the {owner} in '{Describe(first.Location.Path)}' - this repeated gate is ignored",
                    authorization.Location);
                continue;
            }

            kept.Add(authorization);
        }

        var combined = kept[0] with { Requirement = WithoutComments(kept[0].Requirement) };
        foreach (var next in kept.Skip(1))
        {
            var gate = AuthorizeParser.Combine(combined, next with { Requirement = WithoutComments(next.Requirement) }, context);
            if (gate is null) return null;
            combined = gate;
        }

        // Every gate - kept or ignored - may carry comments on itself and on its requirements, for
        // example on a second 'authorize' line folded into the first. Move them onto the first
        // printed line as leading comments: each file's comments together in source order, files in path order. Their source lines are file-local, so they all take the gate's
        // line; the printer then keeps them in this order.
        var line = kept[0].Location.Line;
        var comments = authorizations.OrderBy(authorization => authorization.Location.Path, StringComparer.Ordinal)
            .SelectMany(authorization => CommentsOf(authorization).OrderBy(comment => comment.Line))
            .Select(comment => comment with { Line = line, Placement = SourceCommentPlacement.Leading, AnchorLine = line });

        return kept[0] with { Requirement = combined.Requirement, Mappings = combined.Mappings, SourceComments = [.. comments] };
    }

    // Compare the bounded requirement trees directly: the transport serializer has a lower depth limit.
    static bool SameRequirement(PolicyRequirementSyntax left, PolicyRequirementSyntax right)
    {
        var pending = new Stack<(PolicyRequirementSyntax Left, PolicyRequirementSyntax Right)>();
        pending.Push((left, right));
        while (pending.TryPop(out var pair))
        {
            if (pair.Left is LogicalPolicyRequirementSyntax first && pair.Right is LogicalPolicyRequirementSyntax second)
            {
                if (first.Operator != second.Operator) return false;
                pending.Push((first.Left, second.Left));
                pending.Push((first.Right, second.Right));
            }
            else if (pair.Left is not PolicyReferenceSyntax firstReference || pair.Right is not PolicyReferenceSyntax secondReference ||
                !string.Equals(firstReference.Name, secondReference.Name, StringComparison.Ordinal) ||
                !SameMappings(firstReference.Mappings, secondReference.Mappings))
            {
                return false;
            }
        }

        return true;
    }

    static bool SameMappings(IEnumerable<PolicyInputMappingSyntax>? left, IEnumerable<PolicyInputMappingSyntax>? right) =>
        (left ?? []).Select(mapping => (mapping.Input, mapping.Property))
            .SequenceEqual((right ?? []).Select(mapping => (mapping.Input, mapping.Property)));

    // Identical comments in different files are separate occurrences. Other parts' header comments move
    // above the combined declaration in file then source order; the owner's trailing comment stays inline.
    // Give header comments one line so the printer cannot interleave file-local positions; retain directive
    // and end anchors.
    static ImmutableArray<SourceComment> CombineHeaderComments(IEnumerable<SyntaxNode> parts, SyntaxNode owner) =>
        [.. parts.OrderBy(part => part.Location.Path, StringComparer.Ordinal)
            .SelectMany(part => part.SourceComments.OrderBy(comment => comment.Line)
                .Select(comment => comment.AnchorLine == part.Location.Line
                    ? comment with
                    {
                        Line = owner.Location.Line,
                        Placement = ReferenceEquals(part, owner) ? comment.Placement : SourceCommentPlacement.Leading,
                        AnchorLine = owner.Location.Line
                    }
                    : comment))];

    static ImmutableArray<SourceComment> CommentsOf(SyntaxNode node) => node switch
    {
        AuthorizeSyntax authorization => [.. authorization.SourceComments, .. CommentsOf(authorization.Requirement)],
        LogicalPolicyRequirementSyntax logical => [.. logical.SourceComments, .. CommentsOf(logical.Left), .. CommentsOf(logical.Right)],
        _ => node.SourceComments
    };

    static PolicyRequirementSyntax WithoutComments(PolicyRequirementSyntax requirement) => requirement switch
    {
        LogicalPolicyRequirementSyntax logical => logical with { Left = WithoutComments(logical.Left), Right = WithoutComments(logical.Right), SourceComments = [] },
        _ => requirement with { SourceComments = [] }
    };

    /// <summary>
    /// Picks the description of a module or feature the files describe between them.
    /// </summary>
    /// <param name="parts">The description each file gives, absent as <c>null</c>, with the location it gives it at.</param>
    /// <param name="owner">The declaration the description belongs to, used in the diagnostic.</param>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    /// <returns>The first description given, or <c>null</c> when no file gives one.</returns>
    /// <remarks>
    /// Only the file that owns the module or feature folder is expected to describe it; the files below it
    /// name it without saying anything about it. A second, different description is a genuine disagreement
    /// between two files, so it is reported rather than silently dropped - but it stays a warning, because the
    /// application it describes is still perfectly well defined.
    /// </remarks>
    static string? FirstDescription(
        IEnumerable<(string? Description, SourceLocation Location)> parts,
        string owner,
        ParserContext context)
    {
        var described = parts.Where(part => part.Description is not null).ToList();
        if (described.Count == 0)
        {
            return null;
        }

        foreach (var disagreeing in described.Skip(1)
            .Where(part => !string.Equals(part.Description, described[0].Description, StringComparison.Ordinal)))
        {
            context.Warning(
                DiagnosticCodes.ConflictingDescriptionAcrossFiles,
                $"The {owner} is already described in '{Describe(described[0].Location.Path)}' - keeping that description",
                disagreeing.Location);
        }

        return described[0].Description;
    }

    /// <summary>
    /// Keeps the named behaviors the files attach to one module or feature, ignoring a repeat from another file.
    /// </summary>
    /// <param name="attachments">The <c>uses</c> clauses of every file, in path order.</param>
    /// <param name="owner">The declaration the behaviors are attached to, used in the diagnostic.</param>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    /// <returns>The attachments that survive, in path order.</returns>
    /// <remarks>
    /// The same behavior with different arguments is two distinct attachments - a parameterized behavior wired
    /// twice - and both are kept. The same behavior with the same arguments is one attachment written twice.
    /// </remarks>
    static List<UsesBehaviorSyntax> UsedBehaviorsOnce(IEnumerable<UsesBehaviorSyntax> attachments, string owner, ParserContext context) =>
        AttachedOnce(
            attachments,
            (earlier, later) => Signature(earlier) == Signature(later),
            (uses, file) => $"Behavior '{uses.Behavior}' is already attached to the {owner} in '{file}' - this repeated attachment is ignored",
            context);

    /// <summary>
    /// Keeps the inline behaviors the files attach to one module or feature, ignoring a repeat from another file.
    /// </summary>
    /// <param name="attachments">The inline <c>on</c> blocks of every file, in path order.</param>
    /// <param name="owner">The declaration the behaviors are attached to, used in the diagnostic.</param>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    /// <returns>The attachments that survive, in path order.</returns>
    /// <remarks>
    /// Identity is structural and ignores where the block is written, so only a block that says exactly the
    /// same thing is a repeat; any difference makes it a distinct attachment that is kept.
    /// </remarks>
    static List<BehaviorSyntax> InlineBehaviorsOnce(IEnumerable<BehaviorSyntax> attachments, string owner, ParserContext context) =>
        AttachedOnce(
            attachments,
            SyntaxJson.StructurallyEqual,
            (_, file) => $"An identical inline behavior is already attached to the {owner} in '{file}' - this repeated attachment is ignored",
            context);

    /// <summary>
    /// Keeps each attachment the first file gives, ignoring an identical one from a later file.
    /// </summary>
    /// <typeparam name="TSyntax">The type of the attachment.</typeparam>
    /// <param name="attachments">The attachments of every file, in path order.</param>
    /// <param name="identical">Whether two attachments are the same attachment.</param>
    /// <param name="message">The diagnostic for a repeat, given the repeat and the file already attaching it.</param>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    /// <returns>The attachments that survive, in path order.</returns>
    /// <remarks>
    /// Attachments are additive, so distinct ones accumulate the same way contributions do. An identical one
    /// from another file would run the behavior once per copy - which is what a folder written before
    /// expansion stopped restating attachments holds, one copy per descendant file - so only the first is
    /// kept and every repeat is reported. It stays a warning because the application is still well defined.
    /// Repeats within one file are the single document's concern and are left as written.
    /// </remarks>
    static List<TSyntax> AttachedOnce<TSyntax>(
        IEnumerable<TSyntax> attachments,
        Func<TSyntax, TSyntax, bool> identical,
        Func<TSyntax, string, string> message,
        ParserContext context)
        where TSyntax : SyntaxNode
    {
        var kept = new List<TSyntax>();
        foreach (var attachment in attachments)
        {
            var first = kept.Find(earlier =>
                !string.Equals(earlier.Location.Path, attachment.Location.Path, StringComparison.Ordinal) && identical(earlier, attachment));
            if (first is not null)
            {
                context.Warning(DiagnosticCodes.DuplicateBehaviorAttachment, message(attachment, Describe(first.Location.Path)), attachment.Location);
                continue;
            }

            kept.Add(attachment);
        }

        return kept;
    }

    static string? FirstDocumentation(
        IEnumerable<(string? Documentation, SourceLocation Location)> parts,
        string owner,
        ParserContext context)
    {
        var documented = parts.Where(part => part.Documentation is not null).ToList();
        if (documented.Count == 0) return null;

        foreach (var disagreeing in documented.Skip(1)
            .Where(part => !string.Equals(part.Documentation, documented[0].Documentation, StringComparison.Ordinal)))
        {
            context.Warning(
                DiagnosticCodes.ConflictingDocumentationAcrossFiles,
                $"The {owner} is already documented in '{Describe(documented[0].Location.Path)}' - keeping that documentation",
                disagreeing.Location);
        }

        return documented[0].Documentation;
    }

    static string Signature(UsesBehaviorSyntax uses) =>
        string.Join('\n', uses.Arguments.OrderBy(argument => argument.Name, StringComparer.Ordinal).Select(argument => $"{argument.Name}={argument.Value}").Prepend(uses.Behavior));
}
