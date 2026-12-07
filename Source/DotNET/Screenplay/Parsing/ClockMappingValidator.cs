// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static class ClockMappingValidator
{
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
            var type = target.Properties.FirstOrDefault(property => property.Name == mapping.Property)?.Type;
            if (type is null) continue;
            if (type.IsCollection || Primitive(type.Name, concepts) != clock.ExpectedType) context.Add(TypeMismatch(mapping, clock));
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

    static IEnumerable<(PropertyMappingSyntax Mapping, ClockMappingSource Source)> ClockMappings(CommandSyntax command, ProducesSyntax production)
    {
        foreach (var mapping in production.Mappings)
        {
            var source = ClockMappingSource.Read(mapping.Source, name => command.Properties.Any(property => property.Name == name));
            if (source is { HasSupportedUnit: true }) yield return (mapping, source);
        }
    }

    static string Primitive(string type, ILookup<string, ConceptSyntax> concepts) => concepts[type].FirstOrDefault()?.Type ?? type;
}
