// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Cratis.Screenplay.Files;

public static partial class AttachmentFiles
{
    // lstat checks the file type without opening it: opening a FIFO for reading can block indefinitely.
    // Darwin's 64-bit-inode stat has mode_t (16 bits) at offset 4; on x64 its symbol is lstat$INODE64.
    // Linux x64/arm64 have a 32-bit mode_t at offsets 24/16; the low 16 bits contain S_IFMT.
    // Unsupported ABIs and unavailable libc symbols are refused rather than guessed.
    static bool? IsRegularFile(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return true;
        }

        var architecture = RuntimeInformation.ProcessArchitecture;
        var modeOffset = StatModeOffset(architecture);
        if (modeOffset < 0)
        {
            return null;
        }

        // Large enough for every supported struct stat ABI; native lstat writes the whole structure.
        var status = new byte[512];
        try
        {
            var result = OperatingSystem.IsMacOS() && architecture == Architecture.X64 ? LStatMacX64(path, status) : LStat(path, status);
            return result == 0 ? (BinaryPrimitives.ReadUInt16LittleEndian(status.AsSpan(modeOffset)) & 0xf000) == 0x8000 : null;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            return null;
        }
    }

    static int StatModeOffset(Architecture architecture)
    {
        if (OperatingSystem.IsMacOS() && architecture is Architecture.X64 or Architecture.Arm64)
        {
            return 4;
        }

        if (OperatingSystem.IsLinux())
        {
            return architecture switch
            {
                Architecture.X64 => 24,
                Architecture.Arm64 => 16,
                _ => -1
            };
        }

        return -1;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("libc", EntryPoint = "lstat", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int LStat(string path, [Out] byte[] status);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("libc", EntryPoint = "lstat$INODE64", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int LStatMacX64(string path, [Out] byte[] status);
}
