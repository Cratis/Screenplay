// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticSpecificationRunner.when_a_protected_read_names_its_refusal.given;

public abstract class a_protected_read_run : Specification
{
    protected SemanticSpecificationRun _run;

    protected void Run(string readsLine, string expectation)
    {
        var source =
            $$"""
            command reads protected
            module Accounts
              feature Closing
                slice StateChange CloseAccount
                  event AccountOpened
                    name String
                  event AccountClosed
                  command CloseAccount
                    id String identifier
                    {{readsLine}}
                    produces AccountClosed
                      for id
                  specification RejectingAnUnknownAccount
                    when CloseAccount
                      id = "unknown"
                    then error {{expectation}}
                slice StateView Lookup
                  readmodel Account
                    id String key
                    name String
                  projection BuildAccount => Account
                    from AccountOpened
                      id = $eventSourceId
                      name = name
                    remove with AccountClosed
            """;
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Accounts"));
        const string key = "protected-read-refusal";
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument(key), key, "Accounts.play", source);
        var compilation = new SemanticModelCompiler().Compile("Accounts", SemanticDocumentSet.Create([document], catalog));
        compilation.Diagnostics.ShouldBeEmpty();
        var plan = SemanticExecutionPlan.Compile(compilation.Value!.Model).Plan!;
        _run = new SemanticSpecificationRunner().Run(plan, plan.Specifications.Values.Single().Id);
    }
}
