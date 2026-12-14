// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Identifies the purpose of a code attachment that cannot be executed by the reference model.
/// </summary>
public enum SemanticImplementationRole
{
    /// <summary>A command's handler.</summary>
    CommandHandler,

    /// <summary>A command's code validation.</summary>
    CommandValidation,

    /// <summary>A concept's code validation.</summary>
    ConceptValidation,

    /// <summary>A named validation rule's predicate.</summary>
    RulePredicate,

    /// <summary>A policy's code predicate.</summary>
    PolicyPredicate,

    /// <summary>A reducer rule's transition.</summary>
    ReducerTransition,

    /// <summary>A query's performer.</summary>
    QueryPerformer,

    /// <summary>A file-backed constraint.</summary>
    ConstraintPredicate,

    /// <summary>A reaction trigger's implementation.</summary>
    ReactionEffect,

    /// <summary>
    /// A concept's value generator; result version 1 is String, with Now/Tenant context only.
    /// </summary>
    ValueGeneration,

    /// <summary>
    /// The effect of a system ability (ESM v50, decision 0159).
    /// </summary>
    AbilityEffect,

    /// <summary>The body of a workflow compute node.</summary>
    WorkflowCompute,

    /// <summary>The body a state machine state runs on entry.</summary>
    StateEntryBody,

    /// <summary>
    /// The body that computes a provided value (ESM v55, decision 0165).
    /// </summary>
    ProvideValue,

    /// <summary>Provides a caller identity detail (ESM v81).</summary>
    IdentityDetailValue
}

/// <summary>Whether an attachment's content revision is known.</summary>
public enum SemanticAttachmentResolution
{
    /// <summary>The inline code or host-supplied file content was hashed.</summary>
    Resolved,

    /// <summary>The host has not supplied the file content; its path is not a revision.</summary>
    UnresolvedFile,

    /// <summary>
    /// The authored intent has no attached implementation body.
    /// </summary>
    Pending
}

/// <summary>An end-exclusive, zero-based UTF-16 range and one-based coordinates in the attachment's own source.</summary>
/// <param name="Start">The start offset.</param>
/// <param name="End">The end-exclusive offset.</param>
/// <param name="StartLine">The start line.</param>
/// <param name="StartColumn">The start column.</param>
/// <param name="EndLine">The end line.</param>
/// <param name="EndColumn">The end-exclusive column.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct SemanticImplementationBodySpan(int Start, int End, int StartLine, int StartColumn, int EndLine, int EndColumn);

/// <summary>
/// Describes an authored implementation attachment without interpreting its code.
/// </summary>
/// <param name="Role">The attachment's role.</param>
/// <param name="Owner">The address of its owning declaration, or the nearest addressable parent.</param>
/// <param name="Member">A stable discriminator for the nested rule or trigger, if any. Code validations use their ordinal among code validations of the owner; reordering those blocks changes their ids. Repeated identical members use an occurrence suffix.</param>
/// <param name="Language">The inline language, inferred command-handler file language, or null when unknown.</param>
/// <param name="File">The authored file path, or null for inline code.</param>
/// <param name="ContentHash">SHA-256 of inline or host-supplied file content, or empty when unresolved.</param>
/// <param name="Source">The attachment location mapped to the owner's semantic identity.</param>
public sealed record SemanticImplementationRequirement(
    SemanticImplementationRole Role,
    SemanticAddress Owner,
    string? Member,
    string? Language,
    string? File,
    string ContentHash,
    SemanticSourceMapEntry Source)
{
    /// <summary>Stable identity derived from the owner's semantic identity, role and member, never the file path.</summary>
    public string RequirementId { get; init; } = string.Empty;

    /// <summary>The version of the role's context contract.</summary>
    public uint ContextVersion { get; init; } = 1;

    /// <summary>The version of the role's result contract: 1, except 2 for an observable collection QueryPerformer (decision 0120).</summary>
    public uint ResultVersion { get; init; } = 1;

    /// <summary>The capability the target provider must admit; Screenplay does not enforce provider allowlists.</summary>
    public string RequiredCapability { get; init; } = string.Empty;

    /// <summary>Whether the attachment's content was available for hashing.</summary>
    public SemanticAttachmentResolution AttachmentResolution { get; init; } = SemanticAttachmentResolution.Resolved;

    /// <summary>The exact body range in the Screenplay document for inline code, or in the attached file when resolved; null for an unresolved file.</summary>
    public SemanticImplementationBodySpan? BodySpan { get; init; }

    /// <summary>Original line and dedented starting column for each inline body line; empty for file attachments.</summary>
    public ImmutableArray<CodeBlockSourceLine> BodyLines { get; init; } = [];

    /// <summary>
    /// Gets ordered, decoded implementation hints; never part of requirement identity.
    /// </summary>
    public ImmutableArray<string> Hints { get; init; } = [];

    /// <summary>
    /// Gets whether the owner's identity was provisionally bootstrapped from legacy source.
    /// </summary>
    public bool IsProvisional { get; init; }

    /// <summary>
    /// Gets whether several command handlers share this identity; false after successful binding.
    /// </summary>
    public bool IsAmbiguous { get; init; }

    /// <summary>
    /// Gets the shape of the query a <see cref="SemanticImplementationRole.QueryPerformer"/> answers; null for every other role.
    /// </summary>
    /// <remarks>Not part of requirement identity or of the attachment manifest revision.</remarks>
    public SemanticPerformedQueryShape? QueryShape { get; init; }

    /// <inheritdoc />
    public bool Equals(SemanticImplementationRequirement? other) => other is not null &&
        Role == other.Role && EqualityComparer<SemanticAddress>.Default.Equals(Owner, other.Owner) &&
        Member == other.Member && Language == other.Language && File == other.File &&
        ContentHash == other.ContentHash && EqualityComparer<SemanticSourceMapEntry>.Default.Equals(Source, other.Source) &&
        RequirementId == other.RequirementId && ContextVersion == other.ContextVersion && ResultVersion == other.ResultVersion &&
        RequiredCapability == other.RequiredCapability && AttachmentResolution == other.AttachmentResolution &&
        BodySpan == other.BodySpan && BodyLines.SequenceEqual(other.BodyLines) &&
        Hints.SequenceEqual(other.Hints) && IsProvisional == other.IsProvisional && IsAmbiguous == other.IsAmbiguous &&
        EqualityComparer<SemanticPerformedQueryShape?>.Default.Equals(QueryShape, other.QueryShape);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = default(HashCode);
        hash.Add(typeof(SemanticImplementationRequirement));
        hash.Add(Role);
        hash.Add(Owner);
        hash.Add(Member);
        hash.Add(Language);
        hash.Add(File);
        hash.Add(ContentHash);
        hash.Add(Source);
        hash.Add(RequirementId);
        hash.Add(ContextVersion);
        hash.Add(ResultVersion);
        hash.Add(RequiredCapability);
        hash.Add(AttachmentResolution);
        hash.Add(BodySpan);
        hash.Add(IsProvisional);
        hash.Add(IsAmbiguous);
        hash.Add(QueryShape);
        foreach (var hint in Hints) hash.Add(hint);
        foreach (var line in BodyLines)
        {
            hash.Add(line);
        }

        return hash.ToHashCode();
    }
}
