#[repr(C)]
#[derive(Clone, Copy, Default, Debug)]
pub struct Entry {
    pub path_id: i64,
    pub class_id: i32,
    pub size: u32,
}

#[link(name = "TAssetStudioNative")]
extern "C" {
    fn tas_open_v1(path: *const u8, len: i32) -> i64;
    fn tas_list_v1(handle: i64, start: i32, out: *mut Entry, capacity: i32) -> i32;
    fn tas_read_v1(handle: i64, index: i32, out: *mut u8, capacity: i32) -> i32;
    fn tas_close_v1(handle: i64) -> i32;
}

pub struct Session(i64);

impl Session {
    pub fn open(path: &str) -> Option<Self> {
        let len = i32::try_from(path.len()).ok()?;
        let handle = unsafe { tas_open_v1(path.as_ptr(), len) };
        if handle > 0 { Some(Self(handle)) } else { None }
    }

    pub fn list(&self, start: i32, dest: &mut [Entry]) -> Result<usize, i32> {
        let len = i32::try_from(dest.len()).map_err(|_| -2)?;
        let n = unsafe { tas_list_v1(self.0, start, dest.as_mut_ptr(), len) };
        usize::try_from(n).map_err(|_| n)
    }

    pub fn read(&self, index: i32, dest: &mut [u8]) -> Result<usize, i32> {
        let len = i32::try_from(dest.len()).map_err(|_| -2)?;
        let n = unsafe { tas_read_v1(self.0, index, dest.as_mut_ptr(), len) };
        usize::try_from(n).map_err(|_| n)
    }
}

impl Drop for Session {
    fn drop(&mut self) {
        unsafe { tas_close_v1(self.0); }
    }
}
