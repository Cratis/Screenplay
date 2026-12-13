// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_an_audience_rehearsal_access_names : given.a_refactoring_workspace
{
    const string Source = """
        audience Testers
        policy RehearsalUsers
          require role "Tester"
        rehearsal Staging
          available for Testers
          authorize RehearsalUsers
          overrides widen for Testers
            authorize RehearsalUsers
        """;
    WorkspaceAuthoringResult _result = null!;

    void Establish() => Workspace = ScreenplayWorkspace.Create("Records", [Document("records", "application.play", Source)], SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Records")));

    void Because() => _result = Workspace.ProposeRename(Rename<AudienceSyntax>("Testers", "QualityAssurance"));

    [Fact] void should_accept() => _result.Accepted.ShouldBeTrue();
    [Fact] void should_rename_the_audience_in_both_gates() => _result.Workspace.Documents.Single().Text.ShouldEqual(Source.Replace("Testers", "QualityAssurance", StringComparison.Ordinal));
}
