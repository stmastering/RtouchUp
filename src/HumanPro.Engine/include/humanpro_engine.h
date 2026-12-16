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
/// Lossless BGRA8 pass-through validating dimensions and buffer length. Returns 0 on success.
HP_API int HP_CALL hp_process_bgra8(const uint8_t* input,int32_t width,int32_t height,int32_t stride,uint8_t* output,size_t buffer_length);
#ifdef __cplusplus
}
#endif
