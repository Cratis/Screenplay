// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Parsing.for_ServiceParser.given;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Parsing.for_ServiceParser;

public class when_parsing_secrets_and_managed_identity : Specification
{
    const string Service = """
        service CustomersApi http
          allow writes
          managed identity scope "api://customers/.default" client "1111-2222"
          operation PutCustomer upsert PUT /customers/{key}
            header X-Tenant "acme"
            header X-Api-Key secret "customers-api-key"
            body apiToken secret "customer-{key}-token"
          operation DeleteCustomer remove DELETE /customers/{key}
          operation GetCustomer read GET /customers/{key}

        """;

    const string SystemAssigned = """
        service Ledger grpc
          managed identity scope "api://ledger/.default"
          operation GetAccount read ledger.Accounts/Get
            key accountId

        """;

    readonly ScreenplayCompiler _compiler = new();
    ApplicationSyntax _parsed = null!;
    ApplicationSyntax _system = null!;
    string _printed = string.Empty;
    ApplicationSyntax _reprinted = null!;
    ApplicationSyntax _restored = null!;

    void Establish()
    {
        _parsed = _compiler.Parse(Service + external_service_documents.HttpSink + external_service_documents.Module).Value!;
        _system = _compiler.Parse(SystemAssigned).Value!;
    }

    void Because()
    {
        _printed = new ScreenplayPrinter().Print(_parsed);
        _reprinted = _compiler.Parse(_printed).Value!;
        _restored = (ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(_parsed));
    }

    ServiceOperationSyntax Put(ApplicationSyntax application) => application.Services.Single().Operations.First();

    [Fact] void should_parse_a_secret_header_without_a_value()
    {
        var header = Put(_parsed).Headers.Last();
        header.Name.ShouldEqual("X-Api-Key");
        header.Secret.ShouldEqual("customers-api-key");
        header.Value.ShouldEqual(string.Empty);
    }

    [Fact] void should_keep_a_literal_header_literal() => Put(_parsed).Headers.First().Secret.ShouldBeNull();

    [Fact] void should_parse_a_body_secret_with_its_per_instance_name()
    {
        var secret = Put(_parsed).BodySecrets.Single();
        secret.Property.ShouldEqual("apiToken");
        secret.Secret.ShouldEqual("customer-{key}-token");
    }

    [Fact] void should_still_send_the_read_model_with_a_body_secret() => Put(_parsed).SendsBody.ShouldBeTrue();

    [Fact] void should_parse_a_managed_identity_with_a_client()
    {
        var identity = _parsed.Services.Single().ManagedIdentity!;
        identity.Scope.ShouldEqual("api://customers/.default");
        identity.ClientId.ShouldEqual("1111-2222");
    }

    [Fact] void should_parse_the_system_assigned_identity_without_a_client() => _system.Services.Single().ManagedIdentity!.ClientId.ShouldBeNull();

    [Fact] void should_print_the_managed_identity() => _printed.ShouldContain("  managed identity scope \"api://customers/.default\" client \"1111-2222\"\n");

    [Fact] void should_print_the_secret_header() => _printed.ShouldContain("    header X-Api-Key secret \"customers-api-key\"\n");

    [Fact] void should_print_the_body_secret() => _printed.ShouldContain("    body apiToken secret \"customer-{key}-token\"\n");

    [Fact] void should_print_the_same_text_again() => new ScreenplayPrinter().Print(_reprinted).ShouldEqual(_printed);

    [Fact] void should_round_trip_through_syntax_json()
    {
        _restored.Services.Single().ManagedIdentity!.Scope.ShouldEqual("api://customers/.default");
        Put(_restored).Headers.Last().Secret.ShouldEqual("customers-api-key");
        Put(_restored).BodySecrets.Single().Secret.ShouldEqual("customer-{key}-token");
    }

    [Fact] void should_write_none_of_the_new_members_for_a_service_that_has_none()
    {
        var plain = SyntaxJson.Serialize(_compiler.Parse(external_service_documents.HttpService + external_service_documents.HttpSink + external_service_documents.Module).Value!).GetProperty("services")[0];
        plain.TryGetProperty("managedIdentity", out _).ShouldBeFalse();
        var operation = plain.GetProperty("operations")[0];
        operation.TryGetProperty("bodySecrets", out _).ShouldBeFalse();
        operation.GetProperty("headers")[0].TryGetProperty("secret", out _).ShouldBeFalse();
    }

    [Fact] void should_report_a_second_managed_identity_and_a_malformed_one()
    {
        var diagnostics = _compiler.Parse("service Api http\n  managed identity scope \"a\"\n  managed identity scope \"b\"\n  managed identity\n").Diagnostics;
        diagnostics.Count(diagnostic => diagnostic.Code == Diagnostics.DiagnosticCodes.InvalidExternalService).ShouldEqual(2);
    }

    [Fact] void should_refuse_a_body_secret_on_a_grpc_operation() =>
        _compiler.Parse("service Api grpc\n  operation Put upsert pkg.Rows/Put\n    key id\n    body token secret \"x\"\n").Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(Diagnostics.DiagnosticCodes.InvalidExternalService);
}
