using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core;
using YFaster.Core.CapDien;
using YFaster.UI.Forms.ThoatNuoc;

namespace YFaster.UI.Forms.CapDien
{
    /// <summary>Một tuyến hiện trong hộp thoại rải cột.</summary>
    public sealed class PoleRoute
    {
        public string Name { get; set; } = string.Empty;
        public double StartStation { get; set; }
        public double EndStation { get; set; }
        /// <summary>Số cột YT_CD_COT đã rải trên tuyến.</summary>
        public int PoleCount { get; set; }
    }

    /// <summary>Hộp thoại không modal của YT_CD_COT: rải cột, thêm cột, cập nhật cột theo tuyến.</summary>
    public sealed class CdPoleForm : CdFormBase
    {
        private const string DefaultBlock = "(Block mặc định YT_CD_COT)";
        private const int CCheck = 0, CName = 1, CFrom = 2, CTo = 3, CCount = 4;
        private static readonly string[] Arrangements = { "Bên trái", "Bên phải", "Hai bên đối xứng", "Hai bên so le", "Dải phân cách giữa" };
        private static readonly string[] MovedChoices = { "Giữ nguyên, chỉ liệt kê", "Nhận vị trí mới", "Đưa về lý trình cũ" };

        private readonly DataGridView _routes;
        private readonly ComboBox _arrangement, _block, _moved;
        private readonly NumericUpDown _offset, _offsetRight, _spacing, _curve, _gap, _scale, _rotation, _start;
        private readonly CheckBox _otherRight, _curveOn, _junction, _rotate, _renumber, _replace;
        private readonly RadioButton _fixed, _even;
        private readonly TextBox _pattern;

        /// <summary>Chạy với tham số; true = chỉ xem trước.</summary>
        public event Action<PoleLayoutInput, bool>? RunRequested;
        /// <summary>Thêm cột: lệnh hỏi điểm trên bản vẽ rồi điền Points.</summary>
        public event Action<PoleLayoutInput>? AddRequested;
        public event Action? DevicesRequested;
        /// <summary>Chọn tuyến trên mặt bằng; xong lệnh gọi lại <see cref="CheckRoutes"/>.</summary>
        public event Action? PickRoutesRequested;

        public CdPoleForm(IReadOnlyList<PoleRoute> routes, IReadOnlyList<string> blocks, PoleLayoutInput last) : base("Rải cột điện theo tuyến (YT_CD_COT)", 700, 700)
        {
            _routes = NewGrid(false);
            _routes.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "", FillWeight = 7 });
            _routes.Columns.Add(TextColumn("Tuyến", 36, true));
            _routes.Columns.Add(TextColumn("Từ lý trình", 22));
            _routes.Columns.Add(TextColumn("Đến lý trình", 22));
            _routes.Columns.Add(TextColumn("Cột đã rải", 13, true));
            SetRoutes(routes, last.Alignments);

            var g = TnFormKit.Grid(4);
            _arrangement = TnFormKit.Combo(Arrangements, Arrangements[(int)last.Arrangement], 160);
            _offset = TnFormKit.Number((decimal)last.Offset, 0, 500, 2, 0.5m);
            _otherRight = TnFormKit.Check("Hàng phải cách tim khác (m):", last.OffsetRight.HasValue);
            _offsetRight = TnFormKit.Number((decimal)(last.OffsetRight ?? last.Offset), 0, 500, 2, 0.5m);
            _spacing = TnFormKit.Number((decimal)last.Spacing, 0, 1000, 2, 1);
            _curveOn = TnFormKit.Check("Bước riêng trong đường cong (m):", last.CurveSpacing.HasValue);
            _curve = TnFormKit.Number((decimal)(last.CurveSpacing ?? last.Spacing), 0, 1000, 2, 1);
            _fixed = Radio("Bước cố định, báo đoạn lẻ", last.Mode == PoleSpacingMode.CoDinh);
            _even = Radio("Chia đều, không vượt bước nhập", last.Mode == PoleSpacingMode.ChiaDeu);
            _junction = TnFormKit.Check("Ngắt tại nút giao, mỗi phía (m):", last.BreakAtJunctions);
            _gap = TnFormKit.Number((decimal)last.JunctionGap, 0, 500, 1, 1);
            g.Controls.Add(TnFormKit.Label("Bố trí:"), 0, 0);
            g.Controls.Add(_arrangement, 1, 0);
            g.Controls.Add(TnFormKit.Label("Cách tim tuyến (m):"), 0, 1);
            g.Controls.Add(_offset, 1, 1);
            g.Controls.Add(_otherRight, 2, 1);
            g.Controls.Add(_offsetRight, 3, 1);
            g.Controls.Add(TnFormKit.Label("Bước cột, đo dọc hàng cột (m):"), 0, 2);
            g.Controls.Add(_spacing, 1, 2);
            g.Controls.Add(_curveOn, 2, 2);
            g.Controls.Add(_curve, 3, 2);
            var mode = Row(_fixed, _even);
            g.Controls.Add(mode, 0, 3);
            g.SetColumnSpan(mode, 4);
            g.Controls.Add(_junction, 0, 4);
            g.Controls.Add(_gap, 1, 4);
            Wide(g, TnFormKit.Label("Đo dọc tim tuyến từ điểm giao hai tim, dùng chung cho mọi nút. Nút vuông góc: nhập ít nhất bằng nửa bề rộng đường giao + bán kính bó vỉa.", true), 5);

            var b = TnFormKit.Grid(4);
            _block = TnFormKit.Combo(new[] { DefaultBlock }.Concat(blocks), last.BlockName.Length == 0 ? DefaultBlock : last.BlockName, 220);
            _scale = TnFormKit.Number((decimal)last.BlockScale, 0.001m, 1000, 3, 0.1m);
            _rotate = TnFormKit.Check("Xoay trục Y của block vào tim tuyến", last.RotateToRoad);
            _rotation = TnFormKit.Number((decimal)last.RotationDeg, -360, 360, 1, 90);
            _pattern = new TextBox { Text = last.NamePattern, Width = 220, Anchor = AnchorStyles.Left, Margin = new Padding(0, 3, 12, 3) };
            _start = TnFormKit.Number(last.StartNumber, 0, 100000, 0, 1);
            _renumber = TnFormKit.Check("Đánh số lại mọi cột của tuyến theo lý trình", last.Renumber);
            _replace = TnFormKit.Check("Xóa cột cũ cùng bên, cùng đoạn (trừ cột dời tay, thêm tay). Rải thêm hàng thứ hai thì bỏ chọn", last.ReplaceOld);
            b.Controls.Add(TnFormKit.Label("Block cột:"), 0, 0);
            b.Controls.Add(_block, 1, 0);
            b.Controls.Add(TnFormKit.Label("Tỉ lệ:"), 2, 0);
            b.Controls.Add(_scale, 3, 0);
            b.Controls.Add(_rotate, 0, 1);
            b.SetColumnSpan(_rotate, 2);
            b.Controls.Add(TnFormKit.Label("Xoay thêm (độ):"), 2, 1);
            b.Controls.Add(_rotation, 3, 1);
            b.Controls.Add(TnFormKit.Label("Mẫu tên:"), 0, 2);
            b.Controls.Add(_pattern, 1, 2);
            b.Controls.Add(TnFormKit.Label("Số bắt đầu:"), 2, 2);
            b.Controls.Add(_start, 3, 2);
            Wide(b, TnFormKit.Label("{tuyen} tên tuyến, {ben} T/P/G (trái, phải, giữa), {so:00} số thứ tự riêng từng hàng.", true), 3);
            Wide(b, _renumber, 4);
            Wide(b, _replace, 5);

            _moved = TnFormKit.Combo(MovedChoices, MovedChoices[(int)last.MovedPoles], 190);
            var edit = Row(Button("Thêm cột...", () => { var o = ReadInput(PoleAction.ThemCot); if (o != null) AddRequested?.Invoke(o); }),
                           Button("Cập nhật theo tuyến", () => Run(PoleAction.CapNhat, false)), TnFormKit.Label("Cột đã dời tay:"), _moved);

            EventHandler sync = (s, e) =>
            {
                bool two = _arrangement.SelectedIndex == (int)PoleArrangement.HaiBenDoiXung || _arrangement.SelectedIndex == (int)PoleArrangement.HaiBenSoLe;
                _offset.Enabled = _arrangement.SelectedIndex != (int)PoleArrangement.DaiPhanCach;
                _otherRight.Enabled = two;
                _offsetRight.Enabled = two && _otherRight.Checked;
                _curve.Enabled = _curveOn.Checked;
                _gap.Enabled = _junction.Checked;
            };
            _arrangement.SelectedIndexChanged += sync;
            _otherRight.CheckedChanged += sync;
            _curveOn.CheckedChanged += sync;
            _junction.CheckedChanged += sync;
            sync(this, EventArgs.Empty);

            Build(new Control[]
            {
                TnFormKit.Group("Tuyến (sửa lý trình nếu chỉ rải một đoạn)", RoutePanel(), 170),
                TnFormKit.Group("Bố trí và bước cột", g),
                TnFormKit.Group("Block và tên cột", b),
                TnFormKit.Group("Chỉnh sửa cột đã rải (các tuyến được chọn, không chọn = mọi tuyến)", edit),
            }, Button("Rải cột", () => Run(PoleAction.RaiCot, false), true), Button("Xem trước", () => Run(PoleAction.RaiCot, true)),
               Button("Khai báo thiết bị...", () => DevicesRequested?.Invoke()));
        }

        /// <summary>Bảng tuyến, bên dưới là nút chọn tuyến trên bản vẽ.</summary>
        private Control RoutePanel()
        {
            var t = new TableLayoutPanel { ColumnCount = 1, RowCount = 2, Dock = DockStyle.Fill, Margin = Padding.Empty };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _routes.Dock = DockStyle.Fill;
            _routes.Margin = Padding.Empty;
            t.Controls.Add(_routes, 0, 0);
            t.Controls.Add(Row(Button("Chọn tuyến trên mặt bằng", () => PickRoutesRequested?.Invoke()), Button("Bỏ chọn hết", UncheckRoutes)), 0, 1);
            return t;
        }

        /// <summary>Tích thêm các tuyến theo tên, giữ các tuyến đã tích; trả số tuyến có trong bảng.</summary>
        public int CheckRoutes(IReadOnlyCollection<string> names)
        {
            if (IsDisposed) return 0;
            _routes.EndEdit();
            int n = 0;
            foreach (DataGridViewRow r in _routes.Rows)
            {
                if (!names.Contains(((PoleRoute)r.Tag!).Name, StringComparer.OrdinalIgnoreCase)) continue;
                r.Cells[CCheck].Value = true;
                if (n++ == 0) _routes.FirstDisplayedScrollingRowIndex = r.Index;
            }
            return n;
        }

        private void UncheckRoutes()
        {
            _routes.EndEdit();
            foreach (DataGridViewRow r in _routes.Rows) r.Cells[CCheck].Value = false;
        }

        private static void Wide(TableLayoutPanel t, Control c, int row)
        {
            t.Controls.Add(c, 0, row);
            t.SetColumnSpan(c, 4);
        }

        /// <summary>Nạp lại danh sách tuyến, giữ lựa chọn và đoạn lý trình đã sửa.</summary>
        public void SetRoutes(IReadOnlyList<PoleRoute> routes, IReadOnlyList<PoleTarget>? selected = null)
        {
            if (IsDisposed) return;
            _routes.EndEdit();
            var keep = new Dictionary<string, (bool On, string From, string To)>(StringComparer.OrdinalIgnoreCase);
            if (selected == null)
                foreach (DataGridViewRow r in _routes.Rows)
                {
                    var old = (PoleRoute)r.Tag!;
                    string from = Cell(r, CFrom), to = Cell(r, CTo);
                    // Lý trình chưa sửa thì theo tuyến hiện tại
                    keep[old.Name] = (r.Cells[CCheck].Value is bool b && b, from == Sta(old.StartStation) ? string.Empty : from, to == Sta(old.EndStation) ? string.Empty : to);
                }
            else
                foreach (var t in selected)
                    keep[t.AlignmentName] = (true, t.StartStation.HasValue ? Sta(t.StartStation.Value) : string.Empty, t.EndStation.HasValue ? Sta(t.EndStation.Value) : string.Empty);

            _routes.Rows.Clear();
            foreach (var a in routes)
            {
                keep.TryGetValue(a.Name, out var k);
                bool on = k.On || (routes.Count == 1 && keep.Count == 0);
                int i = _routes.Rows.Add(on, a.Name, string.IsNullOrEmpty(k.From) ? Sta(a.StartStation) : k.From, string.IsNullOrEmpty(k.To) ? Sta(a.EndStation) : k.To, a.PoleCount);
                _routes.Rows[i].Tag = a;
            }
        }

        private static string Sta(double station) => StationFormatter.Format(station);

        private PoleLayoutInput? ReadInput(PoleAction action)
        {
            _routes.EndEdit();
            var o = new PoleLayoutInput
            {
                Action = action, Arrangement = (PoleArrangement)_arrangement.SelectedIndex, Offset = (double)_offset.Value,
                OffsetRight = _offsetRight.Enabled ? (double)_offsetRight.Value : (double?)null, Spacing = (double)_spacing.Value,
                CurveSpacing = _curveOn.Checked ? (double)_curve.Value : (double?)null, Mode = _even.Checked ? PoleSpacingMode.ChiaDeu : PoleSpacingMode.CoDinh,
                BreakAtJunctions = _junction.Checked, JunctionGap = (double)_gap.Value,
                BlockName = _block.SelectedIndex > 0 ? _block.SelectedItem!.ToString()! : string.Empty, BlockScale = (double)_scale.Value,
                RotateToRoad = _rotate.Checked, RotationDeg = (double)_rotation.Value, NamePattern = _pattern.Text.Trim(), StartNumber = (int)_start.Value,
                Renumber = _renumber.Checked, ReplaceOld = _replace.Checked, MovedPoles = (MovedPoleChoice)_moved.SelectedIndex,
            };
            foreach (DataGridViewRow r in _routes.Rows)
            {
                if (!(r.Cells[CCheck].Value is bool on && on)) continue;
                var a = (PoleRoute)r.Tag!;
                if (!PoleTable.TryStation(Cell(r, CFrom), out var from) || !PoleTable.TryStation(Cell(r, CTo), out var to))
                {
                    SetStatus("Tuyến " + a.Name + ": lý trình không hợp lệ. Nhập dạng Km0+100 hoặc 100.");
                    return null;
                }
                // Chữ chưa sửa = đầu, cuối tuyến (lý trình thật lẻ hơn 2 số nên không lấy số đã làm tròn)
                o.Alignments.Add(new PoleTarget
                {
                    AlignmentName = a.Name, StartStation = Cell(r, CFrom) == Sta(a.StartStation) ? null : from, EndStation = Cell(r, CTo) == Sta(a.EndStation) ? null : to,
                });
            }
            if (action == PoleAction.RaiCot && o.Alignments.Count == 0) { SetStatus("Chọn ít nhất một tuyến."); return null; }
            try
            {
                PolePlanner.Validate(o);
            }
            catch (ArgumentException ex)
            {
                SetStatus(ex.Message);
                return null;
            }
            return o;
        }

        private void Run(PoleAction action, bool preview)
        {
            var o = ReadInput(action);
            if (o == null) return;
            SetStatus("Đang chạy...");
            RunRequested?.Invoke(o, preview);
        }
    }
}
