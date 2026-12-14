// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

internal static class SemanticIdentityQueryKey
{
    static readonly Dictionary<string, SemanticPrimitiveType> _primitives = new(StringComparer.Ordinal)
    {
        ["String"] = SemanticPrimitiveType.Text,
        ["Enum"] = SemanticPrimitiveType.Text,
        ["Bool"] = SemanticPrimitiveType.Boolean,
        ["Int"] = SemanticPrimitiveType.WholeNumber,
        ["Decimal"] = SemanticPrimitiveType.DecimalNumber,
        ["Uuid"] = SemanticPrimitiveType.Uuid,
        ["Date"] = SemanticPrimitiveType.Date,
        ["DateTime"] = SemanticPrimitiveType.DateTime
    };

    internal static SemanticContextOperand? FromSyntax(ExpressionSyntax expression) => expression switch
    {
        IdentityExpressionSyntax identity => new($"identity.{identity.Path}", null),
        LiteralExpressionSyntax { Value: double number } when number <= (double)decimal.MinValue || number >= (double)decimal.MaxValue => null,
        LiteralExpressionSyntax { Value: ExactNumber number } => new(null, SemanticValue.Number(number.Value)),
        _ => SemanticAvailabilityBinder.Operand(expression)
    };

    internal static bool IsScalar(SemanticContextOperand? operand) => operand switch
    {
        { Path: null, Value: SemanticTextValue or SemanticBooleanValue or SemanticNumberValue } => true,
        { Path: { } path, Value: null } => TokenType(path) != SemanticPrimitiveType.Unknown,
        _ => false
    };

    internal static bool Fits(SemanticContextOperand? operand, SemanticPrimitiveType primitive, IEnumerable<string> enumValues) => operand switch
    {
        { Path: { } path, Value: null } => !enumValues.Any() && TokenFits(path, primitive),
        { Path: null, Value: SemanticTextValue text } => SemanticValueRules.ValidateText(text.Value, primitive) &&
            (!enumValues.Any() || enumValues.Contains(text.Value, StringComparer.Ordinal)),
        { Path: null, Value: SemanticBooleanValue } => primitive == SemanticPrimitiveType.Boolean,
        { Path: null, Value: SemanticNumberValue number } => primitive == SemanticPrimitiveType.DecimalNumber ||
            (primitive == SemanticPrimitiveType.WholeNumber && decimal.Truncate(number.Value) == number.Value),
        _ => false
    };

    internal static SemanticPrimitiveType Primitive(string type) => _primitives.GetValueOrDefault(type, SemanticPrimitiveType.Unknown);

    // Named claims carry text; the host must validate the caller's actual value against the query type.
    static bool TokenFits(string path, SemanticPrimitiveType primitive) => IsNamedClaim(path)
        ? primitive is SemanticPrimitiveType.Text or SemanticPrimitiveType.Uuid or SemanticPrimitiveType.Date or SemanticPrimitiveType.DateTime
        : primitive != SemanticPrimitiveType.Unknown && TokenType(path) == primitive;

    static SemanticPrimitiveType TokenType(string path) => path switch
    {
        "identity.id" or "identity.name" or "identity.userName" => SemanticPrimitiveType.Text,
        "identity.isAuthenticated" => SemanticPrimitiveType.Boolean,
        _ when IsNamedClaim(path) => SemanticPrimitiveType.Text,
        _ => SemanticPrimitiveType.Unknown
    };

    static bool IsNamedClaim(string path) => path.StartsWith("identity.claims.", StringComparison.Ordinal) &&
        path["identity.claims.".Length..].Split('.').All(segment => segment.Length > 0);
}
