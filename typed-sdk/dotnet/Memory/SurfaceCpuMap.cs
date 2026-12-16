namespace NuttX.Typed;

/// <summary>
/// Scoped CPU mapping over an <see cref="OsSurface"/> that deterministically calls
/// <c>os_surface_unmap_cpu</c> on <see cref="Dispose"/> under the owning surface gate.
/// </summary>
public sealed unsafe class SurfaceCpuMap : IDisposable
{
    private const int StateMapped = 0;
    private const int StateUnmapped = 1;

    private readonly OsSurface _surface;
    private readonly nint _address;
    private readonly uint _strideBytes;
    private readonly int _sizeBytes;
    private readonly bool _isReadOnly;
    private int _state;

    internal SurfaceCpuMap(
        OsSurface surface,
        nint address,
        uint strideBytes,
        int sizeBytes,
        bool isReadOnly)
    {
        _surface = surface;
        _address = address;
        _strideBytes = strideBytes;
        _sizeBytes = sizeBytes;
        _isReadOnly = isReadOnly;
        _state = StateMapped;
    }

    public nint Address => Volatile.Read(ref _state) == StateMapped ? _address : 0;

    public uint StrideBytes => _strideBytes;

    public int SizeBytes => _sizeBytes;

    public bool IsReadOnly => _isReadOnly;

    public bool IsDisposed => Volatile.Read(ref _state) != StateMapped;

    internal bool IsUnmappedLocked => _state == StateUnmapped;

    internal void MarkUnmappedLocked() => Volatile.Write(ref _state, StateUnmapped);

    public Span<byte> AsSpan()
    {
        if (Volatile.Read(ref _state) != StateMapped)
        {
            throw new ObjectDisposedException(nameof(SurfaceCpuMap));
        }

        if (_isReadOnly)
        {
            throw new InvalidOperationException("Cannot obtain a writable Span<byte> from a read-only surface mapping.");
        }

        return new Span<byte>((void*)_address, _sizeBytes);
    }

    public ReadOnlySpan<byte> AsReadOnlySpan()
    {
        if (Volatile.Read(ref _state) != StateMapped)
        {
            throw new ObjectDisposedException(nameof(SurfaceCpuMap));
        }

        return new ReadOnlySpan<byte>((void*)_address, _sizeBytes);
    }

    public OsResult TryDispose() => _surface.TryUnmapCpu(this, waitIfPinned: false);

    public void Dispose()
    {
        _ = _surface.TryUnmapCpu(this, waitIfPinned: true);
    }
}
