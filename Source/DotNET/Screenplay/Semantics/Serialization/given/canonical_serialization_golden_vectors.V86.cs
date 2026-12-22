// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Semantics.Serialization.given;

public static partial class canonical_serialization_golden_vectors
{
    public static byte[] EsmV86Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v86.json");

    public static ExecutableSemanticModel CreateSemanticModelV86()
    {
        const string source = """
            module Booking
              feature Rooms
                slice StateChange Opening
                  command SetOpeningHour
                    opensAt Time
                    produces OpeningHourSet
                      opensAt = opensAt
                  event OpeningHourSet
                    opensAt Time
                  specification Opens
                    when SetOpeningHour opensAt = "08:30"
                    then OpeningHourSet opensAt = "08:30"
            """;
        var workspace = ScreenplayWorkspace.Create("Booking",
            [WorkspaceDocument.Create("model", PortablePlayPath.Parse("model.play"), Encoding.UTF8.GetBytes(source))],
            SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Booking")));
        return workspace.Compilation.Value?.Model ?? throw new InvalidSemanticContract("The time of day golden did not bind.");
    }
}
