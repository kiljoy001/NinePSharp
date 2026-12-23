using NinePSharp.Constants;
using NinePSharp.Namespaces.Tests.Support;
using Xunit;

namespace NinePSharp.Namespaces.Tests;

public sealed class VirtualProcessUnitTests
{
    [Fact]
    public void ProcessGroupReplacementAndSnapshotValidateState()
    {
        var resources = new MemoryResources();
        ResourceHandle root = resources.Directory("root");
        var table = new VProcessTable();
        VProcess process = table.CreateInitial(new NamespaceNavigator(new MountTable(), resources).Attach(root));
        Assert.Throws<ArgumentNullException>(() => process.ReplaceProcessGroup(null!));
        Assert.Equal(new[] { process.Id }, table.Snapshot().Select(item => item.Id));
    }

    [Fact]
    public void ProcessAndGroupRejectInvalidConstruction()
    {
        NamespaceChannel root = Root();
        var group = new VProcessGroup(1);

        Assert.Throws<ArgumentOutOfRangeException>(() => new VProcessGroup(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new VProcess(0, null, group, root, root));
        Assert.Throws<ArgumentNullException>(() => new VProcess(1, null, null!, root, root));
        Assert.Throws<ArgumentNullException>(() => new VProcess(1, null, group, null!, root));
        Assert.Throws<ArgumentNullException>(() => new VProcess(1, null, group, root, null!));
    }

    [Fact]
    public void ProcessTableValidatesLookupsForkModesAndInitialRoot()
    {
        var table = new VProcessTable();

        Assert.Throws<ArgumentNullException>(() => table.CreateInitial(null!));
        Assert.Throws<KeyNotFoundException>(() => table.Get(99));
        Assert.Throws<KeyNotFoundException>(() => table.Fork(99, NamespaceForkMode.Share));
        VProcess parent = table.CreateInitial(Root());
        Assert.Equal(1, parent.Id);
        Assert.Throws<ArgumentOutOfRangeException>(() => table.Fork(parent.Id, (NamespaceForkMode)99));
        VProcess child = table.Fork(parent.Id, NamespaceForkMode.Share);
        Assert.Same(parent, table.Get(parent.Id));
        Assert.Same(child, table.Get(child.Id));

        VProcess restricted = table.Fork(parent.Id, NamespaceForkMode.Copy, noMounts: true);
        Assert.True(restricted.ProcessGroup.MountTable.MountsDisabled);
        Assert.False(parent.ProcessGroup.MountTable.MountsDisabled);

        VProcessGroup originalGroup = parent.ProcessGroup;
        VProcess copied = table.RforkNamespace(parent.Id, NamespaceForkMode.Copy);
        Assert.NotSame(originalGroup, copied.ProcessGroup);
        Assert.Equal(parent.Id, copied.Id);
        VProcessGroup copiedGroup = copied.ProcessGroup;
        VProcess empty = table.RforkNamespace(parent.Id, NamespaceForkMode.Empty, noMounts: true);
        Assert.NotSame(copiedGroup, empty.ProcessGroup);
        Assert.Empty(empty.ProcessGroup.MountTable.Snapshot().MountHeads);
        Assert.True(empty.ProcessGroup.MountTable.MountsDisabled);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void ResourceIdentityRejectsInvalidProvider(string? provider)
        => Assert.ThrowsAny<ArgumentException>(() => new ResourceIdentity(provider!, "device", 1));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void ResourceIdentityRejectsInvalidDevice(string? device)
        => Assert.ThrowsAny<ArgumentException>(() => new ResourceIdentity("provider", device!, 1));

    [Fact]
    public void ChangeDirectoryClonesTheChannelAndRejectsNull()
    {
        NamespaceChannel root = Root();
        var process = new VProcess(1, null, new VProcessGroup(1), root, root);
        NamespaceChannel directory = NamespaceChannel.Restore(
            new[]
            {
                root.Frames[0],
                new ChannelFrame("child", Directory("child", 2)),
            });

        process.ChangeDirectory(directory);

        Assert.NotSame(directory, process.CurrentDirectory);
        Assert.Equal(new[] { "child" }, process.CurrentDirectory.VisiblePath);
        Assert.Throws<ArgumentNullException>(() => process.ChangeDirectory(null!));
    }

    [Fact]
    public void ChangeRootClonesTheChannelLeavesTheDirectoryAndRejectsNull()
    {
        NamespaceChannel root = Root();
        var process = new VProcess(1, null, new VProcessGroup(1), root, root);
        NamespaceChannel newRoot = NamespaceChannel.Restore(new[] { new ChannelFrame("/", Directory("child", 2)) });

        process.ChangeRoot(newRoot);

        Assert.NotSame(newRoot, process.Root);
        Assert.Equal(new ResourceIdentity("test", "child", 2), process.Root.Frames[^1].Handle.Identity);
        Assert.Equal(new ResourceIdentity("test", "root", 1), process.CurrentDirectory.Frames[^1].Handle.Identity);
        Assert.Throws<ArgumentNullException>(() => process.ChangeRoot(null!));
    }

    [Fact]
    public void ChangeRootOfATerminatedProcessIsRefused()
    {
        var table = new VProcessTable();
        VProcess process = table.CreateInitial(Root());
        table.Terminate(process.Id);
        Assert.Equal(NamespaceError.NamespaceClosed, Assert.Throws<NamespaceException>(() => process.ChangeRoot(Root())).Error);
    }

    private static NamespaceChannel Root()
        => NamespaceChannel.Restore(new[] { new ChannelFrame("/", Directory("root", 1)) });

    private static ResourceHandle Directory(string device, ulong path)
        => new(new ResourceIdentity("test", device, path), QidType.QTDIR);
}
