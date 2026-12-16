// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Semantics.Serialization.given;

public static partial class canonical_serialization_golden_vectors
{
    public static byte[] EsmV85Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v85.json");

    public static ExecutableSemanticModel CreateSemanticModelV85()
    {
        const string source = """
            module Billing
              feature Accounts
                slice StateChange Registration
                  command Register
                    number String
                    produces Registered
                      number = number
                  event Registered
                    number String
                  specification Registers
                    given identity
                      userName "ada"
                      subject "clerk-1"
                    when Register number = "A-1"
                    then Registered number = "A-1"
            """;
        var workspace = ScreenplayWorkspace.Create("Billing",
            [WorkspaceDocument.Create("model", PortablePlayPath.Parse("model.play"), Encoding.UTF8.GetBytes(source))],
            SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Billing")));
        return workspace.Compilation.Value?.Model ?? throw new InvalidSemanticContract("The audit identity golden did not bind.");
    }
}
