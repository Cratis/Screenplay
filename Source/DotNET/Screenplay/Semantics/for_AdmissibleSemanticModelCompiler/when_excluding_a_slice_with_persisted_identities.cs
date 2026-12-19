// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_AdmissibleSemanticModelCompiler;

public class when_excluding_a_slice_with_persisted_identities : given.persisted_catalog
{
    AdmissibleCompilationResult _result;
    AdmissibleCompilationResult _withoutCatalog;
    SemanticApplication Application => _result.Compilation.Value!.Model.Application;

    void Because()
    {
        _result = _compiler.CompileAdmissible("Example", Documents(Record + Review + Scoped, _catalog));
        _withoutCatalog = _compiler.CompileAdmissible("Example", Documents(Record + Review + Scoped, SemanticIdentityCatalog.Empty(_application)));
    }

    [Fact] void should_compile_the_subset() => _result.Compilation.Success.ShouldBeTrue();

    [Fact]
    void should_exclude_the_same_slice_as_with_no_catalog()
    {
        var exclusion = _result.Exclusions.Single();
        (exclusion.Kind, exclusion.Address).ShouldEqual((SemanticExclusionKind.Slice, "M/F/Review"));
        var withoutCatalog = _withoutCatalog.Exclusions.Single();
        (exclusion.Kind, exclusion.Address, exclusion.Cause).ShouldEqual((withoutCatalog.Kind, withoutCatalog.Address, withoutCatalog.Cause));
        exclusion.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.UnsupportedSemanticSyntax);
    }

    [Fact]
    void should_bind_the_kept_slice_and_the_shared_type_with_their_persisted_ids()
    {
        var slice = Application.Modules.Single().Features.Single().Slices.Single();
        slice.Id.ShouldEqual(_catalog.ResolveSemantic(SemanticAddress.ForSlice(_application, "M", "F", "Record")));
        Application.Types.Single().Id.ShouldEqual(_catalog.ResolveSemantic(SemanticAddress.ForCompositeType(_application, "Details")));
    }

    [Fact]
    void should_preserve_all_catalog_assignments_including_the_excluded_event_contract() =>
        SemanticIdentityCatalogSerializer.Serialize(_result.Compilation.Value!.Documents.IdentityCatalog)
            .ShouldEqual(SemanticIdentityCatalogSerializer.Serialize(_catalog));
}
