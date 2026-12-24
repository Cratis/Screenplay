// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_presence_tests.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_gating_presence_tests : Specification
{
    const string AnyIdentifier = "sem1:654fdab5700898ad24d2ad4c8cbaa6a8003c1c64ad49b3c6ea8b5c9bc2da0c3f";

    // Uses the v87 caller user name too, so a refusal at v87 cannot come from a missing v87 feature.
    const string CallerPolicy =
        """

            slice StateView Notes
              readmodel Item
                itemId String key
                holder String
              event ItemLent
                holder String
              projection BuildItem => Item
                from ItemLent
                  itemId = $eventSourceId
                  holder = holder
              query LentItem => Item optional
                by itemId String
                authorize HeldByCaller
        policy HeldByCaller
          reads Item as row by itemId
          require authenticated and row.holder == $identity.userName
        """;

    static readonly SemanticConditionOperand _null = new(default, SemanticValue.Null);

    public static TheoryData<string, Func<SemanticCommand, SemanticComparison>> RefusedComparisons => new()
    {
        { "ordering", command => Test(command, "note") with { Operator = SemanticComparisonOperator.GreaterThan } },
        { "text operator", command => Test(command, "note") with { Operator = SemanticComparisonOperator.Contains } },
        { "required property", command => Test(command, "status") },
        { "unknown property", command => Test(command, "note") with { Left = new(SemanticId.Parse(AnyIdentifier), null) } },
        { "null on the left", command => new(_null, SemanticComparisonOperator.NotEqual, Operand(command, "note")) },
        { "null on both sides", _ => new(_null, SemanticComparisonOperator.NotEqual, _null) },
        { "read", command => Test(command, "note") with { Left = Operand(command, "note") with { Read = "item" } } },
        { "date of", command => Test(command, "note") with { Left = Operand(command, "note") with { DateOf = true } } },
        { "clock", command => Test(command, "note") with { Left = new(default, null) { Clock = new(SemanticClockKind.Today, 0, SemanticClockUnit.Day) } } },
        { "arithmetic", command => Test(command, "note") with { Left = new(default, null) { Arithmetic = [new(1, Operand(command, "note")), new(1, Operand(command, "status"))] } } },
        { "null with a clock", command => Test(command, "note") with { Right = _null with { Clock = new(SemanticClockKind.Today, 0, SemanticClockUnit.Day) } } }
    };

    [Theory]
    [InlineData("note != null")]
    [InlineData("note == null")]
    [InlineData("note != null and status == \"sent\"")]
    [InlineData("status == \"sent\" and note != null")]
    [InlineData("note != null or status == \"sent\"")]
    [InlineData("status == \"sent\" or note != null")]
    void should_round_trip(string condition)
    {
        var model = a_presence_source.Compile(a_presence_source.Create(condition, target: "String optional"));
        var bytes = SemanticModelSerializer.Serialize(model);
        var read = SemanticModelSerializer.Deserialize(bytes);
        a_presence_source.Command(read).Produces.Single().When.ShouldEqual(a_presence_source.Command(model).Produces.Single().When);
        SemanticModelSerializer.Serialize(read).ShouldEqual(bytes);
        UnknownPreservingSemanticModelReader.Read(bytes, new EsmAdmissionRange(88, 0, 0)).CopyBytes().ShouldEqual(bytes);
    }

    [Fact]
    void should_refuse_a_presence_test_below_v88()
    {
        var withoutTest = a_presence_source.Compile(a_presence_source.Create("status == \"sent\"", target: "String optional") + CallerPolicy);
        withoutTest.SemanticVersion.ShouldEqual(SemanticVersion.V87);

        var model = a_presence_source.Compile(a_presence_source.Create(target: "String optional") + CallerPolicy);
        var bytes = SemanticModelSerializer.Serialize(model);
        Seal(bytes, "88.0").ShouldEqual(bytes);
        var downgraded = Seal(bytes, "87.0");
        ShouldBeRefused(() => SemanticModelSerializer.Deserialize(downgraded));
        ShouldBeRefused(() => UnknownPreservingSemanticModelReader.Read(downgraded, new EsmAdmissionRange(87, 0, 0)));
        ShouldBeRefused(() => ExecutableSemanticModel.Create(LanguageVersion.V87, SemanticVersion.V87, model.Application));
    }

    [Fact]
    void should_refuse_a_v88_model_without_a_presence_test()
    {
        var model = a_presence_source.Compile(a_presence_source.Create(target: "String optional"));
        Create(model, model.Application).SemanticVersion.ShouldEqual(SemanticVersion.V88);
        ShouldBeRefused(() => Create(model, WithProduction(model, produced => produced with { When = null })));
    }

    [Theory]
    [MemberData(nameof(RefusedComparisons))]
    void should_refuse_a_hand_built_test(string reason, Func<SemanticCommand, SemanticComparison> comparison)
    {
        // The optional event property and the valid test beside it leave the changed comparison as the only fault.
        var model = a_presence_source.Compile(a_presence_source.Create(target: "String optional"));
        var command = a_presence_source.Command(model);
        SemanticApplication With(SemanticComparison added) =>
            WithProduction(model, produced => produced with { When = new SemanticLogicalCondition(produced.When!, SemanticLogicalOperator.And, added) });

        Create(model, With(Test(command, "note"))).SemanticVersion.ShouldEqual(SemanticVersion.V88);
        Assert.True(Catch.Exception(() => Create(model, With(comparison(command)))) is InvalidSemanticContract, reason);
    }

    [Theory]
    [InlineData("note", SemanticComparisonOperator.Equal)]
    [InlineData("other", SemanticComparisonOperator.NotEqual)]
    void should_refuse_a_hand_built_mapping_its_condition_does_not_prove(string tested, SemanticComparisonOperator @operator)
    {
        var model = a_presence_source.Compile(a_presence_source.Create());
        var command = a_presence_source.Command(model);
        Create(model, WithProduction(model, produced => produced with { When = Test(command, "note") })).SemanticVersion.ShouldEqual(SemanticVersion.V88);
        ShouldBeRefused(() => Create(model, WithProduction(model, produced => produced with { When = Test(command, tested) with { Operator = @operator } })));
    }

    [Fact]
    void should_refuse_a_presence_test_in_a_requirement()
    {
        var model = a_presence_source.Compile(a_presence_source.Create());
        var command = a_presence_source.Command(model);
        SemanticApplication Requiring(SemanticCondition condition) => WithCommand(model, value => value with { Requirements = [new(condition, null)] });

        Create(model, Requiring(command.Requirements.Single().Condition)).SemanticVersion.ShouldEqual(SemanticVersion.V88);
        ShouldBeRefused(() => Create(model, Requiring(Test(command, "note"))));
    }

    [Fact]
    void should_refuse_a_null_comparison_in_a_policy()
    {
        var model = a_presence_source.Compile(a_presence_source.Create() + CallerPolicy);
        var policy = model.Application.Policies.Single();
        var state = (SemanticStatePolicyCondition)((SemanticLogicalPolicyCondition)policy.Condition).Right;
        var comparison = (SemanticComparison)state.Condition;
        SemanticApplication Comparing(SemanticConditionOperand right) => model.Application with
        {
            Policies = [policy, policy with { Name = "Changed", Condition = new SemanticStatePolicyCondition(comparison with { Right = right }) }]
        };

        Create(model, Comparing(comparison.Right)).SemanticVersion.ShouldEqual(SemanticVersion.V88);
        ShouldBeRefused(() => Create(model, Comparing(_null)));
    }

    static SemanticConditionOperand Operand(SemanticCommand command, string property) => new(a_presence_source.Property(command, property), null);

    static SemanticComparison Test(SemanticCommand command, string property) => new(Operand(command, property), SemanticComparisonOperator.NotEqual, _null);

    static SemanticApplication WithProduction(ExecutableSemanticModel model, Func<SemanticProducedEvent, SemanticProducedEvent> change) =>
        WithCommand(model, command => command with { Produces = [.. command.Produces.Select(change)] });

    static SemanticApplication WithCommand(ExecutableSemanticModel model, Func<SemanticCommand, SemanticCommand> change)
    {
        var module = model.Application.Modules.Single();
        var feature = module.Features.Single();
        var slices = feature.Slices.Select(slice => slice with { Commands = [.. slice.Commands.Select(change)] });
        return model.Application with { Modules = [module with { Features = [feature with { Slices = [.. slices] }] }] };
    }

    static ExecutableSemanticModel Create(ExecutableSemanticModel model, SemanticApplication application) =>
        ExecutableSemanticModel.Create(model.LanguageVersion, model.SemanticVersion, application);

    static void ShouldBeRefused(Action action) => Catch.Exception(action).ShouldBeOfExactType<InvalidSemanticContract>();

    static byte[] Seal(byte[] original, string version)
    {
        var root = JsonNode.Parse(original)!.AsObject();
        root["schemaVersion"] = uint.Parse(version.Split('.')[0]);
        root["languageVersion"] = version;
        root["semanticVersion"] = version;
        root.Remove("revision");
        var revision = SemanticRevision.Compute(Encoding.UTF8.GetBytes(root.ToJsonString()));
        root.Insert(root.IndexOf("semanticVersion") + 1, "revision", revision.ToString());
        return Encoding.UTF8.GetBytes(root.ToJsonString());
    }
}
