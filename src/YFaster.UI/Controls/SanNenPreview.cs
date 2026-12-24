using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core.Geometry;
using YFaster.Core.SanNen;

namespace YFaster.UI.Controls
{
    /// <summary>
    /// Khung xem trước lô và lưới: vẽ ranh các lô, lưới chung cắt theo ranh (xoay theo góc), điểm gốc, hướng trục lưới,
    /// tên ô H1:C1 mẫu, ô ghép (viền vàng) và ô lẻ. Tính hoàn toàn bằng YFaster.Core, không cần bản vẽ.
    /// </summary>
    public sealed class SitePreview : Control
    {
        /// <summary>Màu nền/chữ theo theme hiện tại (đổi COLORTHEME khi palette đang mở).</summary>
        private void SyncTheme()
        {
            if (BackColor != PreviewColors.Back) BackColor = PreviewColors.Back;
            if (ForeColor != PreviewColors.Strong) ForeColor = PreviewColors.Strong;
        }

        private IReadOnlyDictionary<string, IReadOnlyList<Pt2>> _lots = new Dictionary<string, IReadOnlyList<Pt2>>();
        private SanNenSite? _site;
        private string? _selected;
        private bool _showGrid = true;
        private MultiLotResult? _grid;
        private string _message = "Chưa có lô.";
        private IReadOnlyList<string> _missing = Array.Empty<string>();
        private List<(Pt2 A, Pt2 B)> _segments = new List<(Pt2 A, Pt2 B)>();
        private const int MaxPreviewCells = 5000;

        public SitePreview()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = PreviewColors.Back;
            ForeColor = ThemeHelper.Fore;
            MinimumSize = new Size(200, 160);
        }

        /// <summary>Lô đang chọn (vẽ đậm).</summary>
        [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string? SelectedLot
        {
            get => _selected;
            set { _selected = value; Invalidate(); }
        }

        /// <summary>Có vẽ lưới không (tab Lô đất chỉ cần ranh).</summary>
        [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool ShowGrid
        {
            get => _showGrid;
            set { _showGrid = value; Rebuild(); }
        }

        /// <summary>Đặt dữ liệu: thiết lập (cạnh ô, góc, gốc, ngưỡng ghép) và ranh các lô theo tên.</summary>
        /// <param name="missing">Tên các lô không đọc được ranh (đã xóa, không khép kín): ghi chú dưới hình.</param>
        public void SetData(SanNenSite? site, IReadOnlyDictionary<string, IReadOnlyList<Pt2>>? lots, IReadOnlyList<string>? missing = null)
        {
            _site = site;
            _lots = lots ?? new Dictionary<string, IReadOnlyList<Pt2>>();
            _missing = missing ?? Array.Empty<string>();
            Rebuild();
        }

        private void Rebuild()
        {
            _grid = null;
            _segments = new List<(Pt2 A, Pt2 B)>();
            _message = _lots.Count == 0 ? "Chưa có lô. Bấm Thêm ở tab Lô đất." : string.Empty;
            if (_showGrid && _site != null && _lots.Count > 0 && _site.CellSize > 0)
            {
                try
                {
                    // Ước số ô trước khi dựng (tránh treo khi cạnh ô quá nhỏ)
                    var frame = new GridFrame(_site.BaseX, _site.BaseY, _site.GridAngleDeg);
                    var loc = _lots.Values.SelectMany(b => b).Select(frame.ToLocal).ToList();
                    double w = loc.Max(p => p.X) - loc.Min(p => p.X), h = loc.Max(p => p.Y) - loc.Min(p => p.Y);
                    double n = Math.Ceiling(w / _site.CellSize) * Math.Ceiling(h / _site.CellSize);
                    if (n > MaxPreviewCells)
                    {
                        _message = "Lưới quá dày để xem trước (~" + n.ToString("N0", CultureInfo.CurrentCulture) + " ô).";
                    }
                    else
                    {
                        // Lô thật (có ô ghép thủ công) để số ô ghép khớp với lúc Tính
                        var geo = _lots.Select(kv => new LotGeometry(CloneForPreview(_site.FindLot(kv.Key), kv.Key), kv.Value, (x, y) => 0.0)).ToList();
                        var calc = new SanNenSite
                        {
                            CellSize = _site.CellSize, GridAngleDeg = _site.GridAngleDeg, BaseX = _site.BaseX, BaseY = _site.BaseY,
                            MergeBelowPercent = _site.MergeBelowPercent, Method = GridVolumeMethod.DaGiac,
                        };
                        _grid = MultiLotCalculator.Compute(calc, geo, (x, y) => 0.0);
                        foreach (var b in _lots.Values) _segments.AddRange(MultiLotCalculator.GridSegments(_grid, b));
                    }
                }
                catch (Exception ex)
                {
                    _message = "Không xem trước được: " + ex.Message;
                }
            }
            Invalidate();
        }

        private static SanNenLot CloneForPreview(SanNenLot? lot, string name)
            => new SanNenLot { Name = name, ManualMerges = lot?.ManualMerges.ToList() ?? new List<string>() };

        /// <summary>Số ô đầy, ô lẻ, ô ghép của bản xem trước (null = chưa dựng).</summary>
        public (int Full, int Partial, int Merged)? Counts
            => _grid == null ? ((int, int, int)?)null
               : (_grid.Lots.Sum(l => l.Cells.Count(c => c.Status == CellStatus.Day && !c.Merged)),
                  _grid.Lots.Sum(l => l.Cells.Count(c => c.Status != CellStatus.Day && !c.Merged)),
                  _grid.Lots.Sum(l => l.Cells.Count(c => c.Merged)));

        protected override void OnPaint(PaintEventArgs e)
        {
            try
            {
                PaintPreview(e.Graphics);
            }
            catch (Exception ex)
            {
                // Không để lỗi vẽ làm sập AutoCAD (bảng điều khiển không chặn)
                e.Graphics.Clear(BackColor);
                using (var b = new SolidBrush(ForeColor))
                    e.Graphics.DrawString("Không vẽ được hình xem trước: " + ex.Message, Font, b, new RectangleF(6, 6, Width - 12, Height - 12));
            }
        }

        private void PaintPreview(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            SyncTheme();
            g.Clear(BackColor);
            using (var small = new Font(Font.FontFamily, 8f))
            using (var textBrush = new SolidBrush(ForeColor))
            {
                if (_lots.Count == 0)
                {
                    DrawCentered(g, _missing.Count > 0 ? "Không đọc được ranh lô: " + string.Join(", ", _missing) + " (đã xóa hoặc không khép kín). Sửa ranh bằng nút Sửa." : _message, small, textBrush);
                    return;
                }
                var all = _lots.Values.SelectMany(b => b).ToList();
                double minX = all.Min(p => p.X), maxX = all.Max(p => p.X), minY = all.Min(p => p.Y), maxY = all.Max(p => p.Y);
                const int pad = 26;
                double sx = (Width - (2 * pad)) / Math.Max(maxX - minX, 1e-9), sy = (Height - (2 * pad) - 14) / Math.Max(maxY - minY, 1e-9);
                double s = Math.Max(1e-9, Math.Min(sx, sy));
                double ox = pad + (((Width - (2 * pad)) - ((maxX - minX) * s)) / 2), oy = pad + (((Height - (2 * pad) - 14) - ((maxY - minY) * s)) / 2);
                PointF P(double x, double y) => new PointF((float)(ox + ((x - minX) * s)), (float)(oy + ((maxY - y) * s)));

                // Ô lẻ (nền nhạt) và ô ghép (viền vàng)
                if (_grid != null)
                {
                    using (var partial = new SolidBrush(Color.FromArgb(40, PreviewColors.Blue)))
                    using (var merged = new SolidBrush(Color.FromArgb(ThemeHelper.IsDark ? 70 : 90, PreviewColors.Yellow)))
                    using (var mergedPen = new Pen(PreviewColors.Yellow, 1.6f))
                    {
                        foreach (var c in _grid.Lots.SelectMany(l => l.Cells))
                        {
                            if (c.Vertices.Count < 3 || (c.Status == CellStatus.Day && !c.Merged)) continue;
                            var pts = c.Vertices.Select(v => P(v.X, v.Y)).ToArray();
                            g.FillPolygon(c.Merged ? merged : partial, pts);
                            if (c.Merged) g.DrawPolygon(mergedPen, pts);
                        }
                    }
                    using (var gridPen = new Pen(Color.FromArgb(150, PreviewColors.Label), 1f))
                    {
                        foreach (var (a, bb) in _segments)
                            g.DrawLine(gridPen, P(a.X, a.Y), P(bb.X, bb.Y));
                    }
                }

                // Ranh lô + tên
                using (var lotPen = new Pen(PreviewColors.Blue, 1.4f))
                using (var selPen = new Pen(PreviewColors.Accent, 2.6f))
                using (var bold = new Font(Font.FontFamily, 9f, FontStyle.Bold))
                {
                    foreach (var kv in _lots)
                    {
                        if (kv.Value.Count < 3) continue;
                        var pts = kv.Value.Select(p => P(p.X, p.Y)).ToArray();
                        bool sel = string.Equals(kv.Key, _selected, StringComparison.OrdinalIgnoreCase);
                        g.DrawPolygon(sel ? selPen : lotPen, pts);
                        var c = Polygon2D.LabelPoint(kv.Value);
                        var cp = P(c.X, c.Y);
                        var sz = g.MeasureString(kv.Key, bold);
                        using (var bg = new SolidBrush(Color.FromArgb(190, PreviewColors.Back)))
                            g.FillRectangle(bg, cp.X - (sz.Width / 2), cp.Y - (sz.Height / 2), sz.Width, sz.Height);
                        g.DrawString(kv.Key, bold, sel ? PreviewColors.Brush(PreviewColors.Accent) : textBrush, cp.X - (sz.Width / 2), cp.Y - (sz.Height / 2));
                    }
                }

                // Gốc lưới, trục u (cột tăng) và v (hàng lên), tên ô H1:C1
                if (_grid != null && _site != null)
                {
                    var f = new GridFrame(_grid.BaseX, _grid.BaseY, _grid.GridAngleDeg);
                    var o = MultiLotCalculator.OriginLocal(_grid);
                    double a = _grid.CellSize;
                    double len = Math.Max(a * 2, 40 / s);
                    var origin = f.ToWorld(o.X, o.Y);
                    var ax = f.ToWorld(o.X + len, o.Y);
                    // Hàng đánh số từ trên xuống (H1 trên cùng): mũi tên xanh từ góc trên trái đi xuống
                    double top = o.Y + (_grid.Rows * a);
                    var ay0 = f.ToWorld(o.X, top);
                    var ay = f.ToWorld(o.X, top - len);
                    using (var axPen = new Pen(PreviewColors.Red, 2f) { EndCap = LineCap.ArrowAnchor })
                    using (var ayPen = new Pen(PreviewColors.Green, 2f) { EndCap = LineCap.ArrowAnchor })
                    {
                        g.DrawLine(axPen, P(origin.X, origin.Y), P(ax.X, ax.Y));
                        g.DrawLine(ayPen, P(ay0.X, ay0.Y), P(ay.X, ay.Y));
                    }
                    var op = P(origin.X, origin.Y);
                    g.FillEllipse(PreviewColors.Brush(PreviewColors.Strong), op.X - 3.5f, op.Y - 3.5f, 7, 7);
                    g.DrawString("Gốc", small, textBrush, op.X + 4, op.Y + 2);
                    var axp = P(ax.X, ax.Y);
                    g.DrawString("Cột tăng →  " + _grid.GridAngleDeg.ToString("0.#", CultureInfo.CurrentCulture) + "°", small, PreviewColors.Brush(PreviewColors.Red), axp.X + 3, axp.Y - 6);
                    var ayp = P(ay.X, ay.Y);
                    var hs = g.MeasureString("Hàng tăng", small);
                    g.DrawString("Hàng tăng", small, PreviewColors.Brush(PreviewColors.Green), ayp.X + 4, ayp.Y - hs.Height);

                    // Ô H1:C1 = hàng trên cùng, cột trái cùng (theo hướng lưới), nếu nằm trong một lô
                    var first = _grid.Lots.SelectMany(l => l.Cells).OrderBy(c => c.J == _grid.Rows - 1 ? 0 : 1).ThenByDescending(c => c.J).ThenBy(c => c.I).FirstOrDefault();
                    if (first != null)
                    {
                        var lp = P(first.LabelX, first.LabelY);
                        var ns = g.MeasureString(first.Name, small);
                        using (var bg = new SolidBrush(Color.FromArgb(190, PreviewColors.Back)))
                            g.FillRectangle(bg, lp.X - (ns.Width / 2), lp.Y - (ns.Height / 2), ns.Width, ns.Height);
                        g.DrawString(first.Name, small, PreviewColors.Brush(PreviewColors.Yellow), lp.X - (ns.Width / 2), lp.Y - (ns.Height / 2));
                    }
                }

                // Mũi tên Bắc + chú thích
                DrawNorth(g, Width - 18, 10, small, textBrush);
                string legend = _grid == null ? _message
                    : "Ô lẻ (xanh nhạt) · Ô ghép (vàng) · cạnh ô " + _grid.CellSize.ToString("0.##", CultureInfo.CurrentCulture) + " m";
                if (_missing.Count > 0) legend = "Không đọc được ranh: " + string.Join(", ", _missing) + ". " + legend;
                if (!string.IsNullOrEmpty(legend)) g.DrawString(legend, small, _missing.Count > 0 ? PreviewColors.Brush(PreviewColors.Red) : textBrush, new RectangleF(4, Height - 30, Width - 8, 30));
            }
        }

        private static void DrawNorth(Graphics g, float x, float y, Font f, Brush b)
        {
            var pts = new[] { new PointF(x, y), new PointF(x - 5, y + 14), new PointF(x, y + 10), new PointF(x + 5, y + 14) };
            g.FillPolygon(b, pts);
            g.DrawString("B", f, b, x - 4, y + 15);
        }

        private void DrawCentered(Graphics g, string text, Font f, Brush b)
        {
            var sz = g.MeasureString(text, f, Width - 20);
            g.DrawString(text, f, b, new RectangleF((Width - sz.Width) / 2, (Height - sz.Height) / 2, sz.Width + 2, sz.Height + 2));
        }
    }

    /// <summary>
    /// Hình minh họa: block ô (4 thuộc tính, màu đào/đắp), block nút (3 thuộc tính) và cách tính đang chọn.
    /// Để người dùng hiểu kết quả sẽ vẽ ra trước khi bấm Tính.
    /// </summary>
    public sealed class SanNenLegend : Control
    {
        /// <summary>Màu nền/chữ theo theme hiện tại (đổi COLORTHEME khi palette đang mở).</summary>
        private void SyncTheme()
        {
            if (BackColor != PreviewColors.Back) BackColor = PreviewColors.Back;
            if (ForeColor != PreviewColors.Strong) ForeColor = PreviewColors.Strong;
        }

        private GridVolumeMethod _method = GridVolumeMethod.TamGiac;
        private int _decimals = 2;

        public SanNenLegend()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = PreviewColors.Back;
            ForeColor = ThemeHelper.Fore;
            MinimumSize = new Size(300, 340);
        }

        [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public GridVolumeMethod Method
        {
            get => _method;
            set { _method = value; Invalidate(); }
        }

        [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int Decimals
        {
            get => _decimals;
            set { _decimals = Math.Max(0, Math.Min(6, value)); Invalidate(); }
        }

        private string N(double v) => v.ToString("F" + _decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

        /// <summary>Chiều cao cần để vẽ hết hình minh họa và chú giải (điểm cuối ≈ y 340 đơn vị 96 dpi, nhân theo DPI màn hình).</summary>
        public int ContentHeight
        {
            get
            {
                float k = 1f;
                try { using (var g = CreateGraphics()) k = Math.Max(1f, g.DpiY / 96f); } catch (Exception) { /* chưa có handle */ }
                return (int)Math.Ceiling(350 * k);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            SyncTheme();
            g.Clear(BackColor);
            try
            {
                PaintLegend(g);
            }
            catch (Exception ex)
            {
                g.ResetTransform();
                using (var b = new SolidBrush(ForeColor))
                    g.DrawString("Không vẽ được hình minh họa: " + ex.Message, Font, b, new RectangleF(6, 6, Width - 12, Height - 12));
            }
        }

        /// <summary>Vẽ theo đơn vị 96 dpi rồi phóng theo dpi màn hình (chữ dùng đơn vị pixel nên phóng cùng hình).</summary>
        private void PaintLegend(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            float k = Math.Max(1f, g.DpiY / 96f);
            g.ScaleTransform(k, k);
            using (var f8 = new Font(Font.FontFamily, 12.5f, GraphicsUnit.Pixel))
            using (var f9b = new Font(Font.FontFamily, 13.5f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fg = new SolidBrush(ForeColor))
            using (var sep = new Pen(Design.GlassTokens.Layer1Border))
            {
                float w = Width / k, half = w / 2f;
                // Hàng 1: block ô (trái) và block nút (phải)
                g.DrawString("Block ô YT_SN_O", f9b, fg, 6, 4);
                g.DrawString("Block nút YT_SN_NUT", f9b, fg, half + 6, 4);
                float r = Math.Max(24, Math.Min(40, (half / 2f) - 58));
                DrawCell(g, half / 2f, 78, r, f8);
                DrawNode(g, half * 1.5f, 78, half, f8);
                g.DrawLine(sep, 4, 136, w - 4, 136);

                // Hàng 2: cách tính
                g.DrawString("Cách tính: " + MethodName(_method), f9b, fg, 6, 142);
                DrawMethod(g, new RectangleF(34, 170, 84, 84), new RectangleF(160, 166, w - 166, 96), f8);
                g.DrawLine(sep, 4, 266, w - 4, 266);

                // Chú thích màu
                float y = 272;
                using (var red = new SolidBrush(PreviewColors.Red))
                using (var yel = new SolidBrush(PreviewColors.Yellow))
                {
                    g.FillRectangle(red, 8, y + 3, 10, 10);
                    g.DrawString("Ô đào (V ròng < 0): chữ đỏ", f8, fg, new RectangleF(22, y, half - 24, 30));
                    g.FillRectangle(yel, half + 4, y + 3, 10, 10);
                    g.DrawString("Ô đắp (V ròng > 0): chữ vàng", f8, fg, new RectangleF(half + 18, y, half - 20, 30));
                }
                g.DrawString("Chữ đỏ/vàng áp cho h TB và V ròng. V ròng = V đắp − V đào của ô (đắp, đào riêng có trong Excel). \"?\" = thiếu cao độ.", f8, fg, new RectangleF(8, y + 18, w - 16, 44));
            }
        }

        private void DrawCell(Graphics g, float cx, float cy, float r, Font f)
        {
            using (var pen = new Pen(PreviewColors.Line, 1.2f))
            {
                g.DrawEllipse(pen, cx - r, cy - r, 2 * r, 2 * r);
                float yl = r * 0.33f, xl = (float)Math.Sqrt((r * r) - (yl * yl));
                g.DrawLine(pen, cx - xl, cy - yl, cx + xl, cy - yl);
                g.DrawLine(pen, cx - xl, cy + yl, cx + xl, cy + yl);
            }
            void C(string s, float y, Color c, string label, bool right)
            {
                using (var b = new SolidBrush(c))
                {
                    var sz = g.MeasureString(s, f);
                    g.DrawString(s, f, b, cx - (sz.Width / 2), y - (sz.Height / 2));
                }
                using (var lb = new SolidBrush(PreviewColors.Label))
                {
                    var sz = g.MeasureString(label, f);
                    float lx = right ? cx + r + 3 : cx - r - 3 - sz.Width;
                    g.DrawString(label, f, lb, lx, y - (sz.Height / 2));
                }
            }
            C("H3:C5", cy - (r * 0.62f), PreviewColors.Green, "Tên ô", false);
            C(N(400), cy - (r * 0.14f), PreviewColors.Cyan, "S (m²)", true);
            C(0.35.ToString("F2", CultureInfo.InvariantCulture), cy + (r * 0.16f), PreviewColors.Yellow, "h TB (m)", false);
            C(N(140), cy + (r * 0.62f), PreviewColors.Yellow, "V ròng (m³)", true);
        }

        private static void DrawNode(Graphics g, float cx, float cy, float colW, Font f)
        {
            using (var pen = new Pen(PreviewColors.Line, 1.4f))
            {
                g.DrawLine(pen, cx - 6, cy, cx + 6, cy);
                g.DrawLine(pen, cx, cy - 6, cx, cy + 6);
            }
            using (var tn = new SolidBrush(PreviewColors.Green))
            using (var tk = new SolidBrush(PreviewColors.Red))
            using (var cc = new SolidBrush(PreviewColors.Cyan))
            using (var lb = new SolidBrush(PreviewColors.Label))
            {
                string a = "12.35", b = "12.70", c = "+0.35";
                var sa = g.MeasureString(a, f);
                g.DrawString(a, f, tn, cx - 3 - sa.Width, cy - 3 - sa.Height);
                g.DrawString(b, f, tk, cx + 3, cy - 3 - sa.Height);
                g.DrawString(c, f, cc, cx + 3, cy + 3);
                var l1 = g.MeasureString("CĐ tự nhiên", f);
                g.DrawString("CĐ tự nhiên", f, lb, cx - 3 - l1.Width, cy - 34);
                g.DrawString("CĐ thiết kế", f, lb, cx + 3, cy - 34);
                var l3 = g.MeasureString("Chênh cao = TK − TN", f);
                g.DrawString("Chênh cao = TK − TN", f, lb, Math.Min(cx - (l3.Width / 2f), cx + (colW / 2f) - l3.Width - 4), cy + 20);
                g.DrawString("Layer YT_SN_TN / TK / CC", f, lb, new RectangleF(cx - (colW / 2f) + 6, cy + 36, colW - 10, 16));
            }
        }

        private static string MethodName(GridVolumeMethod m)
            => m == GridVolumeMethod.DaGiac ? "Đa giác" : m == GridVolumeMethod.OVuong ? "Ô vuông" : "Tam giác";

        /// <summary>Sơ đồ một ô: h ở 4 góc, đường h = 0 (phân cách đào/đắp) và cách chia theo phương pháp.</summary>
        private void DrawMethod(Graphics g, RectangleF r, RectangleF descRect, Font f)
        {
            float s = Math.Min(r.Width, r.Height);
            var sq = new RectangleF(r.X, r.Y, s, s);
            var tl = new PointF(sq.Left, sq.Top); var tr = new PointF(sq.Right, sq.Top);
            var br = new PointF(sq.Right, sq.Bottom); var bl = new PointF(sq.Left, sq.Bottom);
            // h: trên trái +0.6, trên phải +0.2, dưới phải −0.4, dưới trái +0.1 → đường h = 0 cắt cạnh phải và cạnh dưới
            var cutPoly = new[] { new PointF(sq.Right, sq.Top + (s * 0.33f)), br, new PointF(sq.Left + (s * 0.2f), sq.Bottom) };
            using (var fill = new SolidBrush(Color.FromArgb(ThemeHelper.IsDark ? 70 : 90, PreviewColors.Yellow)))
            using (var cut = new SolidBrush(Color.FromArgb(ThemeHelper.IsDark ? 80 : 70, PreviewColors.Red)))
            using (var pen = new Pen(PreviewColors.Line, 1.2f))
            using (var zero = new Pen(PreviewColors.Strong, 1.4f) { DashStyle = DashStyle.Dash })
            using (var lb = new SolidBrush(PreviewColors.Label))
            using (var fg = new SolidBrush(ForeColor))
            {
                g.FillRectangle(fill, sq);
                if (_method != GridVolumeMethod.OVuong) g.FillPolygon(cut, cutPoly);
                g.DrawRectangle(pen, sq.X, sq.Y, sq.Width, sq.Height);
                if (_method == GridVolumeMethod.TamGiac) g.DrawLine(pen, bl, tr);
                if (_method != GridVolumeMethod.OVuong) g.DrawLine(zero, cutPoly[0], cutPoly[2]);
                g.DrawString("+0.6", f, fg, tl.X - 30, tl.Y - 6);
                g.DrawString("+0.2", f, fg, tr.X + 3, tr.Y - 6);
                g.DrawString("−0.4", f, fg, br.X + 3, br.Y - 6);
                g.DrawString("+0.1", f, fg, bl.X - 30, bl.Y - 6);
                g.DrawString(_method == GridVolumeMethod.OVuong ? "h TB\n4 góc" : "đắp", f, fg, sq.Left + (s * 0.25f), sq.Top + (s * 0.3f));
                if (_method != GridVolumeMethod.OVuong) g.DrawString("đào", f, fg, sq.Right - (s * 0.32f), sq.Bottom - (s * 0.25f));
                string desc = _method == GridVolumeMethod.TamGiac
                    ? "Chia 2 tam giác theo đường chéo, nội suy tuyến tính: diện tích và khối lượng đào/đắp chính xác. Mặc định."
                    : _method == GridVolumeMethod.DaGiac
                        ? "Như bảng mẫu: chia đa giác ô theo đường h = 0 (nét đứt), V = S × chiều cao TB các đỉnh của từng phần."
                        : "Công thức ô vuông giáo trình từ h 4 góc. Ô lẻ nhân theo tỉ lệ diện tích. Kém chính xác khi địa hình gồ ghề.";
                g.DrawString(desc, f, fg, descRect);
            }
        }
    }

    /// <summary>
    /// Màu khung xem trước/minh họa San nền theo theme (review Yan 24/12: tương phản kém).
    /// Mô phỏng nhóm màu block trên bản vẽ (xanh lá tên ô, xanh lam S, vàng/đỏ đắp/đào) nhưng chỉnh độ sáng
    /// để chữ đạt ≥ 4,5:1 trên nền: tối dùng sắc sáng, sáng dùng sắc đậm.
    /// </summary>
    internal static class PreviewColors
    {
        private static bool D => ThemeHelper.IsDark;
        public static Color Back => Design.GlassTokens.GridBack;
        public static Color Strong => Design.GlassTokens.Fore;
        public static Color Label => Design.GlassTokens.Muted;
        public static Color Line => D ? Color.FromArgb(0xC9, 0xCE, 0xD6) : Color.FromArgb(0x5B, 0x63, 0x6E);
        public static Color Green => D ? Color.FromArgb(0x7E, 0xE0, 0x8A) : Color.FromArgb(0x1E, 0x7B, 0x45);
        public static Color Cyan => D ? Color.FromArgb(0x67, 0xE3, 0xF2) : Color.FromArgb(0x0B, 0x6E, 0x80);
        public static Color Blue => D ? Color.FromArgb(0x6C, 0xC8, 0xFA) : Color.FromArgb(0x11, 0x5E, 0xA3);
        public static Color Yellow => D ? Color.FromArgb(0xFF, 0xD8, 0x4D) : Color.FromArgb(0x8A, 0x5A, 0x00);
        public static Color Red => D ? Color.FromArgb(0xFF, 0x7A, 0x75) : Color.FromArgb(0xB4, 0x23, 0x18);
        public static Color Accent => Design.GlassTokens.AccentText;

        private static readonly Dictionary<int, SolidBrush> Brushes = new Dictionary<int, SolidBrush>();

        /// <summary>Brush dùng chung theo màu (sống suốt phiên, không Dispose).</summary>
        public static Brush Brush(Color c)
        {
            lock (Brushes)
            {
                if (!Brushes.TryGetValue(c.ToArgb(), out var b)) Brushes[c.ToArgb()] = b = new SolidBrush(c);
                return b;
            }
        }
    }
}
