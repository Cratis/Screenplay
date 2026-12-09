// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_a_data_bound_title
{
    [Fact]
    void should_preserve_the_binding_and_fallback()
    {
        const string source = """
            module Projects
              feature Tracking
                slice StateView Details
                  readmodel ProjectView
                    name String
                  query GetProject => ProjectView optional
                  screen Project
                    title $strings.project from data ProjectView.name
                    data ProjectView via query GetProject
            """;
        var compiler = new ScreenplayCompiler();
        var syntax = compiler.Compile(source).Value!;
        var printed = new ScreenplayPrinter().Print((ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(syntax)));
        var compiled = compiler.Compile(printed);
        Assert.True(compiled.Success);
        var title = compiled.Value!.Modules.Single().Features.Single().Slices.Single().Screens.Single().Directives.OfType<ScreenTitleSyntax>().Single();
        Assert.Equal("$strings.project", title.Text);
        Assert.Equal("ProjectView.name", title.Binding!.Path);
        Assert.Equal(printed, new ScreenplayPrinter().Print(compiled.Value));
    }
}
