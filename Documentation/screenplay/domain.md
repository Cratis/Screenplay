---
title: "Screenplay domain declarations"
description: "Use the optional domain declaration to place a Screenplay .play file in a business domain by qualified name, first in the file, once per file."
---

# Domain

Use `domain` to group related `.play` files under a business domain. Its qualified name identifies the domain a file belongs to, typically the business area containing its bounded context. The [module](slices.md#module) names that bounded context within the model.

## Syntax

```screenplay
domain <Qualified.Name>
```

## Rules

Put `domain` first in the file, before imports or any other declaration. It is optional: a file without a `domain` line belongs to no domain. Declare it at most once per file; a second `domain` line is a compile error.

## Example

```screenplay
domain Sales

import Customers.CustomerRegistered

module Invoicing
  ...
```

Here, `domain Sales` groups the file under Sales, while `module Invoicing` names its bounded context. The unquoted `import Customers.CustomerRegistered` refers to a contract from another bounded context. To bring in other `.play` files of the same application, quote a path or glob instead; [Imports](imports.md) explains the two forms.

The application root can declare `command reads protected` or explicitly opt out with `command reads legacy`, but not both. Imported files share the root's choice. See [Command reads](commands.md#what-the-command-reads) for admission and the legacy source preview.

## A complete file

This file declares a domain, the application preamble, shared concepts and a policy, then one module with a feature and a slice. It compiles with `screenplay application.play`.

```screenplay
domain Acme.Lending

reaction batches atomic
command reads protected

concept BookId : Uuid
concept MemberId : Uuid

policy IsMember
  require authenticated

module Library

  feature Lending

    slice StateChange BorrowBook
      command BorrowBook
        bookId     BookId
        borrowedBy MemberId
        authorize  IsMember
        validate
          bookId not empty  message "A book is required"
        produces BookBorrowed
          bookId       = bookId
          borrowedBy   = borrowedBy
          borrowedAt   = $context.occurred

      event BookBorrowed
        bookId     BookId
        borrowedBy MemberId
        borrowedAt DateTime
```

The compiler reports one warning for this file, `PLAY0533`: the `BorrowBook` command has no screen, hook or form that issues it. Add one, or ignore the warning while you work on the model; `--warnaserror` turns it into a failure. The `domain` line itself adds no diagnostics.

## Domain, module and bounded context

A domain and a module sit at different levels:

| Construct | Level | How many |
| --- | --- | --- |
| `domain` | The whole application | At most one |
| `module` | One bounded context | As many as the application has |
| `feature`, `slice` | Work inside a module | As many as the module has |

The Acme Commerce sample shows the split. Its `application.play` has the only `domain` line (`domain AcmeCommerce`), and the context folders beneath it carry none. Each context, such as Catalog or Warehouse, is a module, and the contexts share the one domain. See the [Acme Commerce walkthrough](acme-commerce-walkthrough.md).

## When the model spans several files

A folder of `.play` files compiles to one application, so the application has one domain, whichever file declares it. Put the line in `application.play` at the folder root, as the [folder layout](folders.md#what-lands-where) does. If a second file declares a domain, the compiler reports `PLAY0172`:

```text
other.play(1,1): error PLAY0172: The folder already declares a domain in 'application.play' - a folder compiles to one application, which can have at most one
```

To split a model across files without repeating the domain, use [quoted file imports](imports.md) from the root document.

## What can go wrong

| Diagnostic | Cause |
| --- | --- |
| `PLAY0002` | The line is not `domain <Qualified.Name>`. Each dot-separated segment must start with a letter or underscore and contain only letters, digits and underscores, so `Acme-Lending` is rejected. |
| `PLAY0003` | A document declares `domain` twice. |
| `PLAY0004` | `domain` follows another construct, such as a `concept` or an `import`. The `numbers exact` preamble goes before `domain`. |
| `PLAY0172` | Two files of one folder each declare a domain. |

## What the domain does not do

A domain declaration is authoring metadata. When the model is bound to the executable semantic model, the compiler reports it as an information note (`PLAY0270`) and does not carry it into ESM v1 behavior. It does not change how slices run, and it is not a module or a namespace for the declarations in the file. Use it to name the business area for readers and tools.
