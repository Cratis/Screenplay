// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.CanonicalCorpus;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.CanonicalVectors.Specs.for_ScreenCompositionCorpus;

public class when_loading_the_v1_screen_corpus : Specification
{
    CanonicalScreenCorpusVector _corpus = null!;
    Diagnostic[] _diagnostics = [];

    CanonicalStagePlanExpectation ReleaseStagePlan => _corpus.StagePlans.Single(plan => plan.Profile == "Web");

    CanonicalTypedScreenSourceCase ReleaseCase => _corpus.TypedSourceCases.Single(sourceCase => sourceCase.Name == "screen-release-ui-positive");

    void Because()
    {
        _corpus = ScreenCompositionCorpus.V1;
        _diagnostics = [.. CompileForExecutableModel(_corpus.SourceForms.Single(form => form.Name == "single"))];
    }

    [Fact] void should_publish_the_expected_source_forms() => _corpus.SourceForms.Select(form => form.Name).ShouldEqual("single", "folder", "reordered", "relocated");
    [Fact] void should_keep_the_corpus_identity() => _corpus.Name.ShouldEqual("screen-composition/v1");
    [Fact] void should_keep_the_application_identity() => _corpus.ApplicationIdentity.ToString().ShouldEqual("app1:20ccb167f2400bc55fae1597b1a0f4d19b40841f513bd013a7fa815e9e7f2994");
    [Fact] void should_keep_the_single_document_key() => _corpus.SourceForms[0].Documents.Single().StableKey.ShouldEqual("screen-workspaces-vector");
    [Fact] void should_keep_the_folder_document_keys() => _corpus.SourceForms[1].Documents.Select(document => document.StableKey).ShouldEqual("application", "workspaces-module", "workspaces-tracking-feature", "create-work-item-slice", "rename-work-item-slice", "close-work-item-slice", "add-comment-slice", "work-item-list-slice", "work-item-details-slice", "work-item-comments-slice");
    [Fact] void should_reverse_document_order_in_the_reordered_form() => _corpus.SourceForms[2].Documents.Select(document => document.StableKey).ShouldEqual(_corpus.SourceForms[1].Documents.Reverse().Select(document => document.StableKey));
    [Fact] void should_relocate_every_document_in_the_relocated_form() => _corpus.SourceForms[3].Documents.All(document => document.DisplayPath.StartsWith("Archive/", StringComparison.Ordinal)).ShouldBeTrue();
    [Fact] void should_parse_every_source_document_without_authoring_diagnostics() => _corpus.SourceForms.SelectMany(form => form.Documents).All(document => Parse(document.Text).Success).ShouldBeTrue();
    [Fact] void should_pin_the_screen_behavior_probes() => _corpus.BehaviorProbes.Select(probe => probe.Name).ShouldEqual("master-detail-selection", "guarded-gesture", "query-rebind", "auto-manual-command-forms", "recursive-nested-hierarchy", "toolbar-dialog-url-surfaces", "package-icon-style-contract");
    [Fact] void should_publish_the_positive_typed_source_case() => _corpus.TypedSourceCases.Select(sourceCase => sourceCase.Name).ShouldEqual("screen-release-ui-positive", "screen-shell-navigation-positive", "screen-shell-navigation-runnable", "ui-profile-root-positive", "free-screens-positive", "design-system-positive", "ui-profile-appearance-deprecated", "ui-profile-root-legacy-layout", "ui-profile-quoted-theme");
    [Fact] void should_publish_real_behavior_expectations() => _corpus.BehaviorExpectations.Select(expectation => expectation.Name).ShouldEqual("selection-details", "query-rebind-clear", "native-form-validation-submit", "dialog-outlet-deep-link", "package-rendering", "browser-control-behavior", "protected-business-semantics");
    [Fact] void should_publish_mcp_edit_invariants() => _corpus.McpEditExpectations.Select(expectation => expectation.Name).ShouldEqual("mcp-edit-component-binding", "mcp-edit-dialog-action", "mcp-folder-master-detail-edit", "mcp-folder-dialog-routing-edit", "mcp-edit-navigation-region-mode", "mcp-edit-navigation-item", "mcp-edit-toolbar-button", "mcp-edit-template-reference", "mcp-edit-sample-data");
    [Fact] void should_publish_harness_entry_points() => _corpus.Harnesses.Select(harness => harness.Name).ShouldEqual("browser-runtime", "mcp-authoring", "mcp-folder-authoring", "cli-stage-parity", "studio-roundtrip");
    [Fact] void should_publish_working_branch_harness_entry_points() => _corpus.WorkingBranchHarnesses.Select(harness => harness.Name).ShouldEqual("stage-pr260-screen-plan", "studio-pr1615-transport", "studio-pr1617-native-play", "scene-form-geometry", "browser-native-controls", "mcp-revision-edit-transcript");
    [Fact] void should_publish_released_vector_results() => _corpus.ReleasedVectorResults.Select(result => result.Name).ShouldEqual("cli-stage-render-3.40.2-4.49.2", "cratis-run-stage-4.49.1", "browser-native-controls-runtime", "browser-native-controls-runtime-3.40.3-4.49.5", "browser-native-controls-runtime-3.40.4-4.49.7", "browser-native-controls-runtime-3.40.7-4.51.1", "browser-native-controls-runtime-3.41.0-4.51.3", "browser-native-controls-runtime-3.43.0-4.52.0", "mcp-released-typed-transcript", "studio-0.136.6-production-play");
    [Fact] void should_publish_pending_stage_plan_assertions_without_claiming_artifact_bytes() => ReleaseStagePlan.PendingReason.ShouldNotBeNull();
    [Fact] void should_publish_the_shell_stage_plan() => _corpus.StagePlans.Select(plan => plan.Profile).ShouldEqual("Web", "Desktop");
    [Fact] void should_pin_the_shell_stage_plan_to_the_shell_source() => _corpus.StagePlans.Single(plan => plan.Profile == "Desktop").Assertions.Single(assertion => assertion.Path == "source.case").Value.ShouldEqual("screen-shell-navigation-positive");
    [Fact] void should_not_claim_cli_or_studio_plan_parity_before_they_render_the_shell() => _corpus.StagePlans.Single(plan => plan.Profile == "Desktop").PendingReason.ShouldContain("Cratis/cli#374");

    [Fact]
    void should_fail_backend_esm_admission_with_the_expected_diagnostics()
    {
        var boundary = WithoutUnpinnedWarnings(_diagnostics);
        ((string[])[.. boundary.Select(diagnostic => diagnostic.Code)]).ShouldEqual([.. _corpus.EsmDiagnostics.Select(diagnostic => diagnostic.Code)]);
        ((string[])[.. boundary.Select(diagnostic => diagnostic.Message)]).ShouldEqual([.. _corpus.EsmDiagnostics.Select(diagnostic => diagnostic.Message)]);
    }

    [Fact]
    void should_keep_every_source_form_at_the_same_backend_esm_boundary()
    {
        foreach (var form in _corpus.SourceForms)
        {
            var diagnostics = WithoutUnpinnedWarnings(CompileForExecutableModel(form));
            ((string[])[.. diagnostics.Select(diagnostic => diagnostic.Code).Order()]).ShouldEqual([.. _corpus.EsmDiagnostics.Select(diagnostic => diagnostic.Code).Order()]);
            ((string[])[.. diagnostics.Select(diagnostic => diagnostic.Message).Order()]).ShouldEqual([.. _corpus.EsmDiagnostics.Select(diagnostic => diagnostic.Message).Order()]);
        }
    }

    [Fact]
    void should_warn_in_every_source_form_about_the_value_passed_to_a_dialog_template()
    {
        foreach (var form in _corpus.SourceForms)
        {
            var warning = CompileForExecutableModel(form).Single(IsDialogTemplateValue);
            warning.Severity.ShouldEqual(DiagnosticSeverity.Warning);
            warning.Message.ShouldContain("'workItemId'");
        }
    }

    [Fact]
    void should_report_the_action_subject_advisories_for_the_screen_actions()
    {
        string[] expected =
        [
            "PLAY0818: Action 'AddComment' infers 'for screen' from its declared data and identifier types",
            "PLAY0818: Action 'CreateWorkItem' infers 'for screen' from its declared data and identifier types",
            "PLAY0818: Action 'RenameWorkItem' infers 'for screen' from its declared data and identifier types",
            "PLAY0819: Action 'AddComment' now infers 'for screen'; legacy row-name matching would use commentId from item.commentId, workItemId from item.workItemId, text from item.text"
        ];
        ActionSubjectAdvisories.Describe(_diagnostics).ShouldEqual(expected);
    }

    [Fact]
    void should_report_the_same_action_subject_advisories_for_every_source_form()
    {
        var expected = ActionSubjectAdvisories.Describe(_diagnostics);
        foreach (var form in _corpus.SourceForms)
        {
            ActionSubjectAdvisories.Describe(CompileForExecutableModel(form)).ShouldEqual(expected);
        }
    }

    [Fact]
    void should_locate_the_action_subject_advisories_for_the_screen_actions() =>
        ActionSubjectAdvisories.DescribeLocations(_diagnostics).ShouldEqual(
            "PLAY0818@230 CreateWorkItem",
            "PLAY0818@277 RenameWorkItem",
            "PLAY0818@291 AddComment",
            "PLAY0819@291 AddComment");

    [Fact]
    void should_point_every_action_subject_advisory_at_its_action_in_every_source_form()
    {
        foreach (var form in _corpus.SourceForms)
        {
            var documents = form.Documents.Select(document => (document.DisplayPath, document.StableKey, document.Text)).ToArray();
            var advisories = CompileForExecutableModel(form).Where(ActionSubjectAdvisories.IsAdvisory).ToArray();
            advisories.Length.ShouldEqual(4);
            foreach (var advisory in advisories)
            {
                (ActionSubjectAdvisories.SourceLineOf(advisory, documents) ?? string.Empty).ShouldContain($"action {ActionSubjectAdvisories.ActionName(advisory)}");
            }
        }
    }

    [Fact]
    void should_keep_every_probe_backed_by_authored_syntax()
    {
        var syntaxKinds = SyntaxKinds(_corpus.SourceForms.Single(form => form.Name == "single").Documents.Single().Text);
        foreach (var kind in _corpus.BehaviorProbes.SelectMany(probe => probe.SyntaxKinds).Distinct())
        {
            syntaxKinds.ShouldContain(kind);
        }
    }

    [Fact]
    void should_keep_the_positive_source_grounded_in_the_typed_screen_contract()
    {
        var source = ReleaseCase;
        source.PendingReason.ShouldBeNull();
        source.Requires.ShouldEqual("Screenplay v4.96.0 typed screen authoring syntax");
        source.Document.Text.Contains("component scene.web.DataGrid workItems", StringComparison.Ordinal).ShouldBeTrue();
        source.Document.Text.Contains("id \"work-items:list\"", StringComparison.Ordinal).ShouldBeTrue();
        source.Document.Text.Contains("property selectedItem from component \"work-items:list\".selectedItem null clear", StringComparison.Ordinal).ShouldBeTrue();
        source.Document.Text.Contains("property pageSize = 25", StringComparison.Ordinal).ShouldBeTrue();
        source.Document.Text.Contains("layout", StringComparison.Ordinal).ShouldBeTrue();
        source.Document.Text.Contains("icons", StringComparison.Ordinal).ShouldBeTrue();
        source.ExpectedSyntaxKinds.ShouldContain("CommandFormLayoutSyntax");
    }

    [Fact]
    void should_choose_the_active_sample_data_pack_once_in_the_ui_profile()
    {
        var application = Parse(ReleaseCase.Document.Text).Value!;
        var selection = application.UiProfiles!.Single().SampleData!;
        selection.Active!.Name.ShouldEqual("WorkspaceDemo");
        selection.Mappings.Single().ReadModel.ShouldEqual("WorkItemSummary");
        application.SampleDataPacks.Select(pack => pack.Name).ShouldEqual("WorkspaceDemo");
        application.SampleDataPacks.Single().Sets.Select(set => set.Shape).ShouldEqual("WorkItem", "WorkItemDetails");
    }

    [Fact]
    void should_give_every_behavior_expectation_machine_checkable_assertions()
    {
        foreach (var expectation in _corpus.BehaviorExpectations)
        {
            expectation.SourceCase.ShouldEqual("screen-composition/v1/source/folder");
            expectation.Assertions.ShouldNotBeEmpty();
        }
    }

    [Fact]
    void should_give_every_mcp_edit_invariant_machine_checkable_assertions()
    {
        foreach (var expectation in _corpus.McpEditExpectations)
        {
            ((string[])["screen-release-ui-positive", "screen-shell-navigation-positive", "screen-composition/v1/source/folder"]).ShouldContain(expectation.SourceCase);
            expectation.Assertions.ShouldNotBeEmpty();
        }
    }

    [Fact]
    void should_give_every_harness_a_real_entry_point_and_assertions()
    {
        foreach (var harness in _corpus.Harnesses)
        {
            harness.EntryPoint.ShouldNotBeEmpty();
            harness.RequiredVersionVector.ShouldNotBeEmpty();
            harness.Assertions.ShouldNotBeEmpty();
        }
    }

    [Fact]
    void should_pin_folder_master_detail_query_and_native_form_assertions()
    {
        ShouldHaveBehaviorAssertions("selection-details", "source.form", "screens.WorkItemList.template", "screens.WorkItemList.list.query", "screens.WorkItemList.list.rowClick", "queries.GetWorkItem.arguments.workItemId", "outlets.details.screen");
        ShouldHaveBehaviorAssertions("query-rebind-clear", "source.form", "queries.GetWorkItem.staleArguments", "queries.CommentsForWorkItem.calls", "sections.emptyState.title");
        ShouldHaveBehaviorAssertions("native-form-validation-submit", "source.form", "forms.CreateWorkItemForm.command", "forms.CreateWorkItemForm.fields", "forms.CreateWorkItemForm.submitNavigation", "commands.CreateWorkItem.arguments.title");
    }

    [Fact]
    void should_pin_folder_navigation_dialog_package_and_browser_control_assertions()
    {
        ShouldHaveBehaviorAssertions("dialog-outlet-deep-link", "source.form", "dialogs.EditDialog.slots", "forms.RenameWorkItemForm.populateFrom", "screens.CommentThread.dialog", "dialogs.EditDialog.onResult", "routes.parameters.workItemId");
        ShouldHaveBehaviorAssertions("package-rendering", "source.form", "uiProfiles.Desktop.platform", "uiProfiles.Desktop.layout", "uiProfiles.Desktop.packages", "layouts.AppShell.slots", "layouts.MasterDetail.slots", "icons.authored.count", "fallbacks.placeholderComponents");
        ShouldHaveBehaviorAssertions("browser-control-behavior", "source.form", "navigation.Navigation.items", "controls.table.rowActivation.keyboard", "controls.dialog.escapeCloses", "controls.focus.afterDialogClose", "browser.history.back", "browser.history.forward");
    }

    [Fact]
    void should_pin_folder_mcp_and_harness_assertions()
    {
        ShouldHaveMcpAssertions("mcp-folder-master-detail-edit", "source.form", "documents.stableKeys.count", "imports.reachableFromRoot", "screens.WorkItemDetails.template", "queries.GetWorkItem.binding");
        ShouldHaveMcpAssertions("mcp-folder-dialog-routing-edit", "source.form", "target.dialog", "target.with.workItemId", "target.onResult", "source.roundTrips");
        ShouldHaveHarnessAssertions("browser-runtime", "source.form", "behaviors.selection-details", "behaviors.browser-control-behavior");
        ShouldHaveHarnessAssertions("mcp-folder-authoring", "source.form", "mcp.mcp-folder-master-detail-edit", "mcp.mcp-folder-dialog-routing-edit");
        ShouldHaveHarnessAssertions("studio-roundtrip", "source.form", "designer.masterDetailPreserved", "designer.dialogRoutingPreserved", "designer.packageProfilePreserved");
    }

    [Fact]
    void should_mark_only_browser_cli_and_studio_harnesses_pending_on_external_releases()
    {
        _corpus.Harnesses.Single(harness => harness.Name == "mcp-authoring").PendingReason.ShouldBeNull();
        _corpus.Harnesses.Where(harness => harness.Name != "mcp-authoring").All(harness => harness.PendingReason is not null).ShouldBeTrue();
    }

    [Fact]
    void should_pin_exact_working_branch_heads()
    {
        ShouldHaveWorkingBranch("stage-pr260-screen-plan", "https://github.com/Cratis/Stage/pull/260", "release/screens-stage-screenplay-4.105-20261009", "cc73c85740c025951004711483ecd6fd2b1e0723", "passed");
        ShouldHaveWorkingBranch("studio-pr1615-transport", "https://github.com/Cratis/Studio/pull/1615", "release/screens-studio-transport-20261009", "307243caf43571101ef06d0064c38ee82fb4ab92", "passed");
        ShouldHaveWorkingBranch("studio-pr1617-native-play", "https://github.com/Cratis/Studio/pull/1617", "release/screens-studio-native-nav-play-20261009", "3600c8b432ec4a16bd58aafcbc323899e12d7275", "passed-partial");
        ShouldHaveWorkingBranch("scene-form-geometry", "local branch release/screens-scene-form-geometry-20261009 (no PR found)", "release/screens-scene-form-geometry-20261009", "5a612dc64b9254ee57779c3b8b7c98380307f9e5", "passed-partial");
        ShouldHaveWorkingBranch("mcp-revision-edit-transcript", "https://github.com/Cratis/Screenplay/pull/578", "release/screens-esm-query-shapes-20261009", "4b6c59bcb76cb4503771d4179a259bed017f0730", "passed-typed-source-only");
    }

    [Fact]
    void should_pin_working_branch_full_app_assertions()
    {
        ShouldHaveWorkingBranchAssertions("stage-pr260-screen-plan", "backend.queries", "backend.queryArguments", "scene.folder.findings", "scene.folder.navigation", "scene.typed.binding.selectedItem.nullBehavior", "scene.typed.toolbar.icons");
        ShouldHaveWorkingBranchAssertions("studio-pr1617-native-play", "studio.production.save", "studio.exportImport.roundTrip", "studio.play.deepLinks", "studio.nativeMetadata");
        ShouldHaveWorkingBranchAssertions("browser-native-controls", "browser.masterDetail.selection", "browser.queryRebind.staleArguments", "browser.nativeValidation.invalidSubmitBlocked", "browser.dialog.escapeCloses", "browser.deepLinks.workItemId", "browser.packageFallbacks", "browser.missingIconFallbacks");
        ShouldHaveWorkingBranchAssertions("mcp-revision-edit-transcript", "mcp.revision.expectedRevision", "mcp.proposal.droppedComments", "mcp.identityContinuity.changed", "mcp.folderTranscript");
    }

    [Fact]
    void should_keep_stage_plan_pending_but_assertable()
    {
        var plan = ReleaseStagePlan;
        plan.PlanDigest.StartsWith("released:scene-sha256:", StringComparison.Ordinal).ShouldBeTrue();
        plan.Artifacts.ShouldBeEmpty();
        plan.ObservedRefusalCodes.ShouldEqual("PLAY0269", "STAGE-SCENE-ACTION-001", "STAGE-SCENE-INTERACTION-001");
        plan.Assertions.Select(assertion => assertion.Path).ShouldContain("source.form");
        plan.Assertions.Select(assertion => assertion.Path).ShouldContain("plan.nativeForms");
        plan.Assertions.Select(assertion => assertion.Path).ShouldContain("plan.dialogs");
        plan.Assertions.Select(assertion => assertion.Path).ShouldContain("plan.packageFallbacks");
    }

    [Fact]
    void should_record_the_released_vector_stage_pending_warnings_in_the_pending_reason()
    {
        var plan = ReleaseStagePlan;
        plan.PendingReason.ShouldContain("CLI 3.40.2");
        plan.PendingReason.ShouldContain("Stage 4.49.2");
        plan.PendingReason.ShouldContain("authored Scene composition");
        plan.PendingReason.ShouldContain("STAGE-SCENE-ACTION-001");
    }

    [Fact]
    void should_pin_released_stage_render_results()
    {
        ShouldHaveReleasedVector("cli-stage-render-3.40.2-4.49.2", "passed-authored-scene-with-guarded-warnings", "released.cli.version", "released.stage.version", "released.screenplay.bundle", "released.screenplay.corpus", "render.artifacts", "render.semanticRevision", "render.shaMismatches", "render.warningCodes", "scene.screens", "scene.layouts", "scene.screenTemplates", "scene.dialogTemplates", "scene.uiProfiles", "scene.WorkItemList.data", "scene.WorkItemDetails.data", "scene.CommentThread.data", "bindings.queries", "guarded.Close", "guarded.WorkItemList.doubleClick");
    }

    [Fact]
    void should_pin_released_run_mcp_and_studio_results()
    {
        ShouldHaveReleasedVector("cratis-run-stage-4.49.1", "passed-sandbox-started", "run.stage.image", "run.ready", "run.index.status", "browser.masterDetail.selection", "browser.nativeValidation.submit", "browser.dialog.deepLink");
        ShouldHaveReleasedVector("browser-native-controls-runtime", "partial-acceptance-blocked", "browser.harness.implemented", "browser.runtime.shell", "browser.endpoint./stage/routes", "browser.endpoint./stage/scene", "browser.endpoint./stage/locales", "browser.seed.CreateWorkItem.A", "browser.seed.CreateWorkItem.B", "browser.seed.AddComment.A", "browser.seed.AddComment.B", "browser.navigation.WorkItemList", "browser.query.AllWorkItems.titleA", "browser.query.AllWorkItems.titleB", "browser.masterDetail.selection", "browser.query.WorkItemDetails.titleB", "browser.query.CommentsForWorkItem.commentB", "browser.queryArgs.selectedB", "browser.deepLink.selectedB", "browser.queryRebind.staleDelayedA.request", "browser.queryRebind.clearSelection.button", "browser.native.CreateWorkItem.control", "browser.native.CreateWorkItem.invalidSubmit.zeroRequests", "browser.native.CreateWorkItem.validSubmit.payload", "browser.native.CreateWorkItem.validSubmit.projectionReopen", "browser.native.RenameWorkItem.control", "browser.native.RenameWorkItem.validSubmit.payload", "browser.native.AddComment.control", "browser.native.AddComment.validSubmit.payload", "browser.package.renderHost", "browser.theme.dark.appliedStyle", "browser.nextStageTag");
        ShouldHaveReleasedVector("browser-native-controls-runtime-3.40.3-4.49.5", "partial-acceptance-blocked", "released.cli.version", "released.cli.commit", "released.stage.version", "browser.result.sha256", "browser.query.WorkItemDetails.titleB", "browser.query.CommentsForWorkItem.commentB", "browser.queryArgs.selectedB", "browser.deepLink.selectedB", "browser.native.CreateWorkItem.control", "browser.native.CreateWorkItem.invalidSubmit.zeroRequests", "browser.native.CreateWorkItem.invalidSubmit.payload", "browser.native.CreateWorkItem.fields", "browser.native.RenameWorkItem.control", "browser.native.AddComment.control", "browser.theme.dark.appliedStyle");
        ShouldHaveReleasedVector("browser-native-controls-runtime-3.40.4-4.49.7", "partial-acceptance-blocked", "released.cli.version", "released.cli.commit", "released.stage.version", "browser.result.sha256", "browser.scene.identifierFidelity.punctuation", "browser.scene.identifierFidelity.dotted", "browser.query.CommentsForWorkItem.commentB", "browser.queryArgs.selectedB", "browser.deepLink.selectedB", "browser.native.CreateWorkItem.control", "browser.native.CreateWorkItem.invalidSubmit.zeroRequests", "browser.native.CreateWorkItem.invalidSubmit.validation", "browser.native.CreateWorkItem.fields", "browser.native.RenameWorkItem.fields", "browser.native.AddComment.fields", "browser.native.commandRequests", "browser.theme.dark.appliedStyle");
        ShouldHaveReleasedVector("browser-native-controls-runtime-3.40.7-4.51.1", "passed", "released.cli.version", "released.cli.commit", "released.stage.version", "browser.result.sha256", "browser.assertions.passed", "browser.assertions.blocked", "browser.query.CommentsForWorkItem.commentAAbsent", "browser.queryArgs.selectedB", "browser.deepLink.selectedB", "browser.queryRebind.staleDelayedA.discard", "browser.native.CreateWorkItem.validSubmit.payload", "browser.native.RenameWorkItem.validSubmit.payload", "browser.native.AddComment.validSubmit.payload", "browser.native.AddComment.validSubmit.reopen", "browser.theme.dark.appliedStyle", "browser.guarded.Close", "browser.guarded.doubleClick");
        ShouldHaveReleasedVector("browser-native-controls-runtime-3.41.0-4.51.3", "passed", "released.cli.version", "released.cli.commit", "released.stage.version", "browser.result.sha256", "browser.assertions.passed", "browser.assertions.blocked", "render.deterministic", "render.portableArtifacts", "profile.unknownPackage", "profile.missingLayout", "profile.staleManagedArtifact", "recover.contracts", "browser.guarded.Close", "browser.guarded.doubleClick");
        ShouldHaveReleasedVector("browser-native-controls-runtime-3.43.0-4.52.0", "passed", "released.cli.version", "released.cli.commit", "released.stage.version", "browser.result.sha256", "browser.assertions.passed", "browser.assertions.blocked", "render.artifactCount", "render.deterministic", "render.portableArtifacts", "profile.unknownPackage", "profile.missingLayout", "profile.staleManagedArtifact", "recover.contracts", "browser.guarded.Close", "browser.guarded.doubleClick");
        ShouldHaveReleasedVector("mcp-released-typed-transcript", "passed-stdio-transcript-public-cli-3.43.0", "mcp.typedTranscript.specs.passed", "mcp.ai563.issue", "mcp.stdioTranscript.implemented", "mcp.stdioTranscript.cli.version", "mcp.stdioTranscript.requests", "mcp.stdioTranscript.responses", "mcp.stdioTranscript.tools", "mcp.stdioTranscript.openWorkspace", "mcp.stdioTranscript.diagnostics", "mcp.stdioTranscript.staleApply", "mcp.stdioTranscript.apply", "mcp.stdioTranscript.revisionChanged", "mcp.stdioTranscript.commentPreserved");
        ShouldHaveReleasedVector("studio-0.136.6-production-play", "blocked-production-core-health", "studio.release.version", "studio.productionAutomation.pr", "studio.productionAutomation.commit", "studio.harness.implemented", "studio.harness.operations", "studio.productionDeploy", "studio.saveExportImport", "studio.play.deepLinks");
    }

    [Fact]
    void should_parse_the_positive_typed_screen_source_without_authoring_diagnostics()
    {
        var sourceCase = ReleaseCase;
        sourceCase.PendingReason.ShouldBeNull();
        var parsed = Parse(sourceCase.Document.Text);
        var syntaxKinds = SyntaxKinds(parsed.Value!);
        foreach (var kind in sourceCase.ExpectedSyntaxKinds)
        {
            syntaxKinds.ShouldContain(kind);
        }
    }

    [Fact]
    void should_admit_the_positive_typed_screen_source_shape()
    {
        var application = Parse(ReleaseCase.Document.Text).Value!;
        var module = application.Modules.Single();
        var feature = module.Features.Single();
        var listSlice = feature.Slices.Single(slice => slice.Name == "WorkItemList");
        var detailSlice = feature.Slices.Single(slice => slice.Name == "WorkItemDetails");
        var dialogSlice = feature.Slices.Single(slice => slice.Name == "WorkItemDialog");
        application.Templates.Single().Name.ShouldEqual("ApplicationShell");
        module.Templates.Single().Name.ShouldEqual("WorkspaceFeatureShell");
        feature.Templates.Single().Name.ShouldEqual("WorkspaceFeatureShell");
        listSlice.Templates.Single().Name.ShouldEqual("WorkspaceFeatureShell");
        module.Forms.Single(form => form.Name == "RenameWorkItemForm").Columns.Single().Property.ShouldEqual("title");
        listSlice.Screens.Single().Directives.OfType<ScreenToolbarSyntax>().Single().Items.Select(item => item.Name).ShouldEqual("create", "refresh");
        listSlice.Screens.Single().Directives.OfType<ScreenComponentSyntax>().Single().Properties.Single(property => property.Property == "selectedItem").Binding!.NullBehavior.ShouldEqual(UiBindingNullBehavior.Clear);
        detailSlice.Screens.Single().Directives.OfType<ScreenComponentSyntax>().Single().Slots.Single().Name.ShouldEqual("actions");
        dialogSlice.Screens.Single().Directives.OfType<ScreenTemplateReferenceSyntax>().Single().Name.ShouldEqual("EditWorkItemDialog");
    }

    void ShouldHaveBehaviorAssertions(string expectationName, params string[] paths)
    {
        var assertionPaths = _corpus.BehaviorExpectations.Single(expectation => expectation.Name == expectationName).Assertions.Select(assertion => assertion.Path);
        foreach (var path in paths)
        {
            assertionPaths.ShouldContain(path);
        }
    }

    void ShouldHaveMcpAssertions(string expectationName, params string[] paths)
    {
        var assertionPaths = _corpus.McpEditExpectations.Single(expectation => expectation.Name == expectationName).Assertions.Select(assertion => assertion.Path);
        foreach (var path in paths)
        {
            assertionPaths.ShouldContain(path);
        }
    }

    void ShouldHaveHarnessAssertions(string harnessName, params string[] paths)
    {
        var assertionPaths = _corpus.Harnesses.Single(harness => harness.Name == harnessName).Assertions.Select(assertion => assertion.Path);
        foreach (var path in paths)
        {
            assertionPaths.ShouldContain(path);
        }
    }

    void ShouldHaveWorkingBranch(string harnessName, string pullRequest, string branch, string commit, string status)
    {
        var harness = _corpus.WorkingBranchHarnesses.Single(harness => harness.Name == harnessName);
        harness.PullRequest.ShouldEqual(pullRequest);
        harness.Branch.ShouldEqual(branch);
        harness.Commit.ShouldEqual(commit);
        harness.Status.ShouldEqual(status);
        harness.ReleaseSwitch.ShouldNotBeEmpty();
    }

    void ShouldHaveWorkingBranchAssertions(string harnessName, params string[] paths)
    {
        var assertionPaths = _corpus.WorkingBranchHarnesses.Single(harness => harness.Name == harnessName).Assertions.Select(assertion => assertion.Path);
        foreach (var path in paths)
        {
            assertionPaths.ShouldContain(path);
        }
    }

    void ShouldHaveReleasedVector(string resultName, string status, params string[] paths)
    {
        var result = _corpus.ReleasedVectorResults.Single(result => result.Name == resultName);
        result.Status.ShouldEqual(status);
        result.EntryPoint.ShouldNotBeEmpty();
        result.VersionVector.ShouldNotBeEmpty();
        var assertionPaths = result.Assertions.Select(assertion => assertion.Path);
        foreach (var path in paths)
        {
            assertionPaths.ShouldContain(path);
        }
    }

    // The published v1 corpus stays frozen; warnings added to the language after it are asserted on their own.
    static Diagnostic[] WithoutUnpinnedWarnings(IEnumerable<Diagnostic> diagnostics) =>
        [.. ActionSubjectAdvisories.WithoutAdvisories(diagnostics).Where(diagnostic => !IsDialogTemplateValue(diagnostic))];

    static bool IsDialogTemplateValue(Diagnostic diagnostic) => diagnostic.Code == DiagnosticCodes.DialogTemplateParameterNotExported;

    static IEnumerable<Diagnostic> CompileForExecutableModel(CanonicalCorpusSourceForm form)
    {
        var catalog = SemanticIdentityCatalogSerializer.Deserialize(form.IdentityCatalogBytes.AsSpan());
        var documents = form.Documents.Select(document => SemanticSourceDocument.Create(catalog.ResolveDocument(document.StableKey), document.StableKey, document.DisplayPath, document.Text));
        var result = new SemanticModelCompiler().Compile("Workspaces", SemanticDocumentSet.Create([.. documents], catalog));
        return result.Diagnostics;
    }

    static string[] SyntaxKinds(string source)
    {
        var parsed = Parse(source);
        return SyntaxKinds(parsed.Value!);
    }

    static string[] SyntaxKinds(ApplicationSyntax application)
    {
        var collector = new NodeKindCollector();
        collector.VisitApplication(application);
        return [.. collector.Kinds];
    }

    static CompilationResult<ApplicationSyntax> Parse(string source)
    {
        var parsed = new ScreenplayCompiler().Parse(source);
        if (!parsed.Success)
        {
            Assert.Fail(string.Join('\n', parsed.Diagnostics.Select(diagnostic => diagnostic.Message)));
        }
        return parsed;
    }

    sealed class NodeKindCollector : ScreenplaySyntaxWalker
    {
        public HashSet<string> Kinds { get; } = [];

        public override void VisitNode(SyntaxNode node) => Kinds.Add(node.GetType().Name);
    }
}
