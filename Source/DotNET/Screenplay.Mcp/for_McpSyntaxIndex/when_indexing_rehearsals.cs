// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpSyntaxIndex;

public class when_indexing_rehearsals : Specification
{
    McpSyntaxIndex _index;

    void Because()
    {
        var application = new ScreenplayCompiler().Compile("""
            audience Preview
            rehearsal Staging
              description "Against partners' test systems"
              grants Preview
              suspends Shop/Counter
            module Shop
              feature Counter
                slice StateChange Refund
                  command Refund
                    produces Refunded
                  event Refunded
            """).Value!;
        _index = new();
        _index.VisitApplication(application);
        _index.Complete(application);
    }

    [Fact] void should_list_the_rehearsal_as_a_declaration() => _index.Declarations.Single(declaration => declaration.Kind == "Rehearsal").Name.ShouldEqual("Staging");
    [Fact] void should_resolve_the_audience_the_rehearsal_grants() => _index.Resolve(_index.References.Single(reference => reference.Role == "rehearsalGrants")).Single().Name.ShouldEqual("Preview");
}
