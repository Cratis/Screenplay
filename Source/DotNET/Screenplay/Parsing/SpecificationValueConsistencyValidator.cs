// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Checks enum values using each specification step's own declaration, not a global field-name map.
/// </summary>
internal static partial class SpecificationValueConsistencyValidator
{
    /// <summary>
    /// Validates enum assignments in command, event, read-model and query steps.
    /// </summary>
    /// <param name="declarations">The application declarations.</param>
    /// <param name="context">The diagnostic sink.</param>
    public static void Validate(ConsistencyDeclarations declarations, ParserContext context)
    {
        foreach (var (slice, scope) in declarations.Slices)
        {
            foreach (var specification in slice.Specifications)
            {
                ValidateSpecification(specification, scope, declarations, context);
            }
        }
    }

    internal static void ValidateValues(IEnumerable<PropertyMappingSyntax> assignments, IEnumerable<PropertySyntax>? properties, ConsistencyDeclarations declarations, ParserContext context)
    {
        var validation = new AssignmentValidation(declarations, context);
        foreach (var assignment in assignments)
        {
            var property = declarations.Property(properties, assignment.Property, out _);
            if (property is not null)
            {
                validation.Validate(assignment.Source, property.Type, assignment.Property);
            }
        }
    }

    internal static void ValidateStructuredMappings(IEnumerable<PropertyMappingSyntax> assignments, IEnumerable<PropertySyntax>? properties, ConsistencyDeclarations declarations, ParserContext context)
    {
        ValidateValues(assignments.Where(assignment => assignment.Source is ObjectExpressionSyntax or ListExpressionSyntax), properties, declarations, context);
    }

    static void ValidateSpecification(SpecificationSyntax specification, DeclarationScope scope, ConsistencyDeclarations declarations, ParserContext context)
    {
        if (specification.When is { } when)
        {
            var command = declarations.Resolve(when.CommandType, scope, item => item.Commands, node => node.Name);
            ValidateValues(when.Values, command?.Node.Properties, declarations, context);
        }

        foreach (var step in specification.Given.Concat(specification.ThenEvents))
        {
            ValidateValues(step.Values, declarations.Event(step.EventType, scope)?.Properties, declarations, context);
        }

        foreach (var step in (specification.GivenReadModels ?? []).Concat(specification.ThenReadModels ?? []))
        {
            ValidateValues(step.Properties, declarations.ViewProperties(step.Name, scope), declarations, context);
        }

        ValidateQueries(specification, scope, declarations, context);
    }

    internal static void ValidateQueries(SpecificationSyntax specification, DeclarationScope scope, ConsistencyDeclarations declarations, ParserContext context)
    {
        foreach (var step in specification.ThenQueries)
        {
            var query = declarations.Resolve(step.Query, scope, item => item.Queries, node => node.Name);
            if (query is not { } resolved)
            {
                continue;
            }

            var parameters = (resolved.Node.By is null ? Enumerable.Empty<QueryParameterSyntax>() : [resolved.Node.By]).Concat(resolved.Node.ByParts).Concat(resolved.Node.Filters);
            ValidateValues(step.Arguments, parameters.Select(parameter => new PropertySyntax(parameter.Name, parameter.Type, parameter.Location)), declarations, context);
            foreach (var result in step.Results)
            {
                ValidateValues(result.Properties, declarations.ViewProperties(resolved.Node.ReturnType.Name, resolved.Scope), declarations, context);
            }
        }
    }
}
