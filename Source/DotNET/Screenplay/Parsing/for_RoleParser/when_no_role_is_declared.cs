// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_RoleParser;

public class when_no_role_is_declared : Specification
{
    const string Source =
        """
        policy Maintainers
          require role "Maintainer"
        """;

    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Compile(Source);

    [Fact] void should_not_check_the_roles_policies_require() => _result.Diagnostics.ShouldBeEmpty();
}
