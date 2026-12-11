// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings.for_StringsFile;

public class when_parsing_and_writing_comments : Specification
{
    const string Source = "// Header\r\n\r\nshort = \"Short\"\r\n  // Attached note\r\nlong.key = \"Long\"\r\n\r\n// Last note";
    const string Written = "// Header\n\nshort    = \"Short\"\n// Attached note\nlong.key = \"Long\"\n\n// Last note\n";

    StringsFile _file;
    string _written;
    StringsFile _reparsed;

    void Because()
    {
        _file = StringsFile.Parse(Source);
        _written = _file.Write();
        _reparsed = StringsFile.Parse(_written);
    }

    [Fact] void should_keep_the_comments_in_place() => _written.ShouldEqual(Written);
    [Fact]
    void should_keep_entries_comments_and_blank_lines_in_order() => _file.Lines.SequenceEqual([
        new StringsComment(" Header"),
        new StringsBlankLine(),
        new StringsEntry("short", "Short"),
        new StringsComment(" Attached note"),
        new StringsEntry("long.key", "Long"),
        new StringsBlankLine(),
        new StringsComment(" Last note")]).ShouldBeTrue();
    [Fact] void should_round_trip_the_lines() => _reparsed.Lines.SequenceEqual(_file.Lines).ShouldBeTrue();
    [Fact] void should_write_the_same_text_on_a_second_pass() => _reparsed.Write().ShouldEqual(_written);
}
