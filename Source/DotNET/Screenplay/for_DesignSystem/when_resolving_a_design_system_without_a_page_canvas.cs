// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Design;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.for_DesignSystem;

public class when_resolving_a_design_system_without_a_page_canvas : given.a_compiler
{
    CompilationResult<ApplicationSyntax> _result;
    ResolvedDesignTheme _resolved;

    void Because()
    {
        _result = _compiler.Compile(given.a_design_system_document.Source);
        var application = _result.Value!;
        _resolved = DesignSystemResolver.Resolve(application, application.UiProfiles!.Single())!;
    }

    [Fact] void should_compile_without_diagnostics() => _result.Diagnostics.ShouldBeEmpty();
    [Fact] void should_resolve() => _resolved.ShouldNotBeNull();
    [Fact] void should_have_no_shell_component() => _resolved.Components.Any(_ => _.Name == "Shell").ShouldBeFalse();
    [Fact] void should_report_no_problems() => _resolved.Problems.ShouldBeEmpty();
}
