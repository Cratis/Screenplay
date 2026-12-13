// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

internal static partial class ToolbarButtonParser
{
    [GeneratedRegex("\\s*(title|slice|emphasis|icon|runs|for|opens)\\s+(?:\"(" + StringLiteral.BodyPattern + ")\"|(\\$strings\\.\\w+(?:\\.\\w+)*)|([A-Za-z_][\\w.-]*))(?<end>\\s|$)", RegexOptions.NonBacktracking)]
    private static partial Regex PartRegex();

    [GeneratedRegex(@"^[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*$", RegexOptions.NonBacktracking)]
    private static partial Regex SliceRegex();

    [GeneratedRegex(@"\s*opens\s+in\s+slot\s+([A-Za-z_][\w-]*)(?<end>\s|$)", RegexOptions.NonBacktracking)]
    private static partial Regex OpensSlotRegex();

    private sealed partial class Button
    {
        string? _title;
        string? _slice;
        string? _icon;
        string? _runs;
        ToolbarEmphasis? _emphasis;
        ScreenActionSubjectKind? _subject;
        HookOpening? _opens;
        string? _opensSlot;
        bool _validHeader = true;

        internal void ReadHeader(string rest)
        {
            var position = 0;
            while (position < rest.Length)
            {
                if (TryReadSlotOpening(rest, ref position)) continue;

                var part = PartRegex().Match(rest, position);
                if (!AtPosition(part, position))
                {
                    Error($"Invalid toolbar button '{line.Content}' - unexpected '{rest[position..].Trim()}'; expected {Expected}");
                    return;
                }

                position = part.Groups["end"].Index;
                ReadPart(HeaderPart.From(part));
            }

            if (_validHeader && _title is null)
            {
                Error($"Toolbar button '{id}' has no title - expected 'button {id} title \"<text>\"'");
            }
        }

        static bool AtPosition(Match match, int position) => match.Success && match.Index == position;

        bool TryReadSlotOpening(string rest, ref int position)
        {
            var slot = OpensSlotRegex().Match(rest, position);
            if (!AtPosition(slot, position)) return false;

            position = slot.Groups["end"].Index;
            if (IsRepeated("opens", _opens)) return true;

            _opens = HookOpening.Slot;
            _opensSlot = slot.Groups[1].Value;
            return true;
        }

        void ReadPart(HeaderPart part)
        {
            switch (part.Key)
            {
                case "title":
                    ReadPart(part, ref _title, part.Text, "expected a quoted string or a $strings.<key> token");
                    break;
                case "slice":
                    ReadPart(part, ref _slice, part.Slice, "expected <Module>.<Feature>.<Slice>");
                    break;
                case "emphasis":
                    ReadPart(part, ref _emphasis, part.Emphasis, "expected primary, secondary or quiet");
                    break;
                case "runs":
                    ReadPart(part, ref _runs, part.BuiltIn, "a button runs one of the built-ins 'close', 'submit' or 'refresh'");
                    break;
                case "for":
                    ReadPart(part, ref _subject, part.Subject, "a button acts 'for item' or 'for screen'");
                    break;
                case "opens":
                    ReadPart(part, ref _opens, part.Opening, "a button opens dialog, drawer or in slot <name>");
                    break;
                default:
                    ReadIcon(part);
                    break;
            }
        }

        void ReadIcon(HeaderPart part)
        {
            if (!IsRepeated(part.Key, _icon)) _icon = part.Value;
        }

        void ReadPart<T>(HeaderPart part, ref T field, T value, string expected)
        {
            if (IsRepeated(part.Key, field)) return;

            if (value is null)
            {
                Error($"Invalid {part.InvalidSubject} on toolbar button '{id}' - {expected}");
                _validHeader = false;
                return;
            }

            field = value;
        }

        bool IsRepeated<T>(string key, T value)
        {
            if (value is null) return false;

            Error($"Toolbar button '{id}' states '{key}' more than once");
            return true;
        }

        void Error(string message) => context.Error(DiagnosticCodes.InvalidToolbarButton, message, line.Location);
    }
}
