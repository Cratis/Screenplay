// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { dotNetWhitespace, nativePattern } from '../Text/patterns';

// 'form <Name> for <Command>'. Every pass that reads a form shares it, so none of them skips a form another one reads.
export const formHeader = nativePattern(`^form${dotNetWhitespace}+([A-Za-z_]\\w*)${dotNetWhitespace}+for${dotNetWhitespace}+([A-Za-z_]\\w*(?:\\.\\w+)*)$`);

// The one-line 'on submit navigate ...' sugar, which is not an interaction binding.
export const formSubmitNavigation = nativePattern(`^on${dotNetWhitespace}+submit${dotNetWhitespace}+navigate(?!\\w)`);
