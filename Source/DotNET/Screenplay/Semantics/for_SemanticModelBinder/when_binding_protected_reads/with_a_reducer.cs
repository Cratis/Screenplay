// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_protected_reads;

public class with_a_reducer : given.a_protected_read_model
{
    [Fact]
    void should_admit_an_unfiltered_reducer_view_in_v75()
    {
        var source = Source.Replace("      projection Build => View\n        from Recorded\n          id = $eventSourceId\n          value = value\n        remove with Removed", "      reducer Reduce => View\n        on Recorded\n          ```csharp\n          return context.State;\n          ```", StringComparison.Ordinal);
        var result = Bind(source);
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        result.Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V75);
        result.Value.Model.Application.Modules.Single().Features.Single().Slices.SelectMany(slice => slice.Commands).Single().Reads.Single().Reducer.ShouldEqual("Reduce");
    }
}
