// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring.given;

public class an_identity_member_workspace : a_property_chain_workspace
{
    protected const string IdentitySource = """
        identity
          department String from claim "department"
          office Office optional from query MyOffice by $identity.id

        module Projects
          feature Registration
            slice StateChange Register
              command Register
                id String identifier
                name String
                produces Registered
                  for id
                  name = name
                  office = $identity.office.name
                  department = $identity.department
              event Registered
                name String
                office String
                department String
            slice StateView FindOffice
              readmodel Office
                person String
                name String
              query MyOffice => Office optional
                by person String
            slice StateView Lookup
              readmodel Project
                projectId String
                name String
              query Projects => Project[]
        """;

    void Establish()
    {
        Workspace = Create(IdentitySource);
        Assert.True(Workspace.Compilation.Success, string.Join(" | ", Workspace.Compilation.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}")));
    }
}
