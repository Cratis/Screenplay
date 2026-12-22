// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Defines the explicitly selected command decision-read contract.
/// </summary>
public enum SemanticCommandReadMode
{
    /// <summary>
    /// Reads enroll protected decision dependencies before command evaluation.
    /// </summary>
    Protected,

    /// <summary>
    /// The application explicitly opts out of protected decision reads.
    /// </summary>
    Legacy
}
