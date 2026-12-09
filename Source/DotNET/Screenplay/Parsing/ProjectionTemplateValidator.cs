// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Screenplay.Parsing;

static class ProjectionTemplateValidator
{
    internal static void ReportDateTime(ParserContext context, SourceLocation location) =>
        context.Error(DiagnosticCodes.ProjectionTemplatePartNotAdmitted, "Date-time values are not portable in templates; store the formatted text on the event.", location);

    internal static void Validate(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context)
    {
        var dateTimeTypes = application.Concepts.Where(concept => concept.Type == "DateTime").Select(concept => concept.Name).ToHashSet(StringComparer.Ordinal);
        dateTimeTypes.Add("DateTime");
        foreach (var (slice, scope) in declarations.Slices)
        {
            foreach (var (mappings, events) in slice.Projections.SelectMany(projection => Handlers(projection.Blocks)))
            {
                var holes = PropertyHoles(mappings).ToArray();
                if (holes.Length == 0) continue;

                var sources = events.Select(name => declarations.Event(name, scope)).OfType<EventSyntax>().ToList();
                var dateTimeHoles = holes.Where(hole => sources.Exists(source =>
                    declarations.Property(source.Properties, hole.Path, out _) is { } property && dateTimeTypes.Contains(property.Type.Name)));
                foreach (var hole in dateTimeHoles)
                {
                    ReportDateTime(context, hole.Location);
                }
            }
        }
    }

    static IEnumerable<PathExpressionSyntax> PropertyHoles(IEnumerable<MappingSyntax> mappings) =>
        mappings.Select(mapping => mapping switch
            {
                SetMappingSyntax { Source: TemplateExpressionSyntax template } => template,
                SetOnceMappingSyntax { Source: TemplateExpressionSyntax template } => template,
                _ => null
            }).OfType<TemplateExpressionSyntax>().SelectMany(template => template.Parts)
            .OfType<TemplateInterpolationSyntax>().Select(hole => hole.Expression).OfType<PathExpressionSyntax>();

    static IEnumerable<(IEnumerable<MappingSyntax> Mappings, IEnumerable<string> Events)> Handlers(IEnumerable<ProjectionBlockSyntax> blocks) =>
        blocks.SelectMany(block => block switch
        {
            FromSyntax from => [(from.Mappings, from.Events.Select(spec => spec.Event))],
            JoinSyntax join => join.Events.Select(entry => (entry.Mappings, (IEnumerable<string>)[entry.Event])),
            ChildrenSyntax children => Handlers(children.Blocks),
            NestedSyntax nested => Handlers(nested.Blocks),
            ProjectionVariantSyntax variant => Handlers(variant.Blocks),
            _ => []
        });
}
