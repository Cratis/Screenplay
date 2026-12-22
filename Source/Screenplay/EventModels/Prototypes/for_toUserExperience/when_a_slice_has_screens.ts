// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { parse, ScreenSyntax } from '@cratis/screenplay-compiler';
import { ActorType, PrototypeLayout } from '../../Document/EventModelDocument';
import { toUserExperience, userActor } from '../toUserExperience';

// The screens of a one-slice document whose slice body is the given lines, indented under the slice.
function screens_of(...lines: string[]): readonly ScreenSyntax[] {
    const source = ['module M', '  feature F', '    slice StateView S', ...lines.map(line => `      ${line}`)].join('\n');
    return parse(source).value.modules[0].features[0].slices[0].screens;
}

describe('when a slice has screens', () => {
    const oneScreen = screens_of('screen Orders', '  title "Orders"');
    const severalScreens = screens_of('screen Orders', '  title "Orders"', 'screen OrderDetail', '  title "Order"');

    it.each([
        { name: 'one screen and the default role', screens: oneScreen, audience: undefined, roles: [userActor.id] },
        { name: 'several screens and the default role', screens: severalScreens, audience: undefined, roles: [userActor.id] },
        { name: 'one screen and several roles', screens: oneScreen, audience: ['buyer', 'seller'], roles: ['buyer', 'seller'] },
    ])('should give each role one screen row with default window sizing for $name', ({ screens, audience, roles }) => {
        toUserExperience(screens, audience).should.deep.equal(roles.map(id => ({
            id,
            type: ActorType.uiRole,
            hasScreen: true,
            layout: PrototypeLayout.absolute,
            windowWidth: 0,
            windowHeight: 0,
        })));
    });
});

describe('when a slice has no screen', () => {
    it('should give it no row at all', () => toUserExperience([]).should.deep.equal([]));
});
