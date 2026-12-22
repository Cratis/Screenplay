// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Files.for_PlayFolderMerge;

public class when_composing_command_reads : Specification
{
    [Theory]
    [InlineData("protected", CommandReadMode.Protected)]
    [InlineData("legacy", CommandReadMode.Legacy)]
    void should_inherit_the_root_mode_across_imports(string spelling, CommandReadMode mode)
    {
        var sources = new InMemoryPlayDocumentSource(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["application.play"] = $"command reads {spelling}\nimport \"module.play\"\n",
            ["module.play"] = "module M\n  feature F\n    slice StateChange S\n      command Submit\n        value String\n"
        });
        var (_, compilation) = PlayApplicationAssembly.Compile(new ScreenplayCompiler(), ["application.play"], sources);
        compilation.Success.ShouldBeTrue();
        compilation.Value!.CommandReadMode.ShouldEqual(mode);
        var printed = new ScreenplayPrinter().Print(compilation.Value with { FileImports = [] });
        new ScreenplayCompiler().Parse(printed).Value!.CommandReadMode.ShouldEqual(mode);
    }

    [Theory]
    [InlineData("protected", "protected", CommandReadMode.Protected)]
    [InlineData("protected", "legacy", CommandReadMode.Protected)]
    [InlineData("legacy", "protected", CommandReadMode.Legacy)]
    [InlineData("legacy", "legacy", CommandReadMode.Legacy)]
    public void should_refuse_duplicate_or_conflicting_modes_across_files(string first, string second, CommandReadMode mode)
    {
        var compiler = new ScreenplayCompiler();
        var merged = PlayFolderMerge.Merge([compiler.Parse($"command reads {first}", "application.play"), compiler.Parse($"command reads {second}", "other.play")]);
        merged.Success.ShouldBeFalse();
        var diagnostic = merged.Diagnostics.Single();
        diagnostic.Code.ShouldEqual(DiagnosticCodes.InvalidCommandReadsDeclaration);
        diagnostic.Severity.ShouldEqual(DiagnosticSeverity.Error);
        diagnostic.Location.Path.ShouldEqual("other.play");
        merged.Value!.CommandReadMode.ShouldEqual(mode);
    }

    [Fact]
    void should_refuse_a_preamble_imported_into_a_module()
    {
        var sources = new InMemoryPlayDocumentSource(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["application.play"] = "module M\n  import \"fragment.play\"\n",
            ["fragment.play"] = "command reads protected\n"
        });
        var (_, compilation) = PlayApplicationAssembly.Compile(new ScreenplayCompiler(), ["application.play"], sources);
        compilation.Success.ShouldBeFalse();
        compilation.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidCommandReadsDeclaration && diagnostic.Location.Path == "fragment.play");
    }
}
