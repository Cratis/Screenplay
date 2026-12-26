// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceAuthoring;

public class when_repairing_action_subjects : Specification
{
    const string Source = """
        concept ItemId : Uuid
        module Work
          feature Items
            slice StateView List
              readmodel Row
                itemId ItemId key
              command Retry
                itemId ItemId
              query Rows => Row[]
              screen List
                data Row[] via query Rows
                action Retry
        """;
    const string FreeScreen = """
        shape RetryShape
          itemId ItemId
        screen Shared
          data RetryShape[]
          action Work.Items.List.Retry
        """;
    ScreenplayWorkspace _workspace;
    WorkspaceSyntaxIndex _index;

    void Establish()
    {
        _workspace = CreateWorkspace(Source);
        _index = WorkspaceSyntaxIndex.Create(_workspace);
    }

    [Fact]
    void should_offer_both_exact_migration_choices()
    {
        var diagnostic = _index.RepairableDiagnostics.Single(value => value.Code == DiagnosticCodes.ChangedActionSubject);
        var repairs = WorkspaceDiagnosticRepairs.Find(_index, _workspace.Revision, diagnostic);
        repairs.Length.ShouldEqual(3);
        repairs.Select(repair => repair.Title).ShouldContain("Keep legacy row bindings explicitly");
    }

    [Fact]
    void should_preview_an_explicit_subject_without_mutating_the_snapshot()
    {
        var repair = Inference();
        var result = WorkspaceDiagnosticRepairs.ProposeRepair(_workspace, repair, Request());
        result.Accepted.ShouldBeTrue();
        result.Workspace!.Documents.Single().Text.ShouldContain("action Retry for screen");
        _workspace.Documents.Single().Text.ShouldEqual(Source);
        result.AuthoringDiagnostics.Any(value => string.Equals(value.Code, DiagnosticCodes.InferredActionSubject, StringComparison.Ordinal) || string.Equals(value.Code, DiagnosticCodes.ChangedActionSubject, StringComparison.Ordinal)).ShouldBeFalse();
    }

    [Fact]
    void should_encode_the_legacy_row_mapping_explicitly()
    {
        var diagnostic = _index.RepairableDiagnostics.Single(value => value.Code == DiagnosticCodes.ChangedActionSubject);
        var repair = WorkspaceDiagnosticRepairs.Find(_index, _workspace.Revision, diagnostic).Single(value => value.Title == "Keep legacy row bindings explicitly");
        var result = WorkspaceDiagnosticRepairs.ProposeRepair(_workspace, repair, Request());
        result.Accepted.ShouldBeTrue();
        result.Workspace!.Documents.Single().Text.ShouldContain("action Retry for item");
        result.Workspace.Documents.Single().Text.ShouldContain("with itemId from item.itemId");
        result.AuthoringDiagnostics.Any(value => value.Code == DiagnosticCodes.ChangedActionSubject).ShouldBeFalse();
    }

    [Fact]
    void should_refuse_stale_revisions() => WorkspaceDiagnosticRepairs.ProposeRepair(_workspace, Inference(), Request() with { ExpectedRevision = default }).Conflicts.Single().Kind.ShouldEqual(WorkspaceConflictKind.StaleWorkspaceRevision);

    [Fact]
    void should_require_formatting_consent() => WorkspaceDiagnosticRepairs.ProposeRepair(_workspace, Inference(), Request() with { Formatting = WorkspaceAuthoringFormatting.PreserveExactSource }).Conflicts.Single().Kind.ShouldEqual(WorkspaceConflictKind.FormattingConsentRequired);

    [Fact]
    void should_make_the_screen_subject_explicit_for_a_free_screen_need()
    {
        var source = $"{Source}\n{FreeScreen}";
        var workspace = CreateWorkspace(source);
        var line = FreeScreenAction(source).Location.Line;
        new ScreenplayCompiler().Compile(source).Diagnostics.ShouldNotContain(value => value.Code == DiagnosticCodes.UnresolvedActionSubject);
        var index = WorkspaceSyntaxIndex.Create(workspace);
        var diagnostic = index.RepairableDiagnostics.Single(value => value.Code == DiagnosticCodes.InferredActionSubject && value.Location.Line == line);
        var repair = WorkspaceDiagnosticRepairs.Find(index, workspace.Revision, diagnostic).Single();
        var result = WorkspaceDiagnosticRepairs.ProposeRepair(workspace, repair, Request(workspace));
        result.Accepted.ShouldBeTrue();
        var action = FreeScreenAction(result.Workspace!.Documents.Single().Text);
        action.Subject.ShouldEqual(ScreenActionSubjectKind.Screen);
        action.Inputs.ShouldBeEmpty();
    }

    WorkspaceDiagnosticRepair Inference() => WorkspaceDiagnosticRepairs.Find(_index, _workspace.Revision, _index.RepairableDiagnostics.Single(value => value.Code == DiagnosticCodes.InferredActionSubject)).Single();

    static ScreenActionSyntax FreeScreenAction(string source) => new ScreenplayCompiler().Compile(source).Value!.Screens.Single().Directives.OfType<ScreenActionSyntax>().Single();

    static ScreenplayWorkspace CreateWorkspace(string source) => ScreenplayWorkspace.Create("Model", [WorkspaceDocument.Create("model", PortablePlayPath.Parse("model.play"), Encoding.UTF8.GetBytes(source))], SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Model")));

    WorkspaceAuthoringRequest Request(ScreenplayWorkspace? workspace = null) => new()
    {
        ExpectedRevision = (workspace ?? _workspace).Revision,
        ExpectedCatalogRevision = (workspace ?? _workspace).IdentityCatalog.Revision,
        Validation = WorkspaceAuthoringValidation.Authoring,
        Formatting = WorkspaceAuthoringFormatting.CanonicalizeTouchedDocuments
    };
}
