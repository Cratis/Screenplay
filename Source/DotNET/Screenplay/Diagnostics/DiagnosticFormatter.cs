// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Screenplay.Diagnostics;

/// <summary>
/// Represents an implementation of <see cref="IDiagnosticFormatter"/> that renders diagnostics
/// with their offending source line and a caret pointing at the location.
/// </summary>
public class DiagnosticFormatter : IDiagnosticFormatter
{
    const string Reset = "\e[0m";
    const string Bold = "\e[1m";
    const string Red = "\e[31m";
    const string Yellow = "\e[33m";
    const string Cyan = "\e[36m";
    const string Gray = "\e[90m";

    /// <inheritdoc/>
    public string Format(string file, Diagnostic diagnostic, string source, bool useColors)
    {
        var severity = diagnostic.Severity switch
        {
            DiagnosticSeverity.Error => "error",
            DiagnosticSeverity.Warning => "warning",
            _ => "info"
        };

        var severityColor = diagnostic.Severity switch
        {
            DiagnosticSeverity.Error => Red,
            DiagnosticSeverity.Warning => Yellow,
            _ => Cyan
        };

        var builder = new StringBuilder();
        if (useColors)
        {
            builder.Append($"{Bold}{file}({diagnostic.Location.Line},{diagnostic.Location.Column}){Reset}: {severityColor}{severity} {diagnostic.Code}{Reset}: {diagnostic.Message}");
        }
        else
        {
            builder.Append($"{file}({diagnostic.Location.Line},{diagnostic.Location.Column}): {severity} {diagnostic.Code}: {diagnostic.Message}");
        }

        var lines = source.Split('\n');
        if (diagnostic.Location.Line >= 1 && diagnostic.Location.Line <= lines.Length)
        {
            var line = lines[diagnostic.Location.Line - 1].TrimEnd('\r');
            var lineNumber = diagnostic.Location.Line.ToString();
            var caretOffset = Math.Max(diagnostic.Location.Column - 1, 0);
            var caret = new string(' ', caretOffset) + "^";

            builder.Append('\n');
            if (useColors)
            {
                builder.Append($"{Gray}{lineNumber,5} |{Reset} {line}\n")
                    .Append($"{Gray}      |{Reset} {severityColor}{caret}{Reset}");
            }
            else
            {
                builder.Append($"{lineNumber,5} | {line}\n")
                    .Append($"      | {caret}");
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Formats the optional guidance separately from the diagnostic and its source location.
    /// </summary>
    /// <param name="diagnostic">The diagnostic to explain.</param>
    /// <returns>The guidance block, or null when no guidance is published.</returns>
    public string? FormatGuidance(Diagnostic diagnostic)
    {
        if (diagnostic.Guidance is not { } guidance) return null;

        var example = guidance.Example is { } form ? "   = example: " + form.Replace("\n", "\n              ", StringComparison.Ordinal) : null;
        var hint = guidance.Hint is { } text ? $"   = hint: {text}" : null;
        if (example is null) return hint;

        return hint is null ? example : $"{example}\n{hint}";
    }
}
