// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Files;

namespace Cratis.Screenplay.for_Platform;

public class when_composing_the_platform_preset : given.a_platform_model
{
    [Theory]
    [InlineData(Model, null)]
    [InlineData("concept Other : String", DiagnosticCodes.PlatformRequiresPersonalAgentTokens)]
    [InlineData(Standard + "\n" + Model, DiagnosticCodes.InvalidPlatformDeclaration)]
    void should_check_the_preset_after_resolving_imports(string imported, string? expectedError)
    {
        const string root = Standard + "\nimport \"other.play\"";
        Compiler.Compile(root).Success.ShouldBeTrue();
        var files = new InMemoryPlayDocumentSource(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["application.play"] = root,
            ["other.play"] = imported
        });
        var result = PlayApplicationAssembly.Compile(Compiler, ["application.play"], files).Result;
        if (expectedError is null)
        {
            result.Success.ShouldBeTrue();
        }
        else
        {
            var error = result.Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            error.Code.ShouldEqual(expectedError);
            error.Location.Line.ShouldEqual(1);
            error.Location.Path.ShouldEqual(expectedError == DiagnosticCodes.InvalidPlatformDeclaration ? "other.play" : "application.play");
        }
    }
}
