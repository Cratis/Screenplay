// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Represents how far an availability override reaches. ESM v77.
/// </summary>
public enum SemanticAvailabilityOverridePermission
{
    /// <summary>
    /// Parts and audiences may be switched off only.
    /// </summary>
    Narrow = 0,

    /// <summary>
    /// Parts and audiences may be switched on and off.
    /// </summary>
    Widen = 1
}
