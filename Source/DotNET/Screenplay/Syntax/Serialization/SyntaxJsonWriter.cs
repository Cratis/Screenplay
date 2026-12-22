// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;

namespace Cratis.Screenplay.Syntax.Serialization;

internal static partial class SyntaxJsonWriter
{
    internal static Dictionary<string, object?> Write(SyntaxNode node, string path, int depth)
    {
        SyntaxJson.CheckDepth(depth, path);
        if (node is AuthorizeSyntax gate) node = GateForWire(gate, path, depth);
        ImplementationInvariants.Validate(node);
        ActionSubjectInvariants.Validate(node);
        var descriptor = SyntaxKinds.For(node.GetType());
        var result = new Dictionary<string, object?>(StringComparer.Ordinal) { ["kind"] = descriptor.Type.Name };
        foreach (var member in descriptor.Members)
        {
            var value = member.Property.GetValue(node);
            if (!(node is PolicyReferenceSyntax && member.Name == "mappings" && value is null) && !OmitMember(node, member, value))
            {
                result.Add(member.Name, WriteMember(member, value, $"{path}.{member.Name}", depth + 1));
            }
        }

        return result;
    }

    static AuthorizeSyntax GateForWire(AuthorizeSyntax gate, string path, int depth)
    {
        // The flat member carries the complete mapping list for a single reference.
        if (gate.Requirement is PolicyReferenceSyntax { Mappings: { } mappings } reference)
        {
            return gate with { Mappings = mappings, Requirement = reference with { Mappings = null } };
        }

        if (gate.Requirement is not LogicalPolicyRequirementSyntax || gate.Mappings?.Any() == true) return gate;
        var owned = false;
        var pending = new Stack<(PolicyRequirementSyntax Requirement, int Depth)>();
        pending.Push((gate.Requirement, depth + 1));
        while (pending.TryPop(out var current))
        {
            SyntaxJson.CheckDepth(current.Depth, path);
            if (current.Requirement is PolicyReferenceSyntax { Mappings: { } local })
            {
                if (local.Any()) return gate;
                owned = true;
            }
            else if (current.Requirement is LogicalPolicyRequirementSyntax logical)
            {
                pending.Push((logical.Right, current.Depth + 1));
                pending.Push((logical.Left, current.Depth + 1));
            }
        }

        return owned ? gate with { Requirement = WithoutReferenceMappings(gate.Requirement) } : gate;
    }

    static PolicyRequirementSyntax WithoutReferenceMappings(PolicyRequirementSyntax requirement) => requirement switch
    {
        PolicyReferenceSyntax reference => reference with { Mappings = null },
        LogicalPolicyRequirementSyntax logical => logical with
        {
            Left = WithoutReferenceMappings(logical.Left),
            Right = WithoutReferenceMappings(logical.Right)
        },
        _ => requirement
    };

    static object? WriteMember(SyntaxMember member, object? value, string path, int depth)
    {
        if (value is null)
        {
            if (!member.Nullable)
            {
                throw new InvalidSyntaxJson($"{path}: null is not permitted.");
            }

            return member.ElementType is not null ? Array.Empty<object>() : null;
        }

        if (member.ElementType is not null)
        {
            return ((IEnumerable)value).Cast<object?>()
                .Select((item, index) => WriteValue(item, member.ElementType, $"{path}[{index}]", depth))
                .ToArray();
        }

        return WriteValue(value, member.Type, path, depth);
    }

    static object WriteValue(object? value, Type type, string path, int depth)
    {
        if (value is null)
        {
            throw new InvalidSyntaxJson($"{path}: collection items cannot be null.");
        }

        return value is SyntaxNode node ? Write(node, path, depth) : SyntaxScalars.Write(value, type, path);
    }
}
