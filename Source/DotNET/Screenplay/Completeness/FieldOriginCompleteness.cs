// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Screenplay.Completeness;

static class FieldOriginCompleteness
{
    internal static IEnumerable<Diagnostic> Check(ConsistencyDeclarations declarations)
    {
        foreach (var model in declarations.Slices.SelectMany(entry => entry.Slice.ReadModels ?? []).Where(model => !ViewBuilders.Opaque(model, declarations)))
        {
            var builders = ViewBuilders.Projections(model, declarations).ToArray();
            if (builders.Length == 0)
            {
                yield return Diagnostic.Warning(
                    DiagnosticCodes.ReadModelFieldWithoutOrigin,
                    $"Read model '{model.Name}' has no projection, reducer or performer that builds or serves it",
                    model.Location);
                continue;
            }

            foreach (var missing in builders.Where(builder => builder.Projection.File is null).SelectMany(builder => MissingFields(model, builder, declarations)))
            {
                yield return Diagnostic.Warning(
                    DiagnosticCodes.ReadModelFieldWithoutOrigin,
                    $"Read model '{model.Name}' field '{missing.Name}' has no declared projection origin",
                    missing.Location);
            }
        }
    }

    static IEnumerable<PropertySyntax> MissingFields(
        ReadModelSyntax model,
        (ProjectionSyntax Projection, IReadOnlyList<ProjectionBlockSyntax> Blocks, DeclarationScope Scope) builder,
        ConsistencyDeclarations declarations)
    {
        var (projection, blocks, scope) = builder;
        var properties = model.Properties.ToArray();
        var covered = ProjectionFieldCoverage.Covered(blocks, properties, ProjectionFieldCoverage.Enabled(projection.AutoMap, true), [], scope, declarations, false);
        if (covered is null) return [];

        var owner = declarations.Slices.Single(entry => (entry.Slice.ReadModels ?? []).Any(candidate => ReferenceEquals(candidate, model)));
        var identities = owner.Slice.Queries.Where(query => query.ReturnType.Name.Split('.')[^1] == model.Name && query.By is not null)
            .Select(query => query.By!.Name).Distinct(StringComparer.Ordinal).ToArray();
        var declared = properties.Where(property => property.IsKey).Select(property => property.Name).ToArray();
        covered.UnionWith(declared.Length == 0 && identities is [_] ? identities : declared);

        // Composite keys declare target parts, unlike a scalar key expression which names its source.
        covered.UnionWith(blocks.OfType<FromSyntax>().Select(from => from.Key).OfType<CompositeKeySyntax>()
            .SelectMany(key => key.Parts).Select(part => ProjectionFieldCoverage.Root(part.Property)));
        return properties.Where(property => !covered.Contains(property.Name));
    }
}
