// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Files.for_PlayFileWriter;

public class when_expanding_scenarios : Specification
{
    CompilationResult<ApplicationSyntax> _result;
    FeatureSyntax _feature;

    void Because()
    {
        var compiler = new ScreenplayCompiler();
        var original = compiler.Parse("""
            module Orders
              feature Fulfillment
                scenario Deliver
                  step Place
                    when PlaceOrder
                slice StateChange Placing
                  command PlaceOrder
                    number String
                feature Returns
                  scenario Return
                    step Start
                      when StartReturn
                  slice StateChange Starting
                    command StartReturn
                      number String
            """).Value!;
        _result = PlayFolderMerge.Merge([.. new PlayFileWriter().Expand(original).Select(file => compiler.Parse(file.Content, file.RelativePath))]);
        _feature = _result.Value!.Modules.Single().Features.Single();
    }

    [Fact] void should_merge_without_diagnostics() => _result.Diagnostics.ShouldBeEmpty();
    [Fact] void should_keep_the_scenario_once() => _feature.Scenarios.Single().Name.ShouldEqual("Deliver");
    [Fact] void should_keep_the_nested_feature_scenario_once() => _feature.Features.Single().Scenarios.Single().Name.ShouldEqual("Return");
}
