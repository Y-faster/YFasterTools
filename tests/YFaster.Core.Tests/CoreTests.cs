using System.Linq;
using Xunit;
using YFaster.Core;

namespace YFaster.Core.Tests
{
    public class StationFormatterTests
    {
        [Theory]
        [InlineData(0, "Km0+000.00")]
        [InlineData(125.5, "Km0+125.50")]
        [InlineData(1234.567, "Km1+234.57")]
        [InlineData(999.999, "Km1+000.00")]
        [InlineData(-10, "-Km0+010.00")]
        [InlineData(12000, "Km12+000.00")]
        public void Format_Default(double st, string expected) => Assert.Equal(expected, StationFormatter.Format(st));

        [Fact]
        public void Format_ZeroDecimals() => Assert.Equal("Km2+346", StationFormatter.Format(2345.6, 0));
    }

    public class LengthSummaryTests
    {
        [Fact]
        public void GroupsByLayer_CaseInsensitive_SkipsInvalid()
        {
            var items = new[]
            {
                new LengthItem("D300", "LINE", 10),
                new LengthItem("d300", "ARC", 5.5),
                new LengthItem("D400", "LWPOLYLINE", 20),
                new LengthItem("D400", "LINE", double.NaN),
            };
            var g = LengthSummary.ByLayer(items);
            Assert.Equal(2, g.Count);
            Assert.Equal(15.5, g.Single(x => x.Layer == "D300").TotalLength, 6);
            Assert.Equal(2, g.Single(x => x.Layer == "D300").Count);
            Assert.Equal(35.5, LengthSummary.Total(g), 6);
        }
    }

    public class TabularTextTests
    {
        [Fact]
        public void Csv_QuotesSpecialChars()
        {
            var csv = TabularText.ToCsv(new[] { "A", "B" }, new[] { new[] { "x,y", "say \"hi\"" } });
            Assert.Contains("\"x,y\",\"say \"\"hi\"\"\"", csv);
        }
    }

    public class RibbonLayoutTests
    {
        [Fact]
        public void HidesCivilOnlyCommands_WhenNotCivil3D_AndKeepsAllPanels()
        {
            var cmds = new[]
            {
                new CommandDescriptor("YT_B", new RibbonCommandAttribute(Discipline.Chung, "B") { Order = 20 }),
                new CommandDescriptor("YT_A", new RibbonCommandAttribute(Discipline.Chung, "A") { Order = 10 }),
                new CommandDescriptor("YT_C3D", new RibbonCommandAttribute(Discipline.GiaoThong, "C") { RequiresCivil3D = true }),
            };
            var acad = RibbonLayout.Group(cmds, civil3DLoaded: false);
            Assert.Equal(DisciplineInfo.All.Count, acad.Count);
            Assert.Equal(new[] { "YT_A", "YT_B" }, acad[0].Value.Select(c => c.GlobalName));
            Assert.Empty(acad.Single(p => p.Key.Discipline == Discipline.GiaoThong).Value);

            var c3d = RibbonLayout.Group(cmds, civil3DLoaded: true);
            Assert.Single(c3d.Single(p => p.Key.Discipline == Discipline.GiaoThong).Value);
        }

        [Fact]
        public void Macro_UsesUnderscoreDotPrefix() =>
            Assert.Equal("_.YT_X ", new CommandDescriptor("YT_X", new RibbonCommandAttribute(Discipline.Dien, "X")).Macro);
    }
}

namespace YFaster.Core.Tests
{
    public class CommandNameRulesTests
    {
        // Danh sách lệnh hiện có: thêm lệnh mới thì thêm tên vào đây để CI kiểm tra.
        [Theory]
        [InlineData("YT_TONGDAI")]
        [InlineData("YT_C3D_TUYEN")]
        [InlineData("YT_ABOUT")]
        [InlineData("YT_RIBBON")]
        public void ExistingCommands_AreSafeForVietnameseKeyboard(string name) =>
            Assert.True(CommandNameRules.IsValid(name), string.Join("; ", CommandNameRules.Check(name)));

        [Theory]
        [InlineData("YF_TONGDAI")]   // YF -> Ỳ, và sai tiền tố
        [InlineData("YT_DIENS")]     // S sau nguyên âm -> dấu sắc
        [InlineData("YT_CAX")]       // X -> dấu ngã
        [InlineData("YT_WALL")]      // W -> Ư
        [InlineData("YT_DDUONG")]    // DD -> Đ
        [InlineData("YT_VEE")]       // EE -> Ê
        [InlineData("YT_ONG2")]      // VNI: số sau nguyên âm
        [InlineData("YT_ỐNG")]       // ký tự có dấu
        public void Rejects_NamesBrokenByTelexOrVni(string name) =>
            Assert.False(CommandNameRules.IsValid(name));
    }
}
