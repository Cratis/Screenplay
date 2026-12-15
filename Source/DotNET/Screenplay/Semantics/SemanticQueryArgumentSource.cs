// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>The authenticated caller value that supplies an executable query key part.</summary>
public enum SemanticQueryArgumentSource
{
    /// <summary>The caller identifier.</summary>
    IdentityId,

    /// <summary>The caller user name.</summary>
    IdentityUserName
}
