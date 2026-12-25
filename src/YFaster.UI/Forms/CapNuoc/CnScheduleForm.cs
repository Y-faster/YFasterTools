using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core.CapNuoc;
using YFaster.Core.ThoatNuoc;
using YFaster.UI.Forms.ThoatNuoc;

namespace YFaster.UI.Forms.CapNuoc
{
    /// <summary>Hộp thoại không modal của YT_CN_THONGKE: chọn mạng, cách đo chiều dài, loại phụ kiện, mặt đất và tham số hào.</summary>
    public sealed class CnScheduleForm : YTFormBase
    {
        private const string GroundFromReference = "(Mặt tham chiếu của từng ống)";

        private readonly IReadOnlyList<string> _networks;
        private readonly CheckedListBox _netList;
        private readonly RadioButton _len3D, _len2D;
        private readonly DataGridView _kinds;
        private readonly ComboBox _ground;
        private readonly NumericUpDown _step, _b, _bed, _m;
        private readonly CheckBox _trench, _raw;
        private readonly Label _status;
        private readonly Panel _root;
        private readonly GroupBox _kindGroup;

        private sealed class KindRow
        {
            public string Key = string.Empty;
            public CnPartKind Guess;
        }

        /// <summary>Bấm Thống kê: hộp thoại giữ nguyên, lệnh báo kết quả qua <see cref="SetStatus"/>.</summary>
        public event Action<WaterScheduleInput>? RunRequested;

        public CnScheduleForm(IReadOnlyList<string> networks, IReadOnlyList<string> surfaces, IReadOnlyList<CnPart> parts,
                              IReadOnlyList<CnKindRule> savedRules, WaterScheduleInput? last)
        {
            _networks = networks ?? new string[0];
            last ??= new WaterScheduleInput();
            var tr = last.Trench ?? new TrenchOptions();
            Text = "Thống kê cấp nước (YT_CN_THONGKE)";
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimumSize = new Size(560, 420);
            MinimizeBox = false;
            MaximizeBox = false;
            ClientSize = new Size(640, 660);
            Padding = new Padding(12);
            var root = _root = new Panel { Dock = DockStyle.Fill, AutoScroll = true };

            var gNet = TnFormKit.Group("Mạng cấp nước (" + _networks.Count + ")", TnFormKit.NetworkList(_networks, last.NetworkNames, out _netList), 90);

            var tl = TnFormKit.Grid(2);
            _len3D = Radio("3D giữa tâm hai phụ kiện", !last.Use2DLength);
            _len2D = Radio("Chiều dài bằng (2D)", last.Use2DLength);
            tl.Controls.Add(_len3D, 0, 0);
            tl.Controls.Add(_len2D, 1, 0);
            var gLen = TnFormKit.Group("Cách đo chiều dài ống", tl);

            _kinds = KindGrid();
            var gKind = _kindGroup = TnFormKit.Group("Loại phụ kiện, thiết bị", _kinds, 130);
            SetParts(parts ?? new CnPart[0], savedRules ?? new CnKindRule[0]);

            var t = TnFormKit.Grid(2);
            _trench = TnFormKit.Check("Tính khối lượng đào hào, đệm, đắp trả (ước tính)", tr.Compute);
            t.Controls.Add(_trench, 0, 0); t.SetColumnSpan(_trench, 2);
            t.Controls.Add(TnFormKit.Label("b – mở rộng mỗi bên (m):"), 0, 1);
            t.Controls.Add(_b = TnFormKit.Number((decimal)tr.ExtraWidthEachSide, 0, 5, 2, 0.05m), 1, 1);
            t.Controls.Add(TnFormKit.Label("Đệm dưới đáy ống (m):"), 0, 2);
            t.Controls.Add(_bed = TnFormKit.Number((decimal)tr.BeddingThickness, 0, 2, 2, 0.05m), 1, 2);
            t.Controls.Add(TnFormKit.Label("m – hệ số mái (0 = vách đứng):"), 0, 3);
            t.Controls.Add(_m = TnFormKit.Number((decimal)tr.SideSlope, 0, 5, 2, 0.25m), 1, 3);
            var preview = new TnScheduleForm.TrenchPreview { Width = 230, Dock = DockStyle.Right };
            var trenchHost = new Panel { Height = 170, Dock = DockStyle.Top };
            t.Dock = DockStyle.Fill;
            trenchHost.Controls.Add(t);
            trenchHost.Controls.Add(preview);
            var gTrench = TnFormKit.Group("Hào đặt ống", trenchHost, 170, t);

            var tg = TnFormKit.Grid(4);
            var surf = new List<string> { GroundFromReference };
            surf.AddRange(surfaces ?? new string[0]);
            _ground = TnFormKit.Combo(surf, string.IsNullOrWhiteSpace(last.GroundSurfaceName) ? GroundFromReference : last.GroundSurfaceName, 240);
            tg.Controls.Add(TnFormKit.Label("Mặt đất:"), 0, 0);
            tg.Controls.Add(_ground, 1, 0);
            tg.Controls.Add(TnFormKit.Label("Lấy mẫu mỗi (m):"), 2, 0);
            tg.Controls.Add(_step = TnFormKit.Number((decimal)(last.SampleStep > 0 ? last.SampleStep : 5), 0.5m, 100, 1, 0.5m), 3, 0);
            var gGround = TnFormKit.Group("Cao độ mặt đất (cho khối lượng hào)", tg);

            var opt = TnFormKit.Grid(1);
            opt.Controls.Add(_raw = TnFormKit.Check("Kèm bảng thuộc tính gốc trong Civil 3D (dùng khi thiếu vật liệu hoặc sai loại)", last.IncludeRawProperties), 0, 0);

            EventHandler upd = (s, e) =>
            {
                _b.Enabled = _bed.Enabled = _m.Enabled = _ground.Enabled = _step.Enabled = _trench.Checked;
                preview.Set((double)_b.Value, (double)_bed.Value, (double)_m.Value, _trench.Checked);
            };
            _trench.CheckedChanged += upd;
            _b.ValueChanged += upd;
            _bed.ValueChanged += upd;
            _m.ValueChanged += upd;

            // Dock = Top: thêm sau nằm trên
            foreach (var c in new Control[] { opt, gGround, gTrench, gKind, gLen, gNet })
            {
                root.Controls.Add(c);
                if (c != gNet) root.Controls.Add(TnFormKit.Gap());
            }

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
        }

        /// <summary>Khóa của mọi họ đang hiện trong bảng.</summary>
        public IReadOnlyList<string> KindKeys => _kinds.Rows.Cast<DataGridViewRow>().Select(r => ((KindRow)r.Tag!).Key).ToList();

        /// <summary>Các họ có loại khác loại tự nhận.</summary>
        public IReadOnlyList<CnKindRule> KindRules
            => _kinds.Rows.Cast<DataGridViewRow>()
                .Select(r => new { Row = (KindRow)r.Tag!, Kind = KindOf(r.Cells[3].Value?.ToString()) })
                .Where(x => x.Kind != x.Row.Guess)
                .Select(x => new CnKindRule { Key = x.Row.Key, Kind = x.Kind }).ToList();

        private static RadioButton Radio(string text, bool on) => new RadioButton { Text = text, Checked = on, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 4, 16, 2) };

        private static CnPartKind KindOf(string? text)
        {
            foreach (CnPartKind k in Enum.GetValues(typeof(CnPartKind)))
                if (CnClassifier.KindText(k) == text) return k;
            return CnPartKind.ChuaPhanLoai;
        }

        private static DataGridView KindGrid()
        {
            var g = new DataGridView
            {
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, EditMode = DataGridViewEditMode.EditOnEnter,
                BorderStyle = BorderStyle.FixedSingle, MinimumSize = new Size(0, 110),
            };
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nhóm", ReadOnly = true, FillWeight = 18 });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Họ (Part Family)", ReadOnly = true, FillWeight = 48 });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Số lượng", ReadOnly = true, FillWeight = 14 });
            var combo = new DataGridViewComboBoxColumn { HeaderText = "Loại", FillWeight = 26, FlatStyle = FlatStyle.Flat };
            foreach (CnPartKind k in Enum.GetValues(typeof(CnPartKind))) combo.Items.Add(CnClassifier.KindText(k));
            g.Columns.Add(combo);
            // Nhận giá trị ngay khi chọn, không đợi rời ô (bấm Thống kê liền sau khi chọn)
            g.CurrentCellDirtyStateChanged += (s, e) => { if (g.IsCurrentCellDirty) g.CommitEdit(DataGridViewDataErrorContexts.Commit); };

            // Mỗi dòng gắn với một họ qua Tag; không cho sắp xếp theo cột để giữ họ chưa phân loại ở trên cùng
            foreach (DataGridViewColumn c in g.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
            return g;
        }

        /// <summary>Nạp lại bảng loại theo phụ kiện đang có trong bản vẽ (gọi lúc mở và sau mỗi lần chạy).</summary>
        public void SetParts(IEnumerable<CnPart> parts, IReadOnlyList<CnKindRule> savedRules)
        {
            if (IsDisposed) return;
            int unknown = 0;
            _kinds.Rows.Clear();
            var groups = parts.GroupBy(CnClassifier.Key, StringComparer.OrdinalIgnoreCase)
                .Select(x => new { Part = x.First(), Count = x.Count(), Kind = CnClassifier.Classify(x.First(), savedRules) })
                .OrderBy(x => x.Kind == CnPartKind.ChuaPhanLoai ? 0 : 1).ThenBy(x => x.Part.IsAppurtenance).ThenBy(x => x.Part.Family, StringComparer.CurrentCultureIgnoreCase);
            foreach (var x in groups)
            {
                string name = string.IsNullOrWhiteSpace(x.Part.Family) ? x.Part.Description : x.Part.Family;
                if (!string.IsNullOrWhiteSpace(x.Part.PartType)) name += " [" + x.Part.PartType + "]";
                int i = _kinds.Rows.Add(x.Part.IsAppurtenance ? "Thiết bị" : "Phụ kiện", name, x.Count, CnClassifier.KindText(x.Kind));
                _kinds.Rows[i].Tag = new KindRow { Key = CnClassifier.Key(x.Part), Guess = CnClassifier.Guess(x.Part) };
                if (x.Kind == CnPartKind.ChuaPhanLoai) unknown++;
            }
            _kindGroup.Text = "Loại phụ kiện, thiết bị" + (unknown > 0 ? " (" + unknown + " họ chưa phân loại, chọn loại ở cột cuối)" : string.Empty);
        }

        private void Accept()
        {
            if (_netList.CheckedItems.Count == 0) { _status.Text = "Chọn ít nhất một mạng cấp nước."; return; }
            _kinds.EndEdit();
            _status.Text = "Đang chạy...";
            _status.Refresh();
            RunRequested?.Invoke(new WaterScheduleInput
            {
                NetworkNames = TnFormKit.CheckedNetworks(_netList, _networks.Count),
                Use2DLength = _len2D.Checked,
                GroundSurfaceName = _ground.SelectedIndex > 0 ? _ground.SelectedItem?.ToString() : null,
                SampleStep = (double)_step.Value,
                Trench = new TrenchOptions
                {
                    Compute = _trench.Checked, ExtraWidthEachSide = (double)_b.Value, BeddingThickness = (double)_bed.Value, SideSlope = (double)_m.Value,
                },
                KindRules = KindRules.ToList(),
                IncludeRawProperties = _raw.Checked,
            });
        }

        /// <summary>Dòng trạng thái dưới form.</summary>
        public void SetStatus(string text) { if (!IsDisposed) _status.Text = text ?? string.Empty; }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (!SizeRestored) Width = Math.Min(TnFormKit.ScaleToFont(this, Width), Screen.FromControl(this).WorkingArea.Width);
            TnFormKit.FitHeight(this, _root);
        }
    }
}
