using HumanPro.Imaging;
using Xunit;
namespace HumanPro.Imaging.Tests;
public sealed class PixelBufferTests
{
 [Fact] public void AcceptsValidBgraBuffer()=>Assert.Equal(16,new PixelBuffer(2,2,8,new byte[16]).Pixels.Length);
 [Fact] public void RejectsStrideSmallerThanOnePixelRow()=>Assert.Throws<ArgumentOutOfRangeException>(()=>new PixelBuffer(2,1,7,new byte[8]));
 [Fact] public void RejectsTruncatedPixelData()=>Assert.Throws<ArgumentException>(()=>new PixelBuffer(2,2,8,new byte[15]));
}
