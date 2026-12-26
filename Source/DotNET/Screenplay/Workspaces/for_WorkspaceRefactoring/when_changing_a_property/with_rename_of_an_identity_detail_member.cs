// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring.when_changing_a_property;

public class with_rename_of_an_identity_detail_member : given.an_identity_member_workspace
{
    void Because() => Result = Workspace.ProposeProperty(Request("Office"));

    [Fact] void should_accept_the_rename() => Result.Conflicts.ShouldBeEmpty();
    [Fact] void should_rewrite_the_identity_read() => Candidate.ShouldContain("= $identity.office.label");
    [Fact] void should_keep_the_claim_read() => Candidate.ShouldContain("= $identity.department");
    [Fact] void should_still_compile() => Result.Workspace!.Compilation.Success.ShouldBeTrue();
}
