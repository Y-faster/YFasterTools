using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using YFaster.Core.ThoatNuoc;

namespace YFaster.UI.Forms.ThoatNuoc
{
    /// <summary>Hộp thoại tham số YT_TN_THONGKE: chọn mạng, mặt đất, tham số hào (có hình minh họa mặt cắt).</summary>
    public sealed class TnScheduleForm : YTFormBase
    {
        private readonly IReadOnlyList<string> _networks;
        private readonly CheckedListBox _netList;
        private readonly ComboBox _ground;
        private readonly NumericUpDown _step, _b, _bed, _m;
        private readonly CheckBox _trench;
        private readonly Label _status;
        private readonly Panel _root;

        /// <summary>
        /// Người dùng bấm nút chạy. Có người nghe = hộp thoại KHÔNG modal: form giữ nguyên để chạy lại, lệnh báo kết quả qua <see cref="SetStatus"/>.
        /// Không có người nghe = dùng như hộp thoại modal (DialogResult = OK).
        /// </summary>
        public event Action<PipeScheduleInput>? RunRequested;
        private readonly TrenchPreview _preview;

        public TnScheduleForm(IReadOnlyList<string> networks, IReadOnlyList<string> surfaces, PipeScheduleInput? last)
        {
            _networks = networks ?? new string[0];
            last ??= new PipeScheduleInput();
            var tr = last.Trench ?? new TrenchOptions();
            Text = "Thống kê cống, giếng và khối lượng hào (YT_TN_THONGKE)";
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimumSize = new Size(560, 420);
            MinimizeBox = false;
            MaximizeBox = false;
            ClientSize = new Size(600, 520);
            Padding = new Padding(12);

            var root = _root = new Panel { Dock = DockStyle.Fill, AutoScroll = true };

            // Hào
            var t = TnFormKit.Grid(2);
            _trench = TnFormKit.Check("Tính khối lượng đào hào, đệm, đắp trả (ước tính)", tr.Compute);
            t.Controls.Add(_trench, 0, 0); t.SetColumnSpan(_trench, 2);
            t.Controls.Add(TnFormKit.Label("b – mở rộng mỗi bên (m):"), 0, 1);
            _b = TnFormKit.Number((decimal)tr.ExtraWidthEachSide, 0, 5, 2, 0.05m);
            t.Controls.Add(_b, 1, 1);
            t.Controls.Add(TnFormKit.Label("Đệm dưới đáy ống (m):"), 0, 2);
            _bed = TnFormKit.Number((decimal)tr.BeddingThickness, 0, 2, 2, 0.05m);
            t.Controls.Add(_bed, 1, 2);
            t.Controls.Add(TnFormKit.Label("m – hệ số mái (0 = vách đứng):"), 0, 3);
            _m = TnFormKit.Number((decimal)tr.SideSlope, 0, 5, 2, 0.25m);
            t.Controls.Add(_m, 1, 3);
            var hint = TnFormKit.Label("Giá trị theo biện pháp thi công của dự án; mặc định 0.\nChưa trừ hố móng giếng, chưa tính gia cố vách.", true);
            t.Controls.Add(hint, 0, 4); t.SetColumnSpan(hint, 2);
            _preview = new TrenchPreview { Width = 230, Dock = DockStyle.Right, Margin = new Padding(8, 0, 0, 0) };
            var trenchHost = new Panel { Height = 170, Dock = DockStyle.Top };
            t.Dock = DockStyle.Fill;
            trenchHost.Controls.Add(t);
            trenchHost.Controls.Add(_preview);
            var gTrench = TnFormKit.Group("Hào đặt cống", trenchHost, 170, t);
            EventHandler upd = (s, e) =>
            {
                _b.Enabled = _bed.Enabled = _m.Enabled = _trench.Checked;
                _preview.Set((double)_b.Value, (double)_bed.Value, (double)_m.Value, _trench.Checked);
            };
            _trench.CheckedChanged += upd;
            _b.ValueChanged += upd;
            _bed.ValueChanged += upd;
            _m.ValueChanged += upd;

            // Mặt đất
            var tg = TnFormKit.Grid(4);
            var surf = new List<string> { TnFormKit.GroundFromRim };
            surf.AddRange(surfaces ?? new string[0]);
            _ground = TnFormKit.Combo(surf, string.IsNullOrWhiteSpace(last.GroundSurfaceName) ? TnFormKit.GroundFromRim : last.GroundSurfaceName, 240);
            tg.Controls.Add(TnFormKit.Label("Mặt đất:"), 0, 0);
            tg.Controls.Add(_ground, 1, 0);
            tg.Controls.Add(TnFormKit.Label("Lấy mẫu mỗi (m):"), 2, 0);
            _step = TnFormKit.Number((decimal)(last.SampleStep > 0 ? last.SampleStep : 5), 0.5m, 100, 1, 0.5m);
            tg.Controls.Add(_step, 3, 0);
            _ground.SelectedIndexChanged += (s, e) => _step.Enabled = _ground.SelectedIndex > 0;
            _step.Enabled = _ground.SelectedIndex > 0;
            var gGround = TnFormKit.Group("Cao độ mặt đất (cho độ sâu đào)", tg);

            var gNet = TnFormKit.Group("Mạng cống (" + _networks.Count + ")", TnFormKit.NetworkList(_networks, last.NetworkNames, out _netList), 90);

            var outNote = TnFormKit.Label("Kết quả: bảng cống, giếng, tổng hợp theo cỡ. Nút \"Xuất Excel...\" ghi 3 sheet CONG, GIENG, TONG HOP.", true);
            outNote.Anchor = AnchorStyles.Left | AnchorStyles.Right; // ngắt dòng theo bề rộng form
            var noteRow = TnFormKit.Grid(1);
            noteRow.Controls.Add(outNote, 0, 0);

            root.Controls.Add(noteRow);
            root.Controls.Add(TnFormKit.Gap());
            root.Controls.Add(gTrench);
            root.Controls.Add(TnFormKit.Gap());
            root.Controls.Add(gGround);
            root.Controls.Add(TnFormKit.Gap());
            root.Controls.Add(gNet);

            _status = new Label { Dock = DockStyle.Bottom, AutoSize = true, MinimumSize = new Size(0, 22), Padding = new Padding(0, 4, 0, 2), Tag = "muted" };
            var ok = new Button { Text = "Thống kê", Tag = "primary" };
            var cancel = new Button { Text = "Đóng", DialogResult = DialogResult.Cancel };
            cancel.Click += (s, e) => Close();
            ok.Click += (s, e) => Accept();
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(root);
            Controls.Add(_status);
            Controls.Add(TnFormKit.ButtonBar(ok, cancel));
            upd(this, EventArgs.Empty);
            if (_networks.Count == 0) { _status.Text = "Bản vẽ chưa có Pipe Network nào."; ok.Enabled = false; }
        }

        public PipeScheduleInput Input { get; private set; } = new PipeScheduleInput();

        private void Accept()
        {
            if (_netList.CheckedItems.Count == 0) { _status.Text = "Chọn ít nhất một mạng cống."; return; }
            Input = new PipeScheduleInput
            {
                NetworkNames = TnFormKit.CheckedNetworks(_netList, _networks.Count),
                GroundSurfaceName = _ground.SelectedIndex > 0 ? _ground.SelectedItem?.ToString() : null,
                SampleStep = (double)_step.Value,
                Trench = new TrenchOptions
                {
                    Compute = _trench.Checked,
                    ExtraWidthEachSide = (double)_b.Value,
                    BeddingThickness = (double)_bed.Value,
                    SideSlope = (double)_m.Value,
                },
            };
            if (RunRequested != null)
            {
                _status.Text = "Đang chạy...";
                RunRequested(Input);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        }

        /// <summary>Dòng trạng thái dưới form (lệnh báo kết quả sau mỗi lần chạy).</summary>
        public void SetStatus(string text) { if (!IsDisposed) _status.Text = text ?? string.Empty; }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (!SizeRestored) Width = Math.Min(TnFormKit.ScaleToFont(this, Width), Screen.FromControl(this).WorkingArea.Width);
            TnFormKit.FitHeight(this, _root);
        }

        /// <summary>Hình minh họa mặt cắt hào: B = D ngoài + 2b, đệm, mái m.</summary>
        internal sealed class TrenchPreview : Control
        {
            private double _b, _bed, _m;
            private bool _on = true;

            public TrenchPreview()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            }

            public void Set(double b, double bed, double m, bool on)
            {
                _b = b; _bed = bed; _m = m; _on = on;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(ThemeHelper.IsDark ? Color.FromArgb(0x2B, 0x31, 0x3B) : Color.White);
                var fore = ThemeHelper.IsDark ? Color.FromArgb(0xF0, 0xF0, 0xF0) : Color.FromArgb(0x1F, 0x1F, 0x1F);
                var muted = ThemeHelper.IsDark ? Color.FromArgb(0xAE, 0xB6, 0xC2) : Color.FromArgb(0x5F, 0x66, 0x70);

                // Hệ quy chiếu: ống D ngoài = 1 đơn vị vẽ; khung cao H = 2.2 đơn vị
                float w = Width, h = Height;
                float unit = Math.Min(w / 4.2f, h / 3.4f);
                float cx = w / 2, groundY = h * 0.18f;
                double bU = Math.Min(_b / 0.4, 1.0) * 0.5 + (_b > 0 ? 0.15 : 0); // thu nhỏ để vừa khung
                double bedU = _bed > 0 ? 0.15 + Math.Min(_bed / 0.3, 1.0) * 0.15 : 0;
                float pipeR = unit * 0.5f;
                float bottomY = groundY + unit * 2.3f;
                float pipeCy = bottomY - (float)(bedU * unit) - pipeR;
                float halfB = pipeR + (float)(bU * unit);
                double mClamp = Math.Min(_m, 1.5);
                float topHalf = halfB + (float)(mClamp * (bottomY - groundY));

                using (var groundPen = new Pen(muted, 1) { DashStyle = DashStyle.Dash })
                    g.DrawLine(groundPen, 6, groundY, w - 6, groundY);
                using (var tb = new SolidBrush(Color.FromArgb(_on ? 90 : 40, 0xA1, 0x66, 0x2F)))
                using (var tp = new Pen(Color.FromArgb(0xE0, 0x8A, 0x1E), 1.5f))
                {
                    var trench = new[]
                    {
                        new PointF(cx - topHalf, groundY), new PointF(cx - halfB, bottomY),
                        new PointF(cx + halfB, bottomY), new PointF(cx + topHalf, groundY),
                    };
                    g.FillPolygon(tb, trench);
                    g.DrawLines(tp, trench);
                }
                if (bedU > 0)
                    using (var bb = new SolidBrush(Color.FromArgb(160, 0xF2, 0xB7, 0x05)))
                        g.FillRectangle(bb, cx - halfB, bottomY - (float)(bedU * unit), 2 * halfB, (float)(bedU * unit));
                using (var pb = new SolidBrush(Color.FromArgb(0x00, 0x89, 0x7B)))
                    g.FillEllipse(pb, cx - pipeR, pipeCy - pipeR, 2 * pipeR, 2 * pipeR);
                using (var ib = new SolidBrush(ThemeHelper.IsDark ? Color.FromArgb(0x2B, 0x31, 0x3B) : Color.White))
                    g.FillEllipse(ib, cx - pipeR * 0.8f, pipeCy - pipeR * 0.8f, 1.6f * pipeR, 1.6f * pipeR);

                using (var f = Design.GlassRenderer.CreateFont(Design.GlassTokens.CaptionSize))
                using (var fb = new SolidBrush(fore))
                using (var mb = new SolidBrush(muted))
                using (var dim = new Pen(fore, 1))
                {
                    var c = CultureInfo.CurrentCulture;
                    float dy = bottomY + 10;
                    g.DrawLine(dim, cx - halfB, dy, cx + halfB, dy);
                    g.DrawLine(dim, cx - halfB, dy - 3, cx - halfB, dy + 3);
                    g.DrawLine(dim, cx + halfB, dy - 3, cx + halfB, dy + 3);
                    var sfC = new StringFormat { Alignment = StringAlignment.Center };
                    g.DrawString("B = D ngoài + 2×" + _b.ToString("0.##", c), f, fb, cx, dy + 2, sfC);
                    g.DrawString("D", f, fb, cx, pipeCy - 6, sfC);
                    g.DrawString("Mặt đất", f, mb, 8, groundY - 15);
                    if (bedU > 0) g.DrawString("đệm " + _bed.ToString("0.##", c), f, fb, cx + halfB + 3, bottomY - 14);
                    var sfR = new StringFormat { Alignment = StringAlignment.Far };
                    g.DrawString("m = " + _m.ToString("0.##", c), f, fb, Math.Min(w - 4, cx + topHalf), groundY + 4, sfR);
                    g.DrawString("H", f, fb, cx - halfB - 16, (groundY + bottomY) / 2);
                    if (!_on) g.DrawString("Không tính hào", f, mb, cx, 4, sfC);
                }
            }
        }
    }
}
