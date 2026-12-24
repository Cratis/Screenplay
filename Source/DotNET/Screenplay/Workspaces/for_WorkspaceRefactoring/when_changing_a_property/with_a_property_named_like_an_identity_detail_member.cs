// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring.when_changing_a_property;

public class with_a_property_named_like_an_identity_detail_member : given.an_identity_member_workspace
{
    [Theory]
    [InlineData("Project")]
    [InlineData("Register")]
    void should_rename_it_without_touching_the_identity_read(string owner)
    {
        var result = Workspace.ProposeProperty(Request(owner));

        result.Conflicts.ShouldBeEmpty();
        result.Workspace!.Documents.Single().Text.ShouldContain("= $identity.office.name");
    }
}
