// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { CompletionEntry } from './completion-items';
import { completionEntry } from './completion-entry';
import { provideItems } from './provide-items';
import { exampleDeclarationItems } from './example-declaration-items';
import { documentationItem } from './documentation-item';
import { purposeReferenceItem } from './purpose-items';
import { availableItems, personaAudienceItems } from './availability-items';

const interactions = ['click', 'double click', 'select', 'submit', 'change', 'load', 'unload', 'enter', 'leave'];

const interactionItems: CompletionEntry[] = [
    completionEntry('on', 'Wires what happens on an interaction - a click, a submit, entering or leaving the screen.', 'on ${1|click,select,submit,change,load,unload,enter,leave|}\n    ${2:execute command}'),
    completionEntry('uses', 'Attaches a named behavior declared at the top level.', 'uses ${1:Behavior}'),
];

export const moduleScopeItems: CompletionEntry[] = [
    purposeReferenceItem,
    ...availableItems,
    documentationItem,
    ...provideItems,
    ...exampleDeclarationItems,
    completionEntry('description', 'A human-readable description.', 'description "${1:what this module is for}"'),
    completionEntry('authorize', 'Policies that must pass for everything in the module.', 'authorize ${1:PolicyName}'),
    completionEntry('depends on', 'Declares an allowed module or feature dependency. Opts this container into independent explicit-reference checks.', 'depends on ${1:Name}'),
    completionEntry('import "…"', 'Imports `.play` files into this module — their top level is the module\'s body.', 'import "${1:*/*.play}"'),
    completionEntry('feature', 'Groups related slices into a vertical feature.', 'feature ${1:Name}\n    '),
    completionEntry('screen', 'Declares a module-level UI screen.', 'screen ${1:Name}\n    data ${2:ReadModel} via query ${3:QueryName}'),
    completionEntry('screen template', 'Declares a reusable screen shape that fits a slot of the shell.', 'screen template ${1:Name}\n    fits slot ${2:content}\n\n    ${3:slot}'),
    completionEntry('dialog template', 'Declares a reusable dialog shape that opens over the shell.', 'dialog template ${1:Name}\n    ${2:body}\n    ${3:actions}'),
    completionEntry('form', 'Declares a form bound to a command.', 'form ${1:Name} for ${2:Command}\n    field ${3:property} label "${4:Label}"'),
    completionEntry('contribute', 'Adds an entry to an outlet a layout or template declares, such as navigation.', 'contribute to ${1:Navigation}\n    navigate to ${2:Screen}\n    label "${3:Label}"'),
    completionEntry('outlet extends', 'Changes an outlet the template declares, for the screens beneath: `extends` adds items after the inherited ones, `overrides` replaces them, `inherits` keeps them.', 'outlet ${1:sidebar} ${2|extends,overrides,inherits|}\n    item ${3:id} title "${4:Title}" target ${5:Module.Feature}'),
    ...interactionItems,
];

export const featureScopeItems: CompletionEntry[] = [
    purposeReferenceItem,
    ...availableItems,
    documentationItem,
    ...provideItems,
    ...exampleDeclarationItems,
    completionEntry('description', 'A human-readable description.', 'description "${1:what this feature is for}"'),
    completionEntry('authorize', 'Policies that must pass for everything in the feature.', 'authorize ${1:PolicyName}'),
    completionEntry('depends on', 'Declares an allowed module or feature dependency. Sibling feature names resolve before module names.', 'depends on ${1:Name}'),
    completionEntry('import "…"', 'Imports `.play` files into this feature — their top level is the feature\'s body.', 'import "${1:*.play}"'),
    completionEntry('feature', 'Declares a nested sub-feature.', 'feature ${1:Name}\n    '),
    completionEntry('scenario', 'Describes an ordered sequence across slices. Authoring preview; not executable yet.', 'scenario ${1:Name}\n    step ${2:Name}\n        when ${3:Command}'),
    completionEntry('slice StateChange', 'A command → events flow; something that changes the system.', 'slice StateChange ${1:Name}\n    '),
    completionEntry('slice StateView', 'A query + projection + screen; something that reads the system.', 'slice StateView ${1:Name}\n    '),
    completionEntry('slice Automation', 'A reaction or reducer; something that runs when something happens.', 'slice Automation ${1:Name}\n    '),
    completionEntry('slice Translate', 'A capture; converts external data into events.', 'slice Translate ${1:Name}\n    '),
    completionEntry('contribute', 'Adds an entry to an outlet a layout or template declares, such as navigation.', 'contribute to ${1:Navigation}\n    navigate to ${2:Screen}\n    label "${3:Label}"'),
    completionEntry('outlet extends', 'Changes an outlet the template declares, for the screens beneath: `extends` adds items after the inherited ones, `overrides` replaces them, `inherits` keeps them.', 'outlet ${1:sidebar} ${2|extends,overrides,inherits|}\n    item ${3:id} title "${4:Title}" target ${5:Module.Feature}'),
    ...interactionItems,
];

export const readModelItems: CompletionEntry[] = [
    documentationItem,
    completionEntry('sink', 'Stores it in a named sink.', 'sink ${1:Sink}'),
    completionEntry('passive', 'Opts into replay on demand for command decisions, not materialization. Default active, never inferred; queries and screens cannot observe this model.'),
    completionEntry('description', 'A human-readable description.', 'description "${1:what one instance holds}"'),
    completionEntry('file', 'Names the file this read model is realized by.', 'file ${1:Path}'),
    completionEntry('property', 'A property of the read model — a name and a type reference.', '${1:property} ${2:Type}'),
];

export const reducerItems: CompletionEntry[] = [
    completionEntry('from', 'Observe matching routed facts only, without filtering stream ids. ESM v10.', 'from ${1:Source.Stream}'),
    completionEntry('description', 'A human-readable description.', 'description "${1:what the reducer does}"'),
    completionEntry('on', 'A rule applied when the event occurs, in code or from a file.', 'on ${1:EventType}\n    ```csharp\n    ${2}\n    ```'),
];

export const formItems: CompletionEntry[] = [
    completionEntry('description', 'Report-only description of the form.', 'description "${1:input surface intent}"'),
    completionEntry('populate via query', 'Fills the form from a query before it is shown.', 'populate via query ${1:Query} by ${2:parameter}'),
    completionEntry('populate from item', 'Fills the form from the item the screen was opened for.'),
    completionEntry('field', 'A form field bound to a command property.', 'field ${1:property} label "${2:Label}"'),
    completionEntry('field (picker)', 'A form field that picks one of the rows a list query returns.', 'field ${1:property}\n    choose from query ${2:Query} show ${3:name}'),
    ...interactionItems,
];

export const contributeItems: CompletionEntry[] = [
    completionEntry('navigate to', 'The screen the entry opens.', 'navigate to ${1:Screen}'),
    completionEntry('label', 'The text of the entry.', 'label "${1:Label}"'),
    completionEntry('order', 'Where the entry sits among the others; lower comes first.', 'order ${1:10}'),
];

export const behaviorItems: CompletionEntry[] = [
    completionEntry('description', 'A human-readable description.', 'description "${1:what the behavior does}"'),
    completionEntry('parameter', 'A value the behavior is given where it is attached.', 'parameter ${1:name} ${2:Type}'),
    completionEntry('order', 'The order behaviors attached to the same element run in.', 'order ${1:10}'),
    completionEntry('on', 'Wires what happens on an interaction.', 'on ${1|click,select,submit,change,load,unload,enter,leave|}\n    ${2:execute command}'),
];

const step = (label: string, insertText: string, documentation: string): CompletionEntry => ({ label, insertText, documentation });

// What an interaction does, and what can follow an action's outcome.
export const actionStepItems: CompletionEntry[] = [
    step('execute', 'execute ${1:command}', 'Runs a command.'),
    step('navigate to', 'navigate to ${1:Screen}', 'Opens a screen.'),
    step('open', 'open ${1:Dialog}', 'Opens a dialog.'),
    step('close', 'close', 'Closes the dialog.'),
    step('refresh', 'refresh ${1:query}', 'Reloads a query.'),
    step('set', 'set ${1:name} ${2:value}', 'Sets a value.'),
    step('notify', 'notify ${1|info,warning,error|} "${2:message}"', 'Shows a notification.'),
    step('confirm', 'confirm ${1:message}\n    on success\n        ${2:execute command}', 'Asks before continuing.'),
    step('raise', 'raise ${1:Trigger}', 'Raises a trigger.'),
];

export const outcomeItems: CompletionEntry[] = [
    step('on success', 'on success\n    ${1:notify info "Done"}', 'What happens when it succeeds.'),
    step('on failure', 'on failure\n    ${1:notify error "Failed"}', 'What happens when it fails.'),
    ...actionStepItems,
];

export const personaItems: CompletionEntry[] = [
    ...personaAudienceItems,
    completionEntry('description', 'A human-readable description.', 'description "${1:who they are}"'),
    completionEntry('goal', 'A goal of this persona.', 'goal "${1:what they want to achieve}"'),
    completionEntry('policy', 'A policy this persona holds.', 'policy ${1:PolicyName}'),
    completionEntry('position', 'Where the persona sits on the personas canvas.', 'position ${1:0} ${2:0}'),
    completionEntry('size', 'How big the persona is on the personas canvas.', 'size ${1:300} ${2:180}'),
];

export const authenticationItems: CompletionEntry[] = [
    completionEntry('provider', 'An identity provider.', 'provider ${1:Name}'),
    completionEntry('provider (named)', 'An identity provider of a kind, under its own name.', 'provider ${1:Kind} name ${2:Name}'),
];

export const onboardingItems: CompletionEntry[] = [
    completionEntry('signup (creates tenant)', 'Turns self-signup on; a sign-up creates a tenant for the person signing up.', 'signup open creates tenant'),
    completionEntry('signup (joins tenant)', 'Turns self-signup on; a sign-up asks to join an existing tenant.', 'signup open joins tenant'),
    completionEntry('invite tenant', 'An invitation that creates a tenant for the invitee, who becomes the persona.', 'invite tenant as ${1:Persona}'),
    completionEntry('invite member', 'An invitation into an existing tenant: who may send it and which personas it grants.', 'invite member\n    by ${1:Persona}\n    grant ${2:Persona}'),
    completionEntry('legal terms', 'The documents a newcomer must accept, as files relative to the repository root.', 'legal terms\n    file ${1:Legal/terms-of-service.md}'),
    completionEntry('offering', 'The offering a new tenant starts on. The name is opaque to the model.', 'offering ${1:Name}'),
    completionEntry('emails', 'A template file per onboarding email and the folder holding their images.', 'emails\n    invitation file ${1:Emails/invitation.html}\n    welcome file ${2:Emails/welcome.html}\n    images ${3:Emails/Images}'),
];

export const inviteMemberItems: CompletionEntry[] = [
    completionEntry('by', 'The personas that may send the invitation.', 'by ${1:Persona}'),
    completionEntry('grant', 'The personas the invitation gives the invitee.', 'grant ${1:Persona}'),
];

export const legalTermsItems: CompletionEntry[] = [
    completionEntry('file', 'A document the newcomer must accept, relative to the repository root.', 'file ${1:Legal/terms-of-service.md}'),
];

export const emailItems: CompletionEntry[] = [
    completionEntry('invitation', 'The template of the invitation email.', 'invitation file ${1:Emails/invitation.html}'),
    completionEntry('welcome', 'The template of the welcome email.', 'welcome file ${1:Emails/welcome.html}'),
    completionEntry('signupDeclined', 'The template of the email sent when a sign-up is declined.', 'signupDeclined file ${1:Emails/signup-declined.html}'),
    completionEntry('images', 'The folder, relative to the repository root, holding the images the templates use.', 'images ${1:Emails/Images}'),
];

export const seedItems: CompletionEntry[] = [
    completionEntry('for', 'Events to seed for one event source id.', 'for ${1:"event-source-id"}\n    ${2:EventType}\n        ${3:property} = ${4:value}'),
    completionEntry('position', 'Where the seed data sits on the seed data canvas.', 'position ${1:0} ${2:0}'),
];

export const themeItems: CompletionEntry[] = [
    completionEntry('implements', 'The design system whose tokens this theme supplies values for.', 'implements ${1:DesignSystem}'),
    completionEntry('compatible with', 'A component package the theme is compatible with.', 'compatible with ${1:Package}'),
    completionEntry('palette', 'Named raw values that token values refer to as palette.<name>.', 'palette\n    ${1:name} = "${2:#000000}"'),
    completionEntry('values', 'A value for each token that does not vary by mode: a quoted value, palette.<name> or another token.', 'values\n    ${1:color.token} = "${2:value}"'),
];

export const uiProfileItems: CompletionEntry[] = [
    completionEntry('target platform', 'The platforms the profile is for.', 'target platform ${1:web}'),
    completionEntry('target size', 'The screen sizes the profile is for.', 'target size ${1|compact,regular|}'),
    completionEntry('packages', 'The component packages the profile uses.', 'packages\n    ${1:Package}'),
    completionEntry('layout', 'The layout of the profile. Older form of `root template`; prefer `root template`.', 'layout ${1:Layout}'),
    completionEntry('theme', 'The theme of the profile, named by a declared theme\'s identifier. It overrides the design system\'s default theme and must implement the design system.', 'theme ${1:Theme}'),
    completionEntry('theme (package-provided)', 'The theme of the profile, named by the quoted display name of a theme a component package provides.', 'theme "${1:Scene Default Light}"'),
    completionEntry('root template', 'The template the whole application is drawn in: an own template, or `blueprint <Blueprint> <Name> [version "<range>"]`, with the options the shell exposes.', 'root template ${1:Template}\n    option ${2:navigationMode} ${3:slim}'),
    completionEntry('root template blueprint', 'A root template a blueprint package ships, pinned to a semver range.', 'root template blueprint ${1:Blueprint} ${2:Template} version "${3:^1.0}"'),
    completionEntry('identity', 'What the application calls itself and the mark it wears: `name`, `logo initials|icon|image` and `show name`.', 'identity\n    name "${1:Name}"\n    logo ${2|initials "AB",icon box,image "data:image/svg+xml;base64,..."|}\n    show name ${3|true,false|}'),
    completionEntry('appearance', 'How the application looks regardless of the shell: colour scheme. The theme supplies accent, corners and font.', 'appearance\n    color scheme ${1|light,dark,system|}'),
    completionEntry('new screens use template', 'The template a new screen starts from in the designer.', 'new screens use template ${1:Template}'),
    completionEntry('sample data', 'The sample data the whole application previews with, chosen once here.', 'sample data\n    active ${1:Pack}'),
];

export const profileRootTemplateItems: CompletionEntry[] = [
    completionEntry('option', 'Sets one of the shell\'s own options, for example `option navigationMode slim`. The value is a word, a quoted string, a number, `true` or `false`.', 'option ${1:name} ${2:value}'),
];

export const profileAppearanceItems: CompletionEntry[] = [
    completionEntry('color scheme', 'The colour scheme of the application: light, dark or follow the system.', 'color scheme ${1|light,dark,system|}'),
];

export const profileIdentityItems: CompletionEntry[] = [
    completionEntry('name', 'What the application calls itself in its shell; leave it out to take the application\'s own name.', 'name "${1:Name}"'),
    completionEntry('logo initials', 'A logo drawn from one or two characters.', 'logo initials "${1:AB}"'),
    completionEntry('logo icon', 'A logo drawn from one of Scene\'s logo icons.', 'logo icon ${1|box,layers,home,users,receipt,package,database,palette|}'),
    completionEntry('logo image', 'A logo image (PNG, JPG, SVG or WebP, up to 400 KB) as a base64 data URI.', 'logo image "data:image/svg+xml;base64,${1}"'),
    completionEntry('show name', 'Whether the name is drawn beside the logo.', 'show name ${1|true,false|}'),
];

export const profileSampleDataItems: CompletionEntry[] = [
    completionEntry('active', 'The active sample data pack of the whole application: one declared in the document, or `blueprint <id>`.', 'active ${1:Pack}'),
    completionEntry('shape maps to', 'Maps a sample data shape to the read model it supplies rows for.', 'shape ${1:Shape} maps to ${2:ReadModel}'),
    completionEntry('bind', 'A rare override: binds one read model to a pack.', 'bind ${1:ReadModel} to ${2:Pack}'),
];

export const sampleDataItems: CompletionEntry[] = [
    completionEntry('title', 'The display title of the pack.', 'title "${1:Title}"'),
    completionEntry('locale', 'The BCP 47 locale tag of the data.', 'locale ${1:en-GB}'),
    completionEntry('shape', 'The rows for one shape: the read model of the same name, or the one a ui profile maps it to.', 'shape ${1:ReadModel}\n    row\n        ${2:field} = ${3:"value"}'),
];

export const sampleShapeItems: CompletionEntry[] = [
    completionEntry('row', 'One row of the shape.', 'row\n    ${1:field} = ${2:"value"}'),
];

export const sampleRowItems: CompletionEntry[] = [
    completionEntry('field', 'One literal field of the row.', '${1:field} = ${2:"value"}'),
    completionEntry('collection', 'Explicit rows for a composite collection. A bare field without rows is an empty list.', '${1:field}\n    row\n        ${2:field} = ${3:"value"}'),
];

export const layoutItems: CompletionEntry[] = [
    completionEntry('slot', 'A named slot of the shell.', '${1:slot}'),
    completionEntry('outlet', 'An item list the structure offers, which modules, features and screens inherit, extend or override.', 'outlet ${1:toolbar} of ${2|actions,filters,tabs,stats,navigation|} in ${3:slot}'),
    completionEntry('outlet of navigation', 'The application\'s navigation outlet: a logo and default items that target a module or feature.', 'outlet ${1|topbar,sidebar|} of navigation\n    logo image "${2:/assets/logo.svg}" title "${3:Application}"\n    default ${4:id} title "${5:Title}" target ${6:Module}'),
    completionEntry('arrangement', 'How the slots are placed.', 'arrangement flow\n    column\n        ${1:slot}'),
];

export const toolbarItems: CompletionEntry[] = [
    completionEntry('button', 'A button that invokes a State Change slice. The slice names the command and the dialog it opens over the page.', 'button ${1:id} title "${2:Title}" slice ${3:Module.Feature.Slice}'),
    completionEntry('button (with emphasis)', 'A toolbar button with an emphasis and an icon.', 'button ${1:id} title "${2:Title}" slice ${3:Module.Feature.Slice} emphasis ${4|primary,secondary,quiet|} icon ${5:icon}'),
    completionEntry('item action', 'A toolbar entry that runs a command.', 'item ${1:name} action ${2:Command}'),
    completionEntry('item navigate', 'A toolbar entry that navigates to a screen.', 'item ${1:name} navigate to ${2:Screen}'),
    completionEntry('item dialog screen', 'A toolbar entry that opens a screen as a dialog.', 'item ${1:name} dialog screen ${2:Screen}'),
    completionEntry('button (runs)', 'A hook that issues its slice\'s command directly, without a form, when every input resolves from the item.', 'button ${1:id} title "${2:Title}" slice ${3:Module.Feature.Slice} for item\n    runs\n    enabled when item.${4:status} == "${5:open}"'),
    completionEntry('button (opens)', 'A hook that opens its slice\'s screen in a dialog, a drawer or a named slot.', 'button ${1:id} title "${2:Title}" slice ${3:Module.Feature.Slice} opens ${4|dialog,drawer,in slot detail|}'),
];

const navigationScreenItem: CompletionEntry = completionEntry('item (with screen)', 'Selects one page-capable executable screen in the exact feature, instead of its default landing screen. Requires an updated renderer.', 'item ${1:id} title "${2:Title}" target ${3:Module.Feature} screen ${4:Screen}');

export const navigationItems: CompletionEntry[] = [
    navigationScreenItem,
    completionEntry('logo', 'The application logo. Declared once, in a layout.', 'logo image "${1:/assets/logo.svg}" title "${2:Application}"'),
    completionEntry('item', 'A navigation item with a title, an optional `icon`, a `target` module or feature and an optional rendering `slot`. Sidebar items may nest `item` lines.', 'item ${1:id} title "${2:Title}" target ${3:Module.Feature}'),
    completionEntry('item (with slot)', 'A navigation item that renders its target into a named layout slot.', 'item ${1:id} title "${2:Title}" icon ${3:icon} target ${4:Module.Feature} slot ${5:content}'),
];

// Under 'outlet <name> of <kind>' on a layout or template: the items it shows by default.
export const outletDeclarationItems: CompletionEntry[] = [
    { ...navigationScreenItem, label: 'default item (with screen)', insertText: navigationScreenItem.insertText.replace(/^item /, 'default ') },
    completionEntry('default button', 'A default action. `runs` names a built-in; a placeholder without a slice is filled by a lower level.', 'default ${1:id} title "${2:Title}" ${3|runs close,runs submit,runs refresh,slice Module.Feature.Slice|}'),
    completionEntry('default item', 'A default navigation item.', 'default ${1:id} title "${2:Title}" target ${3:Module}'),
    completionEntry('default filter', 'A default filter bound to a query parameter.', 'default ${1:id} title "${2:Title}" sets ${3:Query}.${4:param}'),
    completionEntry('default tab', 'A default tab showing a screen.', 'default ${1:id} title "${2:Title}" shows ${3:Screen}'),
    completionEntry('default stat', 'A default figure read from a single-result query.', 'default ${1:id} title "${2:Title}" value from ${3:Query}.${4:field}'),
    completionEntry('logo', 'The application logo. Declared once, in a layout\'s navigation outlet.', 'logo image "${1:/assets/logo.svg}" title "${2:Application}"'),
];

// Under 'outlet <name> inherits|extends|overrides' on a module, feature or screen.
export const outletChangeItems: CompletionEntry[] = [
    navigationScreenItem,
    completionEntry('hide', 'Drops an inherited item.', 'hide ${1:id}'),
    completionEntry('button (runs)', 'A hook that issues its slice\'s command directly, without a form, when every input resolves from the item.', 'button ${1:id} title "${2:Title}" slice ${3:Module.Feature.Slice} for item\n    runs\n    enabled when item.${4:status} == "${5:open}"'),
    completionEntry('button (opens)', 'A hook that opens its slice\'s screen in a dialog, a drawer or a named slot.', 'button ${1:id} title "${2:Title}" slice ${3:Module.Feature.Slice} opens ${4|dialog,drawer,in slot detail|}'),
    completionEntry('button', 'An action that invokes a State Change slice.', 'button ${1:id} title "${2:Title}" slice ${3:Module.Feature.Slice}'),
    completionEntry('group', 'A menu of buttons.', 'group ${1:id} title "${2:Title}" icon ${3:icon}\n    button ${4:id} title "${5:Title}" slice ${6:Module.Feature.Slice}'),
    completionEntry('filter', 'A filter that sets a parameter of the screen\'s query.', 'filter ${1:id} title "${2:Title}" sets ${3:Query}.${4:param}'),
    completionEntry('tab', 'A tab that shows a screen.', 'tab ${1:id} title "${2:Title}" shows ${3:Screen}'),
    completionEntry('stat', 'A figure read from a single-result query.', 'stat ${1:id} title "${2:Title}" value from ${3:Query}.${4:field}'),
    completionEntry('item', 'A navigation item.', 'item ${1:id} title "${2:Title}" target ${3:Module.Feature}'),
];

export const templateItems: CompletionEntry[] = [
    completionEntry('fits slot', 'The slot of the shell the template fits.', 'fits slot ${1:content}'),
    ...layoutItems,
    completionEntry('on', 'Wires what happens on an interaction.', 'on ${1|enter,leave,load,unload|}\n    ${2:refresh query}'),
];

export const interactionNames = interactions;
