// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_PropertyOrder;

public class when_recording_declared_order : Specification
{
    const string Original = "        name String key\n        dueOn Date";
    const string Reversed = "        dueOn Date\n        name String key";
    ExecutableSemanticModel _original;
    ExecutableSemanticModel _reversed;
    ExecutableSemanticModel _without;
    ExecutableSemanticModel _reversedWithout;

    void Because()
    {
        var reversed = property_order_source.Source.Replace(Original, Reversed, StringComparison.Ordinal);
        _original = property_order_source.Compile(property_order_source.Source).Model;
        _reversed = property_order_source.Compile(reversed).Model;
        _without = property_order_source.Compile(property_order_source.Source, record: false).Model;
        _reversedWithout = property_order_source.Compile(reversed, record: false).Model;
    }

    [Fact]
    void should_record_both_declarations_even_when_the_order_matches_identity_order()
    {
        _original.SemanticVersion.ShouldEqual(SemanticVersion.V94);
        _original.LanguageVersion.ShouldEqual(LanguageVersion.V94);
        OrderOf(_original, "Task").ShouldEqual(["name", "dueOn"]);
        OrderOf(_original, "Label").ShouldEqual(["name"]);
        OrderOf(_reversed, "Task").ShouldEqual(["dueOn", "name"]);
        _original.Revision.ShouldNotEqual(_reversed.Revision);
        property_order_source.Slices(_original).SelectMany(slice => slice.Queries).Single(query => query.Name == "Tasks").ComputedFields.ShouldNotBeEmpty();
    }

    [Fact]
    void should_keep_the_previous_version_revision_and_bytes_when_off()
    {
        var defaultModel = new SemanticModelCompiler().Compile(property_order_source.Name, property_order_source.Documents(property_order_source.Source)).Value!.Model;
        _without.SemanticVersion.ShouldEqual(SemanticVersion.V91);
        _without.Revision.ShouldEqual(defaultModel.Revision);
        _without.Revision.ShouldEqual(_reversedWithout.Revision);
        SemanticModelSerializer.Serialize(_without).ShouldEqual(SemanticModelSerializer.Serialize(defaultModel));
        SemanticModelSerializer.Serialize(_without).ShouldEqual(SemanticModelSerializer.Serialize(_reversedWithout));
        OrderOf(_without, "Task").ShouldBeEmpty();
    }

    [Fact]
    void should_round_trip_recorded_orders_in_the_model_and_in_an_excerpt()
    {
        var bytes = SemanticModelSerializer.Serialize(_original);
        var model = SemanticModelSerializer.Deserialize(bytes);
        SemanticModelSerializer.Serialize(model).ShouldEqual(bytes);
        var admitted = UnknownPreservingSemanticModelReader.Read(bytes, new(94, 0, 0));
        admitted.CopyBytes().ShouldEqual(bytes);
        admitted.Unknowns.ShouldBeEmpty();
        OrderOf(admitted.Model, "Task").ShouldEqual(["name", "dueOn"]);
        OrderOf(model, "Task").ShouldEqual(["name", "dueOn"]);
        OrderOf(model, "Label").ShouldEqual(["name"]);
        var excerpt = ExecutableSemanticModelScope.Select(model, "Work.Tasks.Labels");
        var read = SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(excerpt));
        read.SemanticVersion.ShouldEqual(SemanticVersion.V94);
        OrderOf(read, "Label").ShouldEqual(["name"]);
    }

    static IEnumerable<string> OrderOf(ExecutableSemanticModel model, string name) =>
        property_order_source.DeclaredNames(property_order_source.Slices(model).SelectMany(slice => slice.ReadModels).Single(readModel => readModel.Name == name));
}
