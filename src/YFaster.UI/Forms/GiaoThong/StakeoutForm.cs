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
    /// Hộp thoại không modal của YT_GT_COC: rải cọc (Sample Line) cho một hoặc nhiều tuyến cùng lúc.
    /// Chọn tuyến trong bảng hoặc trên màn hình; bấm "Rải cọc" chạy lệnh và giữ hộp thoại mở để rải tiếp tuyến khác.
    /// Không tham chiếu AutoCAD: mọi thao tác bản vẽ qua <see cref="IStakeoutHost"/>.
    /// </summary>
    public sealed class StakeoutForm : GtFormBase
    {
        private const string None = "(không lấy)";
        private const string DefaultStyle = "(mặc định Civil 3D)";
        private const string KeepLabel = "(giữ nhãn đang có)";
        private const string RemoveLabel = "(xóa nhãn của nhóm)";
        private const string AnyAlignment = "(tuyến đang rải)";

        private readonly IStakeoutHost _host;
        private StakeoutFormChoices _choices;
        private readonly AlignmentGrid _grid = new AlignmentGrid();
        private readonly CheckBox _chkOnlyNew = Check("Chỉ hiện tuyến chưa rải");
        private readonly Label _lblCount = Lbl(string.Empty, "muted");
        private readonly ComboBox _cboSurface = Combo(260);
        private readonly CheckBox _chkKm = Check("Cọc Km");
        private readonly CheckBox _chkH = Check("Cọc H (100 m)");
        private readonly CheckBox _chkCurve = Check("Cọc đường cong TĐ, NĐ, P, NC, TC");
        private readonly CheckBox _chkStartEnd = Check("Cọc đầu, cuối tuyến");
        private readonly NumericUpDown _numDetail = Num(0, 1000, 1);
        private readonly CheckBox _chkCurveStep = Check("Trong cong dùng khoảng cách riêng");
        private readonly NumericUpDown _numCurve = Num(0, 1000, 1);
        private readonly TextBox _txtPrefix = new TextBox { Width = 60 };
        private readonly DataGridView _gridExtra = new DataGridView();
        private readonly CheckBox _chkReplace = Check("Xóa cọc YFaster cũ trong nhóm trước khi tạo (giữ Sample Line vẽ tay)");
        private readonly ComboBox _cboSlStyle = Combo(420);
        private readonly ComboBox _cboLabelStyle = Combo(420);
        private readonly NumericUpDown _numLeft = Num(0, 10000, 2);
        private readonly NumericUpDown _numRight = Num(0, 10000, 2);
        private readonly CheckBox _chkSampleSurface = Check("Lấy mẫu mặt tự nhiên trong nhóm");
        private readonly Button _btnRun = Btn("Rải cọc", 130, "primary");
        private DataGridViewComboBoxColumn _colExtraAlignment = new DataGridViewComboBoxColumn();
        private List<string> _extraAlignments = new List<string>();

        /// <summary>Chỉ dùng cho Visual Studio Designer.</summary>
        public StakeoutForm()
            : this(new NullHost(), new StakeoutInput())
        {
        }

        /// <param name="host">Phía AutoCAD: đọc bản vẽ, chọn tuyến, chạy lệnh.</param>
        /// <param name="initial">Tham số lần trước (hoặc mặc định). Tuyến trong <see cref="StakeoutInput.Alignments"/> được chọn sẵn.</param>
        /// <param name="choices">Dữ liệu đã đọc sẵn từ bản vẽ (null = đọc qua <paramref name="host"/>).</param>
        public StakeoutForm(IStakeoutHost host, StakeoutInput initial, StakeoutFormChoices? choices = null)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            initial ??= new StakeoutInput();
            _choices = choices ?? _host.LoadChoices();
            Text = "Rải cọc tuyến";
            const int W = 680, M = 12, GW = W - (2 * M);
            int y = M;

            Controls.Add(new Label { Text = "Rải cọc thành Sample Line Civil 3D", AutoSize = true, Font = new Font(Font.FontFamily, 11F, FontStyle.Bold), Location = new Point(M, y) });
            y += 26;
            Controls.Add(new Label
            {
                Text = "Chọn một hoặc nhiều tuyến (đánh dấu trong bảng hoặc chọn trên màn hình). Hộp thoại không khóa bản vẽ: rải xong vẫn mở để rải tiếp. "
                       + "Xuất bảng tọa độ: lệnh YT_GT_BANGCOC sau khi chốt cọc.",
                Location = new Point(M, y), Size = new Size(GW, 34), Tag = "muted",
            });
            y += 40;

            // ---- Tuyến
            var gTuyen = Group("Tuyến cần rải cọc", M, y, GW, 262);
            var btnPick = Place(gTuyen, Btn("Chọn trên màn hình...", 150), 12, 22);
            var btnAll = Place(gTuyen, Btn("Chọn tất cả", 96), 168, 22);
            var btnNone = Place(gTuyen, Btn("Bỏ chọn", 80), 270, 22);
            var btnReload = Place(gTuyen, Btn("Làm mới", 80), 356, 22);
            Place(gTuyen, _chkOnlyNew, 448, 27);
            btnReload.Click += (s, e) => Reload();
            _grid.Location = new Point(12, 56);
            _grid.Size = new Size(GW - 24, 162);
            gTuyen.Controls.Add(_grid);
            Place(gTuyen, Lbl("Mặt tự nhiên"), 12, 231);
            Place(gTuyen, _cboSurface, 100, 228);
            Place(gTuyen, _lblCount, 380, 231);
            btnPick.Click += (s, e) => Pick();
            btnAll.Click += (s, e) => _grid.CheckAll(true);
            btnNone.Click += (s, e) => _grid.CheckAll(false);
            _chkOnlyNew.CheckedChanged += (s, e) => _grid.OnlyNotStaked = _chkOnlyNew.Checked;
            _grid.CheckedChanged += (s, e) => UpdateCount();
            y += gTuyen.Height + 8;

            // ---- Loại cọc
            var gCoc = Group("Loại cọc (áp cho mọi tuyến đã chọn)", M, y, GW, 142);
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
            var gExtra = Group("Cọc bổ sung (cống, cầu, giao cắt...)", M, y, GW, 122);
            _gridExtra.Location = new Point(12, 22);
            _gridExtra.Size = new Size(GW - 24, 88);
            _gridExtra.AllowUserToResizeRows = false;
            _gridExtra.RowHeadersVisible = false;
            _gridExtra.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _gridExtra.EditMode = DataGridViewEditMode.EditOnEnter;
            _gridExtra.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            _colExtraAlignment = NewExtraAlignmentColumn();
            _gridExtra.Columns.Add(_colExtraAlignment);
            _gridExtra.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tên cọc", FillWeight = 30 });
            _gridExtra.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Lý trình (1250.5 hoặc Km1+250.50)", FillWeight = 40 });
            _gridExtra.DataError += (s, e) => e.ThrowException = false;
            gExtra.Controls.Add(_gridExtra);
            y += gExtra.Height + 8;

            // ---- Sample Line
            var gSl = Group("Sample Line: style từ template (áp cả khi rải lại)", M, y, GW, 162);
            Place(gSl, Lbl("Style Sample Line"), 12, 25);
            Place(gSl, _cboSlStyle, 170, 22);
            Place(gSl, Lbl("Nhãn (label style)"), 12, 53);
            Place(gSl, _cboLabelStyle, 170, 50);
            Place(gSl, Lbl("Bề rộng trái"), 12, 83);
            Place(gSl, _numLeft, 170, 80);
            Place(gSl, Lbl("m     phải"), 260, 83);
            Place(gSl, _numRight, 330, 80);
            Place(gSl, Lbl("m"), 420, 83);
            Place(gSl, _chkReplace, 12, 110);
            Place(gSl, _chkSampleSurface, 12, 134);
            y += gSl.Height + 10;

            // ---- Trạng thái + nút
            var btnClose = Btn("Đóng", 90);
            _btnRun.Location = new Point(W - M - 130 - 8 - 90, y);
            btnClose.Location = new Point(W - M - 90, y);
            StatusLabel.Location = new Point(M, y);
            StatusLabel.Size = new Size(W - (2 * M) - 240, 40);
            _btnRun.Click += (s, e) => RunStakeout();
            btnClose.Click += (s, e) => Close();
            Controls.Add(StatusLabel);
            Controls.Add(_btnRun);
            Controls.Add(btnClose);
            AcceptButton = _btnRun;
            ClientSize = new Size(W, y + 40 + M);

            _chkCurveStep.CheckedChanged += (s, e) => _numCurve.Enabled = _chkCurveStep.Checked;
            LoadFrom(initial);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // Không tự mở ô sửa (EditOnEnter) ở dòng đầu khi hộp thoại vừa hiện
            _gridExtra.CurrentCell = null;
            _grid.CurrentCell = null;
        }

        /// <summary>Tham số của lần bấm "Rải cọc" gần nhất (để lệnh nhớ trong phiên).</summary>
        public StakeoutInput? LastInput { get; private set; }

        /// <summary>Đọc lại tuyến, nhóm, tình trạng cọc, style từ bản vẽ (giữ lựa chọn hiện có).</summary>
        public void Reload()
        {
            if (Busy) return;
            try
            {
                var keep = _grid.States();
                _choices = _host.LoadChoices();
                FillChoices(keep);
                SetStatus("Đã đọc lại bản vẽ.", false);
            }
            catch (Exception ex)
            {
                SetStatus("Không đọc lại được bản vẽ: " + ex.Message, true);
            }
        }

        /// <summary>Đánh dấu chọn thêm các tuyến (tập chọn sẵn khi gọi lệnh, hoặc gọi lại lệnh khi hộp thoại đang mở).</summary>
        public void CheckAlignments(IEnumerable<string> names)
        {
            int n = _grid.CheckByName(names);
            if (n > 0) SetStatus("Đã chọn thêm " + n + " tuyến.", false);
        }

        private void LoadFrom(StakeoutInput i)
        {
            FillChoices(i.Alignments.Select(t => new AlignmentRowState
            {
                AlignmentName = t.AlignmentName, Checked = true, ProfileName = t.ProfileName, SampleLineGroupName = t.SampleLineGroupName,
            }));
            SelectItem(_cboSurface, i.SurfaceName);
            _chkKm.Checked = i.IncludeKm;
            _chkH.Checked = i.IncludeH;
            _chkCurve.Checked = i.IncludeCurvePoints;
            _chkStartEnd.Checked = i.IncludeStartEnd;
            _numDetail.Value = Clamp(_numDetail, i.DetailInterval);
            _chkCurveStep.Checked = i.CurveInterval.HasValue;
            _numCurve.Enabled = _chkCurveStep.Checked;
            _numCurve.Value = Clamp(_numCurve, i.CurveInterval ?? (i.DetailInterval > 0 ? i.DetailInterval / 2 : 10));
            _txtPrefix.Text = i.DetailPrefix ?? string.Empty;
            _gridExtra.Rows.Clear();
            foreach (var x in i.ExtraStakes ?? new List<ExtraStake>())
            {
                _gridExtra.Rows.Add(PickItem(_colExtraAlignment.Items, x.AlignmentName) ?? AnyAlignment, x.Name,
                                    x.Station.ToString("0.######", CultureInfo.CurrentCulture));
            }
            _chkReplace.Checked = i.ReplaceOld;
            SelectItem(_cboSlStyle, i.SampleLineStyleName);
            SelectItem(_cboLabelStyle, i.RemoveLabels ? RemoveLabel : i.LabelStyleName);
            _numLeft.Value = Clamp(_numLeft, i.SwathLeft);
            _numRight.Value = Clamp(_numRight, i.SwathRight);
            _chkSampleSurface.Checked = i.SampleSurface;
        }

        /// <summary>Đổ danh sách đọc từ bản vẽ vào bảng tuyến và các ô chọn, giữ lựa chọn hiện có.</summary>
        private void FillChoices(IEnumerable<AlignmentRowState>? keep = null)
        {
            if (!string.IsNullOrEmpty(_choices.DocumentName)) Text = "Rải cọc tuyến – " + _choices.DocumentName;
            _grid.Load(_choices, keep);
            Fill(_cboSurface, None, _choices.Surfaces);
            Fill(_cboSlStyle, DefaultStyle, _choices.SampleLineStyles);
            Fill(_cboLabelStyle, KeepLabel, new[] { RemoveLabel }.Concat(_choices.LabelStyles));
            SyncExtraAlignments();
            UpdateCount();
        }

        /// <summary>
        /// Danh sách tuyến của cột "Tuyến" (cọc bổ sung) theo bản vẽ. Thay cả cột thay vì sửa Items của cột đang gắn vào bảng
        /// (sửa Items khi bảng có ô rỗng làm DataGridViewComboBoxCell ném lỗi); giá trị cũ không còn tuyến → "(tuyến đang rải)".
        /// </summary>
        private void SyncExtraAlignments()
        {
            if (_extraAlignments.SequenceEqual(_choices.Alignments, StringComparer.OrdinalIgnoreCase)) return;

            var values = _gridExtra.Rows.Cast<DataGridViewRow>().Where(r => !r.IsNewRow).Select(r => r.Cells[0].Value as string).ToList();
            var col = NewExtraAlignmentColumn();
            if (_gridExtra.Columns.Contains(_colExtraAlignment)) _gridExtra.Columns.Remove(_colExtraAlignment);
            _colExtraAlignment = col;
            _gridExtra.Columns.Insert(0, col);
            var wanted = new HashSet<string>(_choices.Alignments, StringComparer.OrdinalIgnoreCase);
            for (int r = 0; r < values.Count && r < _gridExtra.Rows.Count; r++)
                _gridExtra.Rows[r].Cells[0].Value = values[r] != null && wanted.Contains(values[r]!) ? (object)values[r]! : AnyAlignment;
        }

        private DataGridViewComboBoxColumn NewExtraAlignmentColumn()
        {
            _extraAlignments = _choices.Alignments.ToList();
            var col = new DataGridViewComboBoxColumn { HeaderText = "Tuyến", FillWeight = 40, FlatStyle = FlatStyle.Flat };
            col.Items.Add(AnyAlignment);
            foreach (var a in _choices.Alignments) col.Items.Add(a);
            return col;
        }

        private void UpdateCount()
        {
            int n = _grid.CheckedCount;
            int notStaked = _choices.Alignments.Count(a => _choices.StatusOf(a) == StakeoutFormChoices.NotStaked);
            _lblCount.Text = "Đã chọn " + n + "/" + _choices.Alignments.Count + " tuyến · " + notStaked + " tuyến chưa rải";
            _btnRun.Text = n > 1 ? "Rải cọc " + n + " tuyến" : "Rải cọc";
        }

        private void Pick()
        {
            if (Busy) return;
            SetBusy(true, "Chọn tuyến trên màn hình, Enter để kết thúc...");
            _host.PickAlignments(names =>
            {
                if (IsDisposed) return;
                SetBusy(false);
                int n = names == null ? 0 : _grid.CheckByName(names);
                SetStatus(n == 0 ? "Không chọn được tuyến nào." : "Đã chọn " + n + " tuyến trên màn hình.", n == 0);
                Activate();
            });
        }

        private void RunStakeout()
        {
            if (Busy) return;
            var input = BuildInput(out string? error);
            if (input == null)
            {
                SetStatus(error ?? "Tham số chưa hợp lệ.", true);
                return;
            }
            // Rải lại tuyến đã có cọc: cọc YFaster đã dời/đổi tên tay sẽ bị xóa và tạo lại, hỏi trước
            var staked = input.Alignments.Where(t => _choices.StatusOf(t.AlignmentName) != StakeoutFormChoices.NotStaked).Select(t => t.AlignmentName).ToList();
            if (input.ReplaceOld && staked.Count > 0
                && MessageBox.Show(this, staked.Count + " tuyến đã có cọc (" + string.Join(", ", staked.Take(5)) + (staked.Count > 5 ? "..." : string.Empty)
                                   + "). Rải lại sẽ xóa cọc YFaster cũ trong nhóm và tạo lại; cọc đã dời hoặc đổi tên tay sẽ mất.\n\nTiếp tục?",
                                   Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            LastInput = input;
            var keep = _grid.States();
            SetBusy(true, "Đang rải cọc " + input.Alignments.Count + " tuyến...");
            _host.Run(input, summary =>
            {
                if (IsDisposed) return;
                SetBusy(false);
                // Đọc lại tình trạng cọc; bỏ chọn tuyến vừa rải để chọn tiếp tuyến khác
                try
                {
                    _choices = _host.LoadChoices();
                    if (summary != null)
                        foreach (var k in keep) k.Checked = false;
                    FillChoices(keep);
                }
                catch (Exception ex)
                {
                    SetStatus("Không đọc lại được bản vẽ: " + ex.Message, true);
                    return;
                }
                SetStatus(summary ?? "Rải cọc bị lỗi: xem dòng lệnh.", summary == null);
            });
        }

        /// <summary>Tham số từ hộp thoại; null kèm lỗi nếu chưa hợp lệ.</summary>
        public StakeoutInput? BuildInput(out string? error)
        {
            error = null;
            var targets = _grid.CheckedStates();
            if (targets.Count == 0) { error = "Chưa chọn tuyến nào (đánh dấu trong bảng hoặc Chọn trên màn hình)."; return null; }
            if (_numLeft.Value + _numRight.Value <= 0) { error = "Bề rộng trái + phải phải > 0."; return null; }
            var noGroup = targets.FirstOrDefault(t => string.IsNullOrWhiteSpace(t.SampleLineGroupName));
            if (noGroup != null) { error = "Tuyến " + noGroup.AlignmentName + " chưa có tên nhóm Sample Line."; return null; }

            _gridExtra.EndEdit();
            var extras = new List<ExtraStake>();
            foreach (DataGridViewRow r in _gridExtra.Rows)
            {
                if (r.IsNewRow) continue;
                string al = Convert.ToString(r.Cells[0].Value, CultureInfo.CurrentCulture)?.Trim() ?? string.Empty;
                string name = Convert.ToString(r.Cells[1].Value, CultureInfo.CurrentCulture)?.Trim() ?? string.Empty;
                string sta = Convert.ToString(r.Cells[2].Value, CultureInfo.CurrentCulture)?.Trim() ?? string.Empty;
                if (name.Length == 0 && sta.Length == 0) continue;
                if (!StationParser.TryParse(sta, out double v)) { error = "Lý trình cọc bổ sung \"" + name + "\" không đọc được: " + sta; return null; }
                bool any = al.Length == 0 || al == AnyAlignment;
                if (any && targets.Count > 1) { error = "Cọc bổ sung \"" + name + "\": rải nhiều tuyến thì phải chọn tuyến của cọc."; return null; }
                extras.Add(new ExtraStake { Name = name, Station = v, AlignmentName = any ? null : al });
            }

            return new StakeoutInput
            {
                Alignments = targets.Select(t => new StakeoutTarget
                {
                    AlignmentName = t.AlignmentName, ProfileName = string.IsNullOrEmpty(t.ProfileName) ? null : t.ProfileName,
                    SampleLineGroupName = t.SampleLineGroupName!.Trim(),
                }).ToList(),
                SurfaceName = _cboSurface.SelectedItem is string sf && sf != None ? sf : null,
                IncludeKm = _chkKm.Checked,
                IncludeH = _chkH.Checked,
                IncludeCurvePoints = _chkCurve.Checked,
                IncludeStartEnd = _chkStartEnd.Checked,
                DetailInterval = (double)_numDetail.Value,
                CurveInterval = _chkCurveStep.Checked ? (double)_numCurve.Value : (double?)null,
                DetailPrefix = _txtPrefix.Text.Trim(),
                ExtraStakes = extras,
                CreateSampleLines = true,
                ReplaceOld = _chkReplace.Checked,
                SampleLineStyleName = _cboSlStyle.SelectedItem is string st && st != DefaultStyle ? st : null,
                LabelStyleName = _cboLabelStyle.SelectedItem is string ls && ls != KeepLabel && ls != RemoveLabel ? ls : null,
                RemoveLabels = Equals(_cboLabelStyle.SelectedItem, RemoveLabel),
                SwathLeft = (double)_numLeft.Value,
                SwathRight = (double)_numRight.Value,
                SampleSurface = _chkSampleSurface.Checked,
            };
        }

        private static object? PickItem(System.Collections.IList items, string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            foreach (var it in items)
                if (string.Equals(it as string, value, StringComparison.OrdinalIgnoreCase)) return it;
            return null;
        }

        private sealed class NullHost : IStakeoutHost
        {
            public StakeoutFormChoices LoadChoices() => new StakeoutFormChoices { Alignments = { "Tuyến 1" } };

            public void PickAlignments(Action<IReadOnlyList<string>> done) => done(new List<string>());

            public void Run(StakeoutInput input, Action<string?> done) => done(null);
        }
    }
}
