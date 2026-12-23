using NinePSharp.Constants;
using NinePSharp.Namespaces.Tests.Support;
using Xunit;

namespace NinePSharp.Namespaces.Tests;

// Inferno's MREADONLY: a channel takes the read-only flag of the mount member it was reached
// through, and nothing reached that way is opened to change it, created in, or has its stat changed.
public sealed class ReadOnlyMountTests
{
    private const uint Directory = 0x800001ed;

    [Fact]
    public async Task AReadOnlyUnionMemberOpensOnlyToRead()
    {
        await using var f = new FileSyscallFixture();
        ResourceHandle tools = f.Resources.Directory("tools", "inner");
        f.Process.ProcessGroup.MountTable.Mount(tools, f.Process.Root.Current, MountFlags.After | MountFlags.ReadOnly);

        int read = await f.Calls.OpenAsync("/inner", new(NinePConstants.OREAD));
        Assert.Equal("tools", f.Process.Descriptors.Snapshot()[read].Handle.Resource.Identity.Device);
        foreach (byte mode in (byte[])[NinePConstants.OWRITE, NinePConstants.ORDWR, NinePConstants.OREAD | NinePConstants.OTRUNC, NinePConstants.OREAD | NinePConstants.ORCLOSE])
        {
            NamespaceException refused = await Assert.ThrowsAsync<NamespaceException>(() => f.Calls.OpenAsync("/inner", new(mode)).AsTask());
            Assert.Equal(NamespaceError.ReadOnlyMount, refused.Error);
        }

        // The member that is not read-only is written as before.
        Assert.Equal(3U, await f.Calls.WriteAsync(await f.Calls.OpenAsync("/file", new(NinePConstants.ORDWR)), "abc"u8.ToArray()));
    }

    [Fact]
    public async Task AFileReachedThroughAReadOnlyMountKeepsItsStat()
    {
        await using var stats = new FileStatFixture();
        FileSyscallFixture f = stats.Files;
        ResourceHandle tools = f.Resources.Directory("tools", "inner");
        f.Process.ProcessGroup.MountTable.Mount(tools, f.Process.Root.Current, MountFlags.After | MountFlags.ReadOnly);
        byte[] update = FileStatOperations.EncodeUpdate(ResourceWStat.Unchanged() with { Mode = NinePConstants.Mode0600 });

        NamespaceException refused = await Assert.ThrowsAsync<NamespaceException>(() => stats.Calls.WStatAsync("/inner", update).AsTask());
        Assert.Equal(NamespaceError.ReadOnlyMount, refused.Error);
        Assert.Empty(stats.Updates);
        await stats.Calls.WStatAsync("/file", update);
        Assert.Single(stats.Updates);
    }

    // The flag belongs to the way a file is reached, not to the file: the same directory reached
    // around the mount is written, and below the mount its subdirectories are read-only too.
    [Fact]
    public async Task ReadOnlyIsTheWayThroughTheMountNotTheFile()
    {
        await using var f = new FileSyscallFixture();
        await f.Calls.CreateAsync("/d", new(Directory, NinePConstants.OREAD));
        await f.Calls.CreateAsync("/d/sub", new(Directory, NinePConstants.OREAD));
        int mountPoint = await f.Calls.CreateAsync("/m", new(Directory, NinePConstants.OREAD));
        int source = await f.Calls.OpenAsync("/d", new(NinePConstants.OREAD));
        IReadOnlyList<DescriptorSlot> slots = f.Process.Descriptors.Snapshot();
        f.Process.ProcessGroup.MountTable.Mount(slots[source].Handle.Resource, slots[mountPoint].Handle.Resource, MountFlags.ReadOnly);

        NamespaceException below = await Assert.ThrowsAsync<NamespaceException>(() => f.Calls.CreateAsync("/m/sub/x", new(NinePConstants.Mode0600, NinePConstants.ORDWR)).AsTask());
        Assert.Equal(NamespaceError.ReadOnlyMount, below.Error);

        // createdir: the mount point itself has no member that creates.
        NamespaceException at = await Assert.ThrowsAsync<NamespaceException>(() => f.Calls.CreateAsync("/m/x", new(NinePConstants.Mode0600, NinePConstants.ORDWR)).AsTask());
        Assert.Equal(NamespaceError.CreateNotPermitted, at.Error);

        int around = await f.Calls.CreateAsync("/d/sub/x", new(NinePConstants.Mode0600, NinePConstants.ORDWR));
        Assert.Equal(1U, await f.Calls.WriteAsync(around, "x"u8.ToArray()));
        await Assert.ThrowsAsync<NamespaceException>(() => f.Calls.OpenAsync("/m/sub/x", new(NinePConstants.OWRITE)).AsTask());
        Assert.Equal("x"u8.ToArray(), (await f.Calls.ReadAsync(await f.Calls.OpenAsync("/m/sub/x", new(NinePConstants.OREAD)), 10)).ToArray());
    }

    // bindmount: a channel reached through a read-only mount binds read-only, its MCREATE dropped.
    [Fact]
    public async Task ABindOfAReadOnlyChannelIsReadOnly()
    {
        await using var f = new FileSyscallFixture();
        await f.Calls.CreateAsync("/d", new(Directory, NinePConstants.OREAD));
        int first = await f.Calls.CreateAsync("/m", new(Directory, NinePConstants.OREAD));
        int second = await f.Calls.CreateAsync("/n", new(Directory, NinePConstants.OREAD));
        int source = await f.Calls.OpenAsync("/d", new(NinePConstants.OREAD));
        IReadOnlyList<DescriptorSlot> slots = f.Process.Descriptors.Snapshot();
        MountTable mounts = f.Process.ProcessGroup.MountTable;
        mounts.Mount(slots[source].Handle.Resource, slots[first].Handle.Resource, MountFlags.ReadOnly);

        NamespaceWalkResult walked = await f.Local.WalkAsync(f.Process.Root, ["m"], CancellationToken.None);
        Assert.True(walked.Channel.ReadOnly);
        MountBinding bound = mounts.Mount(walked.Channel, slots[second].Handle.Resource, MountFlags.Create);
        Assert.Equal(MountFlags.ReadOnly, bound.Flags);
        MountBinding boundAsync = await mounts.MountAsync(walked.Channel, slots[second].Handle.Resource, MountFlags.Create);
        Assert.Equal(MountFlags.ReadOnly, boundAsync.Flags);
        NamespaceException refused = await Assert.ThrowsAsync<NamespaceException>(() => f.Calls.CreateAsync("/n/x", new(NinePConstants.Mode0600, NinePConstants.ORDWR)).AsTask());
        Assert.Equal(NamespaceError.CreateNotPermitted, refused.Error);
    }
}
