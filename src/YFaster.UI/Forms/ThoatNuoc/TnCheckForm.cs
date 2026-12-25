using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core.ThoatNuoc;

namespace YFaster.UI.Forms.ThoatNuoc
{
    /// <summary>Hộp thoại tham số YT_TN_QAQC. Chỉ thu tham số; lệnh gọi dịch vụ PipeCheckService.</summary>
    public sealed class TnCheckForm : YTFormBase
    {
        private readonly IReadOnlyList<string> _networks;
        private readonly CheckedListBox _netList;
        private readonly ComboBox _ground;
        private readonly NumericUpDown _step, _tol;
        private readonly CheckBox _slope, _cover, _spacing, _junction;
        private readonly List<ComboBox> _joins = new List<ComboBox>();
        private static readonly string[] JoinNames = { "Nối đỉnh", "Nối đáy", "Không kiểm" };
        private readonly RadioButton _road, _walk;
        private readonly TextBox _coverManual;
        private readonly Label _status;
        private readonly Panel _root;

        /// <summary>
        /// Người dùng bấm nút chạy. Có người nghe = hộp thoại KHÔNG modal: form giữ nguyên để chạy lại, lệnh báo kết quả qua <see cref="SetStatus"/>.
        /// Không có người nghe = dùng như hộp thoại modal (DialogResult = OK).
        /// </summary>
        public event Action<PipeCheckInput>? RunRequested;

        /// <summary>Người dùng bấm "Mở tệp ngưỡng..."; lệnh mở/tạo standards.override.json.</summary>
        public event Action? OpenThresholdFileRequested;

        /// <param name="networks">Tên các Pipe Network trong bản vẽ.</param>
        /// <param name="surfaces">Tên các mặt Civil 3D.</param>
        /// <param name="thresholdRows">Dòng ngưỡng tn.*: mã, mô tả, giá trị, trạng thái (TnThresholds.Describe).</param>
        /// <param name="last">Tham số lần chạy trước (để giữ lựa chọn), có thể null.</param>
        public TnCheckForm(IReadOnlyList<string> networks, IReadOnlyList<string> surfaces, IReadOnlyList<string[]> thresholdRows, PipeCheckInput? last)
        {
            _networks = networks ?? new string[0];
            last ??= new PipeCheckInput();
            Text = "Soát mạng cống thoát nước (YT_TN_QAQC)";
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            MaximizeBox = false;
            ClientSize = new Size(600, 760);
            MinimumSize = new Size(560, 560);
            Padding = new Padding(12);

            var root = _root = new Panel { Dock = DockStyle.Fill, AutoScroll = true };

            // Ngưỡng đang dùng (đặt trước vì Dock = Top xếp ngược)
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                Height = 150,
                BorderStyle = BorderStyle.None,
            };
            grid.Columns.Add("id", "Mã");
            grid.Columns.Add("desc", "Mô tả");
            grid.Columns.Add("val", "Giá trị");
            grid.Columns.Add("st", "Trạng thái");
            grid.Columns[0].FillWeight = 34;
            grid.Columns[1].FillWeight = 46;
            grid.Columns[2].FillWeight = 14;
            grid.Columns[3].FillWeight = 16;
            foreach (var r in thresholdRows ?? new List<string[]>()) grid.Rows.Add(r);
            var open = TnFormKit.SmallButton("Mở tệp ngưỡng...");
            open.Click += (s, e) => OpenThresholdFileRequested?.Invoke();
            var thNote = TnFormKit.Label("Ngưỡng \"chưa nhập\" thì bước kiểm tra tương ứng bị bỏ qua. Nhập giá trị đã đối chiếu TCVN 7957 vào tệp ghi đè.", true);
            thNote.MaximumSize = new Size(560, 0);
            var thPanel = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Fill, AutoSize = true };
            var gridHost = new Panel { Height = 150, Dock = DockStyle.Top };
            gridHost.Controls.Add(grid);
            thPanel.Controls.Add(gridHost);
            thPanel.Controls.Add(thNote);
            thPanel.Controls.Add(open);
            gridHost.Dock = DockStyle.Fill;
            thPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
            var gTh = TnFormKit.Group("Ngưỡng TCVN 7957 đang dùng (standards.vi.json + tệp ghi đè)", thPanel, 150 + 58);

            // Các bước kiểm tra
            var t = TnFormKit.Grid(3);
            _slope = TnFormKit.Check("Độ dốc tối thiểu theo D, dốc ngược, dốc bằng", last.CheckSlope);
            t.Controls.Add(_slope, 0, 0); t.SetColumnSpan(_slope, 3);
            _cover = TnFormKit.Check("Độ sâu chôn (đất − đỉnh ngoài ống)", last.CheckCover);
            t.Controls.Add(_cover, 0, 1); t.SetColumnSpan(_cover, 3);
            var loc = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(20, 0, 0, 0), WrapContents = false };
            _road = new RadioButton { Text = "Dưới đường xe chạy", AutoSize = true, Checked = last.Location == CoverLocation.DuoiDuong };
            _walk = new RadioButton { Text = "Dưới vỉa hè", AutoSize = true, Checked = last.Location == CoverLocation.ViaHe };
            loc.Controls.Add(_road);
            loc.Controls.Add(_walk);
            t.Controls.Add(loc, 0, 2); t.SetColumnSpan(loc, 3);
            var lblManual = TnFormKit.Label("Nhập tay (m), trống = theo cấu hình:");
            lblManual.Margin = new Padding(24, 6, 6, 3);
            _coverManual = new TextBox { Width = 80, Text = TnFormKit.Format(last.MinCoverOverride), Anchor = AnchorStyles.Left, TextAlign = HorizontalAlignment.Right };
            t.Controls.Add(lblManual, 0, 3); t.SetColumnSpan(lblManual, 2);
            t.Controls.Add(_coverManual, 2, 3);
            _spacing = TnFormKit.Check("Khoảng cách giếng tối đa theo D", last.CheckSpacing);
            t.Controls.Add(_spacing, 0, 4); t.SetColumnSpan(_spacing, 3);
            _junction = TnFormKit.Check("Nối cống tại giếng: đáy cống ra, đáy giếng, cách nối theo mạng, giật cấp", last.CheckJunction);
            t.Controls.Add(_junction, 0, 5); t.SetColumnSpan(_junction, 3);
            t.Controls.Add(TnFormKit.Label("Dung sai cao độ đáy (mm):"), 0, 6);
            _tol = TnFormKit.Number((decimal)(last.InvertTolerance * 1000), 0, 100, 0, 1);
            t.Controls.Add(_tol, 1, 6);
            _cover.CheckedChanged += (s, e) => { loc.Enabled = _coverManual.Enabled = _cover.Checked; };
            loc.Enabled = _coverManual.Enabled = _cover.Checked;
            var gChk = TnFormKit.Group("Kiểm tra", t);

            // Cách nối cống theo mạng (mưa: nối đỉnh, nước thải: nối đáy); đoán theo tên, người dùng sửa
            var tj = TnFormKit.Grid(2);
            int row = 0;
            foreach (var n in _networks)
            {
                var lbl = TnFormKit.Label(n);
                lbl.AutoEllipsis = true;
                tj.Controls.Add(lbl, 0, row);
                var cb = TnFormKit.Combo(JoinNames, JoinNames[(int)last.JoinFor(n)], 140);
                cb.Tag = n;
                tj.Controls.Add(cb, 1, row++);
                _joins.Add(cb);
            }
            var joinHint = TnFormKit.Label("Nối đỉnh: đỉnh trong cống ra không cao hơn đỉnh cống vào thấp nhất (giật cấp là đạt). Nối đáy: so theo đáy. "
                                           + "Hai cống cùng chảy vào không so với nhau. Giật cấp cao: ngưỡng tn.chenh_cao_giat_cap_toi_da.", true);
            joinHint.MaximumSize = new Size(540, 0);
            tj.Controls.Add(joinHint, 0, row); tj.SetColumnSpan(joinHint, 2);
            var gJoin = TnFormKit.Group("Cách nối cống tại giếng (theo mạng)", tj);
            _junction.CheckedChanged += (s, e) => { foreach (var c in _joins) c.Enabled = _junction.Checked; };
            foreach (var c in _joins) c.Enabled = _junction.Checked;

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
            var gGround = TnFormKit.Group("Cao độ mặt đất (cho độ sâu chôn)", tg);

            var gNet = TnFormKit.Group("Mạng cống (" + _networks.Count + ")", TnFormKit.NetworkList(_networks, last.NetworkNames, out _netList), 90);

            root.Controls.Add(gTh);
            root.Controls.Add(TnFormKit.Gap());
            root.Controls.Add(gJoin);
            root.Controls.Add(TnFormKit.Gap());
            root.Controls.Add(gChk);
            root.Controls.Add(TnFormKit.Gap());
            root.Controls.Add(gGround);
            root.Controls.Add(TnFormKit.Gap());
            root.Controls.Add(gNet);

            _status = new Label { Dock = DockStyle.Bottom, AutoSize = true, MinimumSize = new Size(0, 22), Padding = new Padding(0, 4, 0, 2), Tag = "muted" };
            var ok = new Button { Text = "Kiểm tra", Tag = "primary" };
            var cancel = new Button { Text = "Đóng", DialogResult = DialogResult.Cancel };
            cancel.Click += (s, e) => Close();
            ok.Click += (s, e) => Accept();
            AcceptButton = ok;
            CancelButton = cancel;

            Controls.Add(root);
            Controls.Add(_status);
            Controls.Add(TnFormKit.ButtonBar(ok, cancel));
            if (_networks.Count == 0) { _status.Text = "Bản vẽ chưa có Pipe Network nào."; ok.Enabled = false; }
        }

        /// <summary>Tham số đã chọn (lần bấm chạy gần nhất).</summary>
        public PipeCheckInput Input { get; private set; } = new PipeCheckInput();

        private void Accept()
        {
            if (_netList.CheckedItems.Count == 0) { _status.Text = "Chọn ít nhất một mạng cống."; return; }
            double? manual = TnFormKit.ParseNullable(_coverManual.Text);
            if (!string.IsNullOrWhiteSpace(_coverManual.Text) && (!manual.HasValue || manual.Value < 0))
            {
                _status.Text = "Độ sâu chôn nhập tay không hợp lệ.";
                return;
            }
            Input = new PipeCheckInput
            {
                NetworkNames = TnFormKit.CheckedNetworks(_netList, _networks.Count),
                GroundSurfaceName = _ground.SelectedIndex > 0 ? _ground.SelectedItem?.ToString() : null,
                SampleStep = (double)_step.Value,
                Location = _walk.Checked ? CoverLocation.ViaHe : CoverLocation.DuoiDuong,
                MinCoverOverride = manual,
                InvertTolerance = (double)_tol.Value / 1000,
                CheckSlope = _slope.Checked,
                CheckCover = _cover.Checked,
                CheckSpacing = _spacing.Checked,
                CheckJunction = _junction.Checked,
                JoinMethods = _joins.Select(c => new TnNetworkJoin { NetworkName = (string)c.Tag, Method = (TnJoinMethod)Math.Max(0, c.SelectedIndex) }).ToList(),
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
    }
}
