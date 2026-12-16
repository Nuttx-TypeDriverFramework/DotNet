using System.Buffers;
using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

public enum BlockMediaKind : uint
{
    Unknown = 0u,
    Sdsc = 1u,
    Sdhc = 2u,
    Sdxc = 3u,
    Emmc = 4u,
    Other = 5u
}

[Flags]
public enum BlockFlags : uint
{
    None = 0u,
    Removable = 1u << 0,
    MediaPresent = 1u << 1,
    ReadOnly = 1u << 2,
    SupportsTrim = 1u << 3,
    VfsMounted = 1u << 4
}

[Flags]
public enum BlockEventMask : uint
{
    None = 0u,
    MediaInserted = 1u << 0,
    MediaRemoved = 1u << 1,
    IoError = 1u << 2,
    All = MediaInserted | MediaRemoved | IoError
}

/// <summary>
/// Immutable block device geometry and media identity snapshot mirroring C <c>os_block_info</c>.
/// </summary>
public readonly record struct BlockInfo(
    ulong SectorCount,
    uint SectorBytes,
    uint OptimalIoSectors,
    uint BusHz,
    uint MediaGeneration,
    BlockFlags Flags,
    BlockMediaKind MediaKind,
    byte BusWidth,
    byte ManufacturerId,
    string ProductName)
{
    public ulong TotalBytes => SectorCount * SectorBytes;

    internal static unsafe BlockInfo FromNative(in NativeBlockInfo raw)
    {
        fixed (byte* namePtr = raw.ProductName)
        {
            return new BlockInfo(
                raw.SectorCount,
                raw.SectorBytes,
                raw.OptimalIoSectors,
                raw.BusHz,
                raw.MediaGeneration,
                (BlockFlags)raw.Flags,
                (BlockMediaKind)raw.MediaKind,
                raw.BusWidth,
                raw.ManufacturerId,
                NativeStringHelper.DecodeFixedUtf8(namePtr, 8));
        }
    }
}

/// <summary>
/// Exact 40-byte blittable runtime block device telemetry snapshot mirroring C <c>os_block_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct BlockState : IEquatable<BlockState>
{
    public readonly ulong ReadSectors;
    public readonly ulong WriteSectors;
    public readonly ulong TrimSectors;
    public readonly uint ErrorCount;
    public readonly uint MediaGeneration;
    private readonly byte _mediaStale;
    private readonly byte _readOnly;
    private readonly byte _vfsMounted;

    public bool MediaStale => _mediaStale != 0;

    public bool ReadOnly => _readOnly != 0;

    public bool VfsMounted => _vfsMounted != 0;

    public bool Equals(BlockState other)
        => ReadSectors == other.ReadSectors
           && WriteSectors == other.WriteSectors
           && TrimSectors == other.TrimSectors
           && ErrorCount == other.ErrorCount
           && MediaGeneration == other.MediaGeneration
           && _mediaStale == other._mediaStale
           && _readOnly == other._readOnly
           && _vfsMounted == other._vfsMounted;

    public override bool Equals(object? obj) => obj is BlockState other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(
            ReadSectors,
            WriteSectors,
            TrimSectors,
            ErrorCount,
            MediaGeneration,
            _mediaStale,
            _readOnly,
            _vfsMounted);

    public static bool operator ==(BlockState left, BlockState right) => left.Equals(right);

    public static bool operator !=(BlockState left, BlockState right) => !left.Equals(right);

    public override string ToString()
        => $"BlockState(Read={ReadSectors}, Write={WriteSectors}, Trim={TrimSectors}, Gen={MediaGeneration}, Stale={MediaStale}, Errors={ErrorCount})";
}

/// <summary>
/// Immutable media presence snapshot mirroring C <c>os_block_media_state</c>,
/// returned when binding a block media watch to an <see cref="OsWaitset"/>.
/// </summary>
public readonly record struct BlockMediaState(
    bool Present,
    bool Removable,
    bool VfsMounted,
    string? VfsPath)
{
    internal static BlockMediaState FromNative(in NativeBlockMediaState raw)
        => new(
            raw.Present != 0,
            raw.Removable != 0,
            raw.VfsMounted != 0,
            Utf8PathHelper.PtrToStringUtf8(raw.VfsPath));
}

/// <summary>
/// Immutable snapshot of a block automount slot mirroring C <c>os_block_automount_info</c>.
/// </summary>
public readonly record struct BlockAutomountInfo(
    string DevPath,
    string MountPoint,
    bool Running,
    bool Present,
    bool Mounted,
    bool Suspended,
    uint InsertCount,
    uint RemoveCount,
    uint MountOkCount,
    uint MountFailCount,
    int LastMountErrno);

/// <summary>
/// Managed wrapper for a NuttX Typed Block Storage Device (<c>os_block</c>),
/// such as SD/SDHC/SDXC cards or eMMC devices.
/// For media insert/remove and I/O error notifications, bind this device (or watch a path/descriptor)
/// via <see cref="OsWaitset"/>.
/// </summary>
public sealed unsafe class BlockDevice : TypedDeviceBase
{
    private uint _cachedSectorBytes;

    private BlockDevice(uint handle)
        : base(handle)
    {
        NativeBlockInfo rawInfo = default;
        OsResult res = NativeBlock.GetInfo(handle, &rawInfo);
        if (res.IsOk && rawInfo.SectorBytes != 0u)
        {
            Volatile.Write(ref _cachedSectorBytes, rawInfo.SectorBytes);
        }
    }

    public static OsResult TryOpen(string path, out BlockDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Storage,
            &NativeBlock.OpenPath,
            &NativeBlock.Close,
            static h => new BlockDevice(h),
            out device);

    public static BlockDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Storage,
            &NativeBlock.OpenPath,
            &NativeBlock.Close,
            static h => new BlockDevice(h));

    public static OsResult TryOpenAlias(string alias, out BlockDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Storage,
            &NativeBlock.Open,
            &NativeBlock.Close,
            static h => new BlockDevice(h),
            out device);

    public static BlockDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Storage,
            &NativeBlock.Open,
            &NativeBlock.Close,
            static h => new BlockDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out BlockDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.Block,
            OsErrorDomain.Storage,
            &NativeBlock.OpenDevice,
            &NativeBlock.Close,
            static h => new BlockDevice(h),
            out device);

    public static BlockDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.Block,
            OsErrorDomain.Storage,
            &NativeBlock.OpenDevice,
            &NativeBlock.Close,
            static h => new BlockDevice(h));

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Storage, &NativeBlock.Abort);

    public void Abort()
        => AbortNative(&NativeBlock.Abort, "BlockDevice.Abort");

    public OsResult TryGetInfo(out BlockInfo info)
    {
        OsResult res = TryQueryNative(OsErrorDomain.Storage, &NativeBlock.GetInfo, out NativeBlockInfo raw);
        if (res.IsOk)
        {
            info = BlockInfo.FromNative(in raw);
            if (info.SectorBytes != 0u)
            {
                Volatile.Write(ref _cachedSectorBytes, info.SectorBytes);
            }
        }
        else
        {
            info = default;
        }

        return res;
    }

    public BlockInfo GetInfo()
    {
        _ = GetHandleOrThrow();
        TryGetInfo(out BlockInfo info).ThrowIfFailed("BlockDevice.GetInfo");
        return info;
    }

    public OsResult TryGetState(out BlockState state)
        => TryQueryNative(OsErrorDomain.Storage, &NativeBlock.GetState, out state);

    public BlockState GetState()
        => QueryNative<BlockState>(&NativeBlock.GetState, "BlockDevice.GetState");

    public OsResult TryRead(ulong startLba, Span<byte> destination, uint sectorCount, OsDeadline deadline)
        => TryTransferSectors(startLba, destination, sectorCount, deadline, &NativeBlock.Read);

    public OsResult TryRead(ulong startLba, Span<byte> destination, uint sectorCount)
        => TryRead(startLba, destination, sectorCount, OsDeadline.Infinite);

    public void Read(ulong startLba, Span<byte> destination, uint sectorCount, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryRead(startLba, destination, sectorCount, deadline).ThrowIfFailed("BlockDevice.Read");
    }

    public void Read(ulong startLba, Span<byte> destination, uint sectorCount)
        => Read(startLba, destination, sectorCount, OsDeadline.Infinite);

    public OsResult TryRead(ulong startLba, Span<byte> destination, OsDeadline deadline)
        => TryTransferSectors(startLba, destination, explicitSectorCount: null, deadline, &NativeBlock.Read);

    public OsResult TryRead(ulong startLba, Span<byte> destination)
        => TryRead(startLba, destination, OsDeadline.Infinite);

    public void Read(ulong startLba, Span<byte> destination, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryRead(startLba, destination, deadline).ThrowIfFailed("BlockDevice.Read");
    }

    public void Read(ulong startLba, Span<byte> destination) => Read(startLba, destination, OsDeadline.Infinite);

    public OsResult TryWrite(ulong startLba, ReadOnlySpan<byte> data, uint sectorCount, OsDeadline deadline)
        => TryTransferSectors(startLba, data, sectorCount, deadline, &NativeBlock.Write);

    public OsResult TryWrite(ulong startLba, ReadOnlySpan<byte> data, uint sectorCount)
        => TryWrite(startLba, data, sectorCount, OsDeadline.Infinite);

    public void Write(ulong startLba, ReadOnlySpan<byte> data, uint sectorCount, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryWrite(startLba, data, sectorCount, deadline).ThrowIfFailed("BlockDevice.Write");
    }

    public void Write(ulong startLba, ReadOnlySpan<byte> data, uint sectorCount)
        => Write(startLba, data, sectorCount, OsDeadline.Infinite);

    public OsResult TryWrite(ulong startLba, ReadOnlySpan<byte> data, OsDeadline deadline)
        => TryTransferSectors(startLba, data, explicitSectorCount: null, deadline, &NativeBlock.Write);

    public OsResult TryWrite(ulong startLba, ReadOnlySpan<byte> data)
        => TryWrite(startLba, data, OsDeadline.Infinite);

    public void Write(ulong startLba, ReadOnlySpan<byte> data, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryWrite(startLba, data, deadline).ThrowIfFailed("BlockDevice.Write");
    }

    public void Write(ulong startLba, ReadOnlySpan<byte> data) => Write(startLba, data, OsDeadline.Infinite);

    public OsResult TrySync(OsDeadline deadline)
        => TryInvokeWithDeadline(OsErrorDomain.Storage, &NativeBlock.Sync, deadline);

    public OsResult TrySync() => TrySync(OsDeadline.Infinite);

    public void Sync(OsDeadline deadline)
        => InvokeWithDeadline(&NativeBlock.Sync, deadline, "BlockDevice.Sync");

    public void Sync() => Sync(OsDeadline.Infinite);

    public OsResult TryTrim(ulong startLba, ulong sectorCount, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Storage);
        }

        return NativeBlock.Trim(handle, startLba, sectorCount, deadline);
    }

    public OsResult TryTrim(ulong startLba, ulong sectorCount)
        => TryTrim(startLba, sectorCount, OsDeadline.Infinite);

    public void Trim(ulong startLba, ulong sectorCount, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryTrim(startLba, sectorCount, deadline).ThrowIfFailed("BlockDevice.Trim");
    }

    public void Trim(ulong startLba, ulong sectorCount) => Trim(startLba, sectorCount, OsDeadline.Infinite);

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeBlock.Close(handle, deadline);

    private OsResult TryTransferSectors(
        ulong startLba,
        ReadOnlySpan<byte> buffer,
        uint? explicitSectorCount,
        OsDeadline deadline,
        delegate*<uint, ulong, byte*, uint, OsDeadline, OsResult> nativeTransfer)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Storage);
        }

        if ((explicitSectorCount.HasValue && explicitSectorCount.Value == 0u)
            || (!explicitSectorCount.HasValue && buffer.IsEmpty))
        {
            return nativeTransfer(handle, startLba, null, 0u, deadline);
        }

        OsResult secRes = TryResolveSectorBytes(handle, out uint sectorBytes);
        if (secRes.IsFailed)
        {
            return secRes;
        }

        uint sectorCount;
        if (explicitSectorCount.HasValue)
        {
            sectorCount = explicitSectorCount.Value;
            ulong requiredBytes = (ulong)sectorCount * sectorBytes;
            if ((ulong)buffer.Length < requiredBytes)
            {
                return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Storage);
            }
        }
        else
        {
            uint len = (uint)buffer.Length;
            if (len % sectorBytes != 0u)
            {
                return OsResult.FromError(OsStatusCode.AlignmentError, OsErrorDomain.Storage);
            }

            sectorCount = len / sectorBytes;
        }

        fixed (byte* bufPtr = buffer)
        {
            return nativeTransfer(handle, startLba, bufPtr, sectorCount, deadline);
        }
    }

    private OsResult TryResolveSectorBytes(uint handle, out uint sectorBytes)
    {
        uint cached = Volatile.Read(ref _cachedSectorBytes);
        if (cached != 0u)
        {
            sectorBytes = cached;
            return OsResult.Ok;
        }

        NativeBlockInfo rawInfo = default;
        OsResult res = NativeBlock.GetInfo(handle, &rawInfo);
        if (!res.IsOk)
        {
            sectorBytes = 0u;
            return res;
        }

        if (rawInfo.SectorBytes != 0u)
        {
            Volatile.Write(ref _cachedSectorBytes, rawInfo.SectorBytes);
            sectorBytes = rawInfo.SectorBytes;
            return OsResult.Ok;
        }

        sectorBytes = 0u;
        BlockState state = default;
        if (NativeBlock.GetState(handle, &state).IsOk && state.MediaStale)
        {
            return OsResult.FromError(OsStatusCode.MediaChanged, OsErrorDomain.Storage);
        }

        return OsResult.FromError(OsStatusCode.NoMedia, OsErrorDomain.Storage);
    }
}

/// <summary>
/// Hot-plug VFS automount control and status facade wrapping C <c>os_block_automount_*</c>.
/// </summary>
public static unsafe class BlockAutomount
{
    private const int StackStringCap = 64;

    public static int Count => checked((int)NativeBlock.AutomountCount());

    public static OsResult TryStart(string path, string mountPoint, string fsType)
    {
        if (!Utf8PathHelper.IsValidNonEmpty(mountPoint) || !Utf8PathHelper.IsValidNonEmpty(fsType))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Storage);
        }

        var state = (MountPoint: mountPoint, FsType: fsType);
        return Utf8PathHelper.TryWithDevicePath(
            path,
            OsErrorDomain.Storage,
            ref state,
            static (byte* pathPtr, ref (string MountPoint, string FsType) s) =>
            {
                nint pathAddr = (nint)pathPtr;
                return Utf8PathHelper.WithUtf8NullTerminated(
                    s.MountPoint,
                    (pathAddr, s.FsType),
                    static (byte* mountPtr, (nint PathAddr, string FsType) inner) =>
                    {
                        nint mountAddr = (nint)mountPtr;
                        return Utf8PathHelper.WithUtf8NullTerminated(
                            inner.FsType,
                            (inner.PathAddr, mountAddr),
                            static (byte* fsPtr, (nint PathAddr, nint MountAddr) args) =>
                                NativeBlock.AutomountStartPath(
                                    (byte*)args.PathAddr,
                                    (byte*)args.MountAddr,
                                    fsPtr));
                    });
            });
    }

    public static void Start(string path, string mountPoint, string fsType)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(mountPoint);
        ArgumentNullException.ThrowIfNull(fsType);
        TryStart(path, mountPoint, fsType).ThrowIfFailed($"BlockAutomount.Start({path}, {mountPoint})");
    }

    public static OsResult TryStartAlias(string alias, string mountPoint, string fsType, bool optional = false)
    {
        if (!Utf8PathHelper.IsValidNonEmpty(mountPoint) || !Utf8PathHelper.IsValidNonEmpty(fsType))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Storage);
        }

        var state = (MountPoint: mountPoint, FsType: fsType);
        return Utf8PathHelper.WithNativeAlias(
            alias,
            optional,
            OsErrorDomain.Storage,
            ref state,
            static (NativeAlias* nativeAlias, ref (string MountPoint, string FsType) s) =>
            {
                nint aliasAddr = (nint)nativeAlias;
                return Utf8PathHelper.WithUtf8NullTerminated(
                    s.MountPoint,
                    (aliasAddr, s.FsType),
                    static (byte* mountPtr, (nint AliasAddr, string FsType) inner) =>
                    {
                        nint mountAddr = (nint)mountPtr;
                        return Utf8PathHelper.WithUtf8NullTerminated(
                            inner.FsType,
                            (inner.AliasAddr, mountAddr),
                            static (byte* fsPtr, (nint AliasAddr, nint MountAddr) args) =>
                                NativeBlock.AutomountStart(
                                    (NativeAlias*)args.AliasAddr,
                                    (byte*)args.MountAddr,
                                    fsPtr));
                    });
            });
    }

    public static void StartAlias(string alias, string mountPoint, string fsType)
    {
        ArgumentNullException.ThrowIfNull(alias);
        ArgumentNullException.ThrowIfNull(mountPoint);
        ArgumentNullException.ThrowIfNull(fsType);
        TryStartAlias(alias, mountPoint, fsType, optional: false)
            .ThrowIfFailed($"BlockAutomount.StartAlias({alias}, {mountPoint})");
    }

    public static OsResult TryStop(string path)
        => Utf8PathHelper.TryWithDevicePath(path, OsErrorDomain.Storage, &NativeBlock.AutomountStopPath);

    public static void Stop(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        TryStop(path).ThrowIfFailed($"BlockAutomount.Stop({path})");
    }

    public static OsResult TryStopAlias(string alias, bool optional = false)
        => Utf8PathHelper.WithNativeAlias(
            alias,
            optional,
            OsErrorDomain.Storage,
            &NativeBlock.AutomountStopAlias);

    public static void StopAlias(string alias)
    {
        ArgumentNullException.ThrowIfNull(alias);
        TryStopAlias(alias, optional: false).ThrowIfFailed($"BlockAutomount.StopAlias({alias})");
    }

    public static OsResult TryStopAll() => NativeBlock.AutomountStopAll();

    public static void StopAll() => TryStopAll().ThrowIfFailed("BlockAutomount.StopAll");

    public static OsResult TrySuspend(string path, bool force = false)
    {
        byte forceByte = force ? (byte)1 : (byte)0;
        return Utf8PathHelper.TryWithDevicePath(
            path,
            OsErrorDomain.Storage,
            ref forceByte,
            static (byte* utf8Path, ref byte f) => NativeBlock.AutomountSuspendPath(utf8Path, f));
    }

    public static void Suspend(string path, bool force = false)
    {
        ArgumentNullException.ThrowIfNull(path);
        TrySuspend(path, force).ThrowIfFailed($"BlockAutomount.Suspend({path})");
    }

    public static OsResult TrySuspendAlias(string alias, bool force = false, bool optional = false)
    {
        byte forceByte = force ? (byte)1 : (byte)0;
        return Utf8PathHelper.WithNativeAlias(
            alias,
            optional,
            OsErrorDomain.Storage,
            ref forceByte,
            static (NativeAlias* nativeAlias, ref byte f) => NativeBlock.AutomountSuspend(nativeAlias, f));
    }

    public static void SuspendAlias(string alias, bool force = false)
    {
        ArgumentNullException.ThrowIfNull(alias);
        TrySuspendAlias(alias, force, optional: false).ThrowIfFailed($"BlockAutomount.SuspendAlias({alias})");
    }

    public static OsResult TryResume(string path)
        => Utf8PathHelper.TryWithDevicePath(path, OsErrorDomain.Storage, &NativeBlock.AutomountResumePath);

    public static void Resume(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        TryResume(path).ThrowIfFailed($"BlockAutomount.Resume({path})");
    }

    public static OsResult TryResumeAlias(string alias, bool optional = false)
        => Utf8PathHelper.WithNativeAlias(
            alias,
            optional,
            OsErrorDomain.Storage,
            &NativeBlock.AutomountResume);

    public static void ResumeAlias(string alias)
    {
        ArgumentNullException.ThrowIfNull(alias);
        TryResumeAlias(alias, optional: false).ThrowIfFailed($"BlockAutomount.ResumeAlias({alias})");
    }

    public static OsResult TryGetInfo(string path, out BlockAutomountInfo info)
    {
        info = default;
        BlockAutomountInfo resultInfo = default;
        OsResult res = Utf8PathHelper.TryWithDevicePath(
            path,
            OsErrorDomain.Storage,
            ref resultInfo,
            static (byte* utf8Path, ref BlockAutomountInfo outInfo) =>
                QueryInfo(
                    (nint)utf8Path,
                    static (nint key, NativeBlockAutomountInfo* raw, byte* devBuf, nuint devCap, byte* mpBuf, nuint mpCap) =>
                        NativeBlock.AutomountGetInfoPath((byte*)key, raw, devBuf, devCap, mpBuf, mpCap),
                    out outInfo));

        if (res.IsOk)
        {
            info = resultInfo;
        }

        return res;
    }

    public static BlockAutomountInfo GetInfo(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        TryGetInfo(path, out BlockAutomountInfo info).ThrowIfFailed($"BlockAutomount.GetInfo({path})");
        return info;
    }

    public static OsResult TryGetInfoAlias(string alias, out BlockAutomountInfo info, bool optional = false)
    {
        info = default;
        BlockAutomountInfo resultInfo = default;
        OsResult res = Utf8PathHelper.WithNativeAlias(
            alias,
            optional,
            OsErrorDomain.Storage,
            ref resultInfo,
            static (NativeAlias* nativeAlias, ref BlockAutomountInfo outInfo) =>
                QueryInfo(
                    (nint)nativeAlias,
                    static (nint key, NativeBlockAutomountInfo* raw, byte* devBuf, nuint devCap, byte* mpBuf, nuint mpCap) =>
                        NativeBlock.AutomountGetInfoAlias((NativeAlias*)key, raw, devBuf, devCap, mpBuf, mpCap),
                    out outInfo));

        if (res.IsOk)
        {
            info = resultInfo;
        }

        return res;
    }

    public static BlockAutomountInfo GetInfoAlias(string alias)
    {
        ArgumentNullException.ThrowIfNull(alias);
        TryGetInfoAlias(alias, out BlockAutomountInfo info, optional: false)
            .ThrowIfFailed($"BlockAutomount.GetInfoAlias({alias})");
        return info;
    }

    public static OsResult TryGetInfoAt(int index, out BlockAutomountInfo info)
    {
        info = default;
        if (index < 0)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Storage);
        }

        return QueryInfo(
            index,
            static (nint key, NativeBlockAutomountInfo* raw, byte* devBuf, nuint devCap, byte* mpBuf, nuint mpCap) =>
                NativeBlock.AutomountGetInfoAt((uint)key, raw, devBuf, devCap, mpBuf, mpCap),
            out info);
    }

    public static BlockAutomountInfo GetInfoAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        TryGetInfoAt(index, out BlockAutomountInfo info).ThrowIfFailed($"BlockAutomount.GetInfoAt({index})");
        return info;
    }

    public static BlockAutomountInfo[] GetAll()
    {
        uint count = NativeBlock.AutomountCount();
        if (count == 0u)
        {
            return Array.Empty<BlockAutomountInfo>();
        }

        var list = new List<BlockAutomountInfo>((int)Math.Min(count, 32u));
        for (uint i = 0u; i < count; i++)
        {
            if (TryGetInfoAt((int)i, out BlockAutomountInfo info).IsOk)
            {
                list.Add(info);
            }
        }

        return list.ToArray();
    }

    private delegate OsResult AutomountInfoQuery(
        nint key,
        NativeBlockAutomountInfo* raw,
        byte* devBuf,
        nuint devCap,
        byte* mpBuf,
        nuint mpCap);

    private static OsResult QueryInfo(nint key, AutomountInfoQuery query, out BlockAutomountInfo info)
    {
        info = default;
        byte* devStack = stackalloc byte[StackStringCap];
        byte* mpStack = stackalloc byte[StackStringCap];
        NativeBlockAutomountInfo raw = default;

        OsResult res = query(key, &raw, devStack, StackStringCap, mpStack, StackStringCap);
        if (res.IsFailed)
        {
            return res;
        }

        if (raw.DevPathLen < StackStringCap && raw.MountPointLen < StackStringCap)
        {
            info = ToManagedInfo(in raw);
            return OsResult.Ok;
        }

        nuint requiredDevCap = checked(raw.DevPathLen + 1u);
        nuint requiredMpCap = checked(raw.MountPointLen + 1u);
        int devCap = checked((int)Math.Max(requiredDevCap, (nuint)StackStringCap));
        int mpCap = checked((int)Math.Max(requiredMpCap, (nuint)StackStringCap));
        byte[]? devRented = null;
        byte[]? mpRented = null;
        try
        {
            devRented = ArrayPool<byte>.Shared.Rent(devCap);
            mpRented = ArrayPool<byte>.Shared.Rent(mpCap);
            fixed (byte* devPtr = devRented)
            fixed (byte* mpPtr = mpRented)
            {
                raw = default;
                res = query(key, &raw, devPtr, (nuint)devRented.Length, mpPtr, (nuint)mpRented.Length);
                if (res.IsFailed)
                {
                    return res;
                }

                info = ToManagedInfo(in raw);
                return OsResult.Ok;
            }
        }
        finally
        {
            if (mpRented is not null)
            {
                ArrayPool<byte>.Shared.Return(mpRented);
            }

            if (devRented is not null)
            {
                ArrayPool<byte>.Shared.Return(devRented);
            }
        }
    }

    private static BlockAutomountInfo ToManagedInfo(in NativeBlockAutomountInfo raw)
        => new(
            Utf8PathHelper.PtrToStringUtf8OrEmpty(raw.DevPath),
            Utf8PathHelper.PtrToStringUtf8OrEmpty(raw.MountPoint),
            raw.Running != 0,
            raw.Present != 0,
            raw.Mounted != 0,
            raw.Suspended != 0,
            raw.InsertCount,
            raw.RemoveCount,
            raw.MountOkCount,
            raw.MountFailCount,
            raw.LastMountErrno);
}
