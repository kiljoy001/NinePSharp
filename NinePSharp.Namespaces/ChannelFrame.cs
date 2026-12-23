using NinePSharp.Constants;

namespace NinePSharp.Namespaces;

/// <summary>One visible location retained by a channel during path traversal.</summary>
/// <param name="Name">The visible path element.</param>
/// <param name="Handle">The selected resource.</param>
/// <param name="MountedFrom">The hidden mounted-upon resource, when this frame crossed a mount.</param>
/// <param name="Union">The ordered union visible at this location.</param>
/// <param name="ReadOnly">
/// Whether this location was reached through a read-only mount member, as Inferno's walk gives a
/// channel the flags of the last mount it crossed.
/// </param>
public sealed record ChannelFrame(
    string Name,
    ResourceHandle Handle,
    ResourceHandle? MountedFrom = null,
    IReadOnlyList<MountBinding>? Union = null,
    bool ReadOnly = false)
{
    /// <summary>The frame for a mount crossed here: the union's first member, and its flags.</summary>
    internal static ChannelFrame Crossed(string name, ResourceHandle mountedOn, IReadOnlyList<MountBinding> union)
        => new(name, union[0].Target, mountedOn, union, union[0].Flags.IsReadOnly());
}
