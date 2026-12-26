// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// The port of C# SemanticTimeOfDay: authored HH:mm, HH:mm:ss or HH:mm:ss.f to seven fraction digits.
const authoredTime = /^(?:[01][0-9]|2[0-3]):[0-5][0-9](?::[0-5][0-9](?:\.[0-9]{1,7})?)?$/;

export function isTimeOfDay(text: string): boolean {
    return authoredTime.test(text);
}
