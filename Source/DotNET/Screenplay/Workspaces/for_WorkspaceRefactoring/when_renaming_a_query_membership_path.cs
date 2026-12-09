// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution.for_SemanticQueryRun;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_a_query_membership_path : given.a_refactoring_workspace
{
    [Theory]
    [InlineData("labels", "taskLabels", "taskLabels.label")]
    [InlineData("label", "title", "labels.title")]
    void should_rename_only_the_bound_path_segment(string original, string renamed, string path)
    {
        var source = when_filtering_by_child_collection_membership.Source.Replace("FILTER", "matching labels.label contains label", StringComparison.Ordinal);
        Workspace = ScreenplayWorkspace.Create("Tasks", [Document("tasks", "tasks.play", source)], SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Tasks")));

        var result = original == "label"
            ? Workspace.ProposeRename(Rename<PropertySyntax>(original, renamed))
            : Workspace.ProposeProperty(new()
            {
                ExpectedRevision = Workspace.Revision,
                ExpectedCatalogRevision = Workspace.IdentityCatalog.Revision,
                Target = WorkspaceSyntaxIndex.Create(Workspace).Entries.Single(entry => entry.Node is PropertySyntax property && property.Name == original).Handle,
                ExpectedName = original,
                Action = "rename",
                NewName = renamed
            });

        Assert.True(result.Accepted, string.Join("; ", result.Conflicts.Select(conflict => conflict.Message)));
        var document = result.Workspace.Documents.Single();
        var catalog = result.Workspace.IdentityCatalog;
        var sourceDocument = SemanticSourceDocument.Create(document.Id, "tasks", document.Path.Value, document.Text);
        var compiled = new SemanticModelCompiler().Compile("Tasks", SemanticDocumentSet.Create([sourceDocument], catalog));
        Assert.True(compiled.Success, string.Join('\n', compiled.Diagnostics.Select(diagnostic => diagnostic.Message)));
        var match = Assert.IsType<ComparisonConditionSyntax>(WorkspaceSyntaxIndex.Create(result.Workspace).Entries.Single(entry => entry.Node is ComparisonConditionSyntax).Node);
        match.Left.ShouldEqual(path);
        Assert.IsType<PathExpressionSyntax>(match.Right).Path.ShouldEqual("label");
    }
}
