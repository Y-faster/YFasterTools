using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YFaster.Core.Cad;
using YFaster.Core.Export;
using Xunit;

namespace YFaster.Core.Tests
{
    public class CadCommandNameTests
    {
        // Lệnh khối CAD đợt 1 (file riêng để không đụng danh sách chung trong CoreTests).
        [Theory]
        [InlineData("YT_DEMBLOCK")]
        [InlineData("YT_KHUNGTEN")]
        [InlineData("YT_IN_PDF")]
        [InlineData("YT_CAIDAT")]
        [InlineData("YT_KHUNGTEN_MAU")]
        public void CadCommands_AreSafeForVietnameseKeyboard(string name) =>
            Assert.True(CommandNameRules.IsValid(name), string.Join("; ", CommandNameRules.Check(name)));
    }

    public class WildcardAndNaturalSortTests
    {
        [Theory]
        [InlineData("KHUNG_A3", "KHUNG*", true)]
        [InlineData("khung_a3", "KHUNG*", true)]
        [InlineData("KT_A1", "KHUNG*,KT_A?", true)]
        [InlineData("KT_A10", "KHUNG*,KT_A?", false)]
        [InlineData("DEN", "", true)]
        [InlineData("DEN.1", "DEN.?", true)]
        [InlineData("DENX1", "DEN.?", false)]
        public void Wildcard(string name, string pattern, bool expected) =>
            Assert.Equal(expected, WildcardMatcher.IsMatch(name, pattern));

        [Fact]
        public void NaturalOrder()
        {
            var list = new List<string> { "TO 10", "TO 2", "to 1", "TO 02A" };
            list.Sort(NaturalStringComparer.Instance);
            Assert.Equal(new[] { "to 1", "TO 2", "TO 02A", "TO 10" }, list);
        }
    }

    public class BlockCounterTests
    {
        private static BlockInstance B(string name, string layer, params (string Tag, string Value)[] attrs) => new BlockInstance
        {
            Name = name,
            Layer = layer,
            Attributes = attrs.Select(a => new AttributeValue(a.Tag, a.Value)).ToList(),
        };

        private static List<BlockInstance> Sample() => new List<BlockInstance>
        {
            B("DEN_LED", "E-DEN", ("CONGSUAT", "100W")),
            B("DEN_LED", "E-DEN", ("CONGSUAT", "150W")),
            B("den_led", "E-DEN-2", ("CONGSUAT", "100W")),
            B("TRU_BTLT", "E-TRU"),
            B("HO_GA", "D-HOGA", ("LOAI", "A")),
        };

        [Fact]
        public void GroupsByName_CaseInsensitive()
        {
            var r = BlockCounter.Group(Sample(), new BlockCountOptions());
            Assert.Equal(5, r.Total);
            Assert.Equal(3, r.DistinctNames);
            Assert.Equal(3, r.Groups.Count);
            Assert.Equal(3, r.Groups.Single(g => g.Name == "DEN_LED").Count);
            Assert.Equal(new[] { "CONGSUAT", "LOAI" }, r.AttributeTags);
        }

        [Fact]
        public void GroupsByLayerAndAttribute()
        {
            var r = BlockCounter.Group(Sample(), new BlockCountOptions { GroupByLayer = true, GroupByAttribute = "congsuat", NameFilter = "DEN*,TRU*" });
            Assert.Equal(4, r.Total);
            Assert.Contains(r.Groups, g => g.Name == "DEN_LED" && g.Layer == "E-DEN" && g.AttributeValue == "100W" && g.Count == 1);
            Assert.Contains(r.Groups, g => g.Name == "DEN_LED" && g.Layer == "E-DEN" && g.AttributeValue == "150W" && g.Count == 1);
            Assert.Contains(r.Groups, g => g.Layer == "E-DEN-2" && g.Count == 1);
            Assert.Contains(r.Groups, g => g.Name == "TRU_BTLT" && g.AttributeValue == BlockCounter.MissingAttribute);
        }

        [Fact]
        public void FiltersByLayer()
        {
            var r = BlockCounter.Group(Sample(), new BlockCountOptions { Layers = new[] { "e-den" } });
            Assert.Equal(2, r.Total);
        }
    }

    public class TitleBlockTableTests
    {
        private static TitleBlockSheet S(string handle, string space, int tab, params (string, string)[] attrs) => new TitleBlockSheet
        {
            Handle = handle,
            BlockName = "KHUNG_A3",
            Space = space,
            TabOrder = tab,
            Attributes = attrs.Select(a => new AttributeValue(a.Item1, a.Item2)).ToList(),
        };

        private static TitleBlockTable Table() => new TitleBlockTable(new[]
        {
            S("1A", "TO-01", 1, ("TEN_BV", "MẶT BẰNG"), ("SO_TO", ""), ("NGAY", "01/12/2026")),
            S("1B", "TO-02", 2, ("TEN_BV", "TRẮC DỌC"), ("SO_TO", ""), ("NGAY", "")),
            S("1C", "TO-03", 3, ("TEN_BV", "TRẮC NGANG"), ("SO_TO", ""), ("NGAY", ""), ("GHICHU", "x")),
        });

        [Fact]
        public void Tags_AreUnionInOrder()
        {
            Assert.Equal(new[] { "TEN_BV", "SO_TO", "NGAY", "GHICHU" }, Table().Tags);
        }

        [Fact]
        public void MissingTag_IsReadOnly()
        {
            var t = Table();
            Assert.True(t.IsReadOnly(0, "GHICHU"));
            Assert.False(t.Set(0, "GHICHU", "abc"));
            Assert.Null(t.Get(0, "GHICHU"));
        }

        [Fact]
        public void NumberAndFillDown_ProduceChanges()
        {
            var t = Table();
            Assert.Equal(3, t.Number(new[] { 0, 1, 2 }, "SO_TO", "{0:00}/{1:00}"));
            Assert.Equal("02/03", t.Get(1, "SO_TO"));
            Assert.Equal(2, t.FillDown(new[] { 0, 1, 2 }, "NGAY"));
            Assert.Equal("01/12/2026", t.Get(2, "NGAY"));
            var changes = t.Changes();
            Assert.Equal(5, changes.Count); // 3 số tờ + 2 ngày
            Assert.True(t.IsChanged(2, "NGAY"));
            t.AcceptChanges();
            Assert.Empty(t.Changes());
        }

        [Fact]
        public void Number_WithStartAndTotal()
        {
            var t = Table();
            t.Number(new[] { 1, 2 }, "SO_TO", "TỜ {0}/{1}", start: 5, total: 20);
            Assert.Equal("TỜ 5/20", t.Get(1, "SO_TO"));
            Assert.Equal("TỜ 6/20", t.Get(2, "SO_TO"));
            Assert.Equal(string.Empty, t.Get(0, "SO_TO"));
        }

        [Fact]
        public void Number_SubsetKeepsWholeSetTotal()
        {
            var t = Table();
            t.Number(new[] { 1, 2 }, "SO_TO", "{0}/{1}", start: 2);
            Assert.Equal("2/3", t.Get(1, "SO_TO"));
            Assert.Equal("3/3", t.Get(2, "SO_TO"));
        }

        [Fact]
        public void AcceptChanges_KeepsSkippedAsChanged()
        {
            var t = Table();
            t.Set(0, "TEN_BV", "A");
            t.Set(1, "TEN_BV", "B");
            t.AcceptChanges(new[] { new AttributeChange("1B", "ten_bv", "B") });
            Assert.False(t.IsChanged(0, "TEN_BV"));
            Assert.True(t.IsChanged(1, "TEN_BV"));
        }

        [Fact]
        public void Number_BadFormat_Throws()
        {
            Assert.Throws<FormatException>(() => Table().Number(new[] { 0 }, "SO_TO", "{0:00"));
        }

        [Fact]
        public void LockedTag_NotWritable()
        {
            var s = S("2A", "Model", 0, ("TEN_DV", "CÔNG TY"), ("SO_TO", "1"));
            s.LockedTags.Add("TEN_DV");
            var t = new TitleBlockTable(new[] { s });
            Assert.True(t.IsReadOnly(0, "TEN_DV"));
            Assert.False(t.Set(0, "TEN_DV", "KHÁC"));
        }

        [Fact]
        public void ExportThenImport_RoundTripsAndReports()
        {
            var t = Table();
            var headers = t.ExportHeaders();
            var rows = t.ExportRows();
            Assert.Equal(new[] { "Handle", "Không gian", "Block", "TEN_BV", "SO_TO", "NGAY", "GHICHU" }, headers);

            // Sửa ngoài Excel: đổi tên tờ 2, thêm cột lạ, thêm handle lạ, ghi vào ô không có thẻ
            rows[1][3] = "TRẮC DỌC TUYẾN 1";
            rows[0][6] = "không có thẻ";
            headers.Add("CỘT_LẠ");
            foreach (var r in rows) r.Add("?");
            rows.Add(new List<string> { "FFFF", "", "", "", "", "", "", "" });

            var t2 = Table();
            var rep = t2.Import(headers, rows.Select(r => (IReadOnlyList<string?>)r.Cast<string?>().ToList()));
            Assert.Equal(1, rep.Updated);
            Assert.Equal(new[] { "CỘT_LẠ" }, rep.UnknownTags);
            Assert.Equal(new[] { "FFFF" }, rep.UnknownHandles);
            Assert.Equal("TRẮC DỌC TUYẾN 1", t2.Get(1, "TEN_BV"));
            Assert.Single(t2.Changes());
        }

        [Fact]
        public void Import_WithoutHandleColumn_Flags()
        {
            var rep = Table().Import(new[] { "TEN_BV" }, new List<IReadOnlyList<string?>>());
            Assert.True(rep.HandleColumnMissing);
        }

        [Fact]
        public void OrderSheets_ByTabThenRows()
        {
            var a = S("A", "Model", 0); a.MinX = 0; a.MinY = 0; a.MaxX = 420; a.MaxY = 297;
            var b = S("B", "Model", 0); b.MinX = 500; b.MinY = 5; b.MaxX = 920; b.MaxY = 302;   // cùng hàng, lệch 5
            var c = S("C", "Model", 0); c.MinX = 0; c.MinY = 400; c.MaxX = 420; c.MaxY = 697;   // hàng trên
            var d = S("D", "TO-01", 1);
            var ordered = TitleBlockTable.OrderSheets(new[] { d, a, b, c });
            Assert.Equal(new[] { "C", "A", "B", "D" }, ordered.Select(s => s.Handle));
        }
    }

    public class SheetSorterTests
    {
        [Fact]
        public void Columns()
        {
            var boxes = new[]
            {
                new Box2(0, 0, 10, 10),     // cột 1 dưới
                new Box2(0, 20, 10, 30),    // cột 1 trên
                new Box2(20, 21, 30, 31),   // cột 2 trên
            };
            Assert.Equal(new[] { 1, 0, 2 }, SheetSorter.Sort(boxes, SheetOrder.Columns));
            Assert.Equal(new[] { 1, 2, 0 }, SheetSorter.Sort(boxes, SheetOrder.Rows));
        }
    }

    public class PaperMatcherTests
    {
        private static readonly string[] Medias =
        {
            "ISO_A4_(210.00_x_297.00_MM)",
            "ISO_full_bleed_A4_(210.00_x_297.00_MM)",
            "ISO_A3_(420.00_x_297.00_MM)",
            "ISO_full_bleed_A3_(420.00_x_297.00_MM)",
            "ISO_full_bleed_A3_(297.00_x_420.00_MM)",
            "ISO_full_bleed_A1_(841.00_x_594.00_MM)",
            "ANSI_B_(17.00_x_11.00_Inches)",
        };

        [Fact]
        public void Parse_MmAndInches()
        {
            var m = MediaInfo.Parse("ANSI_B_(17.00_x_11.00_Inches)")!;
            Assert.Equal(431.8, m.WidthMm, 3);
            Assert.Null(MediaInfo.Parse("Letter"));
        }

        [Fact]
        public void Match_LandscapeA3_PrefersFullBleed_NoRotate()
        {
            var r = PaperMatcher.Match(420, 297, Medias)!;
            Assert.Equal("ISO_full_bleed_A3_(420.00_x_297.00_MM)", r.Media.CanonicalName);
            Assert.False(r.Rotate);
        }

        [Fact]
        public void Match_PortraitA4_NeedsNoRotateWithPortraitMedia()
        {
            var r = PaperMatcher.Match(210, 297, Medias)!;
            Assert.Equal("ISO_full_bleed_A4_(210.00_x_297.00_MM)", r.Media.CanonicalName);
            Assert.False(r.Rotate);
        }

        [Fact]
        public void Match_PortraitA1_RotatesLandscapeMedia()
        {
            var r = PaperMatcher.Match(594, 841, Medias)!;
            Assert.Contains("A1", r.Media.CanonicalName);
            Assert.True(r.Rotate);
        }

        [Fact]
        public void Match_MetreUnits()
        {
            var r = PaperMatcher.Match(0.42, 0.297, Medias)!;
            Assert.Contains("A3", r.Media.CanonicalName);
        }

        [Fact]
        public void Match_OutsideTolerance_ReturnsNull()
        {
            Assert.Null(PaperMatcher.Match(500, 297, Medias));
        }

        [Fact]
        public void FindByName_ShortName()
        {
            Assert.Equal("ISO_full_bleed_A3_(420.00_x_297.00_MM)", PaperMatcher.FindByName(Medias, "A3"));
            Assert.Equal("ISO_A4_(210.00_x_297.00_MM)", PaperMatcher.FindByName(Medias, "iso_a4_(210.00_x_297.00_mm)"));
            Assert.Null(PaperMatcher.FindByName(Medias, "A0"));
        }

        [Fact]
        public void Describe()
        {
            Assert.Equal("A3 ngang (420 × 297 mm, không lề)", PaperMatcher.Describe("ISO_full_bleed_A3_(420.00_x_297.00_MM)"));
        }
    }

    public class FileNamePatternTests
    {
        [Fact]
        public void Format_ReplacesTokens()
        {
            var attrs = new[] { new AttributeValue("SO_BV", "GT-01") };
            Assert.Equal("DuAn_005_GT-01_TO-05",
                FileNamePattern.Format("{BanVe}_{STT}_{TT:so_bv}_{Layout}", "DuAn", "TO-05", 5, 120, attrs));
            Assert.Equal("DuAn_02", FileNamePattern.Format("{BanVe}_{STT}", "DuAn", "", 2, 9));
            Assert.Equal("A_{LA}", FileNamePattern.Format("A_{LA}", "x", "y", 1, 1));
        }

        [Fact]
        public void Sanitize_AndUnique()
        {
            Assert.Equal("MB_1_2 tờ_", FileNamePattern.Sanitize("MB/1:2 tờ?"));
            Assert.Equal("BanIn", FileNamePattern.Sanitize("  ..  "));
            Assert.Equal(new[] { "a", "A_2", "b", "a_3" }, FileNamePattern.MakeUnique(new[] { "a", "A", "b", "a" }));
        }
    }

    public class XlsxReaderTests
    {
        [Fact]
        public void ReadsBackWorkbookWrittenByXlsxWriter()
        {
            var wb = new XlsxWorkbook();
            var sh = wb.AddSheet("Khung tên");
            sh.Headers.AddRange(new[] { "Handle", "TEN_BV", "SO" });
            sh.AddRow("1A", "MẶT BẰNG <&>", 1.5);
            sh.AddRow("1B", "", 2);
            var other = wb.AddSheet("Khác");
            other.AddRow("x");

            using (var ms = new MemoryStream())
            {
                wb.Save(ms);
                ms.Position = 0;
                var grid = XlsxReader.ReadSheet(ms);
                int h = grid.FindIndex(r => r.Count > 0 && r[0] == "Handle");
                Assert.True(h >= 0);
                Assert.Equal(new[] { "Handle", "TEN_BV", "SO" }, grid[h]);
                Assert.Equal(new[] { "1A", "MẶT BẰNG <&>", "1.5" }, grid[h + 1]);
                Assert.Equal("1B", grid[h + 2][0]);
                Assert.Equal("2", grid[h + 2][2]);

                ms.Position = 0;
                var g2 = XlsxReader.ReadSheet(ms, "khác");
                Assert.Equal("x", g2.Last(r => r.Count > 0)[0]);
            }
        }

        [Fact]
        public void ReadsSharedStringsAndDates()
        {
            // Gói .xlsx tối thiểu kiểu Excel: chuỗi chia sẻ, rich text, ô ngày (numFmtId 14), ô trống xen giữa.
            using (var ms = new MemoryStream())
            {
                using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, true))
                {
                    void Add(string name, string xml)
                    {
                        var e = zip.CreateEntry(name);
                        using (var w = new StreamWriter(e.Open(), new System.Text.UTF8Encoding(false))) w.Write(xml);
                    }
                    const string ns = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"";
                    const string rns = "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"";
                    Add("xl/workbook.xml", "<workbook " + ns + " " + rns + "><sheets><sheet name=\"S1\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                    Add("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"x\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
                    Add("xl/sharedStrings.xml", "<sst " + ns + "><si><t>Handle</t></si><si><r><t>Ngày </t></r><r><t>vẽ</t></r><rPh><t>x</t></rPh></si></sst>");
                    Add("xl/styles.xml", "<styleSheet " + ns + "><cellXfs count=\"2\"><xf numFmtId=\"0\"/><xf numFmtId=\"14\"/></cellXfs></styleSheet>");
                    Add("xl/worksheets/sheet1.xml", "<worksheet " + ns + "><sheetData>"
                        + "<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c><c r=\"C1\" t=\"s\"><v>1</v></c></row>"
                        + "<row r=\"3\"><c r=\"A3\" t=\"inlineStr\"><is><t>1A</t></is></c><c r=\"C3\" s=\"1\"><v>46371</v></c></row>"
                        + "</sheetData></worksheet>");
                }
                ms.Position = 0;
                var grid = XlsxReader.ReadSheet(ms);
                Assert.Equal(3, grid.Count);
                Assert.Equal(new[] { "Handle", "", "Ngày vẽ" }, grid[0]);
                Assert.Empty(grid[1]);
                Assert.Equal("1A", grid[2][0]);
                Assert.Equal("15/12/2026", grid[2][2]);
            }
        }
    }

    public class CadSettingsTests
    {
        [Fact]
        public void RoundTrip_AndCorruptFileFallsBack()
        {
            string dir = Path.Combine(Path.GetTempPath(), "yt-cad-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, CadSettings.FileName);
            try
            {
                var s = new CadSettings { TitleBlockNames = "KHUNG*", CombineToOneFile = false, ModelSheetOrder = SheetOrder.Columns, PdfDevice = "" };
                s.Save(path);
                var r = CadSettings.Load(path, out var err);
                Assert.Null(err);
                Assert.Equal("KHUNG*", r.TitleBlockNames);
                Assert.False(r.CombineToOneFile);
                Assert.Equal(SheetOrder.Columns, r.ModelSheetOrder);
                Assert.Equal(CadSettings.DefaultDevice, r.PdfDevice); // chuỗi rỗng → mặc định

                File.WriteAllText(path, "{ hỏng");
                var bad = CadSettings.Load(path, out err);
                Assert.NotNull(err);
                Assert.Equal(CadSettings.DefaultDevice, bad.PdfDevice);

                Assert.Equal("{0:00}/{1:00}", new CadSettings().Clone().SheetNumberFormat);
                Assert.Equal("KHUNG*", r.EffectivePlotFrameNames);
                r.PlotFrameNames = "KT_IN";
                Assert.Equal("KT_IN", r.EffectivePlotFrameNames);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}

namespace YFaster.Core.Tests
{
    using System.Collections.Generic;
    using System.Linq;
    using YFaster.Core.Cad;
    using Xunit;

    public class TextFieldMatcherTests
    {
        private static TextFrameTemplate Template() => new TextFrameTemplate
        {
            FrameName = "KHUNG_A3",
            Fields = new List<TextFieldDef>
            {
                new TextFieldDef { Name = "TEN", AnchorX = 300, AnchorY = 40, MinX = 300, MinY = 40, MaxX = 380, MaxY = 43, Height = 3 },
                new TextFieldDef { Name = "SO_TO", AnchorX = 400, AnchorY = 10, MinX = 400, MinY = 10, MaxX = 410, MaxY = 12.5, Height = 2.5 },
            },
        };

        [Fact]
        public void Match_PicksTextInsideCell_NearestAnchor()
        {
            var r = TextFieldMatcher.Match(Template(), new[]
            {
                new TextCandidate("A", 301, 40.5, "MẶT BẰNG"),
                new TextCandidate("B", 300, 30, "Ô khác"),
                new TextCandidate("C", 401, 10.2, "01/12"),
                new TextCandidate("D", 900, 10, "xa"),
            });
            Assert.Equal("A", r["TEN"].Handle);
            Assert.Equal("C", r["SO_TO"].Handle);
        }

        [Fact]
        public void Match_EmptyCell_HasNoKey_AndTextUsedOnce()
        {
            var t = Template();
            t.Fields[1].AnchorX = 301; t.Fields[1].MinX = 300; t.Fields[1].MaxX = 380; t.Fields[1].AnchorY = 41; t.Fields[1].MinY = 40; t.Fields[1].MaxY = 43;
            var r = TextFieldMatcher.Match(t, new[] { new TextCandidate("A", 301, 41, "x") });
            Assert.Single(r);
            Assert.Equal("SO_TO", r.Keys.Single());
        }

        [Fact]
        public void NormalizeName_UpperUnderscoreUnique()
        {
            Assert.Equal("TEN_BAN_VE", TextFieldMatcher.NormalizeName(" ten ban ve ", new string[0], 1));
            Assert.Equal("TEN_2", TextFieldMatcher.NormalizeName("ten", new[] { "TEN" }, 2));
            Assert.Equal("O3", TextFieldMatcher.NormalizeName("", new string[0], 3));
        }

        [Fact]
        public void Settings_TextTemplates_RoundTrip()
        {
            var s = new CadSettings();
            s.SetTextTemplate(Template());
            var c = s.Clone();
            var t = c.FindTextTemplate("khung_a3");
            Assert.NotNull(t);
            Assert.Equal(2, t!.Fields.Count);
            Assert.Equal(2.5, t.Fields[1].Height);
        }

        [Fact]
        public void Match_EmptyCell_DoesNotTakeTextOfNextRow()
        {
            var r = TextFieldMatcher.Match(Template(), new[] { new TextCandidate("A", 300, 36, "TỈ LỆ") });
            Assert.Empty(r);
        }

        [Fact]
        public void MatchAll_OverlappingFrames_TextBelongsToOneFrame()
        {
            var c = new[] { new TextCandidate("A", 300, 40, "x") };
            var r = TextFieldMatcher.MatchAll(new[]
            {
                new KeyValuePair<TextFrameTemplate, IEnumerable<TextCandidate>>(Template(), c),
                new KeyValuePair<TextFrameTemplate, IEnumerable<TextCandidate>>(Template(), c),
            });
            Assert.Equal(1, r.Sum(d => d.Count));
        }

        [Fact]
        public void FindSameCell_And_FrameSize()
        {
            var t = Template();
            Assert.Equal("TEN", TextFieldMatcher.FindSameCell(t, new TextFieldDef { AnchorX = 300.1, AnchorY = 40, Height = 3 })!.Name);
            Assert.Null(TextFieldMatcher.FindSameCell(t, new TextFieldDef { AnchorX = 300, AnchorY = 34, Height = 3 }));
            Assert.True(TextFieldMatcher.SameFrameSize(t, 1, 1)); // mẫu cũ chưa có kích thước
            t.FrameWidth = 420; t.FrameHeight = 297;
            Assert.True(TextFieldMatcher.SameFrameSize(t, 297, 420));
            Assert.False(TextFieldMatcher.SameFrameSize(t, 841, 594));
        }

        [Theory]
        [InlineData("MẶT BẰNG", "CẮT\nDỌC", "CẮT\\PDỌC")]
        [InlineData("{\\fArial|b1|i0;\\H1.2x;MẶT\\PBẰNG}", "A{1}", "{\\fArial|b1|i0;\\H1.2x;A\\{1\\}}")]
        [InlineData("\\pxqc;\\LTÊN\\l", "MỚI", "\\pxqc;\\LMỚI\\l")]
        [InlineData("", "MỚI", "MỚI")]
        [InlineData("MẶT {\\C1;BẰNG}", "MỚI", null)]
        [InlineData("{\\C1;MẶT} BẰNG", "MỚI", null)]
        [InlineData("TỈ LỆ \\S1/100;", "MỚI", null)]
        public void MText_ReplaceText_KeepsOuterFormat(string contents, string value, string? expected)
        {
            Assert.Equal(expected, MTextContents.ReplaceText(contents, value));
        }

        [Fact]
        public void ExcelRoundTrip_NewLineStyle_IsNotAChange()
        {
            var sheet = new TitleBlockSheet { Handle = "1A" };
            sheet.Attributes.Add(new AttributeValue("TEN", "MẶT BẰNG\r\nNÚT GIAO"));
            var table = new TitleBlockTable(new[] { sheet });
            var rep = table.Import(new[] { "Handle", "TEN" }, new[] { new[] { "1A", "MẶT BẰNG\nNÚT GIAO" } });
            Assert.Equal(0, rep.Updated);
            Assert.Empty(table.Changes());
        }

        [Fact]
        public void Settings_SaveKeepingTemplates_And_BackupOfBrokenFile()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "yf_" + System.Guid.NewGuid().ToString("N"));
            string path = System.IO.Path.Combine(dir, "cad.settings.json");
            try
            {
                var s = new CadSettings();
                s.SetTextTemplate(Template());
                s.Save(path);
                new CadSettings { DefaultPaper = "A1" }.SaveKeepingTemplates(path); // như bấm "Mặc định" rồi Lưu
                var back = CadSettings.Load(path, out var error);
                Assert.Null(error);
                Assert.Equal("A1", back.DefaultPaper);
                Assert.NotNull(back.FindTextTemplate("KHUNG_A3"));

                System.IO.File.WriteAllText(path, "{hỏng");
                new CadSettings().Save(path);
                Assert.Equal("{hỏng", System.IO.File.ReadAllText(path + ".bak"));
            }
            finally { System.IO.Directory.Delete(dir, true); }
        }
    }
}
