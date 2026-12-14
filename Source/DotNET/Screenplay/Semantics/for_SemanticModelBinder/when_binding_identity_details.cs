// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.Serialization;
using Xunit;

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

    [Theory]
    [InlineData("$identity.department")]
    [InlineData("$context.identity.department")]
    void should_refuse_identity_details_before_binding_provided_values(string path)
    {
        var result = Bind($"identity\n  department String from claim \"department\"\nprovide office String from {path}");

        result.Success.ShouldBeFalse();
        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.IdentityDetailInAuthorization);
    }

    [Theory]
    [InlineData("identity.roles.anything", null)]
    [InlineData("identity.office", null)]
    [InlineData(null, true)]
    void should_refuse_an_invalid_query_key_in_the_strict_reader(string? path, bool? value)
    {
        var result = Bind("identity\n  office Office optional from query MyOffice by $identity.id\n" + Queries);
        var document = SemanticModel(result);
        document["application"]!["identity"]!["details"]![0]!["source"]!["by"] = path is not null
            ? new JsonObject { ["path"] = path }
            : new JsonObject { ["value"] = new JsonObject { ["kind"] = "boolean", ["value"] = value } };

        Refuse(document);
    }

    [Theory]
    [InlineData("Int", "9007199254740993")]
    [InlineData("Decimal", "0.0000000000000000000000000001")]
    [InlineData("Decimal", "79228162514264337593543950335")]
    void should_roundtrip_numeric_keys_without_changing_their_value(string type, string literal)
    {
        var result = BindQueryKey(type, literal);
        result.Success.ShouldBeTrue();
        var bytes = SemanticModelSerializer.Serialize(result.Value!.Model);
        var model = SemanticModelSerializer.Deserialize(bytes);
        var source = (SemanticQueryIdentitySource)model.Application.Identity!.Details[0].Source;
        var number = (SemanticNumberValue)source.By.Value!;

        number.Value.ShouldEqual(decimal.Parse(literal, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("Int", "0.000000000000000000000000000001")]
    [InlineData("Decimal", "79228162514264337593543950336")]
    [InlineData("Choice", "\"x\"", "concept Choice : Enum\n")]
    void should_refuse_a_key_that_cannot_match_the_argument_type(string type, string literal, string concepts = "")
    {
        var result = BindQueryKey(type, literal, concepts);

        result.Success.ShouldBeFalse();
        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.InvalidIdentityQueryKey);
    }

    [Theory]
    [InlineData("0", "0.000000000000000000000000000001")]
    [InlineData("1", "1.00000000000000000000000000001")]
    void should_refuse_an_unrepresentable_numeric_key_in_the_strict_reader(string rounded, string literal)
    {
        // Keep the rounded key's revision: reading the rounded value would otherwise match that revision.
        var document = SemanticModel(BindQueryKey("Int", rounded));
        document["application"]!["identity"]!["details"]![0]!["source"]!["by"]!["value"]!["value"] = JsonNode.Parse(literal);

        Catch.Exception(() => SemanticModelSerializer.Deserialize(Encoding.UTF8.GetBytes(document.ToJsonString())))
            .ShouldBeOfExactType<InvalidSemanticContract>();
    }

    [Fact]
    void should_roundtrip_a_text_key_for_a_string_concept_without_values()
    {
        var result = BindQueryKey("Choice", "\"x\"", "concept Choice : String\n");
        result.Success.ShouldBeTrue();
        var bytes = SemanticModelSerializer.Serialize(result.Value!.Model);
        var model = SemanticModelSerializer.Deserialize(bytes);
        var source = (SemanticQueryIdentitySource)model.Application.Identity!.Details[0].Source;
        var text = (SemanticTextValue)source.By.Value!;

        text.Value.ShouldEqual("x");
    }

    [Fact]
    void should_refuse_a_requirement_id_that_belongs_to_another_detail_in_the_strict_reader()
    {
        var document = SemanticModel(Bind("""
            identity
              partner Bool
                ```csharp
                return false;
                ```
              subscriber Bool
                ```csharp
                return true;
                ```
            """));
        var details = document["application"]!["identity"]!["details"]!;
        details[0]!["source"]!["requirementId"] = details[1]!["source"]!["requirementId"]!.DeepClone();

        Refuse(document);
    }

    [Theory]
    [InlineData("availability", "identity.department")]
    [InlineData("provided value", "identity.department")]
    [InlineData("provided value", "$identity.department")]
    [InlineData("policy", "$context.identity.department")]
    [InlineData("policy", "$identity.department")]
    void should_refuse_detail_paths_in_restricted_positions_in_the_strict_reader(string position, string path)
    {
        var document = SemanticModel(Bind("""
            identity
              department String from claim "department"
            provide office String from $context.identity.name
            policy Allowed
              require claim "department" matches department
            module Projects
              available when $context.identity.name == "Finance"
            """));
        var application = document["application"]!;
        if (position == "availability")
            application["modules"]![0]!["available"]![0]!["condition"]!["path"] = path;
        else if (position == "policy")
            application["policies"]![0]!["condition"]!["value"] = path;
        else
            application["provides"]![0]!["source"]!["value"]!["path"] = path;

        Refuse(document);
    }

    CompilationResult<SemanticCompilation> BindQueryKey(string type, string literal, string concepts = "") =>
        Bind($"{concepts}identity\n  office Office optional from query MyOffice by {literal}\n" + Queries.Replace("person String", $"person {type}", StringComparison.Ordinal));

    static JsonObject SemanticModel(CompilationResult<SemanticCompilation> result)
    {
        result.Success.ShouldBeTrue();
        return JsonNode.Parse(SemanticModelSerializer.Serialize(result.Value!.Model))!.AsObject();
    }

    static void Refuse(JsonObject document)
    {
        // Give the mutated document its own valid revision so revision checking cannot mask admission.
        document.Remove("revision");
        var revision = SemanticRevision.Compute(Encoding.UTF8.GetBytes(document.ToJsonString()));
        document.Insert(4, "revision", revision.ToString());
        Catch.Exception(() => SemanticModelSerializer.Deserialize(Encoding.UTF8.GetBytes(document.ToJsonString())))
            .ShouldBeOfExactType<InvalidSemanticContract>();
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
