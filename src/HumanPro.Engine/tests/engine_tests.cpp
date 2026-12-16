#include "humanpro_engine.h"
#include <gtest/gtest.h>
#include <algorithm>
#include <array>
#include <limits>

TEST(NativeEngine, CopiesBgraBufferWithoutChangingPixels)
{
    const std::array<uint8_t, 16> input{1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16};
    std::array<uint8_t, 16> output{};
    EXPECT_EQ(hp_process_bgra8(input.data(), 2, 2, 8, output.data(), output.size()), 0);
    EXPECT_EQ(output, input);
}

TEST(NativeEngine, CopiesPaddedRowsIncludingPaddingBytes)
{
    const std::array<uint8_t, 16> input{
        1,2,3,4, 90,91,92,93,
        5,6,7,8, 94,95,96,97
    };
    std::array<uint8_t, 16> output{};
    EXPECT_EQ(hp_process_bgra8(input.data(), 1, 2, 8, output.data(), output.size()), 0);
    EXPECT_EQ(output, input);
}

TEST(NativeEngine, SupportsInPlaceProcessing)
{
    std::array<uint8_t, 8> pixels{1,2,3,4,5,6,7,8};
    const auto expected = pixels;
    EXPECT_EQ(hp_process_bgra8(pixels.data(), 2, 1, 8, pixels.data(), pixels.size()), 0);
    EXPECT_EQ(pixels, expected);
}

TEST(NativeEngine, SupportsPartiallyOverlappingBuffers)
{
    std::array<uint8_t, 10> storage{1,2,3,4,5,6,7,8,0,0};
    const std::array<uint8_t, 8> expected{1,2,3,4,5,6,7,8};
    EXPECT_EQ(hp_process_bgra8(storage.data(), 2, 1, 8, storage.data() + 2, 8), 0);
    EXPECT_TRUE(std::equal(expected.begin(), expected.end(), storage.begin() + 2));
}

TEST(NativeEngine, RejectsNullInput)
{
    std::array<uint8_t, 4> buffer{};
    EXPECT_NE(hp_process_bgra8(nullptr, 1, 1, 4, buffer.data(), buffer.size()), 0);
}

TEST(NativeEngine, RejectsNullOutput)
{
    std::array<uint8_t, 4> buffer{};
    EXPECT_NE(hp_process_bgra8(buffer.data(), 1, 1, 4, nullptr, buffer.size()), 0);
}

TEST(NativeEngine, RejectsNonPositiveDimensions)
{
    std::array<uint8_t, 4> buffer{};
    EXPECT_NE(hp_process_bgra8(buffer.data(), 0, 1, 4, buffer.data(), buffer.size()), 0);
    EXPECT_NE(hp_process_bgra8(buffer.data(), 1, -1, 4, buffer.data(), buffer.size()), 0);
}

TEST(NativeEngine, RejectsWidthThatOverflowsBgraStride)
{
    std::array<uint8_t, 4> buffer{};
    EXPECT_NE(hp_process_bgra8(buffer.data(), std::numeric_limits<int32_t>::max(), 1, 4, buffer.data(), buffer.size()), 0);
}

TEST(NativeEngine, RejectsStrideSmallerThanBgraRow)
{
    std::array<uint8_t, 4> buffer{};
    EXPECT_NE(hp_process_bgra8(buffer.data(), 1, 1, 3, buffer.data(), buffer.size()), 0);
}

TEST(NativeEngine, RejectsInsufficientBuffer)
{
    std::array<uint8_t, 4> buffer{};
    EXPECT_NE(hp_process_bgra8(buffer.data(), 1, 1, 4, buffer.data(), 3), 0);
}
