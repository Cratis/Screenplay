// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Parsing;

internal sealed class ScenarioReferenceValidator(ConsistencyDeclarations declarations, ParserContext context, bool incomplete)
{
    internal void Validate(SpecificationSyntax body, DeclarationScope scope)
    {
        if (body.When is { } when)
        {
            var command = declarations.Resolve(when.CommandType, scope, slice => slice.Commands, node => node.Name);
            ValidateReference(when.CommandType, "command", command?.Node.Properties, when.Values, when.Location);
        }

        var events = body.WhenAppended is { } append ? body.Given.Append(append) : body.Given;
        foreach (var step in events.Concat(body.ThenEvents))
        {
            ValidateReference(step.EventType, "event", declarations.Event(step.EventType, scope)?.Properties, step.Values, step.Location);
        }

        foreach (var step in (body.GivenReadModels ?? []).Concat(body.ThenReadModels ?? []))
        {
            ValidateReference(step.Name, "read model", declarations.ViewProperties(step.Name, scope), step.Properties, step.Location);
        }

        foreach (var step in body.ThenAbsentReadModels)
        {
            ValidateReference(step.Name, "read model", declarations.ViewProperties(step.Name, scope), [], step.Location);
        }

        if (body.WhenQuery is { } query)
        {
            ValidateQuery(query.Query, query.Location, scope);
        }

        foreach (var step in body.ThenQueries)
        {
            ValidateQuery(step.Query, step.Location, scope);
        }

        SpecificationValueConsistencyValidator.ValidateQueries(body, scope, declarations, context);
    }

    void ValidateQuery(string name, SourceLocation location, DeclarationScope scope)
    {
        if (!incomplete && declarations.Resolve(name, scope, slice => slice.Queries, node => node.Name) is null)
        {
            context.Error(DiagnosticCodes.InvalidSemanticBinding, $"Specification query '{name}' is unresolved.", location);
        }
    }

    void ValidateReference(string name, string kind, IEnumerable<PropertySyntax>? properties, IEnumerable<PropertyMappingSyntax> values, SourceLocation location)
    {
        if (properties is null)
        {
            if (!incomplete)
            {
                context.Error(DiagnosticCodes.InvalidSemanticBinding, $"Specification {kind} '{name}' is unresolved.", location);
            }

            return;
        }

        foreach (var value in values)
        {
            if (declarations.Property(properties, value.Property, out var missing) is null && missing)
            {
                context.Error(DiagnosticCodes.InvalidSemanticBinding, $"The {kind} property '{value.Property}' is unresolved.", value.Location);
            }
        }

        SpecificationValueConsistencyValidator.ValidateValues(values, properties, declarations, context);
    }
}
