// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings.for_StringsFile;

public class when_creating_a_comment_with_a_line_break : Specification
{
    Exception _failure;

    void Because() => _failure = Catch.Exception(() => _ = new StringsComment("First line\nSecond line"));

    [Fact] void should_refuse_a_multiline_comment() => _failure.ShouldBeOfExactType<ArgumentException>();
}
