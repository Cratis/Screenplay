// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_serializing_query_day_differences : Specification
{
    const string Compute = "\n        compute daysLate = days from dueOn to today";
    const string Source = """
        module Work
          feature Tasks
            slice StateView Browse
              readmodel Task
                name String key
                dueOn Date
              query Tasks => Task[]
        """;

    ExecutableSemanticModel _model;
    ExecutableSemanticModel _without;
    byte[] _bytes;
    string _text;

    void Because()
    {
        _model = query_filter_source.Compile(Source + Compute).Model;
        _without = query_filter_source.Compile(Source).Model;
        _bytes = SemanticModelSerializer.Serialize(_model);
        _text = Encoding.UTF8.GetString(_bytes);
    }

    [Fact] void should_select_the_version_that_carries_them() => _model.SemanticVersion.ShouldEqual(SemanticVersion.V91);

    [Fact] void should_leave_other_models_on_their_earlier_version() => (_without.SemanticVersion.Major < 90).ShouldBeTrue();

    [Fact] void should_write_today_as_an_explicit_clock() => _text.ShouldContain("\"to\":{\"clock\":\"today\"}");

    [Fact] void should_read_back_the_same_bytes() => SemanticModelSerializer.Serialize(SemanticModelSerializer.Deserialize(_bytes)).ShouldEqual(_bytes);

    [Fact]
    void should_refuse_them_under_an_earlier_version() =>
        Catch.Exception(() => ExecutableSemanticModel.Create(LanguageVersion.V89, SemanticVersion.V89, _model.Application)).ShouldBeOfExactType<InvalidSemanticContract>();

    [Fact]
    void should_refuse_the_version_without_them() =>
        Catch.Exception(() => ExecutableSemanticModel.Create(LanguageVersion.V91, SemanticVersion.V91, _without.Application)).Message.ShouldEqual("An ESM v91 model must use a computed query field.");

    [Theory]
    [InlineData("{}", "The computed query field date value must be either a property or a clock.")]
    [InlineData("{\"property\":\"$dueOn\",\"clock\":\"today\"}", "The computed query field date value must be either a property or a clock.")]
    [InlineData("{\"clock\":\"now\"}", "The computed query field clock value must be today.")]
    void should_refuse_a_malformed_date(string operand, string message)
    {
        var dueOn = query_day_differences.Property(_model.Application, "dueOn").ToString();
        var changed = _text.Replace("\"to\":{\"clock\":\"today\"}", $"\"to\":{operand.Replace("$dueOn", dueOn, StringComparison.Ordinal)}", StringComparison.Ordinal);
        Catch.Exception(() => SemanticModelSerializer.Deserialize(Encoding.UTF8.GetBytes(changed))).Message.ShouldEqual(message);
    }
}
