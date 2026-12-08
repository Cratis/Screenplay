// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_beside_a_system_ability_invocation : given.a_refactoring_workspace
{
    WorkspaceAuthoringResult _result;

    void Establish() => Workspace = ScreenplayWorkspace.Create("Demo",
        [Document("model", "model.play", """
            system Remote
              ability Ping safe

            trigger Tick

            module Demo
              feature Sample
                slice Automation Call
                  reaction R
                    when Tick
                      invokes Remote.Ping
                slice StateView Snapshot
                  readmodel SnapshotView
                    id String key
            """)],
        SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Demo")));

    void Because() => _result = Workspace.ProposeRename(Rename<ReadModelSyntax>("SnapshotView", "SnapshotViewX"));

    [Fact] void should_accept_the_rename() => _result.Accepted.ShouldBeTrue();

    [Fact]
    void should_keep_the_invocation_and_rename_the_read_model()
    {
        var nodes = WorkspaceSyntaxIndex.Create(_result.Workspace!).Entries.Select(entry => entry.Node).ToArray();
        nodes.OfType<InvokesSyntax>().Single().Command.ShouldEqual("Remote.Ping");
        nodes.OfType<ReadModelSyntax>().Single().Name.ShouldEqual("SnapshotViewX");
    }
}
