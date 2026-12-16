using HumanPro.Imaging;
using Xunit;
namespace HumanPro.Imaging.Tests;
public sealed class PixelBufferTests
{
 [Fact] public void AcceptsValidBgraBuffer()=>Assert.Equal(16,new PixelBuffer(2,2,8,new byte[16]).Pixels.Length);
 [Fact] public void AcceptsPaddedRows()=>Assert.Equal(24,new PixelBuffer(2,2,12,new byte[24]).Pixels.Length);
 [Fact] public void RetainsTheSuppliedBackingArray()
 {
  byte[] pixels=new byte[16];
  var buffer=new PixelBuffer(2,2,8,pixels);
  Assert.Same(pixels,buffer.Pixels);
 }
 [Fact] public void RejectsInvalidDimensions()
 {
  Assert.Throws<ArgumentOutOfRangeException>(()=>new PixelBuffer(0,1,4,[]));
  Assert.Throws<ArgumentOutOfRangeException>(()=>new PixelBuffer(1,0,4,[]));
 }
 [Fact] public void RejectsStrideSmallerThanOnePixelRow()=>Assert.Throws<ArgumentOutOfRangeException>(()=>new PixelBuffer(2,1,7,new byte[8]));
 [Fact] public void RejectsTruncatedPixelData()=>Assert.Throws<ArgumentException>(()=>new PixelBuffer(2,2,8,new byte[15]));
 [Fact] public void RejectsPixelRowSizeOverflow()=>Assert.Throws<OverflowException>(()=>new PixelBuffer(int.MaxValue,1,8,[]));
 [Fact] public void RejectsTotalBufferSizeOverflow()=>Assert.Throws<OverflowException>(()=>new PixelBuffer(1,int.MaxValue,int.MaxValue,[]));
}
