// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Represents a <c>readmodel</c> declaration - a shape the application reads, standing on its own.
/// </summary>
/// <param name="Name">The name of the read model.</param>
/// <param name="Properties">The <see cref="PropertySyntax">properties</see> the read model holds.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
/// <param name="Description">The optional human readable description of the read model.</param>
/// <remarks>
/// A read model declares what it <em>is</em> and never what composes it. Whatever builds it - a
/// <see cref="Projections.ProjectionSyntax">projection</see> or a <see cref="ReducerSyntax">reducer</see> -
/// names it with the <c>=&gt;</c> arrow, so the arrow always points the same way and a reader follows one
/// direction to find out where state comes from.
/// <para>
/// Exactly one thing may build a read model. Two builders would leave a reader, and a runtime, with no answer
/// to which one produced the value in front of them.
/// </para>
/// </remarks>
public record ReadModelSyntax(
    string Name,
    IEnumerable<PropertySyntax> Properties,
    SourceLocation Location,
    string? Description = null) : SyntaxNode(Location)
{
    /// <summary>
    /// Gets the <see cref="FileReferenceSyntax"/> naming the file the read model is realized by, and
    /// <c>null</c> when the document does not name one. It says where the shape lives, which is a
    /// different question from where whatever builds it lives - a reducer rule carries its own
    /// <c>file</c>.
    /// </summary>
    /// <remarks>
    /// An <c>init</c> property rather than a parameter of the primary constructor, deliberately. A trailing
    /// parameter on a positional record is source compatible and <em>binary</em> breaking: it replaces the
    /// constructor and <c>Deconstruct</c> in the compiled signature, so a package built against the previous
    /// version fails at run time with a missing method and no compiler error anywhere. Adding capability as
    /// an init property is neither, and is how this record should grow from here.
    /// </remarks>
    public FileReferenceSyntax? File { get; init; }

    /// <summary>
    /// Gets whether this read model is replayed for command decisions rather than materialized.
    /// The default is false: passivity is an explicit realization choice, never inferred.
    /// </summary>
    /// <remarks>
    /// An init property preserves the constructor and Deconstruct signatures for binary compatibility,
    /// just like File. This realization metadata is not part of the executable semantic model.
    /// </remarks>
    public bool IsPassive { get; init; }

    /// <summary>Gets the stream this model is folded from, if declared.</summary>
    public CommandStreamSyntax? Stream { get; init; }

    /// <summary>Gets ambiguous stream declarations retained for diagnostics.</summary>
    public IEnumerable<CommandStreamSyntax> StreamCandidates { get; init; } = [];

    /// <summary>
    /// Gets the name of the sink this read model is stored in, or <c>null</c> when it uses the implicit default sink for
    /// read models. Written as a bare <c>sink &lt;Name&gt;</c> body directive.
    /// </summary>
    /// <remarks>
    /// An init property for the same binary compatibility reason as <see cref="IsPassive"/>. The sink is realization
    /// metadata, not part of the executable semantic model.
    /// </remarks>
    public string? Sink { get; init; }

    /// <summary>
    /// Gets the authoring-only markdown explaining this read model.
    /// </summary>
    public string? Documentation { get; init; }
}

/// <summary>
/// Represents a <c>reducer &lt;Name&gt; =&gt; &lt;ReadModel&gt;</c> declaration - a read model built by
/// folding events into current state, for the views a declarative projection cannot express.
/// </summary>
/// <param name="Name">The name of the reducer.</param>
/// <param name="ReadModel">The read model the reducer builds.</param>
/// <param name="Rules">The <see cref="ReducerRuleSyntax">rules</see> saying how each event changes it.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
/// <param name="Description">The optional human readable description of the reducer.</param>
public record ReducerSyntax(
    string Name,
    string ReadModel,
    IEnumerable<ReducerRuleSyntax> Rules,
    SourceLocation Location,
    string? Description = null) : SyntaxNode(Location)
{
    /// <summary>
    /// Gets the event source and optional stream this reducer observes.
    /// </summary>
    public ObserverFilterSyntax? From { get; init; }
}

/// <summary>
/// Represents an <c>on &lt;EventType&gt;</c> rule within a reducer.
/// </summary>
/// <param name="Event">The event the rule folds in.</param>
/// <param name="File">The <see cref="FileReferenceSyntax"/> when the reduction lives in an external file.</param>
/// <param name="Code">The <see cref="CodeBlockSyntax"/> when the reduction is declared inline.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
/// <param name="Description">The optional human readable description of what the rule does.</param>
/// <remarks>
/// A rule with no body states that the reducer folds in the event, which is the part a reader of the document
/// needs. The reduction itself is code by definition - it is what a projection could not say - and it compiles
/// against <see cref="Contexts.ReducerContext"/>.
/// </remarks>
public record ReducerRuleSyntax(
    string Event,
    FileReferenceSyntax? File,
    CodeBlockSyntax? Code,
    SourceLocation Location,
    string? Description = null) : SyntaxNode(Location);
