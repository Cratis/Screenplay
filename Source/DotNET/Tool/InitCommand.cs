// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Contracts;

namespace Cratis.Screenplay.Tool;

static class InitCommand
{
    const string StarterSource = """
        reaction batches atomic
        command reads protected

        // Declare your first slice inside a module and feature.

        """;

    internal static int Run(string[] args, TextWriter output, TextWriter error)
    {
        var target = CommandArguments.Parse(args, CliCommandCatalog.Init)?.Positional switch
        {
            [] => ".",
            [var folder] when !string.IsNullOrWhiteSpace(folder) => folder,
            _ => null
        };
        if (target is null)
        {
            error.WriteLine($"Usage: {CliCommandCatalog.Init.Usage}");
            return 1;
        }

        try
        {
            var folder = Directory.CreateDirectory(target).FullName;
            var existing = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .FirstOrDefault(path => path.EndsWith(".play", StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                error.WriteLine($"{folder}: refused: Found existing Screenplay source '{Path.GetRelativePath(folder, existing)}'.");
                return 1;
            }

            var path = Path.Combine(folder, "application.play");

            // Do not replace a file created after the scan.
            using (var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write)))
            {
                writer.Write(StarterSource);
            }

            output.WriteLine($"Wrote {path}.");
            output.WriteLine($"Next: screenplay --warnaserror {QuoteFolder(folder)}");
            return 0;
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"{target}: refused: {exception.Message}");
            return 1;
        }
    }

    static string QuoteFolder(string folder) => OperatingSystem.IsWindows()
        ? $"\"{Path.TrimEndingDirectorySeparator(folder)}\""
        : $"'{folder.Replace("'", "'\\''", StringComparison.Ordinal)}'";
}
