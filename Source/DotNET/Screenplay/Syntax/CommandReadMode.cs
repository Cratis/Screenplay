// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Defines the explicitly authored command decision-read mode.
/// </summary>
public enum CommandReadMode
{
    /// <summary>
    /// Command reads participate in protected decision consistency.
    /// </summary>
    Protected,

    /// <summary>
    /// Command reads keep their legacy semantics without protected decision consistency.
    /// </summary>
    Legacy
}
