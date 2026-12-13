// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { RepairFailure, boolean, object, text } from './RepairClient';

export interface EventRenameReport {
    basis: 'noBaseline' | 'notInBaseline' | 'baselined';
    pinAdded: boolean;
}

export function readEventRenameReport(value: unknown): EventRenameReport {
    const report = object(value);
    const { basis: valueBasis, releaseBaselineRevision, admittedIn } = object(report.mutability);
    const basis = readBasis(valueBasis);
    if (basis === 'noBaseline' ? releaseBaselineRevision !== null : !/^brev1:[a-f0-9]{64}$/.test(text(releaseBaselineRevision))) {
        throw new RepairFailure('MalformedContract', 'Invalid event rename release baseline revision.');
    }
    if (basis === 'baselined' ? !text(admittedIn).trim() : admittedIn !== null) {
        throw new RepairFailure('MalformedContract', 'Invalid event rename release admission.');
    }
    return { basis, pinAdded: boolean(report.pinAdded) };
}

function readBasis(value: unknown): EventRenameReport['basis'] {
    switch (value) {
        case 'noBaseline':
        case 'notInBaseline':
        case 'baselined':
            return value;
        default:
            throw new RepairFailure('MalformedContract', 'Unsupported event rename mutability basis.');
    }
}

export function describeEventRename({ basis, pinAdded }: EventRenameReport): string {
    const bases = {
        noBaseline: 'No release baseline exists.',
        notInBaseline: 'This event was never admitted to the release baseline.',
        baselined: 'This event is admitted to the release baseline.',
    };
    if (pinAdded) return `${bases[basis]} A pin will preserve the old stored event name.`;
    // PinAdded describes an insertion, not whether an existing pin is present.
    const warning = basis === 'notInBaseline' ? ' Without an existing pin, the stored event name will change with the declaration name.' : '';
    return `${bases[basis]} No new pin will be added for the old stored event name.${warning}`;
}
