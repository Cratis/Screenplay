// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// A nominal scalar domain, independent of field names and runtime values.
/// </summary>
/// <param name="Kind"></param>
/// <param name="Primitive"></param>
/// <param name="Target"></param>
internal sealed record AuthoringIdentityDomain(AuthoringIdentityDomainKind Kind, string Primitive, string Target)
{
    internal string Name => Target.Length == 0 ? Primitive : Target;
}
