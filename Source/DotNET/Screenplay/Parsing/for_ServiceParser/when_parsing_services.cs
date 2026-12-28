// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing.for_ServiceParser.given;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_ServiceParser;

public class when_parsing_services : Specification
{
    readonly ScreenplayCompiler _compiler = new();
    ApplicationSyntax _http = null!;
    ApplicationSyntax _grpc = null!;

    void Establish()
    {
        _http = _compiler.Parse(external_service_documents.HttpService + external_service_documents.HttpSink).Value!;
        _grpc = _compiler.Parse(external_service_documents.GrpcService + external_service_documents.GrpcSink).Value!;
    }

    [Fact] void should_parse_the_protocol_of_a_service() => _http.Services.Single().Protocol.ShouldEqual(ServiceProtocol.Http);

    [Fact] void should_parse_the_grpc_protocol() => _grpc.Services.Single().Protocol.ShouldEqual(ServiceProtocol.Grpc);

    [Fact] void should_parse_the_write_permission() => _http.Services.Single().AllowsWrites.ShouldBeTrue();

    [Fact] void should_default_to_no_write_permission() => _compiler.Parse("service Api http").Value!.Services.Single().AllowsWrites.ShouldBeFalse();

    [Fact] void should_keep_operations_in_declaration_order() => _http.Services.Single().Operations.Select(operation => operation.Name).ShouldContainOnly("PutCustomer", "DeleteCustomer", "GetCustomer");

    [Fact] void should_parse_the_role_of_each_operation() => _http.Services.Single().Operations.Select(operation => operation.Role).ShouldContainOnly(ServiceOperationRole.Upsert, ServiceOperationRole.Remove, ServiceOperationRole.Read);

    [Fact] void should_parse_the_verb_and_route_of_an_http_operation()
    {
        var operation = _http.Services.Single().Operations.First();
        operation.Method.ShouldEqual("PUT");
        operation.Route.ShouldEqual("/customers/{key}");
    }

    [Fact] void should_parse_the_headers_of_an_http_operation()
    {
        var header = _http.Services.Single().Operations.First().Headers.Single();
        header.Name.ShouldEqual("X-Tenant");
        header.Value.ShouldEqual("acme");
    }

    [Fact] void should_send_the_read_model_as_the_body_by_default() => _http.Services.Single().Operations.First().SendsBody.ShouldBeTrue();

    [Fact] void should_not_send_a_body_when_told_not_to() => _http.Services.Single().Operations.Last().SendsBody.ShouldBeFalse();

    [Fact] void should_parse_the_method_of_a_grpc_operation()
    {
        var operation = _grpc.Services.Single().Operations.First();
        operation.Method.ShouldEqual("ledger.Accounts/Put");
        operation.Route.ShouldBeNull();
    }

    [Fact] void should_parse_the_key_and_body_fields_of_a_grpc_operation()
    {
        var operation = _grpc.Services.Single().Operations.First();
        operation.KeyField.ShouldEqual("accountId");
        operation.BodyField.ShouldEqual("account");
    }

    [Fact] void should_parse_the_external_block_of_a_sink()
    {
        var external = _http.Sinks.Single().External!;
        external.Service.ShouldEqual("CustomersApi");
        external.Upsert.ShouldEqual("PutCustomer");
        external.Remove.ShouldEqual("DeleteCustomer");
        external.Read.ShouldEqual("GetCustomer");
        external.Replay.ShouldEqual(SinkReplay.Allowed);
    }

    [Fact] void should_parse_replay_none() => _grpc.Sinks.Single().External!.Replay.ShouldEqual(SinkReplay.None);

    [Fact] void should_leave_a_sink_without_an_external_block_internal() => _compiler.Parse("sink Reporting for readmodels").Value!.Sinks.Single().External.ShouldBeNull();

    [Theory]
    [InlineData("service")]
    [InlineData("service Api")]
    [InlineData("service Api rest")]
    [InlineData("service 1Api http")]
    [InlineData("service Api http extra")]
    public void should_report_a_malformed_header(string line)
    {
        var result = _compiler.Parse(line);
        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.InvalidExternalService);
        result.Value!.Services.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("service Api http\n  allow reads")]
    [InlineData("service Api http\n  something")]
    [InlineData("service Api http\n  operation Put upsert")]
    [InlineData("service Api http\n  operation Put upsert PUT customers")]
    [InlineData("service Api http\n  operation Put upsert FETCH /customers/{key}")]
    [InlineData("service Api http\n  operation Put upsert PUT /customers/{key}\n    key id")]
    [InlineData("service Api grpc\n  operation Put upsert PUT /customers/{key}")]
    [InlineData("service Api grpc\n  operation Put upsert ledger.Accounts/Put\n    header X-Tenant \"acme\"")]
    [InlineData("service Api grpc\n  operation Put upsert ledger.Accounts/Put\n    key a\n    key b")]
    public void should_report_a_malformed_service_body(string source) =>
        _compiler.Parse(source).Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.InvalidExternalService);

    [Theory]
    [InlineData("sink S for readmodels\n  external")]
    [InlineData("sink S for readmodels\n  external Api\n    upsert")]
    [InlineData("sink S for readmodels\n  external Api\n    replay sometimes")]
    [InlineData("sink S for readmodels\n  external Api\n    upsert A\n    upsert B")]
    [InlineData("sink S for readmodels\n  external Api\n    drop A")]
    public void should_report_a_malformed_external_block(string source) =>
        _compiler.Parse(source).Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.InvalidExternalSink);

    [Fact] void should_report_a_second_external_block() =>
        _compiler.Parse("sink S for readmodels\n  external A\n  external B").Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.InvalidSinkDeclaration);

    [Fact] void should_report_a_line_under_a_sink_that_is_not_external() =>
        _compiler.Parse("sink Reporting for readmodels\n  database \"x\"").Diagnostics.Single().Code.ShouldEqual(DiagnosticCodes.InvalidSinkDeclaration);
}
