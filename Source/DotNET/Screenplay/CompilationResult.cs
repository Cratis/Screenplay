// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;

namespace Cratis.Screenplay;

/// <summary>
/// Represents the outcome of a compilation.
/// </summary>
/// <typeparam name="TResult">The type of value the compilation produces.</typeparam>
/// <param name="Value">The compiled value, or <see langword="default"/> when compilation failed.</param>
/// <param name="Diagnostics">The <see cref="Diagnostic">diagnostics</see> produced during compilation.</param>
public record CompilationResult<TResult>(TResult? Value, IEnumerable<Diagnostic> Diagnostics)
{
    /// <summary>
    /// Gets an opt-in executable value with broken specifications excluded, only when all errors belong to those specifications.
    /// This does not change <see cref="Success"/>, <see cref="Value"/>, or the error diagnostics.
    /// </summary>
    public TResult? SpecificationRefusedValue { get; init; }

    /// <summary>
    /// Gets the code attachments blocking executable admission, even when <see cref="Value"/> is absent.
    /// </summary>
    public ImmutableArray<SemanticImplementationRequirement> ImplementationRequirements { get; init; } = [];

    /// <summary>Ordered typed context sidecars; they are not canonical executable-model bytes.</summary>
    public ImmutableArray<SemanticTypedContextDescriptor> TypedContextDescriptors { get; init; } = [];

    /// <summary>
    /// Gets trusted typed contexts for <see cref="SpecificationRefusedValue"/>, or an empty array when no opt-in value is available.
    /// Failed compilations retain their original failure contexts in <see cref="TypedContextDescriptors"/>.
    /// </summary>
    public ImmutableArray<SemanticTypedContextDescriptor> SpecificationRefusedTypedContextDescriptors { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether the compilation succeeded without errors.
    /// </summary>
    public bool Success => Value is not null && !Diagnostics.Any(_ => _.Severity == DiagnosticSeverity.Error);

    /// <summary>Finds all contexts for one implementation requirement (possibly several policy use sites), including contexts that are not wrapper-ready.</summary>
    /// <param name="requirementId"></param>
    public ImmutableArray<SemanticTypedContextDescriptor> ContextsFor(string requirementId) =>
        [.. TypedContextDescriptors.Where(value => value.RequirementId == requirementId)];

    /// <summary>
    /// Creates a failed <see cref="CompilationResult{TResult}"/> from a set of diagnostics.
    /// </summary>
    /// <param name="diagnostics">The <see cref="Diagnostic">diagnostics</see> explaining the failure.</param>
    /// <returns>A failed <see cref="CompilationResult{TResult}"/>.</returns>
    public static CompilationResult<TResult> Failed(IEnumerable<Diagnostic> diagnostics) => new(default, diagnostics);
}
