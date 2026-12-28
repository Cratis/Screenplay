// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing.for_ServiceParser.given;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_SemanticCompilation;

public class when_carrying_external_services : for_SemanticModelBinder.given.a_semantic_binder
{
    CompilationResult<SemanticCompilation> _plain = null!;
    CompilationResult<SemanticCompilation> _external = null!;
    CompilationResult<SemanticCompilation> _grpc = null!;

    void Because()
    {
        _plain = Bind(external_service_documents.Module.Replace("        sink Customers\n", string.Empty, StringComparison.Ordinal));
        _external = Bind(external_service_documents.Http());
        _grpc = Bind(external_service_documents.GrpcService + external_service_documents.GrpcSink + external_service_documents.Module.Replace("sink Customers", "sink Accounts", StringComparison.Ordinal));
    }

    [Fact] void should_bind_a_model_that_stores_a_read_model_externally() => _external.Success.ShouldBeTrue();

    [Fact] void should_carry_no_services_without_any() => _plain.Value!.ExternalServices.ShouldBeEmpty();

    [Fact] void should_carry_the_service_with_its_protocol_and_permission()
    {
        var service = _external.Value!.ExternalServices.Single();
        service.Name.ShouldEqual("CustomersApi");
        service.Protocol.ShouldEqual(SemanticServiceProtocol.Http);
        service.AllowsWrites.ShouldBeTrue();
    }

    [Fact] void should_carry_the_operations_in_declaration_order() =>
        _external.Value!.ExternalServices.Single().Operations.Select(operation => operation.Role).ShouldContainOnly(SemanticServiceOperationRole.Upsert, SemanticServiceOperationRole.Remove, SemanticServiceOperationRole.Read);

    [Fact] void should_carry_the_route_and_headers_of_an_http_operation()
    {
        var operation = _external.Value!.ExternalServices.Single().Operations.First();
        operation.Method.ShouldEqual("PUT");
        operation.Route.ShouldEqual("/customers/{key}");
        operation.Headers["X-Tenant"].ShouldEqual("acme");
        operation.SendsBody.ShouldBeTrue();
    }

    [Fact] void should_carry_the_fields_of_a_grpc_operation()
    {
        var operation = _grpc.Value!.ExternalServices.Single().Operations.First();
        operation.Method.ShouldEqual("ledger.Accounts/Put");
        operation.KeyField.ShouldEqual("accountId");
        operation.BodyField.ShouldEqual("account");
    }

    [Fact] void should_carry_the_external_sink_with_its_operations_and_replay()
    {
        var external = _external.Value!.Sinks.Single().External!;
        external.Service.ShouldEqual("CustomersApi");
        external.Upsert.ShouldEqual("PutCustomer");
        external.Remove.ShouldEqual("DeleteCustomer");
        external.Read.ShouldEqual("GetCustomer");
        external.Replay.ShouldEqual(SemanticSinkReplay.Allowed);
    }

    [Fact] void should_carry_replay_none() => _grpc.Value!.Sinks.Single().External!.Replay.ShouldEqual(SemanticSinkReplay.None);

    [Fact] void should_map_the_read_model_to_the_external_sink()
    {
        var model = _external.Value!.Model.Application.Modules.Single().Features.Single().Slices.Single().ReadModels.Single();
        _external.Value.ReadModelSinks[model.Id].ShouldEqual("Customers");
    }

    [Fact] void should_not_change_the_executable_model() =>
        SemanticModelSerializer.Serialize(_external.Value!.Model).SequenceEqual(SemanticModelSerializer.Serialize(_plain.Value!.Model)).ShouldBeTrue();

    [Fact] void should_not_change_the_revision() => _external.Value!.Model.Revision.ShouldEqual(_plain.Value!.Model.Revision);

    [Fact] void should_report_the_service_as_realization_metadata() =>
        _external.Diagnostics.Count(diagnostic => diagnostic.Code == DiagnosticCodes.ReportOnlySemanticSyntax && diagnostic.Message.Contains("CustomersApi", StringComparison.Ordinal)).ShouldEqual(1);
}
