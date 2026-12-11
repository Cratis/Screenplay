// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static class ClockMappingValidator
{
    internal const string ValueOffsetMessage = "Clock value offsets are not admitted in event mappings.";
    internal const string InvalidDateOfMessage = "A clock mapping accepts 'today', 'now', an offset of them, or 'date of' a 'now' operand.";

    internal static void Validate(ApplicationSyntax application, List<SliceSyntax> slices, AuthoringProductionResolver productions, ParserContext context)
    {
        var concepts = application.Concepts.ToLookup(concept => concept.Name, StringComparer.Ordinal);
        var authored = from slice in slices
                       from command in slice.Commands
                       from production in command.Produces
                       let clocks = ClockMappings(command, production).ToArray()
                       where clocks.Length > 0
                       let target = production.InlineEvent ?? productions.Resolve(production.Event, slice).Declaration?.Node as EventSyntax
                       where target is not null
                       from clock in clocks
                       select (Target: target, clock.Mapping, clock.Source);
        foreach (var (target, mapping, clock) in authored)
        {
            if (ValidateMapping(target, mapping, clock, concepts) is { } diagnostic) context.Add(diagnostic);
        }
    }

    internal static Diagnostic TypeMismatch(PropertyMappingSyntax mapping, ClockMappingSource clock)
    {
        var expected = clock.ExpectedType;
        var operand = clock.DateOf ? "date of now" : clock.Offset.Clock;
        return Diagnostic.Error(
            DiagnosticCodes.ClockMappingTypeMismatch,
            $"Clock source '{operand}' requires a scalar '{expected}' target for mapping '{mapping.Property}'",
            mapping.Location,
            DiagnosticArguments.Empty.With("property", DiagnosticArgument.Text(mapping.Property))
                .With("clock", DiagnosticArgument.Text(operand)).With("expected", DiagnosticArgument.Text(expected)));
    }

    static Diagnostic? ValidateMapping(EventSyntax target, PropertyMappingSyntax mapping, ClockMappingSource? clock, ILookup<string, ConceptSyntax> concepts)
    {
        if (clock?.Offset.AmountPath is not null) return Diagnostic.Error(DiagnosticCodes.UnsupportedSemanticSyntax, ValueOffsetMessage, mapping.Source.Location);
        if (clock is null) return Diagnostic.Error(DiagnosticCodes.UnsupportedSemanticSyntax, InvalidDateOfMessage, mapping.Source.Location);

        var type = target.Properties.FirstOrDefault(property => property.Name == mapping.Property)?.Type;
        return type is not null && (type.IsCollection || Primitive(type.Name, concepts) != clock.ExpectedType)
            ? TypeMismatch(mapping, clock)
            : null;
    }

    static IEnumerable<(PropertyMappingSyntax Mapping, ClockMappingSource? Source)> ClockMappings(CommandSyntax command, ProducesSyntax production)
    {
        foreach (var mapping in production.Mappings)
        {
            var source = ClockMappingSource.Read(mapping.Source, name => command.Properties.Any(property => property.Name == name));
            if (source is { HasSupportedUnit: true } or { Offset.AmountPath: not null } || mapping.Source is DateOfExpressionSyntax) yield return (mapping, source);
        }
    }

    static string Primitive(string type, ILookup<string, ConceptSyntax> concepts) => concepts[type].FirstOrDefault()?.Type ?? type;
}
