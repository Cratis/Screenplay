// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings.for_StringsFile;

public class when_writing_blank_lines : Specification
{
    string _written;

    void Because() => _written = StringsFile.Parse("\n// Header\n\n\n\nkey = \"Value\"\n\n").Write();

    [Fact] void should_keep_only_one_blank_between_groups() => _written.ShouldEqual("// Header\n\nkey = \"Value\"\n");
}
