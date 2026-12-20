// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Diagnostics.for_Diagnostic;

public class when_suggesting_corrections : Specification
{
    const string Prefix = "module M\n  feature F\n    slice Automation S\n";

    [Theory]
    [InlineData("      event OrderPlaced\n      command PlaceOrder\n        produces OrderPlaecd", DiagnosticCodes.UnknownEvent, "OrderPlaced")]
    [InlineData("      event Requested\n      command PlaceOrder\n      reaction R\n        when Requested\n          invokes PlaceOder", DiagnosticCodes.UnknownCommand, "PlaceOrder")]
    [InlineData("      event OrderPlaced\n        amount Int\n      command PlaceOrder\n        amount Int\n        produces OrderPlaced\n          amunt = amount", DiagnosticCodes.UnknownEventField, "amount")]
    [InlineData("      comand PlaceOrder", DiagnosticCodes.UnknownSliceDirective, "command")]
    public void should_suggest_the_nearest_name(string body, string code, string replacement) =>
        new ScreenplayCompiler().Compile(Prefix + body).Diagnostics.Single(diagnostic => diagnostic.Code == code)
            .Message.ShouldContain($"did you mean '{replacement}'?");
}
