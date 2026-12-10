// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax.Captures;

namespace Cratis.Screenplay.for_ScreenplayCompiler;

public class when_compiling_a_capture_appending_event_type_ids : given.a_compiler
{
    const string Source =
        """
        capture VesselRegister
          source api
            api VesselRegister
            route /vessels
            poll 1m
          key id
          append vessel-registered
            when added
              name = $.name
          append vessel-renamed
            when name
              name = $.name
          append ImoNumberCorrected
            when imo
              imoNumber = $.imo
          append imo_checked
            when imo
              imoNumber = $.imo
          children voyages identified by id
            append voyage-added
              when added
                id = $.id
          nested owner
            append owner-changed
              when name
                name = $.name
        """;

    CompilationResult<CaptureSyntax> _result;

    void Because() => _result = _compiler.CompileCapture(Source);

    [Fact] void should_succeed() => _result.Success.ShouldBeTrue();
    [Fact] void should_have_no_diagnostics() => _result.Diagnostics.ShouldBeEmpty();
    [Fact] void should_keep_a_kebab_case_event_type_id() => _result.Value!.Appends.Select(_ => _.Event).ShouldContain("vessel-registered");
    [Fact] void should_keep_another_kebab_case_event_type_id() => _result.Value!.Appends.Select(_ => _.Event).ShouldContain("vessel-renamed");
    [Fact] void should_keep_an_identifier_event_type_id() => _result.Value!.Appends.Select(_ => _.Event).ShouldContain("ImoNumberCorrected");
    [Fact] void should_keep_an_event_type_id_with_underscores() => _result.Value!.Appends.Select(_ => _.Event).ShouldContain("imo_checked");
    [Fact] void should_keep_a_kebab_case_event_type_id_of_a_child() => _result.Value!.Children.Single().Appends.Single().Event.ShouldEqual("voyage-added");
    [Fact] void should_keep_a_kebab_case_event_type_id_of_a_nested_object() => _result.Value!.Nested.Single().Appends.Single().Event.ShouldEqual("owner-changed");
}
