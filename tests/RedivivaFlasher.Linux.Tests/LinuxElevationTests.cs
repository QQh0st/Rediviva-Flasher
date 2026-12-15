// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Net.Sockets;
using RedivivaFlasher.Core.Disk;
using RedivivaFlasher.Platform.Linux;

namespace RedivivaFlasher.Linux.Tests;

public class LinuxElevationTests
{
    [Fact]
    public void A_dismissed_password_prompt_is_a_cancel_and_writes_nothing()
    {
        Assert.Equal(
            "The password prompt was cancelled. Nothing was written.",
            LinuxElevation.ExplainFailure(126, "Error executing command as another user: Request dismissed"));
        Assert.Equal(
            "The password prompt was cancelled. Nothing was written.",
            LinuxElevation.ExplainFailure(126, ""));
    }

    [Fact]
    public void A_missing_polkit_agent_is_reported_on_its_own()
    {
        string message = LinuxElevation.ExplainFailure(
            127,
            "Error creating textual authentication agent: Error opening current controlling terminal");
        Assert.Contains("polkit authentication agent", message, StringComparison.Ordinal);
        Assert.Contains("Nothing was written.", message, StringComparison.Ordinal);

        string cookie = LinuxElevation.ExplainFailure(127, "Error executing command as another user: No session for cookie");
        Assert.Contains("polkit authentication agent", cookie, StringComparison.Ordinal);

        string setuid = LinuxElevation.ExplainFailure(127, "pkexec must be setuid root");
        Assert.Contains("Nothing was written.", setuid, StringComparison.Ordinal);
    }

    [Fact]
    public void A_refused_password_is_not_a_cancel()
    {
        Assert.Equal(
            "Authorization was refused. Nothing was written.",
            LinuxElevation.ExplainFailure(127, "Error executing command as another user: Not authorized"));
    }

    [Fact]
    public void A_missing_helper_program_is_reported_on_its_own()
    {
        Assert.Equal(
            "pkexec could not start the disk helper. Nothing was written.",
            LinuxElevation.ExplainFailure(127, "Error: No such file or directory"));
    }

    [Fact]
    public void Helper_arguments_use_the_appimage_when_one_is_running()
    {
        Assert.Equal(
            new[] { "/usr/bin/RedivivaFlasher", "--disk-helper", "/tmp/helper.sock" },
            LinuxElevation.HelperArguments("/usr/bin/RedivivaFlasher", null, "/tmp/helper.sock"));
        Assert.Equal(
            new[]
            {
                "/tmp/RedivivaFlasher-0.4.0-linux-x64.AppImage",
                "--appimage-extract-and-run",
                "--disk-helper",
                "/tmp/helper.sock"
            },
            LinuxElevation.HelperArguments(
                "/tmp/.mount/RedivivaFlasher",
                "/tmp/RedivivaFlasher-0.4.0-linux-x64.AppImage",
                "/tmp/helper.sock"));
    }

    [Fact]
    public void The_expected_peer_is_the_pkexec_user()
    {
        Assert.Equal(1000u, LinuxElevation.ExpectedPeer("1000", 0));
        Assert.Equal(0u, LinuxElevation.ExpectedPeer(null, 0));
        Assert.Equal(50u, LinuxElevation.ExpectedPeer("not-a-number", 50));
    }

    [Fact]
    public void The_helper_refuses_a_connection_from_a_different_user()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        string path = Path.Combine(Path.GetTempPath(), "rv-peer-" + Guid.NewGuid().ToString("N") + ".sock");
        using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(new UnixDomainSocketEndPoint(path));
        listener.Listen(1);
        using var client = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        client.Connect(new UnixDomainSocketEndPoint(path));
        using Socket accepted = listener.Accept();
        try
        {
            DiskHelperServer.EnsurePeer(accepted, LinuxNative.CurrentUserId());
            var rejected = Assert.Throws<IOException>(() => DiskHelperServer.EnsurePeer(accepted, 1));
            Assert.Contains("different user", rejected.Message, StringComparison.Ordinal);
            Assert.Contains("Nothing was written.", rejected.Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }
}

public class DiskHelperTests
{
    private const long CardBytes = 4096;

    [Fact]
    public void The_helper_does_not_open_a_disk_the_window_invented()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var backend = new ScriptedBackend(Card());
        var invented = new DiskInfo
        {
            Id = "/dev/disk/by-id/usb-Not-The-Card-0:0",
            Name = "Not The Card",
            SizeBytes = CardBytes,
            IsRemovable = true,
            IsSystemDisk = false,
            IsFixed = false
        };

        WithHelper(backend, stream =>
        {
            var ex = Assert.Throws<DiskSafetyException>(() =>
                HelperDiskSession.Attach(stream, process: null, directory: null, invented, Auth(invented)));
            Assert.Equal("Opening the disk. This disk is not removable.", ex.Message);
        });

        Assert.Empty(backend.Calls);
    }

    [Fact]
    public void The_helper_refuses_a_write_when_the_size_or_the_phrase_is_wrong()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        DiskInfo card = Card();
        var wrongSize = new DiskInfo
        {
            Id = card.Id,
            Name = card.Name,
            SizeBytes = card.SizeBytes + 512,
            IsRemovable = true,
            IsSystemDisk = false,
            IsFixed = false
        };

        var sizeBackend = new ScriptedBackend(card);
        WithHelper(sizeBackend, stream =>
        {
            var ex = Assert.Throws<DiskSafetyException>(() =>
                HelperDiskSession.Attach(stream, null, null, wrongSize, Auth(wrongSize)));
            Assert.Equal("The disk size changed. Refresh the list and confirm the card again.", ex.Message);
        });
        Assert.Empty(sizeBackend.Calls);

        var phraseBackend = new ScriptedBackend(card);
        var bad = new WriteAuthorization
        {
            DiskId = card.Id,
            TypedName = "no",
            RequirePhrase = true
        };
        WithHelper(phraseBackend, stream =>
        {
            var ex = Assert.Throws<DiskSafetyException>(() =>
                HelperDiskSession.Attach(stream, null, null, card, bad));
            Assert.Equal("Type the confirm phrase to erase this disk.", ex.Message);
        });
        Assert.Empty(phraseBackend.Calls);
    }

    [Fact]
    public void A_confirmed_write_round_trips_through_the_helper()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        DiskInfo card = Card();
        var backend = new ScriptedBackend(card);
        byte[] written = [0x11, 0x22, 0x33, 0x44];
        WithHelper(backend, stream =>
        {
            using HelperDiskSession session = HelperDiskSession.Attach(stream, null, null, card, Auth(card));
            Assert.True(session.Stream.CanWrite);
            Assert.Equal(CardBytes, session.Stream.Length);
            session.Stream.Write(written);
            session.Stream.Position = 0;
            var back = new byte[written.Length];
            int got = session.Stream.Read(back, 0, back.Length);
            Assert.Equal(written.Length, got);
            Assert.Equal(written, back);
        });

        Assert.Equal(["write:" + card.Id + ":" + DiskSafety.ConfirmPhrase], backend.Calls);
        Assert.Equal(written, backend.Media.ToArray()[..written.Length]);
    }

    [Fact]
    public void A_read_does_not_ask_for_the_confirm_phrase()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        DiskInfo card = Card();
        var backend = new ScriptedBackend(card);
        WithHelper(backend, stream =>
        {
            using HelperDiskSession session = HelperDiskSession.Attach(stream, null, null, card, authorization: null);
            Assert.False(session.Stream.CanWrite);
            Assert.Throws<IOException>(() => session.Stream.Write([1, 2, 3, 4]));
        });

        Assert.Equal(["read:" + card.Id], backend.Calls);
    }

    private static void WithHelper(ScriptedBackend backend, Action<Stream> client)
    {
        string dir = Path.Combine(Path.GetTempPath(), "rv-helper-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "helper.sock");
        using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(new UnixDomainSocketEndPoint(path));
        listener.Listen(1);

        Exception? serverError = null;
        Task server = Task.Run(() =>
        {
            try
            {
                using Socket accepted = listener.Accept();
                using var stream = new NetworkStream(accepted, ownsSocket: true);
                DiskHelperServer.Serve(stream, backend);
            }
            catch (Exception ex)
            {
                serverError = ex;
            }
        });

        using var clientSocket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        clientSocket.Connect(new UnixDomainSocketEndPoint(path));
        using var clientStream = new NetworkStream(clientSocket, ownsSocket: false);
        try
        {
            client(clientStream);
        }
        finally
        {
            clientStream.Dispose();
            clientSocket.Dispose();
            Assert.True(server.Wait(5_000), "The helper did not exit.");
            listener.Dispose();
            Directory.Delete(dir, recursive: true);
        }

        Assert.Null(serverError);
    }

    private static DiskInfo Card()
    {
        return new DiskInfo
        {
            Id = "/dev/disk/by-id/usb-Test_Reader-0:0",
            Name = "Test Reader",
            SizeBytes = CardBytes,
            IsRemovable = true,
            IsSystemDisk = false,
            IsFixed = false
        };
    }

    private static WriteAuthorization Auth(DiskInfo disk)
    {
        return new WriteAuthorization
        {
            DiskId = disk.Id,
            TypedName = DiskSafety.ConfirmPhrase,
            RequirePhrase = true
        };
    }

    private sealed class ScriptedBackend : IDiskBackend
    {
        public ScriptedBackend(DiskInfo card)
        {
            Card = card;
            Media = new MemoryStream(new byte[card.SizeBytes]);
        }

        public DiskInfo Card { get; }

        public MemoryStream Media { get; }

        public List<string> Calls { get; } = [];

        public bool IsSupported => true;

        public IReadOnlyList<DiskInfo> ListDisks()
        {
            return [Card];
        }

        public IDiskWriteSession OpenForRead(DiskInfo disk)
        {
            Calls.Add("read:" + disk.Id);
            return new Hold(Media);
        }

        public IDiskWriteSession OpenForWrite(DiskInfo disk, WriteAuthorization authorization)
        {
            Calls.Add("write:" + disk.Id + ":" + authorization.TypedName);
            return new Hold(Media);
        }

        private sealed class Hold : IDiskWriteSession
        {
            public Hold(Stream stream)
            {
                Stream = stream;
            }

            public Stream Stream { get; }

            public void Dispose()
            {
            }
        }
    }
}
