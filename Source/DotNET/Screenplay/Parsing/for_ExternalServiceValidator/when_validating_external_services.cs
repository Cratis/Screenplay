// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing.for_ServiceParser.given;

namespace Cratis.Screenplay.Parsing.for_ExternalServiceValidator;

public class when_validating_external_services : Specification
{
    readonly ScreenplayCompiler _compiler = new();

    [Fact] void should_accept_a_read_model_stored_in_an_http_service() => Codes(external_service_documents.Http()).ShouldBeEmpty();

    [Fact] void should_accept_a_read_model_stored_in_a_grpc_service() =>
        Codes(external_service_documents.GrpcService + external_service_documents.GrpcSink + external_service_documents.Module.Replace("sink Customers", "sink Accounts", StringComparison.Ordinal)).ShouldBeEmpty();

    [Fact] void should_refuse_two_services_with_the_same_name_ignoring_case() =>
        Codes(external_service_documents.Http() + "service customersapi http\n  allow writes\n").ShouldContain(DiagnosticCodes.DuplicateExternalService);

    [Fact] void should_refuse_two_operations_with_the_same_name() =>
        Codes(Replace("operation DeleteCustomer remove", "operation PutCustomer remove")).ShouldContain(DiagnosticCodes.DuplicateExternalService);

    [Fact] void should_refuse_an_http_route_without_the_key() =>
        Codes(Replace("PUT /customers/{key}", "PUT /customers")).ShouldContain(DiagnosticCodes.InvalidExternalService);

    [Fact] void should_refuse_a_read_that_is_not_a_get() =>
        Codes(Replace("read GET", "read POST")).ShouldContain(DiagnosticCodes.InvalidExternalService);

    [Fact] void should_refuse_an_upsert_that_is_a_get() =>
        Codes(Replace("upsert PUT", "upsert GET")).ShouldContain(DiagnosticCodes.InvalidExternalService);

    [Fact] void should_refuse_a_grpc_read_without_a_key_field() =>
        Codes(external_service_documents.GrpcService.Replace("  operation GetAccount read ledger.Accounts/Get\n    key accountId\n", "  operation GetAccount read ledger.Accounts/Get\n", StringComparison.Ordinal) + external_service_documents.GrpcSink + external_service_documents.Module.Replace("sink Customers", "sink Accounts", StringComparison.Ordinal))
            .ShouldContain(DiagnosticCodes.InvalidExternalService);

    [Fact] void should_refuse_a_grpc_upsert_without_a_key_field() =>
        Codes(external_service_documents.GrpcService.Replace("  operation PutAccount upsert ledger.Accounts/Put\n    key accountId\n", "  operation PutAccount upsert ledger.Accounts/Put\n", StringComparison.Ordinal) + external_service_documents.GrpcSink + external_service_documents.Module.Replace("sink Customers", "sink Accounts", StringComparison.Ordinal))
            .ShouldContain(DiagnosticCodes.InvalidExternalService);

    [Fact] void should_refuse_a_sink_without_a_read_operation() =>
        Codes(Replace("    read GetCustomer\n", string.Empty)).ShouldContain(DiagnosticCodes.InvalidExternalSink);

    [Fact] void should_refuse_a_sink_without_an_upsert_operation() =>
        Codes(Replace("    upsert PutCustomer\n", string.Empty)).ShouldContain(DiagnosticCodes.InvalidExternalSink);

    [Fact] void should_refuse_a_sink_that_does_not_say_what_replay_does() =>
        Codes(Replace("    replay allowed\n", string.Empty)).ShouldContain(DiagnosticCodes.InvalidExternalSink);

    [Fact] void should_refuse_an_unknown_service() =>
        Codes(Replace("external CustomersApi", "external Missing")).ShouldContain(DiagnosticCodes.UnknownExternalService);

    [Fact] void should_refuse_an_unknown_operation() =>
        Codes(Replace("upsert PutCustomer", "upsert Missing")).ShouldContain(DiagnosticCodes.UnknownServiceOperation);

    [Fact] void should_refuse_an_operation_used_for_another_role() =>
        Codes(Replace("upsert PutCustomer", "upsert GetCustomer")).ShouldContain(DiagnosticCodes.ServiceOperationRoleMismatch);

    [Fact] void should_refuse_writing_to_a_service_that_does_not_allow_writes() =>
        Codes(Replace("  allow writes\n", string.Empty)).ShouldContain(DiagnosticCodes.ExternalServiceWritesNotAllowed);

    [Fact] void should_refuse_an_external_service_for_graphs() =>
        Codes(Replace("sink Customers for readmodels", "sink Customers for graphs")).ShouldContain(DiagnosticCodes.ExternalSinkNotForReadModels);

    [Fact] void should_refuse_a_read_model_with_a_personal_property() =>
        Codes("concept Email : String pii\n" + Replace("id String key\n        name String", "id String key\n        name Email")).ShouldContain(DiagnosticCodes.ExternalSinkComplianceReadModel);

    [Fact] void should_refuse_removals_the_sink_cannot_send() =>
        Codes(Replace("    remove DeleteCustomer\n", string.Empty)).ShouldContain(DiagnosticCodes.ExternalSinkRemovalRefused);

    [Fact] void should_accept_a_sink_without_remove_when_nothing_is_removed() =>
        Codes(Replace("    remove DeleteCustomer\n", string.Empty).Replace("        remove with CustomerRemoved\n", string.Empty, StringComparison.Ordinal)).ShouldBeEmpty();

    [Fact] void should_warn_about_a_service_nothing_uses() =>
        Codes(external_service_documents.Http() + "service Unused http\n  allow writes\n").ShouldContainOnly(DiagnosticCodes.UnusedExternalService);

    [Fact] void should_report_a_service_that_is_both_captured_and_written()
    {
        var diagnostics = _compiler.Compile(external_service_documents.Http() + Capture).Diagnostics;
        var information = diagnostics.Single(diagnostic => diagnostic.Code == DiagnosticCodes.ServiceCapturedAndWritten);
        information.Severity.ShouldEqual(DiagnosticSeverity.Information);
        information.Message.ShouldContain("CustomersApi");
    }

    [Fact] void should_not_report_a_service_that_is_only_captured() =>
        Codes("service CustomersApi http\n" + Capture).ShouldBeEmpty();

    const string Capture = """
        module Sync
          feature Import
            slice Translate PullCustomers
              capture PullCustomers
                source api
                  api CustomersApi
                  route /customers
                  poll 5m
                key id
                map
                  name = name
                append CustomerSynced
                  when name
                    name = $.name
              event CustomerSynced
                name String

        """;

    string[] Codes(string source) => [.. _compiler.Compile(source).Diagnostics.Where(diagnostic => diagnostic.Severity != DiagnosticSeverity.Information).Select(diagnostic => diagnostic.Code)];

    string Replace(string find, string with) => external_service_documents.Http().Replace(find, with, StringComparison.Ordinal);
}
