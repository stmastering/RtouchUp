#include "humanpro_engine.h"
#include <algorithm>
#include <cmath>
#include <cstring>
#include <limits>
#include <vector>

namespace {
int validate(const uint8_t* input, int32_t width, int32_t height, int32_t stride,
             uint8_t* output, size_t buffer_length) {
    if (!input || !output || width <= 0 || height <= 0) return 1;
    if (width > std::numeric_limits<int32_t>::max() / 4) return 2;
    if (stride < width * 4) return 3;
    if (static_cast<size_t>(height) > std::numeric_limits<size_t>::max() / static_cast<size_t>(stride)) return 4;
    if (buffer_length < static_cast<size_t>(stride) * static_cast<size_t>(height)) return 5;
    return 0;
}
}

extern "C" HP_API int HP_CALL hp_process_bgra8(
    const uint8_t* input, int32_t width, int32_t height, int32_t stride,
    uint8_t* output, size_t buffer_length) {
    const int status = validate(input, width, height, stride, output, buffer_length);
    if (status) return status;
    std::memmove(output, input, static_cast<size_t>(stride) * height);
    return 0;
}

extern "C" HP_API int HP_CALL hp_retouch_bgra8(
    const uint8_t* input, int32_t width, int32_t height, int32_t stride,
    const uint8_t* mask, size_t mask_length, float strength,
    uint8_t* output, size_t buffer_length) {
    const int status = validate(input, width, height, stride, output, buffer_length);
    if (status) return status;
    if (!std::isfinite(strength) || strength < 0.0f || strength > 1.0f) return 7;
    if (strength > 0.0f && !mask) return 6;
    if (mask) {
        if (static_cast<size_t>(height) > std::numeric_limits<size_t>::max() / static_cast<size_t>(width)) return 4;
        if (mask_length < static_cast<size_t>(width) * static_cast<size_t>(height)) return 8;
    }

    const size_t bytes = static_cast<size_t>(stride) * height;
    std::memmove(output, input, bytes);
    if (strength == 0.0f) return 0;

    // Work from an immutable copy so input/output may safely alias.
    std::vector<uint8_t> source(input, input + bytes);
    constexpr float spatial[5] = {0.13533528f, 0.60653066f, 1.0f, 0.60653066f, 0.13533528f};
    for (int y = 0; y < height; ++y) {
        for (int x = 0; x < width; ++x) {
            const float coverage = (mask[static_cast<size_t>(y) * width + x] / 255.0f) * strength;
            if (coverage <= 0.0f) continue;
            const size_t center = static_cast<size_t>(y) * stride + x * 4;
            double sums[3] = {0, 0, 0};
            double total = 0;
            for (int dy = -2; dy <= 2; ++dy) {
                const int sy = y + dy;
                if (sy < 0 || sy >= height) continue;
                for (int dx = -2; dx <= 2; ++dx) {
                    const int sx = x + dx;
                    if (sx < 0 || sx >= width) continue;
                    const size_t p = static_cast<size_t>(sy) * stride + sx * 4;
                    const double db = source[p] - source[center];
                    const double dg = source[p + 1] - source[center + 1];
                    const double dr = source[p + 2] - source[center + 2];
                    const double range = std::exp(-(db*db + dg*dg + dr*dr) / (2.0 * 28.0 * 28.0));
                    const double weight = spatial[dx + 2] * spatial[dy + 2] * range;
                    total += weight;
                    for (int c = 0; c < 3; ++c) sums[c] += source[p + c] * weight;
                }
            }
            if (total <= 0) continue;
            for (int c = 0; c < 3; ++c) {
                const double filtered = sums[c] / total;
                output[center + c] = static_cast<uint8_t>(std::clamp(
                    std::lround(source[center + c] * (1.0 - coverage) + filtered * coverage), 0l, 255l));
            }
        }
    }
    return 0;
}
