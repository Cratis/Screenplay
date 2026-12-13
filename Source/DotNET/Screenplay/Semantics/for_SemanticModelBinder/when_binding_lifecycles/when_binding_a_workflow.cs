// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_lifecycles.given;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_lifecycles;

public class when_binding_a_workflow : Specification
{
    static readonly ApplicationIdentity _application = ApplicationIdentity.Create("Billing");
    SemanticCompilation _compilation;
    SemanticWorkflow _workflow;

    void Because()
    {
        _compilation = Bind(a_lifecycle_source.Source);
        _workflow = _compilation.Model.Application.Workflows.Single();
    }

    [Fact]
    void should_use_distinct_address_derived_identities()
    {
        _workflow.Id.ShouldEqual(SemanticId.Create(SemanticAddress.ForWorkflow(_application, _workflow.Name)));
        foreach (var node in _workflow.Nodes)
        {
            node.Id.ShouldEqual(SemanticId.Create(SemanticAddress.ForWorkflowNode(_application, _workflow.Name, node.Name)));
        }
        Identities(_workflow).Distinct().Count().ShouldEqual(_workflow.Nodes.Length + 1);
    }

    [Theory]
    [InlineData("Collect", "workflow Collect", 1)]
    [InlineData("Approve", "  approval Approve", 3)]
    void should_map_the_identity_to_its_declaration(string name, string startsWith, int column)
    {
        var sourceLines = a_lifecycle_source.Source.Split('\n');
        var line = Array.FindIndex(sourceLines, source => source.StartsWith(startsWith, StringComparison.Ordinal)) + 1;
        var id = name == _workflow.Name ? _workflow.Id : _workflow.Nodes.Single(node => node.Name == name).Id;
        var entry = _compilation.SourceMap.Entries.Single(entry => entry.SemanticId == id && entry.Role == SemanticSourceMapRole.Declaration);
        entry.Span.StartLine.ShouldEqual(line);
        entry.Span.StartColumn.ShouldEqual(column);
    }

    [Fact]
    void should_keep_ids_when_an_unrelated_declaration_is_inserted()
    {
        var changed = Bind("concept Unrelated : String\n" + a_lifecycle_source.Source);
        Identities(changed.Model.Application.Workflows.Single()).ShouldEqual(Identities(_workflow));
    }

    static IEnumerable<SemanticId> Identities(SemanticWorkflow workflow) => workflow.Nodes.Select(node => node.Id).Prepend(workflow.Id);

    static SemanticCompilation Bind(string source)
    {
        const string key = "application-document";
        var catalog = SemanticIdentityCatalog.Empty(_application);
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument(key), key, "application.play", source);
        var result = new SemanticModelBinder(2026).Bind("Billing", new ScreenplayCompiler().Parse(source).Value!, SemanticDocumentSet.Create([document], catalog));
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        return result.Value!;
    }
}
