// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

/// <summary>
/// Reads the roles an application declares (ESM v78).
/// </summary>
internal static partial class SemanticModelRead
{
    internal static SemanticRole Role(ref Utf8JsonReader reader)
    {
        Object(ref reader, "role");
        var seen = NewSeen();
        string? name = null;
        string? description = null;
        ImmutableArray<string> carries = default;
        bool? operatorOnly = null;
        while (NextProperty(ref reader, seen, "role") is { } property)
        {
            switch (property)
            {
                case "name": name = String(ref reader, property); break;
                case "description": description = String(ref reader, property); break;
                case "carries": carries = StringArray(ref reader, property); break;
                case "operatorOnly": operatorOnly = Boolean(ref reader, property); break;
                default: throw Unknown(property, "role");
            }
        }

        Required(!string.IsNullOrEmpty(name) && !carries.IsDefault && operatorOnly is not null, "role");
        return new(name!, carries, operatorOnly!.Value) { Description = description };
    }
}
