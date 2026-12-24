// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

internal static partial class SemanticModelRead
{
    internal static SemanticCaller Caller(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "caller");
        var seen = NewSeen();
        bool? authenticated = null;
        string? id = null;
        string? userName = null;
        ImmutableArray<string> roles = default;
        ImmutableArray<SemanticCallerClaim> claims = default;
        while (NextProperty(ref reader, seen, "caller") is { } property)
        {
            switch (property)
            {
                case "authenticated": authenticated = Boolean(ref reader, property); break;
                case "id": id = String(ref reader, property); break;
                case "userName" when schemaVersion >= LanguageVersion.V83.Major: userName = String(ref reader, property); break;
                case "roles": roles = StringArray(ref reader, property); break;
                case "claims": claims = Array(ref reader, CallerClaim, property); break;
                default: throw Unknown(property, "caller");
            }
        }
        Required(authenticated is not null && !roles.IsDefault && !claims.IsDefault, "caller");
        return new(authenticated!.Value, roles, claims) { Id = id, UserName = userName };
    }

    internal static SemanticCallerClaim CallerClaim(ref Utf8JsonReader reader)
    {
        Object(ref reader, "caller claim");
        var seen = NewSeen();
        string? type = null, value = null;
        while (NextProperty(ref reader, seen, "caller claim") is { } property)
        {
            switch (property)
            {
                case "type": type = String(ref reader, property); break;
                case "value": value = String(ref reader, property); break;
                default: throw Unknown(property, "caller claim");
            }
        }
        Required(type is not null && value is not null, "caller claim");
        return new(type!, value!);
    }

    internal static SemanticPolicy Policy(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "policy");
        var seen = NewSeen();
        string? name = null;
        SemanticPolicyCondition? condition = null;
        string? requirementId = null;
        var reads = ImmutableArray<SemanticPolicyRead>.Empty;
        var inputs = ImmutableArray<SemanticPolicyInput>.Empty;
        while (NextProperty(ref reader, seen, "policy") is { } property)
        {
            switch (property)
            {
                case "name": name = String(ref reader, property); break;
                case "reads": reads = Array(ref reader, PolicyRead, property); break;
                case "inputs": inputs = Array(ref reader, PolicyInput, property); break;
                case "condition": RequiredToken(ref reader, JsonTokenType.StartObject, property); condition = PolicyCondition(ref reader, schemaVersion); break;
                case "requirementId": requirementId = String(ref reader, property); break;
                default: throw Unknown(property, "policy");
            }
        }
        Required(name is not null && condition is not null && (condition is SemanticOpaquePolicyCondition) == (requirementId is not null), "policy");
        return new(name!, condition is SemanticOpaquePolicyCondition ? new SemanticOpaquePolicyCondition(requirementId!) : condition!) { Reads = reads, Inputs = inputs };
    }

    internal static SemanticPolicyInput PolicyInput(ref Utf8JsonReader reader)
    {
        Object(ref reader, "policy input");
        var seen = NewSeen();
        string? name = null;
        SemanticTypeReference? type = null;
        while (NextProperty(ref reader, seen, "policy input") is { } property)
        {
            switch (property)
            {
                case "name": name = String(ref reader, property); break;
                case "type": RequiredToken(ref reader, JsonTokenType.StartObject, property); type = TypeReference(ref reader); break;
                default: throw Unknown(property, "policy input");
            }
        }
        Required(name is not null && type is not null, "policy input");
        return new(name!, type!);
    }

    internal static SemanticPolicyInputMapping PolicyInputMapping(ref Utf8JsonReader reader)
    {
        Object(ref reader, "policy input mapping");
        var seen = NewSeen();
        string? input = null, mapped = null;
        while (NextProperty(ref reader, seen, "policy input mapping") is { } property)
        {
            switch (property)
            {
                case "input": input = String(ref reader, property); break;
                case "property": mapped = String(ref reader, property); break;
                default: throw Unknown(property, "policy input mapping");
            }
        }
        Required(input is not null && mapped is not null, "policy input mapping");
        return new(input!, mapped!);
    }

    internal static SemanticPolicyRead PolicyRead(ref Utf8JsonReader reader)
    {
        Object(ref reader, "policy read");
        var seen = NewSeen();
        string? name = null, by = null;
        SemanticId readModel = default;
        while (NextProperty(ref reader, seen, "policy read") is { } property)
        {
            switch (property)
            {
                case "name": name = String(ref reader, property); break;
                case "readModel": readModel = Identifier(ref reader, property); break;
                case "by": by = String(ref reader, property); break;
                default: throw Unknown(property, "policy read");
            }
        }
        Required(name is not null && by is not null && readModel.IsSet, "policy read");
        return new(name!, readModel, by!);
    }

    internal static SemanticPolicyCondition PolicyCondition(ref Utf8JsonReader reader, uint schemaVersion, bool allowOpaque = true)
    {
        Object(ref reader, "policy condition");
        var seen = NewSeen();
        string? kind = null, role = null, group = null, claim = null, targetKind = null, value = null, op = null;
        SemanticPolicyCondition? left = null, right = null, operand = null;
        SemanticCondition? state = null;
        while (NextProperty(ref reader, seen, "policy condition") is { } property)
        {
            switch (property)
            {
                case "kind": kind = String(ref reader, property); break;
                case "condition": RequiredToken(ref reader, JsonTokenType.StartObject, property); state = StateCondition(ref reader, schemaVersion); break;
                case "role": role = String(ref reader, property); break;
                case "group" when schemaVersion >= LanguageVersion.V80.Major: group = String(ref reader, property); break;
                case "claim": claim = String(ref reader, property); break;
                case "targetKind": targetKind = String(ref reader, property); break;
                case "value": value = String(ref reader, property); break;
                case "operator": op = String(ref reader, property); break;
                case "left": RequiredToken(ref reader, JsonTokenType.StartObject, property); left = PolicyCondition(ref reader, schemaVersion, false); break;
                case "right": RequiredToken(ref reader, JsonTokenType.StartObject, property); right = PolicyCondition(ref reader, schemaVersion, false); break;
                case "operand": RequiredToken(ref reader, JsonTokenType.StartObject, property); operand = PolicyCondition(ref reader, schemaVersion, false); break;
                default: throw Unknown(property, "policy condition");
            }
        }
        if (kind == "group")
        {
            Required(seen.SetEquals(["kind", "group"]) && group is not null, "group policy condition");
            return new SemanticGroupCondition(group!);
        }
        if (group is not null) throw Unknown("group", "policy condition");

        if (kind == "not")
        {
            Required(seen.SetEquals(["kind", "operand"]) && operand is not null, "negated policy condition");
            return new SemanticNotPolicyCondition(operand!);
        }
        if (kind == "state")
        {
            Required(seen.SetEquals(["kind", "condition"]) && state is not null, "state policy condition");
            return new SemanticStatePolicyCondition(state!);
        }
        if (seen.Contains("operand") || seen.Contains("condition")) throw Unknown(seen.Contains("operand") ? "operand" : "condition", "policy condition");

        return kind switch
        {
            "opaque" when allowOpaque && role is null && claim is null && targetKind is null && value is null && op is null && left is null && right is null => new SemanticOpaquePolicyCondition(string.Empty),
            "anonymous" when role is null && claim is null && targetKind is null && value is null && op is null && left is null && right is null => new SemanticAnonymousCondition(),
            "authenticated" when role is null && claim is null && targetKind is null && value is null && op is null && left is null && right is null => new SemanticAuthenticatedCondition(),
            "role" when role is not null && claim is null && targetKind is null && value is null && op is null && left is null && right is null => new SemanticRoleCondition(role),
            "claim" when claim is not null && role is null && op is null && left is null && right is null &&
                ((targetKind == "subject" && value is null) || ((targetKind == "artifact" || targetKind == "literal") && value is not null)) =>
                new SemanticClaimCondition(claim, targetKind switch { "subject" => SemanticClaimTargetKind.Subject, "artifact" => SemanticClaimTargetKind.Artifact, _ => SemanticClaimTargetKind.Literal }, value),
            "logical" when (op == "and" || op == "or") && left is not null && right is not null && role is null && claim is null && targetKind is null && value is null =>
                new SemanticLogicalPolicyCondition(left, op == "and" ? SemanticLogicalOperator.And : SemanticLogicalOperator.Or, right),
            _ => throw Malformed("policy condition", "one exact policy condition variant")
        };
    }

    internal static SemanticAuthorization Authorization(ref Utf8JsonReader reader)
    {
        Object(ref reader, "authorization");
        var seen = NewSeen();
        string? kind = null, name = null, op = null;
        SemanticAuthorization? left = null, right = null;
        var mappings = ImmutableArray<SemanticPolicyInputMapping>.Empty;
        while (NextProperty(ref reader, seen, "authorization") is { } property)
        {
            switch (property)
            {
                case "kind": kind = String(ref reader, property); break;
                case "name": name = String(ref reader, property); break;
                case "operator": op = String(ref reader, property); break;
                case "left": RequiredToken(ref reader, JsonTokenType.StartObject, property); left = Authorization(ref reader); break;
                case "right": RequiredToken(ref reader, JsonTokenType.StartObject, property); right = Authorization(ref reader); break;
                case "mappings": mappings = Array(ref reader, PolicyInputMapping, property); break;
                default: throw Unknown(property, "authorization");
            }
        }
        return kind switch
        {
            "policy" when name is not null && op is null && left is null && right is null => new SemanticPolicyReference(name) { Mappings = mappings },
            "logical" when name is null && (op == "and" || op == "or") && left is not null && right is not null =>
                new SemanticLogicalAuthorization(left, op == "and" ? SemanticLogicalOperator.And : SemanticLogicalOperator.Or, right),
            _ => throw Malformed("authorization", "a policy reference or logical authorization")
        };
    }

    // Presence tests belong to command productions, so v88 does not open them here.
    static SemanticCondition StateCondition(ref Utf8JsonReader reader, uint schemaVersion)
    {
        var condition = Condition(ref reader, StateConditionVersion(schemaVersion));
        return schemaVersion < EsmSchemaV88Support.Language.Major || !SemanticPresence.ComparesNull(condition)
            ? condition
            : throw new InvalidSemanticContract("A policy state condition cannot compare with null.");
    }

    // Versions up to v86 read a policy state condition as v49 did, so no later condition form becomes readable in them.
    static uint StateConditionVersion(uint schemaVersion) =>
        schemaVersion >= LanguageVersion.V87.Major ? schemaVersion : LanguageVersion.V49.Major;
}
