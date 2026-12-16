---
title: Cratis Screenplay samples
description: Find the hand-written Cratis Screenplay applications in the repository, from the one-file Library to a multi-context commerce model, and check them with the CLI.
---

# Samples

The `Samples` folder of the [Screenplay repository](https://github.com/Cratis/Screenplay/tree/main/Samples) holds hand-written applications, one per folder. Each has a README that says what it shows. Check any of them from a clone with the [CLI](tool.md):

```bash
screenplay --warnaserror Samples/Library
```

| Sample | Shows |
| --- | --- |
| [Library](https://github.com/Cratis/Screenplay/blob/main/Samples/Library/README.md) | The smallest useful application in one file. Start here if you have never read a `.play` document. |
| [Invoicing](https://github.com/Cratis/Screenplay/blob/main/Samples/Invoicing/README.md) | Every single-document, warning-free construct, with its `.strings` files. |
| [Commerce](https://github.com/Cratis/Screenplay/blob/main/Samples/Commerce/README.md) | Focused files composed with explicit [imports](imports.md). |
| [AcmeCommerce](https://github.com/Cratis/Screenplay/blob/main/Samples/AcmeCommerce/README.md) | Five bounded contexts in one application; see the [walkthrough](acme-commerce-walkthrough.md). |

The folder holds more, such as Approvals, Ticketing, Crm and Shipping. To write your first model instead of reading one, follow [Getting started](getting-started.md).
