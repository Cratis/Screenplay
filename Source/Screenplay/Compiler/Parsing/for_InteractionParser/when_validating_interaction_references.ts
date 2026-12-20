// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { compileApplication } from '../../Files/PlayApplicationAssembly';
import { parse } from '../../ScreenplayCompiler';
import type { Diagnostic } from '../../Diagnostics/Diagnostic';

function interactionReferences(diagnostics: readonly Diagnostic[]) {
    return diagnostics.filter(diagnostic => /^PLAY033\d$/.test(diagnostic.code));
}

describe('when validating interaction references across application files', () => {
    it('should resolve names in merged scopes and report structural attachments in native order', () => {
        const result = compileApplication(new Map([
            ['root.play', `import "bindings.play"
import "declarations.play"
module Work
  feature Tasks
    screen Home
  on click
    navigate to Tasks.Home
  uses Shared
    action Save`],
            ['bindings.play', `module Work
  uses MissingModuleBehavior
  form Editor for Save
    on submit navigate to Tasks.Home
    uses MissingFormBehavior
  feature Tasks
    on click
      execute Save
    uses MissingFeatureBehavior`],
            ['declarations.play', `behavior Shared
  parameter action
  on click
    execute action
module Work
  feature Tasks
    slice StateChange Saving
      command Save`],
        ]), ['root.play']);
        interactionReferences(result.diagnostics).map(diagnostic => [diagnostic.code, diagnostic.location.path, diagnostic.location.line]).should.deep.equal([
            ['PLAY0336', 'bindings.play', 2], ['PLAY0336', 'bindings.play', 5], ['PLAY0336', 'bindings.play', 9],
        ]);
    });

    it('should distinguish triggers from extension signals and skip plain component interactions', () => {
        const result = parse(`import Other.Published
system Cards
  extension "cards"
trigger Run
behavior Advance
  on event Published
    raise Run
  on Cards.Ready
    raise Cards.Ready
module Work
  feature Tasks
    slice StateView Details
      screen Detail
        uses Advance
        component Cards.Panel panel
          on chosen
            when item.id == null
              execute Missing
          on click
            execute NotChecked
          uses NotChecked
        section Nested
          uses Missing`);
        interactionReferences(result.diagnostics).map(diagnostic => [diagnostic.code, diagnostic.location.line]).should.deep.equal([
            ['PLAY0334', 9], ['PLAY0330', 18], ['PLAY0336', 23],
        ]);
    });
});
