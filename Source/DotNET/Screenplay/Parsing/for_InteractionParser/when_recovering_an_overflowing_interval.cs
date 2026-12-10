// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_InteractionParser;

public class when_recovering_an_overflowing_interval : Specification
{
    const string Source = """
        behavior Recovery
          on interval 2147483648 seconds
            navigate back
          on interval 2147483647 seconds
            navigate back
          on leave
            navigate back
        """;

    ParserContext _context;
    BehaviorSyntax _behavior;

    void Establish() => _context = new(new(SourceLineSplitter.Split(Source)));

    void Because() => _behavior = InteractionParser.ParseBehavior(_context, _context.Reader.TakeSignificant());

    [Fact] void should_report_the_invalid_trigger_once() => _context.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldEqual([DiagnosticCodes.InvalidInteractionTrigger]);
    [Fact] void should_omit_the_overflow_and_keep_the_maximum_amount() => _behavior.Bindings.Select(binding => binding.Trigger).OfType<IntervalInteractionTriggerSyntax>().Single().Amount.ShouldEqual(int.MaxValue);
    [Fact] void should_keep_the_following_binding() => _behavior.Bindings.Last().Trigger.ShouldBeOfExactType<BuiltInInteractionTriggerSyntax>();
}
