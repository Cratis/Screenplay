// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
namespace Cratis.Screenplay.Semantics.Serialization.given;

public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v82 golden.</summary>
    public static byte[] EsmV82Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v82.json");

    /// <summary>Creates the identity-details model with a root update-only projection handler.</summary>
    public static ExecutableSemanticModel CreateSemanticModelV82() => CreateIdentityModel("\n" + """
          feature ProjectStatus
            slice StateChange RenameProject
              command RenameProject
                changeId Uuid identifier
                projectId Uuid
                label String
                produces ProjectRenamed
                  for changeId
                  projectId = projectId
                  label = label
              event ProjectRenamed
                projectId Uuid
                label String
            slice StateView SeeProjectStatus
              readmodel ProjectStatus
                projectId Uuid key
                label String
              query GetProjectStatus => ProjectStatus optional
                by projectId Uuid
              projection BuildProjectStatus => ProjectStatus
                from ProjectRenamed key projectId update only
                  label = label
        """);
}
#endif
