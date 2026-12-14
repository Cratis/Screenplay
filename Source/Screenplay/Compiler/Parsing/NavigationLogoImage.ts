// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

const assetPrefix = '/assets/';
const guidance = "Use '/assets/<path>' for a file under the model root's assets folder, or a data: URI.";

export function navigationLogoImageWarning(image: string): string | undefined {
    const suffix = image.search(/[?#]/);
    const path = suffix < 0 ? image : image.slice(0, suffix);
    if (path === '' || /^(?:data:|https?:\/\/)/i.test(path)) return undefined;
    if (!path.startsWith(assetPrefix)) return `This navigation logo image form is not served. ${guidance}`;

    const segments = path.slice(assetPrefix.length).split('/');
    if (segments.some(segment => segment === '' || segment.startsWith('.') || /[\\:%\p{Cc}]/u.test(segment))) {
        return `The navigation logo asset path is unsafe. ${guidance}`;
    }
    if (!/\.(?:png|jpg|jpeg|gif|svg|webp)(?![\s\S])/i.test(segments[segments.length - 1])) {
        return `The navigation logo asset must have a png, jpg, jpeg, gif, svg or webp extension. ${guidance}`;
    }
    return undefined;
}
