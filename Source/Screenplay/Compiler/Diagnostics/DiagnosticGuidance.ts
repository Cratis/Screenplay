// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/** A valid form or a hint that helps an author resolve a diagnostic. */
export interface DiagnosticGuidance {
    readonly example?: string;
    readonly hint?: string;
}

export const diagnosticGuidance: Readonly<Record<string, DiagnosticGuidance>> = {
    PLAY0001: {"hint": "Declare it inside a module or feature, or start the line with a top-level declaration such as domain, import, concept, type, persona or module."},
    PLAY0005: {"hint": "Write 'import <Qualified.Name>', optionally followed by 'from \"<origin>\"' with a nonblank quoted origin."},
    PLAY0018: {"hint": "Write 'event <Name>', optionally prefixed with 'public' and followed by 'generation <N>' or 'from \"<origin>\"'."},
    PLAY0027: {"hint": "Write 'slice <Type> <Name>' with StateChange, StateView, Automation or Translate as the type."},
    PLAY0028: {"hint": "Use StateChange, StateView, Automation or Translate as the slice type."},
    PLAY0034: {"hint": "Use a directive a command declares, such as 'validate', 'produces' or 'authorize'."},
    PLAY0042: {"hint": "Write 'produces <EventType>' or 'produces when <condition>'."},
    PLAY0044: {"hint": "Write each mapping under the produces line as '<property> = <source>'."},
    PLAY0101: {"example": "name = \"Ada Lovelace\"\nquantity = 3"},
    PLAY0103: {"hint": "Use a directive a screen declares, and bind a value with 'from data <path>', 'from query <Query>[.<path>]', 'from component <id>.<path>' or 'from literal <value>'."},
    PLAY0104: {"example": "data LoanView[] via query ListLoans\ndata LoanView via query GetLoan by loanId"},
    PLAY0141: {"example": "name not empty message \"Name is required\"\nquantity > 0 message \"Quantity must be positive\"", "hint": "Use 'not empty', 'min', 'max', a comparison (==, !=, >, >=, < or <=), 'length ==', 'matches', 'contains', 'not contains', 'starts with', 'ends with', 'decimals <=', 'all >', 'all >=', 'checksum' or 'rule <Name>'."},
    PLAY0165: {"hint": "Declare the type with 'concept <Name> : <Primitive>' or a top-level 'type', or use Uuid, String, Int, Decimal, Bool, Date or DateTime."},
    PLAY0166: {"hint": "Declare the event with 'event <Name>' in this application or an import, or correct the name to a declared event."},
    PLAY0168: {"hint": "Give each concept, type and inline event property its own name; rename or remove the duplicate."},
    PLAY0173: {"hint": "Declare the name in one file of the folder; rename or remove the other declaration."},
    PLAY0193: {"hint": "Write one 'for <property>' under the produces line; an event is appended to one event source."},
    PLAY0268: {"hint": "The executable model cannot run this form yet. If source compilation succeeds, you can still visualize the model. Follow the issue if one is cited, or check the diagnostics reference for a supported alternative."},
    PLAY0351: {"example": "then readmodel LoanView\n  loanId = \"9c858901-8a57-4791-81fe-4c455b099bc9\""},
    PLAY0455: {"hint": "Correct the import pattern so it matches at least one .play file, or remove the import."},
    PLAY0456: {"hint": "Correct the path of the imported file, or create the file it names."},
    PLAY0457: {"hint": "Import the file into one scope only, or into scopes where one lies inside the other."},
    PLAY0458: {"hint": "Remove an import so that no file ends up placing itself."},
    PLAY0459: {"hint": "Import the file at the top level of a document, or remove the module declaration from it."},
    PLAY0460: {"hint": "Keep only what the importing module or feature can hold in this file, and import other declarations at the top level."},
    PLAY0470: {"hint": "Add a 'for <property>' line to every 'produces' so each event names the event source it lands in."},
    PLAY0483: {"example": "loanId LoanId generated identifier", "hint": "A generated property needs a Uuid concept or a concept with a 'generate' strategy; take dates and computed values as command properties."},
    PLAY0486: {"hint": "Write 'returns <property>', or a 'returns' block with at least one '<field> [<Type>] = <property>' line."},
    PLAY0490: {"hint": "Write 'given generated <Command>.<property> = <value>' with exactly one concrete value and no child lines."},
    PLAY0491: {"hint": "Declare at most one return expectation per specification, with a concrete value and no child assertions for a scalar."},
    PLAY0494: {"hint": "Give an implementation either one file or one tagged code fence, not both and not several."},
    PLAY0495: {"hint": "A system takes only a description, abilities, an extension, settings and an activation; write the last three on one line each."},
    PLAY0503: {"hint": "Declare each event source, stream and stream id part once, give a composite stream id at least two named parts and a non-optional scalar type."},
    PLAY0504: {"hint": "Declare at most one stream route, written 'stream Source.Stream', on a command, production or read."},
    PLAY0505: {"hint": "Rename the declared property type or the source stream so that only one reading of the header applies."},
    PLAY0515: {"hint": "Use a surrogate Uuid as the event source identifier and keep the @pii or @sensitive value as an ordinary property."},
    PLAY0523: {"example": "example AdaLoan : LendBook\n  name = \"Ada Lovelace\""},
    PLAY0547: {"hint": "Give an event occurrence one 'stream Source.Stream' line, or 'no stream' on a then event, and one 'streamId = <literal>' mapping or one streamId part block."},
    PLAY0549: {"hint": "Give the routed stream one concrete 'streamId = <literal>' compatible with its declared type; an unkeyed stream takes none."},
    PLAY0550: {"hint": "Add 'for <literal>' to the routed event, with a concrete value of the source's identifier type."},
    PLAY0610: {"hint": "Consume a foreign public event only from a Translate slice declared 'direction inbound'."},
    PLAY0661: {"hint": "Supply a value for every key part the read model declares, not only some of them."},
    PLAY0662: {"hint": "Name at least two distinct key parts in a 'by' block, each as '<part> = <source>', and do not combine the block with a single 'by' line."},
    PLAY0741: {"hint": "Write 'item <id> title \"...\" [icon X] [target Module[.Feature]] [slot name]', with a quoted or $strings title."},
    PLAY0834: {"hint": "Give the state machine one 'follows' line and declare each state once; 'follows' and transition lines take no child lines."},
    PLAY0835: {"hint": "Mark exactly one state 'initial'."},
    PLAY0836: {"hint": "Add a transition into this state from a reachable state, or remove it."},
    PLAY0837: {"hint": "Add a transition out of this state, or mark it 'final' if it ends the lifecycle."},
    PLAY0838: {"hint": "Remove the outgoing transitions, or remove 'final' if the lifecycle should continue from this state."},
    PLAY0839: {"hint": "Declare the target state in the state machine, or correct the state name."},
    PLAY0843: {"hint": "Write nodes as 'action <Name> invokes <Command>', 'approval <Name> by <Persona or Policy>' or 'decide <Name> when <condition>'; 'for' and edge lines take no child lines."},
    PLAY1237: {"hint": "Use a token claim instead of an identity detail to decide access."},
    PLAY1238: {"hint": "Use one event and put its payload key in the from header; remove any key or parent child."},
    PLAY1239: {"hint": "Move the update-only from handler directly into the projection body."},
    PLAY1240: {"hint": "Use $identity.id or $identity.userName on a declarative read-model query, or remove the source."},
    PLAY1241: {"hint": "Use String or a String concept for a caller-sourced query key part."},
    PLAY1242: {"hint": "Name a declared screen; qualify the name if more than one screen matches."},
    PLAY1243: {"hint": "Include dialog in the target screen’s fits list, or choose a screen that fits a dialog."},
    PLAY1244: {"hint": "Bind each key of the target screen once, using its data or provision by name."},
    PLAY1245: {"example": "open dialog screen InvoiceDetails\n  with invoiceId from item.invoiceId"},
    PLAY1246: {"hint": "Remove on result. Only a dialog template can return a result."},
    PLAY1247: {"hint": "Add at least one subject, name or userName string literal."},
    PLAY1248: {"hint": "Keep one given identity block per specification."},
    PLAY1249: {"hint": "State each subject, name and userName at most once."},
    PLAY1250: {"hint": "Use a bare given identity header and put quoted string literals on the indented field lines."},
    PLAY1251: {"hint": "Use only subject, name and userName in given identity."},
    PLAY1252: {"hint": "Write approve by followed by one policy or persona name, without an indented body."},
    PLAY1253: {"hint": "Keep one approve by clause on the command."},
    PLAY1254: {"hint": "Name a declared policy requiring a role, or a persona with such a policy."},
    PLAY1255: {"hint": "Use a policy whose requirement is a role, or a persona with such a policy."},
    PLAY1257: {"hint": "Rename the property; Chronicle reserves _subject, __subject and __subjects in stored read-model documents (CHR0035)."},
};

export const indentedRequirementMessage: DiagnosticGuidance = { example: 'require quantity > 0\n  message "Quantity must be positive"' };

export function primitiveMemberType(member: string, type: string): DiagnosticGuidance {
    return {
        example: `${member} ${type}`,
        hint: "Primitive types are Uuid, String, Int, Decimal, Bool, Date and DateTime; declare other types with 'concept <Name> : <Primitive>' or a top-level 'type'.",
    };
}

export function guidanceFor(code: string): DiagnosticGuidance | undefined {
    return Object.hasOwn(diagnosticGuidance, code) ? diagnosticGuidance[code] : undefined;
}

export function withGuidance(message: string, guidance: DiagnosticGuidance | undefined): string {
    const example = guidance?.example === undefined ? '' : `\nExample: ${guidance.example}`;
    const hint = guidance?.hint === undefined ? '' : `\nHint: ${guidance.hint}`;
    return message + example + hint;
}
