// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static class SemanticTypeDisplay
{
    internal static string Describe(SemanticTypeReference type, Func<SemanticId, string?> concept, Func<SemanticId, string?> composite)
    {
        var name = type.Kind switch
        {
            SemanticTypeReferenceKind.Concept => concept(type.Target),
            SemanticTypeReferenceKind.CompositeType => composite(type.Target),
            _ => PrimitiveName(type.Primitive)
        };

        return type.IsCollection ? $"{name}[]" : name ?? "unknown";
    }

    internal static string PrimitiveName(SemanticPrimitiveType primitive) => primitive switch
    {
        SemanticPrimitiveType.Text => "String",
        SemanticPrimitiveType.WholeNumber => "Int",
        SemanticPrimitiveType.DecimalNumber => "Decimal",
        SemanticPrimitiveType.Boolean => "Bool",
        _ => primitive.ToString()
    };
}
