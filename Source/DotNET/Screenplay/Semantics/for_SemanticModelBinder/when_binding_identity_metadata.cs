// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_identity_metadata : given.a_semantic_binder
{
    const string Source =
        """
        module Projects
          feature Registration
            slice StateChange RegisterProject
              command RegisterProject
                projectId Uuid identifier
                produces ProjectRegistered
                  for projectId
                  name = "Example"
              event ProjectRegistered
                name String
        """;
    const string Metadata = "identity\n  department String from claim \"department\"\n";
    CompilationResult<SemanticCompilation> _without;
    CompilationResult<SemanticCompilation> _with;

    void Because()
    {
        _without = Bind(Source);
        _with = Bind(Metadata + Source);
    }

    [Fact] void should_bind_metadata_without_diagnostics() => _with.Diagnostics.ShouldBeEmpty();
    [Fact] void should_keep_the_version_of_a_model_without_identity() => _without.Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V2);

    [Theory]
    [InlineData("name String", "department String", true)]
    [InlineData("name String", "department String optional", false)]
    [InlineData("name Bool", "department String", false)]
    void should_only_map_a_compatible_identity_detail(string target, string detail, bool admitted)
    {
        var source = "identity\n  " + detail + " from claim \"department\"\n" + Source
            .Replace("name = \"Example\"", "name = $identity.department", StringComparison.Ordinal)
            .Replace("name String", target, StringComparison.Ordinal);
        var result = Bind(source);
        result.Success.ShouldEqual(admitted);
        if (!admitted)
        {
            result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.InvalidSemanticBinding);
            return;
        }

        var model = result.Value!.Model;
        var mapping = model.Application.Modules.Single().Features.Single().Slices.Single().Commands.Single().Produces.Single().Mappings.Single();
        mapping.Source.ShouldBeOfExactType<SemanticIdentityDetailExpression>();
        ((SemanticIdentityDetailExpression)mapping.Source).Detail.ShouldEqual("department");
    }

    [Theory]
    [InlineData("produces ProjectRegistered\n          for projectId\n          name = $identity.department.name")]
    [InlineData("produces when projectId == $identity.department\n          ProjectRegistered\n            for projectId\n            name = \"Example\"")]
    [InlineData("produces ProjectRegistered\n          for projectId\n          tag $identity.department\n          name = \"Example\"")]
    void should_refuse_executable_detail_reads(string production)
    {
        var source = Metadata + "module Projects\n  feature Registration\n    slice StateChange RegisterProject\n      command RegisterProject\n        projectId Uuid identifier\n        " + production + "\n      event ProjectRegistered\n        name String";
        var parsed = new ScreenplayCompiler().Compile(source);
        parsed.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        var result = Bind(source);
        result.Success.ShouldBeFalse();
        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.UnsupportedSemanticSyntax);
    }
}
