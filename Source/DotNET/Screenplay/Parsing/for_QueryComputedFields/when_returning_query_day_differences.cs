// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.given;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Parsing.for_QueryComputedFields;

public class when_returning_query_day_differences : Specification
{
    string _source;
    ApplicationSyntax _application;
    ApplicationSyntax _reparsed;
    IEnumerable<Diagnostic> _bindingDiagnostics;
    IEnumerable<Diagnostic> _diagnostics;

    void Establish() => _source = File.ReadAllText(Fixture());

    void Because()
    {
        var compiler = new ScreenplayCompiler();
        var result = compiler.Compile(_source);
        _diagnostics = result.Diagnostics;
        _application = result.Value!;
        _reparsed = compiler.Compile(new ScreenplayPrinter().Print(_application)).Value!;
        var workspace = ScreenplayWorkspace.Create(
            "Billing",
            [WorkspaceDocument.Create("billing", PortablePlayPath.Parse("billing.play"), Encoding.UTF8.GetBytes(_source))],
            SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Billing")));
        _bindingDiagnostics = workspace.Compilation.Diagnostics;
    }

    [Fact] void should_admit_the_list_and_detail_screens_without_diagnostics() => _diagnostics.ShouldBeEmpty();

    [Fact] void should_keep_the_day_differences_when_printed_and_reparsed() => SyntaxJson.StructurallyEqual(_application, _reparsed).ShouldBeTrue();

    [Fact]
    void should_refuse_execution_at_each_computed_field_declaration() =>
        _bindingDiagnostics.Where(diagnostic => diagnostic.Code == DiagnosticCodes.UnsupportedSemanticSyntax && diagnostic.Message.Contains("#1600", StringComparison.Ordinal))
            .Select(diagnostic => diagnostic.Location.Line).ShouldEqual(SyntaxNodes.Under(_application).OfType<QueryComputedFieldSyntax>().Select(field => field.Location.Line));

    static string Fixture([CallerFilePath] string path = "")
    {
        var directory = Directory.GetParent(path);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "Documentation")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory!.FullName, "Source/Screenplay/Compiler/Conformance/query-computed-fields.play");
    }
}
