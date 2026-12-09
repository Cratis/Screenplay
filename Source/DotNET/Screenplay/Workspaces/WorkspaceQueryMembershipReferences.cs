// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces;

static class WorkspaceQueryMembershipReferences
{
    internal static IEnumerable<WorkspaceSyntaxEntry> Uses(WorkspaceSyntaxIndex index, WorkspaceReferenceBindings declarations, string type, string name)
    {
        foreach (var entry in index.Entries)
        {
            if (entry.Node is not ComparisonConditionSyntax { Operator: ComparisonOperator.Contains, LeftExpression: null } comparison ||
                comparison.Left.Split('.') is not [var collection, var member])
            {
                continue;
            }

            var parents = WorkspaceReferenceMembers.Parents(entry, index).ToArray();
            if (!parents.Any(parent => parent.Node is QueryParameterSyntax { Matching: not null }) ||
                parents.FirstOrDefault(parent => parent.Node is QuerySyntax) is not { } query)
            {
                continue;
            }

            var view = declarations.Bindings.FirstOrDefault(binding => binding.Reference.Domain == WorkspaceReferenceDomain.View &&
                binding.Reference.Entry.Parent == query.Handle)?.Target?.Entry?.Node as ReadModelSyntax;
            var property = view?.Properties.SingleOrDefault(property => property.Name == collection && property.Type.IsCollection);
            if (property?.Type.Name == type && member == name) yield return entry;
        }
    }
}
