// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticLifecycleRunner.when_running_compute_bodies;

public class and_two_event_triggers_have_the_same_payload_shape : given.a_compute_workflow
{
    const string Invoice = "9c858901-8a57-4791-81fe-4c455b099bc9";

    void Because()
    {
        var nodes = Nodes.Replace("  trigger Started manual\n    -> Risk\n", "  trigger Flagged on InvoiceFlagged\n    -> Risk\n  trigger Tagged on InvoiceTagged\n    -> Risk\n  trigger Started manual\n    -> Risk\n", StringComparison.Ordinal);
        Run(nodes, "    then completes\n" + Appending("Flagging", "InvoiceFlagged") + Appending("Tagging", "InvoiceTagged"), Provider);
    }

    [Fact] void should_name_no_event_for_the_manual_start() => Contexts.Count(context => context.TriggerEvent is null && context.TriggerEventRevision is null).ShouldEqual(1);
    [Fact] void should_name_the_first_event() => Contexts.Count(context => context.TriggerEvent == Event("InvoiceFlagged").Id && context.TriggerEventRevision == Event("InvoiceFlagged").Revision).ShouldEqual(1);
    [Fact] void should_name_the_second_event() => Contexts.Count(context => context.TriggerEvent == Event("InvoiceTagged").Id && context.TriggerEventRevision == Event("InvoiceTagged").Revision).ShouldEqual(1);

    static string Appending(string name, string @event) =>
        $"  specification {name}\n    given InvoiceRegistered\n      for \"{Invoice}\"\n      lines\n        item\n          sku = \"A\"\n    when append {@event}\n      for \"{Invoice}\"\n    then completes\n";

    SemanticEventContract Event(string name) => Model.Application.Modules.SelectMany(module => module.Features).SelectMany(feature => feature.Slices).SelectMany(slice => slice.Events).Single(contract => contract.Name == name);
}
