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
        private const string CivilCurbOnly = "(chỉ Curb Return Civil 3D)";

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
        private readonly CheckBox _chkCross = Check("Giao tim tuyến");
        private readonly CheckBox _chkCurb = Check("Đầu/cuối bó vỉa, layer");
        private readonly ComboBox _cboCurbLayer = Combo(190);
        private readonly NumericUpDown _numJunctionOffset = Num(1, 200, 1);
        private StakeoutInput _junctionMemory = new StakeoutInput();
        private readonly CheckBox _chkReplace = Check("Xóa cọc YFaster cũ trong nhóm trước khi tạo (giữ Sample Line vẽ tay)");
        private readonly ComboBox _cboSlStyle = Combo(420);
        private readonly ComboBox _cboLabelStyle = Combo(420);
        private readonly NumericUpDown _numLeft = Num(0, 10000, 2);
        private readonly NumericUpDown _numRight = Num(0, 10000, 2);
        private readonly CheckBox _chkSampleSurface = Check("Lấy mẫu mặt tự nhiên trong nhóm");
        private readonly CheckBox _chkSlNameAl = Check("Tên Sample Line = \"<tuyến> - <cọc>\" (bỏ chọn: chỉ tên cọc)");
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
            const int W = 656;

            // ---- Tuyến
            var btnPick = Btn("Chọn trên màn hình...", 150);
            var btnAll = Btn("Chọn tất cả", 96);
            var btnNone = Btn("Bỏ chọn", 80);
            var btnReload = Btn("Làm mới", 80);
            btnReload.Click += (s, e) => Reload();
            _grid.Size = new Size(W - 16, 136);
            _grid.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            _grid.Margin = new Padding(3, 3, 3, 6);
            var gTuyen = Group("Tuyến cần rải cọc",
                Inline(btnPick, btnAll, btnNone, btnReload),
                _grid,
                Inline(Lbl("Mặt tự nhiên"), _cboSurface, _chkOnlyNew),
                _lblCount);
            btnPick.Click += (s, e) => Pick();
            btnAll.Click += (s, e) => _grid.CheckAll(true);
            btnNone.Click += (s, e) => _grid.CheckAll(false);
            _chkOnlyNew.CheckedChanged += (s, e) => _grid.OnlyNotStaked = _chkOnlyNew.Checked;
            _grid.CheckedChanged += (s, e) => UpdateCount();

            // ---- Loại cọc
            var gCoc = Group("Loại cọc (áp cho mọi tuyến đã chọn)",
                Table(2, _chkKm, _chkH, _chkStartEnd, _chkCurve),
                Inline(Lbl("Cọc chi tiết cách"), _numDetail, Lbl("m (0 = không rải)."), Lbl("Tên cọc: tiền tố"), _txtPrefix, Lbl("+ số")),
                Inline(_chkCurveStep, _numCurve, Lbl("m (0 = không rải trong cong)")));

            // ---- Cọc bổ sung + cọc nút giao tự phát sinh
            var btnFind = Btn("Tìm cọc nút giao", 130, "primary");
            var btnPickSta = Btn("Lấy điểm trên màn hình...", 170);
            var btnDel = Btn("Xóa dòng chọn", 110);
            var btnClear = Btn("Xóa hết", 70);
            _gridExtra.Size = new Size(W - 16, 114);
            _gridExtra.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            _gridExtra.AllowUserToResizeRows = false;
            _gridExtra.RowHeadersVisible = true;
            _gridExtra.RowHeadersWidth = 24;
            _gridExtra.RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
            _gridExtra.AllowUserToDeleteRows = true;
            _gridExtra.SelectionMode = DataGridViewSelectionMode.RowHeaderSelect;
            _gridExtra.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _gridExtra.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
            _gridExtra.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            _colExtraAlignment = NewExtraAlignmentColumn();
            _gridExtra.Columns.Add(_colExtraAlignment);
            _gridExtra.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tên cọc", FillWeight = 22 });
            _gridExtra.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Lý trình (1250.5 / Km1+250.50)", FillWeight = 34 });
            _gridExtra.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Ghi chú", FillWeight = 34 });
            _gridExtra.DataError += (s, e) => e.ThrowException = false;
            // Bấm một lần vào ô tuyến là mở danh sách (không cần bấm đúp)
            _gridExtra.CellClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == 0 && _gridExtra.Columns[0] is DataGridViewComboBoxColumn) _gridExtra.BeginEdit(true);
            };
            // Nhấp đúp đầu dòng (ô xám bên trái): phóng tới cọc trên bản vẽ
            _gridExtra.RowHeaderMouseDoubleClick += (s, e) => ZoomExtra(e.RowIndex);
            _grid.AlignmentActivated += n => ZoomRequested?.Invoke(n, double.NaN);
            var gExtra = Group("Cọc bổ sung, cọc nút giao (xem trước, xóa dòng không cần rồi mới rải)",
                Inline(_chkCross, _chkCurb, _cboCurbLayer),
                Inline(Lbl("Chỉ lấy bó vỉa cách tim tuyến ≤"), _numJunctionOffset, Lbl("m")),
                Inline(btnFind, btnPickSta, btnDel, btnClear),
                _gridExtra);
            btnFind.Click += (s, e) => FindJunctions();
            btnPickSta.Click += (s, e) => PickStations();
            btnDel.Click += (s, e) => DeleteExtraRows(false);
            btnClear.Click += (s, e) => DeleteExtraRows(true);
            _chkCurb.CheckedChanged += (s, e) => _cboCurbLayer.Enabled = _chkCurb.Checked;

            // ---- Sample Line
            var gSl = Group("Sample Line: style từ template (áp cả khi rải lại)",
                Table(2,
                    Lbl("Style Sample Line"), _cboSlStyle,
                    Lbl("Nhãn (label style)"), _cboLabelStyle,
                    Lbl("Bề rộng trái"), Inline(_numLeft, Lbl("m"), Lbl("phải"), _numRight, Lbl("m"))),
                _chkReplace,
                _chkSampleSurface,
                _chkSlNameAl);

            // ---- Trạng thái + nút
            var btnClose = Btn("Đóng", 90);
            _btnRun.Click += (s, e) => RunStakeout();
            btnClose.Click += (s, e) => Close();
            AcceptButton = _btnRun;
            BuildLayout("Rải cọc thành Sample Line Civil 3D",
                "Chọn một hoặc nhiều tuyến (đánh dấu trong bảng hoặc chọn trên màn hình). Hộp thoại không khóa bản vẽ: rải xong vẫn mở để rải tiếp. "
                + "Xuất bảng tọa độ: lệnh YT_GT_BANGCOC sau khi chốt cọc.",
                W, new Control[] { gTuyen, gCoc, gExtra, gSl }, _btnRun, btnClose);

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
            _junctionMemory = i;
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
            AddExtraRows(i.ExtraStakes ?? new List<ExtraStake>());
            _chkCross.Checked = i.AutoIntersections || !i.AutoCurbReturns;
            _chkCurb.Checked = i.AutoCurbReturns;
            _cboCurbLayer.Enabled = _chkCurb.Checked;
            _numJunctionOffset.Value = Clamp(_numJunctionOffset, i.JunctionMaxOffset > 0 ? i.JunctionMaxOffset : 30);
            _chkReplace.Checked = i.ReplaceOld;
            SelectItem(_cboSlStyle, i.SampleLineStyleName);
            SelectItem(_cboLabelStyle, i.RemoveLabels ? RemoveLabel : i.LabelStyleName);
            _numLeft.Value = Clamp(_numLeft, i.SwathLeft);
            _numRight.Value = Clamp(_numRight, i.SwathRight);
            _chkSampleSurface.Checked = i.SampleSurface;
            _chkSlNameAl.Checked = i.SampleLineNameWithAlignment;
        }

        /// <summary>Đổ danh sách đọc từ bản vẽ vào bảng tuyến và các ô chọn, giữ lựa chọn hiện có.</summary>
        private void FillChoices(IEnumerable<AlignmentRowState>? keep = null)
        {
            if (!string.IsNullOrEmpty(_choices.DocumentName)) Text = "Rải cọc tuyến – " + _choices.DocumentName;
            _grid.Load(_choices, keep);
            Fill(_cboSurface, None, _choices.Surfaces);
            Fill(_cboSlStyle, DefaultStyle, _choices.SampleLineStyles);
            Fill(_cboLabelStyle, KeepLabel, new[] { RemoveLabel }.Concat(_choices.LabelStyles));
            string? layer = _cboCurbLayer.SelectedItem as string ?? _junctionMemory.CurbLayer;
            Fill(_cboCurbLayer, CivilCurbOnly, _choices.Layers);
            SelectItem(_cboCurbLayer, layer ?? GuessCurbLayer(_choices.Layers));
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
            // Cọc nút giao đã nằm trong bảng (người dùng đã xem, xóa): không cho lệnh tự phát sinh lại
            // Chưa bấm "Tìm cọc nút giao" (bảng chưa có cọc tự phát sinh) thì để lệnh tự tìm theo ô đã đánh dấu
            var run = Clone(input);
            bool previewed = _gridExtra.Rows.Cast<DataGridViewRow>().Any(r => !r.IsNewRow && r.Tag is StakeKind);
            if (previewed)
            {
                run.AutoIntersections = false;
                run.AutoCurbReturns = false;
            }
            var keep = _grid.States();
            SetBusy(true, "Đang rải cọc " + input.Alignments.Count + " tuyến...");
            _host.Run(run, summary =>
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
                string note = Convert.ToString(r.Cells[3].Value, CultureInfo.CurrentCulture)?.Trim() ?? string.Empty;
                if (name.Length == 0 && sta.Length == 0) continue;
                if (!StationParser.TryParse(sta, out double v)) { error = "Lý trình cọc bổ sung \"" + name + "\" không đọc được: " + sta; return null; }
                bool any = al.Length == 0 || al == AnyAlignment;
                if (any && targets.Count > 1) { error = "Cọc bổ sung \"" + name + "\": rải nhiều tuyến thì phải chọn tuyến của cọc."; return null; }
                extras.Add(new ExtraStake
                {
                    Name = name, Station = v, AlignmentName = any ? null : al, Kind = r.Tag is StakeKind k ? k : (StakeKind?)null,
                    Note = note.Length == 0 ? null : note,
                });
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
                SampleLineNameWithAlignment = _chkSlNameAl.Checked,
                AutoIntersections = _chkCross.Checked,
                AutoCurbReturns = _chkCurb.Checked,
                CurbLayer = _cboCurbLayer.SelectedItem is string cl && cl != CivilCurbOnly ? cl : null,
                JunctionMaxOffset = (double)_numJunctionOffset.Value,
                CurbMaxRadius = _junctionMemory.CurbMaxRadius > 0 ? _junctionMemory.CurbMaxRadius : 50,
                IntersectionPrefix = string.IsNullOrWhiteSpace(_junctionMemory.IntersectionPrefix) ? "NG" : _junctionMemory.IntersectionPrefix,
                CurbPrefix = string.IsNullOrWhiteSpace(_junctionMemory.CurbPrefix) ? "BV" : _junctionMemory.CurbPrefix,
            };
        }

        private static StakeoutInput Clone(StakeoutInput i)
            => YFaster.Core.Json.JsonDto.Deserialize<StakeoutInput>(YFaster.Core.Json.JsonDto.Serialize(i));

        /// <summary>Layer bó vỉa đoán theo tên (BO VIA, BOVIA, CURB, VIA HE...), không có thì null.</summary>
        private static string? GuessCurbLayer(IEnumerable<string> layers)
        {
            string Norm(string x) => new string(x.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
            return layers.FirstOrDefault(l => Norm(l).Contains("BOVIA") || Norm(l).Contains("BÓVỈA") || Norm(l).Contains("CURB"));
        }

        private void AddExtraRows(IEnumerable<ExtraStake> stakes)
        {
            foreach (var x in stakes)
            {
                int i = _gridExtra.Rows.Add(PickItem(_colExtraAlignment.Items, x.AlignmentName) ?? AnyAlignment, x.Name,
                                            x.Station.ToString("0.####", CultureInfo.CurrentCulture), x.Note ?? string.Empty);
                if (x.Kind.HasValue && x.Kind.Value != StakeKind.BoSung) _gridExtra.Rows[i].Tag = x.Kind.Value;
            }
        }

        /// <summary>Xóa các dòng đang chọn (chọn dòng ở cột đầu, hoặc dòng của ô đang chọn), hoặc xóa hết.</summary>
        private void DeleteExtraRows(bool all)
        {
            _gridExtra.EndEdit();
            var rows = all
                ? _gridExtra.Rows.Cast<DataGridViewRow>().ToList()
                : _gridExtra.SelectedRows.Cast<DataGridViewRow>()
                    .Concat(_gridExtra.SelectedCells.Cast<DataGridViewCell>().Select(c => c.OwningRow).Where(r => r != null).Select(r => r!)).Distinct().ToList();
            int n = 0;
            foreach (var r in rows)
            {
                if (r == null || r.IsNewRow || r.DataGridView == null) continue;
                _gridExtra.Rows.Remove(r);
                n++;
            }
            SetStatus(n == 0 ? "Chọn dòng cần xóa (bấm ô đầu dòng, giữ Ctrl/Shift để chọn nhiều)." : "Đã xóa " + n + " cọc bổ sung.", n == 0);
        }

        private void FindJunctions()
        {
            if (Busy) return;
            if (!_chkCross.Checked && !_chkCurb.Checked) { SetStatus("Đánh dấu \"Giao tim tuyến\" hoặc \"Đầu/cuối bó vỉa\" trước.", true); return; }
            var input = BuildInput(out string? error);
            if (input == null) { SetStatus(error ?? "Tham số chưa hợp lệ.", true); return; }
            SetBusy(true, "Đang tìm cọc nút giao trên " + input.Alignments.Count + " tuyến...");
            _host.FindJunctions(input, res =>
            {
                if (IsDisposed) return;
                SetBusy(false);
                if (res == null) { SetStatus("Không tìm được cọc nút giao: xem dòng lệnh.", true); return; }
                // Thay kết quả tìm lần trước, giữ cọc nhập tay
                foreach (var r in _gridExtra.Rows.Cast<DataGridViewRow>().Where(r => !r.IsNewRow && r.Tag is StakeKind).ToList()) _gridExtra.Rows.Remove(r);
                AddExtraRows(res.Stakes);
                int ng = res.Stakes.Count(x => x.Kind == StakeKind.NutGiao), bv = res.Stakes.Count(x => x.Kind == StakeKind.BoVia);
                string msg = "Tìm được " + ng + " cọc giao tim, " + bv + " cọc bó vỉa trên " + res.Stakes.Select(x => x.AlignmentName).Distinct().Count()
                             + " tuyến. Xóa dòng không cần rồi bấm Rải cọc.";
                if (res.Notes.Count > 0) msg += " " + string.Join(" ", res.Notes.Take(2));
                SetStatus(msg, ng + bv == 0);
                Activate();
            });
        }

        private void PickStations()
        {
            if (Busy) return;
            var names = _grid.CheckedStates().Select(t => t.AlignmentName).ToList();
            SetBusy(true, "Bấm điểm trên bản vẽ (cọc lấy trên tuyến " + (names.Count == 0 ? "gần nhất" : "đã chọn gần nhất") + "), Enter để xong...");
            _host.PickStations(names, stakes =>
            {
                if (IsDisposed) return;
                SetBusy(false);
                int start = _gridExtra.Rows.Cast<DataGridViewRow>().Count(r => !r.IsNewRow) + 1;
                var list = stakes?.ToList() ?? new List<ExtraStake>();
                for (int k = 0; k < list.Count; k++)
                    if (string.IsNullOrWhiteSpace(list[k].Name)) list[k].Name = "BS" + (start + k).ToString(CultureInfo.InvariantCulture);
                AddExtraRows(list);
                SetStatus(list.Count == 0 ? "Không lấy được điểm nào." : "Đã thêm " + list.Count + " cọc: sửa tên trong bảng nếu cần.", list.Count == 0);
                Activate();
            });
        }

        private static object? PickItem(System.Collections.IList items, string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            foreach (var it in items)
                if (string.Equals(it as string, value, StringComparison.OrdinalIgnoreCase)) return it;
            return null;
        }

        /// <summary>
        /// Người dùng muốn xem trên bản vẽ: (tên tuyến, lý trình). Lý trình NaN = cả tuyến.
        /// Nhấp đúp tên tuyến trong bảng tuyến hoặc đầu dòng bảng cọc bổ sung.
        /// </summary>
        public event Action<string, double>? ZoomRequested;

        private void ZoomExtra(int row)
        {
            if (row < 0 || row >= _gridExtra.Rows.Count || _gridExtra.Rows[row].IsNewRow) return;
            var r = _gridExtra.Rows[row];
            string al = Convert.ToString(r.Cells[0].Value, CultureInfo.CurrentCulture)?.Trim() ?? string.Empty;
            string sta = Convert.ToString(r.Cells[2].Value, CultureInfo.CurrentCulture)?.Trim() ?? string.Empty;
            if (al.Length == 0 || al == AnyAlignment)
            {
                var t = _grid.CheckedStates();
                if (t.Count != 1) { SetStatus("Cọc này chưa chọn tuyến: chọn tuyến của cọc (hoặc chỉ đánh dấu một tuyến) rồi nhấp lại.", true); return; }
                al = t[0].AlignmentName;
            }
            if (!StationParser.TryParse(sta, out double v)) { SetStatus("Lý trình không đọc được: " + sta, true); return; }
            ZoomRequested?.Invoke(al, v);
        }

        private sealed class NullHost : IStakeoutHost
        {
            public StakeoutFormChoices LoadChoices() => new StakeoutFormChoices { Alignments = { "Tuyến 1" } };

            public void PickAlignments(Action<IReadOnlyList<string>> done) => done(new List<string>());

            public void Run(StakeoutInput input, Action<string?> done) => done(null);

            public void FindJunctions(StakeoutInput input, Action<JunctionPreview?> done) => done(null);

            public void PickStations(IReadOnlyList<string> alignments, Action<IReadOnlyList<ExtraStake>> done) => done(new List<ExtraStake>());
        }
    }
}
