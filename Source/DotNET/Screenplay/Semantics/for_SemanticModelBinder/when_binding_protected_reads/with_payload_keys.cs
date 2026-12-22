// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_protected_reads;

public class with_payload_keys : given.a_protected_read_model
{
    CompilationResult<SemanticCompilation> _result;

    void Because() => _result = Bind(Source.Replace("from Recorded", "from Recorded key value", StringComparison.Ordinal));

    [Fact] void should_refuse_event_payload_routing() => Refusal(_result, SemanticDecisionReadRefusal.PayloadKey);

    [Fact]
    void should_direct_the_author_to_record_a_fact_on_the_views_event_source() =>
        _result.Diagnostics.ShouldContain(diagnostic =>
            diagnostic.Code == Diagnostics.DiagnosticCodes.UnprotectableDecisionRead &&
            diagnostic.Message.Contains("Append a fact to the event source the view is keyed by", StringComparison.Ordinal));
}
