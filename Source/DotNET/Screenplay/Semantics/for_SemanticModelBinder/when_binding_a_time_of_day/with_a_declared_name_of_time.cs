// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_a_time_of_day;

public class with_a_declared_name_of_time : given.a_time_model
{
    [Theory]
    [InlineData("concept {0} : String")]
    [InlineData("type {0}\n  value String")]
    [InlineData("import External.{0}")]
    public void should_bind_as_any_other_name_does(string declaration)
    {
        var declared = Bind(Model("Time", string.Format(declaration, "Time")));
        var other = Bind(Model("Moment", string.Format(declaration, "Moment")));

        declared.Success.ShouldEqual(other.Success);
        declared.Value?.Model.SemanticVersion.ShouldEqual(other.Value!.Model.SemanticVersion);
    }

    [Fact]
    void should_keep_a_declared_concept_as_the_type()
    {
        var model = Bind(Model("Time", "concept Time : String")).Value!.Model;

        OpensAt(model).Type.Kind.ShouldEqual(SemanticTypeReferenceKind.Concept);
        model.SemanticVersion.ShouldNotEqual(SemanticVersion.V86);
        System.Text.Encoding.UTF8.GetString(SemanticModelSerializer.Serialize(model)).ShouldNotContain("\"time\"");
    }

    [Fact]
    void should_keep_a_concept_declared_in_another_file()
    {
        var workspace = ScreenplayWorkspace.Create("Booking",
            [
                WorkspaceDocument.Create("concepts", PortablePlayPath.Parse("concepts.play"), "concept Time : String"u8.ToArray()),
                WorkspaceDocument.Create("model", PortablePlayPath.Parse("model.play"), System.Text.Encoding.UTF8.GetBytes(Model("Time")))
            ],
            SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Booking")));

        var model = workspace.Compilation.Value!.Model;

        OpensAt(model).Type.Kind.ShouldEqual(SemanticTypeReferenceKind.Concept);
        model.SemanticVersion.ShouldNotEqual(SemanticVersion.V86);
    }
}
