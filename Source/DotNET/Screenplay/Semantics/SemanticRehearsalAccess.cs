// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Represents whether a caller may select a rehearsal, and when not, who can change that.
/// </summary>
public enum SemanticRehearsalAccess
{
    /// <summary>
    /// The rehearsal is available to the caller and the caller is authorized to select it.
    /// </summary>
    Selectable = 0,

    /// <summary>
    /// The rehearsal is not available to the caller: the operator can grant the audiences it is available for.
    /// </summary>
    NotAvailable = 1,

    /// <summary>
    /// The caller is not authorized to select the rehearsal: the application decides who is.
    /// </summary>
    Forbidden = 2
}
