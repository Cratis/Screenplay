// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text;
using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Files;

public static partial class AttachmentFiles
{
    sealed class AttachmentReader(
        AttachmentRoot root,
        Func<string, bool?> verifyRegularFile,
        Action<string>? beforeOpen,
        ImmutableDictionary<string, string>.Builder contents)
    {
        long _total;

        public Refusal? Read(string path, string key)
        {
            try
            {
                var refusal = InspectFileType(path);
                if (refusal is not null) return refusal;

                beforeOpen?.Invoke(path);
                using var stream = OpenAttachment(path, key, out var length, out refusal);
                return stream is null ? refusal : ReadStream(stream, key, length);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DecoderFallbackException or NotSupportedException)
            {
                return Refusal.Unreadable("cannot be read as UTF-8 text");
            }
        }

        Refusal? InspectFileType(string path)
        {
            var attributes = File.GetAttributes(path);
            if (attributes.HasFlag(FileAttributes.Directory)) return Refusal.Unreadable("is a directory");
            if (attributes.HasFlag(FileAttributes.Device) || attributes.HasFlag(FileAttributes.ReparsePoint)) return Refusal.NotRegularFile;

            return verifyRegularFile(path) switch
            {
                null => Refusal.Unreadable("cannot verify the file type on this platform"),
                false => Refusal.NotRegularFile,
                true => null
            };
        }

        FileStream? OpenAttachment(string path, string key, out long length, out Refusal? refusal)
        {
            length = 0;
            var stream = OperatingSystem.IsWindows()
                ? OpenWindowsAttachment(root.Windows.FinalPath!, path, key, out var reason, out var code)
                : OpenUnixAttachment(root.UnixHandle, key, out length, out reason, out code);
            refusal = stream is null ? new(code, reason) : null;
            return stream;
        }

        Refusal? ReadStream(FileStream stream, string key, long length)
        {
            var refusal = CheckStream(stream, ref length);
            if (refusal is not null) return refusal;

            var bytes = new byte[checked((int)length)];
            stream.ReadExactly(bytes);
            if (stream.ReadByte() != -1 || HasLink(root.FullPath, key))
            {
                return Refusal.Unreadable("changed while being read");
            }

            var text = new UTF8Encoding(false, true).GetString(bytes);
            contents.Add(key, text);
            _total += bytes.Length;
            return null;
        }

        Refusal? CheckStream(FileStream stream, ref long length)
        {
            if (!stream.CanSeek) return Refusal.Unreadable("is not seekable");

            if (OperatingSystem.IsWindows()) length = stream.Length;
            return length > MaximumFileBytes || length > MaximumBytes - _total
                ? new(DiagnosticCodes.AttachmentTooLarge, "exceeds the per-file or total byte limit")
                : null;
        }
    }
}
