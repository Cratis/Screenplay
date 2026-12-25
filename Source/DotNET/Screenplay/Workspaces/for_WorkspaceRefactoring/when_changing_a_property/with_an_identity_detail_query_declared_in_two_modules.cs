// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring.when_changing_a_property;

public class with_an_identity_detail_query_declared_in_two_modules : given.a_property_chain_workspace
{
    void Establish() => Workspace = Create("""
        identity
          office Office optional from query MyOffice by $identity.id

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
            slice StateView FindOffice
              readmodel Office
                person String
                name String
              query MyOffice => Office optional
                by person String
        module Directory
          feature Offices
            slice StateView FindOtherOffice
              readmodel Office
                person String
                name String
              query MyOffice => Office optional
                by person String
        """);

    [Theory]
    [InlineData("rename")]
    [InlineData("remove")]
    void should_refuse_the_change(string action)
    {
        var member = WorkspaceSyntaxIndex.Create(Workspace).Entries.First(entry => entry.Node is PropertySyntax property && string.Equals(property.Name, "name", StringComparison.Ordinal));
        var result = Workspace.ProposeProperty(new()
        {
            ExpectedRevision = Workspace.Revision,
            ExpectedCatalogRevision = Workspace.IdentityCatalog.Revision,
            Target = member.Handle,
            ExpectedName = "name",
            Action = action,
            NewName = action == "rename" ? "label" : null,
            Formatting = WorkspaceAuthoringFormatting.CanonicalizeTouchedDocuments
        });

        result.Conflicts.Single().Kind.ShouldEqual(WorkspaceConflictKind.UnsupportedPropertySpan);
        result.Conflicts.Single().Candidates.Select(candidate => candidate.Role).ShouldContain("mapping-source");
        result.WritePlan.ShouldBeNull();
    }
}
