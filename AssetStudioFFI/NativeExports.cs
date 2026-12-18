using System;
using System.IO;
using System.Threading;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using AssetStudioCore;

namespace TAssetStudio;

public static unsafe class NativeExports
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Entry
    {
        public long PathId;
        public int ClassId;
        public uint Size;
    }

    private static readonly ConcurrentDictionary<long, AssetSession> Sessions = new();
    private static long next;

    [UnmanagedCallersOnly(EntryPoint = "tas_open_v1")]
    public static long Open(byte* path, int length)
    {
        if (path == null || length < 1 || length > 131072) return 0;
        AssetSession session = null;
        try
        {
            string name = new UTF8Encoding(false, true).GetString(path, length);
            if (!File.Exists(name) && !Directory.Exists(name)) return 0;
            session = new AssetSession();
            session.Manager.ClearOptionLoaders();
            session.Open([name]);
            if (session.Manager.AssetsFileList.Count == 0) { session.Dispose(); return 0; }
            var handle = Interlocked.Increment(ref next);
            Sessions[handle] = session;
            return handle;
        }
        catch
        {
            try { session?.Dispose(); } catch { }
            return 0;
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "tas_list_v1")]
    public static int List(long handle, int start, Entry* output, int capacity)
    {
        if (start < 0 || capacity < 0 || capacity > 65536 || (output == null && capacity != 0)) return -2;
        if (!Sessions.TryGetValue(handle, out var session)) return -1;
        try
        {
            lock (session)
            {
                var objects = session.Objects;
                if (start > objects.Count) return -2;
                int count = Math.Min(capacity, objects.Count - start);
                for (int i = 0; i < count; i++)
                {
                    var asset = objects[start + i];
                    output[i] = new Entry { PathId = asset.m_PathID, ClassId = asset.classID, Size = asset.byteSize };
                }
                return count;
            }
        }
        catch (ObjectDisposedException) { return -1; }
        catch { return -3; }
    }

    [UnmanagedCallersOnly(EntryPoint = "tas_read_v1")]
    public static int Read(long handle, int index, byte* output, int capacity)
    {
        if (index < 0 || capacity < 0 || (output == null && capacity != 0)) return -2;
        if (!Sessions.TryGetValue(handle, out var session)) return -1;
        try
        {
            lock (session)
            {
                if (index >= session.Objects.Count || session.Objects[index].byteSize > capacity) return -2;
                return session.ReadRaw(index, new Span<byte>(output, capacity));
            }
        }
        catch (ObjectDisposedException) { return -1; }
        catch { return -3; }
    }

    [UnmanagedCallersOnly(EntryPoint = "tas_close_v1")]
    public static int Close(long handle)
    {
        if (!Sessions.TryRemove(handle, out var session)) return -1;
        try { lock (session) session.Dispose(); return 0; }
        catch { return -3; }
    }
}
