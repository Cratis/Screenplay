// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.for_ScreenplayCompiler;

public class when_parsing_navigation_logo_images
{
    [Theory]
    [InlineData("")]
    [InlineData("data:image/svg+xml;base64,PHN2Zy8+")]
    [InlineData("HTTPS://example.com/logo.svg")]
    [InlineData("http://example.com/logo.svg")]
    [InlineData("/assets/brand/logo.SVG?v=2#mark")]
    public void should_retain_supported_images_without_a_warning(string image)
    {
        var result = Parse(image);
        result.Diagnostics.ShouldBeEmpty();
        result.Value!.Layouts!.Single().Outlets.Single().Logo!.Image.ShouldEqual(image);
    }

    [Theory]
    [InlineData("logo.svg")]
    [InlineData("/logo.svg")]
    [InlineData("assets/logo.svg")]
    [InlineData("//cdn.example.com/logo.svg")]
    [InlineData("file:///logo.svg")]
    [InlineData("javascript:example")]
    [InlineData("/assets/")]
    [InlineData("/assets/brand//logo.svg")]
    [InlineData("/assets/../logo.svg")]
    [InlineData("/assets/.private/logo.svg")]
    [InlineData("/assets/logos%2flogo.svg")]
    [InlineData("/assets/c:/logo.svg")]
    [InlineData("/assets/logo.txt")]
    public void should_warn_about_an_unsupported_image_without_changing_it(string image)
    {
        var result = Parse(image);
        result.Success.ShouldBeTrue();
        result.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Severity, diagnostic.Location.Line))
            .ShouldEqual([(DiagnosticCodes.UnsupportedNavigationLogoImage, DiagnosticSeverity.Warning, 3)]);
        result.Value!.Layouts!.Single().Outlets.Single().Logo!.Image.ShouldEqual(image);
    }

    static CompilationResult<Syntax.ApplicationSyntax> Parse(string image) =>
        new ScreenplayCompiler().Parse($"layout Shell\n  outlet brand of navigation\n    logo image \"{image}\" title \"Brand\"");
}
