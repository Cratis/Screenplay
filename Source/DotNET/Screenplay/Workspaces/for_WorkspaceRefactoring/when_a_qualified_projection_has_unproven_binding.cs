// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_a_qualified_projection_has_unproven_binding : given.a_refactoring_workspace
{
    WorkspaceAuthoringResult _referencedRename;
    WorkspaceAuthoringResult _unrelatedRename;

    void Establish() => Workspace = ScreenplayWorkspace.Create("Demo",
        [Document("model", "model.play", """
            module Demo
              feature Sample
                slice StateView Record
                  event Recorded
                  readmodel Records
                    id String key
                  projection Fold => Demo.Sample.Record.Records
                    from Recorded
                      id = id
                slice StateView Snapshot
                  readmodel SnapshotView
                    id String key
            """)],
        SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Demo")));

    void Because()
    {
        _referencedRename = Workspace.ProposeRename(Rename<ReadModelSyntax>("Records", "History"));
        _unrelatedRename = Workspace.ProposeRename(Rename<ReadModelSyntax>("SnapshotView", "SnapshotViewX"));
    }

    [Fact] void should_identify_the_projection_when_renaming_its_read_model() => _referencedRename.Conflicts.Single().Message.ShouldContain("Demo.Sample.Record.Records");

    [Fact] void should_accept_the_unrelated_rename() => _unrelatedRename.Conflicts.ShouldBeEmpty();
}
