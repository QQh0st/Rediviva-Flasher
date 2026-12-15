// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Buffers.Binary;
using System.Net.Sockets;
using RedivivaFlasher.Core.Disk;

namespace RedivivaFlasher.Platform.Linux;

/// <summary>
/// The root side of one disk session. It lists disks itself and runs
/// <see cref="DiskSafety"/> on that listing. The removable flag and the
/// system-disk flag in the request are ignored, because the window could
/// have been wrong or stale. The confirm phrase and the large-disk checkbox
/// are checked by <see cref="DiskSafety"/>, which is also what a repair
/// (no phrase) goes through.
/// </summary>
internal static class DiskHelperServer
{
    internal static int Run(string[] args)
    {
        if (args.Length < 2 || args[0] != "--disk-helper" || args[1].Length == 0)
        {
            Console.Error.WriteLine("The disk helper needs the socket path.");
            return 2;
        }

        try
        {
            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            socket.Connect(new UnixDomainSocketEndPoint(args[1]));
            EnsurePeer(socket, LinuxElevation.ExpectedPeer(
                Environment.GetEnvironmentVariable("PKEXEC_UID"),
                LinuxNative.CurrentUserId()));
            using var stream = new NetworkStream(socket, ownsSocket: true);
            Serve(stream, new LinuxDiskBackend());
            return 0;
        }
        catch (Exception ex) when (ex is IOException or SocketException or DiskSafetyException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    /// <summary>
    /// Serves one connection. Tests pass a backend that records calls. The
    /// program passes <see cref="LinuxDiskBackend"/>, which checks again.
    /// </summary>
    internal static void Serve(Stream channel, IDiskBackend backend)
    {
        IDiskWriteSession? session = null;
        try
        {
            while (true)
            {
                byte[] request;
                try
                {
                    request = DiskChannel.Receive(channel);
                }
                catch (IOException ex) when (ex.Message.Contains("closed the connection", StringComparison.Ordinal))
                {
                    return;
                }

                DiskChannel.Op op = (DiskChannel.Op)request[0];
                ReadOnlySpan<byte> body = request.AsSpan(1);
                try
                {
                    switch (op)
                    {
                        case DiskChannel.Op.OpenRead:
                            session?.Dispose();
                            session = Open(backend, body, write: false);
                            ReplyLength(channel, session.Stream.Length);
                            break;
                        case DiskChannel.Op.OpenWrite:
                            session?.Dispose();
                            session = Open(backend, body, write: true);
                            ReplyLength(channel, session.Stream.Length);
                            break;
                        case DiskChannel.Op.Read:
                            ReplyRead(channel, Require(session), body);
                            break;
                        case DiskChannel.Op.Write:
                            WriteTo(Require(session), body);
                            DiskChannel.SendOk(channel, []);
                            break;
                        case DiskChannel.Op.Seek:
                            ReplySeek(channel, Require(session), body);
                            break;
                        case DiskChannel.Op.Flush:
                            Require(session).Flush();
                            DiskChannel.SendOk(channel, []);
                            break;
                        case DiskChannel.Op.Close:
                            session?.Dispose();
                            session = null;
                            DiskChannel.SendOk(channel, []);
                            return;
                        default:
                            DiskChannel.Op unexpected = op;
                            throw new IOException(
                                "The disk helper does not know command " + (byte)unexpected + ".");
                    }
                }
                catch (DiskSafetyException ex)
                {
                    session?.Dispose();
                    session = null;
                    DiskChannel.SendError(channel, DiskChannel.SafetyError, ex.Message);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
                {
                    DiskChannel.SendError(channel, DiskChannel.IoError, ex.Message);
                }
            }
        }
        finally
        {
            session?.Dispose();
        }
    }

    /// <summary>
    /// The connected peer has to be <paramref name="expectedUid"/>. For a
    /// pkexec helper that is the user who was asked for the password.
    /// </summary>
    internal static void EnsurePeer(Socket socket, uint expectedUid)
    {
        if (PeerUserId(socket) != expectedUid)
        {
            throw new IOException(
                "The disk helper refused a connection from a different user. Nothing was written.");
        }
    }

    internal static uint PeerUserId(Socket socket)
    {
        // struct ucred is pid, uid, gid. The fd has to stay valid for the call.
        bool added = false;
        try
        {
            socket.SafeHandle.DangerousAddRef(ref added);
            int fd = (int)socket.SafeHandle.DangerousGetHandle();
            return LinuxNative.PeerUserId(fd);
        }
        finally
        {
            if (added)
            {
                socket.SafeHandle.DangerousRelease();
            }
        }
    }

    private static IDiskWriteSession Open(IDiskBackend backend, ReadOnlySpan<byte> body, bool write)
    {
        string id = DiskChannel.ReadText(ref body);
        long size = DiskChannel.ReadLong(ref body);
        // These two flags are placeholders. RequireCurrent replaces them with
        // the disk the helper just listed. A request cannot mark the system
        // disk as removable.
        var confirmed = new DiskInfo
        {
            Id = id,
            Name = id,
            SizeBytes = size,
            IsRemovable = true,
            IsSystemDisk = false,
            IsFixed = false
        };

        if (!write)
        {
            DiskInfo read = LinuxBlockCatalog.RequireCurrent(backend.ListDisks(), confirmed, authorization: null);
            return backend.OpenForRead(read);
        }

        string typed = DiskChannel.ReadText(ref body);
        if (body.Length < 2)
        {
            throw new IOException("The disk helper received a short open.");
        }

        var authorization = new WriteAuthorization
        {
            DiskId = id,
            TypedName = typed,
            RequirePhrase = body[0] != 0,
            LargeDiskConfirmed = body[1] != 0
        };
        DiskInfo current = LinuxBlockCatalog.RequireCurrent(backend.ListDisks(), confirmed, authorization);
        return backend.OpenForWrite(current, authorization);
    }

    private static void ReplyLength(Stream channel, long length)
    {
        Span<byte> body = stackalloc byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(body, length);
        DiskChannel.SendOk(channel, body);
    }

    private static void ReplyRead(Stream channel, Stream disk, ReadOnlySpan<byte> body)
    {
        int count = DiskChannel.ReadInt(ref body);
        if (count < 0 || count > DiskChannel.MaxPayload - 16)
        {
            throw new IOException("The read is too large.");
        }

        var data = new byte[count];
        int actual = disk.Read(data, 0, count);
        var response = new byte[4 + actual];
        BinaryPrimitives.WriteInt32LittleEndian(response, actual);
        data.AsSpan(0, actual).CopyTo(response.AsSpan(4));
        DiskChannel.SendOk(channel, response);
    }

    private static void WriteTo(Stream disk, ReadOnlySpan<byte> body)
    {
        int count = DiskChannel.ReadInt(ref body);
        if (count < 0 || count != body.Length)
        {
            throw new IOException("The write frame is the wrong size.");
        }

        disk.Write(body[..count]);
    }

    private static void ReplySeek(Stream channel, Stream disk, ReadOnlySpan<byte> body)
    {
        long offset = DiskChannel.ReadLong(ref body);
        int origin = DiskChannel.ReadInt(ref body);
        SeekOrigin seek = origin switch
        {
            (int)SeekOrigin.Begin => SeekOrigin.Begin,
            (int)SeekOrigin.Current => SeekOrigin.Current,
            (int)SeekOrigin.End => SeekOrigin.End,
            _ => UnknownOrigin(origin)
        };
        long position = disk.Seek(offset, seek);
        Span<byte> response = stackalloc byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(response, position);
        DiskChannel.SendOk(channel, response);
    }

    private static SeekOrigin UnknownOrigin(int origin)
    {
        throw new IOException("The seek origin is not Begin, Current, or End (" + origin + ").");
    }

    private static Stream Require(IDiskWriteSession? session)
    {
        if (session is null)
        {
            throw new IOException("The disk is not open.");
        }

        return session.Stream;
    }
}
