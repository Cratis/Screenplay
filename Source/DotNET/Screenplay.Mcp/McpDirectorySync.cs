// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Cratis.Screenplay.Mcp;

internal static partial class McpDirectorySync
{
    // Windows does not support flushing an opened directory handle.
    internal static Action<string>? PlatformFlush => OperatingSystem.IsLinux() || OperatingSystem.IsMacOS() ? Flush : null;

    static void Flush(string path)
    {
        McpRoot.CheckAncestors(path);
        var directory = OpenDirectory(path);
        if (directory == IntPtr.Zero)
        {
            throw Failed(path);
        }

        try
        {
            var fileDescriptor = DirectoryDescriptor(directory);
            if (fileDescriptor < 0 || SyncFile(fileDescriptor) != 0)
            {
                throw Failed(path);
            }
        }
        finally
        {
            _ = CloseDirectory(directory);
        }
    }

    static IOException Failed(string path) => new($"Cannot flush directory '{path}': {new Win32Exception(Marshal.GetLastPInvokeError()).Message}.");

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("libc", EntryPoint = "opendir", StringMarshalling = StringMarshalling.Utf8, SetLastError = true)]
    private static partial IntPtr OpenDirectory(string path);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("libc", EntryPoint = "dirfd", SetLastError = true)]
    private static partial int DirectoryDescriptor(IntPtr directory);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("libc", EntryPoint = "fsync", SetLastError = true)]
    private static partial int SyncFile(int fileDescriptor);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("libc", EntryPoint = "closedir")]
    private static partial int CloseDirectory(IntPtr directory);
}
