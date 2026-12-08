// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings.for_StringsFile;

public class when_writing_a_file_without_comments : Specification
{
    const string Aligned = "title  = \"Title\"\nbutton = \"Open\"\n";

    string _written;

    void Because() => _written = StringsFile.Parse("\n title=\"Title\"\r\n\r\nbutton =\"Open\"\n\n").Write();

    [Fact] void should_keep_the_original_compact_output() => _written.ShouldEqual(Aligned);
}
