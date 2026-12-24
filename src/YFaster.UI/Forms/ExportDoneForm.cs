using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using YFaster.UI.Controls;
using YFaster.UI.Design;

namespace YFaster.UI.Forms
{
    /// <summary>Thông báo xuất xong: số liệu, đường dẫn, thời gian và hỏi mở tệp / mở thư mục / để sau.</summary>
    public sealed class ExportDoneForm : YTFormBase
    {
        private readonly string _path;

        /// <summary>Chỉ dùng cho Visual Studio Designer.</summary>
        public ExportDoneForm() : this("Xuất tệp", @"C:\tep.xlsx", "1 sheet", TimeSpan.FromSeconds(1)) { }

        public ExportDoneForm(string title, string path, string summary, TimeSpan elapsed)
        {
            _path = path;
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            // Không đặt tọa độ cứng: form và bảng tự giãn theo cỡ chữ thật của máy.
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(12);

            var card = new GlassPanel { Strong = true, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(18, 16, 18, 14) };
            var t = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, MinimumSize = new Size(420, 0) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var icon = new CheckBadge { Size = new Size(30, 30), Margin = new Padding(0, 0, 12, 0), Anchor = AnchorStyles.Top | AnchorStyles.Left };
            var head = new Label
            {
                Text = "Đã xuất xong" + (string.IsNullOrWhiteSpace(summary) ? "" : ": " + summary),
                Tag = "title", AutoSize = true, MaximumSize = new Size(520, 0), Anchor = AnchorStyles.Left,
            };
            string elapsedText = elapsed > TimeSpan.Zero ? " · " + FormatElapsed(elapsed) : string.Empty;
            var where = new Label
            {
                Text = path + elapsedText, Tag = "muted", AutoSize = true, MaximumSize = new Size(520, 0),
                Anchor = AnchorStyles.Left, Margin = new Padding(3, 2, 3, 8),
            };
            var ask = new Label { Text = "Anh/chị có muốn mở tệp luôn không?", AutoSize = true, Anchor = AnchorStyles.Left };

            var btnOpen = new GlassButton { Text = "Mở tệp", Kind = GlassButtonKind.Primary };
            var btnFolder = new GlassButton { Text = "Mở thư mục" };
            var btnLater = new GlassButton { Text = "Để sau" };
            btnOpen.Click += (s, e) => Act(() => ExportRunner.OpenFile(_path));
            btnFolder.Click += (s, e) => Act(() => ExportRunner.OpenFolder(_path));
            btnLater.Click += (s, e) => Close();
            foreach (var b in new[] { btnOpen, btnFolder, btnLater }) b.Margin = new Padding(8, 0, 0, 0);

            var buttons = new FlowLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false, Anchor = AnchorStyles.Right, Margin = new Padding(0, 14, 0, 0),
            };
            buttons.Controls.Add(btnOpen);
            buttons.Controls.Add(btnFolder);
            buttons.Controls.Add(btnLater);

            t.Controls.Add(icon, 0, 0); t.SetRowSpan(icon, 3);
            t.Controls.Add(head, 1, 0);
            t.Controls.Add(where, 1, 1);
            t.Controls.Add(ask, 1, 2);
            t.Controls.Add(buttons, 0, 3); t.SetColumnSpan(buttons, 2);
            for (int i = 0; i < 4; i++) t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            card.Controls.Add(t);
            Controls.Add(card);
            AcceptButton = btnOpen;
            CancelButton = btnLater;
            Shown += (s, e) => btnOpen.Focus();
        }

        private void Act(Action a)
        {
            try
            {
                a();
                Close();
            }
            catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException || ex is System.IO.FileNotFoundException)
            {
                MessageBox.Show(this, "Không mở được: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static string FormatElapsed(TimeSpan t) => t.TotalSeconds < 60
            ? t.TotalSeconds.ToString("0.0", CultureInfo.GetCultureInfo("vi-VN")) + " giây"
            : ((int)t.TotalMinutes) + " phút " + t.Seconds + " giây";

        /// <summary>Huy hiệu tròn dấu tích (màu OK).</summary>
        private sealed class CheckBadge : Control
        {
            public CheckBadge()
            {
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint
                       | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                BackColor = Color.Transparent;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new RectangleF(0.5F, 0.5F, Width - 1F, Height - 1F);
                using (var br = new SolidBrush(GlassTokens.Soft(GlassTokens.Ok))) g.FillEllipse(br, r);
                float s = Width / 30F;
                using (var pen = new Pen(GlassTokens.Ok, 2.2F * s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pen, new[] { new PointF(9 * s, 15.5F * s), new PointF(13.5F * s, 20 * s), new PointF(21.5F * s, 11 * s) });
            }
        }
    }
}
