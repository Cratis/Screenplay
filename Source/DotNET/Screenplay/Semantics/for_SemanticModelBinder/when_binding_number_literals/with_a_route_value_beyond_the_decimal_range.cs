// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_number_literals;

public class with_a_route_value_beyond_the_decimal_range : given.a_semantic_binder
{
    CompilationResult<SemanticCompilation> _result;

    void Because() => _result = Bind(
        """
        concept LedgerKey : Int
        eventsource Account
          identifier String
          stream Ledger
            streamId LedgerKey
        module M
          feature F
            slice StateChange S
              command C
                id String identifier
                key LedgerKey
                produces event E
                  stream Account.Ledger
                    streamId = key
                  count Int = 42
              specification Routed
                when C
                  id = "one"
                  key = 79228162514264337593543950336
                then E
                  stream Account.Ledger
                    streamId = 9007199254740991
                  count = 42
        """);

    [Fact] void should_not_bind() => _result.Success.ShouldBeFalse();
    [Fact] void should_report_the_decimal_range_refusal() => _result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.UnsupportedSemanticSyntax && diagnostic.Severity == DiagnosticSeverity.Error);
    [Fact] void should_refuse_the_specification() => _result.SpecificationRefusedValue!.RefusedSpecifications.Count().ShouldEqual(1);
}
