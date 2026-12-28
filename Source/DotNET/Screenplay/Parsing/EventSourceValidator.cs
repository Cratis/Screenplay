// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Numerics;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class EventSourceValidator
{
    internal static void Validate(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context)
    {
        ValidateDeclarations(application, context);
        ObserverFilterValidator.Validate(application, declarations, context);
        new CommandRoutes(application, declarations, context).Validate();
    }

    internal static bool SameRoute(CommandStreamSyntax left, CommandStreamSyntax right) =>
        left.EventSource == right.EventSource && left.Stream == right.Stream &&
        SameExpression(left.StreamId?.Source, right.StreamId?.Source) && SameRouteParts(left.StreamIdParts, right.StreamIdParts);

    internal static bool SameExpression(ExpressionSyntax? left, ExpressionSyntax? right) => (left, right) switch
    {
        (null, null) => true,
        (PathExpressionSyntax first, PathExpressionSyntax second) => first.Path == second.Path,
        (LiteralExpressionSyntax first, LiteralExpressionSyntax second) => Equals(first.Value, second.Value),
        _ => false
    };

    internal static void ValidateParts(EventStreamSyntax stream, IEnumerable<PropertyMappingSyntax> mappings, bool scalar, SourceLocation location, string code, ParserContext context, Action<PropertyMappingSyntax, TypeRefSyntax, int> validate)
    {
        if (scalar)
        {
            context.Error(code, "A composite stream requires a streamId part block, not a scalar mapping.", location);
            return;
        }
        var parts = stream.StreamIdParts.ToArray();
        var mapped = mappings.ToArray();
        foreach (var part in parts.Where(part => !mapped.Any(mapping => mapping.Property == part.Name)))
        {
            context.Error(code, $"Stream id part '{part.Name}' requires a mapping.", location);
        }
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var mapping in mapped)
        {
            var index = Array.FindIndex(parts, part => part.Name == mapping.Property);
            if (index < 0) context.Error(code, $"Unknown stream id part '{mapping.Property}'.", mapping.Location);
            else if (!names.Add(mapping.Property)) context.Error(code, $"Stream id part '{mapping.Property}' is mapped more than once.", mapping.Location);
            else validate(mapping, parts[index].Type, index);
        }
    }

    internal static void ValidateType(TypeRefSyntax? type, bool streamId, ApplicationSyntax application, ParserContext context)
    {
        if (type is null) return;
        if (IsNonScalar(type, application))
        {
            context.Error(DiagnosticCodes.InvalidEventSourceDeclaration, "Identifier and streamId declarations require a nonoptional scalar value type.", type.Location);
            return;
        }

        if (Primitive(type, application) is null)
        {
            WarnIfUnknown(type, application, context);
            return;
        }

        if (streamId && !SupportsStreamIdentity(type, application))
        {
            context.Error(DiagnosticCodes.UnsupportedStreamIdType, "Stream ids support text and UUID values and their nominal concepts, plus integer-backed concepts; other types need a future portable formatter.", type.Location);
        }
    }

    internal static bool SupportsStreamIdentity(TypeRefSyntax type, ApplicationSyntax application)
    {
        var concepts = application.Concepts.Where(concept => concept.Name == type.Name).ToArray();
        var primitive = Primitive(type, application);

        return primitive == "String" || primitive == "Uuid" || (primitive == "Int" && concepts is [var concept] && !concept.IsEnum);
    }

    internal static string? Primitive(TypeRefSyntax type, ApplicationSyntax application)
    {
        var concepts = application.Concepts.Where(concept => concept.Name == type.Name).ToArray();

        if (concepts is [var concept]) return concept.Type;

        return concepts.Length == 0 && PrimitiveNames.In(application).Contains(type.Name) ? type.Name : null;
    }

    internal static string? FormatLiteral(ExpressionSyntax? expression, TypeRefSyntax? type, ApplicationSyntax application, out StreamIdFormatFailure failure)
    {
        failure = StreamIdFormatFailure.None;
        string? formatted = null;
        if (expression is not LiteralExpressionSyntax literal) return null;
        switch (literal.Value)
        {
            case string text:
                if (type is not null && Primitive(type, application) == "Uuid") SemanticStreamIdFormatter.TryFormatUuidText(text, out formatted, out failure);
                else SemanticStreamIdFormatter.TryFormatText(text, out formatted, out failure);
                break;
            case double number:
                SemanticStreamIdFormatter.TryFormatInteger(number, out formatted, out failure);
                break;
            case ExactNumber exact:
                if (!exact.IsIntegral) failure = StreamIdFormatFailure.NotIntegral;
                else SemanticStreamIdFormatter.TryFormatInteger(BigInteger.Parse(exact.CanonicalText, CultureInfo.InvariantCulture), false, out formatted, out failure);
                break;
        }

        return formatted;
    }

    internal static StreamIdFormatFailure CheckLiteral(ExpressionSyntax expression, TypeRefSyntax? type, ApplicationSyntax application, string? prefix, int? partIndex)
    {
        var key = FormatLiteral(expression, type, application, out var failure);
        if (key is null || prefix is null || !SemanticStreamIdFormatter.IsValidPrefix(prefix)) return failure;
        if (partIndex is null) SemanticStreamIdFormatter.TryFormatText(prefix + key, out _, out failure);
        else SemanticStreamIdFormatter.TryPrefixCompositePart(prefix, partIndex == 0, key, out failure);
        return failure;
    }

    static bool SameRouteParts(IEnumerable<PropertyMappingSyntax> left, IEnumerable<PropertyMappingSyntax> right) =>
        left.Count() == right.Count() && left.All(part => right.Any(other => SamePart(part, other)));

    static bool SamePart(PropertyMappingSyntax part, PropertyMappingSyntax other) =>
        part.Property == other.Property && SameExpression(part.Source, other.Source);

    static bool IsNonScalar(TypeRefSyntax type, ApplicationSyntax application) =>
        type.IsOptional || type.IsCollection || (application.Types ?? []).Any(composite => composite.Name == type.Name);

    static bool IsImported(TypeRefSyntax type, ApplicationSyntax application) =>
        application.Imports.Any(import => import.Name == type.Name || import.QualifiedName == type.Name);

    static void WarnIfUnknown(TypeRefSyntax type, ApplicationSyntax application, ParserContext context)
    {
        if (!IsImported(type, application))
        {
            context.Warning(DiagnosticCodes.UnknownType, $"Unknown type '{type.Name}' in event source declaration.", type.Location);
        }
    }

    static void ValidateDeclarations(ApplicationSyntax application, ParserContext context)
    {
        foreach (var duplicate in application.EventSources.GroupBy(source => source.Name, StringComparer.Ordinal).SelectMany(group => group.Skip(1)))
        {
            context.Error(DiagnosticCodes.InvalidEventSourceDeclaration, $"Event source '{duplicate.Name}' has multiple physical declarations.", duplicate.Location);
        }
        foreach (var source in application.EventSources)
        {
            ValidateSource(source, application, context);
        }
    }

    static void ValidateSource(EventSourceSyntax source, ApplicationSyntax application, ParserContext context)
    {
        if (string.Equals(SemanticEventRouting.StoredName(source.Id, source.Name), "Default", StringComparison.Ordinal))
        {
            context.Error(DiagnosticCodes.ReservedStoredName, $"Event source '{source.Name}' has the reserved stored name 'Default'; choose a stored name other than 'Default'.", source.Location);
        }
        ValidateType(source.Identifier, false, application, context);
        foreach (var duplicate in source.Streams.GroupBy(stream => stream.Name, StringComparer.Ordinal).SelectMany(group => group.Skip(1)))
        {
            context.Error(DiagnosticCodes.InvalidEventSourceDeclaration, $"Stream '{source.Name}.{duplicate.Name}' has multiple declarations under this source.", duplicate.Location);
        }
        foreach (var stream in source.Streams)
        {
            ValidateStream(source, stream, application, context);
        }
    }

    static void ValidateStream(EventSourceSyntax source, EventStreamSyntax stream, ApplicationSyntax application, ParserContext context)
    {
        if (string.Equals(SemanticEventRouting.StoredName(stream.Id, stream.Name), "All", StringComparison.Ordinal))
        {
            context.Error(DiagnosticCodes.ReservedStoredName, $"Stream '{source.Name}.{stream.Name}' has the reserved stored name 'All'; choose a stored name other than 'All'.", stream.Location);
        }
        ValidateType(stream.StreamId, true, application, context);
        var parts = stream.StreamIdParts.ToArray();
        if (stream.Prefix is not null && ((stream.StreamId is null && parts.Length == 0) || !SemanticStreamIdFormatter.IsValidPrefix(stream.Prefix)))
        {
            context.Error(DiagnosticCodes.InvalidStreamIdPrefix, "A stream id prefix requires a streamId and nonempty Unicode NFC text without control characters.", stream.DirectiveLocations.GetValueOrDefault("prefix", stream.Location));
        }
        if (parts.Length == 0) return;
        if (parts.Length < 2) context.Error(DiagnosticCodes.InvalidEventSourceDeclaration, "A composite stream id requires at least two named parts.", stream.DirectiveLocations.GetValueOrDefault("streamId", stream.Location));
        foreach (var duplicate in parts.GroupBy(part => part.Name, StringComparer.Ordinal).SelectMany(group => group.Skip(1)))
        {
            context.Error(DiagnosticCodes.InvalidEventSourceDeclaration, $"Stream id part '{duplicate.Name}' is declared more than once.", duplicate.Location);
        }
        foreach (var part in parts) ValidateType(part.Type, true, application, context);
    }
}
