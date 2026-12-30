// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Parsing.for_ServiceParser.given;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Parsing.for_ServiceParser;

public class when_printing_services : Specification
{
    readonly ScreenplayCompiler _compiler = new();
    ApplicationSyntax _parsed = null!;
    string _printed = string.Empty;
    ApplicationSyntax _reprinted = null!;
    ApplicationSyntax _restored = null!;

    void Establish() => _parsed = _compiler.Parse(external_service_documents.Http() + external_service_documents.GrpcService + external_service_documents.GrpcSink).Value!;

    void Because()
    {
        _printed = new ScreenplayPrinter().Print(_parsed);
        _reprinted = _compiler.Parse(_printed).Value!;
        _restored = (ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(_parsed));
    }

    [Fact] void should_print_the_http_service() => _printed.ShouldContain("service CustomersApi http\n  allow writes\n  operation PutCustomer upsert PUT /customers/{key}\n    header X-Tenant \"acme\"\n");

    [Fact] void should_print_the_grpc_service() => _printed.ShouldContain("  operation PutAccount upsert ledger.Accounts/Put\n    key accountId\n    body account\n");

    [Fact] void should_print_the_external_block_of_a_sink() =>
        _printed.ShouldContain("sink Customers for readmodels\n  external CustomersApi\n    upsert PutCustomer\n    remove DeleteCustomer\n    read GetCustomer\n    replay allowed\n");

    [Fact] void should_print_replay_none() => _printed.ShouldContain("    replay none\n");

    [Fact] void should_print_the_same_text_again() => new ScreenplayPrinter().Print(_reprinted).ShouldEqual(_printed);

    [Fact] void should_keep_the_operations_through_a_reparse() =>
        _reprinted.Services.Select(service => service.Operations.Count()).ShouldContainOnly(3, 3);

    [Fact] void should_keep_the_sink_choice_of_the_read_model() =>
        _reprinted.Modules.Single().Features.Single().Slices.Single().ReadModels!.Single().Sink.ShouldEqual("Customers");

    [Fact] void should_round_trip_through_syntax_json_with_the_services() =>
        _restored.Services.Select(service => (service.Name, service.Protocol, service.AllowsWrites)).ShouldContainOnly(("CustomersApi", ServiceProtocol.Http, true), ("Ledger", ServiceProtocol.Grpc, true));

    [Fact] void should_round_trip_through_syntax_json_with_the_external_block() =>
        _restored.Sinks.Select(sink => sink.External?.Replay).ShouldContainOnly(SinkReplay.Allowed, SinkReplay.None);

    [Fact] void should_round_trip_the_operation_members()
    {
        var operation = _restored.Services.Last().Operations.First();
        operation.KeyField.ShouldEqual("accountId");
        operation.BodyField.ShouldEqual("account");
    }

    [Fact] void should_print_the_idempotency_a_write_states() => _printed.ShouldContain("    key accountId\n    body account\n    idempotent\n");

    [Fact] void should_print_nothing_for_an_operation_that_leaves_idempotency_to_its_verb() => _printed.ShouldContain("operation PutCustomer upsert PUT /customers/{key}\n    header X-Tenant \"acme\"\n  operation DeleteCustomer");

    [Fact] void should_round_trip_the_stated_idempotency_through_syntax_json() =>
        _restored.Services.Last().Operations.Select(operation => operation.Idempotency).ShouldContainOnly(ServiceOperationIdempotency.Idempotent, ServiceOperationIdempotency.Idempotent, ServiceOperationIdempotency.Unspecified);

    [Fact] void should_round_trip_the_stated_idempotency_through_a_reparse() =>
        _reprinted.Services.Last().Operations.Select(operation => operation.Idempotency).ShouldContainOnly(ServiceOperationIdempotency.Idempotent, ServiceOperationIdempotency.Idempotent, ServiceOperationIdempotency.Unspecified);

    [Fact] void should_omit_idempotency_from_syntax_json_for_an_operation_that_does_not_say()
    {
        var operations = SyntaxJson.Serialize(_parsed).GetProperty("services")[0].GetProperty("operations");
        operations[0].TryGetProperty("idempotency", out _).ShouldBeFalse();
    }

    [Fact] void should_write_idempotency_to_syntax_json_for_an_operation_that_says()
    {
        var operations = SyntaxJson.Serialize(_parsed).GetProperty("services")[1].GetProperty("operations");
        operations[0].GetProperty("idempotency").GetString().ShouldEqual("Idempotent");
    }

    [Fact] void should_read_syntax_json_written_before_idempotency_existed()
    {
        var legacy = SyntaxJson.Serialize(_parsed).ToString().Replace(",\"idempotency\":\"Idempotent\"", string.Empty, StringComparison.Ordinal);
        var restored = (ApplicationSyntax)SyntaxJson.Deserialize(System.Text.Json.JsonElement.Parse(legacy));
        restored.Services.SelectMany(service => service.Operations).All(operation => operation.Idempotency == ServiceOperationIdempotency.Unspecified).ShouldBeTrue();
    }

    [Fact] void should_omit_services_when_there_are_none() => SyntaxJson.Serialize(_compiler.Parse("concept Id : Uuid").Value!).TryGetProperty("services", out _).ShouldBeFalse();

    [Fact] void should_omit_the_external_block_of_an_internal_sink() => SyntaxJson.Serialize(_compiler.Parse("sink Reporting for readmodels").Value!).GetProperty("sinks")[0].TryGetProperty("external", out _).ShouldBeFalse();
}
