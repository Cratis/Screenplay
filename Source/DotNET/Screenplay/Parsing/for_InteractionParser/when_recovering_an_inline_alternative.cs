// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_InteractionParser;

public class when_recovering_an_inline_alternative : Specification
{
    ParserContext _context;
    BehaviorSyntax? _behavior;

    void Establish() => _context = new(new(SourceLineSplitter.Split("on click\n  when item.enabled == true execute Save")));

    void Because() => _behavior = InteractionParser.ParseInlineBehavior(_context, _context.Reader.TakeSignificant());

    [Fact] void should_retain_the_execute_action() => _behavior!.Bindings.Single().Alternatives.Single().Actions.OfType<ExecuteCommandActionSyntax>().Single().Command.ShouldEqual("Save");
    [Fact] void should_report_the_shorthand_once() => _context.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldEqual([DiagnosticCodes.InlineInteractionAlternative]);
}
