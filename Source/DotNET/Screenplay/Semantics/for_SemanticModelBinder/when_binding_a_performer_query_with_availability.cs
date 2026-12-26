// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_a_performer_query_with_availability : given.a_semantic_binder
{
    CompilationResult<SemanticCompilation> _result;

    void Because() => _result = Bind(
        """
        audience Preview
        module Catalog
          feature Inventory
            slice StateView Browse
              readmodel Product
                name String
              query ListProducts => Product[]
                performer
                  file Queries/ListProducts.cs
                available for Preview
        """);

    [Fact]
    void should_refuse_the_query_at_its_gate() => _result.Diagnostics.Single(diagnostic => diagnostic.Code == DiagnosticCodes.PerformedQueryAvailabilityNotSupported).Location.Line.ShouldEqual(10);
    [Fact] void should_not_produce_a_model() => _result.Value.ShouldBeNull();
}
