// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.for_SemanticModelBinder.given;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_separate_anonymous_and_mapped_policy_lines : a_performed_query_with_mapped_authorization
{
    readonly ScreenplayCompiler _compiler = new();
    ApplicationSyntax _original;
    CompilationResult<ApplicationSyntax> _reparsed;

    void Establish() => _original = _compiler.Parse(Source).Value!;

    void Because() => _reparsed = _compiler.Parse(new ScreenplayPrinter().Print(_original));

    [Fact]
    void should_parse_with_the_mapping_on_buyers_only()
    {
        _reparsed.Success.ShouldBeTrue();
        var query = _reparsed.Value!.Modules.Single().Features.Single().Slices.Single().Queries.Single();
        var policies = query.Authorize!.References().ToArray();

        policies.Select(policy => policy.Name).ShouldEqual(["Anyone", "Buyers"]);
        (policies[0].Mappings ?? []).ShouldBeEmpty();
        policies[1].Mappings!.Select(mapping => (mapping.Input, mapping.Property)).ShouldEqual([("buyer", "orderId")]);
    }
}
