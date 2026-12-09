// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticSpecificationRunner.when_a_protected_read_names_its_refusal;

public class with_a_strings_key : given.a_protected_read_run
{
    void Because() => Run("reads Account message $strings.accounts.missing", "\"$strings.accounts.missing\"");

    [Fact] void should_pass_the_key_assertion() => _run.Passed.ShouldBeTrue();
    [Fact] void should_mark_the_rejection_as_a_string_key() => ((SemanticRejected)_run.Execution).MessageIsStringKey.ShouldBeTrue();
    [Fact] void should_keep_the_key_verbatim() => ((SemanticRejected)_run.Execution).Details.ShouldEqual("$strings.accounts.missing");
}
