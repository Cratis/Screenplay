// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticEvaluator;

public class when_evaluating_identity_details
{
    const string CodeSourcedDepartment = """
          department String
            ```csharp
            return "Finance";
            ```
        """;

    [Theory]
    [InlineData(true, "Accounting", false, "Accounting")]
    [InlineData(false, "Accounting", false, null)]
    [InlineData(true, null, true, null)]
    [InlineData(true, null, false, null)]
    [InlineData(false, "Accounting", true, null)]
    void should_resolve_claims_as_the_caller(bool authenticated, string? claim, bool required, string? expected)
    {
        var optional = required ? string.Empty : " optional";
        var caller = new SemanticCaller(authenticated, [], claim is null ? [] : [new("department", claim)]);
        var result = Run($"  department String{optional} from claim \"department\"", ("$identity.department", optional), caller);
        if (required && expected is null)
        {
            ShouldRejectAbsentDetail(result);
            return;
        }

        var values = ((SemanticAccepted)result).Facts.Single().Values;
        if (expected is null) values.ShouldBeEmpty();
        else values.Single().Value.ShouldEqual(SemanticValue.Text(expected));
    }

    [Theory]
    [InlineData("$identity.department", true)]
    [InlineData("\"Finance\"", false)]
    void should_only_refuse_code_when_a_mapping_reads_it(string source, bool unsupported)
    {
        var result = Run(CodeSourcedDepartment, (source, string.Empty), new(true, [], []));
        if (unsupported)
        {
            ((SemanticUnsupported)result).Capability.ShouldEqual(SemanticExecutionCapability.ImplementationBody);
            result.World.ShouldEqual(SemanticWorld.Empty);
        }
        else
        {
            result.ShouldBeOfExactType<SemanticAccepted>();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_use_a_host_supplied_code_detail_only_for_an_authenticated_caller(bool authenticated)
    {
        var supplied = SemanticValue.Text("Accounting");
        var result = Run(CodeSourcedDepartment, ("$identity.department", string.Empty), new(authenticated, [], []), HostResolved(supplied));

        if (authenticated) ((SemanticAccepted)result).Facts.Single().Values.Single().Value.ShouldEqual(supplied);
        else ShouldRejectAbsentDetail(result);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_treat_a_supplied_null_as_absent_instead_of_resolving_the_claim(bool required)
    {
        var optional = required ? string.Empty : " optional";
        var caller = new SemanticCaller(true, [], [new("department", "Accounting")]);
        var result = Run($"  department String{optional} from claim \"department\"", ("$identity.department", optional), caller, HostResolved(SemanticValue.Null));

        if (required) ShouldRejectAbsentDetail(result);
        else ((SemanticAccepted)result).Facts.Single().Values.ShouldBeEmpty();
    }

    static void ShouldRejectAbsentDetail(SemanticExecutionResult result)
    {
        result.ShouldBeOfExactType<SemanticRejected>();
        ((SemanticRejected)result).Category.ShouldEqual(SemanticRejectionCategory.Validation);
        result.World.ShouldEqual(SemanticWorld.Empty);
    }

    static ImmutableDictionary<string, SemanticValue> HostResolved(SemanticValue value) =>
        ImmutableDictionary<string, SemanticValue>.Empty.Add("department", value);

    static SemanticExecutionResult Run(
        string details,
        (string Source, string Optional) mapping,
        SemanticCaller caller,
        ImmutableDictionary<string, SemanticValue>? identityDetails = null)
    {
        var model = query_filter_source.Compile($"""
            identity
            {details}

            module Projects
              feature Registration
                slice StateChange RegisterProject
                  command RegisterProject
                    projectId Uuid identifier
                    produces ProjectRegistered
                      for projectId
                      department = {mapping.Source}
                  event ProjectRegistered
                    department String{mapping.Optional}
            """).Model;
        var plan = SemanticExecutionPlan.Compile(model).Plan!;
        var command = model.Application.Modules.Single().Features.Single().Slices.Single().Commands.Single();
        var request = SemanticExecutionRequest.Create(command.Id, [new(command.Properties.Single().Id, SemanticValue.Text("00000000-0000-0000-0000-000000000001"))], []) with
        {
            Caller = caller,
            IdentityDetails = identityDetails
        };
        return new SemanticEvaluator().Execute(plan, SemanticWorld.Empty, request);
    }
}
