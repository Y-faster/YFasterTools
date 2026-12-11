using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using YFaster.Core.Json;
using YFaster.Core.Standards;

namespace YFaster.Core.Tests
{
    public class StandardsConfigTests
    {
        private const string SampleJson = @"{
  ""schemaVersion"": ""1"",
  ""items"": [
    { ""id"": ""tn.doc_toi_thieu_d300"", ""description"": ""Độ dốc tối thiểu cống D300"", ""value"": 0.0033, ""unit"": ""‰"",
      ""standard"": ""TCVN 7957:2023"", ""clause"": ""Bảng 5"", ""status"": ""ChuaDoiChieu"" },
    { ""id"": ""tn.do_sau_chon"", ""description"": ""Độ sâu chôn cống dưới đường xe chạy"", ""value"": null, ""unit"": ""m"",
      ""standard"": ""TCVN 7957:2023"", ""clause"": ""Điều 8.2.5"", ""status"": ""ChuaDoiChieu"" },
    { ""id"": ""gt.r_min_v60"", ""description"": ""Bán kính đường cong nằm tối thiểu V=60"", ""value"": 125, ""unit"": ""m"",
      ""standard"": ""TCVN 13592:2022"", ""clause"": ""Bảng 10"", ""status"": ""DaDoiChieu"", ""verifiedBy"": ""Yan 11/12/2026"" }
  ]
}";

        private static StandardThreshold Item(string id, double? value = 1, string unit = "m", string standard = "TCVN X",
            VerificationStatus status = VerificationStatus.ChuaDoiChieu, string? verifiedBy = null, string clause = "Điều 1",
            string description = "") =>
            new StandardThreshold
            {
                Id = id, Value = value, Unit = unit, Standard = standard, Clause = clause,
                Status = status, VerifiedBy = verifiedBy, Description = description,
            };

        private static StandardsConfig Config(params StandardThreshold[] items) =>
            StandardsConfig.Parse(JsonDto.Serialize(new StandardsFile { Items = items.ToList() }));

        [Fact]
        public void Parse_ReadsItems()
        {
            var c = StandardsConfig.Parse(SampleJson);
            Assert.Equal(3, c.Items.Count);
            Assert.Equal(new[] { "tn.doc_toi_thieu_d300", "tn.do_sau_chon", "gt.r_min_v60" }, c.Items.Select(i => i.Id).ToArray());
            var first = c.Items[0];
            Assert.Equal("Độ dốc tối thiểu cống D300", first.Description);
            Assert.Equal(0.0033, first.Value);
            Assert.Equal("‰", first.Unit);
            Assert.Equal("TCVN 7957:2023", first.Standard);
            Assert.Equal("Bảng 5", first.Clause);
            Assert.Equal(VerificationStatus.ChuaDoiChieu, first.Status);
            Assert.Null(c.Items[1].Value);
            Assert.Equal(VerificationStatus.DaDoiChieu, c.Items[2].Status);
            Assert.Equal("Yan 11/12/2026", c.Items[2].VerifiedBy);
        }

        [Fact]
        public void Parse_SyntaxError_Throws() =>
            Assert.ThrowsAny<FormatException>(() => StandardsConfig.Parse("{\"items\":[}"));

        [Fact]
        public void TryGet_CaseInsensitive()
        {
            var c = StandardsConfig.Parse(SampleJson);
            Assert.True(c.TryGet("TN.DOC_TOI_THIEU_D300", out var t));
            Assert.Equal("tn.doc_toi_thieu_d300", t.Id);
            Assert.True(c.TryGet("Gt.R_Min_V60", out t));
            Assert.Equal(125.0, t.Value);
            Assert.False(c.TryGet("khong.co", out _));
        }

        [Fact]
        public void GetValue_UnknownId_Throws()
        {
            var c = StandardsConfig.Parse(SampleJson);
            var ex = Assert.Throws<StandardsException>(() => c.GetValue("khong.co"));
            Assert.Contains("khong.co", ex.Message);
        }

        [Fact]
        public void GetValue_NullValue_ThrowsWithIdStandardClause()
        {
            var c = StandardsConfig.Parse(SampleJson);
            var ex = Assert.Throws<StandardsException>(() => c.GetValue("tn.do_sau_chon"));
            Assert.Contains("tn.do_sau_chon", ex.Message);
            Assert.Contains("TCVN 7957:2023", ex.Message);
            Assert.Contains("Điều 8.2.5", ex.Message);
        }

        [Fact]
        public void GetValue_NullValue_ThrowsEvenWithWarningsList()
        {
            var c = StandardsConfig.Parse(SampleJson);
            Assert.Throws<StandardsException>(() => c.GetValue("tn.do_sau_chon", new List<string>()));
        }

        [Fact]
        public void GetValue_ChuaDoiChieu_AddsWarning()
        {
            var c = StandardsConfig.Parse(SampleJson);
            var warnings = new List<string>();
            Assert.Equal(0.0033, c.GetValue("tn.doc_toi_thieu_d300", warnings));
            var w = Assert.Single(warnings);
            Assert.Contains("tn.doc_toi_thieu_d300", w);
        }

        [Fact]
        public void GetValue_ChuaDoiChieu_NullWarnings_StillReturns()
        {
            var c = StandardsConfig.Parse(SampleJson);
            Assert.Equal(0.0033, c.GetValue("tn.doc_toi_thieu_d300"));
            Assert.Equal(0.0033, c.GetValue("TN.DOC_TOI_THIEU_D300", null));
        }

        [Fact]
        public void GetValue_DaDoiChieu_NoWarning()
        {
            var c = StandardsConfig.Parse(SampleJson);
            var warnings = new List<string>();
            Assert.Equal(125.0, c.GetValue("gt.r_min_v60", warnings));
            Assert.Empty(warnings);
        }

        [Fact]
        public void Merge_ReplacesById_KeepsOrder_AppendsNew()
        {
            var baseCfg = Config(Item("a.x", 1), Item("b.y", 2), Item("c.z", 3));
            var overlay = Config(Item("NEW.ONE", 9), Item("B.Y", 20, unit: "mm"));
            var m = StandardsConfig.Merge(baseCfg, overlay);
            Assert.Equal(4, m.Items.Count);
            Assert.Equal("a.x", m.Items[0].Id);
            Assert.Equal(20.0, m.Items[1].Value);
            Assert.Equal("mm", m.Items[1].Unit);
            Assert.Equal("b.y", m.Items[1].Id, ignoreCase: true);
            Assert.Equal("c.z", m.Items[2].Id);
            Assert.Equal("NEW.ONE", m.Items[3].Id);
            Assert.Equal(9.0, m.Items[3].Value);
        }

        [Fact]
        public void Merge_DoesNotChangeInputs()
        {
            var baseCfg = Config(Item("a.x", 1));
            var overlay = Config(Item("a.x", 5), Item("b.y", 2));
            StandardsConfig.Merge(baseCfg, overlay);
            Assert.Single(baseCfg.Items);
            Assert.Equal(1.0, baseCfg.Items[0].Value);
            Assert.Equal(2, overlay.Items.Count);
        }

        [Fact]
        public void Merge_EmptyOverlay_SameItems()
        {
            var baseCfg = Config(Item("a.x", 1), Item("b.y", 2));
            var m = StandardsConfig.Merge(baseCfg, Config());
            Assert.Equal(new[] { "a.x", "b.y" }, m.Items.Select(i => i.Id).ToArray());
        }

        [Fact]
        public void LoadFiles_DefaultOnly_And_Override()
        {
            string dir = Path.Combine(Path.GetTempPath(), "yt_std_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string def = Path.Combine(dir, "standards.vi.json");
                File.WriteAllText(def, JsonDto.Serialize(new StandardsFile { Items = { Item("a.x", 1), Item("b.y", 2) } }));
                string ovr = Path.Combine(dir, "standards.json");
                File.WriteAllText(ovr, JsonDto.Serialize(new StandardsFile { Items = { Item("A.X", 10), Item("c.z", 3) } }));

                var onlyDefault = StandardsConfig.LoadFiles(def, null);
                Assert.Equal(new[] { "a.x", "b.y" }, onlyDefault.Items.Select(i => i.Id).ToArray());

                var missingOverride = StandardsConfig.LoadFiles(def, Path.Combine(dir, "khong_ton_tai.json"));
                Assert.Equal(2, missingOverride.Items.Count);
                Assert.Equal(1.0, missingOverride.Items[0].Value);

                var merged = StandardsConfig.LoadFiles(def, ovr);
                Assert.Equal(3, merged.Items.Count);
                Assert.Equal(10.0, merged.Items[0].Value);
                Assert.Equal(2.0, merged.Items[1].Value);
                Assert.Equal("c.z", merged.Items[2].Id);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void LoadFiles_MissingDefault_Throws()
        {
            string path = Path.Combine(Path.GetTempPath(), "yt_khong_co_" + Guid.NewGuid().ToString("N") + ".json");
            Assert.ThrowsAny<Exception>(() => StandardsConfig.LoadFiles(path, null));
        }

        [Fact]
        public void LoadFiles_ReadsUtf8Vietnamese()
        {
            string path = Path.Combine(Path.GetTempPath(), "yt_std_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(path, SampleJson, new System.Text.UTF8Encoding(true));
                var c = StandardsConfig.LoadFiles(path, null);
                Assert.Equal("Độ dốc tối thiểu cống D300", c.Items[0].Description);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void Validate_SampleIsValid() =>
            Assert.Empty(StandardsConfig.Parse(SampleJson).Validate());

        [Fact]
        public void Validate_ChuaDoiChieuWithNullValue_IsValid() =>
            Assert.Empty(Config(Item("a.x", value: null)).Validate());

        [Fact]
        public void Validate_EmptyId() =>
            Assert.NotEmpty(Config(Item("a.x"), Item("")).Validate());

        [Fact]
        public void Validate_WhitespaceId() =>
            Assert.NotEmpty(Config(Item("   ")).Validate());

        [Fact]
        public void Validate_DuplicateId_CaseInsensitive()
        {
            var issues = Config(Item("a.x"), Item("A.X")).Validate();
            Assert.NotEmpty(issues);
            Assert.Contains(issues, i => i.IndexOf("a.x", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        [Fact]
        public void Validate_MissingStandard()
        {
            var issues = Config(Item("a.x", standard: "")).Validate();
            Assert.Contains(issues, i => i.Contains("a.x"));
        }

        [Fact]
        public void Validate_MissingUnit()
        {
            var issues = Config(Item("a.x", unit: "")).Validate();
            Assert.Contains(issues, i => i.Contains("a.x"));
        }

        [Fact]
        public void Validate_DaDoiChieu_MissingVerifiedBy()
        {
            var issues = Config(Item("a.x", 1, status: VerificationStatus.DaDoiChieu, verifiedBy: null)).Validate();
            Assert.Contains(issues, i => i.Contains("a.x"));
        }

        [Fact]
        public void Validate_DaDoiChieu_MissingValue()
        {
            var issues = Config(Item("a.x", null, status: VerificationStatus.DaDoiChieu, verifiedBy: "Yan")).Validate();
            Assert.Contains(issues, i => i.Contains("a.x"));
        }

        [Fact]
        public void Validate_DaDoiChieu_Complete_IsValid() =>
            Assert.Empty(Config(Item("a.x", 1, status: VerificationStatus.DaDoiChieu, verifiedBy: "Yan 11/12/2026")).Validate());

        [Fact]
        public void Validate_ReportsEachProblem()
        {
            var issues = Config(
                Item("a.x", unit: ""),
                Item("b.y", standard: ""),
                Item("c.z", 1, status: VerificationStatus.DaDoiChieu)).Validate();
            Assert.True(issues.Count >= 3);
        }
    }

    /// <summary>Kiểm tra file config/standards.vi.json thật trong repo.</summary>
    public class StandardsFileInRepoTests
    {
        private static string FindRepoFile()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "YFaster.sln")))
                dir = dir.Parent;
            Assert.True(dir != null, "Không tìm thấy thư mục chứa YFaster.sln từ " + AppContext.BaseDirectory);
            string path = Path.Combine(dir!.FullName, "config", "standards.vi.json");
            Assert.True(File.Exists(path), "Không có file " + path);
            return path;
        }

        private static StandardsConfig Load() => StandardsConfig.Parse(File.ReadAllText(FindRepoFile()));

        [Fact]
        public void ParsesAndValidates() => Assert.Empty(Load().Validate());

        [Fact]
        public void HasAtLeastTenItems() => Assert.True(Load().Items.Count >= 10, "Cần ít nhất 10 mục.");

        [Fact]
        public void AllItemsUnverifiedWithNullValue()
        {
            Assert.All(Load().Items, i =>
            {
                Assert.True(i.Value == null, i.Id + ": value phải null (chưa đối chiếu tiêu chuẩn).");
                Assert.Equal(VerificationStatus.ChuaDoiChieu, i.Status);
            });
        }

        [Fact]
        public void IdsUnique()
        {
            var ids = Load().Items.Select(i => i.Id).ToList();
            Assert.Equal(ids.Count, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.All(ids, id => Assert.False(string.IsNullOrWhiteSpace(id)));
        }

        [Fact]
        public void EveryItemHasStandardAndClause()
        {
            Assert.All(Load().Items, i =>
            {
                Assert.False(string.IsNullOrWhiteSpace(i.Standard), i.Id);
                Assert.False(string.IsNullOrWhiteSpace(i.Clause), i.Id);
            });
        }
    }
}
