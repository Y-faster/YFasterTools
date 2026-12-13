using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YFaster.Core;
using YFaster.Core.GiaoThong;

namespace YFaster.Core.Tests
{
    public class AlignmentListBuilderTests
    {
        private static AlignmentInfo A(string name, double start, double end, string type = "Centerline") =>
            new AlignmentInfo { Name = name, StartStation = start, EndStation = end, Length = end - start, Type = type };

        private static List<AlignmentInfo> Raw() => new List<AlignmentInfo>
        {
            A("Tuyến N3", 0, 450.25),
            A("Nhánh rẽ B", 100, 180, "Offset"),
            A("tuyến N1", 0, 1234.567),
            A("Tuyến N2", 50, 300),
        };

        [Fact]
        public void NullRaw_Throws() =>
            Assert.Throws<ArgumentNullException>(() => AlignmentListBuilder.Build(null!, null));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void EmptyFilter_ReturnsAll(string? filter)
        {
            var r = AlignmentListBuilder.Build(Raw(), new AlignmentListInput { NameContains = filter });
            Assert.Equal(4, r.Count);
            Assert.Equal(4, r.Items.Count);
        }

        [Fact]
        public void NullInput_ReturnsAll() =>
            Assert.Equal(4, AlignmentListBuilder.Build(Raw(), null).Count);

        [Fact]
        public void Filter_CaseInsensitive()
        {
            var r = AlignmentListBuilder.Build(Raw(), new AlignmentListInput { NameContains = "TUYẾN" });
            Assert.Equal(3, r.Count);
            Assert.DoesNotContain(r.Items, i => i.Name == "Nhánh rẽ B");

            r = AlignmentListBuilder.Build(Raw(), new AlignmentListInput { NameContains = "n1" });
            Assert.Equal("tuyến N1", Assert.Single(r.Items).Name);
        }

        [Fact]
        public void Filter_NoMatch_Empty()
        {
            var r = AlignmentListBuilder.Build(Raw(), new AlignmentListInput { NameContains = "khong co" });
            Assert.Empty(r.Items);
            Assert.Equal(0, r.Count);
            Assert.Equal(0.0, r.TotalLength);
        }

        [Fact]
        public void SortedByName_IgnoreCase()
        {
            var r = AlignmentListBuilder.Build(Raw(), null);
            var expected = Raw().Select(i => i.Name).OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToArray();
            Assert.Equal(expected, r.Items.Select(i => i.Name).ToArray());

            var tuyen = AlignmentListBuilder.Build(Raw(), new AlignmentListInput { NameContains = "tuyến" });
            Assert.Equal(new[] { "tuyến N1", "Tuyến N2", "Tuyến N3" }, tuyen.Items.Select(i => i.Name).ToArray());
        }

        [Fact]
        public void CountAndTotalLength()
        {
            var r = AlignmentListBuilder.Build(Raw(), null);
            Assert.Equal(4, r.Count);
            Assert.Equal(450.25 + 80 + 1234.567 + 250, r.TotalLength, 9);

            var f = AlignmentListBuilder.Build(Raw(), new AlignmentListInput { NameContains = "N2" });
            Assert.Equal(1, f.Count);
            Assert.Equal(250.0, f.TotalLength, 9);
        }

        [Fact]
        public void StationText_UsesStationFormatter()
        {
            var r = AlignmentListBuilder.Build(Raw(), null);
            foreach (var i in r.Items)
            {
                Assert.Equal(StationFormatter.Format(i.StartStation), i.StartStationText);
                Assert.Equal(StationFormatter.Format(i.EndStation), i.EndStationText);
            }
            var n1 = r.Items.Single(i => i.Name == "tuyến N1");
            Assert.Equal("Km0+000.00", n1.StartStationText);
            Assert.Equal("Km1+234.57", n1.EndStationText);
        }

        [Fact]
        public void CopiesOtherFields()
        {
            var b = AlignmentListBuilder.Build(Raw(), null).Items.Single(i => i.Name == "Nhánh rẽ B");
            Assert.Equal(100.0, b.StartStation);
            Assert.Equal(180.0, b.EndStation);
            Assert.Equal(80.0, b.Length);
            Assert.Equal("Offset", b.Type);
        }

        [Fact]
        public void DoesNotModifyInput()
        {
            var raw = Raw();
            var originalOrder = raw.Select(i => i.Name).ToArray();
            var input = new AlignmentListInput { NameContains = "tuyến" };
            var r = AlignmentListBuilder.Build(raw, input);

            Assert.Equal(originalOrder, raw.Select(i => i.Name).ToArray());
            Assert.Equal(4, raw.Count);
            Assert.All(raw, i =>
            {
                Assert.Equal(string.Empty, i.StartStationText);
                Assert.Equal(string.Empty, i.EndStationText);
            });
            Assert.Equal("tuyến", input.NameContains);
            // Kết quả là bản sao, không phải chính đối tượng đầu vào
            Assert.All(r.Items, i => Assert.DoesNotContain(raw, x => ReferenceEquals(x, i)));

            r.Items[0].Name = "đổi";
            Assert.DoesNotContain(raw, x => x.Name == "đổi");
        }

        [Fact]
        public void EmptyRaw()
        {
            var r = AlignmentListBuilder.Build(Array.Empty<AlignmentInfo>(), null);
            Assert.Empty(r.Items);
            Assert.Equal(0, r.Count);
            Assert.Equal(0.0, r.TotalLength);
        }
    }
}
