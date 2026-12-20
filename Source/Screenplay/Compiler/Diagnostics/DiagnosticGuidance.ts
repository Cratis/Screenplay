// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/** A valid form or a hint that helps an author resolve a diagnostic. */
export interface DiagnosticGuidance {
    readonly example?: string;
    readonly hint?: string;
}

export const diagnosticGuidance: Readonly<Record<string, DiagnosticGuidance>> = {
    PLAY0028: {"hint": "Use StateChange, StateView, Automation or Translate as the slice type."},
    PLAY0101: {"example": "name = \"Ada Lovelace\"\nquantity = 3"},
    PLAY0104: {"example": "data LoanView[] via query ListLoans\ndata LoanView via query GetLoan by loanId"},
    PLAY0141: {"example": "name not empty message \"Name is required\"\nquantity > 0 message \"Quantity must be positive\"", "hint": "Use 'not empty', 'min', 'max', a comparison (==, !=, >, >=, < or <=), 'length ==', 'matches', 'contains', 'not contains', 'starts with', 'ends with', 'decimals <=', 'all >', 'all >=', 'checksum' or 'rule <Name>'."},
    PLAY0268: {"hint": "The executable model cannot run this form yet. If source compilation succeeds, you can still visualize the model. Follow the issue if one is cited, or check the diagnostics reference for a supported alternative."},
    PLAY0351: {"example": "then readmodel LoanView\n  loanId = \"9c858901-8a57-4791-81fe-4c455b099bc9\""},
    PLAY0483: {"example": "loanId LoanId generated identifier", "hint": "A generated property needs a Uuid concept or a concept with a 'generate' strategy; take dates and computed values as command properties."},
    PLAY0523: {"example": "example AdaLoan : LendBook\n  name = \"Ada Lovelace\""},
    PLAY0835: {"hint": "Mark exactly one state 'initial'."},
    PLAY0836: {"hint": "Add a transition into this state from a reachable state, or remove it."},
    PLAY0837: {"hint": "Add a transition out of this state, or mark it 'final' if it ends the lifecycle."},
    PLAY0838: {"hint": "Remove the outgoing transitions, or remove 'final' if the lifecycle should continue from this state."},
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
    PLAY1259: {"hint": "Name a policy that decides from the caller alone; a rehearsal has no subject, command or query."},
    PLAY1260: {"hint": "Declare 'platform standard' once at the application root, without a body."},
    PLAY1261: {"hint": "Declare an explicit agents block with 'tokens personal' or remove the platform marker."},
    PLAY1262: {"hint": "Use 'platform standard'; OAuth agent tokens are not supported."},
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
