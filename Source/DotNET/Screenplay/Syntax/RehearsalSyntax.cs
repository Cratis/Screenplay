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

    /// <summary>
    /// Gets the <c>available for | when | with</c> gates deciding who the rehearsal is there for, all of which have to hold.
    /// </summary>
    /// <remarks>
    /// The gates are decided against the caller's production grants - tenant, user and system - never against the
    /// rehearsal's own preset, so a rehearsal cannot make itself available.
    /// </remarks>
    public IEnumerable<AvailableSyntax> Available { get; init; } = [];

    /// <summary>
    /// Gets the <c>authorize &lt;Policy&gt;</c> line naming the declared policy a caller has to satisfy to select the rehearsal,
    /// or <see langword="null"/> when none is declared.
    /// </summary>
    public AuthorizeSyntax? Authorize { get; init; }

    /// <summary>
    /// Gets the <see cref="RehearsalOverridesSyntax">availability overrides</see> the rehearsal allows, or <see langword="null"/>
    /// when nobody may override availability in it outside Development.
    /// </summary>
    public RehearsalOverridesSyntax? Overrides { get; init; }
}

/// <summary>
/// Represents an <c>overrides narrow | widen for &lt;Audiences&gt;</c> line of a rehearsal, with an optional nested
/// <c>authorize &lt;Policy&gt;</c>: who may override availability per request while in the rehearsal.
/// </summary>
/// <remarks>
/// Narrow may switch parts and audiences off only; widen may switch them on and off. Suspensions are never overridable.
/// </remarks>
/// <param name="Permission">The <see cref="RehearsalOverridePermission">permission</see> granted.</param>
/// <param name="Available">The <c>for</c> gate naming the audiences a caller has to hold, written with the <c>available for</c> grammar.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record RehearsalOverridesSyntax(RehearsalOverridePermission Permission, AvailableSyntax Available, SourceLocation Location) : SyntaxNode(Location)
{
    /// <summary>
    /// Gets the nested <c>authorize &lt;Policy&gt;</c> naming the declared policy a caller has to satisfy as well,
    /// or <see langword="null"/> when none is declared.
    /// </summary>
    public AuthorizeSyntax? Authorize { get; init; }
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
