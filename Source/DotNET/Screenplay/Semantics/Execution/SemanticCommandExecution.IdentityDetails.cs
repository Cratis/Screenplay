// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;

namespace Cratis.Screenplay.Semantics.Execution;

internal sealed partial class SemanticCommandExecution
{
    readonly Dictionary<string, SemanticValue> _identityDetails = new(StringComparer.Ordinal);

    SemanticExecutionResult? MaterializeIdentityMappings(SemanticProducedEvent produced, out ImmutableArray<SemanticPropertyValue> values)
    {
        values = [];
        var mapped = ImmutableArray.CreateBuilder<SemanticPropertyValue>(produced.Mappings.Length);
        try
        {
            foreach (var mapping in produced.Mappings)
            {
                if (mapping.Source is SemanticIdentityDetailExpression identity)
                {
                    if (ResolveIdentityDetail(identity, out var value) is { } refused) return refused;
                    mapped.Add(new(mapping.TargetProperty, value));
                }
                else
                {
                    mapped.Add(new(mapping.TargetProperty, Evaluate(mapping.Source, useOccurrence: true)));
                }
            }
        }
        catch (ArgumentOutOfRangeException) when (produced.Mappings.Any(mapping => mapping.Source is SemanticClockExpression))
        {
            return Contract("A clock mapping result is outside the supported date range.");
        }

        var all = mapped.MoveToImmutable();
        if (ValidateContextMappings(produced, all) is { } invalid) return invalid;
        values = [.. produced.Mappings.Zip(all)
            .Where(pair => pair.First.Source is not SemanticIdentityDetailExpression || pair.Second.Value is not SemanticNullValue)
            .Select(pair => pair.Second)];
        return null;
    }

    SemanticExecutionResult? ResolveIdentityDetail(SemanticIdentityDetailExpression expression, out SemanticValue value)
    {
        value = SemanticValue.Null;
        if (request.Caller is not { Authenticated: true } caller) return null;
        if (request.IdentityDetails?.TryGetValue(expression.Detail, out var supplied) == true)
        {
            value = supplied ?? SemanticValue.Null;
            return SelectIdentityMember(expression, ref value);
        }

        if (_identityDetails.TryGetValue(expression.Detail, out var cached))
        {
            value = cached;
            return null;
        }

        var detail = plan.Model.Application.Identity!.Details.Single(detail => detail.Name == expression.Detail);
        if (detail.Source is not SemanticClaimIdentitySource source)
            return new SemanticUnsupported(world, SemanticExecutionCapability.ImplementationBody, "An identity detail requires a host implementation.");
        var claims = caller.Claims.Where(claim => StringComparer.OrdinalIgnoreCase.Equals(claim.Type, source.Claim))
            .Select(claim => claim.Value).Distinct(StringComparer.Ordinal).Take(2).ToArray();
        if (claims is [var text]) value = IdentityScalar(detail.Type, text);
        else if (claims.Length > 1) return Contract("An identity detail requires one claim value.");
        _identityDetails.Add(detail.Name, value);
        return null;
    }

    SemanticRejected? SelectIdentityMember(SemanticIdentityDetailExpression expression, ref SemanticValue value)
    {
        if (expression.Member is not { } member || value is SemanticNullValue) return null;
        if (value is not SemanticCompositeValue { Properties.IsDefault: false } row) return IdentityMappingFailure(expression, value);
        var detail = plan.Model.Application.Identity!.Details.Single(detail => detail.Name == expression.Detail);
        var declared = plan.ReadModels[detail.Type.Target].Properties;
        if (row.Properties.Any(property => declared.All(known => known.Id != property.TargetProperty)))
            return IdentityFailure($"The row supplied for identity detail '{detail.Name}' holds a property that its read model does not declare.");
        var matches = row.Properties.Where(property => property.TargetProperty == member).Take(2).ToArray();
        if (matches.Length > 1) return IdentityMappingFailure(expression, value);
        value = matches is [var match] ? match.Value ?? SemanticValue.Null : SemanticValue.Null;
        return null;
    }

    string IdentityDetailPath(SemanticIdentityDetailExpression expression)
    {
        if (expression.Member is not { } member) return expression.Detail;
        var detail = plan.Model.Application.Identity!.Details.Single(detail => detail.Name == expression.Detail);
        return $"{detail.Name}.{plan.ReadModels[detail.Type.Target].Properties.Single(property => property.Id == member).Name}";
    }

    SemanticRejected IdentityMappingFailure(SemanticIdentityDetailExpression detail, SemanticValue value)
    {
        var path = IdentityDetailPath(detail);
        var message = value is SemanticNullValue
            ? $"Identity detail '{path}' is absent for this caller."
            : $"Identity detail '{path}' is incompatible with the event property.";
        return IdentityFailure(message);
    }

    SemanticRejected IdentityFailure(string message) => new(world, SemanticRejectionCategory.Validation, null, message)
    {
        ValidationFailures = [new(message, SemanticValidationSeverity.Error)]
    };

    SemanticValue IdentityScalar(SemanticTypeReference type, string text)
    {
        var primitive = type.Kind == SemanticTypeReferenceKind.Concept
            ? plan.Model.Application.Concepts.Single(concept => concept.Id == type.Target).Primitive
            : type.Primitive;
        return primitive switch
        {
            SemanticPrimitiveType.Boolean when bool.TryParse(text, out var boolean) => SemanticValue.Boolean(boolean),
            SemanticPrimitiveType.WholeNumber or SemanticPrimitiveType.DecimalNumber
                when decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) => SemanticValue.Number(number),
            _ => SemanticValue.Text(text)
        };
    }
}
