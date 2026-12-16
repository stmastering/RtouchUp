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
/// Lossless BGRA8 pass-through. Copies stride * height bytes, including row padding.
/// Input and output must each provide at least buffer_length bytes; buffer_length
/// must be at least stride * height. In-place and partially overlapping buffers
/// are supported. No retouching or color conversion is performed.
///
/// Return values:
///   0 - success
///   1 - null buffer or non-positive dimensions
///   2 - width overflows the minimum BGRA8 row size
///   3 - stride is smaller than width * 4
///   4 - height * stride overflows size_t
///   5 - buffer_length is smaller than height * stride
HP_API int HP_CALL hp_process_bgra8(const uint8_t* input,int32_t width,int32_t height,int32_t stride,uint8_t* output,size_t buffer_length);
#ifdef __cplusplus
}
#endif
