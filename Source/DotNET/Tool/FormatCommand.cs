// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using Cratis.Screenplay.Contracts;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Files;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Tool;

static class FormatCommand
{
    internal static int Run(string[] args, TextWriter output, TextWriter error, Func<ApplicationSyntax, string>? print = null)
    {
        var arguments = CommandArguments.Parse(args, CliCommandCatalog.FormatSource);
        if (arguments is null || arguments.Positional.Any(string.IsNullOrEmpty))
        {
            error.WriteLine($"Usage: {CliCommandCatalog.FormatSource.Usage}");
            return 1;
        }

        var formatter = new Formatter(arguments.Flag(CliCommandCatalog.CheckFormatting), output, error, print ?? new ScreenplayPrinter().Print);
        return formatter.Run(arguments.Positional.Count == 0 ? ["."] : arguments.Positional);
    }

    sealed class Formatter(bool check, TextWriter output, TextWriter error, Func<ApplicationSyntax, string> print)
    {
        readonly ScreenplayCompiler _compiler = new();
        readonly HashSet<string> _seen = new(StringComparer.Ordinal);
        bool _failed;
        bool _changed;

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

            return _failed || (check && _changed) ? 1 : 0;
        }

        void FormatTarget(string target)
        {
            if (Directory.Exists(target))
            {
                FormatFolder(target, null);
            }
            else if (File.Exists(target) && Path.GetExtension(target).Equals(".play", StringComparison.OrdinalIgnoreCase))
            {
                FormatFolder(Path.GetDirectoryName(target)!, target);
            }
            else
            {
                Refuse(target, "Expected a .play file or an existing folder.");
            }
        }

        void FormatFolder(string root, string? only)
        {
            if (only is not null && _seen.Contains(only)) return;
            var snapshots = ReadFolder(root, only);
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
        }

        Dictionary<string, Snapshot> ReadFolder(string root, string? only)
        {
            var snapshots = new Dictionary<string, Snapshot>(StringComparer.Ordinal);
            foreach (var file in new PlayFiles().FindIn(root))
            {
                try
                {
                    snapshots.Add(file.RelativePath, Snapshot.Read(file.Path));
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    if (IsRequested(file.Path, only)) Refuse(file.Path, exception.Message);
                }
            }

            return snapshots;
        }

        static bool IsRequested(string path, string? only) => only is null || only == path;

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
                    ArtifactFile.Replace(path, snapshot.Encode(formatted), snapshot.Revision, "format command");
                }

                _changed = true;
                output.WriteLine(DisplayPath(path));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or UnsupportedSyntaxForPrinting or InvalidSyntaxJson)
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

            var canonical = print(parsed.Value!);
            var formatted = WithSourceNewlines(canonical, document.Source);
            var reparsed = _compiler.Parse(formatted, path, document.Placement);
            if (!reparsed.Success || !SyntaxJson.StructurallyEqual(parsed.Value!, reparsed.Value!))
            {
                Refuse(path, "The formatted source does not parse to the original syntax.");
                return null;
            }

            if (print(reparsed.Value!) != canonical)
            {
                Refuse(path, "The formatted source does not print identically a second time.");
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

    static string WithSourceNewlines(string formatted, string source)
    {
        var newline = source.IndexOf('\n');
        if (newline > 0 && source[newline - 1] == '\r')
        {
            formatted = formatted.Replace("\n", "\r\n", StringComparison.Ordinal);
        }

        return source.EndsWith('\n') ? formatted : formatted.TrimEnd('\r', '\n');
    }

    static string DisplayPath(string path) => Path.GetRelativePath(Directory.GetCurrentDirectory(), path);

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
