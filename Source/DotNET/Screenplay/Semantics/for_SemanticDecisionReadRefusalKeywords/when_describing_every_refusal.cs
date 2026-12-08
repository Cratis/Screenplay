// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticDecisionReadRefusalKeywords;

public class when_describing_every_refusal : Specification
{
    string[] _withoutRemedy = [];

    void Because() => _withoutRemedy = Enum.GetValues<SemanticDecisionReadRefusal>()
        .Where(refusal => string.IsNullOrWhiteSpace(refusal.Remedy()))
        .Select(refusal => refusal.Keyword())
        .ToArray();

    [Fact] void should_give_every_refusal_a_remedy() => _withoutRemedy.ShouldBeEmpty();
}
