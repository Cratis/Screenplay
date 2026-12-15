// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

internal static class SemanticQueryArguments
{
    internal static ImmutableArray<SemanticProperty> RequestKeyProperties(SemanticKeyedQuery query) => KeyProperties(query, false);

    // Policies bind to the effective key, including parts populated from the caller.
    internal static ImmutableArray<SemanticProperty> KeyProperties(SemanticKeyedQuery query) => KeyProperties(query, true);

    static ImmutableArray<SemanticProperty> KeyProperties(SemanticKeyedQuery query, bool includeCallerOwned)
    {
        if (query.Argument is not { } argument)
        {
            return [.. query.KeyParts.Where(part => includeCallerOwned || part.Source is null).Select(part => new SemanticProperty(part.Id, part.Name, part.Type, false))];
        }

        return includeCallerOwned || argument.Source is null ? [new(argument.Id, argument.Name, argument.Type, false)] : [];
    }
}
