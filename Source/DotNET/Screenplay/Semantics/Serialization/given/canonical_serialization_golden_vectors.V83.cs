// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
namespace Cratis.Screenplay.Semantics.Serialization.given;

public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v83 golden.</summary>
    public static byte[] EsmV83Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v83.json");

    /// <summary>Creates a model covering the caller-sourced query key and graph fixture wire members.</summary>
    public static ExecutableSemanticModel CreateSemanticModelV83() => CreateIdentityModel("\n" + """
          feature PersonalViews
            slice StateView Profiles
              readmodel Profile
                reader String key
              query MyProfile => Profile optional
                by reader String from $identity.userName
              specification NoUserName
                given caller
                  authenticated
                  id "subject"
                then query MyProfile
                then denied
            slice StateView Assignments
              readmodel Assignment
                reader String key
                team String key
              query MyTeam => Assignment optional
                by
                  reader String from $identity.id
                  team String
              specification MyAssignment
                given caller
                  authenticated
                  id "subject"
                  userName "alice"
                then query MyTeam
                  arguments
                    team = "library"
            slice StateView Roles
              graph Access
                node Role
                  name String key
              readmodel RoleRow
                name String key
              query MyRole => RoleRow[] graph Access
                match role:Role
                return
                  name = role.name
              specification GraphReader
                given caller
                  authenticated
                  userName "alice"
                given graph Access
                  has node Role "Reader"
                then query MyRole
                  result
                    name = "Reader"
        """);
}
#endif
