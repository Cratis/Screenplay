// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpAuthoringWorkflow.when_proposing_records;

public class record_workspace : given.an_authoring_connection
{
    internal string ApplicationPath => Path.Combine(RootPath, "application.play");

    internal const string WithReference = cli_source.RoomType + "\n" + cli_source.RoomWithReference;
    internal const string WithBooking = WithReference + "\n" + cli_source.Booking;

    internal JsonElement OpenWith(string? source)
    {
        if (source is null)
        {
            File.Delete(ApplicationPath);
        }
        else
        {
            File.WriteAllText(ApplicationPath, source);
        }

        Initialize();
        return Open();
    }

    internal JsonElement Propose(
        JsonElement opened,
        string name = "Room",
        string[]? properties = null,
        string[]? references = null,
        string[]? search = null,
        string[]? slices = null,
        string? into = null,
        string? module = null,
        string? feature = null,
        string? plural = null)
    {
        var arguments = new Dictionary<string, object?>
        {
            ["expectedRevision"] = opened.GetProperty("revision").GetString(),
            ["expectedCatalogRevision"] = opened.GetProperty("catalogRevision").GetString(),
            ["name"] = name,
            ["properties"] = properties ?? ["name:String"]
        };
        if (references is not null) arguments["references"] = references;
        if (search is not null) arguments["search"] = search;
        if (slices is not null) arguments["slices"] = slices;
        if (into is not null) arguments["into"] = into;
        if (module is not null) arguments["module"] = module;
        if (feature is not null) arguments["feature"] = feature;
        if (plural is not null) arguments["plural"] = plural;
        return Call("propose-records", arguments).GetProperty("result");
    }

    internal byte[] ReviewAfter(JsonElement proposal)
    {
        var proposalId = proposal.GetProperty("proposalId").GetString();
        var changes = Result("read-proposal", new { proposalId }).GetProperty("result").GetProperty("items");
        var documentId = changes.EnumerateArray().Single().GetProperty("documentId").GetString();
        var after = Result("read-proposal", new { proposalId, view = "after", documentId });
        return after.GetProperty("result").GetProperty("content").GetProperty("bytesBase64").GetBytesFromBase64();
    }

    internal static JsonElement Accepted(JsonElement response)
    {
        if (response.GetProperty("isError").GetBoolean())
        {
            throw new McpFailure(response.GetProperty("structuredContent").GetRawText());
        }

        return response.GetProperty("structuredContent");
    }

    internal static void ShouldRefuse(JsonElement response, string kind)
    {
        response.GetProperty("isError").GetBoolean().ShouldBeTrue();
        var result = response.GetProperty("structuredContent");
        result.GetProperty("failureKind").GetString().ShouldEqual(kind);
        result.TryGetProperty("proposalId", out _).ShouldBeFalse();
    }

    internal void VerifyApplied(JsonElement opened, JsonElement proposal, string expected)
    {
        Apply(opened, proposal).GetProperty("success").GetBoolean().ShouldBeTrue();
        Assert.Equal(Encoding.UTF8.GetBytes(expected), File.ReadAllBytes(ApplicationPath));
        var report = Result("run-specifications");
        report.GetProperty("outcome").GetString().ShouldEqual("passed");
        report.GetProperty("passed").GetInt32().ShouldBeGreaterThan(0);
    }
}
