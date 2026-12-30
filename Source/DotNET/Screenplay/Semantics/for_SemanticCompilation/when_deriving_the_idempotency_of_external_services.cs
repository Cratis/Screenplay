// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Parsing.for_ServiceParser.given;

namespace Cratis.Screenplay.Semantics.for_SemanticCompilation;

public class when_deriving_the_idempotency_of_external_services : for_SemanticModelBinder.given.a_semantic_binder
{
    CompilationResult<SemanticCompilation> _byVerb = null!;
    CompilationResult<SemanticCompilation> _derivedAllowed = null!;
    CompilationResult<SemanticCompilation> _derivedNone = null!;
    CompilationResult<SemanticCompilation> _statedNone = null!;
    CompilationResult<SemanticCompilation> _postedAndStated = null!;
    CompilationResult<SemanticCompilation> _grpc = null!;

    void Because()
    {
        _byVerb = Bind(external_service_documents.Http());
        _derivedAllowed = Bind(external_service_documents.Http().Replace("    replay allowed\n", string.Empty, StringComparison.Ordinal));
        _derivedNone = Bind(external_service_documents.Http().Replace("upsert PUT", "upsert POST", StringComparison.Ordinal).Replace("    replay allowed\n", string.Empty, StringComparison.Ordinal));
        _statedNone = Bind(external_service_documents.Http().Replace("replay allowed", "replay none", StringComparison.Ordinal));
        _postedAndStated = Bind(external_service_documents.Http().Replace("operation PutCustomer upsert PUT /customers/{key}\n", "operation PutCustomer upsert POST /customers/{key}\n    idempotent\n", StringComparison.Ordinal));
        _grpc = Bind(external_service_documents.GrpcService + external_service_documents.GrpcSink + external_service_documents.Module.Replace("sink Customers", "sink Accounts", StringComparison.Ordinal));
    }

    [Fact] void should_resolve_a_put_upsert_to_idempotent_by_its_verb() => Operation(_byVerb, "PutCustomer").IsIdempotent.ShouldBeTrue();

    [Fact] void should_resolve_a_delete_remove_to_idempotent_by_its_verb() => Operation(_byVerb, "DeleteCustomer").IsIdempotent.ShouldBeTrue();

    [Fact] void should_carry_that_the_operation_did_not_say() => Operation(_byVerb, "PutCustomer").Idempotency.ShouldEqual(SemanticServiceOperationIdempotency.Unspecified);

    [Fact] void should_treat_a_read_as_inherently_safe() => Operation(_byVerb, "GetCustomer").IsIdempotent.ShouldBeTrue();

    [Fact] void should_resolve_a_post_upsert_to_not_idempotent() => Operation(_derivedNone, "PutCustomer").IsIdempotent.ShouldBeFalse();

    [Fact] void should_let_a_statement_override_the_verb() => Operation(_postedAndStated, "PutCustomer").IsIdempotent.ShouldBeTrue();

    [Fact] void should_carry_what_the_operation_states() => Operation(_postedAndStated, "PutCustomer").Idempotency.ShouldEqual(SemanticServiceOperationIdempotency.Idempotent);

    [Fact] void should_carry_what_a_grpc_operation_states() => Operation(_grpc, "PutAccount").IsIdempotent.ShouldBeTrue();

    [Fact] void should_derive_replay_allowed_when_every_write_is_idempotent() => _derivedAllowed.Value!.Sinks.Single().External!.Replay.ShouldEqual(SemanticSinkReplay.Allowed);

    [Fact] void should_carry_that_a_derived_replay_was_not_stated() => _derivedAllowed.Value!.Sinks.Single().External!.StatedReplay.ShouldBeNull();

    [Fact] void should_derive_replay_none_when_a_write_is_not_idempotent() => _derivedNone.Value!.Sinks.Single().External!.Replay.ShouldEqual(SemanticSinkReplay.None);

    [Fact] void should_derive_replay_allowed_from_a_statement_that_makes_a_post_idempotent() => _postedAndStated.Value!.Sinks.Single().External!.Replay.ShouldEqual(SemanticSinkReplay.Allowed);

    [Fact] void should_keep_a_stated_replay_none_over_idempotent_writes()
    {
        var external = _statedNone.Value!.Sinks.Single().External!;
        external.Replay.ShouldEqual(SemanticSinkReplay.None);
        external.StatedReplay.ShouldEqual(SemanticSinkReplay.None);
    }

    [Fact] void should_carry_a_stated_replay_allowed() => _byVerb.Value!.Sinks.Single().External!.StatedReplay.ShouldEqual(SemanticSinkReplay.Allowed);

    static SemanticServiceOperation Operation(CompilationResult<SemanticCompilation> result, string name) =>
        result.Value!.ExternalServices.Single().Operations.Single(operation => operation.Name == name);
}
