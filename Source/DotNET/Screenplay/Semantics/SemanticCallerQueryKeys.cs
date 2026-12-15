// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static class SemanticCallerQueryKeys
{
    internal static bool HasSource(SemanticKeyedQuery query) => query.Argument?.Source is not null || query.KeyParts.Any(part => part.Source is not null);

    internal static SemanticQueryArgumentSource? Parse(string? source) => source switch
    {
        "identity.id" => SemanticQueryArgumentSource.IdentityId,
        "identity.userName" => SemanticQueryArgumentSource.IdentityUserName,
        _ => null
    };

    internal static string Token(SemanticQueryArgumentSource source) => source switch
    {
        SemanticQueryArgumentSource.IdentityId => "identity.id",
        SemanticQueryArgumentSource.IdentityUserName => "identity.userName",
        _ => throw new InvalidSemanticContract("Invalid caller-sourced query key.")
    };

    internal static bool Fits(SemanticQueryArgumentSource source, SemanticTypeReference type, Func<SemanticId, bool> isTextConcept)
    {
        if (type.IsCollection || type.IsOptional) return false;
        return type.Kind switch
        {
            SemanticTypeReferenceKind.Primitive => type.Primitive == SemanticIdentityQueryKey.TokenType(Token(source)),
            SemanticTypeReferenceKind.Concept => isTextConcept(type.Target),
            _ => false
        };
    }

    internal static SemanticValue? Resolve(SemanticQueryArgumentSource source, SemanticCaller? caller)
    {
        if (caller is not { Authenticated: true }) return null;
        var value = source switch
        {
            SemanticQueryArgumentSource.IdentityId => caller.Id,
            SemanticQueryArgumentSource.IdentityUserName => caller.UserName,
            _ => null
        };
        return string.IsNullOrEmpty(value) ? null : SemanticValue.Text(value);
    }

    internal static SemanticValue? Fill(SemanticKeyedQuery query, SemanticValue key, SemanticCaller? caller)
    {
        if (query.Argument?.Source is { } source) return Resolve(source, caller);
        if (!HasSource(query)) return key;

        var sourced = CallerParts(query, caller);
        if (sourced is null) return null;

        // A supplied scalar is still invalid for a composite key; null means the request omitted the key.
        return key switch
        {
            SemanticCompositeValue composite => SemanticValue.Composite([.. composite.Properties.Where(value => !sourced.ContainsKey(value.TargetProperty)), .. sourced.Values]),
            SemanticNullValue => SemanticValue.Composite([.. sourced.Values]),
            _ => key
        };
    }

    static Dictionary<SemanticId, SemanticPropertyValue>? CallerParts(SemanticKeyedQuery query, SemanticCaller? caller)
    {
        var values = new Dictionary<SemanticId, SemanticPropertyValue>();
        foreach (var part in query.KeyParts)
        {
            if (part.Source is not { } source) continue;
            if (Resolve(source, caller) is not { } value) return null;
            values.Add(part.KeyProperty, new(part.KeyProperty, value));
        }
        return values;
    }
}
