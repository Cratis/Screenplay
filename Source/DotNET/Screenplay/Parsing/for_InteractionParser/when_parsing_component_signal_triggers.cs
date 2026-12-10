// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_InteractionParser;

public class when_parsing_component_signal_triggers : Specification
{
    const string Source = """
        screen Home
          on chosen
            navigate back
          component BuiltIn ordinary
            on chosen
              navigate back
          component App.Card extension
            on chosen
              navigate back
        """;

    ParserContext _context;
    ScreenSyntax _screen;

    void Establish() => _context = new(new(SourceLineSplitter.Split(Source)));

    void Because() => _screen = ScreenParser.Parse(_context, _context.Reader.TakeSignificant());

    [Fact] void should_omit_the_standalone_signal_binding() => _screen.Directives.OfType<ScreenBehaviorSyntax>().ShouldBeEmpty();
    [Fact] void should_omit_the_builtin_component_signal_binding() => _screen.Directives.OfType<ScreenComponentSyntax>().First().Behaviors.ShouldBeEmpty();
    [Fact] void should_keep_the_extension_component_signal_binding() => _screen.Directives.OfType<ScreenComponentSyntax>().Last().Behaviors.Single().Bindings.Single().Trigger.ShouldEqual(new ApplicationTriggerInteractionTriggerSyntax("chosen", new SourceLocation(8, 5)));
    [Fact] void should_report_only_the_signals_outside_the_extension_component() => _context.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldEqual([DiagnosticCodes.InvalidInteractionTrigger, DiagnosticCodes.InvalidInteractionTrigger]);
}
