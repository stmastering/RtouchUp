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


TEST(NativeEngine, CleanupCorrectsIsolatedMaskedColorOutlier)
{
    constexpr int width=9,height=9,stride=width*4;
    std::array<uint8_t,width*height*4> input{},output{};
    std::array<uint8_t,width*height> mask{}; mask.fill(255);
    for(size_t p=0;p<input.size();p+=4){input[p]=100;input[p+1]=100;input[p+2]=100;input[p+3]=255;}
    const size_t center=(height/2)*stride+(width/2)*4;
    input[center+2]=220;
    EXPECT_EQ(hp_retouch_bgra8(input.data(),width,height,stride,mask.data(),mask.size(),1.0f,0.0f,output.data(),output.size()),0);
    EXPECT_LT(output[center+2],input[center+2]);
    EXPECT_NEAR(output[center+2],100,2);
    EXPECT_EQ(output[center+3],255);
    EXPECT_EQ(output[0],input[0]);
}

TEST(NativeEngine, CleanupRespectsMaskAndPreservesRowPadding)
{
    constexpr int width=5,height=5,stride=width*4+4;
    std::array<uint8_t,stride*height> input{},output{};
    std::array<uint8_t,width*height> mask{};
    for(int y=0;y<height;++y)for(int x=0;x<width;++x){
        size_t p=y*stride+x*4;input[p]=90;input[p+1]=90;input[p+2]=90;input[p+3]=255;
    }
    for(int y=0;y<height;++y)for(int i=width*4;i<stride;++i)input[y*stride+i]=0xA5;
    size_t center=2*stride+2*4;input[center+2]=220;mask[2*width+2]=255;
    EXPECT_EQ(hp_retouch_bgra8(input.data(),width,height,stride,mask.data(),mask.size(),1.0f,0.0f,output.data(),output.size()),0);
    EXPECT_LT(output[center+2],input[center+2]);
    EXPECT_EQ(output[center+3],255);
    for(int y=0;y<height;++y)for(int x=0;x<width;++x)if(x!=2||y!=2){
        size_t p=y*stride+x*4;EXPECT_EQ(output[p],input[p]);EXPECT_EQ(output[p+1],input[p+1]);EXPECT_EQ(output[p+2],input[p+2]);
    }
    for(int y=0;y<height;++y)for(int i=width*4;i<stride;++i)EXPECT_EQ(output[y*stride+i],0xA5);
}
