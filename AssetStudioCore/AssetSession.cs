using AssetStudio;
using Object = AssetStudio.Object;

namespace AssetStudioCore;

public sealed class AssetSession : IDisposable
{
    // The upstream bundle reader shares temporary buffers across managers.
    private static readonly object LoadLock = new();
    public AssetsManager Manager { get; } = new();
    private Object[] index;
    private bool closed;

    public void Open(List<string> paths)
    {
        ObjectDisposedException.ThrowIf(closed, this);
        if (index != null || Manager.AssetsFileList.Count != 0) throw new InvalidOperationException("Session already open.");
        lock (LoadLock) Manager.LoadFilesAndFolders(out _, new List<string>(paths));
    }

    public IReadOnlyList<Object> Objects
    {
        get
        {
            ObjectDisposedException.ThrowIf(closed, this);
            return index ??= Manager.AssetsFileList.SelectMany(file => file.Objects).ToArray();
        }
    }

    public int ReadRaw(int objectIndex, Span<byte> destination)
    {
        var item = Objects[objectIndex];
        int size = checked((int)item.byteSize);
        if (destination.Length < size) throw new ArgumentException("Output buffer too small.");
        var reader = item.reader;
        long saved = reader.Position;
        try
        {
            reader.Reset();
            reader.BaseStream.ReadExactly(destination[..size]);
            return size;
        }
        finally { reader.Position = saved; }
    }

    public void Dispose()
    {
        if (closed) return;
        closed = true;
        index = null;
        Manager.Clear();
    }
}
