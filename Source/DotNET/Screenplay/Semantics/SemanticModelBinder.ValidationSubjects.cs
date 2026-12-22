// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    /// <summary>
    /// Describes what a validation rule constrains - a command property or a concept's own value.
    /// </summary>
    /// <param name="Description">The subject as it reads in a diagnostic, such as <c>'amount'</c>.</param>
    /// <param name="Primitive">The underlying primitive of the subject, or <see cref="SemanticPrimitiveType.Unknown"/> for a composite.</param>
    /// <param name="IsCollection">Whether the subject is a collection.</param>
    /// <param name="Values">The declared members when the subject is an enumeration.</param>
    sealed record ValidationSubject(
        string Description,
        SemanticPrimitiveType Primitive,
        bool IsCollection,
        ImmutableArray<string> Values)
    {
        public bool IsStringConcept { get; init; }

        public DiagnosticArgument? Owner { get; init; }

        public string? Property { get; init; }

        public bool IsNumber => Primitive is SemanticPrimitiveType.WholeNumber or SemanticPrimitiveType.DecimalNumber;

        public bool IsText => Primitive == SemanticPrimitiveType.Text && Values.IsEmpty;

        public bool IsDate => SemanticDateComparison.IsDate(Primitive);

        public bool IsChronological => SemanticDateComparison.IsChronological(Primitive);
    }

    private sealed partial class BindingContext
    {
        ValidationSubject CommandValidationSubject(string property, SemanticTypeReference type, SemanticAddress? owner = null)
        {
            var (primitive, values) = type.Kind switch
            {
                SemanticTypeReferenceKind.Primitive => (type.Primitive, ImmutableArray<string>.Empty),
                SemanticTypeReferenceKind.Concept => ConceptShape(type.Target),
                _ => (SemanticPrimitiveType.Unknown, ImmutableArray<string>.Empty)
            };
            return new($"'{property}'", primitive, type.IsCollection, values)
            {
                Owner = owner is null ? null : DiagnosticArgument.Declaration("command", owner.Parts.Where(part => part.Kind is SemanticAddressPartKind.Module or SemanticAddressPartKind.Feature or SemanticAddressPartKind.Slice or SemanticAddressPartKind.Declaration).Select(part => part.Key)),
                Property = property
            };
        }

        ValidationSubject ConceptValidationSubject(ConceptSyntax concept) => new(
            $"concept '{concept.Name}'",
            concept.IsEnum ? SemanticPrimitiveType.Text : Primitive(concept.Type),
            false,
            concept.IsEnum ? [.. concept.Values] : [])
        {
            IsStringConcept = concept.Type == "String",
            Owner = DiagnosticArgument.Declaration("concept", [concept.Name])
        };

        (SemanticPrimitiveType Primitive, ImmutableArray<string> Values) ConceptShape(SemanticId id)
        {
            var concept = syntax.Concepts.First(_ => _concepts[_.Name].Id == id);
            return concept.IsEnum ? (SemanticPrimitiveType.Text, [.. concept.Values]) : (Primitive(concept.Type), []);
        }
    }
}
