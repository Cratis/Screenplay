// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Diagnostics.for_DiagnosticGuidance.given;

static class lending
{
    internal const string Id = "9c858901-8a57-4791-81fe-4c455b099bc9";
    internal const string Source = """
        concept LoanId : Uuid
        module Library
          feature Loans
            slice StateChange Lending
              command LendBook
                loanId LoanId identifier
                name String
                quantity Int
                paid Bool
                dueDate Date
                produces BookLent
                  for loanId
                  name = name
                  quantity = quantity
                  dueDate = dueDate
              event BookLent
                name String
                quantity Int
                dueDate Date
              specification ABookIsLent
                when LendBook
                  for "9c858901-8a57-4791-81fe-4c455b099bc9"
                  loanId = "9c858901-8a57-4791-81fe-4c455b099bc9"
                  name = "Ada Lovelace"
                  quantity = 3
                  paid = false
                  dueDate = "2026-12-01"
                then BookLent
                  name = "Ada Lovelace"
                  quantity = 3
                  dueDate = "2026-12-01"
            slice StateView Viewing
              readmodel LoanView
                loanId LoanId
                returned Bool
                quantity Int
              projection Loans => LoanView
                from BookLent
                  loanId = $eventSourceId
                  returned = false
                  quantity = quantity
              query ListLoans => LoanView[]
              query GetLoan => LoanView optional
                by loanId LoanId
              screen LoanScreen
                data LoanView[] via query ListLoans
              specification SeeingALoan
                when append BookLent
                  for "9c858901-8a57-4791-81fe-4c455b099bc9"
                  name = "Ada Lovelace"
                  quantity = 3
                  dueDate = "2026-12-01"
                then readmodel LoanView
                  loanId = "9c858901-8a57-4791-81fe-4c455b099bc9"
        """;

    internal static ScreenplayWorkspace Compile(string source) => ScreenplayWorkspace.Create(
        "Library",
        [WorkspaceDocument.Create("loans", PortablePlayPath.Parse("loans.play"), Encoding.UTF8.GetBytes(source))],
        SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Library")));
}
