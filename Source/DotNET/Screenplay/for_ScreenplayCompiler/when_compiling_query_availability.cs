// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.for_ScreenplayCompiler;

public class when_compiling_query_availability : given.a_compiler
{
    const string Prefix = """
        audience Preview
        audience Paused
        module Catalog
          available for Preview
          feature Inventory
            available for Preview
            slice StateView Browse
              available for Preview
              readmodel Product
                name String
        """;
    const string FilePerformer = "\n        performer\n          file Queries/ListProducts.cs";
    const string InlinePerformer = "\n        performer\n          ```csharp\n          return products;\n          ```";

    [Theory]
    [InlineData("", FilePerformer, "\n        available for Preview")]
    [InlineData("observable ", FilePerformer, "\n        available for not Paused")]
    [InlineData("", InlinePerformer, "\n        available for not Paused")]
    [InlineData("observable ", InlinePerformer, "\n        available for Preview\n        available for not Paused")]
    void should_refuse_the_query_at_its_first_gate(string delivery, string performer, string gates)
    {
        var result = _compiler.Compile(Prefix + $"\n      query ListProducts => {delivery}Product[]" + gates + performer);
        var diagnostic = result.Diagnostics.Single(diagnostic => diagnostic.Code == DiagnosticCodes.PerformedQueryAvailabilityNotSupported);

        diagnostic.Severity.ShouldEqual(DiagnosticSeverity.Error);
        diagnostic.Location.ShouldEqual(new SourceLocation(12, 9));
        result.Success.ShouldBeFalse();
    }

    [Fact]
    void should_accept_a_performer_under_enclosing_gates_and_a_query_with_only_a_gate() =>
        _compiler.Compile(Prefix + "\n      query ListProducts => Product[]" + FilePerformer +
            "\n      query FindProducts => Product[]\n        available for not Paused").Success.ShouldBeTrue();
}
