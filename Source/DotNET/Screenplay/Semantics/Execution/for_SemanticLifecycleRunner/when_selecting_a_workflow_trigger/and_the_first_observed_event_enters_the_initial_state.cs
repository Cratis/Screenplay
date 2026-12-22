// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_lifecycles.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticLifecycleRunner.when_selecting_a_workflow_trigger;

public class and_the_first_observed_event_enters_the_initial_state : given.a_lifecycle_compilation
{
    ImmutableArray<SemanticLifecycleSpecificationResult> _results;

    void Establish() => Bind(a_lifecycle_source.Source[..a_lifecycle_source.Source.IndexOf("workflow Collect", StringComparison.Ordinal)] +
        """
        workflow Collect
          for Invoice
          trigger when InvoiceLifecycle enters Draft
            -> Tag
          action Tag invokes TagInvoice
          specification OnFirstEntry
            when append InvoiceRegistered
              for "9c858901-8a57-4791-81fe-4c455b099bc9"
              lines none
            then invokes TagInvoice
            then completes
          specification AfterFirstEntry
            given InvoiceRegistered
              for "9c858901-8a57-4791-81fe-4c455b099bc9"
              lines none
            when append InvoiceRegistered
              for "9c858901-8a57-4791-81fe-4c455b099bc9"
              lines none
        """);

    void Because() => _results = SemanticLifecycleRunner.RunAll(Model);

    [Theory]
    [InlineData("OnFirstEntry")]
    [InlineData("AfterFirstEntry")]
    void should_only_start_the_workflow_on_entry(string specification) => _results.Single(result => result.Name == specification).Failures.ShouldBeEmpty();
}
