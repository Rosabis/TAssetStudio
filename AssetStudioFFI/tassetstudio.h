#pragma once
#include <stdint.h>
#ifdef __cplusplus
extern "C" {
#endif
typedef struct { int64_t path_id; int32_t class_id; uint32_t size; } tas_entry;
/* UTF-8 bytes, without terminator. Returns a positive handle or 0 on failure. */
int64_t tas_open_v1(const uint8_t *path, int32_t length);
/* Returns entries written (up to 65536) or bytes written, respectively.
   Errors: -1 closed/unknown handle, -2 bad range/buffer, -3 read error. */
int32_t tas_list_v1(int64_t handle, int32_t start, tas_entry *output, int32_t capacity);
int32_t tas_read_v1(int64_t handle, int32_t index, uint8_t *output, int32_t capacity);
int32_t tas_close_v1(int64_t handle);
#ifdef __cplusplus
}
#endif
