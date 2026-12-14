// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_identity_details : given.a_semantic_binder
{
    const string Queries = """
        module Projects
          feature Directory
            slice StateView FindOffice
              readmodel Office
                person String
              query MyOffice => Office optional
                by person String
        """;

    [Fact]
    void should_preserve_order_and_source_shapes_in_v81()
    {
        var result = Bind("""
            identity
              description "Caller details"
              department String optional from claim "department"
              office Office optional from query MyOffice by $identity.id
              isPartner Bool
                ```csharp
                return false;
                ```

            """ + "\n" + Queries);

        result.Success.ShouldBeTrue();
        result.Value!.Model.SemanticVersion.Major.ShouldEqual(81u);
        var bytes = SemanticModelSerializer.Serialize(result.Value.Model);
        using var json = JsonDocument.Parse(bytes);
        var identity = json.RootElement.GetProperty("application").GetProperty("identity");
        identity.GetProperty("description").GetString().ShouldEqual("Caller details");
        var details = identity.GetProperty("details").EnumerateArray().ToArray();
        details.Select(detail => detail.GetProperty("name").GetString()).ShouldEqual(["department", "office", "isPartner"]);
        details.Select(detail => detail.GetProperty("source").GetProperty("kind").GetString()).ShouldEqual(["claim", "query", "code"]);
    }

    [Fact]
    void should_refuse_a_performer_sourced_detail()
    {
        var result = Bind("identity\n  office Office optional from query MyOffice by $identity.id\n" + Queries +
            "\n        performer\n          ```csharp\n          return null;\n          ```");

        result.Success.ShouldBeFalse();
        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.UnsupportedSemanticSyntax);
    }
}
