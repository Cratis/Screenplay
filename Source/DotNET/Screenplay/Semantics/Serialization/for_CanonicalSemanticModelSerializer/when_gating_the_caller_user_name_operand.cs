// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_gating_the_caller_user_name_operand : Specification
{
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
    [InlineData("{\"callerUserName\":true,\"value\":{\"kind\":\"text\",\"value\":\"alice\"}}")]
    [InlineData("{\"callerUserName\":true,\"arithmetic\":[]}")]
    void should_refuse_anything_beside_the_operand(string json) => ShouldBeRefused(() => Operand(json, 87));

    [Fact]
    void should_refuse_to_create_a_model_whose_operand_also_carries_the_identifier()
    {
        var model = canonical_serialization_golden_vectors.CreateSemanticModelV87();
        var policy = model.Application.Policies.Single();
        var mixed = new SemanticStatePolicyCondition(new SemanticComparison(
            new(default, SemanticValue.Text("alice")),
            SemanticComparisonOperator.Equal,
            new(default, null) { CallerId = true, CallerUserName = true }));

        ShouldBeRefused(() => ExecutableSemanticModel.Create(LanguageVersion.V87, SemanticVersion.V87, model.Application with { Policies = [policy with { Condition = mixed }] }));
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

    static void ShouldBeRefused(Action action) => Catch.Exception(action).ShouldBeOfExactType<InvalidSemanticContract>();

    static SemanticConditionOperand Operand(string json, uint version)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
        reader.Read();
        return SemanticModelRead.ConditionOperand(ref reader, version, allowArithmetic: true);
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
