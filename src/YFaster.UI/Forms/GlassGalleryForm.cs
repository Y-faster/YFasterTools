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
        private readonly GlassHost _palette;
        private readonly FlowLayoutPanel _routes = new FlowLayoutPanel();

        public GlassGalleryForm()
        {
            Text = "YFaster · Mẫu giao diện Graphite";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            // Không đặt tọa độ cứng: mọi khối tự giãn theo cỡ chữ thật của máy (máy phóng chữ 125% không bị chồng chữ).
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(12);

            _palette = BuildPalette(_routes);
            _palette.Dock = DockStyle.Fill;
            _palette.Margin = new Padding(0, 0, 12, 0);

            var dialog = BuildStakeoutCard();
            dialog.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            dialog.Margin = new Padding(0, 0, 12, 0);

            var note = new GlassPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(14), Margin = Padding.Empty };
            var noteStack = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.Transparent };
            foreach (var para in new[]
            {
                "Cửa sổ này mở không khóa: vẫn pan, zoom, gõ lệnh trên Civil 3D.",
                "Bấm \"Thử xuất Excel\" để xem hộp tiến trình và thông báo hỏi mở tệp.",
                "Bản Graphite: than chì và cam đất KCAD trên nền đặc, viền rõ, bo 4. Theo COLORTHEME của AutoCAD (tối/sáng).",
            })
                noteStack.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(200, 0), Text = para, Tag = "muted", Margin = new Padding(0, 0, 0, 10) });
            note.Controls.Add(noteStack);

            _status.AutoSize = true;
            _status.Tag = "muted";
            _status.Margin = new Padding(0, 10, 0, 0);
            _status.MaximumSize = new Size(760, 0);
            _status.Text = "Sẵn sàng.";

            var root = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 3, RowCount = 2 };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(_palette, 0, 0);
            root.Controls.Add(dialog, 1, 0);
            root.Controls.Add(note, 2, 0);
            root.Controls.Add(_status, 0, 1); root.SetColumnSpan(_status, 3);
            Controls.Add(root);
            _root = root;
        }

        private readonly TableLayoutPanel _root;

        protected override void OnLoad(EventArgs e)
        {
            // Cột palette co giãn theo cỡ chữ thật (font form do YTFormBase/AutoCAD quyết định).
            float k = Font.SizeInPoints / GlassTokens.FontSize;
            _root.ColumnStyles[0].Width = (int)Math.Round(250 * k);
            base.OnLoad(e);
            FitRoutes();
        }

        private void FitRoutes()
        {
            // Chừa chỗ thanh cuộn dọc để không hiện thanh cuộn ngang.
            int w = _routes.ClientSize.Width - _routes.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 8;
            foreach (Control c in _routes.Controls) c.Width = Math.Max(120, w);
            _routes.HorizontalScroll.Enabled = false;
            _routes.HorizontalScroll.Visible = false;
        }

        private static GlassHost BuildPalette(FlowLayoutPanel list)
        {
            var host = new GlassHost { Padding = new Padding(0) };
            var card = new GlassPanel { Dock = DockStyle.Fill, Padding = new Padding(12) };
            host.Controls.Add(card);

            var caption = new Label { Text = "PALETTE YFASTER", Tag = "muted", AutoSize = true, Dock = DockStyle.Top };
            var title = new Label { Text = "Giao thông · Tuyến", Tag = "title", AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 2, 0, 6) };

            var tools = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(0, 2, 0, 6) };
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            tools.Controls.Add(new GlassButton { Text = "Chọn tuyến", Kind = GlassButtonKind.Primary, Dock = DockStyle.Fill, MinimumSize = new Size(60, GlassTokens.ButtonHeight), Margin = new Padding(0, 0, 4, 0) }, 0, 0);
            tools.Controls.Add(new GlassButton { Text = "Rải tất cả", Dock = DockStyle.Fill, MinimumSize = new Size(60, GlassTokens.ButtonHeight), Margin = new Padding(4, 0, 0, 0) }, 1, 0);

            var count = new Label { Text = "7 tuyến · 3 đã rải · 4 chưa rải", Tag = "muted", AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 2, 0, 4) };

            list.Dock = DockStyle.Fill;
            list.FlowDirection = FlowDirection.TopDown;
            list.WrapContents = false;
            list.AutoScroll = true;
            string[] names = { "Tuyến N1", "Tuyến N2", "Tuyến N3", "Tuyến D1", "Tuyến D2", "Tuyến D3", "Tuyến T5" };
            bool[] done = { true, true, false, false, true, false, false };
            for (int i = 0; i < names.Length; i++) list.Controls.Add(new RouteRow(names[i], done[i]));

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
            var card = new GlassPanel { Strong = true, Radius = GlassTokens.RadiusDialog, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(18, 14, 18, 14) };

            var grid = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 9, MinimumSize = new Size(420, 0) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

            var head = new Label { Text = "Rải cọc tuyến", Tag = "title", AutoSize = true, Anchor = AnchorStyles.Left };
            var sub = new Label { Text = "Mẫu hộp thoại: không khóa màn hình, chọn tuyến trên bản vẽ.", Tag = "muted", AutoSize = true, MaximumSize = new Size(460, 0), Anchor = AnchorStyles.Left, Margin = new Padding(3, 2, 3, 6) };
            grid.Controls.Add(head, 0, 0); grid.SetColumnSpan(head, 2);
            grid.Controls.Add(sub, 0, 1); grid.SetColumnSpan(sub, 2);

            grid.Controls.Add(Caption("Tuyến"), 0, 2);
            var route = Combo("Tuyến N3  (chưa rải)");
            grid.Controls.Add(route, 0, 3);
            var pick = new GlassButton { Text = "Chọn trên màn hình", Dock = DockStyle.Fill, Margin = new Padding(6, 0, 0, 3) };
            pick.Click += (s, e) => _status.Text = "Trong Civil 3D: nút này gọi chọn tuyến trên bản vẽ (Editor.GetEntity) mà không đóng cửa sổ.";
            grid.Controls.Add(pick, 1, 3);

            grid.Controls.Add(Caption("Kiểu cọc (style)"), 0, 4);
            grid.Controls.Add(Caption("Kiểu nhãn (label style)"), 1, 4);
            grid.Controls.Add(Combo("YT_Coc_Chinh"), 0, 5);
            grid.Controls.Add(Combo("YT_Ten_Coc"), 1, 5);

            grid.Controls.Add(Caption("Cọc chi tiết cách (m)"), 0, 6);
            var spacing = new NumericUpDown { Value = 20, Minimum = 1, Maximum = 1000, Dock = DockStyle.Fill, Margin = new Padding(4, 4, 8, 4) };
            grid.Controls.Add(spacing, 0, 7);
            var chk = new CheckBox { Text = "Xóa cọc YFaster cũ", Checked = true, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(6, 3, 0, 3) };
            grid.Controls.Add(chk, 1, 7);

            var buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Anchor = AnchorStyles.Right, Margin = new Padding(0, 14, 0, 0) };
            var run = new GlassButton { Text = "Rải cọc", Kind = GlassButtonKind.Primary, Margin = new Padding(8, 0, 0, 0) };
            run.Click += (s, e) => _status.Text = "Mẫu giao diện: không rải cọc thật.";
            var excel = new GlassButton { Text = "Thử xuất Excel", Margin = new Padding(8, 0, 0, 0) };
            excel.Click += (s, e) => TryExport();
            var close = new GlassButton { Text = "Đóng", Margin = new Padding(8, 0, 0, 0) };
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
            new Label { Text = text, Tag = "muted", AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Bottom, Margin = new Padding(0, 8, 6, 2) };

        private static ComboBox Combo(string item)
        {
            var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(4, 4, 8, 4) };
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
                Height = Font.Height + 14;
                Margin = new Padding(0, 1, 0, 1);
                Cursor = Cursors.Hand;
            }

            protected override void OnFontChanged(EventArgs e) { Height = Font.Height + 14; base.OnFontChanged(e); }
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

                var color = _done ? GlassTokens.Ok : GlassTokens.Warn;
                string chip = _done ? "Đã rải" : "Chưa rải";
                using (var small = new Font(Font.FontFamily, GlassTokens.CaptionSize, FontStyle.Bold))
                {
                    var sz = TextRenderer.MeasureText(g, chip, small);
                    var r = new Rectangle(Width - sz.Width - 14, (Height - sz.Height - 4) / 2, sz.Width + 8, sz.Height + 4);
                    TextRenderer.DrawText(g, Text, Font, new Rectangle(8, 0, Math.Max(0, r.Left - 14), Height), GlassTokens.Fore,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                    using (var path = GlassRenderer.RoundRect(r, r.Height / 2))
                    using (var br = new SolidBrush(GlassTokens.Soft(color)))
                        g.FillPath(br, path);
                    TextRenderer.DrawText(g, chip, small, r, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }
        }
    }
}
