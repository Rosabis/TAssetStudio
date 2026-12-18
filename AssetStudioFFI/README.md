# TAssetStudioNative

A small versioned C interface over the same .NET 10 asset session used by the CLI. This is **not** a binary-compatible implementation of HarukiAssetStudioFFI. It reads serialized object bytes, not converted images, external data streams or an FBX bundle.

1. On Windows x64 with the Visual C++ build tools, run `dotnet publish AssetStudioFFI/AssetStudioFFI.csproj -c Release -r win-x64 -o dist/Native`. The output of a normal managed build is not the native library.
2. Use [tassetstudio.h](tassetstudio.h) or the [Rust wrapper](rust/src/lib.rs). Pass the UTF-8 bytes of a file or directory to `tas_open_v1`. Keep paths and output buffers valid for each call. The handle owns the session, not the caller's buffers.
3. Page through the entries with `tas_list_v1`. Use the zero-based **session index**, not PathID, for `tas_read_v1`. PathIDs can repeat across files. The caller provides a buffer of at least the listed size. Objects larger than Int32.MaxValue cannot be read in this version.
4. Release every handle with `tas_close_v1`. Loading is serialized because of shared upstream caches. Calls on the same handle are serialized; separate handles may read independently.

Rust callers link against TAssetStudioNative. Add the directory containing the native import library to the linker search path and put the DLL next to the consuming executable. See [.github/check_native.py](../.github/check_native.py) for a ctypes test using a generated fixture.
