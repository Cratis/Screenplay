// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

internal static partial class ToolbarButtonParser
{
    static readonly HashSet<string> _builtIns = new(StringComparer.Ordinal) { "close", "submit", "refresh" };

    static ScreenActionSubjectKind? ParseSubject(string value) => value switch
    {
        "item" => ScreenActionSubjectKind.Item,
        "screen" => ScreenActionSubjectKind.Screen,
        _ => null
    };

    static HookOpening? ParseOpening(string value) => value switch
    {
        "dialog" => HookOpening.Dialog,
        "drawer" => HookOpening.Drawer,
        _ => null
    };

    static ToolbarEmphasis? ParseEmphasis(string value) => value switch
    {
        "primary" => ToolbarEmphasis.Primary,
        "secondary" => ToolbarEmphasis.Secondary,
        "quiet" => ToolbarEmphasis.Quiet,
        _ => null
    };

    readonly record struct HeaderPart(string Key, string Value, bool IsBare)
    {
        public string? Text => IsBare ? null : Value;

        public string? Slice => IsBare && SliceRegex().IsMatch(Value) ? Value : null;

        public ToolbarEmphasis? Emphasis => IsBare ? ParseEmphasis(Value) : null;

        public string? BuiltIn => IsBare && _builtIns.Contains(Value) ? Value : null;

        public ScreenActionSubjectKind? Subject => IsBare ? ParseSubject(Value) : null;

        public HookOpening? Opening => IsBare ? ParseOpening(Value) : null;

        public string InvalidSubject => string.Equals(Key, "for", StringComparison.Ordinal) || string.Equals(Key, "opens", StringComparison.Ordinal)
            ? $"'{Key} {Value}'"
            : $"{Key} '{Value}'";

        public static HeaderPart From(Match match) => new(match.Groups[1].Value, ReadValue(match), match.Groups[4].Success);

        static string ReadValue(Match match)
        {
            if (match.Groups[2].Success)
            {
                return StringLiteral.Unescape(match.Groups[2].Value);
            }

            return match.Groups[3].Success ? match.Groups[3].Value : match.Groups[4].Value;
        }
    }
}
