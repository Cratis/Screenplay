// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;

namespace Cratis.Screenplay.Parsing;

internal static class LiteralKinds
{
    internal static bool Fits(object value, string type) => type switch
    {
        "String" or "Uuid" or "Date" or "DateTime" => value is string,
        "Time" => value is string text && SemanticTimeOfDay.TryCanonical(text, out _),
        "Bool" => value is bool,
        "Int" or "Decimal" => value is not (string or bool),
        _ => true
    };
}
