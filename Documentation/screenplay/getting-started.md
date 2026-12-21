---
title: Write your first Cratis Screenplay model
description: This Cratis Screenplay tutorial models borrowing a library book in a .play file and uses editor diagnostics to find and fix a missing policy.
---

Write a Cratis Screenplay model for borrowing a library book, from the command that requests it to the event and the screen showing books on loan. You will use editor completions and diagnostics as you connect the declarations, including finding and fixing a missing authorization policy.

This tutorial ends with a readable, language-neutral `.play` model. It does not run or deploy an application, and you do not need to choose a C#, Java, or other rendering target to follow it. The editor setup below uses Node.js and Yarn; the separate [command-line tool](tool.md) offers local .NET and container installation paths.

## Choose how to start

Start reading with the [Library sample](https://github.com/Cratis/Screenplay/blob/main/Samples/Library/README.md), a small lending library in one `.play` file. Open it in either of two ways.

**In VS Code.** Run `code --install-extension cratis.screenplay`, open a folder that contains a `.play` file, open the file, and choose **Show Board** to see the event model board. [See your event model](see-your-event-model.md) walks through the board, and the [VS Code guide](vscode.md) covers the extension.

**On the command line.** Install the `screenplay` tool as described in [Compiler and CLI](tool.md#install-the-cli), then check the sample from a clone of this repository:

```bash
screenplay --warnaserror Samples/Library
```

A passing check ends with this line and exits with code `0`:

```text
1 file(s) compiled - 0 error(s), 0 warning(s)
```

Before that line the tool may print `info` notes, such as `PLAY0818` and `PLAY0516` for `library.play`; they do not fail the check. A model defect exits `1`, and `--warnaserror` makes a warning count as one. Exit code `2` means the check could not run, for example because the path is wrong.

The tutorial below builds a model of its own and uses the standalone editor, which needs the setup in the next section.

## Before you start

To run the standalone editor you need [Node.js](https://nodejs.org) 20 or newer and Yarn available in your terminal. Clone the repository, then work from its root for the commands below:

```bash
git clone https://github.com/Cratis/Screenplay.git
cd Screenplay
```

## Run the editor

Install the workspace and start the standalone editor:

```bash
yarn install
yarn build
yarn dev
```

Open [http://localhost:9200](http://localhost:9200) after `yarn dev` starts the editor. It loads an invoicing sample. You can inspect its highlighting, including embedded C#, TypeScript, and React blocks, before replacing it with your own model.

> [!TIP]
> To work in VS Code instead, open this repository and press **F5**. The Extension Development Host opens with `.play` highlighting, completions, hover documentation, and diagnostics. Use the `application.play` file created below.

## Model a slice

With the [CLI installed](tool.md#install-the-cli), start a new model:

```bash
screenplay init my-library
```

`screenplay init` needs tool version 7.37.0 or later. Run `screenplay --version` to check.

Open `my-library/application.play` in VS Code, or paste its contents over the standalone editor's sample. The generated preamble makes two execution choices: `command reads protected` selects [protected command reads](commands.md#what-reads-guarantees), and `reaction batches atomic` selects [atomic production batches](reactions.md#atomic-production-batches). They require executable semantic model (ESM) v25 or later; any target you later choose must admit that version.

Keep the two preamble lines and replace the starter comment with the `concept` and `module` declarations shown below. The `Library` module contains a `Lending` feature, with a slice for borrowing a book. A slice groups declarations for one behavior. Indentation defines the structure: each declaration owns what is indented beneath it.

```screenplay
reaction batches atomic
command reads protected

concept BookId : Uuid
concept MemberId : Uuid
concept LoanId : Uuid

module Library

  feature Lending

    slice StateChange BorrowBook
```

After `slice`, completions offer `StateChange`, `StateView`, `Automation`, and `Translate`. Choose `StateChange` here because borrowing a book accepts a command and records what happened. The `BookId`, `MemberId` and `LoanId` concepts give those identifiers distinct types based on `Uuid`.

## Add the command and the event

Replace the empty `BorrowBook` slice with the declarations below, keeping the module and feature above it. The command takes a book and member identifier; the event records the borrowing and when it happened. Each borrowing is a loan with its own identifier, which the system generates, and a small screen lets a member issue the command.

```screenplay
    slice StateChange BorrowBook
      command BorrowBook
        loanId     LoanId generated identifier
        bookId     BookId
        borrowedBy MemberId
        authorize  IsMember
        produces BookBorrowed
          for loanId
          bookId       = bookId
          borrowedBy   = borrowedBy
          borrowedAt   = $context.occurred

      event BookBorrowed
        bookId     BookId
        borrowedBy MemberId
        borrowedAt DateTime

      screen BorrowBook
        action BorrowBook for screen
```

Read the command from top to bottom: `authorize` names who may call it, and `produces` maps values into the event. `$context.occurred` supplies the occurrence time.

Three lines make the model complete enough to check with the command-line tool:

- `loanId LoanId generated identifier` declares an identifier that the system generates for each call. The caller does not supply it.
- `for loanId` makes that identifier the event's source: the loan that the `BookBorrowed` event belongs to. The event payload does not repeat it.
- The `BorrowBook` screen has one action that issues the command. Without it, the compiler warns that no screen or other part of the model can issue `BorrowBook`.

This command has no `validate` rule. A rule such as `bookId not empty` does not apply, because `not empty` checks text or collections and `BookId` is a `Uuid`. [Commands and events](commands.md) covers the validation rules that fit each type.

## Watch a mistake get caught

The editor underlines `IsMember` because the model refers to a policy that does not exist yet. Diagnostics also flag unknown slice or primitive types, undeclared event references, and tab indentation.

Add the policy above `module Library` to clear the undeclared-policy diagnostic:

```screenplay
policy IsMember
  require authenticated
```

Despite its name, this policy requires authentication, not a library-membership check. [Policies](policies.md) explains how to express authorization rules. Reuse `BookId` and `MemberId` elsewhere in the model when you need those value types; see [Concepts](concepts.md).

## Read it back on a screen

To describe what a reader sees after borrowing a book, add a `StateView` slice under `feature Lending`, alongside `BorrowBook`. It builds a read model, a queryable view of the recorded events, and connects it to a screen:

```screenplay
    slice StateView OnLoan
      readmodel OnLoanReadModel
        bookId     BookId key
        borrowedBy MemberId
        borrowedAt DateTime

      query BooksOnLoan => OnLoanReadModel[]

      projection OnLoan => OnLoanReadModel
        from BookBorrowed key bookId
          borrowedBy = borrowedBy
          borrowedAt = borrowedAt

      screen OnLoan
        data OnLoanReadModel[] via query BooksOnLoan
```

The `readmodel` declares the view's fields, with `bookId` identifying each instance. The `projection` describes how `BookBorrowed` events fill those fields. It uses the embedded [Projection Declaration Language](projections/index.md); the same-named `bookId` is mapped automatically. The query exposes the collection, and the screen binds to that query. Keep the `readmodel` declaration: without it, the projection has no declared target.

## What you've built

You can now follow the borrowing behavior through two connected slices: a command records an event, and a projection describes the view a screen reads. Authorization and validation sit beside the command. The model is readable by people and AI agents, but editor feedback alone does not establish executable binding or target support; running its specifications checks the first.

Next, [verify your model](verify-your-model.md): add specifications and run them with the `screenplay` tool, with no application or services. Use [Modules, features, and slices](slices.md) to decide where the next behavior belongs, then [Specifications](specifications.md) to describe its expected outcomes. The [language overview](overview.md) is the reference map. For the modeling trade-offs, read [Why Screenplay](./why-screenplay.mdx); use the [Glossary](./glossary.md) for unfamiliar terms.

To go further and see a supported model run as an application, follow the separate [Cratis Stage sandbox walkthrough](/stage/docker/), which supplies its own model and prerequisites. Stage is not a production host: state is held in memory and lost on container restart. Check admission diagnostics and bind published ports to `127.0.0.1`.
