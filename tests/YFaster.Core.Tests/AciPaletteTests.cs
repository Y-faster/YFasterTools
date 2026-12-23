using Xunit;
using YFaster.Core;

namespace YFaster.Core.Tests
{
    public class AciPaletteTests
    {
        [Theory]
        [InlineData(1, 255, 0, 0)]
        [InlineData(7, 255, 255, 255)]
        [InlineData(10, 255, 0, 0)]
        [InlineData(11, 255, 127, 127)]
        [InlineData(12, 204, 0, 0)]
        [InlineData(14, 153, 0, 0)]
        [InlineData(16, 127, 0, 0)]
        [InlineData(18, 76, 0, 0)]
        [InlineData(20, 255, 63, 0)]
        [InlineData(21, 255, 159, 127)]
        [InlineData(30, 255, 127, 0)]
        [InlineData(50, 255, 255, 0)]
        [InlineData(90, 0, 255, 0)]
        [InlineData(130, 0, 255, 255)]
        [InlineData(170, 0, 0, 255)]
        [InlineData(210, 255, 0, 255)]
        [InlineData(250, 51, 51, 51)]
        [InlineData(255, 255, 255, 255)]
        public void Rgb_KnownIndices(int i, int r, int g, int b)
        {
            var c = AciPalette.Rgb(i);
            Assert.Equal((r, g, b), ((int)c.R, (int)c.G, (int)c.B));
        }
    }
}
