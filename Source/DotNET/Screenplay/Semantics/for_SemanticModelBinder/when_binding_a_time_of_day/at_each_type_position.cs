// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_a_time_of_day;

public class at_each_type_position : given.a_time_model
{
    static readonly SemanticTypeReference _time = SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Time);

    public static TheoryData<object> Positions => new()
    {
        new SemanticPolicyInput("at", _time),
        new SemanticProvidedValue("at", null!) { Type = _time },
        new SemanticPerformedQueryArgument("at", default, _time, false),
        new SemanticAbilityField("at", _time),
        new SemanticGraphProperty("at", _time, false),
        new SemanticIdentityDetail("at", _time, null!),
        System.Collections.Immutable.ImmutableArray.Create(new SemanticStreamIdPart("at", SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Time, true, true)))
    };

    [Theory]
    [MemberData(nameof(Positions))]
    public void should_find_the_primitive(object position) => EsmSchemaV86Support.UsesTimeOfDay(position).ShouldBeTrue();

    [Theory]
    [InlineData("Time", "")]
    [InlineData("OpeningHour", "concept OpeningHour : Time")]
    [InlineData("String", "type Hours\n  opens Time")]
    [InlineData("String", "trigger Startup\n  at Time")]
    public void should_select_v86(string type, string declaration)
    {
        var result = Bind(Model(type, declaration));

        result.Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V86);
    }

    [Fact] void should_not_select_v86_for_an_instant() => Bind(Model("DateTime")).Value!.Model.SemanticVersion.ShouldNotEqual(SemanticVersion.V86);

    [Fact]
    void should_refuse_the_primitive_below_v86()
    {
        var model = Bind(Model("Time")).Value!.Model;

        var error = Catch.Exception(() => ExecutableSemanticModel.Create(LanguageVersion.V85, SemanticVersion.V85, model.Application));

        error.ShouldBeOfExactType<InvalidSemanticContract>();
    }
}
