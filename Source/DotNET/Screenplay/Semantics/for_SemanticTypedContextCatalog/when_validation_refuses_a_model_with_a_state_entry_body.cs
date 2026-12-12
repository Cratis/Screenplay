// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.given;
using Cratis.Screenplay.Semantics.for_SemanticTypedContextCatalog.given;

namespace Cratis.Screenplay.Semantics.for_SemanticTypedContextCatalog;

public class when_validation_refuses_a_model_with_a_state_entry_body : a_semantic_binder
{
    const string Model = a_state_entry_body_model.Source + "\n" + """
        module Recording
          feature Packing
            slice StateChange RecordPacking
              command RecordPacking
                produces PackingRecorded
              event PackingRecorded
              specification MissingOutcome
                when RecordPacking
        """;

    CompilationResult<SemanticCompilation> _result;

    void Because() => _result = Bind(Model);

    [Fact]
    void should_report_the_validation_failure() =>
        _result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidSemanticBinding);

    [Fact]
    void should_keep_the_implementation_requirement() =>
        _result.ImplementationRequirements.ShouldContain(requirement => requirement.Role == SemanticImplementationRole.StateEntryBody);

    [Fact]
    void should_not_publish_a_state_entry_context() => _result.TypedContextDescriptors.ShouldBeEmpty();

    [Fact]
    void should_keep_the_legacy_sidecar_revision()
    {
        using var sidecar = JsonDocument.Parse(SemanticTypedContextSerializer.Serialize(_result.TypedContextDescriptors));
        sidecar.RootElement.GetProperty("contractRevision").GetUInt32().ShouldEqual(1u);
    }
}
