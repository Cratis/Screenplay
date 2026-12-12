// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

internal static partial class SemanticModelRead
{
    internal static SemanticDecisionRead DecisionRead(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "decision read");
        var seen = NewSeen();
        string? name = null;
        SemanticId model = default;
        SemanticId key = default;
        string? presence = null;
        string? message = null;
        SemanticCommandRoute? stream = null;
        string? reducer = null;
        while (NextProperty(ref reader, seen, "decision read") is { } property)
        {
            switch (property)
            {
                case "name": name = String(ref reader, property); break;
                case "readModel": model = Identifier(ref reader, property); break;
                case "key": key = Identifier(ref reader, property); break;
                case "presence": presence = String(ref reader, property); break;
                case "message" when schemaVersion >= LanguageVersion.V64.Major: message = String(ref reader, property); break;
                case "stream" when schemaVersion >= SemanticVersion.V75.Major:
                    RequiredToken(ref reader, JsonTokenType.StartObject, property);
                    stream = CommandRoute(ref reader);
                    break;
                case "reducer" when schemaVersion >= SemanticVersion.V75.Major: reducer = String(ref reader, property); break;
                default: throw Unknown(property, "decision read");
            }
        }
        Required(name is not null && model.IsSet && key.IsSet && presence == "required", "decision read");
        return new(name!, model, key, SemanticDecisionReadPresence.Required) { Message = message, Stream = stream, Reducer = reducer };
    }
}
