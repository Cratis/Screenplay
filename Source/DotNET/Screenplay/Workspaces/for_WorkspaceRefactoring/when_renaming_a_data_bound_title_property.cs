// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_a_data_bound_title_property : given.a_refactoring_workspace
{
    [Fact]
    void should_refuse_to_leave_the_binding_stale()
    {
        const string source = """
            module Projects
              feature Tracking
                slice StateView Details
                  readmodel ProjectView
                    name String
                  query GetProject => ProjectView optional
                  screen Project
                    title "Project" from data ProjectView.name
                    data ProjectView via query GetProject
            """;
        Workspace = ScreenplayWorkspace.Create("Projects", [Document("projects", "projects.play", source)],
            SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Projects")));
        var result = Workspace.ProposeProperty(new()
        {
            ExpectedRevision = Workspace.Revision,
            ExpectedCatalogRevision = Workspace.IdentityCatalog.Revision,
            Target = WorkspaceSyntaxIndex.Create(Workspace).Entries.Single(entry => entry.Node is PropertySyntax).Handle,
            ExpectedName = "name",
            Action = "rename",
            NewName = "displayName"
        });
        Assert.False(result.Accepted);
        Assert.Equal(WorkspaceConflictKind.UnsupportedPropertySpan, Assert.Single(result.Conflicts).Kind);
    }
}
