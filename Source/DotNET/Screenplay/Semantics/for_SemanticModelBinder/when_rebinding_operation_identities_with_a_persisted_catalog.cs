// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_rebinding_operation_identities_with_a_persisted_catalog : Specification
{
    const string Source =
        "module Sales\n  feature Invoices\n    slice StateView Listing\n      readmodel Invoice\n        invoiceId Uuid key\n" +
        "      graph Directory\n        node InvoiceNode\n          invoiceId Uuid key\n" +
        "      query ByPerformer => Invoice[]\n        performer\n          ```csharp\n          return [];\n          ```\n" +
        "      query ByGraph => Invoice[] graph Directory\n        match invoice:InvoiceNode\n        return\n          invoiceId = invoice.invoiceId\n";

    SemanticCompilation _first = null!;
    SemanticCompilation _second = null!;

    void Because()
    {
        var app = ApplicationIdentity.Create("Sales");
        var empty = SemanticIdentityCatalog.Empty(app);
        _first = Bind(empty);
        var index = SemanticCompilationIndex.Create(_first.Model.Application, app);
        var catalog = SemanticIdentityCatalog.PlanMigration(
            empty,
            empty.Revision,
            ["source"],
            [.. index.Declarations.Keys],
            [.. index.Events.Keys],
            [],
            [],
            []).Catalog;
        _second = Bind(catalog);

        SemanticCompilation Bind(SemanticIdentityCatalog source)
        {
            var syntax = new ScreenplayCompiler().Parse(Source).Value!;
            var document = SemanticSourceDocument.Create(source.ResolveDocument("source"), "source", "source.play", Source);
            var result = new SemanticModelBinder().Bind("Sales", syntax, SemanticDocumentSet.Create([document], source));
            Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(diagnostic => diagnostic.Message)));
            return result.Value!;
        }
    }

    [Fact]
    void should_keep_the_persisted_identities()
    {
        var slice = _second.Model.Application.Modules.Single().Features.Single().Slices.Single();
        var before = _first.Model.Application.Modules.Single().Features.Single().Slices.Single();
        slice.PerformedQueries.Single().Id.ShouldEqual(before.PerformedQueries.Single().Id);
        _second.Model.Application.GraphQueries.Single().Id.ShouldEqual(_first.Model.Application.GraphQueries.Single().Id);
    }

    [Fact]
    void should_have_persisted_both_query_addresses() => SemanticCompilationIndex.Create(_first.Model.Application, ApplicationIdentity.Create("Sales")).Declarations.Keys
        .Count(address => address.Kind == SemanticKind.Query).ShouldEqual(2);
}
