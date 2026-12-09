// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticSpecificationRunner.when_a_protected_read_names_its_refusal;

public class without_protected_reads : Specification
{
    string[] _codes;

    void Because()
    {
        const string source =
            """
            module Accounts
              feature Closing
                slice StateChange CloseAccount
                  event AccountClosed
                  command CloseAccount
                    id String identifier
                    reads Account message "No such account"
                    produces AccountClosed
                      for id
            """;
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Accounts"));
        const string key = "legacy-read-message";
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument(key), key, "Accounts.play", source);
        _codes = [.. new SemanticModelCompiler().Compile("Accounts", SemanticDocumentSet.Create([document], catalog)).Diagnostics.Select(diagnostic => diagnostic.Code)];
    }

    [Fact] void should_refuse_a_message_that_no_refusal_can_show() => _codes.ShouldContain(DiagnosticCodes.ReadsMessageWithoutRefusal);
}
