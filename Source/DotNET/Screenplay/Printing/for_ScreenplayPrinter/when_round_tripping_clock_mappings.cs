// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_clock_mappings : Specification
{
    [Fact]
    void should_preserve_the_two_forms_and_leave_exact_workspace_source_intact()
    {
        const string source = "module M\r\n  feature F\r\n    slice StateChange S\r\n      command C\r\n        produces Done\r\n          deadline  =  today + 14 days   // local days\r\n          opened = date of now\r\n      event Done\r\n        deadline Date\r\n        opened Date\r\n";
        var document = WorkspaceDocument.Create("model", PortablePlayPath.Parse("model.play"), Encoding.UTF8.GetBytes(source));
        var workspace = ScreenplayWorkspace.Create("M", [document], SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("M")));
        var tree = new ScreenplayCompiler().Parse(document.Text).Value!;
        var printed = new ScreenplayPrinter().Print((ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(tree)));
        var result = new ScreenplayCompiler().Compile(printed);
        Assert.True(result.Success);
        var mappings = result.Value!.Modules.Single().Features.Single().Slices.Single().Commands.Single().Produces.Single().Mappings.ToArray();
        Assert.IsType<ClockOffsetExpressionSyntax>(mappings[0].Source).Amount.ShouldEqual(14);
        Assert.IsType<PathExpressionSyntax>(Assert.IsType<DateOfExpressionSyntax>(mappings[1].Source).Operand).Path.ShouldEqual("now");
        Encoding.UTF8.GetString(workspace.Documents.Single().Bytes.AsSpan()).ShouldEqual(source);
    }
}
