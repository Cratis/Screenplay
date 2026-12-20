// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;

namespace Cratis.Screenplay.Workspaces.for_ModelNotesStore;

public class when_recording_evidence : Specification
{
    ApplicationIdentity _application;
    ModelNote _evidence = null!;
    ModelNotesRead _read = null!;
    Exception? _missingReference;
    Exception? _trackedReference;

    void Establish()
    {
        _application = ApplicationIdentity.Create("Projects");
        _evidence = new(ModelNotesStore.NewId(), "evidence", "Observed POST /api/projects in evidence.json", new(Application: true), null, "author", DateTimeOffset.UtcNow, [new("E-012"), new("E-044")], null);
    }

    void Because()
    {
        _read = ModelNotesStore.ReadBytes(ModelNotesStore.Serialize(Document(_evidence)), _application);
        _missingReference = Catch.Exception(() => ModelNotesStore.Serialize(Document(_evidence with { Refs = [] })));
        _trackedReference = Catch.Exception(() => ModelNotesStore.Serialize(Document(_evidence with { Refs = [new("E-012") { Tracker = "github" }] })));
    }

    [Fact] void should_read_the_evidence() => _read.Status.ShouldEqual("ok");
    [Fact] void should_keep_the_kind() => _read.Document!.Notes[0].Kind.ShouldEqual("evidence");
    [Fact] void should_keep_the_evidence_ids() => _read.Document!.Notes[0].Refs.Select(reference => reference.Id).ShouldEqual(new[] { "E-012", "E-044" });
    [Fact] void should_refuse_evidence_without_a_reference() => _missingReference.ShouldBeOfExactType<InvalidModelNotes>();
    [Fact] void should_refuse_a_tracker_on_evidence() => _trackedReference.ShouldBeOfExactType<InvalidModelNotes>();

    ModelNotesDocument Document(ModelNote note) => new(_application.ToString(), [note]);
}
