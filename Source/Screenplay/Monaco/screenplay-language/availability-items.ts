// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { CompletionEntry } from './completion-items';

/** The gate every module, feature, slice, command, query, screen and screen action or data element accepts. Decided before authorization. */
export const availableItems: CompletionEntry[] = [
    { label: 'available for', insertText: 'available for ${1:Audience}', documentation: 'Offers this only to the named audiences. Combine audiences with `and` / `or` and parentheses; write `not <Audience>` to close this for an audience. `not` of an unknown audience stays unknown, so the gate stays closed. Decided before `authorize`; an unknown audience never opens the gate.' },
    { label: 'available when', insertText: 'available when ${1:\\$context.name} ${2|==,!=,>,>=,<,<=|} ${3:value}', documentation: 'Offers this only while a condition over `$context` holds, such as a value a `provide` declares.' },
    { label: 'available with', insertText: 'available with ${1:Availability}', documentation: 'Offers this only while the named availabilities hold.' },
];

/** The application-level declarations the gates refer to. */
export const availabilityDeclarationItems: CompletionEntry[] = [
    { label: 'audience', insertText: 'audience ${1:Name}\n    description "${2:who this audience is}"', documentation: 'Declares a named audience that gates (`available for`) and personas (`audience`) refer to.' },
    { label: 'availability', insertText: 'availability ${1:Name}\n    description "${2:when this holds}"\n    for ${3:Audience}', documentation: 'Declares a reusable availability: the lines `for`, `when` and `with` must all hold. Gates refer to it with `available with`.' },
    { label: 'rehearsal', insertText: 'rehearsal ${1:Staging}\n    description "${2:what this rehearsal is for}"', documentation: 'Declares a rehearsal: a stage inside the production deployment an authorized caller selects per request, with its own data and configuration. It grants audiences and suspends parts on top of production. `Production` and `Main` are reserved.' },
];

/** What a rehearsal's body holds: its description, who may use it and its availability preset. */
export const rehearsalItems: CompletionEntry[] = [
    { label: 'description', insertText: 'description "${1:what this rehearsal is for}"', documentation: 'Shown to the people who switch to the rehearsal.' },
    { label: 'available for', insertText: 'available for ${1:Audience}', documentation: 'Who the rehearsal is there for, with the `available` grammar. Decided against the caller\'s production grants - tenant, user and system - never against the rehearsal\'s own preset. Decided before `authorize`. Without `available` and `authorize` nobody may select the rehearsal outside Development.' },
    { label: 'authorize', insertText: 'authorize ${1:Policy}', documentation: 'The declared policy a caller has to satisfy to select the rehearsal. One policy over the caller: a policy with inputs or reads is refused. Available alone still requires an authenticated caller.' },
    { label: 'overrides narrow', insertText: 'overrides narrow for ${1:Audience}', documentation: 'Callers holding the audiences may switch parts and audiences off per request while in the rehearsal. Production always runs as declared, and suspensions are never overridable.' },
    { label: 'overrides widen', insertText: 'overrides widen for ${1:Audience}', documentation: 'Callers holding the audiences may switch parts and audiences on and off per request while in the rehearsal. Production always runs as declared, and suspensions are never overridable.' },
    { label: 'grants', insertText: 'grants ${1:Audience}', documentation: 'Every caller in the rehearsal holds the audience, so what it gates is there. A rehearsal is a fourth grant level next to tenant, user and system.' },
    { label: 'suspends', insertText: 'suspends ${1:Module}/${2:Feature}', documentation: 'The module, feature or slice is not there in the rehearsal. Write the path from the module down: `Module`, `Module/Feature` or `Module/Feature/Slice`.' },
];

/** What the overrides of a rehearsal hold beneath them. */
export const rehearsalOverridesItems: CompletionEntry[] = [
    { label: 'authorize', insertText: 'authorize ${1:Policy}', documentation: 'The declared policy a caller has to satisfy, as well as holding the audiences, to override availability in the rehearsal.' },
];

/** What a role's body holds: its description, the roles it carries and who may assign it. */
export const roleItems: CompletionEntry[] = [
    { label: 'description', insertText: 'description "${1:what holding this role means}"', documentation: 'Shown to the people who assign the role.' },
    { label: 'carries', insertText: 'carries ${1:Role}', documentation: 'Whoever holds the role holds the carried role too: a declared role, or a role another system owns written `prefix:name`, such as `cratis-identity:access-administrator`. A role cannot carry itself.' },
    { label: 'operator only', insertText: 'operator only', documentation: 'Only the operator of the application may assign the role; an access administrator in a tenant cannot.' },
];

/** What a persona lists inside its body. */
export const personaAudienceItems: CompletionEntry[] = [
    { label: 'audience', insertText: 'audience ${1:Name}', documentation: 'An audience this persona belongs to. Authoring only: it decides which gated screens and slices the persona sees.' },
];

/** The only field in a group body. */
export const groupItems: CompletionEntry[] = [
    { label: 'description', insertText: 'description "${1:who belongs to this group}"', documentation: 'Describes the group. The host decides membership at runtime.' },
];
