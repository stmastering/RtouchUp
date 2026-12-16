#include "humanpro_engine.h"
#include <cstring>
#include <limits>

extern "C" HP_API int HP_CALL hp_process_bgra8(
    const uint8_t* input,
    int32_t width,
    int32_t height,
    int32_t stride,
    uint8_t* output,
    size_t buffer_length)
{
    if (input == nullptr || output == nullptr || width <= 0 || height <= 0)
        return 1;
    if (width > std::numeric_limits<int32_t>::max() / 4)
        return 2;

    const int32_t minimum_stride = width * 4;
    if (stride < minimum_stride)
        return 3;
    if (static_cast<size_t>(height) >
        std::numeric_limits<size_t>::max() / static_cast<size_t>(stride))
        return 4;

    const size_t required = static_cast<size_t>(stride) * static_cast<size_t>(height);
    if (buffer_length < required)
        return 5;

    // memmove also makes the C ABI safe for callers that process a buffer in place.
    // Stage 1 is deliberately lossless; no retouch algorithm is claimed at this point.
    std::memmove(output, input, required);
    return 0;
}
