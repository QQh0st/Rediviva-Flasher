// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Diagnostics;
using RedivivaFlasher.Core;
using RedivivaFlasher.Core.Disk;

namespace RedivivaFlasher.Platform.Linux;

/// <summary>
/// Lists removable disks from sysfs and opens one for a raw read or write.
/// A write unmounts every partition of that disk first. If an unmount fails,
/// nothing is written. The safety rules run again here, against a fresh
/// listing, so a stale row cannot name a different disk.
/// </summary>
public sealed class LinuxDiskBackend : IDiskBackend
{
    private readonly string _sysBlock;
    private readonly string _mountsFile;
    private readonly string _byId;

    public LinuxDiskBackend()
        : this("/sys/block", "/proc/mounts", "/dev/disk/by-id")
    {
    }

    /// <summary>Tests pass a temporary sysfs tree. The program uses the real paths.</summary>
    internal LinuxDiskBackend(string sysBlock, string mountsFile, string byIdDirectory)
    {
        _sysBlock = sysBlock;
        _mountsFile = mountsFile;
        _byId = byIdDirectory;
    }

    public bool IsSupported => true;

    public IReadOnlyList<DiskInfo> ListDisks()
    {
        try
        {
            string mounts = File.ReadAllText(_mountsFile);
            return LinuxBlockCatalog.ListRemovable(_sysBlock, mounts, _byId);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new IOException(StepFailure.Format("Listing disks", ex), ex);
        }
    }

    public IDiskWriteSession OpenForRead(DiskInfo disk)
    {
        DiskInfo current = LinuxBlockCatalog.RequireCurrent(ListDisks(), disk, authorization: null);
        _ = RequireWholeDisk(current.Id);
        LinuxRawStream stream = LinuxRawStream.Open(current.Id, writable: false, current.SizeBytes);
        return new LinuxDiskSession(stream, refreshPartitionTable: false);
    }

    public IDiskWriteSession OpenForWrite(DiskInfo disk, WriteAuthorization authorization)
    {
        DiskInfo current = LinuxBlockCatalog.RequireCurrent(ListDisks(), disk, authorization);
        string kernel = RequireWholeDisk(current.Id);
        UnmountAll(kernel);

        // The by-id link is resolved again after the unmount. If it now points
        // at a different kernel disk, stop. Nothing has been written.
        string? again = LinuxBlockCatalog.KernelNameOfSource(current.Id);
        if (!string.Equals(again, kernel, StringComparison.Ordinal))
        {
            throw new DiskSafetyException(
                "The disk changed. Refresh the list and confirm the card again.");
        }

        LinuxRawStream stream = LinuxRawStream.Open(current.Id, writable: true, current.SizeBytes);
        return new LinuxDiskSession(stream, refreshPartitionTable: true);
    }

    private static string RequireWholeDisk(string deviceId)
    {
        string? node = LinuxBlockCatalog.KernelNameOfSource(deviceId);
        if (node is null || !string.Equals(LinuxBlockCatalog.DiskOf(node), node, StringComparison.Ordinal))
        {
            throw new DiskSafetyException("Opening the disk. This is not a whole disk.");
        }

        return node;
    }

    private void UnmountAll(string kernelName)
    {
        string mounts = File.ReadAllText(_mountsFile);
        IReadOnlyList<MountedVolume> volumes = LinuxBlockCatalog.MountsOnDisk(mounts, kernelName);
        if (volumes.Count == 0)
        {
            return;
        }

        string? udisks = Which("udisksctl");
        string? umount = Which("umount");
        foreach (MountedVolume volume in volumes)
        {
            UnmountOne(volume, udisks, umount);
        }
    }

    /// <summary>
    /// udisksctl first when it is installed, because a desktop often mounted
    /// the card through udisks. umount is the fallback. Either failure stops
    /// the write before the device is opened.
    /// </summary>
    private static void UnmountOne(MountedVolume volume, string? udisks, string? umount)
    {
        if (udisks is not null && Run(udisks, ["unmount", "-b", volume.Source]).Exit == 0)
        {
            return;
        }

        if (umount is null)
        {
            throw new IOException(
                "Could not unmount " + volume.MountPoint + ". umount was not found. Nothing was written.");
        }

        (int code, string error) = Run(umount, [volume.MountPoint]);
        if (code == 0 || error.Contains("not mounted", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        throw new IOException(
            "Could not unmount " + volume.MountPoint + ". Nothing was written. " + error.Trim());
    }

    private static (int Exit, string Error) Run(string file, string[] args)
    {
        var start = new ProcessStartInfo
        {
            FileName = file,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (string arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        using Process process = Process.Start(start)
            ?? throw new IOException("Could not start " + Path.GetFileName(file) + ".");
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(30_000))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // It exited as we killed it.
            }

            throw new IOException(
                "Could not unmount a partition. " + Path.GetFileName(file) + " did not finish. Nothing was written.");
        }

        _ = stdout.GetAwaiter().GetResult();
        return (process.ExitCode, stderr.GetAwaiter().GetResult());
    }

    private static string? Which(string name)
    {
        string? path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        foreach (string dir in path.Split(':', StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = Path.Combine(dir, name);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Holds the device open until the write is finished, then asks the kernel to re-read the partition table.</summary>
    private sealed class LinuxDiskSession : IDiskWriteSession
    {
        private readonly LinuxRawStream _stream;
        private readonly bool _refreshPartitionTable;
        private bool _disposed;

        public LinuxDiskSession(LinuxRawStream stream, bool refreshPartitionTable)
        {
            _stream = stream;
            _refreshPartitionTable = refreshPartitionTable;
            Stream = stream;
        }

        public Stream Stream { get; }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (Stream.CanWrite)
            {
                try
                {
                    Stream.Flush();
                }
                catch (IOException)
                {
                    // Still close. The caller already saw the write error.
                }
            }

            if (_refreshPartitionTable)
            {
                LinuxNative.TryRereadPartitions(_stream.Handle);
            }

            _stream.Dispose();
        }
    }
}
