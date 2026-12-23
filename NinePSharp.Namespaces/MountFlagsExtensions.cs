namespace NinePSharp.Namespaces;

internal static class MountFlagsExtensions
{
    internal const MountFlags OrderMask = MountFlags.Before | MountFlags.After;
    internal const MountFlags All = OrderMask | MountFlags.Create | MountFlags.ReadOnly | MountFlags.Cache;

    internal static MountFlags Order(this MountFlags flags) => flags & OrderMask;

    internal static bool IsReadOnly(this MountFlags flags) => (flags & MountFlags.ReadOnly) != 0;

    // createdir: a member creates only when it permits creation and is not read-only.
    internal static bool Creates(this MountFlags flags) => (flags & (MountFlags.Create | MountFlags.ReadOnly)) == MountFlags.Create;
}
