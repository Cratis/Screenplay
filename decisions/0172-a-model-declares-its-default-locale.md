---
id: 0172
title: A model declares its default locale
status: proposed
stage: none
decided: 2026-12-05
decider: Pending - records the recommended outcome for Cratis/Screenplay#1408; a maintainer accepts or amends it
class: contract
reversibility: costly
release-intent: minor
applies-to:
  - Source/DotNET/Screenplay/Parsing/**
  - Source/DotNET/Screenplay/Syntax/**
  - Source/DotNET/Screenplay/Printing/**
  - Source/DotNET/Screenplay/Files/**
  - Source/DotNET/Screenplay/Strings/**
  - Source/Screenplay/Compiler/**
  - Source/Screenplay/Monaco/screenplay-language/**
  - Source/Screenplay/VSCodeExtension/syntaxes/**
  - Documentation/screenplay/internationalization.md
  - Documentation/screenplay/grammar.md
  - Documentation/screenplay/diagnostics.md
---

## Context

A model's languages are its `.strings` files and nothing else: `invoicing.en.strings` and `invoicing.nb.strings` beside
`invoicing.play`. The `.play` grammar has no locale declaration. The default locale, the one an application uses when a
user has not chosen a language, is passed by whoever renders the model. Stage takes it as an argument
(`CreateProfile(app, options, scene, stringsFiles, defaultLocale)`) and requires it to be among the files; its live
preview takes the first file in order. Studio, an MCP tool and Stage can therefore each give the same model a different
default, and nothing in the model says which is right.

English is also required as the source catalog. That is coherent, because Arc falls back to it, but surprising for an
application whose users meet Norwegian first.

Platform policy, already decided by the owner and binding here: Cratis platform tools default to English and other
languages are opt-in; an application may be another-language-first; English remains the source language Arc falls back
to.

## Decision

1. **The model owns its default locale.** An application root may declare `default locale <tag>` once, alongside
   `time zone`, `command reads protected` and `reaction batches atomic`. Use unquoted, well-formed BCP 47 language tags;
   grandfathered tags are not accepted. The declaration has no indented body.
2. **The declaration is optional.** A model without it parses, prints, serializes and renders exactly as before. Its
   syntax JSON writes no `defaultLocale` member, so no published syntax bytes change. No language, semantic or ESM
   version is allocated: the default locale is rendering policy, and the executable semantic model does not carry it.
3. **The declaration is authoritative.** A host default applies only when the model is silent. A host default that
   differs from the declaration is refused with a diagnostic, never silently replaced in either direction. Tags compare
   without regard to letter case.
4. **The declared locale must be one the model carries.** A declaration naming a locale with no `.strings` file is a
   diagnostic at the declaration. Use the spelling of an exact catalog match if one exists. Otherwise select the first
   case-insensitive match in ordinal order, independent of file discovery order.
5. **English stays the source catalog** whatever the default is. The declaration changes which language a user meets
   first, not which file must be complete. The rendered fallback chain is the requested tag, its parents, the default
   locale, its parents, then the built-in `en`.
6. **Three diagnostics**, all errors, all located at the declaration:
   - `PLAY1173` — repeated or malformed at the application root, including repeats across files in a folder merge.
     Both compilers use this code for a quoted, missing or invalid tag or an indented body.
   - `PLAY1174` — no `.strings` file carries the declared locale.
   - `PLAY1175` — a host default differs from the declaration.
7. **Where each check runs.** The compilers check the shape and uniqueness at the application root (`PLAY1173`).
   A line inside a module or feature body is refused by the normal body diagnostic (`PLAY0022` or `PLAY0024`),
   without changing valid nested uses of `default`. The top level of a file imported into either body uses its
   usual placement diagnostic (`PLAY0460`). The compilers never read
   `.strings` files, so `PLAY1174` and `PLAY1175` are reported by a new host-facing API,
   `Cratis.Screenplay.Strings.ModelDefaultLocale.Resolve(application, files or locales, hostDefault)`, which answers
   the default locale or the refusing diagnostics. Screenplay has no existing API that accepts a caller's default
   locale; this is the one place the rule is enforced in this repository, and hosts call it rather than restating it.

This departs from the recommended outcome in one respect: the "locale is not present" check is not a compile
diagnostic. Making it one would have the compiler read companion files, which no compile path does today and which a
compilation of text alone (the editor, MCP proposals) cannot do. The rule and its code are the same; only the caller
differs.

## Touches

- `Source/DotNET/Screenplay/Syntax/DefaultLocaleSyntax.cs`, `ApplicationSyntax.DefaultLocale`, the syntax walker,
  `SyntaxKinds` and `SyntaxJsonDefaults` (omitted when absent).
- `Source/DotNET/Screenplay/Parsing/DefaultLocaleParser.cs` and the root rule table; `PlayFolderMerge` (once across
  files) and `AuthoringSnapshot`.
- `Source/DotNET/Screenplay/Printing/ScreenplayPrinter` (prints after `time zone`).
- `Source/DotNET/Screenplay/Strings/ModelDefaultLocale.cs` and `DefaultLocaleResolution.cs`.
- `Source/DotNET/Screenplay/Diagnostics/DiagnosticCodes.cs`: `PLAY1173`, `PLAY1174`, `PLAY1175`.
- `Source/Screenplay/Compiler`: parser, syntax types, walker, syntax JSON, folder merge, diagnostic codes and the
  generated transport schema and contract goldens.
- `Source/Screenplay/Monaco/screenplay-language` and `Source/Screenplay/VSCodeExtension/syntaxes`: highlighting,
  completion and keyword documentation.
- `Documentation/screenplay/internationalization.md`, `grammar.md` and `diagnostics.md`.

## Options considered

- **Optional model declaration, authoritative, with a refusal on conflict.** Chosen. One answer per model for every
  host, the answer is reviewed with the model, and existing models and callers are untouched.
- **Keep the caller-supplied default only.** Rejected: it is the defect reported. Each host keeps choosing, and a
  nb-first application depends on every caller remembering an argument.
- **Model declaration as a fallback the caller may override.** Rejected: it documents a preference without ending the
  disagreement, since a host that passes a value still wins silently.
- **Required declaration.** Rejected: it breaks every existing model for a setting most single-language models do not
  need.
- **Infer the default from the files** (the only non-English file, or the first in order). Rejected: it is a guess
  that changes when a translation is added, which is how the live preview's "first file" behaves today.
- **Make the declared default the source language and drop the English requirement.** Rejected: it contradicts the
  platform policy and leaves Arc's and the platform packs' fallback without a catalog.
- **A quoted tag, as `time zone "<id>"` is written.** Rejected: a sample data pack already writes `locale nb-NO`
  unquoted, and a tag has no characters that need quoting.

## Consequences

- A host that renders or previews a model should resolve the default through `ModelDefaultLocale.Resolve` and stop
  passing its own value for a model that declares one. Until Stage does, a declaration is recorded but has no effect
  on a rendered application; that work is a separate Stage issue.
- A model that declares a default and is then rendered by a host passing a different one stops rendering with
  `PLAY1175` once that host adopts the API. That is the intended outcome: the disagreement becomes visible.
- `default` gains a second root meaning beside its outlet and design-system uses. It is matched only as the two words
  `default locale` at the start of a root line, so no existing line changes meaning.
- The contract golden gains one construct and three diagnostics. This is additive: release intent is minor.

## Default if unanswered

Without acceptance the declaration is not released, the default stays caller-supplied, and the documentation states
only the fallback chain and that the host owns the default.

## Timeline and scope

Delivered in Cratis/Screenplay#1408: grammar, both compilers, printer, editor support, the resolution API,
specifications and documentation. Out of scope: Stage reading the declaration, any change to the English source
requirement, missing-key policy, and carrying the default locale in the executable semantic model.

## Verification

**Done when:** a declaration parses in both compilers and round-trips through the printer and the syntax JSON; a
malformed or repeated root declaration is `PLAY1173` at its position; a declaration inside a module or feature body
receives its normal body diagnostic; a model without a declaration produces the same syntax JSON and printed text
as before; `ModelDefaultLocale.Resolve` answers the declaration, falls back to the host default for a
silent model, and refuses a locale without a `.strings` file (`PLAY1174`) and a conflicting host default (`PLAY1175`);
the documentation states the fallback chain and who owns the default.

**Verify by:** the focused parser, folder-merge and `ModelDefaultLocale` specifications; the documentation, grammar,
diagnostic-catalogue, contract and transport-schema specifications; the TypeScript compiler, Monaco and VS Code
grammar suites.
