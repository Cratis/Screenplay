// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Comparison;
using Cratis.Screenplay.for_Documentation.given;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.for_Samples;

public class when_registering_a_draft_invoice_with_an_audit_identity : Specification
{
    ExecutableSemanticModel _model;
    SemanticSpecificationRun _run;

    void Because()
    {
        var root = Directory.GetParent(DocumentationExamples.Root())!.FullName;
        var source = File.ReadAllText(Path.Combine(root, "Samples/Invoicing/invoicing.play"));
        var workspace = ComparedModel.FromSources("Invoicing", new Dictionary<string, string> { ["invoicing.play"] = source }).Workspace;
        var compilation = workspace.Compilation;
        Assert.True(compilation.Success, string.Join('\n', compilation.Diagnostics.Select(diagnostic => diagnostic.Message)));
        _model = SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(compilation.Value!.Model));
        var plan = SemanticExecutionPlan.Compile(_model).Plan!;
        var specification = plan.Specifications.Values.Single(candidate => candidate.Name == "RegisteringADraftInvoice");
        _run = new SemanticSpecificationRunner().Run(plan, specification.Id);
    }

    [Fact] void should_admit_the_invoicing_model_at_v85() => _model.SemanticVersion.ShouldEqual(SemanticVersion.V85);

    [Fact] void should_record_the_authored_audit_name() => Assert.True(_run.Passed, string.Join('\n', _run.Failures));
}
