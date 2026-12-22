// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_projection_blocks;

public class projection_templates : given.a_projection_block_binder
{
    [Theory]
    [InlineData("from OrderShipped\n  events = `${carrier}`", DiagnosticCodes.ProjectionTemplateTargetNotText)]
    [InlineData("from OrderShipped\n  add total by `${carrier}`", DiagnosticCodes.ProjectionTemplateTargetNotText)]
    [InlineData("from OrderShipped\n  status = `${carrier}`", DiagnosticCodes.ProjectionTemplateTargetNotText)]
    [InlineData("from OrderShipped key `${carrier}`", DiagnosticCodes.ProjectionTemplateInKey)]
    [InlineData("children lines identified by lineNumber\n  from LineAdded key lineNumber\n    parent `${orderId}`", DiagnosticCodes.ProjectionTemplateInKey)]
    [InlineData("every\n  label = `Each shipment`", DiagnosticCodes.ProjectionTemplateInEveryBlock)]
    [InlineData("all\n  label = `All shipments`", DiagnosticCodes.ProjectionTemplateInEveryBlock)]
    [InlineData("from OrderPlaced\n  label = `${quantity}`", DiagnosticCodes.ProjectionTemplatePartNotAdmitted)]
    [InlineData("from OrderPlaced\n  label = `${$eventContext.tags}`", DiagnosticCodes.ProjectionTemplatePartNotAdmitted)]
    [InlineData("from OrderPlaced\n  label = `${$causedBy}`", DiagnosticCodes.ProjectionTemplatePartNotAdmitted)]
    [InlineData("from OrderShipped\n  label = `${dispatchedAt}`", DiagnosticCodes.ProjectionTemplatePartNotAdmitted)]
    [InlineData("from OrderShipped\n  label = `${promisedAt}`", DiagnosticCodes.ProjectionTemplatePartNotAdmitted)]
    [InlineData("from OrderShipped\n  label = `${$eventContext.occurred}`", DiagnosticCodes.ProjectionTemplatePartNotAdmitted)]
    void should_refuse_a_template_at_executable_admission(string body, string code)
    {
        var result = BindProjection("projection Orders => OrderView", body);
        var diagnostic = result.Diagnostics.Single(_ => _.Code == code);
        diagnostic.Arguments.ContainsKey("subject").ShouldBeTrue();
        result.Success.ShouldBeFalse();
    }

    [Theory]
    [InlineData("from OrderPlaced key orderId\n  label = label\njoin customer on customerId\n  with CustomerRegistered\n    no automap\n    customerName = `Customer: ${customerName}`")]
    [InlineData("children lines identified by lineNumber\n  from LineAdded key lineNumber\n    parent orderId\n    productId = `Line ${lineNumber}`")]
    void should_bind_templates_in_joins_and_child_scopes(string body)
    {
        var result = BindProjection("projection Orders => OrderView", body);
        result.Success.ShouldBeTrue();
        result.Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V68);
    }

}
