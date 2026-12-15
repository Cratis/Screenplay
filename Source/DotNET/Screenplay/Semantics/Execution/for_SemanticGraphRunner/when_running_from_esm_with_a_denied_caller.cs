// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticGraphRunner;

public class when_running_from_esm_with_a_denied_caller : for_SemanticModelBinder.given.a_semantic_binder
{
    const string Source = """
        policy IsTheReader
          require claim "userName" matches reader

        module Directory
          feature People
            slice StateView Profile
              graph Profiles
                node Profile
                  reader String key
              readmodel ProfileRow
                reader String key
              query MyProfile => ProfileRow[] graph Profiles
                by reader String
                authorize IsTheReader
                match profile:Profile
                where profile.reader = $reader
                return
                  reader = profile.reader

              specification NotTheReader
                given caller
                  authenticated
                  claim "userName" = "bob"
                given graph Profiles
                  has node Profile "alice"
                then query MyProfile
                  arguments
                    reader = "alice"
                then denied
        """;

    SemanticGraphSpecificationResult _result;

    void Because()
    {
        var result = Bind(Source);
        result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        var model = SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(result.Value!.Model));
        _result = SemanticGraphRunner.RunAll(model).Single();
    }

    [Fact] void should_assert_the_query_denial() => _result.Failures.ShouldBeEmpty();
}
