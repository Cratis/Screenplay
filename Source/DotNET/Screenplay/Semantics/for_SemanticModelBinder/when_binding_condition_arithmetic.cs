// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.given;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_condition_arithmetic : a_semantic_binder
{
    const string Source = """
        module Inventory
          feature Reservations
            slice StateChange Reserve
              event Reserved
              command Reserve
                id String identifier
                capacity Int
                available Int
                affected String
                optionalCount Int optional
                limits Int[]
                margin Decimal
                validate
                  require capacity - available >= 0
                    message "Unavailable"
                produces Reserved
                  for id
        """;

    [Theory]
    [InlineData("capacity + 100000000000000000000000000000 <= available")]
    [InlineData("capacity + available <= 100000000000000000000000000000")]
    void should_diagnose_literals_outside_the_decimal_range(string condition) =>
        Bind(Source.Replace("capacity - available >= 0", condition, StringComparison.Ordinal))
            .Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.UnsupportedSemanticSyntax);

    [Theory]
    [InlineData("capacity - affected >= 0")]
    [InlineData("capacity - optionalCount >= 0")]
    [InlineData("capacity - limits >= 0")]
    [InlineData("capacity - available >= margin")]
    [InlineData("capacity - available >= today")]
    [InlineData("capacity - available contains 0")]
    void should_refuse_incompatible_operands(string condition) =>
        Bind(Source.Replace("capacity - available >= 0", condition, StringComparison.Ordinal))
            .Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.UnsupportedSemanticSyntax);

    [Fact]
    void should_preserve_the_revision_through_syntax_transport_and_printing()
    {
        var original = Bind(Source);
        var parsed = new ScreenplayCompiler().Parse(Source).Value!;
        var printed = new ScreenplayPrinter().Print((ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(parsed)));
        var rebound = Bind(printed);

        original.Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V70);
        rebound.Value!.Model.Revision.ShouldEqual(original.Value.Model.Revision);
    }
}
