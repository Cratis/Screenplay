// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { hoverContent } from '@cratis/screenplay-language';
import { describe, expect, it } from 'vitest';
import { WorkspaceApplication } from '../WorkspaceApplication';

describe('when looking up a declaration after editing its file', () => {
    it('should resolve the new declaration location and hover payload from another file', () => {
        const application = new WorkspaceApplication();
        const consumer = 'consumer.play';
        const producer = 'producer.play';
        const reaction = 'module M\n  feature F\n    slice Automation Consumer\n      reaction React\n        when Created';
        const event = 'module M\n  feature F\n    slice StateChange Owner\n      event Created';
        const hover = () => hoverContent(reaction.split('\n'), 4, 'Created', 14, 21, application.symbolsExcept(consumer));

        application.set(consumer, reaction);
        application.set(producer, `${event}\n        oldValue String`);
        application.declarationsOf('Created');
        hover();

        application.set(producer, `\n${event}\n        newValue Uuid`);

        expect(application.declarationsOf('Created')).toEqual([{ path: producer, line: 4, column: 12, keyword: 'event' }]);
        expect(hover()).toContain('newValue Uuid');
    });
});
