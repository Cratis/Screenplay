// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Comparison;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Serialization;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Ui.for_ExecutableScreens.given;

public class a_model_that_declares_a_role : Specification
{
    protected ScreenplayWorkspace _workspace;
    protected ExecutableScreensResult _admitted;

    protected static ScreenplayWorkspace WorkspaceWithRole(string source) =>
        ComparedModel.FromSources("Application", new Dictionary<string, string> { ["application.play"] = "role Librarian\n\n" + source }).Workspace;

    protected ExecutableSemanticModel RoundTrippedModel() =>
        SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(_admitted.Compilation!.Model));
}
