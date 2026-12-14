// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_operation_identities : given.a_semantic_binder
{
    const string Source =
        """
        module Sales
          feature Invoices
            slice StateView Listing
              readmodel Invoice
                invoiceId Uuid key
              graph Directory
                node InvoiceNode
                  invoiceId Uuid key
              query ByPerformer => Invoice[]
                filter invoiceId Uuid optional
                performer
                  ```csharp
                  return [];
                  ```
              query ByGraph => Invoice[] graph Directory
                match invoice:InvoiceNode
                return
                  invoiceId = invoice.invoiceId
              query Plain => Invoice[]
        """;

    CompilationResult<SemanticCompilation> _result;

    void Because() => _result = Bind(Source);

    ExecutableSemanticModel Model => _result.Value!.Model;

    SemanticSlice Slice => Model.Application.Modules.Single().Features.Single().Slices.Single();

    [Fact] void should_bind() => Assert.True(_result.Success, string.Join('\n', _result.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}")));
    [Fact] void should_select_esm_v79() => Model.SemanticVersion.ShouldEqual(SemanticVersion.V79);
    [Fact] void should_list_the_performed_query_with_the_identity_of_its_performer_requirement() => Slice.PerformedQueries.Single().Id.ShouldEqual(_result.ImplementationRequirements.Single(requirement => requirement.Role == SemanticImplementationRole.QueryPerformer).Source.SemanticId);
    [Fact] void should_carry_the_full_performed_query_shape() => Slice.PerformedQueries.Single().Arguments.Single().IsOptional.ShouldBeTrue();
    [Fact] void should_give_the_graph_query_an_identity_and_its_declaring_slice() => (Model.Application.GraphQueries.Single().Id is not null && Model.Application.GraphQueries.Single().DeclaringSlice == Slice.Id).ShouldBeTrue();
    [Fact] void should_not_list_an_ordinary_query_as_performed() => Slice.PerformedQueries.Select(query => query.Name).ShouldEqual(["ByPerformer"]);
    [Fact] void should_keep_the_ids_distinct() => Slice.PerformedQueries.Select(query => query.Id).Concat(Slice.Queries.Select(query => query.Id)).Append(Model.Application.GraphQueries.Single().Id!.Value).Distinct().Count().ShouldEqual(3);
}
