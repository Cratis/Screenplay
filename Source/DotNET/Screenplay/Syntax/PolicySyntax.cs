// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Defines the logical operators used to combine conditions.
/// </summary>
public enum LogicalOperator
{
    /// <summary>
    /// Both sides must hold.
    /// </summary>
    And = 0,

    /// <summary>
    /// Either side must hold.
    /// </summary>
    Or = 1
}

/// <summary>
/// Represents a <c>policy</c> declaration - a named, reusable authorization rule.
/// </summary>
/// <param name="Name">The name of the policy.</param>
/// <param name="Condition">The <see cref="PolicyConditionSyntax"/> required by the policy, when declared with <c>require</c>.</param>
/// <param name="Code">The inline <see cref="CodeBlockSyntax"/> when the policy is implemented in code.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record PolicySyntax(
    string Name,
    PolicyConditionSyntax? Condition,
    CodeBlockSyntax? Code,
    SourceLocation Location) : SyntaxNode(Location)
{
    /// <summary>
    /// The file implementing the policy instead of an inline code block, if any.
    /// </summary>
    public FileReferenceSyntax? File { get; init; }

    /// <summary>
    /// Gets the report-only description of this authorization rule.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// Gets the read models the policy decides from, declared with <c>reads &lt;Model&gt; [as alias] [by property]</c>.
    /// <c>by</c> names a property of the command or query being authorized.
    /// </summary>
    public IEnumerable<ReadsSyntax>? Reads { get; init; }

    /// <summary>
    /// Gets the typed inputs the policy declares, <see langword="null"/> when it declares none.
    /// </summary>
    public IEnumerable<PolicyInputSyntax>? Inputs { get; init; }
}

/// <summary>
/// Represents the base of every policy condition.
/// </summary>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public abstract record PolicyConditionSyntax(SourceLocation Location) : SyntaxNode(Location);

/// <summary>
/// Negates a policy condition.
/// </summary>
/// <param name="Operand">The condition to negate.</param>
/// <param name="Location">The source location.</param>
public record NotPolicyConditionSyntax(PolicyConditionSyntax Operand, SourceLocation Location) : PolicyConditionSyntax(Location);

/// <summary>
/// Represents the <c>authenticated</c> policy condition.
/// </summary>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record AuthenticatedConditionSyntax(SourceLocation Location) : PolicyConditionSyntax(Location);

/// <summary>
/// Represents the <c>anonymous</c> policy condition, which admits every caller, including one without an identity.
/// </summary>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record AnonymousConditionSyntax(SourceLocation Location) : PolicyConditionSyntax(Location);

/// <summary>
/// Represents a <c>role "&lt;name&gt;"</c> policy condition.
/// </summary>
/// <param name="Role">The name of the required role.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record RoleConditionSyntax(string Role, SourceLocation Location) : PolicyConditionSyntax(Location);

/// <summary>Requires membership of a group.</summary>
/// <param name="Group">The name of the required group.</param>
/// <param name="Location">The location of the condition.</param>
public record GroupConditionSyntax(string Group, SourceLocation Location) : PolicyConditionSyntax(Location);

/// <summary>
/// Represents a <c>claim "&lt;name&gt;" matches &lt;target&gt;</c> policy condition.
/// </summary>
/// <param name="Claim">The name of the claim.</param>
/// <param name="MatchesSubject">Whether the claim is matched against the subject.</param>
/// <param name="Matches">The <see cref="ExpressionSyntax"/> the claim is matched against when not matching the subject.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
/// <remarks>
/// The target is an expression rather than text so a literal value stays distinguishable from something
/// to resolve - a <see cref="LiteralExpressionSyntax"/> is the value itself and prints quoted, while a
/// <see cref="PathExpressionSyntax"/> or one of the <c>$</c> rooted expressions names where the value comes
/// from and prints unquoted.
/// </remarks>
public record ClaimConditionSyntax(string Claim, bool MatchesSubject, ExpressionSyntax? Matches, SourceLocation Location) : PolicyConditionSyntax(Location);

/// <summary>
/// Represents two policy conditions combined with <c>and</c> or <c>or</c>.
/// </summary>
/// <param name="Left">The left hand <see cref="PolicyConditionSyntax"/>.</param>
/// <param name="Operator">The <see cref="LogicalOperator"/> combining the conditions.</param>
/// <param name="Right">The right hand <see cref="PolicyConditionSyntax"/>.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record LogicalPolicyConditionSyntax(
    PolicyConditionSyntax Left,
    LogicalOperator Operator,
    PolicyConditionSyntax Right,
    SourceLocation Location) : PolicyConditionSyntax(Location);

/// <summary>
/// A policy condition that compares recorded state, a property of the artifact being authorized or the caller's
/// <c>$identity</c> with a value, for example <c>plan.dataQuality == true</c>.
/// </summary>
/// <param name="Comparison">The shared comparison condition the operand is written as.</param>
/// <param name="Location">The <see cref="SourceLocation"/> of the condition.</param>
public record StateConditionSyntax(ComparisonConditionSyntax Comparison, SourceLocation Location) : PolicyConditionSyntax(Location);

/// <summary>
/// A typed input a policy declares, <c>assetId AssetId [from $context.asset]</c>, which a policy read can take its key from.
/// </summary>
/// <param name="Name">The input name.</param>
/// <param name="Type">The declared type name.</param>
/// <param name="Location">The <see cref="SourceLocation"/> of the input.</param>
public record PolicyInputSyntax(string Name, string Type, SourceLocation Location) : SyntaxNode(Location)
{
    /// <summary>
    /// Gets the default source, such as <c>$context.asset</c>, used when the authorized artifact does not map the input.
    /// </summary>
    public string? From { get; init; }
}

/// <summary>
/// One <c>input = property</c> line of the mapping block under a single-policy <c>authorize</c>.
/// </summary>
/// <param name="Input">The policy input that is mapped.</param>
/// <param name="Property">The property of the authorized command or query that fills it.</param>
/// <param name="Location">The <see cref="SourceLocation"/> of the mapping.</param>
public record PolicyInputMappingSyntax(string Input, string Property, SourceLocation Location) : SyntaxNode(Location);
