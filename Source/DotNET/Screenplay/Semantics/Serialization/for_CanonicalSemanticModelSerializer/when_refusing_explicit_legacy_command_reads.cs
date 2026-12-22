// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_refusing_explicit_legacy_command_reads : Specification
{
    [Fact]
    void should_not_read_the_mode_under_the_protected_reads_version()
    {
        using var golden = JsonDocument.Parse(canonical_serialization_golden_vectors.EsmV25Bytes);
        var json = golden.RootElement.GetProperty("application").GetRawText()
            .Replace("\"commandReadMode\":\"protected\"", "\"commandReadMode\":\"legacy\"", StringComparison.Ordinal);
        Catch.Exception(() => ReadV25Application(json)).ShouldBeOfExactType<InvalidSemanticContract>();
    }

    [Fact]
    void should_not_write_the_mode_under_the_protected_reads_version()
    {
        var application = canonical_serialization_golden_vectors.CreateSemanticModelV25().Application with { CommandReadMode = SemanticCommandReadMode.Legacy };
        Catch.Exception(() => SemanticModelCanonicalJson.SerializeWithoutRevision(LanguageVersion.V25, SemanticVersion.V25, application)).ShouldBeOfExactType<InvalidSemanticContract>();
    }

    static SemanticApplication ReadV25Application(string json)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
        reader.Read();
        return SemanticModelRead.Application(ref reader, SemanticVersion.V25.Major);
    }
}
