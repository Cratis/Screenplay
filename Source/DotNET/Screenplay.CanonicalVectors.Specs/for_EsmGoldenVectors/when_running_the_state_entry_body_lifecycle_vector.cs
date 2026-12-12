// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.CanonicalCorpus;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;

namespace Cratis.Screenplay.CanonicalVectors.Specs.for_EsmGoldenVectors;

public class when_running_the_state_entry_body_lifecycle_vector : Specification
{
    SemanticLifecycleSpecificationResult _result = null!;

    void Because()
    {
        var model = SemanticModelSerializer.Deserialize(EsmGoldenVectors.LifecycleV57R2.Bytes.AsSpan());
        _result = SemanticLifecycleRunner.RunAll(model).Single(result => result.Owner == "ParcelFlow" && result.Name == "PackingBooksAPickup");
    }

    [Fact]
    void should_pass_and_report_the_frozen_body_requirement_as_unevaluated()
    {
        _result.Passed.ShouldBeTrue();
        _result.Unevaluated.Single().ShouldContain("06c81f632860ee76fa4789591beb04a0677e57651413e5fa2e26461bff42e7cb");
    }
}
