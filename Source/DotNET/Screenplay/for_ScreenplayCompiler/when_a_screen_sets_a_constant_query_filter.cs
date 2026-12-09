// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Printing;

namespace Cratis.Screenplay.for_ScreenplayCompiler;

public class when_a_screen_sets_a_constant_query_filter
{
    internal const string Source = """
        module Projects
          feature Tracking
            slice StateView ListProjects
              readmodel ProjectView
                archived Bool
              query ListProjects => ProjectView[]
                filter archived Bool optional
              screen Projects
                data ProjectView[] via query ListProjects
                  filter archived = false
        """;

    [Fact]
    void should_compile_and_keep_the_filter_in_the_authoring_round_trip()
    {
        var compiler = new ScreenplayCompiler();
        var compiled = compiler.Compile(Source);
        Assert.Empty(compiled.Diagnostics);
        var printer = new ScreenplayPrinter();
        var printed = printer.Print(compiled.Value!);
        Assert.Contains("\n          filter archived = false\n", printed, StringComparison.Ordinal);
        var recompiled = compiler.Compile(printed);
        Assert.Empty(recompiled.Diagnostics);
        Assert.Equal(printed, printer.Print(recompiled.Value!));
    }

    [Theory]
    [InlineData("filter missing = false", "PLAY1196")]
    [InlineData("filter archived = \"no\"", "PLAY1197")]
    [InlineData("filter archived = null", "PLAY1197")]
    [InlineData("filter archived = item.archived", "PLAY1197")]
    [InlineData("filter archived = $context.tenant", "PLAY1197")]
    [InlineData("filter archived = false and true", "PLAY1197")]
    [InlineData("filter archived = false\n          filter archived = true", "PLAY1198")]
    void should_diagnose_invalid_filter_arguments(string childLines, string code)
    {
        var compiled = new ScreenplayCompiler().Compile(Source.Replace("filter archived = false", childLines, StringComparison.Ordinal));
        Assert.Equal(code, Assert.Single(compiled.Diagnostics).Code);
    }

    [Theory]
    [InlineData("by archived Bool")]
    [InlineData("filter archived Bool from $context.tenant")]
    void should_not_set_an_argument_the_screen_does_not_own(string declaration)
    {
        var compiled = new ScreenplayCompiler().Compile(Source.Replace("filter archived Bool optional", declaration, StringComparison.Ordinal));
        Assert.Contains(compiled.Diagnostics, diagnostic => diagnostic.Code == "PLAY1196");
    }

    [Fact]
    void should_not_set_a_filter_also_set_by_table_search()
    {
        var source = Source.Replace("archived Bool", "name String", StringComparison.Ordinal)
            .Replace("filter name String optional", "filter name String optional matching name contains name", StringComparison.Ordinal)
            .Replace("filter archived = false", "filter name = \"Project\"\n        table ProjectView\n          search sets ListProjects.name\n          column name label \"Name\"", StringComparison.Ordinal);
        Assert.Contains(new ScreenplayCompiler().Compile(source).Diagnostics, diagnostic => diagnostic.Code == "PLAY1198");
    }
}
