// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpSyntaxIndex;

public class when_indexing_roles : Specification
{
    McpSyntaxIndex _index;

    void Because()
    {
        var application = new ScreenplayCompiler().Compile("""
            role Member
            role Maintainer
              description "Runs the workspace"
              carries Member
            """).Value!;
        _index = new();
        _index.VisitApplication(application);
        _index.Complete(application);
    }

    [Fact] void should_list_every_role_as_a_declaration() => _index.Declarations.Where(declaration => declaration.Kind == "Role").Select(declaration => declaration.Name).ShouldEqual(["Member", "Maintainer"]);
}
