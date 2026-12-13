// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Files;

namespace Cratis.Screenplay.Mcp;

static class McpRepairCapabilities
{
    static readonly string[] _actions = ["PLAY0008", "PLAY0165", "PLAY0166", "PLAY0273", "PLAY0469", "PLAY0478", "PLAY0516", "PLAY0563", "PLAY0564", "PLAY0614", "PLAY0653", "PLAY0661", "PLAY0664", "PLAY0683", "PLAY0684", "PLAY0688", "PLAY0701", "PLAY0786", "PLAY0787", "PLAY0824", "PLAY0825"];

    internal static object Read() => McpJson.ToolResult(new
    {
        schema = "cratis.screenplay.mcp.repair-capabilities",
        schemaVersion = 1,
        serverVersion = typeof(McpConnection).Assembly.GetName().Version!.ToString(),
        repairContractVersion = 1,
        actions = _actions.Select(Action),
        intentActions = new[]
        {
            new
            {
                diagnosticCode = "PLAY0470", tool = "propose-repair", intentSchema = "destinationIntent", intentVersion = 1,
                discoveryView = "repair-intents", reportView = "production-destinations",
                requiredFormatting = "CanonicalizeTouchedDocuments", requiredValidation = "Executable",
                individualReviewRequired = true, baselineExecutableAvailable = false, preservationProven = false,
                canFixAll = false, pinRepairEvidence = false
            }
        },
        refactorings = new[]
        {
            new { tool = "propose-extract-inline-event", subjectKind = "inline-event", requiredFormatting = "CanonicalizeTouchedDocuments", pinRepairEvidence = false },
            new { tool = "propose-rename", subjectKind = "non-event-declaration", requiredFormatting = "PreserveTrivia", pinRepairEvidence = false }
        },
        evidence = new { version = 1, optional = true, revisionPrefix = "re1:", candidateResolutionChanges = "Refused", plannedWriteOverlap = "Refused", plannedWriteOverlapFailureKind = "RepairEvidenceWriteConflict" },
        structuredFailures = new { version = 1, discriminator = "failureKind", unknownApplyOutcome = "ApplyOutcomeUnknown" },
        savedFilesOnly = true,
        journaledApply = true,
        cancellation = new { supported = false, notifications = "Ignored", applyOutcomeAfterDisconnect = "Unknown" },
        limits = new
        {
            retainedProposals = 16,
            sourceFiles = McpRoot.MaximumFiles,
            sourceBytes = McpRoot.MaximumBytes,
            attachmentFileBytes = AttachmentFiles.MaximumFileBytes,
            attachmentBytes = AttachmentFiles.MaximumBytes,
            bytePageBytes = 192 * 1024,
            itemPageItems = 200,
            structuredResponseBytes = McpJson.MaximumStructuredResponseBytes,
            requestCharacters = McpConnection.MaximumRequestCharacters
        }
    });

    static Dictionary<string, object> Action(string code)
    {
        var action = new Dictionary<string, object>
        {
            ["diagnosticCode"] = code,
            ["tool"] = "propose-repair",
            ["requiredFormatting"] = code == "PLAY0653" || code == "PLAY0824" || code == "PLAY0825" ? "PreserveTrivia" : "CanonicalizeTouchedDocuments",
            ["pinRepairEvidence"] = string.Equals(code, "PLAY0166", StringComparison.Ordinal) || string.Equals(code, "PLAY0478", StringComparison.Ordinal)
        };
        if (string.Equals(code, "PLAY0469", StringComparison.Ordinal))
        {
            action["canFixAll"] = false;
            action["individualReviewRequired"] = true;
            action["contractChange"] = true;
            action["retiresSemanticAddresses"] = true;
        }

        return action;
    }
}
