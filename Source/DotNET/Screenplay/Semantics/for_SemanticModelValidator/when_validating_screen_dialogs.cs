// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.for_SemanticModelValidator;

public class when_validating_screen_dialogs : Specification
{
    ExecutableSemanticModel _model;
    SemanticSlice _slice;
    SemanticScreen _origin;
    SemanticScreenNavigation _opening;

    void Establish()
    {
        _model = canonical_serialization_golden_vectors.CreateSemanticModelV84();
        _slice = _model.Application.Modules.SelectMany(module => module.Features).SelectMany(feature => feature.Slices)
            .Single(slice => slice.Screens.Any(screen => screen.Navigation.Any(opening => opening.Opens == "screen-dialog")));
        _origin = _slice.Screens.Single(screen => screen.Navigation.Any(opening => opening.Opens == "screen-dialog"));
        _opening = _origin.Navigation.Single(opening => opening.Opens == "screen-dialog");
    }

    [Fact] void should_not_admit_screen_dialogs_at_v83() => Rejected(_opening, LanguageVersion.V83, SemanticVersion.V83);
    [Fact] void should_not_admit_parameters_on_a_legacy_dialog() => Rejected(_opening with { Opens = "dialog" });
    [Fact] void should_not_admit_an_unknown_argument_id() => Rejected(_opening with { Parameters = [_opening.Parameters.Single() with { Argument = _origin.Id }] });
    [Fact] void should_require_every_key_to_be_bound() => Rejected(_opening with { Parameters = [] });
    [Fact] void should_not_admit_a_duplicate_binding() => Rejected(_opening with { Parameters = [_opening.Parameters.Single(), _opening.Parameters.Single()] });

    void Rejected(SemanticScreenNavigation opening, LanguageVersion? language = null, SemanticVersion? semantics = null)
    {
        var application = _model.Application with
        {
            Modules = [.. _model.Application.Modules.Select(module => module with
            {
                Features = [.. module.Features.Select(feature => feature with
                {
                    Slices = [.. feature.Slices.Select(slice => slice.Id == _slice.Id ? slice with
                    {
                        Screens = [.. slice.Screens.Select(screen => screen.Id == _origin.Id ? screen with
                        {
                            Navigation = [.. screen.Navigation.Select(navigation => navigation == _opening ? opening : navigation)]
                        } : screen)]
                    } : slice)]
                })]
            })]
        };
        Assert.Throws<InvalidSemanticContract>(() => ExecutableSemanticModel.Create(language ?? _model.LanguageVersion, semantics ?? _model.SemanticVersion, application));
    }
}
