// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.given;

public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v90 golden.</summary>
    public static byte[] EsmV90Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v90.json");

    /// <summary>Creates the v90 model with required, optional and concept members of a query-sourced detail beside a whole scalar detail.</summary>
    public static ExecutableSemanticModel CreateSemanticModelV90() => query_filter_source.Compile(
        """
        concept EmailAddress : String pii

        identity
          description "Verified caller details"
          department String optional from claim "department"
          office Office optional from query MyOffice by $identity.id

        module Projects
          feature Registration
            slice StateChange RegisterProject
              command RegisterProject
                projectId Uuid identifier
                produces ProjectRegistered
                  for projectId
                  department = $identity.department
                  officeName = $identity.office.name
                  officeEmail = $identity.office.email
                  officeFloor = $identity.office.floor
              event ProjectRegistered
                department String optional
                officeName String
                officeEmail EmailAddress
                officeFloor Int optional

          feature Directory
            slice StateView FindOffice
              readmodel Office
                person String
                name String
                email EmailAddress
                floor Int optional
              query MyOffice => Office optional
                by person String
        """).Model;
}
#endif
