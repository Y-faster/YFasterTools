using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core.GiaoThong;

namespace YFaster.UI.Forms
{
    /// <summary>
    /// Hộp thoại tham số lệnh YT_GT_COC (rải cọc). Không tham chiếu AutoCAD: phía lệnh truyền danh sách tuyến, mặt,
    /// hàm lấy trắc dọc theo tuyến; form trả <see cref="Result"/> (bản sao đã sửa của tham số ban đầu).
    /// </summary>
    public sealed class StakeoutForm : YTFormBase
    {
        private const string None = "(không lấy)";
        private const string DefaultStyle = "(mặc định Civil 3D)";
        private const string NoLabel = "(không ghi nhãn)";

        private readonly Func<string, IReadOnlyList<string>> _profilesOf;
        private readonly ComboBox _cboAlignment = Combo();
        private readonly ComboBox _cboProfile = Combo();
        private readonly ComboBox _cboSurface = Combo();
        private readonly CheckBox _chkKm = Check("Cọc Km");
        private readonly CheckBox _chkH = Check("Cọc H (100 m)");
        private readonly CheckBox _chkCurve = Check("Cọc đường cong TĐ, NĐ, P, NC, TC");
        private readonly CheckBox _chkStartEnd = Check("Cọc đầu, cuối tuyến");
        private readonly NumericUpDown _numDetail = Num(0, 1000, 1);
        private readonly CheckBox _chkCurveStep = Check("Trong cong dùng khoảng cách riêng");
        private readonly NumericUpDown _numCurve = Num(0, 1000, 1);
        private readonly TextBox _txtPrefix = new TextBox { Width = 60 };
        private readonly DataGridView _gridExtra = new DataGridView();
        private readonly CheckBox _chkSampleLine = Check("Tạo cọc là Sample Line Civil 3D (cọc động theo tuyến)");
        private readonly CheckBox _chkReplace = Check("Xóa cọc YFaster cũ trong nhóm trước khi tạo");
        private readonly ComboBox _cboGroup = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Width = 230 };
        private readonly ComboBox _cboSlStyle = Combo();
        private readonly ComboBox _cboLabelStyle = Combo();
        private readonly NumericUpDown _numLeft = Num(0, 10000, 2);
        private readonly NumericUpDown _numRight = Num(0, 10000, 2);
        private readonly CheckBox _chkSampleSurface = Check("Lấy mẫu mặt tự nhiên trong nhóm");
        private readonly StakeoutFormChoices _choices;
        private readonly TextBox _txtExcel = new TextBox { Width = 300 };
        private readonly Label _lblError = new Label { AutoSize = true, ForeColor = Color.IndianRed, Text = string.Empty };
        private readonly StakeoutInput _initial;

        /// <summary>Chỉ dùng cho Visual Studio Designer.</summary>
        public StakeoutForm()
            : this(new StakeoutFormChoices { Alignments = { "Tuyến 1" } }, new StakeoutInput())
        {
        }

        /// <param name="choices">Danh sách tuyến, trắc dọc, mặt, nhóm Sample Line, style có trong bản vẽ.</param>
        /// <param name="initial">Tham số lần trước (hoặc mặc định).</param>
        public StakeoutForm(StakeoutFormChoices choices, StakeoutInput initial)
        {
            _choices = choices ?? throw new ArgumentNullException(nameof(choices));
            var alignments = _choices.Alignments;
            var surfaces = _choices.Surfaces;
            _profilesOf = a => _choices.ProfilesOf(a);
            _initial = initial ?? new StakeoutInput();
            Text = "Rải cọc tuyến";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            // Bố cục tọa độ cố định (96 dpi, AutoScaleMode.Dpi tự co giãn): ổn định hơn AutoSize lồng nhau.
            const int W = 600, M = 12, GW = W - (2 * M);
            int y = M;

            var title = new Label { Text = "Rải cọc và lập bảng tọa độ cọc", AutoSize = true, Font = new Font(Font.FontFamily, 11F, FontStyle.Bold), Location = new Point(M, y) };
            Controls.Add(title);
            y += 26;
            var sub = new Label
            {
                Text = "Cọc chi tiết rải theo bội số lý trình. Cọc trùng lý trình được gộp, giữ tên ưu tiên: Km > H > đường cong > bổ sung > đầu/cuối tuyến > chi tiết.",
                Location = new Point(M, y), Size = new Size(GW, 34), Tag = "muted",
            };
            Controls.Add(sub);
            y += 40;

            // ---- Tuyến và nguồn cao độ
            var gTuyen = Group("Tuyến và nguồn cao độ", M, y, GW, 112);
            AddLabeled(gTuyen, "Tuyến (Alignment)", _cboAlignment, 24);
            AddLabeled(gTuyen, "Trắc dọc thiết kế", _cboProfile, 52);
            AddLabeled(gTuyen, "Mặt tự nhiên", _cboSurface, 80);
            y += gTuyen.Height + 8;

            // ---- Loại cọc
            var gCoc = Group("Loại cọc", M, y, GW, 142);
            Place(gCoc, _chkKm, 12, 22);
            Place(gCoc, _chkH, 200, 22);
            Place(gCoc, _chkStartEnd, 12, 46);
            Place(gCoc, _chkCurve, 200, 46);
            Place(gCoc, Lbl("Cọc chi tiết cách"), 12, 80);
            Place(gCoc, _numDetail, 128, 77);
            Place(gCoc, Lbl("m (0 = không rải).   Tên cọc: tiền tố"), 218, 80);
            Place(gCoc, _txtPrefix, 446, 77);
            Place(gCoc, Lbl("+ số"), 512, 80);
            Place(gCoc, _chkCurveStep, 12, 108);
            Place(gCoc, _numCurve, 262, 106);
            Place(gCoc, Lbl("m (0 = không rải trong cong)"), 352, 109);
            y += gCoc.Height + 8;

            // ---- Cọc bổ sung
            var gExtra = Group("Cọc bổ sung (cống, cầu, giao cắt...): tên và lý trình", M, y, GW, 132);
            _gridExtra.Location = new Point(12, 22);
            _gridExtra.Size = new Size(GW - 24, 98);
            _gridExtra.AllowUserToResizeRows = false;
            _gridExtra.RowHeadersVisible = false;
            _gridExtra.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _gridExtra.Columns.Add("Ten", "Tên cọc");
            _gridExtra.Columns.Add("LyTrinh", "Lý trình: 1250.5 hoặc Km1+250.50");
            gExtra.Controls.Add(_gridExtra);
            y += gExtra.Height + 8;

            // ---- Sample Line
            var gSl = Group("Cọc trên bản vẽ: Sample Line Civil 3D", M, y, GW, 190);
            Place(gSl, _chkSampleLine, 12, 22);
            Place(gSl, Lbl("Sample Line Group"), 12, 53);
            Place(gSl, _cboGroup, 160, 50);
            Place(gSl, Lbl("(có sẵn hoặc gõ tên mới)"), 396, 53);
            Place(gSl, Lbl("Style Sample Line"), 12, 81);
            _cboSlStyle.Width = 380;
            Place(gSl, _cboSlStyle, 160, 78);
            Place(gSl, Lbl("Label style (nhóm mới)"), 12, 109);
            _cboLabelStyle.Width = 380;
            Place(gSl, _cboLabelStyle, 160, 106);
            Place(gSl, Lbl("Bề rộng trái"), 12, 139);
            Place(gSl, _numLeft, 160, 136);
            Place(gSl, Lbl("m     phải"), 250, 139);
            Place(gSl, _numRight, 320, 136);
            Place(gSl, Lbl("m"), 410, 139);
            Place(gSl, _chkReplace, 12, 162);
            Place(gSl, _chkSampleSurface, 320, 162);
            y += gSl.Height + 8;

            // ---- Xuất
            var gVe = Group("Xuất bảng", M, y, GW, 56);
            Place(gVe, Lbl("Ghi Excel"), 12, 26);
            _txtExcel.Width = 380;
            Place(gVe, _txtExcel, 80, 23);
            var btnBrowse = new Button { Text = "Chọn...", Size = new Size(80, 25) };
            btnBrowse.Click += (s, e) => BrowseExcel();
            Place(gVe, btnBrowse, 468, 22);
            y += gVe.Height + 4;
            var hint = new Label { Text = "Để trống Ghi Excel: vẫn xuất được từ bảng kết quả sau khi rải.", AutoSize = true, Tag = "muted", Location = new Point(M, y) };
            Controls.Add(hint);
            y += 24;

            // ---- Nút
            var btnOk = new Button { Text = "Rải cọc", Tag = "primary", Size = new Size(100, 30), Location = new Point(W - M - 100 - 8 - 90, y) };
            var btnCancel = new Button { Text = "Hủy", Size = new Size(90, 30), DialogResult = DialogResult.Cancel, Location = new Point(W - M - 90, y) };
            btnOk.Click += (s, e) => Accept();
            _lblError.Location = new Point(M, y + 7);
            _lblError.MaximumSize = new Size(W - (2 * M) - 210, 0);
            Controls.Add(_lblError);
            Controls.Add(btnOk);
            Controls.Add(btnCancel);
            AcceptButton = btnOk;
            CancelButton = btnCancel;
            ClientSize = new Size(W, y + 30 + M);

            // ---- Dữ liệu
            _cboAlignment.Items.AddRange(alignments.Cast<object>().ToArray());
            _cboSurface.Items.Add(None);
            _cboSurface.Items.AddRange(surfaces.Cast<object>().ToArray());
            _cboSlStyle.Items.Add(DefaultStyle);
            _cboSlStyle.Items.AddRange(_choices.SampleLineStyles.Cast<object>().ToArray());
            _cboLabelStyle.Items.Add(NoLabel);
            _cboLabelStyle.Items.AddRange(_choices.LabelStyles.Cast<object>().ToArray());
            _cboAlignment.SelectedIndexChanged += (s, e) => { FillProfiles(); FillGroups(null); };
            _chkSampleLine.CheckedChanged += (s, e) => SyncEnabled();
            _chkCurveStep.CheckedChanged += (s, e) => SyncEnabled();
            LoadFrom(_initial, alignments);
        }

        /// <summary>Tham số sau khi bấm "Rải cọc". Null nếu hủy.</summary>
        public StakeoutInput? Result { get; private set; }

        private void LoadFrom(StakeoutInput i, IReadOnlyList<string> alignments)
        {
            int ai = alignments.ToList().FindIndex(a => string.Equals(a, i.AlignmentName, StringComparison.OrdinalIgnoreCase));
            _cboAlignment.SelectedIndex = alignments.Count == 0 ? -1 : Math.Max(0, ai);
            FillProfiles();
            SelectItem(_cboProfile, i.ProfileName);
            SelectItem(_cboSurface, i.SurfaceName);
            _chkKm.Checked = i.IncludeKm;
            _chkH.Checked = i.IncludeH;
            _chkCurve.Checked = i.IncludeCurvePoints;
            _chkStartEnd.Checked = i.IncludeStartEnd;
            _numDetail.Value = Clamp(_numDetail, i.DetailInterval);
            _chkCurveStep.Checked = i.CurveInterval.HasValue;
            _numCurve.Value = Clamp(_numCurve, i.CurveInterval ?? (i.DetailInterval > 0 ? i.DetailInterval / 2 : 10));
            _txtPrefix.Text = i.DetailPrefix ?? string.Empty;
            foreach (var x in i.ExtraStakes ?? new List<ExtraStake>())
                _gridExtra.Rows.Add(x.Name, x.Station.ToString("0.######", CultureInfo.CurrentCulture));
            _chkSampleLine.Checked = i.CreateSampleLines;
            _chkReplace.Checked = i.ReplaceOld;
            FillGroups(i.SampleLineGroupName);
            SelectItem(_cboSlStyle, i.SampleLineStyleName);
            SelectItem(_cboLabelStyle, i.LabelStyleName);
            _numLeft.Value = Clamp(_numLeft, i.SwathLeft);
            _numRight.Value = Clamp(_numRight, i.SwathRight);
            _chkSampleSurface.Checked = i.SampleSurface;
            _txtExcel.Text = i.ExcelPath ?? string.Empty;
            SyncEnabled();
        }

        private void FillProfiles()
        {
            string? keep = _cboProfile.SelectedItem as string;
            _cboProfile.Items.Clear();
            _cboProfile.Items.Add(None);
            if (_cboAlignment.SelectedItem is string a)
                _cboProfile.Items.AddRange(_profilesOf(a).Cast<object>().ToArray());
            SelectItem(_cboProfile, keep);
        }

        private void FillGroups(string? wanted)
        {
            string? keep = wanted;
            _cboGroup.Items.Clear();
            var groups = _cboAlignment.SelectedItem is string a ? _choices.GroupsOf(a) : new List<string>();
            _cboGroup.Items.AddRange(groups.Cast<object>().ToArray());
            string def = _cboAlignment.SelectedItem is string an ? an + " - Cọc" : string.Empty;
            _cboGroup.Text = !string.IsNullOrWhiteSpace(keep) ? keep! : def;
        }

        private void SyncEnabled()
        {
            _numCurve.Enabled = _chkCurveStep.Checked;
            _chkReplace.Enabled = _cboGroup.Enabled = _cboSlStyle.Enabled = _cboLabelStyle.Enabled = _numLeft.Enabled = _numRight.Enabled
                = _chkSampleSurface.Enabled = _chkSampleLine.Checked;
        }

        private void BrowseExcel()
        {
            using (var dlg = new SaveFileDialog { Filter = "Excel (*.xlsx)|*.xlsx", FileName = "ToaDoCoc_" + (_cboAlignment.SelectedItem as string ?? "Tuyen") + ".xlsx", OverwritePrompt = true })
                if (dlg.ShowDialog(this) == DialogResult.OK) _txtExcel.Text = dlg.FileName;
        }

        private void Accept()
        {
            _lblError.Text = string.Empty;
            if (!(_cboAlignment.SelectedItem is string alignment)) { Fail("Chưa chọn tuyến."); return; }
            if (_chkSampleLine.Checked && string.IsNullOrWhiteSpace(_cboGroup.Text)) { Fail("Chưa nhập tên Sample Line Group."); return; }
            if (_chkSampleLine.Checked && _numLeft.Value + _numRight.Value <= 0) { Fail("Bề rộng trái + phải phải > 0."); return; }

            var extras = new List<ExtraStake>();
            foreach (DataGridViewRow r in _gridExtra.Rows)
            {
                if (r.IsNewRow) continue;
                string name = Convert.ToString(r.Cells[0].Value, CultureInfo.CurrentCulture)?.Trim() ?? string.Empty;
                string sta = Convert.ToString(r.Cells[1].Value, CultureInfo.CurrentCulture)?.Trim() ?? string.Empty;
                if (name.Length == 0 && sta.Length == 0) continue;
                if (!StationParser.TryParse(sta, out double v)) { Fail("Lý trình cọc bổ sung \"" + name + "\" không đọc được: " + sta); return; }
                extras.Add(new ExtraStake { Name = name, Station = v });
            }

            Result = new StakeoutInput
            {
                AlignmentName = alignment,
                ProfileName = _cboProfile.SelectedItem is string p && p != None ? p : null,
                SurfaceName = _cboSurface.SelectedItem is string sf && sf != None ? sf : null,
                IncludeKm = _chkKm.Checked,
                IncludeH = _chkH.Checked,
                IncludeCurvePoints = _chkCurve.Checked,
                IncludeStartEnd = _chkStartEnd.Checked,
                DetailInterval = (double)_numDetail.Value,
                CurveInterval = _chkCurveStep.Checked ? (double)_numCurve.Value : (double?)null,
                DetailPrefix = _txtPrefix.Text.Trim(),
                ExtraStakes = extras,
                CreateSampleLines = _chkSampleLine.Checked,
                ReplaceOld = _chkReplace.Checked,
                SampleLineGroupName = _cboGroup.Text.Trim(),
                SampleLineStyleName = _cboSlStyle.SelectedItem is string st && st != DefaultStyle ? st : null,
                LabelStyleName = _cboLabelStyle.SelectedItem is string ls && ls != NoLabel ? ls : null,
                SwathLeft = (double)_numLeft.Value,
                SwathRight = (double)_numRight.Value,
                SampleSurface = _chkSampleSurface.Checked,
                ExcelPath = string.IsNullOrWhiteSpace(_txtExcel.Text) ? null : _txtExcel.Text.Trim(),
            };
            DialogResult = DialogResult.OK;
            Close();
        }

        private void Fail(string message) => _lblError.Text = message;

        // ---------- dựng control ----------

        private static ComboBox Combo() => new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };

        private static CheckBox Check(string text) => new CheckBox { Text = text, AutoSize = true };

        private static NumericUpDown Num(decimal min, decimal max, int decimals)
            => new NumericUpDown { Minimum = min, Maximum = max, DecimalPlaces = decimals, Width = 84, Increment = decimals > 1 ? 0.5m : 1 };

        private static decimal Clamp(NumericUpDown n, double v)
            => double.IsNaN(v) || v <= (double)n.Minimum ? n.Minimum : v >= (double)n.Maximum ? n.Maximum : (decimal)v;

        private GroupBox Group(string text, int x, int y, int w, int h)
        {
            var g = new GroupBox { Text = text, Location = new Point(x, y), Size = new Size(w, h) };
            Controls.Add(g);
            return g;
        }

        private static Label Lbl(string text) => new Label { Text = text, AutoSize = true };

        private static void Place(Control parent, Control c, int x, int y)
        {
            c.Location = new Point(x, y);
            parent.Controls.Add(c);
        }

        private static void AddLabeled(Control parent, string label, Control c, int y)
        {
            Place(parent, Lbl(label), 12, y + 3);
            c.Width = 380;
            Place(parent, c, 160, y);
        }

        private static void SelectItem(ComboBox c, string? value)
        {
            int idx = -1;
            if (!string.IsNullOrWhiteSpace(value))
                for (int i = 0; i < c.Items.Count; i++)
                    if (string.Equals(c.Items[i] as string, value, StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
            c.SelectedIndex = idx >= 0 ? idx : (c.Items.Count > 0 ? 0 : -1);
        }
    }
}

namespace YFaster.UI.Forms
{
    /// <summary>Dữ liệu chọn cho <see cref="StakeoutForm"/>, đọc từ bản vẽ (tuyến, trắc dọc, mặt, nhóm Sample Line, style từ template).</summary>
    public sealed class StakeoutFormChoices
    {
        public List<string> Alignments { get; } = new List<string>();
        public List<string> Surfaces { get; } = new List<string>();
        public List<string> SampleLineStyles { get; } = new List<string>();
        public List<string> LabelStyles { get; } = new List<string>();
        public Dictionary<string, List<string>> Profiles { get; } = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, List<string>> Groups { get; } = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<string> ProfilesOf(string alignment) => Profiles.TryGetValue(alignment, out var l) ? l : new List<string>();
        public IReadOnlyList<string> GroupsOf(string alignment) => Groups.TryGetValue(alignment, out var l) ? l : new List<string>();
    }
}
