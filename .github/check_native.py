"""Verify native handle lifetime, bounds and raw reads on a known fixture."""
import ctypes as c
from pathlib import Path
import sys


class Entry(c.Structure):
    _fields_ = [('path_id', c.c_int64), ('class_id', c.c_int32), ('size', c.c_uint32)]


lib = c.CDLL(str(Path(sys.argv[1]).resolve()))
fixture = Path(sys.argv[2]).resolve()
path = str(fixture).encode('utf-8')
lib.tas_open_v1.argtypes = [c.c_char_p, c.c_int32]
lib.tas_open_v1.restype = c.c_int64
lib.tas_list_v1.argtypes = [c.c_int64, c.c_int32, c.POINTER(Entry), c.c_int32]
lib.tas_read_v1.argtypes = [c.c_int64, c.c_int32, c.c_void_p, c.c_int32]
lib.tas_close_v1.argtypes = [c.c_int64]
handles = [lib.tas_open_v1(path, len(path)) for _ in range(2)]
assert all(handles) and handles[0] != handles[1]
for handle in handles:
    entry = Entry()
    assert lib.tas_list_v1(handle, 1, c.byref(entry), 1) == 1
    assert (entry.path_id, entry.class_id, entry.size) == (2, 49, 20)
    data = c.create_string_buffer(20)
    assert lib.tas_read_v1(handle, 1, data, 19) == -2
    assert lib.tas_read_v1(handle, 1, data, 20) == 20
    assert data.raw == fixture.read_bytes()[264:]
    assert lib.tas_close_v1(handle) == 0
    assert lib.tas_read_v1(handle, 1, data, 20) == -1
