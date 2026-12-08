// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Screenplay.Comparison;

namespace Cratis.Screenplay.Api.for_OpenApiDocument;

public class when_describing_query_row_tones : Specification
{
    JsonNode _members;

    void Because()
    {
        const string source = """
            module Billing
              feature Invoices
                slice StateView InvoiceList
                  readmodel Invoice
                    invoiceId String key
                    dueDate Date
                  query ListInvoices => Invoice[]
                    tone dueState
                      danger "Overdue" when dueDate < today
            """;
        var workspace = ComparedModel.FromSources("Billing", new Dictionary<string, string> { ["billing.play"] = source }).Workspace;
        Assert.True(workspace.Compilation.Success, string.Join('\n', workspace.Compilation.Diagnostics));
        var document = JsonNode.Parse(OpenApiDocument.Write(ApiDescription.For(workspace.Compilation.Value!.Model)))!;
        _members = document["paths"]!["/api/billing/invoices/invoice-list/list-invoices"]!["get"]!["responses"]!["200"]!["content"]!["application/json"]!["schema"]!["allOf"]![1]!["properties"]!["data"]!["items"]!["allOf"]![1]!;
    }

    [Theory]
    [InlineData("dueState")]
    [InlineData("dueStateTone")]
    void should_describe_an_optional_nullable_string(string field)
    {
        _members["properties"]![field]!["type"]!.AsArray().Select(type => type!.GetValue<string>()).ShouldContainOnly(["string", "null"]);
        Assert.DoesNotContain(field, _members["required"]?.AsArray().Select(name => name!.GetValue<string>()) ?? []);
    }
}
