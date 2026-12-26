// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_separate_anonymous_and_mapped_policy_lines : given.a_performed_query_with_mapped_authorization
{
    SemanticLogicalAuthorization _authorization;

    void Because()
    {
        // The executable model refuses the composite at the current ESM version. The performer requirement retains its bound gate.
        var result = Bind(Source);
        var performer = result.ImplementationRequirements.Single(requirement => requirement.Role == SemanticImplementationRole.QueryPerformer);
        _authorization = (SemanticLogicalAuthorization)performer.QueryShape!.Authorization!;
    }

    [Fact]
    void should_bind_the_mapping_to_buyers_only()
    {
        var anyone = (SemanticPolicyReference)_authorization.Left;
        var buyers = (SemanticPolicyReference)_authorization.Right;

        (anyone.Name, buyers.Name).ShouldEqual(("Anyone", "Buyers"));
        anyone.Mappings.ShouldBeEmpty();
        buyers.Mappings.Select(mapping => (mapping.Input, mapping.Property)).ShouldEqual([("buyer", "orderId")]);
    }
}
