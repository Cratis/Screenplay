// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

/// <summary>The named realization profiles a platform declaration can record.</summary>
public enum PlatformPreset
{
    /// <summary>The standard profile with an explicit personal-token agent allowlist.</summary>
    Standard = 0,

    /// <summary>The reserved OAuth profile, currently rejected.</summary>
    StandardOAuth = 1
}
