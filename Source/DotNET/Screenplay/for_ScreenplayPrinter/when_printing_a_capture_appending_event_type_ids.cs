// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax.Captures;

namespace Cratis.Screenplay.for_ScreenplayPrinter;

public class when_printing_a_capture_appending_event_type_ids : given.a_printer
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
          append ImoNumberCorrected
            when imo
              imoNumber = $.imo
        """;

    CompilationResult<CaptureSyntax> _original;
    string _printed;
    CompilationResult<CaptureSyntax> _reparsed;

    void Because()
    {
        _original = _compiler.CompileCapture(Source);
        _printed = _printer.Print(_original.Value!);
        _reparsed = _compiler.CompileCapture(_printed);
    }

    [Fact] void should_print_the_kebab_case_event_type_id_as_written() => _printed.ShouldContain("append vessel-registered");
    [Fact] void should_print_the_identifier_event_type_id_as_written() => _printed.ShouldContain("append ImoNumberCorrected");
    [Fact] void should_reparse_successfully() => _reparsed.Success.ShouldBeTrue();
    [Fact] void should_keep_the_event_type_ids() => _reparsed.Value!.Appends.Select(_ => _.Event).ShouldContainOnly("vessel-registered", "ImoNumberCorrected");
}
