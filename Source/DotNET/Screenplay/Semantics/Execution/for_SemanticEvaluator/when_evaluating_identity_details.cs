// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticEvaluator;

public class when_evaluating_identity_details
{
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
        var result = Run($"  department String{optional} from claim \"department\"", "$identity.department", optional, caller);
        if (required && expected is null)
        {
            result.ShouldBeOfExactType<SemanticRejected>();
            ((SemanticRejected)result).Category.ShouldEqual(SemanticRejectionCategory.Validation);
            result.World.ShouldEqual(SemanticWorld.Empty);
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
        var result = Run("  department String\n    ```csharp\n    return \"Finance\";\n    ```", source, string.Empty, new(true, [], []));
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

    static SemanticExecutionResult Run(string details, string source, string optional, SemanticCaller caller)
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
                      department = {source}
                  event ProjectRegistered
                    department String{optional}
            """).Model;
        var plan = SemanticExecutionPlan.Compile(model).Plan!;
        var command = model.Application.Modules.Single().Features.Single().Slices.Single().Commands.Single();
        var request = SemanticExecutionRequest.Create(command.Id, [new(command.Properties.Single().Id, SemanticValue.Text("00000000-0000-0000-0000-000000000001"))], []) with
        {
            Caller = caller
        };
        return new SemanticEvaluator().Execute(plan, SemanticWorld.Empty, request);
    }
}
