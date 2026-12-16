using System.Buffers;
using System.Text;
using NuttX.Typed.Interop;
using NativeDma = NuttX.Typed.Interop.NativeMemory;

namespace NuttX.Typed;

/// <summary>
/// Runtime Device Tree (DTB) validation, overlay, metadata, and device resolution facade.
/// </summary>
public static unsafe class DeviceTree
{
    public const int FingerprintLength = 32;

    public static string BoardName => Utf8PathHelper.PtrToStringUtf8OrEmpty(NativePlatform.BoardName());

    public static ulong SystemClockHz => NativePlatform.SystemClockHz();

    public static BootFlags BootFlags => (BootFlags)NativePlatform.GetBootFlags();

    public static int DeviceCount => checked((int)NativePlatform.DeviceCount());

    public static int AliasCount => checked((int)NativePlatform.AliasCount());

    public static bool TryGetExpectedFingerprint(Span<byte> destination)
    {
        if (destination.Length < FingerprintLength)
        {
            return false;
        }

        fixed (byte* ptr = destination)
        {
            return NativePlatform.ExpectedFingerprint(ptr).IsOk;
        }
    }

    public static byte[] GetExpectedFingerprint()
    {
        byte[] fp = new byte[FingerprintLength];
        fixed (byte* ptr = fp)
        {
            NativePlatform.ExpectedFingerprint(ptr).ThrowIfFailed("DeviceTree.GetExpectedFingerprint");
        }

        return fp;
    }

    public static bool IsValid(ReadOnlySpan<byte> dtb)
    {
        if (dtb.IsEmpty)
        {
            return false;
        }

        byte* expectedFp = stackalloc byte[FingerprintLength];
        if (NativePlatform.ExpectedFingerprint(expectedFp).IsFailed)
        {
            return false;
        }

        return IsValid(dtb, new ReadOnlySpan<byte>(expectedFp, FingerprintLength));
    }

    public static bool IsValid(ReadOnlySpan<byte> dtb, ReadOnlySpan<byte> expectedFingerprint)
    {
        if (expectedFingerprint.Length != FingerprintLength)
        {
            throw new ArgumentException(
                $"Expected fingerprint must be exactly {FingerprintLength} bytes.",
                nameof(expectedFingerprint));
        }

        if (dtb.IsEmpty)
        {
            return false;
        }

        fixed (byte* blobPtr = dtb)
        fixed (byte* fpPtr = expectedFingerprint)
        {
            return NativePlatform.DtbValid(blobPtr, (uint)dtb.Length, fpPtr) != 0;
        }
    }

    public static bool TryCheck(ReadOnlySpan<byte> dtb, out BootFlags bootFlags)
    {
        bootFlags = BootFlags.None;
        if (dtb.IsEmpty)
        {
            return false;
        }

        byte* expectedFp = stackalloc byte[FingerprintLength];
        if (NativePlatform.ExpectedFingerprint(expectedFp).IsFailed)
        {
            return false;
        }

        return TryCheck(dtb, new ReadOnlySpan<byte>(expectedFp, FingerprintLength), out bootFlags);
    }

    public static bool TryCheck(
        ReadOnlySpan<byte> dtb,
        ReadOnlySpan<byte> expectedFingerprint,
        out BootFlags bootFlags)
    {
        if (expectedFingerprint.Length != FingerprintLength)
        {
            throw new ArgumentException(
                $"Expected fingerprint must be exactly {FingerprintLength} bytes.",
                nameof(expectedFingerprint));
        }

        bootFlags = BootFlags.None;
        if (dtb.IsEmpty)
        {
            return false;
        }

        uint rawFlags = 0;
        fixed (byte* blobPtr = dtb)
        fixed (byte* fpPtr = expectedFingerprint)
        {
            byte ok = NativePlatform.DtbCheck(blobPtr, (uint)dtb.Length, fpPtr, &rawFlags);
            bootFlags = (BootFlags)rawFlags;
            return ok != 0;
        }
    }

    public static BootFlags Check(ReadOnlySpan<byte> dtb)
    {
        if (dtb.IsEmpty)
        {
            throw new OsException(
                OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Platform),
                "DeviceTree.Check");
        }

        byte* expectedFp = stackalloc byte[FingerprintLength];
        NativePlatform.ExpectedFingerprint(expectedFp).ThrowIfFailed("DeviceTree.Check");
        return Check(dtb, new ReadOnlySpan<byte>(expectedFp, FingerprintLength));
    }

    public static BootFlags Check(ReadOnlySpan<byte> dtb, ReadOnlySpan<byte> expectedFingerprint)
    {
        if (expectedFingerprint.Length != FingerprintLength)
        {
            throw new ArgumentException(
                $"Expected fingerprint must be exactly {FingerprintLength} bytes.",
                nameof(expectedFingerprint));
        }

        if (dtb.IsEmpty)
        {
            throw new OsException(
                OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Platform),
                "DeviceTree.Check");
        }

        if (!TryCheck(dtb, expectedFingerprint, out BootFlags flags))
        {
            throw new OsException(
                OsResult.FromError(OsStatusCode.ConfigConflict, OsErrorDomain.Platform, (uint)flags),
                "DeviceTree.Check");
        }

        return flags;
    }

    public static OsResult TryApplyOverlay(ReadOnlySpan<byte> dtb)
    {
        if (dtb.IsEmpty)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Platform);
        }

        fixed (byte* blobPtr = dtb)
        {
            return NativePlatform.ApplyDtb(blobPtr, (uint)dtb.Length);
        }
    }

    /// <summary>
    /// Maximum runtime overlay DTB blob size accepted by the firmware (<c>OS_PLATFORM_OVERLAY_MAX_BYTES</c>).
    /// </summary>
    public static uint OverlayMaxBytes => NativePlatform.OverlayMaxBytes();

    public static void ApplyOverlay(ReadOnlySpan<byte> dtb)
    {
        if (dtb.IsEmpty)
        {
            throw new OsException(
                OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Platform),
                "DeviceTree.ApplyOverlay");
        }

        OsResult res = TryApplyOverlay(dtb);
        if (res.IsFailed)
        {
            bool skipStaleDetail = res.Code is OsStatusCode.AlreadyExists
                or OsStatusCode.Busy
                or OsStatusCode.Unavailable
                or OsStatusCode.InvalidContext
                || (res.Code == OsStatusCode.InvalidArgument && (uint)dtb.Length > NativePlatform.OverlayMaxBytes());
            string? detail = skipStaleDetail ? null : GetLastOverlayError();
            throw new OsException(res, "DeviceTree.ApplyOverlay", string.IsNullOrEmpty(detail) ? null : detail);
        }
    }

    public static string GetLastBootError()
        => Utf8PathHelper.PtrToStringUtf8OrEmpty(NativePlatform.LastBootError());

    public static string GetLastOverlayError()
    {
        const int StackCap = 256;
        byte* stackBuf = stackalloc byte[StackCap];
        nuint fullLen = NativePlatform.LastOverlayError(stackBuf, StackCap);
        if (fullLen == 0)
        {
            return string.Empty;
        }

        if (fullLen < StackCap)
        {
            return Encoding.UTF8.GetString(new ReadOnlySpan<byte>(stackBuf, (int)fullLen));
        }

        int required = checked((int)fullLen + 1);
        byte[] rented = ArrayPool<byte>.Shared.Rent(required);
        try
        {
            fixed (byte* rentedPtr = rented)
            {
                nuint actualLen = NativePlatform.LastOverlayError(rentedPtr, (nuint)required);
                int copyLen = (int)Math.Min(actualLen, (nuint)(required - 1));
                return Encoding.UTF8.GetString(rented.AsSpan(0, copyLen));
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    public static ReadOnlySpan<byte> GetDefaultDtbBytes()
    {
        byte* blob = null;
        uint size = 0;
        OsResult res = NativePlatform.DefaultDtb(&blob, &size);
        if (res.IsFailed || blob == null || size == 0)
        {
            return ReadOnlySpan<byte>.Empty;
        }

        return new ReadOnlySpan<byte>(blob, checked((int)size));
    }

    public static DeviceDescriptor? GetChosenConsole()
    {
        NativeDeviceInfo info = default;
        OsResult res = NativePlatform.ChosenConsole(&info);
        return res.IsOk ? ToDescriptor(in info) : null;
    }

    public static bool TryGetDevice(int index, out DeviceDescriptor device)
    {
        device = default;
        if (index < 0)
        {
            return false;
        }

        NativeDeviceInfo info = default;
        OsResult res = NativePlatform.DeviceInfoAt((uint)index, &info);
        if (res.IsFailed)
        {
            return false;
        }

        device = ToDescriptor(in info);
        return true;
    }

    public static DeviceDescriptor GetDevice(int index)
    {
        if (!TryGetDevice(index, out DeviceDescriptor device))
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return device;
    }

    public static DeviceDescriptor? FindDevice(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.Length == 0 || name.IndexOf('\0') >= 0)
        {
            return null;
        }

        NativeDeviceInfo info = default;
        OsResult res = Utf8PathHelper.WithUtf8NullTerminated(
            name,
            ref info,
            static (byte* namePtr, ref NativeDeviceInfo outInfo) =>
            {
                fixed (NativeDeviceInfo* infoPtr = &outInfo)
                {
                    return NativePlatform.DeviceInfoFind(namePtr, infoPtr);
                }
            });

        return res.IsOk ? ToDescriptor(in info) : null;
    }

    public static DeviceDescriptor[] GetDevices()
    {
        uint count = NativePlatform.DeviceCount();
        if (count == 0)
        {
            return Array.Empty<DeviceDescriptor>();
        }

        var list = new List<DeviceDescriptor>((int)Math.Min(count, 128u));
        for (uint i = 0; i < count; i++)
        {
            if (TryGetDevice((int)i, out DeviceDescriptor dev))
            {
                list.Add(dev);
            }
        }

        return list.ToArray();
    }

    public static bool TryGetAlias(int index, out DeviceAliasInfo alias)
    {
        alias = default;
        if (index < 0)
        {
            return false;
        }

        NativeAliasEntry raw = default;
        if (NativePlatform.AliasAt((uint)index, &raw) == 0)
        {
            return false;
        }

        string? targetName = null;
        if (raw.Target != 0)
        {
            NativeDeviceInfo targetInfo = default;
            if (NativePlatform.DeviceInfoFromHandle(raw.Target, &targetInfo).IsOk)
            {
                targetName = Utf8PathHelper.PtrToStringUtf8(targetInfo.Name);
            }
        }

        alias = new DeviceAliasInfo(
            Alias: Utf8PathHelper.PtrToStringUtf8OrEmpty(raw.Alias),
            TargetName: targetName,
            Family: (OsFamilyKind)raw.Family,
            Optional: raw.Optional != 0,
            Compatible: Utf8PathHelper.PtrToStringUtf8(raw.Compatible));
        return true;
    }

    public static DeviceAliasInfo GetAlias(int index)
    {
        if (!TryGetAlias(index, out DeviceAliasInfo alias))
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return alias;
    }

    public static DeviceAliasInfo[] GetAliases()
    {
        uint count = NativePlatform.AliasCount();
        if (count == 0)
        {
            return Array.Empty<DeviceAliasInfo>();
        }

        var list = new List<DeviceAliasInfo>((int)Math.Min(count, 128u));
        for (uint i = 0; i < count; i++)
        {
            if (TryGetAlias((int)i, out DeviceAliasInfo alias))
            {
                list.Add(alias);
            }
        }

        return list.ToArray();
    }

    /// <summary>
    /// Returns the board memory windows, preferring the static boot-time Device Tree (DTB)
    /// window table (<c>os_platform_memory_windows</c>) and falling back to the runtime DMA
    /// topology if static platform windows are unavailable.
    /// Contrast with <see cref="MemoryManager.GetMemoryWindows"/>, which prefers the live
    /// runtime DMA memory topology.
    /// </summary>
    public static MemoryWindowInfo[] GetMemoryWindows()
    {
        uint count = 0;
        NativeMemoryWindow* windows = NativePlatform.MemoryWindows(&count);
        if (windows != null && count > 0)
        {
            return MemoryManager.ReadWindowArray(windows, count);
        }

        NativeMemoryTopology* topo = NativeDma.GetMemoryTopology();
        if (topo != null && topo->Windows != 0 && topo->WindowCount > 0)
        {
            return MemoryManager.ReadWindowArray((NativeMemoryWindow*)topo->Windows, topo->WindowCount);
        }

        return Array.Empty<MemoryWindowInfo>();
    }

    public static OsResult TryResolvePath(string path, OsFamilyKind expectedFamily, out DeviceDescriptor device)
    {
        device = default;
        if (!Utf8PathHelper.IsValidNonEmpty(path))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Platform);
        }

        var state = new ResolveState((uint)expectedFamily, optional: 0);
        OsResult res = Utf8PathHelper.WithUtf8NullTerminated(
            path,
            ref state,
            static (byte* pathPtr, ref ResolveState s) =>
            {
                nint devHandle = 0;
                OsResult r = NativePlatform.ResolvePath(pathPtr, s.ExpectedFamily, &devHandle);
                s.DevHandle = devHandle;
                return r;
            });

        if (res.IsFailed)
        {
            return res;
        }

        return DescriptorFromHandle(state.DevHandle, out device);
    }

    public static DeviceDescriptor ResolvePath(string path, OsFamilyKind expectedFamily)
    {
        ArgumentNullException.ThrowIfNull(path);
        TryResolvePath(path, expectedFamily, out DeviceDescriptor device)
            .ThrowIfFailed($"DeviceTree.ResolvePath({path})");
        return device;
    }

    public static OsResult TryResolveAlias(
        string alias,
        OsFamilyKind expectedFamily,
        out DeviceDescriptor device,
        bool optional = false)
    {
        device = default;
        if (!Utf8PathHelper.IsValidNonEmpty(alias))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Platform);
        }

        var state = new ResolveState((uint)expectedFamily, optional ? (byte)1 : (byte)0);
        OsResult res = Utf8PathHelper.WithUtf8NullTerminated(
            alias,
            ref state,
            static (byte* aliasPtr, ref ResolveState s) =>
            {
                nint devHandle = 0;
                OsResult r = NativePlatform.ResolveAlias(aliasPtr, s.Optional, s.ExpectedFamily, &devHandle);
                s.DevHandle = devHandle;
                return r;
            });

        if (res.IsFailed)
        {
            return res;
        }

        if (state.DevHandle == 0)
        {
            return OsResult.FromError(OsStatusCode.NotFound, OsErrorDomain.Platform);
        }

        return DescriptorFromHandle(state.DevHandle, out device);
    }

    public static DeviceDescriptor ResolveAlias(string alias, OsFamilyKind expectedFamily)
    {
        ArgumentNullException.ThrowIfNull(alias);
        TryResolveAlias(alias, expectedFamily, out DeviceDescriptor device, optional: false)
            .ThrowIfFailed($"DeviceTree.ResolveAlias({alias})");
        return device;
    }

    private static OsResult DescriptorFromHandle(nint devHandle, out DeviceDescriptor device)
    {
        device = default;
        NativeDeviceInfo info = default;
        OsResult infoRes = NativePlatform.DeviceInfoFromHandle(devHandle, &info);
        if (infoRes.IsFailed)
        {
            return infoRes;
        }

        device = ToDescriptor(in info);
        return OsResult.Ok;
    }

    private static DeviceDescriptor ToDescriptor(in NativeDeviceInfo info)
    {
        return new DeviceDescriptor(
            Utf8PathHelper.PtrToStringUtf8OrEmpty(info.Name),
            (OsFamilyKind)info.Family,
            (DeviceState)info.State,
            info.Handle);
    }

    private struct ResolveState(uint expectedFamily, byte optional)
    {
        public readonly uint ExpectedFamily = expectedFamily;
        public readonly byte Optional = optional;
        public nint DevHandle;
    }
}
