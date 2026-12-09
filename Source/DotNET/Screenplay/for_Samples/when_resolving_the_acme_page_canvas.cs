// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Design;
using Cratis.Screenplay.Files;

namespace Cratis.Screenplay.for_Samples;

/// <summary>
/// Storefront has its own root template and runs on the dark scheme. The design system's <c>Shell</c> component, not the
/// template, paints the page canvas (#1406), so it must resolve to the dark surface and text.
/// </summary>
public class when_resolving_the_acme_page_canvas : given.the_samples
{
    Dictionary<string, string> _shell;
    int _diagnostics;

    void Because()
    {
        var sample = _samples.Single(folder => Path.GetFileName(folder) == "AcmeCommerce");
        var compilation = new PlayFileCompiler().CompileFolder(sample);
        _diagnostics = compilation.Result.Diagnostics.Count(diagnostic => diagnostic.Severity == Diagnostics.DiagnosticSeverity.Error);
        var application = compilation.Result.Value!;
        var storefront = application.UiProfiles!.Single(profile => profile.Name == "Storefront");
        _shell = DesignSystemResolver.Resolve(application, storefront)!.Components.Single(_ => _.Name == "Shell").Variants.Single(_ => _.Name == "default").Parts.ToDictionary(_ => _.Key, _ => _.Value);
    }

    [Fact] void should_compile_without_errors() => _diagnostics.ShouldEqual(0);
    [Fact] void should_paint_the_page_with_the_dark_surface() => _shell["background"].ShouldEqual("#111827");
    [Fact] void should_use_the_dark_body_text() => _shell["text"].ShouldEqual("#FFFFFF");
}
