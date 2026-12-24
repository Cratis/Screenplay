// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        const string CommandValue = "specification command";

        enum SpecificationNullPolicy
        {
            Forbidden,
            Fact,
            OptionalProperty
        }

        [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(?::\d{2}(?:\.\d+)?)?(?:Z|[+-]\d{2}:\d{2})$", RegexOptions.NonBacktracking)]
        private static partial Regex IsoInstant();

        static bool TryParseSpecificationInstant(string text, out DateTimeOffset instant)
        {
            instant = default;
            return IsoInstant().IsMatch(text) && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out instant);
        }

        static SemanticValue FormatSpecificationInstant(DateTimeOffset instant) => SemanticValue.Text(instant.Offset == TimeSpan.Zero
            ? instant.UtcDateTime.ToString("O", CultureInfo.InvariantCulture)
            : instant.ToString("O", CultureInfo.InvariantCulture));

        static SpecificationNullPolicy NullPolicyFor(string description, bool allowNull)
        {
            if (allowNull)
            {
                return SpecificationNullPolicy.OptionalProperty;
            }

            return IsFactValue(description) ? SpecificationNullPolicy.Fact : SpecificationNullPolicy.Forbidden;
        }

        static bool IsFactValue(string description) =>
            string.Equals(description, CommandValue, StringComparison.Ordinal) ||
            string.Equals(description, "specification event", StringComparison.Ordinal);

        // Keep binding after a failure so that each item or member can report its diagnostics in authored order.
        static ImmutableArray<TValue>.Builder? CollectCompleteValues<TItem, TValue>(IEnumerable<TItem> items, Func<TItem, TValue?> bind)
            where TValue : class
        {
            var values = ImmutableArray.CreateBuilder<TValue>();
            var valid = true;
            foreach (var item in items)
            {
                if (bind(item) is { } value)
                {
                    values.Add(value);
                }
                else
                {
                    valid = false;
                }
            }

            return valid ? values : null;
        }

        static string? QualifiedEnumerationMember(string path, ConceptSyntax concept)
        {
            var separator = path.LastIndexOf('.');
            var member = separator < 0 ? path : path[(separator + 1)..];
            var qualifier = separator < 0 ? null : path[..separator];
            return (qualifier is null || string.Equals(qualifier, concept.Name, StringComparison.Ordinal)) && concept.Values.Contains(member, StringComparer.Ordinal)
                ? member
                : null;
        }

        ImmutableArray<SemanticPropertyValue> BindPropertyValues(
            IEnumerable<PropertyMappingSyntax> values,
            Dictionary<string, SemanticProperty> properties,
            string description,
            IReadOnlySet<SemanticId>? routedInputs = null)
        {
            var bound = ImmutableArray.CreateBuilder<SemanticPropertyValue>();
            var allowNull = string.Equals(description, "specification read model", StringComparison.Ordinal);
            var context = new SpecificationValueContext(description, NullPolicyFor(description, allowNull));
            foreach (var value in values)
            {
                if (!properties.TryGetValue(value.Property, out var property))
                {
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"The {description} property '{value.Property}' is unresolved.", value.Location);
                    continue;
                }

                if (BindConcreteValue(value.Source, property.Type, context with { RouteLiteral = routedInputs?.Contains(property.Id) == true }) is { } concrete)
                {
                    bound.Add(new(property.Id, concrete));
                }
            }

            return bound.ToImmutable();
        }

        SemanticValue? BindConcreteValue(ExpressionSyntax expression, SemanticTypeReference target, string description, bool allowNull, bool routeInput = false) =>
            BindConcreteValue(expression, target, new(description, NullPolicyFor(description, allowNull), routeInput));

        SemanticValue? BindConcreteValue(ExpressionSyntax expression, SemanticTypeReference target, SpecificationValueContext context) =>
            expression switch
            {
                LiteralExpressionSyntax { Value: null } => BindSpecificationNull(expression, target, context),
                ListExpressionSyntax list => BindSpecificationList(list, target, context),
                ObjectExpressionSyntax obj => BindSpecificationObject(obj, target, context),
                _ => BindSpecificationScalar(expression, target, context)
            };

        SemanticValue? BindSpecificationNull(ExpressionSyntax expression, SemanticTypeReference target, SpecificationValueContext context) =>
            context.NullPolicy == SpecificationNullPolicy.OptionalProperty && target.IsOptional
                ? SemanticValue.Null
                : RejectSpecificationNull(expression, context);

        SemanticValue? RejectSpecificationNull(ExpressionSyntax expression, SpecificationValueContext context)
        {
            if (context.NullPolicy == SpecificationNullPolicy.Fact)
            {
                var guidance = context.Description == CommandValue
                    ? ". Omit an optional property to leave it absent; use 'produces when <property> != null' to record a fact only when it is supplied."
                    : ": in Chronicle, an optional fact is a separate event.";
                Error(DiagnosticCodes.NullSpecificationFact, $"A {context.Description} cannot contain null{guidance}", expression.Location);
            }
            else
            {
                Error(DiagnosticCodes.InvalidSpecificationNull, $"A null {context.Description} requires an optional read-model property.", expression.Location);
            }

            return null;
        }

        SemanticValue? BindSpecificationList(ListExpressionSyntax list, SemanticTypeReference target, SpecificationValueContext context)
        {
            if (!target.IsCollection)
            {
                return InvalidShape(list, context, "a scalar or object");
            }

            var itemContext = context with { RouteLiteral = false };
            var items = CollectCompleteValues(list.Items, item =>
                BindConcreteValue(item, target with { IsCollection = false, IsOptional = false }, itemContext));
            return items is null ? null : SemanticValue.Array(items.ToImmutable());
        }

        SemanticValue? BindSpecificationObject(ObjectExpressionSyntax expression, SemanticTypeReference target, SpecificationValueContext context)
        {
            if (target.IsCollection)
            {
                return InvalidShape(expression, context, "a list");
            }

            return target.Kind == SemanticTypeReferenceKind.CompositeType
                ? BindStructuredValue(expression, target, context)
                : InvalidShape(expression, context, "a scalar");
        }

        SemanticValue? BindSpecificationScalar(ExpressionSyntax expression, SemanticTypeReference target, SpecificationValueContext context)
        {
            if (target.IsCollection)
            {
                return InvalidShape(expression, context, "a list");
            }

            return target.Kind == SemanticTypeReferenceKind.CompositeType
                ? InvalidShape(expression, context, "an object")
                : BindSpecificationAtom(expression, target, context);
        }

        SemanticValue? BindSpecificationAtom(ExpressionSyntax expression, SemanticTypeReference target, SpecificationValueContext context) =>
            expression switch
            {
                LiteralExpressionSyntax literal => BindSpecificationLiteral(literal, target, context),
                PathExpressionSyntax path when EnumerationMember(path.Path, target) is { } member => SemanticValue.Text(member),
                _ => RejectNonportableValue(expression, context)
            };

        // Graph specification values are not type-checked afterwards, so what is not a time of day is refused here.
        SemanticValue? BindSpecificationLiteral(LiteralExpressionSyntax literal, SemanticTypeReference target, SpecificationValueContext context) =>
            _bindingGraphSpecification && IsTimeTarget(target) ? BindDateLiteral(literal, SemanticPrimitiveType.Time) :
            BindSpecificationInstant(literal, target) ?? BindSpecificationTime(literal, target) ?? (context.RouteLiteral ? BindRouteLiteral(literal) : BindLiteral(literal));

        // Normalize instant spellings before falling back to ordinary or route literal binding.
        SemanticValue? BindSpecificationInstant(LiteralExpressionSyntax literal, SemanticTypeReference target)
        {
            if (literal.Value is not string text || !IsDateTime(target))
            {
                return null;
            }

            return TryParseSpecificationInstant(text, out var instant) ? FormatSpecificationInstant(instant) : null;
        }

        // Short spellings bind to the canonical time of day; anything else is left for the type check to refuse.
        SemanticValue? BindSpecificationTime(LiteralExpressionSyntax literal, SemanticTypeReference target)
        {
            var primitive = target.Kind switch
            {
                SemanticTypeReferenceKind.Primitive => target.Primitive,
                SemanticTypeReferenceKind.Concept => ConceptShape(target.Target).Primitive,
                _ => SemanticPrimitiveType.Unknown
            };

            return primitive == SemanticPrimitiveType.Time && literal.Value is string text && SemanticTimeOfDay.TryCanonical(text, out var time)
                ? SemanticValue.Text(time)
                : null;
        }

        SemanticValue? BindStructuredValue(ObjectExpressionSyntax expression, SemanticTypeReference target, SpecificationValueContext context)
        {
            var declaration = (syntax.Types ?? []).SingleOrDefault(type =>
                _types.TryGetValue(type.Name, out var registered) && registered.Id == target.Target);
            if (declaration is null)
            {
                Error(DiagnosticCodes.UnresolvedStructuredValueType, $"The {context.Description} composite type cannot be resolved.", expression.Location);
                return null;
            }

            return BindStructuredMembers(expression, declaration, context with { RouteLiteral = false });
        }

        SemanticValue? BindStructuredMembers(ObjectExpressionSyntax expression, TypeSyntax declaration, SpecificationValueContext context)
        {
            var assigned = new HashSet<string>(StringComparer.Ordinal);

            // A property declared more than once cannot be bound; it is reported where a value names it.
            var declared = declaration.Properties.GroupBy(property => property.Name, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Count() == 1 ? group.Single() : null, StringComparer.Ordinal);
            var members = new StructuredMemberBindings(declaration, declared, assigned);
            var properties = CollectCompleteValues(expression.Members, member => BindStructuredMember(member, members, context));
            var complete = ValidateStructuredMembers(expression, members, context);
            return complete && properties is not null ? SemanticValue.Composite(properties.ToImmutable()) : null;
        }

        SemanticPropertyValue? BindStructuredMember(ObjectMemberSyntax member, StructuredMemberBindings members, SpecificationValueContext context)
        {
            var declaration = members.Declaration;
            if (!members.Assigned.Add(member.Name))
            {
                Error(DiagnosticCodes.DuplicateSemanticValueMember, $"Duplicate property '{member.Name}' in {context.Description}.", member.Location);
                return null;
            }

            if (ResolveStructuredMember(member, members) is not { } property)
            {
                return null;
            }

            if (BindConcreteValue(member.Value, BindTypeReference(property.Type), context) is not { } value)
            {
                return null;
            }

            var address = SemanticAddress.ForProperty(_types[declaration.Name].Address, property.Name);
            var id = documents.IdentityCatalog.ResolveSemanticAssignment(address).Id;
            return new(id, value);
        }

        PropertySyntax? ResolveStructuredMember(ObjectMemberSyntax member, StructuredMemberBindings members)
        {
            var typeName = members.Declaration.Name;
            if (!members.Declared.TryGetValue(member.Name, out var property))
            {
                Error(DiagnosticCodes.UnknownStructuredValueMember, $"Unknown property '{member.Name}' in structured value for '{typeName}'.", member.Location);
                return null;
            }

            if (property is null)
            {
                Error(DiagnosticCodes.UnknownStructuredValueMember, $"Property '{member.Name}' is declared more than once on '{typeName}', so the structured value cannot bind it.", member.Location);
            }

            return property;
        }

        bool ValidateStructuredMembers(ObjectExpressionSyntax expression, StructuredMemberBindings members, SpecificationValueContext context)
        {
            var declaration = members.Declaration;
            var complete = true;
            foreach (var property in declaration.Properties.Where(property => !property.Type.IsOptional && !members.Assigned.Contains(property.Name)))
            {
                Error(DiagnosticCodes.MissingStructuredValueMember, $"The {context.Description} composite '{declaration.Name}' requires property '{property.Name}'.", expression.Location);
                complete = false;
            }

            return complete;
        }

        bool IsDateTime(SemanticTypeReference target) => target.Kind switch
        {
            SemanticTypeReferenceKind.Primitive => target.Primitive == SemanticPrimitiveType.DateTime,
            SemanticTypeReferenceKind.Concept => ConceptShape(target.Target).Primitive == SemanticPrimitiveType.DateTime,
            _ => false
        };

        // Bare and qualified enum members bind to the same value as their quoted spelling.
        string? EnumerationMember(string path, SemanticTypeReference target)
        {
            if (target.Kind != SemanticTypeReferenceKind.Concept)
            {
                return null;
            }

            var concept = syntax.Concepts.First(_ => _concepts[_.Name].Id == target.Target);
            return concept.IsEnum ? QualifiedEnumerationMember(path, concept) : null;
        }

        SemanticValue? RejectNonportableValue(ExpressionSyntax expression, SpecificationValueContext context)
        {
            Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"The {context.Description} requires a concrete portable value in Program v1.", expression.Location);
            return null;
        }

        SemanticValue? InvalidShape(ExpressionSyntax expression, SpecificationValueContext context, string expected)
        {
            Error(DiagnosticCodes.IncompatibleStructuredValue, $"The {context.Description} value must be {expected} for its declared type.", expression.Location);
            return null;
        }

        readonly record struct SpecificationValueContext(string Description, SpecificationNullPolicy NullPolicy, bool RouteLiteral = false);

        readonly record struct StructuredMemberBindings(TypeSyntax Declaration, Dictionary<string, PropertySyntax?> Declared, HashSet<string> Assigned);
    }
}
