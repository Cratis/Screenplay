// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_event_routes;

public class with_a_prefixed_stream_literal : given.a_semantic_binder
{
    [Fact]
    void should_report_a_non_nfc_join_at_the_literal_mapping()
    {
        const string source = """
            eventsource Account
              identifier String
              stream Ledger
                streamId String
                prefix "e"
            module M
              feature F
                slice StateChange S
                  command C
                    id String identifier
                    stream Account.Ledger
                      streamId = "\u0301x"
                    produces event EntryRecorded
                      value String = id
            """;
        var result = Bind(source.Replace("\\u0301", "\u0301", StringComparison.Ordinal));

        result.Success.ShouldBeFalse();
        var diagnostic = result.Diagnostics.Single();
        diagnostic.Code.ShouldEqual(DiagnosticCodes.InvalidSemanticBinding);
        diagnostic.Message.ShouldEqual("A stream id text literal must be Unicode NFC.");
        diagnostic.Location.Line.ShouldEqual(12);
        diagnostic.Location.Column.ShouldEqual(11);
    }
}
