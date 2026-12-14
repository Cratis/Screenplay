// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpSyntaxIndex;

public class when_indexing_groups : Specification
{
    McpSyntaxIndex _index;

    void Because()
    {
        var application = new ScreenplayCompiler().Compile("""
            group Finance
            group Payroll
              description "Runs the workspace"
            """).Value!;
        _index = new();
        _index.VisitApplication(application);
        _index.Complete(application);
    }

    [Fact] void should_list_every_group_as_a_declaration() => _index.Declarations.Where(declaration => declaration.Kind == "Group").Select(declaration => declaration.Name).ShouldEqual(["Finance", "Payroll"]);
}
