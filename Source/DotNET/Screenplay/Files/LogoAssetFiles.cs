// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Languages;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Files;

/// <summary>Checks the local image files that navigation logos reference, without reading their contents.</summary>
public static class LogoAssetFiles
{
    const long MaximumFileBytes = 5 * 1024 * 1024;

    /// <summary>Gets the navigation logos in the source documents.</summary>
    /// <param name="documents">The source documents.</param>
    /// <returns>The navigation logos in document order.</returns>
    public static ImmutableArray<NavigationLogoSyntax> In(ImmutableArray<SemanticSourceDocument> documents) =>
        In(documents, ScreenplayLanguageRegistry.Default);

    /// <summary>Gets the navigation logos in an application.</summary>
    /// <param name="application">The application to inspect.</param>
    /// <returns>The navigation logos in source order.</returns>
    public static ImmutableArray<NavigationLogoSyntax> In(ApplicationSyntax application)
    {
        var logos = new Logos();
        logos.VisitApplication(application);
        return [.. logos.Found];
    }

    /// <summary>Checks the metadata of the valid local asset paths beneath the model root.</summary>
    /// <param name="root">The model root directory.</param>
    /// <param name="logos">The navigation logos to check.</param>
    /// <returns>A warning for each unavailable asset at the logo that declares it.</returns>
    public static ImmutableArray<Diagnostic> Check(string root, IEnumerable<NavigationLogoSyntax> logos) =>
        [.. logos.Select(logo => Unavailable(root, logo)).OfType<Diagnostic>()];

    internal static ImmutableArray<NavigationLogoSyntax> In(ImmutableArray<SemanticSourceDocument> documents, IScreenplayLanguageRegistry languages)
    {
        var compiler = new ScreenplayCompiler(languages);
        var logos = new Logos();
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var document in documents)
        {
            texts[document.DisplayPath] = document.Text;
            var parsed = compiler.Parse(document.Text, document.DisplayPath);
            if (parsed.Value is not null) logos.VisitApplication(parsed.Value);
        }

        var (_, assembled) = PlayApplicationAssembly.Compile(compiler, texts.Keys, new InMemoryPlayDocumentSource(texts));
        if (assembled.Value is not null)
        {
            var known = logos.Found.Select(logo => (logo.Location, logo.Image)).ToHashSet();
            logos.Found.AddRange(In(assembled.Value).Where(logo => known.Add((logo.Location, logo.Image))));
        }

        return [.. logos.Found];
    }

    static Diagnostic? Unavailable(string root, NavigationLogoSyntax logo)
    {
        var path = NavigationLogoImage.AssetPath(logo.Image, out _);
        if (path is null) return null;
        var reason = AttachmentFiles.AssetRefusal(root, path, MaximumFileBytes);
        return reason is null ? null : Diagnostic.Warning(DiagnosticCodes.NavigationLogoAssetUnavailable, $"Navigation logo asset '/{path}' {reason}.", logo.Location);
    }

    sealed class Logos : ScreenplaySyntaxWalker
    {
        internal List<NavigationLogoSyntax> Found { get; } = [];

        public override void VisitNavigationLogo(NavigationLogoSyntax syntax) => Found.Add(syntax);
    }
}
