using NuttX.Typed.Interop;

namespace NuttX.Typed;

/// <summary>
/// Zero-allocation NativeAOT-compatible open helpers shared across all 26 typed peripheral families.
/// </summary>
internal static unsafe class DeviceOpenHelper
{
    internal static OsResult DisposedResult(OsErrorDomain domain)
        => OsResult.FromError(OsStatusCode.InvalidArgument, domain);

    internal static OsResult TryOpenPath<TDevice>(
        string path,
        OsErrorDomain domain,
        delegate*<byte*, uint*, OsResult> nativeOpen,
        delegate*<uint, OsDeadline, OsResult> nativeClose,
        Func<uint, TDevice> factory,
        out TDevice? device)
        where TDevice : class
    {
        device = null;
        var state = new PathOpenState { OpenFn = nativeOpen };
        OsResult res = Utf8PathHelper.TryWithDevicePath(
            path,
            domain,
            ref state,
            static (byte* utf8Path, ref PathOpenState s) =>
            {
                uint h = 0u;
                OsResult r = s.OpenFn(utf8Path, &h);
                s.Handle = h;
                return r;
            });

        return FinishOpen(res, state.Handle, domain, nativeClose, factory, out device);
    }

    internal static TDevice OpenPath<TDevice>(
        string path,
        OsErrorDomain domain,
        delegate*<byte*, uint*, OsResult> nativeOpen,
        delegate*<uint, OsDeadline, OsResult> nativeClose,
        Func<uint, TDevice> factory)
        where TDevice : class
    {
        ArgumentNullException.ThrowIfNull(path);
        TryOpenPath(path, domain, nativeOpen, nativeClose, factory, out TDevice? device)
            .ThrowIfFailed($"{typeof(TDevice).Name}.Open({path})");
        return device!;
    }

    internal static OsResult TryOpenAlias<TDevice>(
        string alias,
        bool optional,
        OsErrorDomain domain,
        delegate*<NativeAlias*, uint*, OsResult> nativeOpen,
        delegate*<uint, OsDeadline, OsResult> nativeClose,
        Func<uint, TDevice> factory,
        out TDevice? device)
        where TDevice : class
    {
        device = null;
        var state = new AliasOpenState { OpenFn = nativeOpen };
        OsResult res = Utf8PathHelper.WithNativeAlias(
            alias,
            optional,
            domain,
            ref state,
            static (NativeAlias* nativeAlias, ref AliasOpenState s) =>
            {
                uint h = 0u;
                OsResult r = s.OpenFn(nativeAlias, &h);
                s.Handle = h;
                return r;
            });

        return FinishOpen(res, state.Handle, domain, nativeClose, factory, out device);
    }

    internal static TDevice OpenAlias<TDevice>(
        string alias,
        OsErrorDomain domain,
        delegate*<NativeAlias*, uint*, OsResult> nativeOpen,
        delegate*<uint, OsDeadline, OsResult> nativeClose,
        Func<uint, TDevice> factory)
        where TDevice : class
    {
        ArgumentNullException.ThrowIfNull(alias);
        TryOpenAlias(alias, optional: false, domain, nativeOpen, nativeClose, factory, out TDevice? device)
            .ThrowIfFailed($"{typeof(TDevice).Name}.OpenAlias({alias})");
        return device!;
    }

    internal static OsResult TryOpenDescriptor<TDevice>(
        DeviceDescriptor descriptor,
        OsFamilyKind expectedFamily,
        OsErrorDomain domain,
        delegate*<nint, uint*, OsResult> nativeOpen,
        delegate*<uint, OsDeadline, OsResult> nativeClose,
        Func<uint, TDevice> factory,
        out TDevice? device)
        where TDevice : class
    {
        device = null;
        if (!descriptor.IsValid)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, domain);
        }

        if (descriptor.Family != expectedFamily)
        {
            return OsResult.FromError(OsStatusCode.TypeMismatch, domain);
        }

        uint handle = 0u;
        OsResult res = nativeOpen(descriptor.NativeHandle, &handle);
        return FinishOpen(res, handle, domain, nativeClose, factory, out device);
    }

    internal static TDevice OpenDescriptor<TDevice>(
        DeviceDescriptor descriptor,
        OsFamilyKind expectedFamily,
        OsErrorDomain domain,
        delegate*<nint, uint*, OsResult> nativeOpen,
        delegate*<uint, OsDeadline, OsResult> nativeClose,
        Func<uint, TDevice> factory)
        where TDevice : class
    {
        TryOpenDescriptor(descriptor, expectedFamily, domain, nativeOpen, nativeClose, factory, out TDevice? device)
            .ThrowIfFailed($"{typeof(TDevice).Name}.Open({descriptor.Name})");
        return device!;
    }

    internal static OsResult TryOpenPathWithConfig<TConfig, TDevice>(
        string path,
        in TConfig config,
        OsErrorDomain domain,
        delegate*<byte*, TConfig*, uint*, OsResult> nativeOpen,
        delegate*<uint, OsDeadline, OsResult> nativeClose,
        Func<uint, TDevice> factory,
        out TDevice? device)
        where TConfig : unmanaged
        where TDevice : class
    {
        device = null;
        var state = new PathConfigOpenState<TConfig>
        {
            OpenFn = nativeOpen,
            Config = config
        };

        OsResult res = Utf8PathHelper.TryWithDevicePath(
            path,
            domain,
            ref state,
            static (byte* utf8Path, ref PathConfigOpenState<TConfig> s) =>
            {
                TConfig localConfig = s.Config;
                uint h = 0u;
                OsResult r = s.OpenFn(utf8Path, &localConfig, &h);
                s.Handle = h;
                return r;
            });

        return FinishOpen(res, state.Handle, domain, nativeClose, factory, out device);
    }

    internal static TDevice OpenPathWithConfig<TConfig, TDevice>(
        string path,
        in TConfig config,
        OsErrorDomain domain,
        delegate*<byte*, TConfig*, uint*, OsResult> nativeOpen,
        delegate*<uint, OsDeadline, OsResult> nativeClose,
        Func<uint, TDevice> factory)
        where TConfig : unmanaged
        where TDevice : class
    {
        ArgumentNullException.ThrowIfNull(path);
        TryOpenPathWithConfig(path, in config, domain, nativeOpen, nativeClose, factory, out TDevice? device)
            .ThrowIfFailed($"{typeof(TDevice).Name}.Open({path})");
        return device!;
    }

    internal static OsResult TryOpenAliasWithConfig<TConfig, TDevice>(
        string alias,
        bool optional,
        in TConfig config,
        OsErrorDomain domain,
        delegate*<NativeAlias*, TConfig*, uint*, OsResult> nativeOpen,
        delegate*<uint, OsDeadline, OsResult> nativeClose,
        Func<uint, TDevice> factory,
        out TDevice? device)
        where TConfig : unmanaged
        where TDevice : class
    {
        device = null;
        var state = new AliasConfigOpenState<TConfig>
        {
            OpenFn = nativeOpen,
            Config = config
        };

        OsResult res = Utf8PathHelper.WithNativeAlias(
            alias,
            optional,
            domain,
            ref state,
            static (NativeAlias* nativeAlias, ref AliasConfigOpenState<TConfig> s) =>
            {
                TConfig localConfig = s.Config;
                uint h = 0u;
                OsResult r = s.OpenFn(nativeAlias, &localConfig, &h);
                s.Handle = h;
                return r;
            });

        return FinishOpen(res, state.Handle, domain, nativeClose, factory, out device);
    }

    internal static TDevice OpenAliasWithConfig<TConfig, TDevice>(
        string alias,
        in TConfig config,
        OsErrorDomain domain,
        delegate*<NativeAlias*, TConfig*, uint*, OsResult> nativeOpen,
        delegate*<uint, OsDeadline, OsResult> nativeClose,
        Func<uint, TDevice> factory)
        where TConfig : unmanaged
        where TDevice : class
    {
        ArgumentNullException.ThrowIfNull(alias);
        TryOpenAliasWithConfig(alias, optional: false, in config, domain, nativeOpen, nativeClose, factory, out TDevice? device)
            .ThrowIfFailed($"{typeof(TDevice).Name}.OpenAlias({alias})");
        return device!;
    }

    internal static OsResult TryOpenDescriptorWithConfig<TConfig, TDevice>(
        DeviceDescriptor descriptor,
        OsFamilyKind expectedFamily,
        in TConfig config,
        OsErrorDomain domain,
        delegate*<nint, TConfig*, uint*, OsResult> nativeOpen,
        delegate*<uint, OsDeadline, OsResult> nativeClose,
        Func<uint, TDevice> factory,
        out TDevice? device)
        where TConfig : unmanaged
        where TDevice : class
    {
        device = null;
        if (!descriptor.IsValid)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, domain);
        }

        if (descriptor.Family != expectedFamily)
        {
            return OsResult.FromError(OsStatusCode.TypeMismatch, domain);
        }

        TConfig localConfig = config;
        uint handle = 0u;
        OsResult res = nativeOpen(descriptor.NativeHandle, &localConfig, &handle);
        return FinishOpen(res, handle, domain, nativeClose, factory, out device);
    }

    internal static TDevice OpenDescriptorWithConfig<TConfig, TDevice>(
        DeviceDescriptor descriptor,
        OsFamilyKind expectedFamily,
        in TConfig config,
        OsErrorDomain domain,
        delegate*<nint, TConfig*, uint*, OsResult> nativeOpen,
        delegate*<uint, OsDeadline, OsResult> nativeClose,
        Func<uint, TDevice> factory)
        where TConfig : unmanaged
        where TDevice : class
    {
        TryOpenDescriptorWithConfig(descriptor, expectedFamily, in config, domain, nativeOpen, nativeClose, factory, out TDevice? device)
            .ThrowIfFailed($"{typeof(TDevice).Name}.Open({descriptor.Name})");
        return device!;
    }

    private static OsResult FinishOpen<TDevice>(
        OsResult res,
        uint handle,
        OsErrorDomain domain,
        delegate*<uint, OsDeadline, OsResult> nativeClose,
        Func<uint, TDevice> factory,
        out TDevice? device)
        where TDevice : class
    {
        if (res.IsFailed)
        {
            device = null;
            return res;
        }

        if (handle == 0u)
        {
            device = null;
            return OsResult.FromError(OsStatusCode.NotFound, domain);
        }

        try
        {
            device = factory(handle);
            return OsResult.Ok;
        }
        catch
        {
            _ = nativeClose(handle, OsDeadline.Infinite);
            throw;
        }
    }

    private struct PathOpenState
    {
        public delegate*<byte*, uint*, OsResult> OpenFn;
        public uint Handle;
    }

    private struct AliasOpenState
    {
        public delegate*<NativeAlias*, uint*, OsResult> OpenFn;
        public uint Handle;
    }

    private struct PathConfigOpenState<TConfig> where TConfig : unmanaged
    {
        public delegate*<byte*, TConfig*, uint*, OsResult> OpenFn;
        public TConfig Config;
        public uint Handle;
    }

    private struct AliasConfigOpenState<TConfig> where TConfig : unmanaged
    {
        public delegate*<NativeAlias*, TConfig*, uint*, OsResult> OpenFn;
        public TConfig Config;
        public uint Handle;
    }
}
