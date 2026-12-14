// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_SemanticModelSerializer;

public class when_reading_group_conditions : Specification
{
    const string Policies = "\"policies\":[{\"name\":\"ExternalMembers\",\"condition\":{\"kind\":\"group\",\"group\":\"corp:Finance\"}},";
    string _document;

    void Establish() => _document = Encoding.UTF8.GetString(SemanticModelSerializer.Serialize(canonical_serialization_golden_vectors.CreateSemanticModelV79()))
        .Replace("\"policies\":[", Policies, StringComparison.Ordinal);

    [Fact] void should_refuse_the_group_condition_at_v79() => Assert.Throws<InvalidSemanticContract>(() => SemanticModelSerializer.Deserialize(Encoding.UTF8.GetBytes(_document)));
    [Theory]
    [InlineData(79, false)]
    [InlineData(80, true)]
    void should_refuse_unsupported_or_duplicate_declarations(int version, bool duplicate)
    {
        var language = version == 80 ? LanguageVersion.V80 : LanguageVersion.V79;
        var semantic = version == 80 ? SemanticVersion.V80 : SemanticVersion.V79;
        var legacy = canonical_serialization_golden_vectors.CreateSemanticModelV79();
        var finance = new SemanticGroup("Finance");
        var application = legacy.Application with { Groups = duplicate ? [finance, finance] : [finance] };
        Assert.Throws<InvalidSemanticContract>(() => ExecutableSemanticModel.Create(language, semantic, application));
    }

    [Fact]
    void should_accept_a_group_policy_without_local_declarations_at_v80()
    {
        var legacy = canonical_serialization_golden_vectors.CreateSemanticModelV79();
        var groupPolicy = new SemanticPolicy("ExternalMembers", new SemanticGroupCondition("corp:Finance"));
        var model = ExecutableSemanticModel.Create(LanguageVersion.V80, SemanticVersion.V80, legacy.Application with { Policies = legacy.Application.Policies.Add(groupPolicy) });
        var deserialized = SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(model));
        deserialized.Application.Groups.ShouldBeEmpty();
        deserialized.Application.Policies.Single(policy => policy.Name == groupPolicy.Name).Condition.ShouldEqual(groupPolicy.Condition);
    }
}
