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

        [Fact]
        public void Csv_CustomSeparator_UsesSemicolon()
        {
            var csv = TabularText.ToCsv(new[] { "A", "B" }, new[] { new[] { "1", "2" } }, ';');
            Assert.StartsWith("A;B", csv);
            Assert.Contains("1;2", csv);
        }

        [Fact]
        public void Csv_CustomSeparator_QuotesCellContainingSeparator()
        {
            var csv = TabularText.ToCsv(new[] { "A", "B" }, new[] { new[] { "x;y", "z" } }, ';');
            Assert.Contains("\"x;y\";z", csv);
        }

        [Fact]
        public void Csv_CustomSeparator_DoesNotQuoteComma()
        {
            // Với ';' làm phân cách, dấu phẩy (thập phân vi-VN) không cần nháy kép.
            var csv = TabularText.ToCsv(new[] { "A", "B" }, new[] { new[] { "1,5", "2" } }, ';');
            Assert.Contains("1,5;2", csv);
            Assert.DoesNotContain("\"", csv);
        }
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
        [InlineData("YT_DANHMUC")]
        [InlineData("YT_GIAODIEN")]
        [InlineData("YT_DIENTICH")]
        [InlineData("YT_KS_NHAPDIEM")]
        [InlineData("YT_KS_SOATDIEM")]
        [InlineData("YT_KS_CHUDIEM")]
        [InlineData("YT_KS_TAOMAT")]
        [InlineData("YT_KS_BANGTOADO")]
        [InlineData("YT_SN_KHOILUONG")]
        [InlineData("YT_SN_DOCDOC")]
        [InlineData("YT_SN_LO")]
        [InlineData("YT_SN_LUOI")]
        [InlineData("YT_SN_TINHLAI")]
        [InlineData("YT_SN_KLNHANH")]
        [InlineData("YT_SN_QUANLY")]
        [InlineData("YT_SN_CHENBANG")]
        [InlineData("YT_SN_PHANCACH")]
        [InlineData("YT_SN_XOALO")]
        [InlineData("YT_SN_GOPO")]
        [InlineData("YT_SN_HIENTHI")]
        [InlineData("YT_SN_NHANLO")]
        [InlineData("YT_SN_CANBANG")]
        [InlineData("YT_SN_TOMAU")]
        [InlineData("YT_SN_BIENMAT")]
        [InlineData("YT_GT_COC")]
        [InlineData("YT_GT_CONG")]
        [InlineData("YT_GT_BANGCOC")]
        public void ExistingCommands_AreSafeForVietnameseKeyboard(string name) =>
            Assert.True(CommandNameRules.IsValid(name), string.Join("; ", CommandNameRules.Check(name)));

        // Tên lệnh ví dụ trong README/docs cũng phải hợp lệ để người đọc không chép theo tên sai.
        [Theory]
        [InlineData("YT_DEM_TB")]
        public void DocExamples_AreSafeForVietnameseKeyboard(string name) =>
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
        [InlineData("YT_DEMSO")]     // S sau nguyên âm (ví dụ cũ trong README)
        public void Rejects_NamesBrokenByTelexOrVni(string name) =>
            Assert.False(CommandNameRules.IsValid(name));
    }
}
