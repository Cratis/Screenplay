// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_gating_the_caller_user_name_operand : Specification
{
    const string AnyIdentifier = "sem1:654fdab5700898ad24d2ad4c8cbaa6a8003c1c64ad49b3c6ea8b5c9bc2da0c3f";
    static readonly SemanticConditionOperand _callerId = new(default, null) { CallerId = true };
    static readonly SemanticConditionOperand _callerUserName = new(default, null) { CallerUserName = true };

    public static TheoryData<SemanticConditionOperand> CallerOperands => new(_callerId, _callerUserName);

    public static TheoryData<SemanticConditionOperand> RefusedPolicyOperands => new(
        _callerId with { CallerUserName = true },
        _callerId with { Value = SemanticValue.Text("alice") },
        _callerUserName with { Value = SemanticValue.Text("alice") },
        _callerId with { DateOf = true },
        _callerUserName with { Read = "item" },
        new(default, null) { Arithmetic = [new(1, _callerUserName), new(1, _callerId)] },
        new(default, null) { Clock = new(SemanticClockKind.Today, 1, SemanticClockUnit.Day) { AmountFrom = new(SemanticId.Parse(AnyIdentifier)) } });

    [Fact]
    void should_admit_the_operand_only_from_v87()
    {
        Operand(/*lang=json,strict*/ "{\"callerUserName\":true}", 87).ShouldEqual(new SemanticConditionOperand(default, null) { CallerUserName = true });
        foreach (var version in EsmSchemaV86Support.LanguageVersions)
        {
            ShouldBeRefused(() => Operand(/*lang=json,strict*/ "{\"callerUserName\":true}", version.Major));
        }
    }

    [Theory]
    [InlineData("{\"callerUserName\":false}")]
    [InlineData("{\"callerUserName\":\"alice\"}")]
    [InlineData("{\"callerId\":true,\"callerUserName\":true}")]
    [InlineData("{\"callerUserName\":true,\"dateOf\":true}")]
    [InlineData("{\"callerUserName\":true,\"read\":\"row\"}")]
    [InlineData("{\"callerUserName\":true,\"clock\":{\"kind\":\"today\"}}")]
    [InlineData("{\"callerUserName\":true,\"value\":{\"kind\":\"string\",\"value\":\"alice\"}}")]
    [InlineData("{\"callerUserName\":true,\"arithmetic\":[]}")]
    void should_refuse_anything_beside_the_operand(string json) => ShouldBeRefused(() => Operand(json, 87));

    [Theory]
    [MemberData(nameof(RefusedPolicyOperands))]
    void should_refuse_to_create_a_model_whose_policy_operand_is_not_admitted(SemanticConditionOperand operand)
    {
        var model = canonical_serialization_golden_vectors.CreateSemanticModelV87();
        var policy = model.Application.Policies.Single();
        var state = (SemanticStatePolicyCondition)((SemanticLogicalPolicyCondition)policy.Condition).Right;
        var comparison = (SemanticComparison)state.Condition;
        var changed = new SemanticStatePolicyCondition(comparison with { Right = operand });

        ShouldBeRefused(() => Create(model, model.Application with { Policies = [policy, policy with { Name = "Changed", Condition = changed }] }));
    }

    [Theory]
    [MemberData(nameof(CallerOperands))]
    void should_refuse_to_create_a_model_that_compares_the_caller_outside_a_policy(SemanticConditionOperand operand)
    {
        var model = canonical_serialization_golden_vectors.CreateSemanticModelV87();
        var module = model.Application.Modules.Single();
        var feature = module.Features.Single();
        var slice = feature.Slices.Single(candidate => !candidate.Commands.IsEmpty);
        var command = slice.Commands.Single();
        var property = new SemanticConditionOperand(command.Properties.Single().Id, null);

        ExecutableSemanticModel Requiring(SemanticConditionOperand left, SemanticConditionOperand right)
        {
            var requirement = new SemanticRequirement(new SemanticComparison(left, SemanticComparisonOperator.Equal, right), "Refused");
            var changedSlice = slice with { Commands = [command with { Requirements = [requirement] }] };
            var changedFeature = feature with { Slices = [.. feature.Slices.Select(candidate => candidate == slice ? changedSlice : candidate)] };
            return Create(model, model.Application with { Modules = [module with { Features = [changedFeature] }] });
        }

        // Proves the requirement itself is valid, so the refusals below can only come from the caller operand.
        Requiring(property, new(default, SemanticValue.Text("drill"))).ShouldNotBeNull();
        ShouldBeRefused(() => Requiring(property, operand));
        ShouldBeRefused(() => Requiring(operand, property));
        ShouldBeRefused(() => Requiring(property, operand with { Value = SemanticValue.Text("drill") }));
    }

    // The reader held every policy state condition to v49 before v87, and must keep doing so for those versions.
    [Theory]
    [InlineData("{\"arithmetic\":[{\"sign\":1,\"operand\":{\"callerId\":true}},{\"sign\":1,\"operand\":{\"callerId\":true}}]}")]
    [InlineData("{\"clock\":{\"kind\":\"today\",\"offset\":{\"amountFrom\":{\"property\":\"" + AnyIdentifier + "\"},\"sign\":1,\"unit\":\"day\"}}}")]
    void should_not_read_later_condition_forms_in_a_policy_below_v87(string operand)
    {
        PolicyCondition("{\"callerId\":true}", 86).ShouldNotBeNull();
        ShouldBeRefused(() => PolicyCondition(operand, 86));
    }

    [Fact]
    void should_refuse_a_complete_model_marked_below_v87()
    {
        var model = canonical_serialization_golden_vectors.CreateSemanticModelV87();
        var bytes = SemanticModelSerializer.Serialize(model);

        // Proves the sealing itself is faithful, so the refusals below can only come from the version.
        Seal(bytes, "87.0").ShouldEqual(bytes);
        var downgraded = Seal(bytes, "86.0");
        ShouldBeRefused(() => SemanticModelSerializer.Deserialize(downgraded));
        ShouldBeRefused(() => UnknownPreservingSemanticModelReader.Read(downgraded, new EsmAdmissionRange(86, 0, 0)));
        ShouldBeRefused(() => ExecutableSemanticModel.Create(LanguageVersion.V86, SemanticVersion.V86, model.Application));
    }

    static ExecutableSemanticModel Create(ExecutableSemanticModel model, SemanticApplication application) =>
        ExecutableSemanticModel.Create(model.LanguageVersion, model.SemanticVersion, application);

    static void ShouldBeRefused(Action action) => Catch.Exception(action).ShouldBeOfExactType<InvalidSemanticContract>();

    static SemanticConditionOperand Operand(string json, uint version)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
        reader.Read();
        return SemanticModelRead.ConditionOperand(ref reader, version, allowArithmetic: true);
    }

    static SemanticPolicyCondition PolicyCondition(string operand, uint version)
    {
        var json = "{\"kind\":\"state\",\"condition\":{\"kind\":\"comparison\",\"left\":" + operand + ",\"operator\":\"==\",\"right\":{\"value\":{\"kind\":\"string\",\"value\":\"alice\"}}}}";
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
        reader.Read();
        return SemanticModelRead.PolicyCondition(ref reader, version);
    }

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
