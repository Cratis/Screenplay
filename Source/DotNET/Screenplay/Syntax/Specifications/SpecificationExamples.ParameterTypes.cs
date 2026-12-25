// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing;

namespace Cratis.Screenplay.Syntax.Specifications;

public static partial class SpecificationExamples
{
    private sealed partial class Expansion
    {
        static bool IsUnderlyingType(ConceptSyntax? concept, string name) => concept is { IsEnum: false } && concept.Type == name;

        static TypeRefSyntax? RecordReturnParameterTarget(RecordCommandResponseSyntax record, CommandSyntax command, string property) =>
            record.Fields.SingleOrDefault(field => field.Name == property) is { } field
                ? field.Type ?? command.Properties.SingleOrDefault(item => item.Name == field.Source.Property)?.Type : null;

        void ValidateParameterReferences(SpecificationSyntax specification, DeclarationScope scope, bool standalone)
        {
            var values = new ResponseValueTypes(_application);
            foreach (var parameter in specification.Parameters)
            {
                ValidateParameterType(parameter, standalone);
                ValidateParameterCases(specification, parameter, values);
            }

            foreach (var (role, node, assignments) in CaseSteps(specification))
            {
                ValidateStepParameters(specification, (node, role), assignments, (scope, standalone));
            }
        }

        void ValidateParameterType(SpecificationParameterSyntax parameter, bool standalone)
        {
            if (!standalone && !ParameterTypeIsKnown(parameter.Type.Name))
            {
                _context.Error(DiagnosticCodes.IncompatibleSpecificationParameterType, $"Parameter '{parameter.Name}' has unknown type '{parameter.Type.Name}'.", parameter.Type.Location);
            }
        }

        void ValidateStepParameters(SpecificationSyntax specification, (SyntaxNode Node, string Role) step, IEnumerable<PropertyMappingSyntax> assignments, (DeclarationScope Scope, bool Standalone) context)
        {
            foreach (var assignment in assignments.Where(value => value.Source is CaseValueExpressionSyntax))
            {
                var reference = (CaseValueExpressionSyntax)assignment.Source;
                var parameter = specification.Parameters.FirstOrDefault(parameter => parameter.Name == reference.Parameter);
                var target = ParameterTarget(specification, step, assignment, context.Scope);
                if (parameter is null || target is null) continue;
                ValidateParameterUse(parameter, assignment, target, context.Standalone);
            }
        }

        void ValidateParameterCases(SpecificationSyntax specification, SpecificationParameterSyntax parameter, ResponseValueTypes values)
        {
            foreach (var row in specification.Cases)
            {
                foreach (var assignment in row.Values.Where(value => value.Property == parameter.Name && !values.Compatible(value.Source, parameter.Type)))
                {
                    _context.Error(DiagnosticCodes.InvalidSpecificationCaseValue, $"Case '{row.Name}' parameter '{parameter.Name}' requires a concrete value of type '{parameter.Type.Name}'.", assignment.Source.Location, DiagnosticArguments.Empty.With("case", DiagnosticArgument.Text(row.Name)).With("parameter", DiagnosticArgument.Text(parameter.Name)).With("type", DiagnosticArgument.Text(parameter.Type.Name)));
                }
            }
        }

        void ValidateParameterUse(SpecificationParameterSyntax parameter, PropertyMappingSyntax assignment, TypeRefSyntax target, bool standalone)
        {
            if (parameter.Type.IsOptional && !target.IsOptional)
            {
                _context.Error(DiagnosticCodes.OptionalSpecificationParameterTarget, $"Optional parameter '{parameter.Name}' cannot supply required target '{assignment.Property}'.", assignment.Source.Location);
            }
            if (standalone && !ParameterTypesAreKnown(parameter.Type, target)) return;
            if (!ParameterTypesCompatible(parameter.Type, target))
            {
                _context.Error(DiagnosticCodes.IncompatibleSpecificationParameterType, $"Parameter '{parameter.Name}' type '{parameter.Type.Name}' is incompatible with target '{assignment.Property}' type '{target.Name}'.", assignment.Source.Location);
            }
        }

        bool ParameterTypesCompatible(TypeRefSyntax source, TypeRefSyntax target)
        {
            var sourceConcept = _application.Concepts.SingleOrDefault(concept => concept.Name == source.Name);
            var targetConcept = _application.Concepts.SingleOrDefault(concept => concept.Name == target.Name);
            var compatible = source.Name == target.Name || IsUnderlyingType(sourceConcept, target.Name) || IsUnderlyingType(targetConcept, source.Name);
            return compatible && source.IsCollection == target.IsCollection;
        }

        bool ParameterTypeIsKnown(string name) => PrimitiveNames.In(_application).Contains(name) || _application.Concepts.Any(concept => concept.Name == name) || (_application.Types ?? []).Any(type => type.Name == name);

        bool ParameterTypesAreKnown(TypeRefSyntax source, TypeRefSyntax target) => ParameterTypeIsKnown(source.Name) && ParameterTypeIsKnown(target.Name);

        TypeRefSyntax? ParameterTarget(SpecificationSyntax specification, (SyntaxNode Node, string Role) step, PropertyMappingSyntax assignment, DeclarationScope scope) => step.Node switch
        {
            SpecificationCommandSyntax command => CommandParameterTarget(command, assignment.Property, scope),
            SpecificationEventSyntax occurrence => EventParameterTarget(occurrence, assignment, scope),
            SpecificationAbsentReadModelSyntax absent => AbsentReadModelKeyType(absent, scope),
            SpecificationTriggerSyntax trigger => TriggerParameterTarget(trigger, assignment.Property),
            SpecificationErrorSyntax => new("String", false, false, step.Node.Location),
            SpecificationReturnSyntax => ReturnParameterTarget(specification, assignment.Property, scope),
            _ => PropertyType(ResultOrViewProperties(specification, step, scope), assignment.Property)
        };

        IEnumerable<PropertySyntax>? ResultOrViewProperties(SpecificationSyntax specification, (SyntaxNode Node, string Role) step, DeclarationScope scope) => step.Node switch
        {
            SpecificationReadModelSyntax model => _declarations!.ViewProperties(model.Name, scope),
            SpecificationWhenQuerySyntax query => QueryProperties(query.Query, scope),
            SpecificationQuerySyntax query => QueryProperties(query.Query, scope),
            SpecificationQueryResultSyntax result => QueryResultProperties(specification, result, step.Role, scope),
            _ => null
        };

        TypeRefSyntax? PropertyType(IEnumerable<PropertySyntax>? properties, string property) => _declarations!.Property(properties, property, out _)?.Type;

        TypeRefSyntax? CommandParameterTarget(SpecificationCommandSyntax command, string property, DeclarationScope scope)
        {
            var declaration = _declarations!.Resolve(command.CommandType, scope, slice => slice.Commands, item => item.Name)?.Node;
            if (property == "for") return declaration?.Properties.SingleOrDefault(value => value.IsIdentifier)?.Type;

            return PropertyType(declaration?.Properties, property.StartsWith("generated ", StringComparison.Ordinal) ? property[10..] : property);
        }

        TypeRefSyntax? AbsentReadModelKeyType(SpecificationAbsentReadModelSyntax absent, DeclarationScope scope)
        {
            var absentModel = _declarations!.Resolve(absent.Name, scope, slice => slice.ReadModels ?? [], item => item.Name)?.Node;
            var keyed = _slices.SelectMany(owner => owner.Slice.Queries.Where(query => QueryUsesModelKey(query, owner.Scope, absentModel))).ToArray();
            var declaredKey = absentModel?.Properties.Where(property => property.IsKey).ToArray() ?? [];
            if (declaredKey.Length == 1) return declaredKey[0].Type;
            if (declaredKey.Length > 1) return null;
            return absentModel is not null && keyed.Length == 1 ? keyed[0].By!.Type : null;
        }

        bool QueryUsesModelKey(QuerySyntax query, DeclarationScope scope, ReadModelSyntax? model) =>
            query.By is not null && ReferenceEquals(_declarations!.Resolve(query.ReturnType.Name, scope, slice => slice.ReadModels ?? [], item => item.Name)?.Node, model);

        IEnumerable<PropertySyntax>? QueryResultProperties(SpecificationSyntax specification, SpecificationQueryResultSyntax result, string role, DeclarationScope scope)
        {
            var queryName = role == "then query result" ? specification.ThenQueries.First(query => query.Results.Any(candidate => ReferenceEquals(candidate, result))).Query : specification.WhenQuery?.Query;
            var declaration = queryName is null ? null : _declarations!.Resolve(queryName, scope, slice => slice.Queries, item => item.Name);
            return declaration is { } resolved ? _declarations!.ViewProperties(resolved.Node.ReturnType.Name, resolved.Scope) : null;
        }

        TypeRefSyntax? TriggerParameterTarget(SpecificationTriggerSyntax trigger, string property) =>
            (_application.Triggers ?? []).SingleOrDefault(value => value.Name == trigger.Trigger)?.Data.SingleOrDefault(value => value.Name == property)?.Type;

        TypeRefSyntax? ReturnParameterTarget(SpecificationSyntax specification, string property, DeclarationScope scope)
        {
            var command = specification.When is { } action ? _declarations!.Resolve(action.CommandType, scope, slice => slice.Commands, item => item.Name)?.Node : null;
            return command?.Response switch
            {
                ScalarCommandResponseSyntax scalar => command.Properties.SingleOrDefault(item => item.Name == scalar.Source.Property)?.Type,
                RecordCommandResponseSyntax record => RecordReturnParameterTarget(record, command, property),
                _ => null
            };
        }

        IEnumerable<PropertySyntax>? QueryProperties(string name, DeclarationScope scope)
        {
            var query = _declarations!.Resolve(name, scope, slice => slice.Queries, item => item.Name)?.Node;
            return query is null ? null : (query.By is null ? Enumerable.Empty<QueryParameterSyntax>() : [query.By]).Concat(query.ByParts).Concat(query.Filters).Select(parameter => new PropertySyntax(parameter.Name, parameter.Type, parameter.Location));
        }
    }
}
