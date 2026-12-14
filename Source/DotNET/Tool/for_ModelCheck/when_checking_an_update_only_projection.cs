// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Tool.for_ModelCheck;

public class when_checking_an_update_only_projection : given.a_model
{
    [Fact]
    void should_check_the_same_model_before_and_after_printing()
    {
        const string source = """
            module Billing
              feature Balances
                slice StateView Balance
                  event PaymentRecorded
                    invoiceId String
                    amount Decimal
                  readmodel InvoiceBalance
                    invoiceId String key
                    outstanding Decimal
                  projection InvoiceBalance
                    from PaymentRecorded key invoiceId update only
                      outstanding = amount
                  query BalanceByInvoice => InvoiceBalance optional
                    by invoiceId String
            """;
        var file = Path.Combine(Root, "balance.play");
        File.WriteAllText(file, source);
        ModelCheck.Run([file, "--warnaserror"], Output, Error).ShouldEqual(0);
        var compiler = new ScreenplayCompiler();
        var authored = compiler.Compile(source).Value!;
        var printed = new ScreenplayPrinter().Print(authored);
        File.WriteAllText(file, printed);
        ModelCheck.Run([file, "--warnaserror"], Output, Error).ShouldEqual(0);
        SyntaxJson.StructurallyEqual(authored, compiler.Compile(printed).Value!).ShouldBeTrue();
    }
}
