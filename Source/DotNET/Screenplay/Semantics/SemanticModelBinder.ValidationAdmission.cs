// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        const string NoDateValue = "ESM v1 has no runtime date value - dates are text in a fixed format, so they cannot be compared";
        const string BoundSubject = "a bound constrains the length of one text value or the size of one number";
        const string EqualitySubject = "equality compares one text, enumeration, number or boolean value";
        const string OrderingSubject = "ordering compares one whole or decimal number";
        const string TextComparisonSubject = "text comparison requires one text value that is not an enumeration";
        const string QuantifiedSubject = "'all' quantifies over a collection of whole or decimal numbers";

        static readonly FrozenDictionary<SemanticValidationRuleKind, (Func<ValidationSubject, bool> Allows, string Reason)> _validationSubjects =
            new Dictionary<SemanticValidationRuleKind, (Func<ValidationSubject, bool> Allows, string Reason)>
            {
                [SemanticValidationRuleKind.Maximum] = (AllowsBound, BoundSubject),
                [SemanticValidationRuleKind.Minimum] = (AllowsBound, BoundSubject),
                [SemanticValidationRuleKind.Equal] = (AllowsEquality, EqualitySubject),
                [SemanticValidationRuleKind.NotEqual] = (AllowsEquality, EqualitySubject),
                [SemanticValidationRuleKind.GreaterThan] = (AllowsOrdering, OrderingSubject),
                [SemanticValidationRuleKind.GreaterThanOrEqual] = (AllowsOrdering, OrderingSubject),
                [SemanticValidationRuleKind.LessThan] = (AllowsOrdering, OrderingSubject),
                [SemanticValidationRuleKind.LessThanOrEqual] = (AllowsOrdering, OrderingSubject),
                [SemanticValidationRuleKind.Length] = (AllowsTextRule, "a length measures one text value that is not an enumeration"),
                [SemanticValidationRuleKind.Contains] = (AllowsTextRule, TextComparisonSubject),
                [SemanticValidationRuleKind.NotContains] = (AllowsTextRule, TextComparisonSubject),
                [SemanticValidationRuleKind.StartsWith] = (AllowsTextRule, TextComparisonSubject),
                [SemanticValidationRuleKind.EndsWith] = (AllowsTextRule, TextComparisonSubject),
                [SemanticValidationRuleKind.DecimalPlaces] = (AllowsDecimalPlaces, "decimal places constrain one decimal number"),
                [SemanticValidationRuleKind.Matches] = (AllowsTextRule, "matches requires one text value that is not an enumeration"),
                [SemanticValidationRuleKind.AllGreaterThan] = (AllowsQuantifier, QuantifiedSubject),
                [SemanticValidationRuleKind.AllGreaterThanOrEqual] = (AllowsQuantifier, QuantifiedSubject),
            }.ToFrozenDictionary();

        static string? Inadmissible(SemanticValidationRuleKind kind, ValidationSubject subject) => kind switch
        {
            SemanticValidationRuleKind.Unknown => "ESM v1 does not define this rule",
            SemanticValidationRuleKind.Checksum => subject.IsStringConcept ? null : "checksum requires a String concept",
            SemanticValidationRuleKind.NotEmpty => AllowsNotEmpty(subject) ? null : "not empty requires text or a collection",
            _ when subject.IsChronological => NoDateValue,
            _ => SubjectMismatch(kind, subject)
        };

        static string? SubjectMismatch(SemanticValidationRuleKind kind, ValidationSubject subject) =>
            _validationSubjects.TryGetValue(kind, out var constraint) && !constraint.Allows(subject) ? constraint.Reason : null;

        static bool AllowsNotEmpty(ValidationSubject subject) => subject.IsCollection || subject.Primitive == SemanticPrimitiveType.Text;

        static bool AllowsBound(ValidationSubject subject) => !subject.IsCollection && (subject.IsNumber || subject.IsText);

        static bool AllowsEquality(ValidationSubject subject) =>
            !subject.IsCollection && (subject.IsNumber || subject.Primitive is SemanticPrimitiveType.Text or SemanticPrimitiveType.Boolean);

        static bool AllowsOrdering(ValidationSubject subject) => !subject.IsCollection && subject.IsNumber;

        static bool AllowsTextRule(ValidationSubject subject) => !subject.IsCollection && subject.IsText;

        static bool AllowsDecimalPlaces(ValidationSubject subject) => !subject.IsCollection && subject.Primitive == SemanticPrimitiveType.DecimalNumber;

        static bool AllowsQuantifier(ValidationSubject subject) => subject.IsCollection && subject.IsNumber;
    }
}
