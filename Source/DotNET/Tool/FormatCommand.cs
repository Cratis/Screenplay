// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using Cratis.Screenplay.Contracts;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Files;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Tool;

static class FormatCommand
{
    internal static int Run(string[] args, TextWriter output, TextWriter error, Func<string, ApplicationSyntax, string>? layout = null)
    {
        var arguments = CommandArguments.Parse(args, CliCommandCatalog.FormatSource);
        if (arguments?.Positional.Any(string.IsNullOrEmpty) is not false)
        {
            error.WriteLine($"Usage: {CliCommandCatalog.FormatSource.Usage}");
            return 2;
        }

        var formatter = new Formatter(arguments.Flag(CliCommandCatalog.CheckFormatting), output, error, layout ?? ScreenplaySourceLayout.Format);
        return formatter.Run(arguments.Positional.Count == 0 ? ["."] : arguments.Positional);
    }

    static string DisplayPath(string path) => Path.GetRelativePath(Directory.GetCurrentDirectory(), path);

    static string ApplicationFolder(string path)
    {
        var directory = new FileInfo(path).Directory!;
        for (var candidate = directory; candidate is not null; candidate = candidate.Parent)
        {
            if (File.Exists(Path.Combine(candidate.FullName, "application.play"))) return candidate.FullName;
        }

        return directory.FullName;
    }

    sealed class Formatter(bool check, TextWriter output, TextWriter error, Func<string, ApplicationSyntax, string> layout)
    {
        readonly ScreenplayCompiler _compiler = new();
        readonly HashSet<string> _seen = new(StringComparer.Ordinal);
        bool _failed;
        bool _changed;
        bool _emptyFolder;

        internal int Run(IEnumerable<string> targets)
        {
            // Process parent folders first, so overlapping targets use the enclosing placement context.
            foreach (var target in targets.Select(Path.GetFullPath).Order(StringComparer.Ordinal))
            {
                try
                {
                    FormatTarget(target);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    Refuse(target, exception.Message);
                }
            }

            if (_emptyFolder) return 2;
            return _failed || (check && _changed) ? 1 : 0;
        }

        static bool IsRequested(string path, string? only) => only is null || only == path;

        void FormatTarget(string target)
        {
            if (Directory.Exists(target))
            {
                FormatDirectory(target);
            }
            else if (File.Exists(target) && Path.GetExtension(target).Equals(".play", StringComparison.OrdinalIgnoreCase))
            {
                if (_seen.Contains(target)) return;
                var root = ApplicationFolder(target);
                FormatFolder(root, new PlayFiles().FindIn(root), target);
            }
            else
            {
                Refuse(target, "Expected a .play file or an existing folder.");
            }
        }

        void FormatDirectory(string root)
        {
            var files = new PlayFiles().FindIn(root).ToArray();
            if (files.Length == 0)
            {
                _emptyFolder = true;
                error.WriteLine($"No .play files found beneath '{DisplayPath(root)}'.");
                return;
            }

            FormatFolder(root, files, null);
        }

        void FormatFolder(string root, IEnumerable<PlayFile> files, string? only)
        {
            var snapshots = ReadFiles(files, only);
            var source = new InMemoryPlayDocumentSource(snapshots.ToDictionary(pair => pair.Key, pair => pair.Value.Text, StringComparer.Ordinal));
            var (documents, _) = PlayImports.Resolve(snapshots.Keys, source);
            foreach (var document in documents)
            {
                var path = Path.Combine(root, document.Path);
                if (IsRequested(path, only) && _seen.Add(path))
                {
                    FormatFile(path, document, snapshots[document.Path]);
                }
            }

            // A named file the scan never reached (for example a different letter case on a case-insensitive disk)
            // must not pass --check silently.
            if (only is not null && !_seen.Contains(only))
            {
                _seen.Add(only);
                Refuse(only, "The folder scan did not find the file under that exact name; check its letter case and whether its folder is ignored.");
            }
        }

        Dictionary<string, Snapshot> ReadFiles(IEnumerable<PlayFile> files, string? only)
        {
            var snapshots = new Dictionary<string, Snapshot>(StringComparer.Ordinal);
            foreach (var file in files)
            {
                try
                {
                    snapshots.Add(file.RelativePath, Snapshot.Read(file.Path));
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    if (IsRequested(file.Path, only) && _seen.Add(file.Path)) Refuse(file.Path, exception.Message);
                }
            }

            return snapshots;
        }

        void FormatFile(string path, PlacedPlayDocument document, Snapshot snapshot)
        {
            if (!document.IsPlacementResolved)
            {
                Refuse(path, "The file's import placement could not be resolved.");
                return;
            }

            try
            {
                var formatted = ValidateFormatting(path, document);
                if (formatted is null || formatted == snapshot.Text) return;
                if (!check)
                {
                    // Replacing a link would turn it into a regular file and leave its target unformatted.
                    if (new FileInfo(path).LinkTarget is not null)
                    {
                        Refuse(path, "The file is a symbolic link; format its target instead.");
                        return;
                    }

                    ArtifactFile.Replace(path, snapshot.Encode(formatted), snapshot.Revision, "format command");
                }

                _changed = true;
                output.WriteLine(DisplayPath(path));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidSyntaxJson)
            {
                Refuse(path, exception.Message);
            }
        }

        string? ValidateFormatting(string path, PlacedPlayDocument document)
        {
            var parsed = _compiler.Parse(document.Source, path, document.Placement);
            if (!parsed.Success)
            {
                foreach (var diagnostic in parsed.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
                {
                    Refuse(path, $"{diagnostic.Location.Line}:{diagnostic.Location.Column} {diagnostic.Code}: {diagnostic.Message}");
                }

                return null;
            }

            var formatted = layout(document.Source, parsed.Value!);
            if (!ScreenplaySourceLexemes.SameTokens(document.Source, formatted))
            {
                Refuse(path, "Formatting changed the source tokens or comments.");
                return null;
            }

            var reparsed = _compiler.Parse(formatted, path, document.Placement);
            if (!reparsed.Success || !SyntaxJson.StructurallyEqual(parsed.Value!, reparsed.Value!))
            {
                Refuse(path, "The formatted source does not parse to the original syntax.");
                return null;
            }

            if (layout(formatted, reparsed.Value!) != formatted)
            {
                Refuse(path, "Formatting did not produce identical source a second time.");
                return null;
            }

            return formatted;
        }

        void Refuse(string path, string reason)
        {
            _failed = true;
            error.WriteLine($"{DisplayPath(path)}: refused: {reason}");
        }
    }

    sealed record Snapshot(string Text, Encoding Encoding, byte[] Revision)
    {
        internal static Snapshot Read(string path)
        {
            var bytes = File.ReadAllBytes(path);
            using var stream = new MemoryStream(bytes);
            using var reader = new StreamReader(stream, new UTF8Encoding(false));
            var text = reader.ReadToEnd();
            var snapshot = new Snapshot(text, reader.CurrentEncoding, SHA256.HashData(bytes));
            if (!bytes.AsSpan().SequenceEqual(snapshot.Encode(text)))
            {
                throw new IOException("The source encoding could not be preserved.");
            }

            return snapshot;
        }

        internal byte[] Encode(string text) => [.. Encoding.GetPreamble(), .. Encoding.GetBytes(text)];
    }
}
