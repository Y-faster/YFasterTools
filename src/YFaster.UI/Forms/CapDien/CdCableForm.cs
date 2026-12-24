using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core.CapDien;
using YFaster.UI.Forms.ThoatNuoc;

namespace YFaster.UI.Forms.CapDien
{
    /// <summary>Hộp thoại không modal của YT_CD_CAP và YT_CD_GANCAP: gán loại cáp, nhập dự phòng, tính chiều dài.</summary>
    public sealed class CdCableForm : CdFormBase
    {
        private const int CLayer = 0, CType = 1, CSection = 2, CStrands = 3, CConduit = 4, CTrench = 5;

        private readonly DataGridView _layers;
        private readonly TextBox _type, _section, _conduit;
        private readonly NumericUpDown _strands, _k, _pole, _cabinet, _tol;
        private readonly RadioButton _all, _picked;
        private readonly Label _pickedText;
        private List<string> _handles = new List<string>();

        public event Action<CableInput>? RunRequested;
        /// <summary>Gán loại cáp cho các đường người dùng sẽ chọn; Clear = xóa loại gán riêng.</summary>
        public event Action<CableAssignInput>? AssignRequested;
        public event Action? PickRequested;
        public event Action? DevicesRequested;

        public CdCableForm(IReadOnlyList<string> layers, CableInput last) : base("Chiều dài cáp (YT_CD_CAP)", 720, 640)
        {
            _layers = NewGrid(true);
            var layer = new DataGridViewComboBoxColumn { HeaderText = "Layer", FillWeight = 28, FlatStyle = FlatStyle.Flat, SortMode = DataGridViewColumnSortMode.NotSortable };
            foreach (string l in layers.Concat(last.Layers.Select(x => x.Layer)).Concat(last.TrenchLayers).Where(x => !string.IsNullOrWhiteSpace(x))
                                       .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)) layer.Items.Add(l);
            _layers.Columns.Add(layer);
            _layers.Columns.Add(TextColumn("Loại cáp", 28));
            _layers.Columns.Add(TextColumn("Tiết diện", 14));
            _layers.Columns.Add(TextColumn("Số sợi", 10));
            _layers.Columns.Add(TextColumn("Ống luồn", 18));
            _layers.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Là hào", FillWeight = 9 });
            _layers.DefaultValuesNeeded += (s, e) => { e.Row.Cells[CStrands].Value = "1"; };
            foreach (var l in last.Layers) AddLayer(l.Layer, l.Spec, false);
            foreach (string l in last.TrenchLayers) AddLayer(l, null, true);

            var one = TnFormKit.Grid(4);
            _type = Input(180);
            _section = Input(120);
            _conduit = Input(180);
            _strands = TnFormKit.Number(1, 1, 100, 0, 1);
            one.Controls.Add(TnFormKit.Label("Loại cáp:"), 0, 0);
            one.Controls.Add(_type, 1, 0);
            one.Controls.Add(TnFormKit.Label("Tiết diện:"), 2, 0);
            one.Controls.Add(_section, 3, 0);
            one.Controls.Add(TnFormKit.Label("Ống luồn:"), 0, 1);
            one.Controls.Add(_conduit, 1, 1);
            one.Controls.Add(TnFormKit.Label("Số sợi:"), 2, 1);
            one.Controls.Add(_strands, 3, 1);
            var assign = Row(Button("Chọn đường và gán", () => Assign(false)), Button("Xóa loại gán riêng", () => Assign(true)));
            one.Controls.Add(assign, 0, 2);
            one.SetColumnSpan(assign, 4);

            var a = TnFormKit.Grid(4);
            _k = TnFormKit.Number((decimal)last.AllowancePercent, 0, 100, 1, 1);
            _pole = TnFormKit.Number((decimal)last.DropAtPole, 0, 100, 2, 0.5m);
            _cabinet = TnFormKit.Number((decimal)last.DropAtCabinet, 0, 100, 2, 0.5m);
            _tol = TnFormKit.Number((decimal)last.Tolerance, 0.01m, 50, 2, 0.1m);
            a.Controls.Add(TnFormKit.Label("k, theo chiều dài (%):"), 0, 0);
            a.Controls.Add(_k, 1, 0);
            a.Controls.Add(TnFormKit.Label("Dung sai nối cột, tủ (m):"), 2, 0);
            a.Controls.Add(_tol, 3, 0);
            a.Controls.Add(TnFormKit.Label("a, một lần lên hoặc xuống cột (m):"), 0, 1);
            a.Controls.Add(_pole, 1, 1);
            a.Controls.Add(TnFormKit.Label("a, một lần vào hoặc ra tủ (m):"), 2, 1);
            a.Controls.Add(_cabinet, 3, 1);

            _all = Radio("Mọi đường có loại cáp trong Model Space", true);
            _picked = Radio("Chỉ các đường đã chọn", false);
            _pickedText = TnFormKit.Label("(chưa chọn)", true);
            _picked.CheckedChanged += (s, e) => { if (_picked.Checked && _handles.Count == 0) PickRequested?.Invoke(); };

            var run = Button("Tính", Run, true);
            AcceptButton = run;
            Build(new Control[]
            {
                TnFormKit.Group("Loại cáp theo layer (đánh dấu Là hào cho layer vẽ hào cáp)", _layers, 150),
                TnFormKit.Group("Gán riêng cho từng đường (ưu tiên hơn layer)", one),
                TnFormKit.Group("Dự phòng", a),
                TnFormKit.Group("Phạm vi", Row(_all, _picked, Button("Chọn...", () => PickRequested?.Invoke()), _pickedText)),
            }, run, Button("Khai báo thiết bị...", () => DevicesRequested?.Invoke()));
        }

        private static TextBox Input(int width) => new TextBox { Width = width, Anchor = AnchorStyles.Left, Margin = new Padding(0, 3, 12, 3) };

        private void AddLayer(string name, CableSpec? s, bool trench)
            => _layers.Rows.Add(name, s?.CableType ?? string.Empty, s?.Section ?? string.Empty, s == null ? string.Empty : s.Strands.ToString(CultureInfo.CurrentCulture),
                                s?.Conduit ?? string.Empty, trench);

        /// <summary>Các đường người dùng vừa chọn.</summary>
        public void SetPicked(IReadOnlyList<string>? handles)
        {
            if (IsDisposed) return;
            if (handles != null && handles.Count > 0) _handles = handles.ToList();
            _pickedText.Text = _handles.Count == 0 ? "(chưa chọn)" : "(" + _handles.Count + " đối tượng)";
            if (_handles.Count > 0) _picked.Checked = true;
            else _all.Checked = true;
        }

        private void Assign(bool clear)
        {
            var spec = new CableSpec { CableType = _type.Text.Trim(), Section = _section.Text.Trim(), Conduit = _conduit.Text.Trim(), Strands = (int)_strands.Value };
            if (!clear && spec.IsEmpty) { SetStatus("Nhập loại cáp hoặc tiết diện trước khi chọn đường."); _type.Focus(); return; }
            SetStatus(clear ? "Chọn các đường cần xóa loại cáp gán riêng, rồi nhấn Enter." : "Chọn các đường cần gán loại cáp, rồi nhấn Enter.");
            AssignRequested?.Invoke(new CableAssignInput { Spec = spec, Clear = clear });
        }

        /// <summary>Tham số đang nhập; dữ liệu sai thì báo ở dòng trạng thái và trả null.</summary>
        public CableInput? ReadInput()
        {
            _layers.EndEdit();
            var o = new CableInput
            {
                AllowancePercent = (double)_k.Value, DropAtPole = (double)_pole.Value, DropAtCabinet = (double)_cabinet.Value, Tolerance = (double)_tol.Value,
                Handles = _picked.Checked ? _handles.ToList() : new List<string>(),
            };
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DataGridViewRow r in _layers.Rows)
            {
                if (r.IsNewRow) continue;
                string layer = Cell(r, CLayer);
                var spec = new CableSpec { CableType = Cell(r, CType), Section = Cell(r, CSection), Conduit = Cell(r, CConduit) };
                bool trench = r.Cells[CTrench].Value is bool b && b;
                if (layer.Length == 0)
                {
                    if (!spec.IsEmpty || trench) { SetStatus("Dòng " + (r.Index + 1) + ": chưa chọn layer."); return null; }
                    continue;
                }
                if (!seen.Add(layer)) { SetStatus("Layer " + layer + " khai hai lần."); return null; }
                if (trench)
                {
                    if (!spec.IsEmpty) { SetStatus("Layer " + layer + ": layer hào không khai loại cáp. Vẽ cáp và hào trên hai layer khác nhau."); return null; }
                    o.TrenchLayers.Add(layer);
                    continue;
                }
                if (spec.IsEmpty) { SetStatus("Layer " + layer + ": nhập loại cáp hoặc tiết diện."); return null; }
                string n = Cell(r, CStrands);
                if (!int.TryParse(n.Length == 0 ? "1" : n, NumberStyles.None, CultureInfo.InvariantCulture, out int strands) || strands < 1 || strands > 100)
                {
                    SetStatus("Layer " + layer + ": số sợi phải từ 1 đến 100.");
                    return null;
                }
                spec.Strands = strands;
                o.Layers.Add(new CableLayerSpec { Layer = layer, Spec = spec });
            }
            if (_picked.Checked && o.Handles.Count == 0) { SetStatus("Chưa chọn đường nào."); return null; }
            return o;
        }

        private void Run()
        {
            var o = ReadInput();
            if (o == null) return;
            SetStatus("Đang tính...");
            RunRequested?.Invoke(o);
        }

        /// <summary>Đưa con trỏ tới ô dự phòng đang bằng 0.</summary>
        public void FocusAllowance()
        {
            var box = new[] { _k, _pole, _cabinet }.FirstOrDefault(n => n.Value == 0) ?? _k;
            box.Focus();
            box.Select(0, box.Text.Length);
            SetStatus("Nhập dự phòng rồi bấm Tính.");
        }
    }
}
