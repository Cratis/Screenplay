// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticGraphRunner;

public class when_running_an_authorized_query_from_v82_esm : for_SemanticModelBinder.given.a_semantic_binder
{
    const string Source = """
        policy SignedIn
          require authenticated

        module Directory
          feature People
            slice StateView Profiles
              event PersonRenamed
                personId Uuid
                name String
              readmodel PersonSummary
                personId Uuid key
                name String
              projection Summary => PersonSummary
                from PersonRenamed key personId update only
                  name = name

              graph People
                node Person
                  name String key
              readmodel ProfileRow
                name String key
              query ListProfiles => ProfileRow[] graph People
                authorize SignedIn
                match person:Person
                return
                  name = person.name

              specification ListsProfiles
                given graph People
                  has node Person "alice"
                then query ListProfiles
                  result
                    name = "alice"
        """;

    ExecutableSemanticModel _model;
    SemanticGraphSpecificationResult _result;

    void Establish()
    {
        var result = Bind(Source);
        result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        _model = SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(result.Value!.Model));
        _model.SemanticVersion.ShouldEqual(SemanticVersion.V82);
    }

    void Because() => _result = SemanticGraphRunner.RunAll(_model).Single();

    [Fact] void should_assert_the_query_result_without_a_caller_fixture() => _result.Failures.ShouldBeEmpty();
}
