// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

export type FormatSourceResult =
    | { readonly success: true; readonly text: string }
    | { readonly success: false; readonly reason: string };
