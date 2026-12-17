using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using YFaster.Core.Export;
using YFaster.UI.Controls;
using YFaster.UI.Design;

namespace YFaster.UI.Forms
{
    /// <summary>
    /// Form mẫu giao diện Glass Liquid (lệnh YT_GIAODIEN): palette tuyến, hộp nhập kiểu "Rải cọc", nút thử xuất Excel có tiến trình.
    /// Dùng để duyệt giao diện trên Civil 3D trước khi áp cho từng bộ môn; không đọc hay sửa bản vẽ.
    /// </summary>
    public sealed class GlassGalleryForm : YTFormBase
    {
        private readonly Label _status = new Label();

        public GlassGalleryForm()
        {
            Text = "YFaster · Mẫu giao diện Glass Liquid";
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimumSize = new Size(820, 520);
            ClientSize = new Size(900, 560);
            StartPosition = FormStartPosition.CenterScreen;

            var palette = BuildPalette();
            palette.Dock = DockStyle.Left;
            palette.Width = 260;

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20) };
            var dialog = BuildStakeoutCard();
            dialog.Location = new Point(20, 20);
            dialog.Size = new Size(440, 340);
            body.Controls.Add(dialog);

            var note = new GlassPanel { Location = new Point(480, 20), Size = new Size(120, 340), Padding = new Padding(14) };
            note.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            var noteText = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Cửa sổ này mở không khóa: vẫn pan, zoom, gõ lệnh trên Civil 3D.\n\n" +
                       "Bấm \"Thử xuất Excel\" để xem hộp tiến trình và thông báo hỏi mở tệp.\n\n" +
                       "Token theo design system app KCAD (than chì, kính mờ, cam đất), đã chỉnh cho AutoCAD.",
                Tag = "muted",
            };
            note.Controls.Add(noteText);
            body.Controls.Add(note);
            body.Resize += (s, e) => note.Width = Math.Max(120, body.ClientSize.Width - note.Left - 20);

            _status.Dock = DockStyle.Bottom;
            _status.Height = 26;
            _status.Tag = "muted";
            _status.Padding = new Padding(20, 0, 0, 6);
            _status.Text = "Sẵn sàng.";

            Controls.Add(body);
            Controls.Add(_status);
            Controls.Add(palette);
        }

        private static GlassHost BuildPalette()
        {
            var host = new GlassHost { Padding = new Padding(10) };
            var card = new GlassPanel { Dock = DockStyle.Fill, Padding = new Padding(12) };
            host.Controls.Add(card);

            var caption = new Label { Text = "PALETTE YFASTER", Tag = "muted", Dock = DockStyle.Top, Height = 18 };
            var title = new Label { Text = "Giao thông · Tuyến", Tag = "title", Dock = DockStyle.Top, Height = 26 };

            var tools = new TableLayoutPanel { Dock = DockStyle.Top, Height = 42, ColumnCount = 2, Padding = new Padding(0, 4, 0, 4) };
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            tools.Controls.Add(new GlassButton { Text = "Chọn tuyến", Kind = GlassButtonKind.Primary, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 4, 0) }, 0, 0);
            tools.Controls.Add(new GlassButton { Text = "Rải tất cả", Dock = DockStyle.Fill, Margin = new Padding(4, 0, 0, 0) }, 1, 0);

            var count = new Label { Text = "7 tuyến · 3 đã rải · 4 chưa rải", Tag = "muted", Dock = DockStyle.Top, Height = 24, TextAlign = ContentAlignment.MiddleLeft };

            var list = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
            string[] names = { "Tuyến N1", "Tuyến N2", "Tuyến N3", "Tuyến D1", "Tuyến D2", "Tuyến D3", "Tuyến T5" };
            bool[] done = { true, true, false, false, true, false, false };
            for (int i = 0; i < names.Length; i++) list.Controls.Add(new RouteRow(names[i], done[i]) { Width = 206 });

            var export = new GlassButton { Text = "Xuất Excel tất cả tuyến", Dock = DockStyle.Bottom };

            card.Controls.Add(list);
            card.Controls.Add(count);
            card.Controls.Add(tools);
            card.Controls.Add(title);
            card.Controls.Add(caption);
            card.Controls.Add(export);
            return host;
        }

        private GlassPanel BuildStakeoutCard()
        {
            var card = new GlassPanel { Strong = true, Radius = GlassTokens.RadiusDialog, Padding = new Padding(18, 14, 18, 14) };

            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 9 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

            var head = new Label { Text = "Rải cọc tuyến", Tag = "title", Dock = DockStyle.Fill, Height = 24 };
            var sub = new Label { Text = "Mẫu hộp thoại: không khóa màn hình, chọn tuyến trên bản vẽ.", Tag = "muted", Dock = DockStyle.Fill, Height = 22 };
            grid.Controls.Add(head, 0, 0); grid.SetColumnSpan(head, 2);
            grid.Controls.Add(sub, 0, 1); grid.SetColumnSpan(sub, 2);

            grid.Controls.Add(Caption("Tuyến"), 0, 2);
            var route = Combo("Tuyến N3  (chưa rải)");
            grid.Controls.Add(route, 0, 3);
            var pick = new GlassButton { Text = "Chọn trên màn hình", Dock = DockStyle.Fill, Margin = new Padding(6, 3, 0, 3) };
            pick.Click += (s, e) => _status.Text = "Trong Civil 3D: nút này gọi chọn tuyến trên bản vẽ (Editor.GetEntity) mà không đóng cửa sổ.";
            grid.Controls.Add(pick, 1, 3);

            grid.Controls.Add(Caption("Kiểu cọc (style)"), 0, 4);
            grid.Controls.Add(Caption("Kiểu nhãn (label style)"), 1, 4);
            grid.Controls.Add(Combo("YT_Coc_Chinh"), 0, 5);
            grid.Controls.Add(Combo("YT_Ten_Coc"), 1, 5);

            grid.Controls.Add(Caption("Cọc chi tiết cách (m)"), 0, 6);
            var spacing = new NumericUpDown { Value = 20, Minimum = 1, Maximum = 1000, Dock = DockStyle.Fill, Margin = new Padding(0, 3, 6, 3) };
            grid.Controls.Add(spacing, 0, 7);
            var chk = new CheckBox { Text = "Xóa cọc YFaster cũ", Checked = true, Dock = DockStyle.Fill, Margin = new Padding(6, 6, 0, 3) };
            grid.Controls.Add(chk, 1, 7);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = new Padding(0, 10, 0, 0) };
            var run = new GlassButton { Text = "Rải cọc", Kind = GlassButtonKind.Primary };
            run.Click += (s, e) => _status.Text = "Mẫu giao diện: không rải cọc thật.";
            var excel = new GlassButton { Text = "Thử xuất Excel", Width = 130 };
            excel.Click += (s, e) => TryExport();
            var close = new GlassButton { Text = "Đóng" };
            close.Click += (s, e) => Close();
            buttons.Controls.Add(run);
            buttons.Controls.Add(excel);
            buttons.Controls.Add(close);
            grid.Controls.Add(buttons, 0, 8); grid.SetColumnSpan(buttons, 2);

            for (int i = 0; i < 9; i++) grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            card.Controls.Add(grid);
            return card;
        }

        private static Label Caption(string text) =>
            new Label { Text = text, Tag = "muted", Dock = DockStyle.Fill, Height = 22, TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(0, 6, 6, 0) };

        private static ComboBox Combo(string item)
        {
            var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(0, 3, 6, 3) };
            cb.Items.Add(item);
            cb.SelectedIndex = 0;
            return cb;
        }

        /// <summary>Xuất thử 5 sheet giả lập ra %TEMP% để xem hộp tiến trình và thông báo hoàn thành.</summary>
        private void TryExport()
        {
            string path = Path.Combine(Path.GetTempPath(), "YFaster_MauGiaoDien.xlsx");
            ExportRunner.Run(this, "Xuất bảng thống kê ra Excel", path, (temp, progress, ct) =>
            {
                var wb = new XlsxWorkbook();
                const int sheets = 5, rows = 200;
                for (int s = 1; s <= sheets; s++)
                {
                    var sh = wb.AddSheet("Tuyến " + s);
                    sh.Headers.AddRange(new[] { "Tên cọc", "Lý trình", "X", "Y" });
                    for (int r = 1; r <= rows; r++)
                    {
                        ct.ThrowIfCancellationRequested();
                        sh.AddRow("H" + r, r * 100.0, 1200000.0 + r, 560000.0 + r);
                        if (r % 40 == 0)
                        {
                            int done = (s - 1) * rows + r;
                            progress.Report(new ExportProgress(done * 90 / (sheets * rows),
                                "Đang ghi sheet Tọa độ cọc · Tuyến " + s,
                                "Sheet " + s + "/" + sheets + " · " + done + "/" + sheets * rows + " dòng"));
                            Thread.Sleep(120); // giả lập thời gian đọc dữ liệu
                        }
                    }
                }
                progress.Report(new ExportProgress(95, "Đang lưu tệp…"));
                wb.Save(temp);
                return sheets + " sheet, " + (sheets * rows).ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("vi-VN")) + " dòng";
            }, p => _status.Text = "Đã lưu: " + p);
        }

        /// <summary>Một dòng tuyến trong palette: tên + chip trạng thái.</summary>
        private sealed class RouteRow : Control
        {
            private readonly bool _done;
            private bool _hover;

            public RouteRow(string name, bool done)
            {
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint
                       | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Color.Transparent;
                Text = name;
                _done = done;
                Height = 30;
                Margin = new Padding(0, 1, 0, 1);
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                if (_hover)
                    using (var path = GlassRenderer.RoundRect(new RectangleF(0.5F, 0.5F, Width - 1F, Height - 1F), 8))
                    using (var br = new SolidBrush(Color.FromArgb(22, 255, 255, 255)))
                        g.FillPath(br, path);

                TextRenderer.DrawText(g, Text, Font, new Rectangle(8, 0, Width - 90, Height), GlassTokens.Fore,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

                var color = _done ? GlassTokens.Ok : GlassTokens.Warn;
                string chip = _done ? "Đã rải" : "Chưa rải";
                using (var small = new Font(Font.FontFamily, GlassTokens.CaptionSize, FontStyle.Bold))
                {
                    var sz = TextRenderer.MeasureText(g, chip, small);
                    var r = new Rectangle(Width - sz.Width - 14, (Height - 20) / 2, sz.Width + 8, 20);
                    using (var path = GlassRenderer.RoundRect(r, 10))
                    using (var br = new SolidBrush(GlassTokens.Soft(color)))
                        g.FillPath(br, path);
                    TextRenderer.DrawText(g, chip, small, r, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }
        }
    }
}
