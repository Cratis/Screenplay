// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_groups : given.a_semantic_binder
{
    const string Module = """
        module Payments
          feature Settlement
            slice StateChange SettleInvoice
              event InvoiceSettled
                invoiceId Uuid
        """;
    const string Source = "group Payroll\ngroup Finance\n  description \"Works in finance\"\npolicy Finance\n  require group \"Finance\"\n";
    CompilationResult<SemanticCompilation> _result;

    void Because() => _result = Bind(Source + Module);

    ExecutableSemanticModel Model => _result.Value!.Model;

    [Fact] void should_bind() => Assert.True(_result.Success, string.Join('\n', _result.Diagnostics.Select(diagnostic => diagnostic.Code)));
    [Fact] void should_select_esm_v80() => Model.SemanticVersion.ToString().ShouldEqual("80.0");
    [Fact] void should_keep_roles_only_at_v78() => Bind("role Auditor\n" + Module).Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V78);
    [Fact] void should_bind_a_group_policy_condition() => Model.Application.Policies.Single().Condition.GetType().Name.ShouldEqual("SemanticGroupCondition");
    [Fact]
    void should_write_the_groups_in_name_order_with_optional_descriptions() => JsonDocument.Parse(SemanticModelSerializer.Serialize(Model)).RootElement
        .GetProperty("application").GetProperty("groups").EnumerateArray().Select(group => (group.GetProperty("name").GetString(), group.TryGetProperty("description", out var value) ? value.GetString() : null))
        .ShouldEqual([("Finance", "Works in finance"), ("Payroll", null)]);
    [Fact] void should_round_trip_the_canonical_form() => SemanticModelSerializer.Serialize(SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(Model))).ShouldEqual(SemanticModelSerializer.Serialize(Model));
}
