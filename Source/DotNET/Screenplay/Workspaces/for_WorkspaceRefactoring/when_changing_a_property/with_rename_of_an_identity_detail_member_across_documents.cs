// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Semantics;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring.when_changing_a_property;

public class with_rename_of_an_identity_detail_member_across_documents : given.a_property_chain_workspace
{
    void Establish()
    {
        Workspace = ScreenplayWorkspace.Create(
            "Projects",
            [
                Document("identity", """
                    identity
                      office Office optional from query MyOffice by $identity.id
                    """),
                Document("command", """
                    module Projects
                      feature Registration
                        slice StateChange Register
                          command Register
                            id String identifier
                            produces Registered
                              for id
                              office = $identity.office.name
                          event Registered
                            office String
                    """),
                Document("readmodel", """
                    module Projects
                      feature Directory
                        slice StateView FindOffice
                          readmodel Office
                            person String
                            name String
                          query MyOffice => Office optional
                            by person String
                    """)
            ],
            SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Projects")));
        Assert.True(Workspace.Compilation.Success, string.Join(" | ", Workspace.Compilation.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}")));
    }

    void Because() => Result = Workspace.ProposeProperty(Request("Office"));

    [Fact] void should_accept_the_rename() => Result.Conflicts.ShouldBeEmpty();
    [Fact] void should_rewrite_the_identity_read_in_the_command_document() => Text("command.play").ShouldContain("= $identity.office.label");
    [Fact] void should_still_compile() => Result.Workspace!.Compilation.Success.ShouldBeTrue();

    static WorkspaceDocument Document(string name, string source) => WorkspaceDocument.Create(name, PortablePlayPath.Parse($"{name}.play"), Encoding.UTF8.GetBytes(source));

    string Text(string path) => Result.Workspace!.Documents.Single(document => document.Path.ToString() == path).Text;
}
