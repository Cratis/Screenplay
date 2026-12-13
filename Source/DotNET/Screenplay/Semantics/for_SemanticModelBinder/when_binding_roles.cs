// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_roles : given.a_semantic_binder
{
    const string Source =
        """
        role Member

        role Maintainer
          description "Runs the workspace"
          carries Member
          carries cratis-identity:access-administrator
          operator only

        policy Maintainers
          require role "Maintainer"

        module Payments
          feature Settlement
            slice StateChange SettleInvoice
              event InvoiceSettled
                invoiceId Uuid
        """;

    CompilationResult<SemanticCompilation> _result;

    void Because() => _result = Bind(Source);

    ExecutableSemanticModel Model => _result.Value!.Model;

    SemanticRole Maintainer => Model.Application.Roles.Single(_ => _.Name == "Maintainer");

    [Fact] void should_bind() => Assert.True(_result.Success, string.Join('\n', _result.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}")));
    [Fact] void should_select_esm_v78() => Model.SemanticVersion.ShouldEqual(SemanticVersion.V78);
    [Fact] void should_keep_the_roles_in_declaration_order() => Model.Application.Roles.Select(_ => _.Name).ShouldEqual(["Member", "Maintainer"]);
    [Fact] void should_carry_the_description() => Maintainer.Description.ShouldEqual("Runs the workspace");
    [Fact] void should_carry_the_carried_roles() => Maintainer.Carries.AsEnumerable().ShouldEqual(["Member", "cratis-identity:access-administrator"]);
    [Fact] void should_carry_who_may_assign_it() => Maintainer.OperatorOnly.ShouldBeTrue();
    [Fact] void should_write_the_roles_ordered_by_name() => System.Text.Encoding.UTF8.GetString(SemanticModelSerializer.Serialize(Model)).ShouldContain("\"roles\":[{\"name\":\"Maintainer\",\"description\":\"Runs the workspace\",\"carries\":[\"Member\",\"cratis-identity:access-administrator\"],\"operatorOnly\":true},{\"name\":\"Member\",\"carries\":[],\"operatorOnly\":false}]");
    [Fact] void should_round_trip_through_the_canonical_form() => SemanticModelSerializer.Serialize(SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(Model))).ShouldEqual(SemanticModelSerializer.Serialize(Model));
}
