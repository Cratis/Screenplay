// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        // An authored literal bound for a Time target takes the canonical spelling before it binds. One that is not a
        // time of day is left as written, for the target's own type check to refuse.
        ExpressionSyntax CanonicalTimeSource(ExpressionSyntax source, SemanticTypeReference target) =>
            source is LiteralExpressionSyntax literal && BindSpecificationTime(literal, target) is SemanticTextValue time
                ? literal with { Value = time.Value }
                : source;

        // Nothing type-checks a graph mapping or condition literal afterwards, so what is not a time of day is refused here.
        ExpressionSyntax CheckedTimeSource(ExpressionSyntax source, SemanticTypeReference target)
        {
            if (source is not LiteralExpressionSyntax { Value: not null } literal || !IsTimeTarget(target)) return source;
            return BindDateLiteral(literal, SemanticPrimitiveType.Time) is SemanticTextValue time
                ? literal with { Value = time.Value }
                : source;
        }

        MappingSyntax CheckedTimeMapping(MappingSyntax mapping, SemanticTypeReference target) => mapping switch
        {
            SetMappingSyntax set => set with { Source = CheckedTimeSource(set.Source, target) },
            SetOnceMappingSyntax once => once with { Source = CheckedTimeSource(once.Source, target) },
            _ => mapping
        };

        bool IsTimeTarget(SemanticTypeReference target) => !target.IsCollection && target.Kind switch
        {
            SemanticTypeReferenceKind.Primitive => target.Primitive == SemanticPrimitiveType.Time,
            SemanticTypeReferenceKind.Concept => ConceptShape(target.Target).Primitive == SemanticPrimitiveType.Time,
            _ => false
        };

        ExpressionSyntax CheckedTimeCondition(GraphQuerySyntax query, SemanticGraph? graph, string alias, string property, ExpressionSyntax value)
        {
            if (graph is null) return value;
            var elements = query.Matches.SelectMany(match => match.Hops
                .SelectMany(hop => new[] { (hop.Alias, Name: hop.Type, IsNode: false), (hop.Node.Alias, Name: hop.Node.Label, IsNode: true) })
                .Prepend((match.Start.Alias, Name: match.Start.Label, IsNode: true)))
                .Where(element => element.Alias == alias);
            var declared = elements.SelectMany(element => element.IsNode
                    ? graph.Nodes.Where(node => node.Label == element.Name).SelectMany(node => node.Properties)
                    : graph.Edges.Where(edge => edge.Type == element.Name).SelectMany(edge => edge.Properties))
                .FirstOrDefault(candidate => candidate.Name == property);
            return declared is null ? value : CheckedTimeSource(value, declared.Type);
        }
    }
}
