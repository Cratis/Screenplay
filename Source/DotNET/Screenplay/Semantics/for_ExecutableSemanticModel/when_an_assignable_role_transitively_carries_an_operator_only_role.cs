// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.for_ExecutableSemanticModel;

public class when_an_assignable_role_transitively_carries_an_operator_only_role : Specification
{
    ExecutableSemanticModel _model;
    SemanticApplication _application;
    Exception? _exception;

    void Establish()
    {
        _model = canonical_serialization_golden_vectors.CreateSemanticModelV78();
        _application = _model.Application with
        {
            Roles = [.. _model.Application.Roles, new("Reader", ["Reviewer"], false), new("Reviewer", ["Operator"], false)]
        };
    }

    void Because() => _exception = Catch.Exception(() => ExecutableSemanticModel.Create(_model.LanguageVersion, _model.SemanticVersion, _application));

    [Fact] void should_refuse_the_model() => _exception.ShouldBeOfExactType<InvalidSemanticContract>();
}
