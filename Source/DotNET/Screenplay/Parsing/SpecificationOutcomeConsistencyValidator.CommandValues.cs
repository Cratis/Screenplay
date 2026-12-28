// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Parsing;

internal static partial class SpecificationOutcomeConsistencyValidator
{
    sealed class CommandValues(SpecificationCommandSyntax when, CommandSyntax command, ConsistencyDeclarations declarations)
    {
        internal CommandSyntax Command { get; } = command;

        internal bool Contradicts(ProducesSyntax producer, SpecificationEventSyntax expected, EventSyntax eventType) =>
            Condition(producer.When) == false || expected.Values.Any(assignment => ContradictsAssignment(producer, assignment, eventType));

        internal bool? Condition(ConditionSyntax? condition) => condition switch
        {
            null => true,
            LogicalConditionSyntax logical => Combine(logical.Operator, Condition(logical.Left), Condition(logical.Right)),
            ComparisonConditionSyntax comparison => CompareCondition(comparison),
            _ => null
        };

        static bool Equal(object? left, object? right) => left is ExactNumber || right is ExactNumber ? ExactMathFacts.Equal(left, right) : Equals(left, right);

        static bool? Combine(LogicalOperator @operator, bool? left, bool? right) => (@operator, left, right) switch
        {
            (LogicalOperator.And, false, _) or (LogicalOperator.And, _, false) => false,
            (LogicalOperator.And, true, true) => true,
            (LogicalOperator.Or, true, _) or (LogicalOperator.Or, _, true) => true,
            (LogicalOperator.Or, false, false) => false,
            _ => null
        };

        static bool? Compare(ComparisonOperator @operator, object? actual, object? expected) => @operator switch
        {
            ComparisonOperator.Equal => Equal(actual, expected),
            ComparisonOperator.NotEqual => !Equal(actual, expected),
            _ when actual is ExactNumber left && expected is ExactNumber right => CompareNumbers(@operator, left, right),
            _ => null
        };

        static bool? CompareNumbers(ComparisonOperator @operator, ExactNumber left, ExactNumber right) => @operator switch
        {
            ComparisonOperator.GreaterThan => ExactMathFacts.Compare(left, right) > 0,
            ComparisonOperator.GreaterThanOrEqual => ExactMathFacts.Compare(left, right) >= 0,
            ComparisonOperator.LessThan => ExactMathFacts.Compare(left, right) < 0,
            ComparisonOperator.LessThanOrEqual => ExactMathFacts.Compare(left, right) <= 0,
            _ => null
        };

        bool ContradictsAssignment(ProducesSyntax producer, PropertyMappingSyntax assignment, EventSyntax eventType)
        {
            var target = declarations.Property(eventType.Properties, assignment.Property, out _);
            var mappings = producer.Mappings.Where(mapping => mapping.Property == assignment.Property).ToList();
            if (target is null || mappings.Count != 1) return false;
            if (!SpecificationValueConsistencyValidator.TryValue(assignment.Source, target.Type, declarations, out var expectedValue)) return false;
            return ProducedValue(mappings[0].Source, target.Type, out var actualValue) && !Equal(expectedValue, actualValue);
        }

        bool ProducedValue(ExpressionSyntax expression, TypeRefSyntax target, out object? value)
        {
            if (expression is PathExpressionSyntax path)
            {
                var property = declarations.Property(Command.Properties, path.Path, out _);
                if (property is not null) return TryCommandValue(path.Path, property.Type, out value);

                // A path into state, or an external expression, is not an enum literal merely because the
                // target is an enum. Only its actual declared members are decidable here.
                if (!IsEnumMember(path.Path, target))
                {
                    value = null;
                    return false;
                }
            }

            return SpecificationValueConsistencyValidator.TryValue(expression, target, declarations, out value);
        }

        bool IsEnumMember(string path, TypeRefSyntax target)
        {
            var enumeration = declarations.Enumeration(target);
            return enumeration?.Values.Any(member => path == member || path == $"{enumeration.Name}.{member}") == true;
        }

        bool? CompareCondition(ComparisonConditionSyntax comparison)
        {
            var property = declarations.Property(Command.Properties, comparison.Left, out _);
            var values = when.Values.Where(value => value.Property == comparison.Left).ToList();
            if (property is null) return null;

            // Leaving an optional property out is what a comparison with null tests; to every other comparison it stays unknown.
            // So does a nested path: its value is supplied inside the property that holds it.
            var canBeAbsent = property.Type.IsOptional && !comparison.Left.Contains('.');
            var testsAbsence = values.Count == 0 && canBeAbsent && comparison.Right is LiteralExpressionSyntax { Value: null };
            object? actual = null;
            if (!testsAbsence && !TryValue(values, property.Type, out actual)) return null;
            if (!ProducedValue(comparison.Right, property.Type, out var expected)) return null;
            return Compare(comparison.Operator, actual, expected);
        }

        bool TryCommandValue(string path, TypeRefSyntax type, out object? value) =>
            TryValue(when.Values.Where(assignment => assignment.Property == path).ToList(), type, out value);

        bool TryValue(List<PropertyMappingSyntax> values, TypeRefSyntax type, out object? value)
        {
            value = null;
            return values.Count == 1 && SpecificationValueConsistencyValidator.TryValue(values[0].Source, type, declarations, out value);
        }
    }
}
