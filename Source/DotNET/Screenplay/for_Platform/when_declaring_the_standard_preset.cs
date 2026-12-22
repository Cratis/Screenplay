// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Agents;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Serialization;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.for_Platform;

public class when_declaring_the_standard_preset : given.a_platform_model
{
    [Fact]
    void should_record_the_marker_without_changing_agent_capabilities_or_executable_bytes()
    {
        const string source = Standard + "\n" + Model;
        var parsed = Compiler.Compile(source);
        parsed.Success.ShouldBeTrue();
        parsed.Value!.Platform!.Preset.ShouldEqual(PlatformPreset.Standard);
        parsed.Value.Platform.Location.Line.ShouldEqual(1);

        var marked = Bind(source);
        marked.Success.ShouldBeTrue();
        marked.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.ReportOnlySemanticSyntax &&
            diagnostic.Severity == DiagnosticSeverity.Information && diagnostic.Location.Line == 1);

        var baseline = Bind(Model);
        baseline.Success.ShouldBeTrue();
        var operation = AgentCapabilities.From(marked)!.Operations.Single();
        var original = AgentCapabilities.From(baseline)!.Operations.Single();
        operation.QualifiedName.ShouldEqual("Sales.Invoices.Issuing.Issue");
        operation.ShouldEqual(original with { Path = operation.Path });
        operation.Path.SequenceEqual(original.Path).ShouldBeTrue();
        SemanticModelSerializer.Serialize(marked.Value!.Model).SequenceEqual(SemanticModelSerializer.Serialize(baseline.Value!.Model)).ShouldBeTrue();
    }

    static CompilationResult<SemanticCompilation> Bind(string source)
    {
        var identities = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Invoicing"));
        var document = SemanticSourceDocument.Create(identities.ResolveDocument("application"), "application", "application.play", source);
        return new SemanticModelCompiler().Compile("Invoicing", SemanticDocumentSet.Create([document], identities));
    }
}
