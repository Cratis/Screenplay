// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_describing_a_performed_query;

public class and_the_executable_model_is_serialized : given.a_performed_query
{
    string _hash;

    void Because() => _hash = System.Text.Encoding.UTF8.GetString(SemanticModelSerializer.Serialize(_result.Value!.Model));

    [Fact] void should_bind() => _result.Success.ShouldBeTrue();
    [Fact] void should_list_the_performed_query_with_an_operation_identity_in_esm_v79() => _hash.ShouldContain("\"performedQueries\":[{\"id\":");
}
