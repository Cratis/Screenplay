// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class OperationParser
{
    internal static SystemSyntax ParseSystem(ParserContext context, SourceLine header)
    {
        var match = SystemHeaderRegex().Match(header.Content);
        if (!match.Success) context.Error(DiagnosticCodes.InvalidSystemDeclaration, "Expected 'system <Name>'.", header.Location);
        var body = new SystemBody(context, match.Groups[1].Value);
        while (context.TryPeekChild(header.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            body.Read(child);
        }

        return body.Build(header.Location);
    }

    [GeneratedRegex(@"^system\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex SystemHeaderRegex();

    sealed class SystemBody(ParserContext context, string name)
    {
        readonly List<AbilitySyntax> _abilities = [];
        readonly List<SystemSettingSyntax> _settings = [];
        readonly Dictionary<string, SourceLocation> _locations = [];
        string? _description;
        SystemExtensionSyntax? _extension;
        SystemActivationSyntax? _activation;

        public void Read(SourceLine line)
        {
            switch (LineText.FirstWord(line.Content))
            {
                case "description":
                    _description = DescriptionParser.Parse(context, line, _description, $"System '{name}'", out _);
                    _locations.TryAdd("description", line.Location);
                    break;
                case "ability":
                    _abilities.Add(ParseAbility(context, line));
                    break;
                case "extension":
                    ReadExtension(line);
                    break;
                case "setting":
                    ReadSetting(line);
                    break;
                case "activation":
                    ReadActivation(line);
                    break;
                default:
                    context.Error(DiagnosticCodes.InvalidSystemDeclaration, "A system accepts a description, abilities, an extension, settings and an activation.", line.Location);
                    context.SkipBlock(line.Indent);
                    break;
            }
        }

        public SystemSyntax Build(SourceLocation location)
        {
            foreach (var duplicate in _abilities.GroupBy(ability => ability.Name, StringComparer.OrdinalIgnoreCase).SelectMany(group => group.Skip(1)))
                context.Error(DiagnosticCodes.DuplicateAbility, $"System '{name}' already declares ability '{duplicate.Name}'; ability names compare ignoring case.", duplicate.Location);

            return new(name, _description, location) { Abilities = _abilities, Extension = _extension, Settings = _settings, Activation = _activation, DirectiveLocations = _locations };
        }

        void ReadSetting(SourceLine line)
        {
            if (SystemConfigurationParser.ParseSetting(context, line) is { } setting) _settings.Add(setting);
        }

        void ReadExtension(SourceLine line)
        {
            var parsed = SystemConfigurationParser.ParseExtension(context, line);
            if (parsed is null) return;
            if (_extension is not null) context.Error(DiagnosticCodes.InvalidSystemDeclaration, $"System '{name}' names an extension more than once.", line.Location);
            else _extension = parsed;
        }

        void ReadActivation(SourceLine line)
        {
            var parsed = SystemConfigurationParser.ParseActivation(context, line);
            if (parsed is null) return;
            if (_activation is not null) context.Error(DiagnosticCodes.InvalidSystemDeclaration, $"System '{name}' states its activation more than once.", line.Location);
            else _activation = parsed;
        }
    }
}
