// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_lifecycles.given;

namespace Cratis.Screenplay.Semantics.for_SemanticTypedContextCatalog;

public class when_describing_a_compute_body_with_mixed_triggers : Specification
{
    CompilationResult<SemanticCompilation> _bound = null!;
    SemanticTypedContextDescriptor[] _descriptors = [];

    void Because()
    {
        var preamble = a_lifecycle_source.Source[..a_lifecycle_source.Source.IndexOf("workflow Collect", StringComparison.Ordinal)];
        var source = preamble +
            "workflow Collect\n  for Invoice\n  trigger Flagged on InvoiceFlagged\n    -> Risk\n  trigger Started manual\n    -> Risk\n  compute Risk\n    returns\n      score String\n    ```csharp\n    return new { score = \"low\" };\n    ```\n    high -> Tag\n    low -> Skip\n  action Tag invokes TagInvoice\n  action Skip invokes WriteOff\n";
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Billing"));
        const string key = "application-document";
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument(key), key, "application.play", source);
        _bound = new SemanticModelBinder(2026).Bind("Billing", new ScreenplayCompiler().Parse(source).Value!, SemanticDocumentSet.Create([document], catalog));
        _descriptors = [.. _bound.TypedContextDescriptors.Where(value => value.Role == SemanticImplementationRole.WorkflowCompute)];
    }

    [Fact] void should_describe_the_run_an_event_starts() => HasTrigger(_descriptors.Single(value => value.OperationId is not null)).ShouldBeTrue();
    [Fact] void should_describe_the_run_no_event_starts() => HasTrigger(_descriptors.Single(value => value.OperationId is null)).ShouldBeFalse();

    static bool HasTrigger(SemanticTypedContextDescriptor descriptor) => descriptor.Members.Any(member => member.Name == "Trigger");
}
