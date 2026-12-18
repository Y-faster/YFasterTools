using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core.GiaoThong;

namespace YFaster.UI.Forms
{
    /// <summary>
    /// Hộp thoại không modal của YT_GT_BANGCOC: sau khi chốt cọc mọi tuyến (kể cả tuyến nút giao), xuất một lần bảng tọa độ cọc
    /// của các tuyến đã chọn ra một tệp Excel (sheet TỔNG HỢP + mỗi tuyến một sheet). Cọc đọc từ Sample Line hiện có trong bản vẽ.
    /// </summary>
    public sealed class StakeExportForm : GtFormBase
    {
        private const string None = "(không lấy)";

        private readonly IStakeExportHost _host;
        private StakeoutFormChoices _choices;
        private readonly AlignmentGrid _grid = new AlignmentGrid { OfferNewGroup = false };
        private readonly Label _lblCount = Lbl(string.Empty, "muted");
        private readonly ComboBox _cboSurface = Combo(260);
        private readonly TextBox _txtExcel = new TextBox { Width = 470 };
        private readonly Button _btnExport = Btn("Xuất Excel", 120, "primary");

        /// <summary>Chỉ dùng cho Visual Studio Designer.</summary>
        public StakeExportForm()
            : this(new NullHost(), new StakeExportInput())
        {
        }

        public StakeExportForm(IStakeExportHost host, StakeExportInput initial, StakeoutFormChoices? choices = null)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            initial ??= new StakeExportInput();
            _choices = choices ?? _host.LoadChoices();
            Text = "Xuất bảng tọa độ cọc";
            const int W = 680, M = 12, GW = W - (2 * M);
            int y = M;

            Controls.Add(new Label { Text = "Xuất bảng tọa độ cọc các tuyến", AutoSize = true, Font = new Font(Font.FontFamily, 11F, FontStyle.Bold), Location = new Point(M, y) });
            y += 26;
            Controls.Add(new Label
            {
                Text = "Dùng sau khi đã chốt cọc (tuyến chính, tuyến nút giao). Bảng đọc Sample Line đang có trong nhóm: cọc đã dời, đổi tên, "
                       + "thêm tay đều được tính. Một tệp: sheet TỔNG HỢP và mỗi tuyến một sheet.",
                Location = new Point(M, y), Size = new Size(GW, 34), Tag = "muted",
            });
            y += 40;

            var gTuyen = Group("Tuyến cần xuất", M, y, GW, 296);
            var btnPick = Place(gTuyen, Btn("Chọn trên màn hình...", 150), 12, 22);
            var btnStaked = Place(gTuyen, Btn("Chọn tuyến đã rải", 130), 168, 22);
            var btnNone = Place(gTuyen, Btn("Bỏ chọn", 80), 304, 22);
            var btnReload = Place(gTuyen, Btn("Làm mới", 80), 390, 22);
            btnReload.Click += (s, e) => Reload();
            _grid.Location = new Point(12, 56);
            _grid.Size = new Size(GW - 24, 196);
            gTuyen.Controls.Add(_grid);
            Place(gTuyen, Lbl("Mặt tự nhiên"), 12, 265);
            Place(gTuyen, _cboSurface, 100, 262);
            Place(gTuyen, _lblCount, 380, 265);
            btnPick.Click += (s, e) => Pick();
            btnStaked.Click += (s, e) => CheckStaked();
            btnNone.Click += (s, e) => _grid.CheckAll(false);
            _grid.CheckedChanged += (s, e) => _lblCount.Text = "Đã chọn " + _grid.CheckedCount + "/" + _choices.Alignments.Count + " tuyến";
            y += gTuyen.Height + 8;

            var gOut = Group("Tệp Excel", M, y, GW, 60);
            Place(gOut, _txtExcel, 12, 24);
            var btnBrowse = Place(gOut, Btn("Chọn...", 90), 494, 22);
            btnBrowse.Click += (s, e) => Browse();
            y += gOut.Height + 10;

            var btnClose = Btn("Đóng", 90);
            _btnExport.Location = new Point(W - M - 120 - 8 - 90, y);
            btnClose.Location = new Point(W - M - 90, y);
            StatusLabel.Location = new Point(M, y);
            StatusLabel.Size = new Size(W - (2 * M) - 230, 40);
            _btnExport.Click += (s, e) => Export();
            btnClose.Click += (s, e) => Close();
            Controls.Add(StatusLabel);
            Controls.Add(_btnExport);
            Controls.Add(btnClose);
            AcceptButton = _btnExport;
            ClientSize = new Size(W, y + 40 + M);

            if (!string.IsNullOrEmpty(_choices.DocumentName)) Text += " – " + _choices.DocumentName;
            var keep = initial.Alignments.Select(t => new AlignmentRowState
            {
                AlignmentName = t.AlignmentName, Checked = true, ProfileName = t.ProfileName, SampleLineGroupName = t.SampleLineGroupName,
            }).ToList();
            _grid.Load(_choices, keep);
            if (keep.Count == 0) CheckStaked();
            Fill(_cboSurface, None, _choices.Surfaces);
            SelectItem(_cboSurface, initial.SurfaceName);
            _txtExcel.Text = initial.ExcelPath ?? string.Empty;
        }

        /// <summary>Tham số của lần xuất gần nhất (để lệnh nhớ trong phiên).</summary>
        public StakeExportInput? LastInput { get; private set; }

        public void CheckAlignments(IEnumerable<string> names) => _grid.CheckByName(names);

        /// <summary>Đọc lại tuyến, nhóm, tình trạng cọc từ bản vẽ (sau khi rải thêm cọc), giữ lựa chọn hiện có.</summary>
        public void Reload()
        {
            if (Busy) return;
            try
            {
                var keep = _grid.States();
                _choices = _host.LoadChoices();
                _grid.Load(_choices, keep);
                Fill(_cboSurface, None, _choices.Surfaces);
                SetStatus("Đã đọc lại bản vẽ.", false);
            }
            catch (Exception ex)
            {
                SetStatus("Không đọc lại được bản vẽ: " + ex.Message, true);
            }
        }

        private void CheckStaked()
        {
            _grid.CheckAll(false);
            _grid.CheckByName(_choices.Alignments.Where(a => _choices.StatusOf(a) != StakeoutFormChoices.NotStaked));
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

        private void Browse()
        {
            using (var dlg = new SaveFileDialog { Filter = "Excel (*.xlsx)|*.xlsx", FileName = DefaultFileName(), OverwritePrompt = true })
                if (dlg.ShowDialog(this) == DialogResult.OK) _txtExcel.Text = dlg.FileName;
        }

        private string DefaultFileName()
        {
            string doc = Path.GetFileNameWithoutExtension(_choices.DocumentName ?? string.Empty);
            return "ToaDoCoc" + (doc.Length > 0 ? "_" + doc : string.Empty) + ".xlsx";
        }

        private void Export()
        {
            if (Busy) return;
            var targets = _grid.CheckedStates();
            if (targets.Count == 0) { SetStatus("Chưa chọn tuyến nào.", true); return; }
            var missing = targets.FirstOrDefault(t => string.IsNullOrWhiteSpace(t.SampleLineGroupName));
            if (missing != null) { SetStatus("Tuyến " + missing.AlignmentName + " chưa có nhóm Sample Line (chưa rải cọc).", true); return; }
            if (string.IsNullOrWhiteSpace(_txtExcel.Text)) Browse();
            if (string.IsNullOrWhiteSpace(_txtExcel.Text)) return;
            string path = _txtExcel.Text.Trim();
            if (!path.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) path += ".xlsx";
            try { path = Path.GetFullPath(path); }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException || ex is System.Security.SecurityException)
            {
                SetStatus("Đường dẫn tệp không hợp lệ: " + ex.Message, true);
                return;
            }
            _txtExcel.Text = path;

            var input = new StakeExportInput
            {
                Alignments = targets.Select(t => new StakeExportTarget
                {
                    AlignmentName = t.AlignmentName, SampleLineGroupName = t.SampleLineGroupName, ProfileName = t.ProfileName ?? string.Empty, // rỗng = không lấy
                }).ToList(),
                SurfaceName = _cboSurface.SelectedItem is string sf && sf != None ? sf : null,
                ExcelPath = path,
            };
            LastInput = input;
            SetBusy(true, "Đang đọc cọc " + targets.Count + " tuyến...");
            _host.Export(input, summary =>
            {
                if (IsDisposed) return;
                SetBusy(false);
                SetStatus(summary ?? "Xuất bảng bị lỗi: xem dòng lệnh.", summary == null);
            });
        }

        private sealed class NullHost : IStakeExportHost
        {
            public StakeoutFormChoices LoadChoices() => new StakeoutFormChoices { Alignments = { "Tuyến 1" } };

            public void PickAlignments(Action<IReadOnlyList<string>> done) => done(new List<string>());

            public void Export(StakeExportInput input, Action<string?> done) => done(null);
        }
    }
}
