---
title: "Cratis Screenplay localized strings"
description: "Reference localized text by key in Cratis Screenplay and supply companion .strings files; the consuming application selects the locale and resolves messages."
---

# Internationalization

Cratis Screenplay separates user-facing text from behavior through `$strings.<key>` references in a `.play` file and companion `.strings` files for each locale. Use the same key for a label or validation message across translations so changing its wording does not require changing the modeled behavior.

The compiler preserves the reference. The consuming application chooses a locale, loads the matching strings and substitutes any placeholders; a `.strings` file alone does not activate localization. The model can name the [default locale](#default-locale) that choice starts from.

## Strings files

Place one file per locale beside the model. By convention, `MySystem.play` pairs with `MySystem.<locale>.strings`, as in this invoicing application:

```text
invoicing.play
invoicing.en.strings
invoicing.nb.strings
```

Each non-comment line assigns a double-quoted value to a dotted key. Give the same key a translated value in each locale's file:

```text
// English strings
invoices.title      = "Invoices"
invoices.registered = "Invoice {number} registered"
```

Blank lines and full-line `//` comments are allowed; a comment after an assignment is not. When `StringsFile.Write` formats a catalog containing comments, it keeps the comments and the blank lines that separate groups. Keys start with a letter or underscore; dots separate subsequent key segments. Values cannot contain an embedded double quote. `{number}` in the example remains part of the stored text until the consumer substitutes an invoice number.

## Default locale

The default locale is the language an application uses when a user has not chosen one. The model owns it. Declare it once at the application root with an unquoted BCP 47 tag:

```screenplay
default locale nb
```

Use unquoted, well-formed BCP 47 language tags such as `en-GB`, `zh-Hant-TW`, `en-US-u-ca-gregory`, or `x-internal`. Grandfathered tags such as `i-klingon` are not accepted. The compiler reports `PLAY1173` for a missing, quoted, or invalid tag, an indented body, or a repeated root declaration, even across files. A declaration in a module or feature body receives the normal body diagnostic (`PLAY0022` or `PLAY0024`).

One of the model's `.strings` files must carry the declared locale. `default locale nb` beside `invoicing.en.strings` alone is `PLAY1174`; add `invoicing.nb.strings`. The default uses the spelling in the file name. An exact match wins; otherwise, among matches that differ only by case, the first spelling in ordinal order wins.

| The model | The host supplies | The default locale |
| --- | --- | --- |
| declares `default locale nb` | nothing, or `nb` | `nb` |
| declares `default locale nb` | `en` | none: `PLAY1175` refuses the conflict |
| declares nothing | `en` | `en`, as before the declaration existed |
| declares nothing | nothing | none: the host decides whether it can continue |

A host is anything that turns the model into a running or previewed application, such as Stage, Studio or an MCP tool. Because the declaration decides, every host arrives at the same default for the same model. A host may still accept a default of its own for models that declare none, but it never overrides a declaration: a host value that disagrees is refused, not silently replaced. A model without the declaration compiles and renders exactly as it did.

English remains the source language whatever the default is. An application whose default is `nb` still supplies the `en` file: it is the catalog Arc falls back to and the one platform tools read. The declaration changes which language a user meets first, not which file is complete.

The compiler checks the shape of the declaration. It compiles source text and does not read `.strings` files, so the checks that need them are made by `ModelDefaultLocale.Resolve` in the `Cratis.Screenplay.Strings` namespace. A .NET host passes the compiled application, the discovered `.strings` files and its own default, if it has one:

```csharp
var resolved = ModelDefaultLocale.Resolve(application, new StringsFiles().FindIn(modelRoot), hostDefault);
if (!resolved.Success)
{
    return resolved.Diagnostics;
}

var defaultLocale = resolved.Locale;
```

`Locale` is `null` when neither the model nor the host names a default.

## Placeholders and literal braces

A value follows the apostrophe quoting of ICU MessageFormat 1, so a consumer that formats with ICU can use it unchanged.

| Write | Meaning |
| --- | --- |
| `{number}` | A placeholder named `number`. Names use letters, digits and underscores. A name of digits only is a number from `0` to `32767` without leading zeros: `{0}` is valid, `{00}`, `{01}` and `{32768}` are not. Spaces, tabs and line breaks around the name are ignored; a no-break space or a direction mark is not, and nothing may appear inside the name. |
| `'{'` and `'}'` | A literal brace. An apostrophe directly before a brace starts literal text that runs to the next single apostrophe, so `'{number}'` is the text `{number}`. |
| `'#'` in a plural or ordinal branch | A literal `#` instead of the branch's number. |
| `''` | A literal apostrophe, inside or outside quoted text. |
| `'` directly before `<` or `>` | Not allowed, because formatters disagree on whether it starts quoted text. Write `''<` for an apostrophe followed by `<`. The apostrophe that closes quoted text may come before `<`, as in `'{'<`. |
| `'` anywhere else | A literal apostrophe, as in `Don't`. |

```text
invoices.registered = "Invoice {number} registered"
invoices.hint       = "Write '{'number'}' where the customer''s invoice number goes"
```

The first value has one placeholder. The second has none: it reads `Write {number} where the customer's invoice number goes`.

Use `{name, plural, ...}` for cardinal numbers, `{name, selectordinal, ...}` for ordinal numbers, and `{name, select, ...}` to match a value by name. Each choice requires an `other` branch as a fallback. Branch messages go in braces and can contain placeholders or more choices.

```text
invoices = "{count, plural, one {# invoice} other {# invoices}}"
```

Plural and ordinal selectors can be `zero`, `one`, `two`, `few`, `many`, `other`, or an exact integer such as `=0`. Use only the categories you need; Screenplay does not require a complete set for the locale. In a plural or ordinal branch, `#` inserts the number and `'#'` writes a literal `#`. In other text, `#` is already literal. Select selectors use letters, digits, and underscores. Other argument types, such as `{count, number}`, are not supported.

Give a key the same argument names in every locale, including the names of choice arguments and arguments nested in branches.

`StringsValue.Parse`, or `Parts()` on a `StringsEntry`, returns ordered parts with the quoting removed: `StringsText`, `StringsPlaceholder`, `StringsChoice` (with parsed branches), and `StringsPluralNumber`. `StringsValue.GetPlaceholderNames` collects the names from those parts for locale comparison. Parsing throws `InvalidStringsValue` with a zero-based position for errors such as unbalanced braces, a missing `other` branch, or an apostrophe directly before `<` or `>`. An open quote runs to the end of the value; quote a literal brace or `#` inside a branch without consuming the branch's closing brace. `StringsFile.Parse` does not apply these rules; it keeps each value verbatim.

## Reading strings files

`StringsFile.Parse` reads assignments, full-line comments and blank lines in source order. Use `Lines` to read them in that order (`StringsEntry`, `StringsComment`, and `StringsBlankLine`), or `Entries` to read just the assignments. Use `StringsFile.FromLines` to build a catalog with notes in specific positions.

`Write` aligns assignments on the longest key, retains the order of comments, and keeps one blank line between groups in a catalog with comments. The result is stable: parsing and writing it again gives the same text. Catalogs without comments still write only aligned assignments.

## Validating catalogs across locales

Use `StringsCatalogValidator.Validate` in .NET to check companion catalogs before publishing translations. It takes path and content pairs, so it also works on unsaved editor content. For catalogs on disk, `StringsFiles` discovers `**/*.strings` under a root:

```csharp
using Cratis.Screenplay.Strings;

var reader = new StringsFiles();
var files = reader.FindIn(modelRoot);
var diagnostics = StringsCatalogValidator.Validate(
    files.Select(file => new StringsCatalog(file.RelativePath, reader.ReadContent(file))));
```

A family contains the localized catalogs in the same relative directory with the same base name before `.<locale>.strings`. For example, `mail/invoicing.en.strings` and `mail/invoicing.nb.strings` are compared with each other, but not with `screens/invoicing.en.strings`. A catalog without a locale segment is checked on its own.

A key missing from any locale in its family is a warning (`PLAY1187`). For each key, placeholder names are compared with the `en` catalog when it has a valid value for that key, or with the first locale in ordinal order that has a valid value. A difference is an error (`PLAY1188`), as are invalid message syntax (`PLAY1189`) and malformed assignment lines (`PLAY1190`). Diagnostics include the catalog path and source location plus [structured arguments](diagnostics.md#strings-catalogs).

This validation is a .NET host API, not part of `.play` compilation. The TypeScript compiler, editors, MCP server, and CLI do not run these catalog checks.

## Referencing strings with `$strings`

Use `$strings.<dotted.key>` where a value expression is accepted, including `produces` mappings and [authentication settings](authentication.md). This records a key reference rather than copying one locale's text into the model. Runtime resolution requires support in the consumer.

The following user-facing text operands also accept an unquoted `$strings.<key>` instead of a string literal:

- the `message` operand of validation rules and command `require` guards,
- the `label` operand of screen actions, table columns and summary fields,
- the `title` operand of screens and sections,
- the `label` operand of a [contribution](contributions.md)'s `contribute to` block,
- the `label` operand of a [form](forms.md) field.

```screenplay
command CancelInvoice
  reason String

  validate
    reason not empty  message $strings.invoices.validation.reasonRequired

screen InvoiceList
  title $strings.invoices.title
  action RegisterInvoice
    label $strings.invoices.actions.newInvoice
```

The example records three keys: one validation message, one screen title and one action label. Supply all three in each locale's `.strings` file; the two assignments shown earlier illustrate the format, not a complete string table for this screen.

## Executable semantic model and rejections

The executable semantic model (ESM) retains message references on command and concept validation rules, command `require` guards, and append-time constraints. Malformed keys block semantic binding with `PLAY0357`; this checks the key's syntax, not whether a translation exists.

When a localized rule rejects an operation, the reference evaluator returns the original key in `SemanticRejected.Details` with `MessageIsStringKey = true`. The application implementing the model must resolve that key through its active locale's paired `.strings` file before displaying the message. Otherwise the user would see the key itself. Literal messages and generated default messages have `MessageIsStringKey = false`.

The reference evaluator does not load string tables, choose a locale or substitute placeholders. Those responsibilities remain with the consumer. The [default locale](#default-locale) is the one part of the policy the model states; the fallback order and the handling of a missing key belong to the consumer, and a [rendered application](#rendered-applications) documents its own.

## Rendered applications

Turning a model's strings into application files belongs to [Stage](https://github.com/Cratis/Stage), not to the compiler. The target for a rendered Cratis application is the [Arc localization catalogs](https://github.com/Cratis/Arc/blob/main/Documentation/frontend/core/localization.md): flat message IDs with ICU MessageFormat 1 values. Because `.strings` values already use that quoting, they carry over without rewriting.

### Fallback chain

A rendered application looks a message up in this order and shows the first text it finds:

1. the requested language tag, such as `nb-NO`,
2. its parents, from most to least specific: `nb`,
3. the default locale: the model's `default locale`, or the default the host supplied when the model declares none,
4. the parents of the default locale,
5. the built-in `en`.

A tag that appears twice is tried once. With `default locale nb`, a user who asks for `sv-SE` reads `sv-SE`, then `sv`, then `nb`, then `en`. The final step is why the English file stays required: it is the one catalog every chain ends in.

For specifications, write `then error "$strings.invoices.validation.reasonRequired"` to assert a localized rejection key. The `then error` grammar accepts quoted messages only; it does not accept an unquoted `$strings` token. See [Specifications](specifications.md#rejections).

## How references are stored and printed

For `message`, `label` and `title`, the syntax tree stores `$strings.<key>` in the same string property used for literal text. Consumers distinguish a reference by its `$strings.` prefix. The [printer](printing.md) emits these references unquoted, preserving them through a compile → print → recompile round trip.

A [sample data](sample-data.md) pack's `locale` controls design-data generation, not this string lookup. Configure the consumer's UI locale separately when inspecting a translated screen.
