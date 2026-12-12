// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Represents a top-level <c>rehearsal &lt;Name&gt;</c> declaration: a stage inside the production deployment that an
/// authorized caller selects per request, with its own configuration values and an availability preset.
/// </summary>
/// <remarks>
/// A rehearsal is a fourth grant level next to tenant, user and system. Its preset is applied on top of the production
/// defaults: it grants audiences and suspends parts. Production is the absence of a rehearsal, so <c>Production</c>
/// (and <c>Main</c>) can never be declared.
/// </remarks>
/// <param name="Name">The name of the rehearsal, unique application-wide ignoring case.</param>
/// <param name="Grants">The <see cref="RehearsalGrantSyntax">audiences the rehearsal grants</see>, one per <c>grants</c> line.</param>
/// <param name="Suspends">The <see cref="RehearsalSuspensionSyntax">parts the rehearsal suspends</see>, one per <c>suspends</c> line.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record RehearsalSyntax(
    string Name,
    IEnumerable<RehearsalGrantSyntax> Grants,
    IEnumerable<RehearsalSuspensionSyntax> Suspends,
    SourceLocation Location) : SyntaxNode(Location)
{
    /// <summary>
    /// Gets the description of the rehearsal, shown to the people who switch to it.
    /// </summary>
    public string? Description { get; init; }
}

/// <summary>
/// Represents a <c>grants &lt;Audience&gt;</c> line of a rehearsal: every caller in the rehearsal holds the audience.
/// </summary>
/// <param name="Audience">The name of the declared audience the rehearsal grants.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record RehearsalGrantSyntax(string Audience, SourceLocation Location) : SyntaxNode(Location);

/// <summary>
/// Represents a <c>suspends &lt;PartPath&gt;</c> line of a rehearsal: the module, feature or slice is not there in the rehearsal.
/// </summary>
/// <param name="Path">The <c>/</c>-separated path of the part: <c>Module</c>, <c>Module/Feature</c> or <c>Module/Feature/Slice</c>, with nested features between.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record RehearsalSuspensionSyntax(string Path, SourceLocation Location) : SyntaxNode(Location);
