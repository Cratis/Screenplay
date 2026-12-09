// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Parsing;

internal static class LiteralKinds
{
    internal static bool Fits(object value, string type) => type switch
    {
        "String" or "Uuid" or "Date" or "DateTime" => value is string,
        "Bool" => value is bool,
        "Int" or "Decimal" => value is not (string or bool),
        _ => true
    };
}
