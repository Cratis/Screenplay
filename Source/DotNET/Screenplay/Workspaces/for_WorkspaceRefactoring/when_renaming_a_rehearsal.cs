// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_a_rehearsal : given.a_refactoring_workspace
{
    const string Source = """
        rehearsal Staging
          description "Against partners' test systems"
        system PartnerApi
          setting baseUrl = "https://api.partner.com"
          setting baseUrl in Staging = "https://sandbox.partner.com"
        module M
          feature F
            slice StateChange S
              command C
                produces E
              event E
        """;
    WorkspaceAuthoringResult _result = null!;

    void Establish() => Workspace = ScreenplayWorkspace.Create("Records", [Document("records", "application.play", Source)], SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Records")));

    void Because() => _result = Workspace.ProposeRename(Rename<RehearsalSyntax>("Staging", "Sandbox"));

    [Fact] void should_accept() => _result.Accepted.ShouldBeTrue();
    [Fact]
    void should_rename_the_declaration_and_every_setting_in_it() => _result.Workspace.Documents.Single().Text.ShouldEqual(Source
        .Replace("rehearsal Staging", "rehearsal Sandbox", StringComparison.Ordinal)
        .Replace("in Staging", "in Sandbox", StringComparison.Ordinal));
}
