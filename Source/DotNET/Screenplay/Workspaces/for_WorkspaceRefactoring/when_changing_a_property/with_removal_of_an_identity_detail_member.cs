// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring.when_changing_a_property;

public class with_removal_of_an_identity_detail_member : given.an_identity_member_workspace
{
    void Because() => Result = Workspace.ProposeProperty(Request("Office", "remove"));

    [Fact] void should_refuse() => Result.Conflicts.Single().Kind.ShouldEqual(WorkspaceConflictKind.PropertyReadersExist);
    [Fact] void should_list_the_identity_read() => Result.PropertyReport.NeedsDecision.Single().Candidates.Single().Role.ShouldEqual("mapping-source");
    [Fact] void should_not_write() => Result.WritePlan.ShouldBeNull();
}
