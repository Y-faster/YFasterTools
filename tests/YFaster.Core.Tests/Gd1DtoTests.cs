using System;
using Xunit;
using YFaster.Core.Json;
using YFaster.Core.KhaoSat;
using YFaster.Core.SanNen;

namespace YFaster.Core.Tests
{
    /// <summary>Mọi DTO GĐ1 phải sinh được JSON schema và đi-về JSON (để danh mục lệnh / MCP bridge dùng được).</summary>
    public class Gd1DtoTests
    {
        [Theory]
        [InlineData(typeof(ImportPointsInput))]
        [InlineData(typeof(ImportPointsResult))]
        [InlineData(typeof(CheckPointsInput))]
        [InlineData(typeof(TextToPointsInput))]
        [InlineData(typeof(CheckPointsResult))]
        [InlineData(typeof(BuildSurfaceInput))]
        [InlineData(typeof(BuildSurfaceResult))]
        [InlineData(typeof(CoordinateTableInput))]
        [InlineData(typeof(CoordinateTableResult))]
        [InlineData(typeof(GridVolumeInput))]
        [InlineData(typeof(GridVolumeResult))]
        [InlineData(typeof(SlopeCheckInput))]
        [InlineData(typeof(SlopeCheckResult))]
        public void Schema_And_RoundTrip(Type t)
        {
            Assert.NotNull(JsonSchemaGenerator.Generate(t));
            object o = Activator.CreateInstance(t)!;
            string json = JsonDto.Serialize(o);
            Assert.NotNull(JsonDto.Deserialize(json, t));
        }

        [Fact]
        public void GridVolumeInput_PlaneFromJson()
        {
            var i = JsonDto.Deserialize<GridVolumeInput>(
                "{\"designSource\":\"MatPhang\",\"plane\":{\"z0\":5.5,\"slopeXPercent\":0.5},\"boundaryHandle\":\"2A3F\",\"cellSize\":10}");
            Assert.Equal(DesignSource.MatPhang, i.DesignSource);
            Assert.Equal(5.5, i.Plane!.Z0);
            Assert.Equal(10, i.CellSize);
            Assert.Equal(GridVolumeMethod.TamGiac, i.Method);
        }
    }
}

namespace YFaster.Core.Tests
{
    using System.Collections.Generic;
    using YFaster.Core.ThongKe;

    public class LayerStatsTests
    {
        [Fact]
        public void GroupsCaseInsensitive_SkipsInvalid()
        {
            var r = LayerStatsBuilder.Build(new[]
            {
                new KeyValuePair<string, double>("D300", 10),
                new KeyValuePair<string, double>("d300", 5),
                new KeyValuePair<string, double>("D400", double.NaN),
                new KeyValuePair<string, double>("A", 1),
            }, 2);
            Assert.Equal(2, r.Groups.Count);
            Assert.Equal(15, r.Groups[1].Total);
            Assert.Equal(3, r.ObjectCount);
            Assert.Equal(3, r.Skipped);
            Assert.Equal(16, r.Total);
        }

        [Fact]
        public void LayerFilter_EmptyAcceptsAll()
        {
            Assert.True(LayerStatsBuilder.LayerFilter(null)("x"));
            var f = LayerStatsBuilder.LayerFilter(new[] { "D300" });
            Assert.True(f("d300"));
            Assert.False(f("D400"));
        }
    }
}
