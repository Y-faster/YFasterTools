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
            ClientSize = new Size(460, 176);

            var card = new GlassPanel { Strong = true, Dock = DockStyle.Fill, Padding = new Padding(18, 16, 18, 14) };
            var outer = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };
            outer.Controls.Add(card);
            Controls.Add(outer);

            var icon = new CheckBadge { Size = new Size(30, 30), Location = new Point(18, 16) };
            var head = new Label
            {
                Text = "Đã xuất xong" + (string.IsNullOrWhiteSpace(summary) ? "" : ": " + summary),
                Tag = "title", AutoEllipsis = true, Location = new Point(60, 14), Size = new Size(350, 22),
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
            };
            var where = new Label
            {
                Text = path + " · " + FormatElapsed(elapsed),
                Tag = "muted", AutoEllipsis = true, Location = new Point(60, 36), Size = new Size(350, 20),
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
            };
            var ask = new Label
            {
                Text = "Anh/chị có muốn mở tệp luôn không?", Location = new Point(60, 62), Size = new Size(350, 22),
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
            };

            var btnOpen = new GlassButton { Text = "Mở tệp", Kind = GlassButtonKind.Primary };
            var btnFolder = new GlassButton { Text = "Mở thư mục", Width = 110 };
            var btnLater = new GlassButton { Text = "Để sau" };
            btnOpen.Click += (s, e) => Act(() => ExportRunner.OpenFile(_path));
            btnFolder.Click += (s, e) => Act(() => ExportRunner.OpenFolder(_path));
            btnLater.Click += (s, e) => Close();

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom, Height = GlassTokens.ButtonHeight, FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false, Margin = Padding.Empty,
            };
            buttons.Controls.Add(btnOpen);
            buttons.Controls.Add(btnFolder);
            buttons.Controls.Add(btnLater);

            card.Controls.Add(buttons);
            card.Controls.Add(icon);
            card.Controls.Add(head);
            card.Controls.Add(where);
            card.Controls.Add(ask);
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
