// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Ui;

/// <summary>
/// Collects attached behavior that the screen export leaves out, without changing the exported model.
/// </summary>
[SuppressMessage("Usage", "MA0182", Justification = "Consumed by the friend Tool and MCP assemblies; this is not a public compiler contract.")]
internal static class UndescribedBehaviors
{
    internal static ImmutableArray<UndescribedBehavior> For(ScreenplayWorkspace workspace) => For(UiContractBuilder.MergedSyntax(workspace));

    /// <summary>
    /// Collects the behavior left out of an export of one module, feature or slice.
    /// </summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="scope">The scope as <c>Module[.Feature...][.Slice]</c>.</param>
    /// <param name="holdsEveryAdoptedScreen">Whether the export holds the free screens that slices outside the scope adopt, as a scoped executable model does.</param>
    /// <returns>The behavior attached inside the scope, to what encloses it and to what its screens can share.</returns>
    internal static ImmutableArray<UndescribedBehavior> For(ScreenplayWorkspace workspace, string scope, bool holdsEveryAdoptedScreen)
    {
        var application = UiContractBuilder.MergedSyntax(workspace);
        var shared = UiContractBuilder.Adoptions(application, new UiModelIndex(application, null))
            .Where(adoption => holdsEveryAdoptedScreen || Includes(scope, adoption.Slice))
            .Select(adoption => string.Join('.', [.. adoption.Free.Scope.Segments, adoption.Free.Screen.Name]))
            .Concat(application.Modules.Where(module => Includes(module.Name, scope)).SelectMany(SharedByScreens))
            .ToHashSet(StringComparer.Ordinal);

        return [.. For(application).Where(entry =>
            entry.OwnerKind == "layout" || Includes(scope, entry.OwnerPath) || Includes(entry.OwnerPath, scope) || shared.Any(path => Includes(path, entry.OwnerPath)))];
    }

    internal static ImmutableArray<UndescribedBehavior> For(ApplicationSyntax application)
    {
        var collector = new Collector(application.Behaviors);
        collector.VisitApplication(application);
        return collector.Entries;
    }

    // Forms and templates are declared on the module, and any screen in it can use them.
    static IEnumerable<string> SharedByScreens(ModuleSyntax module) =>
        (module.Forms ?? []).Select(form => form.Name)
            .Concat(module.ScreenTemplates.Select(template => template.Name))
            .Concat((module.DialogTemplates ?? []).Select(template => template.Name))
            .Select(name => $"{module.Name}.{name}");

    static bool Includes(string parent, string path) => path == parent || path.StartsWith($"{parent}.", StringComparison.Ordinal);

    sealed class Collector(IEnumerable<BehaviorSyntax> behaviors) : ScreenplaySyntaxWalker
    {
        readonly ILookup<string, BehaviorSyntax> _behaviors = behaviors.Where(behavior => behavior.Name is not null)
            .ToLookup(behavior => behavior.Name!, StringComparer.Ordinal);
        readonly List<UndescribedBehavior> _entries = [];
        (string Kind, string Path, bool IncludesInline) _owner = (string.Empty, string.Empty, false);

        // The syntax walker groups children by kind. Report in source order within each document.
        internal ImmutableArray<UndescribedBehavior> Entries =>
            [.. _entries.OrderBy(entry => entry.Location.Path, StringComparer.Ordinal).ThenBy(entry => entry.Location.Line).ThenBy(entry => entry.Location.Column)];

        /// <inheritdoc/>
        public override void VisitModule(ModuleSyntax syntax) => Within("module", syntax.Name, true, () => base.VisitModule(syntax));

        /// <inheritdoc/>
        public override void VisitFeature(FeatureSyntax syntax) => Within("feature", syntax.Name, true, () => base.VisitFeature(syntax));

        /// <inheritdoc/>
        public override void VisitSlice(SliceSyntax syntax) => Within("slice", syntax.Name, false, () => base.VisitSlice(syntax));

        /// <inheritdoc/>
        public override void VisitLayout(LayoutSyntax syntax) => Within("layout", syntax.Name, true, () => base.VisitLayout(syntax));

        /// <inheritdoc/>
        public override void VisitScreenTemplate(ScreenTemplateSyntax syntax) => Within("screen template", syntax.Name, true, () => base.VisitScreenTemplate(syntax));

        /// <inheritdoc/>
        public override void VisitDialogTemplate(DialogTemplateSyntax syntax) => Within("dialog template", syntax.Name, true, () => base.VisitDialogTemplate(syntax));

        /// <inheritdoc/>
        public override void VisitTemplateSlotContent(TemplateSlotContentSyntax syntax) =>
            Within("template content", syntax.Slot, true, () => base.VisitTemplateSlotContent(syntax));

        /// <inheritdoc/>
        public override void VisitForm(FormSyntax syntax) => Within("form", syntax.Name, true, () =>
        {
            if (syntax.OnSubmit is { } submit) _entries.Add(new(_owner.Kind, _owner.Path, null, "submit", [], [submit.Screen], submit.Location));
            base.VisitForm(syntax);
        });

        /// <inheritdoc/>
        public override void VisitScreen(ScreenSyntax syntax) => Within("screen", syntax.Name, false, () =>
        {
            // The base walker visits a contribution's directives directly, without an owner callback.
            foreach (var directive in syntax.Directives) VisitScreenDirective(directive);
            foreach (var contribution in syntax.Contributions)
            {
                Within("screen contribution", contribution.ContributionPoint, false, () =>
                {
                    foreach (var directive in contribution.Directives) VisitScreenDirective(directive);
                });
            }
        });

        /// <inheritdoc/>
        public override void VisitScreenSlot(ScreenSlotSyntax syntax) => Within("slot", syntax.Name, _owner.IncludesInline, () => base.VisitScreenSlot(syntax));

        /// <inheritdoc/>
        public override void VisitScreenSection(ScreenSectionSyntax syntax) => Within("section", syntax.Name, _owner.IncludesInline, () => base.VisitScreenSection(syntax));

        /// <inheritdoc/>
        public override void VisitScreenTable(ScreenTableSyntax syntax) => Within("table", syntax.Target, _owner.IncludesInline, () => base.VisitScreenTable(syntax));

        /// <inheritdoc/>
        public override void VisitScreenComponent(ScreenComponentSyntax syntax) => Within("component", syntax.Name, _owner.IncludesInline, () =>
        {
            foreach (var slot in syntax.Slots)
            {
                Within("slot", slot.Name, _owner.IncludesInline, () =>
                {
                    foreach (var directive in slot.Directives) VisitScreenDirective(directive);
                });
            }

            VisitAttachments(syntax.Behaviors, syntax.UsedBehaviors);
        });

        /// <inheritdoc/>
        public override void VisitBehavior(BehaviorSyntax syntax)
        {
            if (syntax.Name is null && _owner.IncludesInline) Collect(syntax, null, syntax.Location);
        }

        /// <inheritdoc/>
        public override void VisitUsesBehavior(UsesBehaviorSyntax syntax)
        {
            if (_behaviors[syntax.Behavior].ToArray() is [var behavior])
                Collect(behavior, new(behavior, syntax, requireUniqueArguments: false), syntax.Location);
        }

        static IEnumerable<InteractionActionSyntax> WithContinuations(InteractionActionSyntax action)
        {
            yield return action;
            foreach (var continuation in action.OnSuccess.Concat(action.OnFailure).Concat(action.OnResult).SelectMany(WithContinuations))
                yield return continuation;
        }

        static string? ScreenTarget(InteractionActionSyntax action) => action switch
        {
            NavigateActionSyntax navigate => navigate.Screen,
            OpenScreenDialogActionSyntax open => open.Screen,
            _ => null
        };

        void Within(string kind, string name, bool includesInline, Action visit)
        {
            var previous = _owner;
            _owner = (kind, previous.Path.Length == 0 ? name : $"{previous.Path}.{name}", includesInline);
            visit();
            _owner = previous;
        }

        void Collect(BehaviorSyntax syntax, BehaviorArguments? arguments, SourceLocation location)
        {
            foreach (var binding in syntax.Bindings)
            {
                var actions = binding.Actions.Concat(binding.Alternatives.SelectMany(alternative => alternative.Actions))
                    .Concat(binding.Otherwise?.Actions ?? []).SelectMany(WithContinuations).ToArray();
                var commands = Targets(actions.OfType<ExecuteCommandActionSyntax>().Select(action => action.Command));
                var screens = Targets(actions.Select(ScreenTarget).OfType<string>());
                if (!commands.IsEmpty || !screens.IsEmpty)
                    _entries.Add(new(_owner.Kind, _owner.Path, syntax.Name, UiScreenText.Trigger(binding.Trigger), commands, screens, location));
            }

            ImmutableArray<string> Targets(IEnumerable<string> targets) =>
                [.. (arguments is null ? targets : targets.Select(arguments.Target).OfType<string>()).Distinct(StringComparer.Ordinal)];
        }
    }
}
