// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_a_rehearsal_to_production : given.a_refactoring_workspace
{
    const string Source = """
        rehearsal Staging
        module M
          feature F
            slice StateChange S
              command C
                produces E
              event E
        """;
    WorkspaceAuthoringResult _result = null!;

    void Establish() => Workspace = ScreenplayWorkspace.Create("Records", [Document("records", "application.play", Source)], SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Records")));

    void Because() => _result = Workspace.ProposeRename(Rename<RehearsalSyntax>("Staging", "Production"));

    [Fact] void should_refuse() => _result.Accepted.ShouldBeFalse();
}
