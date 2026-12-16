#pragma once
#include <stddef.h>
#include <stdint.h>
#if defined(_WIN32)
 #if defined(HUMANPRO_ENGINE_EXPORTS)
  #define HP_API __declspec(dllexport)
 #else
  #define HP_API __declspec(dllimport)
 #endif
 #define HP_CALL __cdecl
#else
 #define HP_API __attribute__((visibility("default")))
 #define HP_CALL
#endif
#ifdef __cplusplus
extern "C" {
#endif
/// Lossless BGRA8 copy, including row padding. Returns 0 on success.
HP_API int HP_CALL hp_process_bgra8(const uint8_t* input,int32_t width,int32_t height,int32_t stride,uint8_t* output,size_t buffer_length);
/// Applies conservative, edge-aware smoothing only where the grayscale mask is nonzero.
/// mask contains mask_length bytes (width*height required; 0=protect, 255=full effect).
/// A null mask is valid only when strength is zero. Alpha and row padding are preserved.
/// Return codes: 1 invalid buffers/dimensions, 2 width overflow, 3 invalid stride,
/// 4 size overflow, 5 short pixel buffer, 6 missing mask for nonzero strength,
/// 7 invalid strength, 8 short mask buffer.
HP_API int HP_CALL hp_retouch_bgra8(const uint8_t* input,int32_t width,int32_t height,int32_t stride,
    const uint8_t* mask,size_t mask_length,float cleanup_strength,float smoothing_strength,uint8_t* output,size_t buffer_length);
#ifdef __cplusplus
}
#endif
