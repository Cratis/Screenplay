// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_a_time_of_day;

public class marked_below_v86 : given.a_time_model
{
    byte[] _original;
    byte[] _resealed;
    byte[] _downgraded;

    void Because()
    {
        _original = SemanticModelSerializer.Serialize(Bind(Model("Time")).Value!.Model);
        _resealed = Seal("86.0");
        _downgraded = Seal("85.0");
    }

    // Proves the sealing itself is faithful, so the refusals below can only come from the version.
    [Fact] void should_reseal_the_original_bytes() => _resealed.ShouldEqual(_original);

    [Fact] void should_be_refused_by_the_reader() => Catch.Exception(() => SemanticModelSerializer.Deserialize(_downgraded)).ShouldBeOfExactType<InvalidSemanticContract>();

    [Fact]
    void should_be_refused_by_the_reader_that_retains_unknown_members() =>
        Catch.Exception(() => UnknownPreservingSemanticModelReader.Read(_downgraded, new EsmAdmissionRange(85, 0, 0))).ShouldBeOfExactType<InvalidSemanticContract>();

    byte[] Seal(string version)
    {
        var root = JsonNode.Parse(_original)!.AsObject();
        root["languageVersion"] = version;
        root["semanticVersion"] = version;
        root.Remove("revision");
        var revision = SemanticRevision.Compute(Encoding.UTF8.GetBytes(root.ToJsonString()));
        var sealedRoot = new JsonObject
        {
            ["schema"] = root["schema"]!.DeepClone(),
            ["schemaVersion"] = root["schemaVersion"]!.DeepClone(),
            ["languageVersion"] = version,
            ["semanticVersion"] = version,
            ["revision"] = revision.ToString(),
            ["application"] = root["application"]!.DeepClone()
        };

        return Encoding.UTF8.GetBytes(sealedRoot.ToJsonString());
    }
}
