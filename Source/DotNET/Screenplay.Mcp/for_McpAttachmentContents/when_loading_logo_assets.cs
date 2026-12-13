// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Mcp.for_McpAttachmentContents;

public class when_loading_logo_assets : given.an_attachment_request
{
    bool _missing;
    bool _restored;

    void Because()
    {
        Documents = [Document("application.play", "layout Shell\n  outlet brand of navigation\n    logo image \"/assets/logo.svg\" title \"Brand\"")];
        _missing = HasLogoWarning();
        Directory.CreateDirectory(Path.Combine(RootPath, "assets"));
        File.WriteAllText(Path.Combine(RootPath, "assets", "logo.svg"), "<svg/>");
        _restored = HasLogoWarning();
    }

    [Fact] void should_warn_about_the_missing_logo() => _missing.ShouldBeTrue();
    [Fact] void should_clear_the_warning_after_the_file_appears_in_the_same_request() => _restored.ShouldBeFalse();

    bool HasLogoWarning() => McpAttachmentContents.Load(Root, Documents, Request).Diagnostics
        .Any(diagnostic => diagnostic.Code == DiagnosticCodes.NavigationLogoAssetUnavailable && diagnostic.Severity == DiagnosticSeverity.Warning);
}
