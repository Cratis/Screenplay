// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring.when_changing_a_property;

public class with_a_property_named_like_an_identity_detail_member : given.an_identity_member_workspace
{
    [Theory]
    [InlineData("Project")]
    [InlineData("Register")]
    void should_accept_the_rename(string owner) => Rename(owner).Conflicts.ShouldBeEmpty();

    [Theory]
    [InlineData("Project", "projectId,label")]
    [InlineData("Register", "id,label")]
    void should_rename_the_target_property(string owner, string properties) =>
        string.Join(',', PropertyNames(Rename(owner).Workspace!, owner)).ShouldEqual(properties);

    [Theory]
    [InlineData("Project")]
    [InlineData("Register")]
    void should_keep_the_identity_read(string owner) => Text(owner).ShouldContain("= $identity.office.name");

    [Theory]
    [InlineData("Project")]
    [InlineData("Register")]
    void should_still_compile(string owner) => Rename(owner).Workspace!.Compilation.Success.ShouldBeTrue();

    [Fact] void should_rewrite_the_command_property_source() => Text("Register").ShouldContain("= label");
    [Fact] void should_keep_the_command_property_source_for_another_owner() => Text("Project").ShouldContain("= name");

    WorkspaceAuthoringResult Rename(string owner) => Workspace.ProposeProperty(Request(owner));

    string Text(string owner) => Rename(owner).Workspace!.Documents.Single().Text;

    static IEnumerable<string> PropertyNames(ScreenplayWorkspace workspace, string owner)
    {
        var index = WorkspaceSyntaxIndex.Create(workspace);
        return index.Entries.Where(entry => entry.Node is PropertySyntax && entry.Parent is { } parent && WorkspaceReferenceBindings.Name(index.Find(parent)!.Node) == owner)
            .Select(entry => ((PropertySyntax)entry.Node).Name);
    }
}
