// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Semantics.Serialization.given;

public static partial class canonical_serialization_golden_vectors
{
    public static byte[] EsmV87Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v87.json");

    public static ExecutableSemanticModel CreateSemanticModelV87()
    {
        const string source = """
            policy HeldByCaller
              reads Item as row by itemId
              require authenticated and row.holder == $identity.userName

            module Lending
              feature Items
                slice StateChange Returning
                  command ReturnItem
                    itemId String identifier
                    authorize HeldByCaller
                    produces ItemReturned
                      for itemId
                  event ItemReturned
                  specification TheHolderReturns
                    given readmodel Item
                      itemId = "drill"
                      holder = "alice"
                    given caller
                      authenticated
                      userName "alice"
                    when ReturnItem
                      itemId = "drill"
                    then ItemReturned
                  specification SomeoneElseIsDenied
                    given readmodel Item
                      itemId = "drill"
                      holder = "alice"
                    given caller
                      authenticated
                      userName "bob"
                    when ReturnItem
                      itemId = "drill"
                    then denied
                  specification AnIdentifierIsNotAUserName
                    given readmodel Item
                      itemId = "drill"
                      holder = "alice"
                    given caller
                      authenticated
                      id "alice"
                    when ReturnItem
                      itemId = "drill"
                    then denied
                slice StateView Lent
                  readmodel Item
                    itemId String key
                    holder String
                  event ItemLent
                    holder String
                  projection BuildItem => Item
                    from ItemLent
                      itemId = $eventSourceId
                      holder = holder
                  query LentItem => Item optional
                    by itemId String
                    authorize HeldByCaller
                  query MyItems => Item[]
                    narrow HeldByCaller
                  specification TheHolderReads
                    given readmodel Item
                      itemId = "drill"
                      holder = "alice"
                    given caller
                      authenticated
                      userName "alice"
                    then query LentItem
                      arguments
                        itemId = "drill"
                      result
                        itemId = "drill"
                        holder = "alice"
                  specification SomeoneElseCannotRead
                    given readmodel Item
                      itemId = "drill"
                      holder = "alice"
                    given caller
                      authenticated
                      userName "bob"
                    then query LentItem
                      arguments
                        itemId = "drill"
                    then denied
                  specification ACallerWithoutAUserNameCannotRead
                    given readmodel Item
                      itemId = "drill"
                      holder = "alice"
                    given caller
                      authenticated
                      id "alice"
                    then query LentItem
                      arguments
                        itemId = "drill"
                    then denied
                  specification OnlyHeldItemsAreListed
                    given readmodel Item
                      itemId = "drill"
                      holder = "alice"
                    given readmodel Item
                      itemId = "saw"
                      holder = "bob"
                    given caller
                      authenticated
                      userName "alice"
                    then query MyItems
                      result
                        itemId = "drill"
                        holder = "alice"
                  specification ACallerWithoutAUserNameSeesNoItems
                    given readmodel Item
                      itemId = "drill"
                      holder = "alice"
                    given caller
                      authenticated
                      id "alice"
                    then query MyItems
            """;
        var workspace = ScreenplayWorkspace.Create("Lending",
            [WorkspaceDocument.Create("model", PortablePlayPath.Parse("model.play"), Encoding.UTF8.GetBytes(source))],
            SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Lending")));
        return workspace.Compilation.Value?.Model ?? throw new InvalidSemanticContract("The caller user name golden did not bind.");
    }
}
