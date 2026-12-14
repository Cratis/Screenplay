// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

/// <summary>
/// Writes the audiences, availabilities, availability gates and provided values of ESM v53.
/// </summary>
public static partial class SemanticModelCanonicalJson
{
    static void WriteAvailable(Utf8JsonWriter writer, ImmutableArray<SemanticAvailabilityRequirement> gates, SemanticVersion version)
    {
        if (gates.IsDefaultOrEmpty) return;
        RequireV53(version, "Availability gates");
        WriteArray(writer, "available", gates, WriteAvailabilityRequirement);
    }

    static void WriteProvides(Utf8JsonWriter writer, ImmutableArray<SemanticProvidedValue> provides, SemanticVersion version)
    {
        if (provides.IsDefaultOrEmpty) return;
        RequireV53(version, "Provided values");
        WriteArray(writer, "provides", provides, (output, provided) => WriteProvidedValue(output, provided, version));
    }

    static void WriteAudiencesAndAvailabilities(Utf8JsonWriter writer, SemanticApplication application, SemanticVersion version)
    {
        if (!application.Audiences.IsDefaultOrEmpty)
        {
            RequireV53(version, "Audiences");
            WriteArray(writer, "audiences", application.Audiences.OrderBy(_ => _.Name, StringComparer.Ordinal), WriteAudience);
        }

        if (!application.Availabilities.IsDefaultOrEmpty)
        {
            RequireV53(version, "Availabilities");
            WriteArray(writer, "availabilities", application.Availabilities.OrderBy(_ => _.Name, StringComparer.Ordinal), WriteAvailability);
        }

        WriteProvides(writer, application.Provides, version);
        WriteRehearsals(writer, application, version);
        WriteRoles(writer, application, version);
        WriteGroups(writer, application, version);
    }

    static void WriteGroups(Utf8JsonWriter writer, SemanticApplication application, SemanticVersion version)
    {
        if (application.Groups.IsDefaultOrEmpty) return;
        if (!version.IsAtLeast(SemanticVersion.V80)) throw new InvalidSemanticContract("Group declarations require ESM v80 or later.");
        WriteArray(writer, "groups", application.Groups.OrderBy(group => group.Name, StringComparer.Ordinal), (output, group) =>
        {
            output.WriteStartObject();
            CanonicalJson.WriteString(output, "name", group.Name);
            if (group.Description is not null) CanonicalJson.WriteString(output, "description", group.Description);
            output.WriteEndObject();
        });
    }

    static void WriteRoles(Utf8JsonWriter writer, SemanticApplication application, SemanticVersion version)
    {
        if (application.Roles.IsDefaultOrEmpty) return;
        if (!version.IsAtLeast(SemanticVersion.V78)) throw new InvalidSemanticContract("Role declarations require ESM v78 or later.");
        WriteArray(writer, "roles", application.Roles.OrderBy(_ => _.Name, StringComparer.Ordinal), WriteRole);
    }

    static void WriteRole(Utf8JsonWriter writer, SemanticRole role)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "name", role.Name);
        if (role.Description is not null) CanonicalJson.WriteString(writer, "description", role.Description);
        WriteArray(writer, "carries", role.Carries, CanonicalJson.WriteStringValue);
        writer.WriteBoolean("operatorOnly", role.OperatorOnly);
        writer.WriteEndObject();
    }

    static void WriteRehearsals(Utf8JsonWriter writer, SemanticApplication application, SemanticVersion version)
    {
        if (application.Rehearsals.IsDefaultOrEmpty) return;
        if (!version.IsAtLeast(SemanticVersion.V74)) throw new InvalidSemanticContract("Rehearsals require ESM v74 or later.");
        WriteArray(writer, "rehearsals", application.Rehearsals.OrderBy(_ => _.Name, StringComparer.Ordinal), (output, rehearsal) => WriteRehearsal(output, rehearsal, version));
    }

    static void WriteRehearsal(Utf8JsonWriter writer, SemanticRehearsal rehearsal, SemanticVersion version)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "name", rehearsal.Name);
        if (rehearsal.Description is not null) CanonicalJson.WriteString(writer, "description", rehearsal.Description);
        WriteRehearsalAccess(writer, rehearsal, version);
        WriteArray(writer, "grants", rehearsal.Grants, CanonicalJson.WriteStringValue);
        WriteArray(writer, "suspends", rehearsal.Suspends, CanonicalJson.WriteStringValue);
        writer.WriteEndObject();
    }

    static void WriteRehearsalAccess(Utf8JsonWriter writer, SemanticRehearsal rehearsal, SemanticVersion version)
    {
        if (!SemanticModelValidator.UsesRehearsalAccess(rehearsal)) return;
        if (!version.IsAtLeast(SemanticVersion.V77)) throw new InvalidSemanticContract("Rehearsal access requires ESM v77 or later.");
        if (!rehearsal.Availability.IsDefaultOrEmpty) WriteArray(writer, "available", rehearsal.Availability, WriteAvailabilityRequirement);
        if (rehearsal.Policy is not null) CanonicalJson.WriteString(writer, "policy", rehearsal.Policy);
        if (rehearsal.Overrides is not { } overrides) return;
        writer.WritePropertyName("overrides");
        writer.WriteStartObject();
        writer.WriteString("permission", overrides.Permission == SemanticAvailabilityOverridePermission.Widen ? "widen" : "narrow");
        WriteArray(writer, "available", overrides.Availability, WriteAvailabilityRequirement);
        if (overrides.Policy is not null) CanonicalJson.WriteString(writer, "policy", overrides.Policy);
        writer.WriteEndObject();
    }

    static void RequireV53(SemanticVersion version, string what)
    {
        if (version.Major < 53) throw new InvalidSemanticContract($"{what} require ESM v53 or later.");
    }

    static void WriteAudience(Utf8JsonWriter writer, SemanticAudience audience)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "name", audience.Name);
        writer.WriteEndObject();
    }

    static void WriteAvailability(Utf8JsonWriter writer, SemanticAvailability availability)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "name", availability.Name);
        WriteArray(writer, "requirements", availability.Requirements, WriteAvailabilityRequirement);
        writer.WriteEndObject();
    }

    static void WriteAvailabilityRequirement(Utf8JsonWriter writer, SemanticAvailabilityRequirement requirement)
    {
        writer.WriteStartObject();
        switch (requirement)
        {
            case SemanticAudienceRequirement audience:
                writer.WriteString("kind", "audience");
                CanonicalJson.WriteString(writer, "audience", audience.Audience);
                if (audience.Negated) writer.WriteBoolean("negated", true);
                break;
            case SemanticAvailabilityReference reference:
                writer.WriteString("kind", "availability");
                CanonicalJson.WriteString(writer, "availability", reference.Availability);
                break;
            case SemanticConditionRequirement condition:
                writer.WriteString("kind", "condition");
                writer.WritePropertyName("condition");
                WriteAvailabilityCondition(writer, condition.Condition);
                break;
            case SemanticLogicalAvailability logical:
                writer.WriteString("kind", "logical");
                writer.WriteString("operator", LogicalName(logical.Operator));
                writer.WritePropertyName("left");
                WriteAvailabilityRequirement(writer, logical.Left);
                writer.WritePropertyName("right");
                WriteAvailabilityRequirement(writer, logical.Right);
                break;
            default: throw new InvalidSemanticContract("Unknown availability requirement.");
        }

        writer.WriteEndObject();
    }

    static void WriteAvailabilityCondition(Utf8JsonWriter writer, SemanticAvailabilityCondition condition)
    {
        writer.WriteStartObject();
        switch (condition)
        {
            case SemanticAvailabilityComparison comparison:
                writer.WriteString("kind", "comparison");
                CanonicalJson.WriteString(writer, "path", comparison.Path);
                writer.WriteString("operator", ComparisonName(comparison.Operator));
                writer.WritePropertyName("operand");
                WriteContextOperand(writer, comparison.Operand);
                break;
            case SemanticLogicalAvailabilityCondition logical:
                writer.WriteString("kind", LogicalName(logical.Operator));
                writer.WritePropertyName("left");
                WriteAvailabilityCondition(writer, logical.Left);
                writer.WritePropertyName("right");
                WriteAvailabilityCondition(writer, logical.Right);
                break;
            default: throw new InvalidSemanticContract("Unknown availability condition.");
        }

        writer.WriteEndObject();
    }

    static void WriteContextOperand(Utf8JsonWriter writer, SemanticContextOperand operand)
    {
        writer.WriteStartObject();
        if (operand.Path is not null) CanonicalJson.WriteString(writer, "path", operand.Path);
        if (operand.Value is not null)
        {
            writer.WritePropertyName("value");
            WriteValue(writer, operand.Value);
        }

        writer.WriteEndObject();
    }

    static void WriteProvidedValue(Utf8JsonWriter writer, SemanticProvidedValue provided, SemanticVersion version)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "name", provided.Name);
        if (provided.Type is not null)
        {
            writer.WritePropertyName("type");
            WriteTypeReference(writer, provided.Type);
        }

        if (provided.ReadModel is { } readModel) writer.WriteString("readModel", readModel.ToString());
        if (provided.Optional) writer.WriteBoolean("optional", true);
        if (provided.Collection) writer.WriteBoolean("collection", true);
        writer.WritePropertyName("source");
        writer.WriteStartObject();
        switch (provided.Source)
        {
            case SemanticQueryProvideSource query:
                writer.WriteString("kind", "query");
                writer.WriteString("query", query.Query.ToString());
                if (!query.By.IsDefaultOrEmpty) WriteArray(writer, "by", query.By, WriteContextOperand);
                break;
            case SemanticHostProvideSource:
                writer.WriteString("kind", "host");
                break;
            case SemanticValueProvideSource value:
                writer.WriteString("kind", "value");
                writer.WritePropertyName("value");
                WriteContextOperand(writer, value.Value);
                break;
            case SemanticCodeProvideSource code:
                if (version.Major < 57) throw new InvalidSemanticContract("A provided value computed by a file or a code block requires ESM v57 or later.");
                writer.WriteString("kind", "code");
                CanonicalJson.WriteString(writer, "requirementId", code.Implementation);
                break;
            default: throw new InvalidSemanticContract("Unknown provided value source.");
        }

        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    static string LogicalName(SemanticLogicalOperator @operator) => @operator switch
    {
        SemanticLogicalOperator.And => "and",
        SemanticLogicalOperator.Or => "or",
        _ => throw new InvalidSemanticContract("Unknown logical operator.")
    };

    static string ComparisonName(SemanticComparisonOperator @operator) => @operator switch
    {
        SemanticComparisonOperator.Equal => "==",
        SemanticComparisonOperator.NotEqual => "!=",
        SemanticComparisonOperator.GreaterThan => ">",
        SemanticComparisonOperator.GreaterThanOrEqual => ">=",
        SemanticComparisonOperator.LessThan => "<",
        SemanticComparisonOperator.LessThanOrEqual => "<=",
        _ => throw new InvalidSemanticContract("An availability condition compares with ==, !=, >, >=, < or <=.")
    };
}
