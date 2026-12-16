// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>The synthetic audit identity of a specification's action.</summary>
/// <param name="Subject">The audit identity subject, or an empty string when omitted.</param>
/// <param name="Name">The audit display name, or an empty string when omitted.</param>
/// <param name="UserName">The audit user name, or an empty string when omitted.</param>
public sealed record SemanticSpecificationIdentity(string Subject, string Name, string UserName);
