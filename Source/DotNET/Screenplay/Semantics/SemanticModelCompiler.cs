// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Files;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Compiles Screenplay source documents through the compatible syntax tree to ESM.
/// </summary>
/// <param name="compiler">The source syntax compiler.</param>
/// <param name="binder">The semantic model binder.</param>
public sealed class SemanticModelCompiler(IScreenplayCompiler compiler, ISemanticModelBinder binder) : ISemanticModelCompiler, IAdmissibleSemanticModelCompiler
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SemanticModelCompiler"/> class with default collaborators.
    /// </summary>
    public SemanticModelCompiler()
        : this(new ScreenplayCompiler(), new SemanticModelBinder())
    {
    }

    /// <inheritdoc/>
    public AdmissibleCompilationResult CompileAdmissible(string applicationName, SemanticDocumentSet documents) =>
        CompileAdmissible(applicationName, documents, SemanticCompilationOptions.Default);

    /// <summary>Compiles the executable subset using the requested compilation options.</summary>
    /// <param name="applicationName">The stable display name of the application.</param>
    /// <param name="documents">The source documents and authoritative identity catalog.</param>
    /// <param name="options">The options to apply to each binding attempt.</param>
    /// <returns>The compilation and its exclusions; source errors and unattributable failures remain errors.</returns>
    /// <exception cref="NotSupportedException">Recording property order requires the built-in semantic binder.</exception>
    public AdmissibleCompilationResult CompileAdmissible(string applicationName, SemanticDocumentSet documents, SemanticCompilationOptions options)
    {
        RequireSupportedOptions(options);
        return new AdmissibleCompilation(compiler, Bind, options).Compile(applicationName, documents);
    }

    /// <inheritdoc/>
    public CompilationResult<SemanticCompilation> Compile(string applicationName, SemanticDocumentSet documents) =>
        Compile(applicationName, documents, SemanticCompilationOptions.Default);

    /// <summary>Parses and binds the application using the requested compilation options.</summary>
    /// <param name="applicationName">The stable display name of the application.</param>
    /// <param name="documents">The source documents and authoritative identity catalog.</param>
    /// <param name="options">The options to apply to semantic binding.</param>
    /// <returns>The semantic compilation, or typed parser or binder diagnostics.</returns>
    /// <exception cref="NotSupportedException">Recording property order requires the built-in semantic binder.</exception>
    public CompilationResult<SemanticCompilation> Compile(string applicationName, SemanticDocumentSet documents, SemanticCompilationOptions options)
    {
        RequireSupportedOptions(options);
        var texts = documents.Documents.ToDictionary(document => document.DisplayPath, document => document.Text, StringComparer.Ordinal);
        var (_, syntax) = PlayApplicationAssembly.Compile(compiler, texts.Keys, new InMemoryPlayDocumentSource(texts));
        if (!syntax.Success)
        {
            return CompilationResult<SemanticCompilation>.Failed(syntax.Diagnostics);
        }

        var bound = Bind(applicationName, syntax.Value!, documents, AdmissibleIdentityRetentions.None, options);
        var diagnostics = syntax.Diagnostics.Concat(bound.Diagnostics).ToArray();
        return bound.Success
            ? new CompilationResult<SemanticCompilation>(bound.Value, diagnostics) { ImplementationRequirements = bound.ImplementationRequirements, TypedContextDescriptors = bound.TypedContextDescriptors }
            : CompilationResult<SemanticCompilation>.Failed(diagnostics) with
            {
                SpecificationRefusedValue = bound.SpecificationRefusedValue,
                ImplementationRequirements = bound.ImplementationRequirements,
                TypedContextDescriptors = bound.TypedContextDescriptors,
                SpecificationRefusedTypedContextDescriptors = bound.SpecificationRefusedTypedContextDescriptors
            };
    }

    void RequireSupportedOptions(SemanticCompilationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.RecordReadModelPropertyOrder && binder is not SemanticModelBinder)
        {
            throw new NotSupportedException("Recording read-model property order requires the built-in semantic binder.");
        }
    }

    CompilationResult<SemanticCompilation> Bind(
        string applicationName,
        ApplicationSyntax syntax,
        SemanticDocumentSet documents,
        AdmissibleIdentityRetentions retentions,
        SemanticCompilationOptions options) =>
        binder is SemanticModelBinder semanticBinder
            ? semanticBinder.Bind(applicationName, syntax, documents, retentions, options)
            : binder.Bind(applicationName, syntax, documents);
}
