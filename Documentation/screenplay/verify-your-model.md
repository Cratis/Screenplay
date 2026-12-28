---
title: Verify your Cratis Screenplay model with specifications
description: Run the specifications of a Cratis Screenplay .play model with the released screenplay tool, read a failure, fix it, and learn what the run does not cover.
---

Check that a Cratis Screenplay model does what its specifications say, without building or deploying anything. You compile a complete library model, run its two specifications, break one on purpose, read the failure, and fix it.

This page is optional. Screenplay is a model-first path; [Arc](/arc/) and [Chronicle](/chronicle/) work without it ([FAQ](faq.md#how-does-screenplay-relate-to-arc-and-chronicle)). It continues from [Write your first model](getting-started.md), so you can read that page first, but you do not need to: the model below is complete.

The commands and output on this page were verified with `screenplay` 7.41.0. Run `screenplay --version` to see which version you have. Newer versions may print different text.

## Before you start

You need the .NET 11 SDK and the `screenplay` tool. [Install the CLI](tool.md#install-the-cli), then check it:

```bash
screenplay --version
```

```text
7.41.0+c476c92b4afd17b5fd8877fbf91c3d19a7209027
```

The part after `+` is the source revision of that build, so yours may differ.

Create an empty folder and save the model below in it as `library.play`.

## Save the model

This is the getting-started model as one file, with three differences, each explained in [Write your first model](getting-started.md): the command has a generated `loanId`, the `BorrowBook` slice has a screen action that issues the command, and there is no `validate` rule. The two `specification` blocks are new.

```screenplay
reaction batches atomic
command reads protected

concept BookId : Uuid
concept MemberId : Uuid
concept LoanId : Uuid

policy IsMember
  require authenticated

module Library

  feature Lending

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

      specification MemberBorrowsABook
        given caller
          authenticated
        given clock "2026-03-01T09:00:00Z"
        when BorrowBook
          for "00112233-4455-7677-8899-aabbccddeeff"
          bookId     = "11111111-2222-7333-8444-555555555555"
          borrowedBy = "aaaaaaaa-bbbb-7ccc-8ddd-eeeeeeeeeeee"
        then BookBorrowed
          bookId     = "11111111-2222-7333-8444-555555555555"
          borrowedBy = "aaaaaaaa-bbbb-7ccc-8ddd-eeeeeeeeeeee"
          borrowedAt = "2026-03-01T09:00:00Z"

      specification AnonymousCallerIsDenied
        given caller
        when BorrowBook
          for "00112233-4455-7677-8899-aabbccddeeff"
          bookId     = "11111111-2222-7333-8444-555555555555"
          borrowedBy = "aaaaaaaa-bbbb-7ccc-8ddd-eeeeeeeeeeee"
        then denied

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

A specification is a worked example. `MemberBorrowsABook` says: when an authenticated caller issues `BorrowBook` at the given time, the model records `BookBorrowed` with the book, the member, and that time. `AnonymousCallerIsDenied` says: when a caller who is not authenticated issues the same command, the model refuses it. The `for` line gives the loan identifier the specification supplies for the generated `loanId`, so the result is the same on every run. `given clock` fixes the time that `$context.occurred` reads. [Specifications](specifications.md) describes the full syntax.

The preamble's two execution choices need executable semantic model (ESM) v25 or later, as [Write your first model](getting-started.md#model-a-slice) explains.

## Compile the model

Compile first. The compiler checks that the model is well formed; it does not run anything.

```bash
screenplay --warnaserror library.play
```

```text
1 file(s) compiled - 0 error(s), 0 warning(s)
```

The command exits with code `0`. `--warnaserror` makes a warning count as a failure, so `0` means no errors and no warnings.

## Run the specifications

```bash
screenplay specs library.play
```

```text
library.play(32,7): Information PLAY0269: Screen 'BorrowBook' is explicitly deferred from the backend ESM v1 profile.
library.play(69,7): Information PLAY0269: Screen 'OnLoan' is explicitly deferred from the backend ESM v1 profile.
passed: Library.Lending.BorrowBook.AnonymousCallerIsDenied
passed: Library.Lending.BorrowBook.MemberBorrowsABook
passed: 2 discovered, 2 selected, 2 executed; 2 passed, 0 failed, 0 unsupported
```

The command exits with code `0`: every selected specification passed. Each result line names a specification by its address: module, feature, slice, then the specification name. The last line is the summary. Check that `executed` equals `discovered` and `unsupported` is `0`.

The two `PLAY0269` lines are information, not failures. They say that the runner does not execute screens, so `BorrowBook` and `OnLoan` were not exercised. See [what did not run](#what-did-not-run).

## Break a specification on purpose

Open `library.play` and, in `MemberBorrowsABook`, change the expected time in the `then` block from `borrowedAt = "2026-03-01T09:00:00Z"` to `borrowedAt = "2026-03-02T09:00:00Z"`. Leave `given clock` as it is. The specification now claims that borrowing at 9:00 on 1 March records a time on 2 March. Run the specifications again:

```bash
screenplay specs library.play
```

```text
library.play(32,7): Information PLAY0269: Screen 'BorrowBook' is explicitly deferred from the backend ESM v1 profile.
library.play(69,7): Information PLAY0269: Screen 'OnLoan' is explicitly deferred from the backend ESM v1 profile.
passed: Library.Lending.BorrowBook.AnonymousCallerIsDenied
failed: Library.Lending.BorrowBook.MemberBorrowsABook
  Fact 1 (BookBorrowed): borrowedAt: expected "2026-03-02T09:00:00.0000000Z", actual "2026-03-01T09:00:00.0000000Z".
failed: 2 discovered, 2 selected, 2 executed; 1 passed, 1 failed, 0 unsupported
```

The command exits with code `1`: at least one specification failed.

Read the failure from the top. `failed:` names the specification. The indented line names the event (`Fact 1 (BookBorrowed)`), the property (`borrowedAt`), what your `then` block expected, and what the model produced. The model recorded the clock time, so the specification was wrong, not the model. The other specification still passed: one failure does not hide the rest.

## Fix it and run again

Change the expected time back to `borrowedAt = "2026-03-01T09:00:00Z"` and run `screenplay specs library.play` again. The output matches the passing run above and the exit code is `0`.

When a result is wrong, decide which side is wrong before editing. If the specification states the intended behavior, change the model. If the model is right, as here, change the specification.

## Exit codes

| Exit code | Meaning |
|---|---|
| `0` | Every selected specification passed |
| `1` | At least one selected specification failed |
| `2` | The command could not run, for example because the path is wrong |
| `3` | The model did not bind, or nothing failed but some specification could not run (`unsupported`) |

Exit code `3` is never a pass. A model that does not bind prints `unbound` and the diagnostics that stopped it, and runs no specification. A specification that needs something the reference evaluator cannot do is reported `unsupported` with the missing capability. For example, a command whose event identity is not generated or supplied has no identity to run with. [Run the model's specifications](tool.md#run-the-models-specifications) gives the full report, the JSON format, and `--filter`.

## What did not run

The run proves that, for the examples you wrote, the model produces the facts and refusals you expect. It does not prove more:

- **No application.** Nothing was rendered or deployed, no Arc or Chronicle was started, and no event was stored. The specifications ran in the reference evaluator, which executes the model in memory. It never calls an external service or runs attached code.
- **No screens.** The `PLAY0269` lines show that the screens were not run.
- **Only your examples.** A passing specification covers its own inputs. A model with no specifications reports zero discovered, and that is not evidence that it behaves correctly.
- **No guarantee for other tools.** A renderer or runtime must support the same model behavior. Check what each one supports before you rely on it. Cratis Studio, Stage, Scene, and Prologue are experimental.

Four parts work in sequence. The compiler reads `.play` files and reports problems. The reference evaluator runs specifications in memory. A renderer maps a model to application code for a target. A runtime, such as Arc and Chronicle, runs that application. This page used only the first two.

## Where to go next

- Look at the same model on the board in [See your event model](see-your-event-model.md).
- Try a supported model through its API in the [Cratis Stage sandbox walkthrough](/stage/docker/). It supplies its own model and is not a production host.
- Write more examples with [Specifications](specifications.md), including refusals with `then denied` and `then error`.
