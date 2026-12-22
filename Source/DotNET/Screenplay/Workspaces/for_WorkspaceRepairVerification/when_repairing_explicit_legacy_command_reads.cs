// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRepairVerification;

public class when_repairing_explicit_legacy_command_reads : Specification
{
    [Fact]
    void should_not_offer_an_opt_in_repair_on_a_legacy_read()
    {
        var workspace = given.legacy_command_reads.Create(("source.play", "command reads legacy\n" + given.legacy_command_reads.Source));
        var diagnostics = workspace.Compilation.Diagnostics;
        diagnostics.ShouldNotContain(diagnostic => diagnostic.Code == DiagnosticCodes.LegacyCommandReadsRepairAvailable);
        var legacyRead = diagnostics.Single(diagnostic => diagnostic.Code == DiagnosticCodes.PreservedLegacySemanticSyntax);
        WorkspaceDiagnosticRepairs.Find(workspace, workspace.Revision, legacyRead).ShouldBeEmpty();
    }
}
