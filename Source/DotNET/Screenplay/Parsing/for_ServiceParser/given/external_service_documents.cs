// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Parsing.for_ServiceParser.given;

/// <summary>
/// Documents that store a read model in an external service, spelled the way a model author writes them.
/// </summary>
public static class external_service_documents
{
    public const string HttpService = """
        service CustomersApi http
          allow writes
          operation PutCustomer upsert PUT /customers/{key}
            header X-Tenant "acme"
          operation DeleteCustomer remove DELETE /customers/{key}
          operation GetCustomer read GET /customers/{key}
            body none

        """;

    public const string GrpcService = """
        service Ledger grpc
          allow writes
          operation PutAccount upsert ledger.Accounts/Put
            key accountId
            body account
            idempotent
          operation DeleteAccount remove ledger.Accounts/Delete
            key accountId
            idempotent
          operation GetAccount read ledger.Accounts/Get
            key accountId

        """;

    public const string HttpSink = """
        sink Customers for readmodels
          external CustomersApi
            upsert PutCustomer
            remove DeleteCustomer
            read GetCustomer
            replay allowed

        """;

    public const string GrpcSink = """
        sink Accounts for readmodels
          external Ledger
            upsert PutAccount
            remove DeleteAccount
            read GetAccount
            replay none

        """;

    public const string Module = """
        module Crm
          feature Customers
            slice StateView CustomerList
              event CustomerRegistered
                name String
              event CustomerRemoved
              readmodel Customer
                sink Customers
                id String key
                name String
              projection BuildCustomer => Customer
                from CustomerRegistered
                  id = $eventSourceId
                  name = name
                remove with CustomerRemoved

        """;

    public static string Document(string services, string sinks, string module) => services + sinks + module;

    public static string Http() => Document(HttpService, HttpSink, Module);
}
