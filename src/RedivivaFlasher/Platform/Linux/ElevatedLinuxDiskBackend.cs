// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Buffers.Binary;
using System.Diagnostics;
using System.Net.Sockets;
using RedivivaFlasher.Core.Disk;

namespace RedivivaFlasher.Platform.Linux;

/// <summary>
/// The disk backend the window uses when it is not root. Listing reads sysfs
/// and needs no password. Opening a disk starts pkexec, which asks for the
/// password, then talks to that helper over a private socket.
/// </summary>
public sealed class ElevatedLinuxDiskBackend : IDiskBackend
{
    private readonly LinuxDiskBackend _listing = new();

    public bool IsSupported => true;

    public IReadOnlyList<DiskInfo> ListDisks()
    {
        return _listing.ListDisks();
    }

    public IDiskWriteSession OpenForRead(DiskInfo disk)
    {
        return HelperDiskSession.Start(disk, authorization: null);
    }

    public IDiskWriteSession OpenForWrite(DiskInfo disk, WriteAuthorization authorization)
    {
        return HelperDiskSession.Start(disk, authorization);
    }
}

/// <summary>
/// A stream whose bytes are the helper's disk stream. Dispose tells the
/// helper to flush, re-read the partition table, and exit.
/// </summary>
internal sealed class HelperDiskSession : IDiskWriteSession
{
    private readonly Stream _channel;
    private readonly Process? _process;
    private readonly string? _directory;
    private readonly bool _writable;
    private readonly long _length;
    private long _position;
    private bool _disposed;

    private HelperDiskSession(Stream channel, Process? process, string? directory, bool writable, long length)
    {
        _channel = channel;
        _process = process;
        _directory = directory;
        _writable = writable;
        _length = length;
        Stream = new Proxy(this);
    }

    public Stream Stream { get; }

    public void Dispose()
    {
        DisposeSession();
    }

    /// <summary>The window calls this. Tests call <see cref="Attach"/> on a socket they already opened.</summary>
    internal static HelperDiskSession Start(DiskInfo disk, WriteAuthorization? authorization)
    {
        string? pkexec = LinuxElevation.Find("pkexec");
        if (pkexec is null)
        {
            throw new IOException(
                "pkexec was not found. Install polkit so a card can be written. Nothing was written.");
        }

        string? executable = Environment.ProcessPath;
        if (string.IsNullOrEmpty(executable))
        {
            throw new IOException("The program path is not known, so pkexec cannot be started. Nothing was written.");
        }

        string directory = Path.Combine(
            Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") ?? Path.GetTempPath(),
            "rediviva-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        LinuxNative.MakePrivate(directory);
        string socketPath = Path.Combine(directory, "helper.sock");

        using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        Process? process = null;
        try
        {
            listener.Bind(new UnixDomainSocketEndPoint(socketPath));
            listener.Listen(1);

            string? appImage = Environment.GetEnvironmentVariable("APPIMAGE");
            if (!string.IsNullOrEmpty(appImage) && !File.Exists(appImage))
            {
                appImage = null;
            }

            var start = new ProcessStartInfo
            {
                FileName = pkexec,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            foreach (string arg in LinuxElevation.HelperArguments(executable, appImage, socketPath))
            {
                start.ArgumentList.Add(arg);
            }

            process = Process.Start(start)
                ?? throw new IOException("pkexec did not start. Nothing was written.");
            Task<string> stderr = process.StandardError.ReadToEndAsync();
            Socket accepted = AcceptRoot(listener, process, stderr);
            var channel = new NetworkStream(accepted, ownsSocket: true);
            try
            {
                return Attach(channel, process, directory, disk, authorization);
            }
            catch
            {
                channel.Dispose();
                throw;
            }
        }
        catch
        {
            Stop(process);
            TryDelete(directory);
            throw;
        }
    }

    /// <summary>Sends the open command on a channel the caller already connected.</summary>
    internal static HelperDiskSession Attach(
        Stream channel,
        Process? process,
        string? directory,
        DiskInfo disk,
        WriteAuthorization? authorization)
    {
        bool write = authorization is not null;
        using var payload = new MemoryStream();
        payload.WriteByte((byte)(write ? DiskChannel.Op.OpenWrite : DiskChannel.Op.OpenRead));
        DiskChannel.WriteText(payload, disk.Id);
        DiskChannel.WriteLong(payload, disk.SizeBytes);
        if (authorization is not null)
        {
            DiskChannel.WriteText(payload, authorization.TypedName);
            payload.WriteByte(authorization.RequirePhrase ? (byte)1 : (byte)0);
            payload.WriteByte(authorization.LargeDiskConfirmed ? (byte)1 : (byte)0);
        }

        DiskChannel.Send(channel, payload.ToArray());
        byte[] body = DiskChannel.ReadOk(channel);
        if (body.Length < 8)
        {
            throw new IOException("The disk helper did not report the disk size.");
        }

        long length = BinaryPrimitives.ReadInt64LittleEndian(body);
        return new HelperDiskSession(channel, process, directory, write, length);
    }

    private static Socket AcceptRoot(Socket listener, Process process, Task<string> stderr)
    {
        while (true)
        {
            if (process.HasExited)
            {
                throw new IOException(LinuxElevation.ExplainFailure(process.ExitCode, stderr.GetAwaiter().GetResult()));
            }

            if (!listener.Poll(100_000, SelectMode.SelectRead))
            {
                continue;
            }

            Socket accepted = listener.Accept();
            // pkexec's child is root. A connection from this user is not the
            // helper (another local program raced us to the socket). Ignore
            // it and keep waiting for the root process.
            try
            {
                if (DiskHelperServer.PeerUserId(accepted) == 0)
                {
                    return accepted;
                }
            }
            catch (SocketException)
            {
                // The other end went away. Wait for the real helper.
            }

            accepted.Dispose();
            if (process.HasExited)
            {
                throw new IOException(LinuxElevation.ExplainFailure(process.ExitCode, stderr.GetAwaiter().GetResult()));
            }
        }
    }

    private static void Stop(Process? process)
    {
        if (process is null)
        {
            return;
        }

        try
        {
            if (!process.WaitForExit(5_000))
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(2_000);
            }
        }
        catch (InvalidOperationException)
        {
            // It already exited.
        }
        finally
        {
            process.Dispose();
        }
    }

    private static void TryDelete(string? directory)
    {
        if (directory is null)
        {
            return;
        }

        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
            // The socket directory is under /tmp or the runtime dir. Leaving
            // it behind does not keep the disk open.
        }
    }

    private void DisposeSession()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            var close = new byte[] { (byte)DiskChannel.Op.Close };
            DiskChannel.Send(_channel, close);
            _ = DiskChannel.ReadOk(_channel);
        }
        catch (IOException)
        {
            // The helper is already gone. Still stop the process.
        }
        catch (DiskSafetyException)
        {
            // Close does not write. A safety error here is ignored so the
            // session can still be released.
        }
        finally
        {
            _channel.Dispose();
            Stop(_process);
            TryDelete(_directory);
        }
    }

    private sealed class Proxy : Stream
    {
        private readonly HelperDiskSession _owner;

        public Proxy(HelperDiskSession owner)
        {
            _owner = owner;
        }

        public override bool CanRead => true;

        public override bool CanSeek => true;

        public override bool CanWrite => _owner._writable;

        public override long Length => _owner._length;

        public override long Position
        {
            get => _owner._position;
            set => _owner._position = Seek(value, SeekOrigin.Begin);
        }

        public override void Flush()
        {
            if (!_owner._writable)
            {
                return;
            }

            DiskChannel.Send(_owner._channel, [(byte)DiskChannel.Op.Flush]);
            _ = DiskChannel.ReadOk(_owner._channel);
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            using var payload = new MemoryStream();
            payload.WriteByte((byte)DiskChannel.Op.Read);
            DiskChannel.WriteInt(payload, count);
            DiskChannel.Send(_owner._channel, payload.ToArray());
            byte[] body = DiskChannel.ReadOk(_owner._channel);
            if (body.Length < 4)
            {
                throw new IOException("The disk helper sent a short read.");
            }

            int actual = BinaryPrimitives.ReadInt32LittleEndian(body);
            if (actual < 0 || actual > count || actual > body.Length - 4)
            {
                throw new IOException("The disk helper sent a read of the wrong size.");
            }

            body.AsSpan(4, actual).CopyTo(buffer.AsSpan(offset, actual));
            _owner._position += actual;
            return actual;
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (!_owner._writable)
            {
                throw new IOException("Writing the disk. This handle was opened for reading.");
            }

            if (count == 0)
            {
                return;
            }

            using var payload = new MemoryStream();
            payload.WriteByte((byte)DiskChannel.Op.Write);
            DiskChannel.WriteInt(payload, count);
            payload.Write(buffer, offset, count);
            DiskChannel.Send(_owner._channel, payload.ToArray());
            _ = DiskChannel.ReadOk(_owner._channel);
            _owner._position += count;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            using var payload = new MemoryStream();
            payload.WriteByte((byte)DiskChannel.Op.Seek);
            DiskChannel.WriteLong(payload, offset);
            DiskChannel.WriteInt(payload, (int)origin);
            DiskChannel.Send(_owner._channel, payload.ToArray());
            byte[] body = DiskChannel.ReadOk(_owner._channel);
            if (body.Length < 8)
            {
                throw new IOException("The disk helper sent a short seek.");
            }

            _owner._position = BinaryPrimitives.ReadInt64LittleEndian(body);
            return _owner._position;
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException("The disk size cannot be changed.");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _owner.DisposeSession();
            }

            base.Dispose(disposing);
        }
    }
}
