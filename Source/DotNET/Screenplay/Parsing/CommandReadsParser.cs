// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static class CommandReadsParser
{
    internal static bool IsDeclaration(string content) => Words(content) is ["command", "reads", ..];

    internal static CommandReadMode? ReadMode(string content) => Words(content) switch
    {
        ["command", "reads", "protected"] => CommandReadMode.Protected,
        ["command", "reads", "legacy"] => CommandReadMode.Legacy,
        _ => null
    };

    static string[] Words(string content) => content.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
}
