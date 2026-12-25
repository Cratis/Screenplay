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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_map_a_member_of_a_supplied_row(bool required)
    {
        var result = RunMember(required, name => new SemanticCompositeValue([new(name, SemanticValue.Text("Oslo"))]));

        ((SemanticAccepted)result).Facts.Single().Values.Single().Value.ShouldEqual(SemanticValue.Text("Oslo"));
    }

    [Theory]
    [InlineData("row", true, false)]
    [InlineData("row", true, true)]
    [InlineData("member", true, false)]
    [InlineData("member", true, true)]
    [InlineData("missing member", true, false)]
    [InlineData("missing member", true, true)]
    [InlineData("caller", false, false)]
    [InlineData("caller", false, true)]
    void should_treat_a_member_without_a_value_as_absent(string absent, bool authenticated, bool required)
    {
        var result = RunMember(
            required,
            name => absent switch
            {
                "row" => SemanticValue.Null,
                "member" => new SemanticCompositeValue([new(name, SemanticValue.Null)]),
                "missing member" => new SemanticCompositeValue([]),
                _ => new SemanticCompositeValue([new(name, SemanticValue.Text("Oslo"))])
            },
            authenticated);

        if (required) ShouldRejectAbsentDetail(result);
        else ((SemanticAccepted)result).Facts.Single().Values.ShouldBeEmpty();
    }

    [Fact]
    void should_not_support_a_member_when_the_host_supplies_no_entry() =>
        ((SemanticUnsupported)RunMember(required: false, office: null)).Capability.ShouldEqual(SemanticExecutionCapability.ImplementationBody);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_reject_an_incompatible_supplied_value_without_repeating_it(bool composite)
    {
        const string Supplied = "sensitive";
        var result = RunMember(
            required: false,
            name => composite ? new SemanticCompositeValue([new(name, new SemanticCompositeValue([new(name, SemanticValue.Text(Supplied))]))]) : SemanticValue.Text(Supplied));

        ShouldRejectAbsentDetail(result);
        var message = ((SemanticRejected)result).ValidationFailures.Single().Message;
        message.ShouldContain("office.name");
        message.ShouldNotContain(Supplied);
    }

    [Fact]
    void should_reject_a_row_holding_the_member_twice_without_repeating_a_value()
    {
        var result = RunMember(
            required: false,
            name => new SemanticCompositeValue([new(name, SemanticValue.Text("first secret")), new(name, SemanticValue.Text("second secret"))]));

        ShouldRejectAbsentDetail(result);
        var message = ((SemanticRejected)result).ValidationFailures.Single().Message;
        message.ShouldContain("office.name");
        message.ShouldNotContain("secret");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_reject_a_row_with_a_property_its_read_model_does_not_declare(bool withMember)
    {
        var unknown = new SemanticPropertyValue(SemanticId.Parse("sem1:43fb56a40dadc05adc86eb340a1241799683f9b3b1bd941493ff94ca875b7c49"), SemanticValue.Text("sensitive"));
        var result = RunMember(
            required: false,
            name => new SemanticCompositeValue(withMember ? [new(name, SemanticValue.Text("Oslo")), unknown] : [unknown]));

        ShouldRejectAbsentDetail(result);
        var message = ((SemanticRejected)result).ValidationFailures.Single().Message;
        message.ShouldContain("'office'");
        message.ShouldNotContain("sensitive");
    }

    static SemanticExecutionResult RunMember(bool required, Func<SemanticId, SemanticValue>? office, bool authenticated = true)
    {
        var model = query_filter_source.Compile($$"""
            identity
              office Office optional from query MyOffice by $identity.id

            module Projects
              feature Registration
                slice StateChange RegisterProject
                  command RegisterProject
                    projectId Uuid identifier
                    produces ProjectRegistered
                      for projectId
                      officeName = $identity.office.name
                  event ProjectRegistered
                    officeName String{{(required ? string.Empty : " optional")}}
                slice StateView FindOffice
                  readmodel Office
                    name String
                    person String
                  query MyOffice => Office optional
                    by person String
            """).Model;
        var slices = model.Application.Modules.Single().Features.Single().Slices;
        var name = slices.SelectMany(slice => slice.ReadModels).Single().Properties.Single(property => property.Name == "name").Id;
        return Execute(
            model,
            slices.SelectMany(slice => slice.Commands).Single(),
            new(authenticated, [], []),
            office is null ? null : ImmutableDictionary<string, SemanticValue>.Empty.Add("office", office(name)));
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
        return Execute(model, model.Application.Modules.Single().Features.Single().Slices.Single().Commands.Single(), caller, identityDetails);
    }

    static SemanticExecutionResult Execute(
        ExecutableSemanticModel model,
        SemanticCommand command,
        SemanticCaller caller,
        ImmutableDictionary<string, SemanticValue>? identityDetails)
    {
        var plan = SemanticExecutionPlan.Compile(model).Plan!;
        var request = SemanticExecutionRequest.Create(command.Id, [new(command.Properties.Single().Id, SemanticValue.Text("00000000-0000-0000-0000-000000000001"))], []) with
        {
            Caller = caller,
            IdentityDetails = identityDetails
        };
        return new SemanticEvaluator().Execute(plan, SemanticWorld.Empty, request);
    }
}
