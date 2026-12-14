// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

internal static partial class SemanticModelRead
{
    internal static SemanticGroup Group(ref Utf8JsonReader reader)
    {
        Object(ref reader, "group");
        var seen = NewSeen();
        string? name = null;
        string? description = null;
        while (NextProperty(ref reader, seen, "group") is { } property)
        {
            switch (property)
            {
                case "name": name = String(ref reader, property); break;
                case "description": description = String(ref reader, property); break;
                default: throw Unknown(property, "group");
            }
        }

        Required(!string.IsNullOrEmpty(name), "group");
        return new(name!) { Description = description };
    }
}
