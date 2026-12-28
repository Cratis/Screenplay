---
title: UI contract
description: Export every screen of a Screenplay model as a stack-neutral JSON contract of its data, actions, navigation and layout, so any UI stack can build from it.
---

Navigation outlets remain source syntax, not a new executable UI-contract field. Their optional `target Module.Feature screen Screen` destination is carried by `NavigationTargetSyntax.screen`; Scene conversion and Stage rendering need updates to honor it. This does not change the UI-contract version, initial `/` route or logo policy. See [navigation landing screens](navigation.md#choose-a-features-landing-screen).

## Build a UI on any stack from the model

[Screens](screens.md) are written with Scene vocabulary. A builder for React
without Scene, Vue, Angular or a native app needs to know what each screen
shows, which commands it issues, where it leads and how it is laid out, without
interpreting Scene. The UI contract says exactly that:

```bash
screenplay export path/to/screenplays --format ui --output screens.json
```

Over MCP, `read-workspace` with `view: "ui-contract"` pages the same bytes.

The contract needs only the sources. When the model also has an executable
model, every screen, query and command carries its semantic identity and its
HTTP route from the [API description](api-description.md), and `modelRevision`
names the executable model they come from. Without one, those members are
absent and the CLI says so on standard error.

## What a screen holds

```json
{
  "name": "BookCatalog",
  "slice": "Lending.Catalog.BookCatalog",
  "title": "Catalog",
  "data": [
    {
      "query": "AllBooks", "readModel": "CatalogEntry", "many": true,
      "fields": [{ "property": "title", "label": "Title" }],
      "route": "/api/lending/catalog/book-catalog/all-books", "live": true
    }
  ],
  "actions": [
    {
      "command": "BorrowBook", "label": "BorrowBook", "subject": "item",
      "inputs": [
        { "name": "bookId", "type": "BookId", "from": "item.bookId" },
        { "name": "memberId", "type": "MemberId" }
      ],
      "route": "/api/lending/catalog/borrow-book"
    }
  ],
  "navigation": [{ "screen": "BookDetails", "trigger": "row", "by": "bookId" }],
  "layout": { "fits": [], "regions": [{ "kind": "list", "shows": "CatalogEntry", "regions": [], "actions": [] }] }
}
```

| Member | Meaning |
| --- | --- |
| `titleFrom` | Optional binding for the heading and breadcrumb: `{ "data": "<query ID>", "property": "<path on returned item>" }`. It refers to an existing single-item entry in `data` by `queryId` (or its query name when no ID is available). `title` stays the fallback when data is pending, missing or empty and in static navigation. |
| `data` | One entry per query the screen shows: the read model, whether it is a list, the value it is narrowed `by`, any fixed query `filters`, the fields shown with their labels (empty when the screen shows them all) and whether it is `live` |
| `scene` | Optional renderer presentation, including `actions: [{ actionIndex, command, presentation }]` for plain item actions with authored hints. `presentation` is a string dictionary sorted by key (for example `{ "placement": "row-menu" }`); absent hints add no entry. `actionIndex` is the zero-based index into the neutral `actions` list, so repeated commands remain distinct. |
| `actions` | One entry per command the screen issues: what it applies to (`screen` or `item`), its inputs with their types and the screen value that fills each one (`from`), and, for an action that picks one of several commands, the condition in `when` |
| `navigation` | Where the screen leads and what leads there: a `link`, a table `row`, an `action`, a toolbar `button` or a behavior trigger such as `click`, with the value passed `by` and how the target `opens` |
| `layout` | Where the screen `fits` (`page`, `dialog`, `drawer`, `pane`, `panel`), the screen shape (`template`) it follows, and its regions: `template`, `slot`, `section`, `list`, `details`, `embed`, `component` and `toolbar`, with the actions placed in each |

A `list` region with a table search includes `search` with `query`, `argument`, `fields`, and an optional `label`. A list with no search omits the member. The fields are the read-model properties compared in the matching filter, in authored order without duplicates.

In Components, pass `fields` as `globalFilterFields` and `label` as `globalSearchAriaLabel` in server mode. The consuming renderer chooses the argument name in `toArguments`; Components does not infer it. Use `toArguments: ({ globalFilter }) => ({ [argument]: globalFilter.trim() === '' ? undefined : globalFilter.trim() })` so the query filters the full result before paging rather than filtering only the current page.

Nothing in these members needs Scene to interpret: a `component` region names
the component instance and nothing else.

## The Scene layer

`scene` is present only when a screen uses Scene vocabulary, and a builder for
another stack may ignore it. It lists the Scene templates with their blueprint
and slots, the components with their properties, bindings and presentation
values, the toolbars and the outlets a screen offers to lower levels. A
component property keeps its binding (`query AllBooks`) or its value; lists
and objects stay JSON.

## Extension components

A [component an extension provides](screens.md#extension-components) is a `scene` component with an `extension` member, and the screen lists the extensions it needs:

```json
{
  "extensions": [{ "system": "Payments", "reference": "cratis/stripe" }],
  "scene": {
    "components": [{
      "component": "Payments.PaymentForm",
      "name": "payment",
      "extension": {
        "system": "Payments",
        "reference": "cratis/stripe",
        "component": "PaymentForm",
        "kind": "react",
        "platforms": ["web"],
        "placeholder": "placeholders/payment-form.html",
        "placeholderHtml": "<p>Pay</p>",
        "handles": ["succeeded"]
      }
    }]
  }
}
```

`system` and `component` name the placement; a host resolves it through the system's extension, never through a package, so swapping a compatible provider changes nothing here. `kind`, `platforms` and `placeholder` come from the restored contract and are left out when it is not restored. `placeholderHtml` is the static placeholder a design tool draws in place of the component, present only when the restored package holds the file and it has no script or external reference. `handles` lists the signals the screen handles with `on`.

A screen's `extensions` lists each extension it needs, so a host can start the backend before the first call from the browser. The member is left out of a screen that places no extension component.

## Versions and round trips

`contract` names the version, `screenplay-ui/1`. The same model always gives
the same bytes, and reading them back with `UiContractJson.Read` and writing
again gives the same bytes. A reader refuses another version.

## Use it from .NET

```csharp
using Cratis.Screenplay.Ui;

var contract = UiContractBuilder.For(workspace);
foreach (var screen in contract.Screens)
{
    Console.WriteLine($"{screen.Slice}.{screen.Name}: {screen.Data.Count} data, {screen.Actions.Count} actions");
}

File.WriteAllBytes("screens.json", UiContractJson.Write(contract));
```

`UiContractBuilder.For(syntax, model, application)` reads a merged
`ApplicationSyntax` with an optional executable model, and
`UiContractBuilder.Select(contract, scope)` keeps the screens of one module,
feature or slice.

## Query status columns

A list region over a [toned query](queries.md#row-tone) carries `toneField`, the result field containing row emphasis. The status `UiField` has `kind: status` and a `tones` map from shown text to `success`, `warning` or `danger`. With no match and no fallback, there are no words or tint. Lists and fields unrelated to a tone omit the added members.

## Screens in the executable model

A screen with `title … from data` needs at least ESM v65. A model that already needs a later version, for example because it declares a role, keeps that version. Its optional `titleFrom` holds the same property path, and `data` is the semantic query identity already present in that screen's data. Use the loaded, authorized item for both the heading and breadcrumb; do not fetch it again or use the value in the static screen catalog. Screens without this binding retain their existing versions and serialized shape.

A [free screen](screens.md#free-screens-declare-a-screen-first-let-a-slice-adopt-it) reaches the contract once per slice that
adopts it: the contract screen names the adopting slice and carries the data that slice's provisions resolve, with the read model
paths mapped back to the screen's fields. A free screen no slice adopts is design-only and is not part of the contract. In the
executable model such a screen is held by the application, with the needs it leaves to its adopters, and each adopting slice holds
its `adoptions`; that requires at least ESM v56, and only when a free screen is admitted. Admission refuses a need no slice provides, with
a reason that names the screen and the shape.

The neutral members of every screen can also live in the executable model
itself, as ESM v42 or later. Admission is on request, so a default compilation keeps its
version, bytes and revision:

```bash
screenplay export path/to/screenplays --screens --output model.esm.json
```

Over MCP, `read-workspace` with `view: "executable-model"` and `screens: true`
pages the same bytes. From .NET:

```csharp
using Cratis.Screenplay.Ui;

var admitted = ExecutableScreens.Admit(workspace);
if (!admitted.Success)
{
    foreach (var refusal in admitted.Refusals) Console.Error.WriteLine(refusal);
    return;
}

var model = admitted.Compilation!.Model;
var contract = UiContractBuilder.For(model);
```

Each slice then holds its `screens`: the data a screen shows keyed to query
identities, its actions keyed to command identities with every input as a
command property identity, and its navigation keyed to screen identities, with
the layout regions as written. `UiContractBuilder.For(model)` reads the
`screenplay-ui/1` contract from that model alone, without the sources and
without the Scene layer; its neutral members equal the ones read from the
sources.

A source that fixes query arguments has a `data[].filters` array, in ordinal argument-name order. Each entry contains `argument` and a non-null scalar `value`, for example `{"argument":"archived","value":false}`. The caller passes those fixed values along with the existing `by` key and other supplied arguments; it does not override them with search input. Absent `filters` means no fixed arguments. The executable model stores the same values by semantic query-filter identity in query declaration order. It needs at least ESM v66, and a model already at a later version keeps it.

A reference the executable model does not hold refuses admission with a reason
that names the screen and the reference; nothing is dropped. A model without
an executable model has nothing to admit screens to. See the ESM
[interoperability](interoperability.md#claimed-unreleased-version) notes for the
exact members.

## Behavior the export leaves out

The contract describes command execution, `navigate to`, and `open dialog screen`
from inline behaviors on exported screens and their contents. It does not expand
named behavior attachments (`uses`).

| Owner | Inline behavior | `uses` |
| --- | --- | --- |
| Screen, slot, section, table, component, screen contribution | Described | Reported |
| Form, layout, module, feature | Reported | Reported |
| Screen template, dialog template, a template's own `content` | Reported | Reported |

The export reports an omitted binding only if it runs a command or names a
screen to navigate to or open. It reports the targets supplied at the `uses`
site and includes a form's one-line `on submit navigate to`. A free screen
that no slice adopts is not in the UI contract. Its `uses` attachments can still be
reported, but its inline behaviors are not.

A behavior that only refreshes a query, sets state, shows a notification, or
opens a dialog template is not described or reported. Read that wiring from
the source. The reports do not change the UI contract or executable model.
