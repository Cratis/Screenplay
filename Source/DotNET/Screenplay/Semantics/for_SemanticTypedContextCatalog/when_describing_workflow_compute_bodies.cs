// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_lifecycles.given;

namespace Cratis.Screenplay.Semantics.for_SemanticTypedContextCatalog;

public class when_describing_workflow_compute_bodies : Specification
{
    CompilationResult<SemanticCompilation> _bound = null!;
    SemanticTypedContextDescriptor _descriptor = null!;
    JsonElement _sidecar;

    void Because()
    {
        var preamble = a_lifecycle_source.Source[..a_lifecycle_source.Source.IndexOf("workflow Collect", StringComparison.Ordinal)];
        var source = preamble +
            "workflow Collect\n  for Invoice\n  trigger Flagged on InvoiceFlagged\n    -> Risk\n  compute Risk\n    returns\n      score String\n    ```csharp\n    return new { score = \"low\" };\n    ```\n    high -> Tag\n    low -> Skip\n  action Tag invokes TagInvoice\n  action Skip invokes WriteOff\n";
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Billing"));
        const string key = "application-document";
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument(key), key, "application.play", source);
        _bound = new SemanticModelBinder(2026).Bind("Billing", new ScreenplayCompiler().Parse(source).Value!, SemanticDocumentSet.Create([document], catalog));
        _descriptor = _bound.TypedContextDescriptors.Single(value => value.Role == SemanticImplementationRole.WorkflowCompute);
        _sidecar = JsonDocument.Parse(SemanticTypedContextSerializer.Serialize(_bound.TypedContextDescriptors)).RootElement;
    }

    [Fact]
    void should_bind_the_body_as_a_pure_version_1_requirement() =>
        _bound.ImplementationRequirements.Where(value => value.Role == SemanticImplementationRole.WorkflowCompute)
            .Select(requirement => (requirement.ContextVersion, requirement.ResultVersion, requirement.RequiredCapability)).Single().ShouldEqual((1u, 1u, "pure"));

    [Fact]
    void should_describe_the_context_members() => _descriptor.Members.Select(member => member.Name)
        .ShouldEqual(["Workflow", "Node", "Subject", "Key", "Trigger", "Tenant", "Occurred"]);

    [Fact]
    void should_describe_the_outlets_and_returns() => (string.Join(',', _descriptor.Compute!.Outlets.Order(StringComparer.Ordinal)), _descriptor.Compute.Returns.Single().Name)
        .ShouldEqual(("high,low", "score"));

    [Fact] void should_raise_the_sidecar_revision_to_six() => _sidecar.GetProperty("contractRevision").GetUInt32().ShouldEqual(6u);

    [Fact]
    void should_publish_the_compute_contract_in_the_sidecar() =>
        _sidecar.GetProperty("descriptors").EnumerateArray().Single(value => value.GetProperty("role").GetString() == "WorkflowCompute")
            .GetProperty("compute").GetProperty("returns").GetArrayLength().ShouldEqual(1);
}
