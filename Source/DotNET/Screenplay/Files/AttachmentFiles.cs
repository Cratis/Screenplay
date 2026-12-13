// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Languages;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Files;

/// <summary>Reads referenced implementation files without following links or escaping the supplied root.</summary>
public static partial class AttachmentFiles
{
    /// <summary>Maximum bytes in one attachment, matching the MCP source-file limit.</summary>
    public static readonly int MaximumFileBytes = 2 * 1024 * 1024;

    /// <summary>Maximum bytes across attachments, matching the MCP source-set limit.</summary>
    public static readonly int MaximumBytes = 8 * 1024 * 1024;

    /// <summary>
    /// Loads implementation references from exact semantic source documents. Declaration-only file references are not read.
    /// </summary>
    /// <param name="root">The trusted physical model root.</param>
    /// <param name="documents">The source documents to inspect.</param>
    /// <returns>Contents and warnings; a refused reference is omitted from contents.</returns>
    public static AttachmentFileResult Load(string root, ImmutableArray<SemanticSourceDocument> documents) => Load(root, documents, IsRegularFile);

    /// <summary>Lists every model-selected implementation reference, including missing or refused files.</summary>
    /// <param name="documents">The exact source documents to inspect.</param>
    /// <returns>The same reference manifest used by the attachment loader, before filesystem inspection.</returns>
    public static ImmutableArray<FileReferenceSyntax> References(ImmutableArray<SemanticSourceDocument> documents) =>
        References(documents, ScreenplayLanguageRegistry.Default);

    // A null result means the platform could not establish the file type; never open the attachment in that case.
    internal static AttachmentFileResult Load(string root, ImmutableArray<SemanticSourceDocument> documents, Func<string, bool?> verifyRegularFile, Action<string>? beforeOpen = null) =>
        LoadReferences(root, References(documents), verifyRegularFile, beforeOpen);

    internal static AttachmentFileResult LoadReferences(string root, ImmutableArray<FileReferenceSyntax> references) =>
        LoadReferences(root, references, IsRegularFile);

    internal static AttachmentFileResult LoadReferences(string root, ImmutableArray<FileReferenceSyntax> references, Func<string, bool?> verifyRegularFile, Action<string>? beforeOpen = null)
    {
        var fullRoot = Path.GetFullPath(root);
        using var unixRoot = OpenUnixRoot(fullRoot);
        using var windowsRoot = OpenWindowsRoot(fullRoot, out var windowsRootPath, out var windowsRootIsLink);
        var attachmentRoot = new AttachmentRoot(fullRoot, unixRoot, new(windowsRoot, windowsRootPath, windowsRootIsLink));
        var contents = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        var reader = new AttachmentReader(attachmentRoot, verifyRegularFile, beforeOpen, contents);
        var diagnostics = ImmutableArray.CreateBuilder<Diagnostic>();
        foreach (var reference in references)
        {
            var refusal = LoadReference(attachmentRoot, reader, reference, contents);
            if (refusal is not null) diagnostics.Add(refusal.ToDiagnostic(reference));
        }

        return new() { Contents = contents.ToImmutable(), Diagnostics = diagnostics.ToImmutable() };
    }

    static Refusal? LoadReference(AttachmentRoot root, AttachmentReader reader, FileReferenceSyntax reference, ImmutableDictionary<string, string>.Builder contents)
    {
        if (!TryNormalize(reference.Path, out var key, out var reason)) return new(DiagnosticCodes.AttachmentPathRefused, $"is {reason}");
        if (contents.ContainsKey(key)) return null;

        var path = InspectPath(root, key, out var refusal);
        return path is null ? refusal : reader.Read(path, key);
    }

    sealed record Refusal(string Code, string Reason)
    {
        public static Refusal CannotInspect { get; } = Unreadable("cannot be inspected");

        public static Refusal NotRegularFile { get; } = Unreadable("is not a regular file");

        public static Refusal Unreadable(string reason) => new(DiagnosticCodes.AttachmentUnreadable, reason);

        public Diagnostic ToDiagnostic(FileReferenceSyntax reference) => Diagnostic.Warning(Code, $"File attachment '{reference.Path}' {Reason}.", reference.Location);
    }
}
