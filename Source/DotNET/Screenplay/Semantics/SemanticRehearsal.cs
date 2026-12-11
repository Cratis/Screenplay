// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Represents a declared rehearsal - a stage inside the production deployment that an authorized caller selects per
/// request - with the availability preset it applies on top of the production defaults. ESM v74.
/// </summary>
/// <remarks>
/// A rehearsal is a fourth grant level next to tenant, user and system: every caller in the rehearsal holds the audiences
/// it grants, and the parts it suspends are suspended for them. Production is the absence of a rehearsal. The
/// configuration values a rehearsal gives system settings are realization metadata carried by
/// <see cref="SemanticCompilation.SystemConfigurations"/>, not by the executable model.
/// </remarks>
/// <param name="Name">The rehearsal name, unique ignoring case; never <c>Production</c> or <c>Main</c>.</param>
/// <param name="Grants">The names of the audiences the rehearsal grants, in declaration order.</param>
/// <param name="Suspends">The <c>/</c>-separated paths of the modules, features and slices the rehearsal suspends, in declaration order.</param>
public sealed record SemanticRehearsal(string Name, ImmutableArray<string> Grants, ImmutableArray<string> Suspends)
{
    /// <summary>
    /// Gets the description shown to the people who switch to the rehearsal, or <see langword="null"/> when none is declared.
    /// </summary>
    public string? Description { get; init; }
}
