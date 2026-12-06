// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Files.for_PlayFolderMerge;

public class when_composing_a_default_locale : Specification
{
    [Fact]
    void should_carry_the_root_declaration_across_imports()
    {
        var sources = new InMemoryPlayDocumentSource(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["application.play"] = "default locale nb\nimport \"module.play\"\n",
            ["module.play"] = "module M\n  feature F\n    slice StateChange S\n      command Submit\n        value String\n"
        });
        var (_, compilation) = PlayApplicationAssembly.Compile(new ScreenplayCompiler(), ["application.play"], sources);
        compilation.Success.ShouldBeTrue();
        compilation.Value!.DefaultLocale!.Tag.ShouldEqual("nb");
    }

    [Theory]
    [InlineData("default locale nb")]
    [InlineData("default locale en")]
    public void should_refuse_a_second_declaration_in_another_file(string second)
    {
        var compiler = new ScreenplayCompiler();
        var merged = PlayFolderMerge.Merge([compiler.Parse("default locale nb", "application.play"), compiler.Parse(second, "other.play")]);
        merged.Success.ShouldBeFalse();
        merged.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidDefaultLocaleDeclaration && diagnostic.Location.Path == "other.play");
    }

    [Fact]
    void should_refuse_a_declaration_imported_into_a_module()
    {
        var sources = new InMemoryPlayDocumentSource(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["application.play"] = "module M\n  import \"fragment.play\"\n",
            ["fragment.play"] = "default locale nb\n"
        });
        var (_, compilation) = PlayApplicationAssembly.Compile(new ScreenplayCompiler(), ["application.play"], sources);
        compilation.Success.ShouldBeFalse();
        compilation.Diagnostics.Single(diagnostic => diagnostic.Location.Path == "fragment.play").Code.ShouldEqual(DiagnosticCodes.UnexpectedInPlacedFile);
    }
}
