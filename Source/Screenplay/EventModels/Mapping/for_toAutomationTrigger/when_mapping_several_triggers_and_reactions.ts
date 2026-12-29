// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it } from 'vitest';
import { parse } from '@cratis/screenplay-compiler';
import { AutomationTriggerDocument, AutomationTriggerType } from '../../Document/EventModelDocument';
import { toEventModelDocument } from '../EventModelDocumentVisitor';
import { slice_named } from '../for_EventModelDocumentVisitor/given/the_constructs_document';

const source = `module Billing
  feature Collections
    slice Automation Chase
      reaction Chaser
        description "Reminds at once, then daily"
        documentation
          \`\`\`markdown
          Agreed with the finance team
          \`\`\`
        at 08:00
          description "The daily sweep"
          file Sweep.cs
        every 15 minutes
          file Poll.cs
      reaction Digest
        description "Summarizes the week"
        at 07:30 on Monday
          file Digest.cs
      reaction Cleanup
        documentation
          \`\`\`markdown
          Keeps the list short
          \`\`\`
        every 2 days
          description "Drops what is settled"
          file Cleanup.cs
`;

describe('when mapping several triggers and reactions', () => {
    let trigger: AutomationTriggerDocument;

    beforeAll(() => {
        trigger = slice_named(toEventModelDocument(parse(source).value, 'Billing'), 'Chase').automationTrigger!;
    });

    it('should time the first trigger', () => [trigger.type, trigger.schedule!.timeOfDay].should.deep.equal([AutomationTriggerType.timer, '08:00']));
    it('should describe the first trigger and then every other trigger and reaction', () => trigger.description.split('\n').should.deep.equal([
        'The daily sweep',
        'Reminds at once, then daily',
        'Agreed with the finance team',
        'every 15 minutes',
        'Digest: Summarizes the week',
        'at 07:30 on Monday',
        'Cleanup',
        'Keeps the list short',
        'every 2 days: Drops what is settled',
    ]));
});
