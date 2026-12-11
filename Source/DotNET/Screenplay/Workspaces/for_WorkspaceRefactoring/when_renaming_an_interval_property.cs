// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_an_interval_property : given.a_refactoring_workspace
{
    [Theory]
    [InlineData("startsAt", "beginsAt")]
    [InlineData("endsAt", "stopsAt")]
    [InlineData("resourceId", "roomId")]
    void should_retarget_the_constraint_to_the_renamed_event_property(string before, string after)
    {
        const string source = """
            module Work
              feature Rooms
                slice StateChange Book
                  event Booked
                    startsAt DateTime
                    endsAt DateTime
                    resourceId String
                  constraint Availability
                    no overlap startsAt until endsAt on Booked per resourceId
            """;
        Workspace = ScreenplayWorkspace.Create("Work", [Document("work", "work.play", source)],
            SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Work")));
        var result = Workspace.ProposeProperty(new()
        {
            ExpectedRevision = Workspace.Revision,
            ExpectedCatalogRevision = Workspace.IdentityCatalog.Revision,
            Target = WorkspaceSyntaxIndex.Create(Workspace).Entries.Single(entry => entry.Node is PropertySyntax property && property.Name == before).Handle,
            ExpectedName = before,
            Action = "rename",
            EventNeverPersisted = true,
            NewName = after
        });
        Assert.True(result.Accepted, string.Join('\n', result.Conflicts.Select(conflict => conflict.ToString())));
    }
}
