// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_keeping_input_mappings_with_their_policy : given.a_semantic_binder
{
    const string Policies = """
        policy InRegion
          region String
          require authenticated
        policy InTerritory
          region String
          require authenticated
        policy Staff
          require role "Staff"
        """;

    const string Structure = """
        module Directory
          feature Offices
            slice StateChange UpdateOffice
              command UpdateOffice
                homeRegion String
                workRegion String
                travelRegion String
        """;

    [Theory]
    [InlineData("InRegion", "region = workRegion", "workRegion")]
    [InlineData("InRegion", "", "")]
    [InlineData("InTerritory", "region = workRegion", "workRegion")]
    [InlineData("Staff", "", "")]
    void should_keep_each_command_mapping_with_its_reference(string secondPolicy, string secondMapping, string secondProperty)
    {
        var source = CommandGates(secondPolicy, secondMapping);
        var result = Bind(source);

        BoundMappings(result).ShouldEqual(["InRegion:homeRegion", $"{secondPolicy}:{secondProperty}"]);
    }

    [Fact]
    void should_keep_the_mappings_of_each_enclosing_scope()
    {
        var source = Policies + "\n" + """
            module Directory
              authorize InRegion
                region = homeRegion
              feature Offices
                authorize InRegion
                  region = workRegion
                slice StateChange UpdateOffice
                  command UpdateOffice
                    homeRegion String
                    workRegion String
                    travelRegion String
                    authorize InRegion
                      region = travelRegion
            """;
        var result = Bind(source);

        BoundMappings(result).ShouldEqual(["InRegion:homeRegion", "InRegion:workRegion", "InRegion:travelRegion"]);
    }

    [Theory]
    [InlineData("region = workRegion")]
    [InlineData("")]
    void should_preserve_mapping_ownership_through_syntax_and_printing(string secondMapping)
    {
        var compiler = new ScreenplayCompiler();
        var syntax = compiler.Compile(CommandGates("InRegion", secondMapping)).Value!;
        var json = SyntaxJson.Serialize(syntax);
        var restored = (ApplicationSyntax)SyntaxJson.Deserialize(json);
        var printed = new ScreenplayPrinter().Print(restored);
        var reparsed = compiler.Compile(printed).Value!;

        var expected = secondMapping.Length == 0 ? new[] { "homeRegion", "" } : ["homeRegion", "workRegion"];
        new[] { syntax, restored, reparsed }.SelectMany(ReferenceMappings).ShouldEqual(expected.Concat(expected).Concat(expected));
    }

    [Fact]
    void should_keep_a_single_mapping_in_the_authorize_wire_member()
    {
        var source = Policies + "\n" + Structure + "\n        authorize InRegion\n          region = homeRegion";
        var gate = Gate(new ScreenplayCompiler().Compile(source).Value!);
        var json = SyntaxJson.Serialize(gate);

        json.GetRawText().ShouldEqual("""{"kind":"AuthorizeSyntax","mappings":[{"kind":"PolicyInputMappingSyntax","input":"region","property":"homeRegion"}],"requirement":{"kind":"PolicyReferenceSyntax","name":"InRegion"}}""");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_only_refuse_flat_mappings_when_an_input_occurs_twice(bool duplicate)
    {
        var source = CommandGates("InRegion", duplicate ? "region = workRegion" : "");
        var syntax = new ScreenplayCompiler().Compile(source).Value!;
        var json = JsonNode.Parse(SyntaxJson.Serialize(syntax).GetRawText())!;
        var requirement = GateJson(json)["requirement"]!;
        requirement["left"]!.AsObject().Remove("mappings");
        requirement["right"]!.AsObject().Remove("mappings");
        var result = BindSyntaxJson(json, source);

        if (duplicate) result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.InvalidSemanticBinding);
        else BoundMappings(result).ShouldEqual(["InRegion:homeRegion", "InRegion:homeRegion"]);
    }

    [Fact]
    void should_report_flat_mappings_in_a_different_order_from_their_references()
    {
        var source = CommandGates("InRegion", "region = workRegion");
        var syntax = new ScreenplayCompiler().Compile(source).Value!;
        var json = JsonNode.Parse(SyntaxJson.Serialize(syntax).GetRawText())!;
        var gate = GateJson(json);
        var flat = gate["mappings"]!;
        gate["mappings"] = new JsonArray(flat[1]!.DeepClone(), flat[0]!.DeepClone());

        var result = BindSyntaxJson(json, source);

        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.InvalidSemanticBinding);
    }

    CompilationResult<SemanticCompilation> BindSyntaxJson(JsonNode json, string source)
    {
        var restored = (ApplicationSyntax)SyntaxJson.Deserialize(JsonSerializer.SerializeToElement(json));
        var catalog = SemanticIdentityCatalog.Empty(_applicationIdentity);
        const string key = "application-document";
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument(key), key, "application.play", source);
        return _binder.Bind("Projects", restored, SemanticDocumentSet.Create([document], catalog));
    }

    static JsonNode GateJson(JsonNode json) => json["modules"]![0]!["features"]![0]!["slices"]![0]!["commands"]![0]!["authorize"]!;

    static string CommandGates(string secondPolicy, string secondMapping) =>
        Policies + "\n" + Structure + $"\n        authorize InRegion\n          region = homeRegion\n        authorize {secondPolicy}" +
        (secondMapping.Length == 0 ? "" : $"\n          {secondMapping}");

    static AuthorizeSyntax Gate(ApplicationSyntax syntax) =>
        syntax.Modules.Single().Features.Single().Slices.Single().Commands.Single().Authorize!;

    static IEnumerable<string> ReferenceMappings(ApplicationSyntax syntax)
    {
        return Gate(syntax).References().Select(reference => reference.Mappings?.Single().Property ?? "");
    }

    static IEnumerable<string> BoundMappings(CompilationResult<SemanticCompilation> result)
    {
        result.Success.ShouldBeTrue();
        var command = result.Value!.Model.Application.Modules.Single().Features.Single().Slices.Single().Commands.Single();
        return References(command.Authorization!).Select(reference => $"{reference.Name}:{string.Join(",", reference.Mappings.Select(mapping => mapping.Property))}");
    }

    static IEnumerable<SemanticPolicyReference> References(SemanticAuthorization authorization) => authorization switch
    {
        SemanticPolicyReference reference => [reference],
        SemanticLogicalAuthorization logical => References(logical.Left).Concat(References(logical.Right)),
        _ => []
    };
}
