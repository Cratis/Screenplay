// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_a_caller_sourced_graph_query : given.a_semantic_binder
{
    const string Source = """
        concept Username : String

        module Directory
          feature People
            slice StateView MyProfile
              graph Profiles
                node Profile
                  username Username key
              readmodel ProfileRow
                username Username key
              query MyProfile => ProfileRow[] graph Profiles
                by reader Username from $identity.userName
                match profile:Profile
                where profile.username = $reader
                return
                  username = profile.username
        """;

    CompilationResult<SemanticCompilation> _result;

    void Because() => _result = Bind(Source);

    [Fact] void should_refuse_the_unsupported_caller_source() => _result.Diagnostics.Any(diagnostic => diagnostic is { Severity: DiagnosticSeverity.Error, Code: "PLAY1240" }).ShouldBeTrue();
}
