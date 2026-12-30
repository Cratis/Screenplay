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

    [Fact] void should_accept_a_sink_that_states_no_replay_when_its_writes_repeat_safely() => Codes(Replace("    replay allowed\n", string.Empty)).ShouldBeEmpty();

    [Fact] void should_refuse_a_grpc_upsert_that_does_not_say_whether_it_is_idempotent() =>
        Codes(Grpc(GrpcService.Replace("    body account\n    idempotent\n", "    body account\n", StringComparison.Ordinal))).ShouldContain(DiagnosticCodes.GrpcWriteOperationNeedsIdempotency);

    [Fact] void should_refuse_a_grpc_remove_that_does_not_say_whether_it_is_idempotent() =>
        Codes(Grpc(GrpcService.Replace("    key accountId\n    idempotent\n  operation GetAccount", "    key accountId\n  operation GetAccount", StringComparison.Ordinal))).ShouldContain(DiagnosticCodes.GrpcWriteOperationNeedsIdempotency);

    [Fact] void should_name_the_grpc_operation_that_does_not_say()
    {
        var source = Grpc(GrpcService.Replace("    body account\n    idempotent\n", "    body account\n", StringComparison.Ordinal));
        _compiler.Compile(source).Diagnostics.Single(diagnostic => diagnostic.Code == DiagnosticCodes.GrpcWriteOperationNeedsIdempotency).Message.ShouldContain("PutAccount");
    }

    [Fact] void should_not_ask_a_grpc_read_to_say_whether_it_is_idempotent() => Codes(Grpc(GrpcService)).ShouldBeEmpty();

    [Fact] void should_accept_a_grpc_write_that_says_it_is_not_idempotent_when_replay_is_none() =>
        Codes(Grpc(GrpcService.Replace("    body account\n    idempotent\n", "    body account\n    not idempotent\n", StringComparison.Ordinal))).ShouldBeEmpty();

    [Fact] void should_refuse_an_idempotency_statement_on_a_read() =>
        Codes(Replace("operation GetCustomer read GET /customers/{key}\n", "operation GetCustomer read GET /customers/{key}\n    idempotent\n")).ShouldContain(DiagnosticCodes.InvalidExternalService);

    [Fact] void should_refuse_an_operation_that_states_its_idempotency_twice() =>
        Codes(Replace("operation PutCustomer upsert PUT /customers/{key}\n", "operation PutCustomer upsert PUT /customers/{key}\n    idempotent\n    not idempotent\n")).ShouldContain(DiagnosticCodes.InvalidExternalService);

    [Fact] void should_refuse_replay_allowed_over_a_post_upsert() =>
        Codes(Replace("upsert PUT", "upsert POST")).ShouldContain(DiagnosticCodes.SinkReplayOverNonIdempotentWrite);

    [Fact] void should_refuse_replay_allowed_over_a_patch_upsert() =>
        Codes(Replace("upsert PUT", "upsert PATCH")).ShouldContain(DiagnosticCodes.SinkReplayOverNonIdempotentWrite);

    [Fact] void should_refuse_replay_allowed_over_a_post_remove() =>
        Codes(Replace("remove DELETE", "remove POST")).ShouldContain(DiagnosticCodes.SinkReplayOverNonIdempotentWrite);

    [Fact] void should_refuse_replay_allowed_over_an_upsert_that_says_it_is_not_idempotent() =>
        Codes(Replace("operation PutCustomer upsert PUT /customers/{key}\n", "operation PutCustomer upsert PUT /customers/{key}\n    not idempotent\n")).ShouldContain(DiagnosticCodes.SinkReplayOverNonIdempotentWrite);

    [Fact] void should_name_the_operation_that_forbids_replay()
    {
        var message = _compiler.Compile(Replace("upsert PUT", "upsert POST")).Diagnostics.Single(diagnostic => diagnostic.Code == DiagnosticCodes.SinkReplayOverNonIdempotentWrite).Message;
        message.ShouldContain("PutCustomer");
        message.ShouldContain("replay none");
    }

    [Fact] void should_accept_replay_allowed_over_a_post_upsert_that_says_it_is_idempotent() =>
        Codes(Replace("upsert PUT", "upsert POST").Replace("operation PutCustomer upsert POST /customers/{key}\n", "operation PutCustomer upsert POST /customers/{key}\n    idempotent\n", StringComparison.Ordinal)).ShouldBeEmpty();

    [Fact] void should_accept_replay_none_over_a_post_upsert() =>
        Codes(Replace("upsert PUT", "upsert POST").Replace("replay allowed", "replay none", StringComparison.Ordinal)).ShouldBeEmpty();

    [Fact] void should_report_information_when_replay_is_unstated_over_a_post_upsert()
    {
        var diagnostic = _compiler.Compile(Replace("upsert PUT", "upsert POST").Replace("    replay allowed\n", string.Empty, StringComparison.Ordinal)).Diagnostics.Single(candidate => candidate.Code == DiagnosticCodes.NonIdempotentWriteReplayUnstated);
        diagnostic.Severity.ShouldEqual(DiagnosticSeverity.Information);
        diagnostic.Message.ShouldContain("PutCustomer");
    }

    [Fact] void should_report_nothing_about_replay_when_it_is_unstated_over_idempotent_writes() =>
        _compiler.Compile(Replace("    replay allowed\n", string.Empty)).Diagnostics.Select(diagnostic => diagnostic.Code).ShouldNotContain(DiagnosticCodes.NonIdempotentWriteReplayUnstated);

    [Fact] void should_not_report_replay_when_a_non_idempotent_operation_is_not_used_by_the_sink() =>
        Codes(Replace("operation GetCustomer read", "operation Audit upsert POST /audit/{key}\n  operation GetCustomer read")).ShouldBeEmpty();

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

    const string GrpcService = external_service_documents.GrpcService;

    static string Grpc(string service) => service + external_service_documents.GrpcSink + external_service_documents.Module.Replace("sink Customers", "sink Accounts", StringComparison.Ordinal);

    string[] Codes(string source) => [.. _compiler.Compile(source).Diagnostics.Where(diagnostic => diagnostic.Severity != DiagnosticSeverity.Information).Select(diagnostic => diagnostic.Code)];

    string Replace(string find, string with) => external_service_documents.Http().Replace(find, with, StringComparison.Ordinal);
}
