// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Files.for_LogoAssetFiles;

public class when_checking_logo_assets : Specification
{
    const int MaximumFileBytes = 5 * 1024 * 1024;
    string _root = null!;
    string _assets = null!;

    void Establish()
    {
        _root = Directory.CreateTempSubdirectory("logo-assets").FullName;
        _assets = Directory.CreateDirectory(Path.Combine(_root, "assets")).FullName;
        Directory.CreateDirectory(Path.Combine(_assets, "folder.svg"));
        using var file = File.Create(Path.Combine(_assets, "logo.svg"));
        file.SetLength(MaximumFileBytes);
        using var large = File.Create(Path.Combine(_assets, "large.svg"));
        large.SetLength(MaximumFileBytes + 1);
        if (!OperatingSystem.IsWindows()) Directory.CreateSymbolicLink(Path.Combine(_assets, "linked"), _assets);
    }

    [Fact]
    void should_accept_an_exact_path_at_the_byte_limit_ignoring_url_suffixes() => Check("/assets/logo.svg?v=1#mark").ShouldBeEmpty();

    [Theory]
    [InlineData("/assets/missing.svg")]
    [InlineData("/assets/Logo.svg")]
    [InlineData("/assets/folder.svg")]
    [InlineData("/assets/large.svg")]
    void should_warn_at_the_logo_when_the_asset_is_unavailable(string image)
    {
        var diagnostic = Check(image).Single();
        (diagnostic.Code, diagnostic.Severity, diagnostic.Location.Path, diagnostic.Location.Line)
            .ShouldEqual((DiagnosticCodes.NavigationLogoAssetUnavailable, DiagnosticSeverity.Warning, "Shell/layout.play", 3));
    }

    [Fact]
    void should_refuse_a_linked_directory_even_when_the_image_exists_inside_the_root()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Creating a symbolic link on Windows requires elevated privileges.");
        Check("/assets/linked/logo.svg").Single().Code.ShouldEqual(DiagnosticCodes.NavigationLogoAssetUnavailable);
    }

    void Destroy() => Directory.Delete(_root, true);

    ImmutableArray<Diagnostic> Check(string image)
    {
        var parsed = new ScreenplayCompiler().Parse($"layout Shell\n  outlet brand of navigation\n    logo image \"{image}\" title \"Brand\"", "Shell/layout.play");
        return LogoAssetFiles.Check(_root, LogoAssetFiles.In(parsed.Value!));
    }
}
