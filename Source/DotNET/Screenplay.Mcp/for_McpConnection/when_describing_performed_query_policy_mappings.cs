// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpConnection;

public class when_describing_performed_query_policy_mappings : given.a_connection
{
    [Fact]
    void should_report_each_mapping_on_its_policy_reference()
    {
        File.WriteAllText(Path.Combine(RootPath, "application.play"), """
            policy BillingRegion
              region String
              require authenticated
            policy InvoiceStatus
              status String
              require authenticated
            module Billing
              feature Invoices
                slice StateView InvoiceFigures
                  readmodel InvoiceFigures
                    regionId String key
                    statusCode String key
                  query Figure => InvoiceFigures optional
                    by
                      regionId String
                      statusCode String
                    authorize BillingRegion
                      region = regionId
                    authorize InvoiceStatus
                      status = statusCode
                    performer
                      file Queries/Figure.cs
            """);
        Initialize();
        var revision = Call("open-workspace", new { applicationName = "Billing" }).GetProperty("result").GetProperty("structuredContent").GetProperty("revision").GetString();

        var items = Call("read-workspace", new { expectedRevision = revision, view = "implementation-requirements" })
            .GetProperty("result").GetProperty("structuredContent").GetProperty("page").GetProperty("items");

        var performed = items.EnumerateArray().Single(item => item.GetProperty("role").GetString() == "QueryPerformer");
        var authorization = performed.GetProperty("queryShape").GetProperty("authorization");
        var left = authorization.GetProperty("left").GetProperty("mappings").EnumerateArray().Single();
        var right = authorization.GetProperty("right").GetProperty("mappings").EnumerateArray().Single();
        left.GetProperty("input").GetString().ShouldEqual("region");
        left.GetProperty("property").GetString().ShouldEqual("regionId");
        right.GetProperty("input").GetString().ShouldEqual("status");
        right.GetProperty("property").GetString().ShouldEqual("statusCode");
    }
}
