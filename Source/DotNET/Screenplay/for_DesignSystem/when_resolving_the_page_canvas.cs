// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Design;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.for_DesignSystem;

public class when_resolving_the_page_canvas : given.a_compiler
{
    const string Source =
        """
        design system D
          modes light, dark
          default theme T
          tokens
            color
              surface "page background"
              text    "body text"
          components
            Shell
              parts background, text
              variant default
                background = color.surface
                text       = color.text

        theme T
          implements D
          palette
            white = "#FFFFFF"
            ink   = "#111827"
          light
            color.surface = palette.white
            color.text    = palette.ink
          dark
            color.surface = palette.ink
            color.text    = palette.white

        ui profile P
          appearance
            color scheme dark
        """;

    CompilationResult<ApplicationSyntax> _result;
    ResolvedDesignTheme _resolved;

    void Because()
    {
        _result = _compiler.Compile(Source);
        var application = _result.Value!;
        _resolved = DesignSystemResolver.Resolve(application, application.UiProfiles!.Single())!;
    }

    [Fact] void should_compile_without_diagnostics() => _result.Diagnostics.ShouldBeEmpty();
    [Fact] void should_resolve_the_shell_background_to_the_dark_surface() => _resolved.Components.Single(_ => _.Name == "Shell").Variants.Single(_ => _.Name == "default").Parts["background"].ShouldEqual("#111827");
    [Fact] void should_resolve_the_shell_text_to_the_dark_text() => _resolved.Components.Single(_ => _.Name == "Shell").Variants.Single(_ => _.Name == "default").Parts["text"].ShouldEqual("#FFFFFF");
}
