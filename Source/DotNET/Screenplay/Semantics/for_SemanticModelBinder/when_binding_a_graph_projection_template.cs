// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_a_graph_projection_template : given.a_graph_projection_source
{
    [Fact]
    void should_refuse_template_mapping_admission()
    {
        var source = Source.Replace("personId = $eventSourceId", "personId = `${$eventSourceId}`", StringComparison.Ordinal);
        var result = Bind(source);
        result.Success.ShouldBeFalse();
        var diagnostic = result.Diagnostics.Single(diagnostic => diagnostic.Code == DiagnosticCodes.ProjectionTemplateInGraphMapping);
        diagnostic.Arguments.ContainsKey("subject").ShouldBeTrue();
    }
}
