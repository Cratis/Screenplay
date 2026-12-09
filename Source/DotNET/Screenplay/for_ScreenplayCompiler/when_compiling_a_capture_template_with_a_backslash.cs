// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Screenplay.for_ScreenplayCompiler;

public class when_compiling_a_capture_template_with_a_backslash : Specification
{
    CompilationResult<CaptureSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().CompileCapture(
        """
        capture Feed
          map
            label = `\${id}`
        """);

    [Fact] void should_compile() => _result.Success.ShouldBeTrue();

    [Fact]
    void should_keep_the_backslash_before_the_interpolated_property()
    {
        var template = (TemplateExpressionSyntax)((CaptureMapEntrySyntax)_result.Value!.Map.Single()).Source;
        template.Parts.Select(part => part switch
        {
            TemplateTextSyntax text => text.Text,
            TemplateInterpolationSyntax { Expression: PathExpressionSyntax path } => path.Path,
            _ => null
        }).ShouldEqual(["\\", "id"]);
    }
}
