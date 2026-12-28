// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Ui;

/// <summary>
/// Admits a model's screens to its executable semantic model as ESM v42: the stack-neutral data, actions, navigation and
/// layout of every screen, keyed to the identities of the queries, commands and screens they reference.
/// </summary>
/// <remarks>
/// Admission is opt-in: a default compilation keeps its version, bytes and revision and reports screens as deferred
/// (<c>PLAY0269</c>). Scene-specific presentation stays in the <c>screenplay-ui/1</c> contract's <c>scene</c> layer.
/// </remarks>
public static class ExecutableScreens
{
    /// <summary>
    /// Admits the screens of a workspace whose sources compile to an executable model.
    /// </summary>
    /// <param name="workspace">The workspace.</param>
    /// <returns>The admission result.</returns>
    public static ExecutableScreensResult Admit(ScreenplayWorkspace workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        var compilation = workspace.Compilation.Success ? workspace.Compilation.Value : null;
        if (compilation is null) return new(null, ["The model has no executable model to admit screens to."]);
        return Admit(UiContractBuilder.MergedSyntax(workspace), compilation);
    }

    /// <summary>
    /// Admits the screens of merged application syntax to the executable model it compiled to.
    /// </summary>
    /// <param name="syntax">The merged application syntax.</param>
    /// <param name="compilation">The compilation of <paramref name="syntax"/>.</param>
    /// <param name="utcAssessmentYear">The UTC year whose generation horizon is assessed, or <see langword="null"/> for the current year.</param>
    /// <returns>The admission result: the compilation unchanged when the model has no screens, an ESM v42 (or later, when the
    /// model already needs a later version) compilation when every screen reference resolves, or the refusals otherwise.</returns>
    public static ExecutableScreensResult Admit(ApplicationSyntax syntax, SemanticCompilation compilation, int? utcAssessmentYear = null)
    {
        ArgumentNullException.ThrowIfNull(syntax);
        ArgumentNullException.ThrowIfNull(compilation);
        var model = compilation.Model;
        if (SemanticModelValidator.UsesScreens(model.Application) || SemanticModelValidator.UsesFreeScreens(model.Application)) return new(compilation, []);

        var resolver = new ExecutableScreenResolver(syntax, compilation);
        var screens = resolver.Resolve();
        if (!resolver.Refusals.IsEmpty) return new(null, resolver.Refusals);
        if (screens.Count == 0 && resolver.FreeScreens.IsEmpty) return new(compilation, []);

        var application = model.Application with
        {
            Screens = resolver.FreeScreens,
            Modules = [.. model.Application.Modules.Select(module => module with { Features = WithScreens(module.Features, screens, resolver.Adoptions) })]
        };
        try
        {
            var (languageVersion, semanticVersion) = !model.SemanticVersion.IsAtLeast(SemanticVersion.V84) && EsmSchemaV84Support.UsesScreenDialogs(application)
                ? (LanguageVersion.V84, SemanticVersion.V84)
                : BoundVersions(model, screens, resolver.FreeScreens);
            var admitted = ExecutableSemanticModel.Create(languageVersion, semanticVersion, application, utcAssessmentYear ?? DateTimeOffset.UtcNow.Year);
            return new(SemanticCompilation.Create(admitted, compilation.Documents, compilation.SourceMap).WithSidecarsOf(compilation), []);
        }
        catch (InvalidSemanticContract exception)
        {
            return new(null, [exception.Message]);
        }
    }

    // Screens raise a model to the version they need and never lower it. A screen that needs no later version stays at the model's own version, or v42.
    static (LanguageVersion Language, SemanticVersion Semantic) BoundVersions(ExecutableSemanticModel model, IReadOnlyDictionary<SemanticId, ImmutableArray<SemanticScreen>> screens, ImmutableArray<SemanticScreen> free)
    {
        // A model that already carries operation identities (v79) keeps its version: screens never lower it.
        if (model.SemanticVersion.IsAtLeast(SemanticVersion.V79)) return (model.LanguageVersion, model.SemanticVersion);
        if (screens.Values.SelectMany(found => found).Concat(free).Any(screen => screen.Data.Any(data => !data.Filters.IsDefaultOrEmpty)) && !model.SemanticVersion.IsAtLeast(SemanticVersion.V66)) return (LanguageVersion.V66, SemanticVersion.V66);
        if (screens.Values.SelectMany(found => found).Concat(free).Any(screen => screen.TitleFrom is not null) && !model.SemanticVersion.IsAtLeast(SemanticVersion.V65)) return (LanguageVersion.V65, SemanticVersion.V65);
        if (screens.Values.SelectMany(found => found).Concat(free).Any(screen => screen.Data.Any(data => !data.Available.IsDefaultOrEmpty) || screen.Actions.Any(action => !action.Available.IsDefaultOrEmpty)) && !model.SemanticVersion.IsAtLeast(SemanticVersion.V59)) return (LanguageVersion.V59, SemanticVersion.V59);
        if (!free.IsEmpty && !model.SemanticVersion.IsAtLeast(SemanticVersion.V56)) return (LanguageVersion.V56, SemanticVersion.V56);
        if (screens.Values.SelectMany(found => found).Any(screen => !screen.Available.IsDefaultOrEmpty) && !model.SemanticVersion.IsAtLeast(SemanticVersion.V53)) return (LanguageVersion.V53, SemanticVersion.V53);
        if (screens.Values.SelectMany(found => found).Any(screen => !screen.Components.IsDefaultOrEmpty) && !model.SemanticVersion.IsAtLeast(SemanticVersion.V52)) return (LanguageVersion.V52, SemanticVersion.V52);
        return model.SemanticVersion.IsAtLeast(SemanticVersion.V43) ? (model.LanguageVersion, model.SemanticVersion) : (LanguageVersion.V42, SemanticVersion.V42);
    }

    static ImmutableArray<SemanticFeature> WithScreens(
        ImmutableArray<SemanticFeature> features,
        IReadOnlyDictionary<SemanticId, ImmutableArray<SemanticScreen>> screens,
        IReadOnlyDictionary<SemanticId, ImmutableArray<SemanticScreenAdoption>> adoptions) =>
        [.. features.Select(feature => feature with
        {
            Features = WithScreens(feature.Features, screens, adoptions),
            Slices = [.. feature.Slices.Select(slice =>
            {
                var withScreens = screens.TryGetValue(slice.Id, out var found) ? slice with { Screens = found } : slice;
                return adoptions.TryGetValue(slice.Id, out var adopted) ? withScreens with { Adoptions = adopted } : withScreens;
            })]
        })];
}
