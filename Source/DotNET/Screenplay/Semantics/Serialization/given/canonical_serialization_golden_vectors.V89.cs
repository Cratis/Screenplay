// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Semantics.Serialization.given;

public static partial class canonical_serialization_golden_vectors
{
    public static byte[] EsmV89Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v89.json");

    public static ExecutableSemanticModel CreateSemanticModelV89() => BindStreamPrefixGolden(includePrefixes: true);

    internal static ExecutableSemanticModel BindStreamPrefixGolden(bool includePrefixes)
    {
        const string source = """
            eventsource Booking
              stream Notes
                streamId String
                prefix "note:"
              stream Periods
                streamId
                  room String
                  period String
                prefix "period:"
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
        var text = includePrefixes ? source : source.Replace("\n    prefix \"note:\"", "", StringComparison.Ordinal)
            .Replace("\n    prefix \"period:\"", "", StringComparison.Ordinal);
        var workspace = ScreenplayWorkspace.Create("Booking",
            [WorkspaceDocument.Create("model", PortablePlayPath.Parse("model.play"), Encoding.UTF8.GetBytes(text))],
            SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Booking")));
        return workspace.Compilation.Value?.Model ?? throw new InvalidSemanticContract("The stream id prefix golden did not bind.");
    }
}
