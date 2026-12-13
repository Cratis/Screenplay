// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Validates generated fixtures, request boundaries and response assertions using known syntax shapes.
/// </summary>
internal static partial class SpecificationResponseValidator
{
    internal static void Validate(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context)
    {
        var index = new CommandIndex(application, declarations);
        var checks = new SpecificationChecks(index, new ResponseValueTypes(application), context);
        foreach (var (slice, scope) in declarations.Slices)
        {
            foreach (var specification in slice.Specifications)
            {
                checks.Validate(specification, scope);
            }
        }

        new InputWalker(index, context).VisitApplication(application);
    }

    static void RejectInputs(IEnumerable<(string Name, SourceLocation Location)> inputs, HashSet<string> generated, ParserContext context)
    {
        foreach (var input in inputs)
        {
            if (generated.Contains(input.Name.Split('.')[0])) context.Error(DiagnosticCodes.GeneratedPropertySuppliedAsInput, $"Generated property '{input.Name}' cannot be supplied as request or form input.", input.Location);
        }
    }

    sealed class CommandIndex
    {
        readonly ILookup<string, (CommandSyntax Node, Declaration Declaration)> _commands;
        readonly ILookup<string, ImportSyntax> _imports;
        readonly Dictionary<CommandSyntax, Dictionary<string, PropertySyntax>> _properties;
        readonly Dictionary<CommandSyntax, HashSet<string>> _generated;
        readonly Dictionary<CommandSyntax, Dictionary<string, ResponseFieldSyntax>> _responseFields;
        readonly Dictionary<(string Name, string Scope), CommandSyntax?> _resolved = [];

        internal CommandIndex(ApplicationSyntax application, ConsistencyDeclarations declarations)
        {
            _commands = declarations.Slices.SelectMany(entry => entry.Slice.Commands.Select(command => (Node: command, Declaration: new Declaration(command.Name, entry.Scope)))).ToLookup(entry => entry.Declaration.Name, StringComparer.Ordinal);
            _imports = application.Imports.ToLookup(import => import.Name, StringComparer.Ordinal);
            _properties = _commands.SelectMany(group => group).Select(entry => entry.Node).Distinct().ToDictionary(command => command, command => command.Properties.GroupBy(property => property.Name, StringComparer.Ordinal).Where(group => group.Count() == 1).ToDictionary(group => group.Key, group => group.Single(), StringComparer.Ordinal));
            _generated = _properties.Keys.ToDictionary(command => command, command => command.Properties.Where(property => property.IsGenerated).Select(property => property.Name).ToHashSet(StringComparer.Ordinal));
            _responseFields = _properties.Keys.ToDictionary(command => command, command => (command.Response is RecordCommandResponseSyntax response ? response.Fields : []).GroupBy(field => field.Name, StringComparer.Ordinal).Where(group => group.Count() == 1).ToDictionary(group => group.Key, group => group.Single(), StringComparer.Ordinal));
        }

        internal Dictionary<string, PropertySyntax> Properties(CommandSyntax command) => _properties[command];
        internal HashSet<string> Generated(CommandSyntax command) => _generated[command];
        internal Dictionary<string, ResponseFieldSyntax> ResponseFields(CommandSyntax command) => _responseFields[command];

        internal CommandSyntax? Resolve(string name, DeclarationScope scope)
        {
            var key = (name, string.Join('.', scope.Segments));
            if (_resolved.TryGetValue(key, out var cached)) return cached;
            (CommandSyntax Node, Declaration Declaration)[] entries = [.. _commands[name.Split('.')[^1]]];
            var resolution = ReferenceResolver.Resolve(name, scope, [.. entries.Select(entry => entry.Declaration)]);
            ImportSyntax[] imports = [.. _imports[name]];
            if (resolution.IsUnresolved && imports is [var imported])
            {
                entries = [.. _commands[imported.QualifiedName.Split('.')[^1]]];
                resolution = ReferenceResolver.Resolve(imported.QualifiedName, scope, [.. entries.Select(entry => entry.Declaration)]);
            }

            var command = resolution.Resolved is { } resolved ? entries.First(entry => entry.Declaration == resolved).Node : null;
            _resolved[key] = command;

            return command;
        }
    }

    sealed class SpecificationChecks(CommandIndex index, ResponseValueTypes values, ParserContext context)
    {
        internal void Validate(SpecificationSyntax specification, DeclarationScope scope)
        {
            var action = specification.When;
            var command = action is null ? null : index.Resolve(action.CommandType, scope);
            if (action is not null && command is not null)
            {
                ValidateFixtures(action, command);
            }

            if (specification.ThenReturns is not { } expectation) return;
            if (CannotExpectReturn(specification))
            {
                context.Error(DiagnosticCodes.InvalidReturnExpectation, "A return expectation requires a command action and cannot accompany an error or denial.", expectation.Location);
            }

            // Unknown/imported shapes are handled by existing reference checks.
            if (command is not null) ValidateReturn(expectation, command);
        }

        static bool CannotExpectReturn(SpecificationSyntax specification) =>
            specification.When is null || specification.ThenErrors.Any() || specification.ThenDenied is not null;

        static PropertySyntax? ScalarResponseSource(CommandSyntax command, Dictionary<string, PropertySyntax> properties) =>
            command.Response is ScalarCommandResponseSyntax response ? properties.GetValueOrDefault(response.Source.Property) : null;

        void ValidateFixtures(SpecificationCommandSyntax action, CommandSyntax command)
        {
            RejectInputs(action.Values.Select(value => (value.Property, value.Location)), index.Generated(command), context);
            var properties = index.Properties(command);
            ValidateIdentifierFixture(action, properties);
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var fixture in action.GeneratedValues)
            {
                if (!names.Add(fixture.Property) || !IsCompatibleFixture(fixture, properties))
                {
                    context.Error(DiagnosticCodes.InvalidGeneratedFixture, "A generated fixture must uniquely supply a compatible value for a nonidentifier generated command property.", fixture.Location);
                }
            }
        }

        void ValidateIdentifierFixture(SpecificationCommandSyntax action, Dictionary<string, PropertySyntax> properties)
        {
            var identifiers = properties.Values.Where(property => property.IsIdentifier).ToArray();
            if (action.For is not { } identifierValue || identifiers is not [{ IsGenerated: true } identifier]) return;
            if (!values.CompatibleGeneratedIdentifier(identifierValue, identifier.Type))
            {
                context.Error(DiagnosticCodes.InvalidGeneratedFixture, "A generated identifier fixture must supply one compatible concrete UUID value through 'for'.", identifierValue.Location);
            }
        }

        bool IsCompatibleFixture(PropertyMappingSyntax fixture, Dictionary<string, PropertySyntax> properties) =>
            properties.TryGetValue(fixture.Property, out var property) && property is { IsGenerated: true, IsIdentifier: false } && values.Compatible(fixture.Source, property.Type);

        void ValidateReturn(SpecificationReturnSyntax expectation, CommandSyntax command)
        {
            var properties = index.Properties(command);
            if (expectation is ScalarSpecificationReturnSyntax scalar && ScalarResponseSource(command, properties) is { } source)
            {
                ValidateScalarReturn(scalar, source);
            }
            else if (expectation is RecordSpecificationReturnSyntax record && command.Response is RecordCommandResponseSyntax)
            {
                ValidateRecordReturn(record, index.ResponseFields(command), properties);
            }
            else
            {
                context.Error(DiagnosticCodes.InvalidReturnExpectation, "The return expectation must match the command's scalar or record response shape.", expectation.Location);
            }
        }

        void ValidateScalarReturn(ScalarSpecificationReturnSyntax scalar, PropertySyntax source)
        {
            if (!values.Compatible(scalar.Value, source.Type))
            {
                context.Error(DiagnosticCodes.InvalidReturnExpectation, "The expected return value must match the response source's type.", scalar.Location);
            }
        }

        void ValidateRecordReturn(RecordSpecificationReturnSyntax record, Dictionary<string, ResponseFieldSyntax> fields, Dictionary<string, PropertySyntax> properties)
        {
            var asserted = new HashSet<string>(StringComparer.Ordinal);
            var assertions = record.Fields.ToArray();
            if (assertions.Length == 0)
            {
                context.Error(DiagnosticCodes.InvalidReturnExpectation, "A record return expectation requires at least one field.", record.Location);
            }

            foreach (var field in assertions)
            {
                if (!asserted.Add(field.Property) || !IsCompatibleReturnField(field, fields, properties))
                {
                    context.Error(DiagnosticCodes.InvalidReturnExpectation, "A return assertion must uniquely name a response field and supply a compatible concrete value.", field.Location);
                }
            }
        }

        bool IsCompatibleReturnField(PropertyMappingSyntax field, Dictionary<string, ResponseFieldSyntax> fields, Dictionary<string, PropertySyntax> properties) =>
            fields.TryGetValue(field.Property, out var declared) && properties.TryGetValue(declared.Source.Property, out var property) && values.Compatible(field.Source, property.Type);
    }
}
