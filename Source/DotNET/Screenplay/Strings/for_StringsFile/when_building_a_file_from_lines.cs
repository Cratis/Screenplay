// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings.for_StringsFile;

public class when_building_a_file_from_lines : Specification
{
    StringsFile _file;

    void Because() => _file = StringsFile.FromLines([new StringsComment(" Translator note"), new StringsEntry("title", "Title")]);

    [Fact] void should_keep_the_note_before_the_entry() => _file.Write().ShouldEqual("// Translator note\ntitle = \"Title\"\n");
    [Fact] void should_expose_only_assignments_as_entries() => _file.Entries.SequenceEqual([new StringsEntry("title", "Title")]).ShouldBeTrue();
}
