// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_InteractionParser;

public class when_recovering_deep_interactions : Specification
{
    ParserContext _context;
    BehaviorSyntax _behavior;

    void Establish()
    {
        var nested = string.Join('\n', Enumerable.Range(0, 18).Select(depth =>
            $"{new string(' ', 4 + depth * 4)}execute Save\n{new string(' ', 6 + depth * 4)}on success"));
        var source = $"behavior Recovery\n  on click\n{nested}\n  on leave\n    navigate back";
        _context = new(new(SourceLineSplitter.Split(source)));
    }

    void Because() => _behavior = InteractionParser.ParseBehavior(_context, _context.Reader.TakeSignificant());

    [Fact]
    void should_limit_the_retained_nesting_to_sixteen_actions()
    {
        var actions = _behavior.Bindings.First().Actions;
        var depth = 0;
        while (actions.SingleOrDefault() is { } action)
        {
            depth++;
            actions = action.OnSuccess;
        }

        depth.ShouldEqual(16);
    }

    [Fact] void should_report_one_diagnostic_at_the_first_excess_action() => _context.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Location.Line)).ShouldEqual([(DiagnosticCodes.InteractionNestingTooDeep, 35)]);
    [Fact] void should_keep_the_following_binding() => _behavior.Bindings.Last().Actions.Single().ShouldBeOfExactType<NavigateBackActionSyntax>();
}
