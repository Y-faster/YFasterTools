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
        private readonly TextBox _txtExcel = new TextBox { Width = 520 };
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
            const int W = 656;

            var btnPick = Btn("Chọn trên màn hình...", 150);
            var btnStaked = Btn("Chọn tuyến đã rải", 130);
            var btnNone = Btn("Bỏ chọn", 80);
            var btnReload = Btn("Làm mới", 80);
            btnReload.Click += (s, e) => Reload();
            _grid.Size = new Size(W - 16, 196);
            _grid.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            _grid.Margin = new Padding(3, 3, 3, 6);
            var gTuyen = Group("Tuyến cần xuất",
                Inline(btnPick, btnStaked, btnNone, btnReload),
                _grid,
                Inline(Lbl("Mặt tự nhiên"), _cboSurface, _lblCount));
            btnPick.Click += (s, e) => Pick();
            btnStaked.Click += (s, e) => CheckStaked();
            btnNone.Click += (s, e) => _grid.CheckAll(false);
            _grid.AlignmentActivated += n => ZoomRequested?.Invoke(n);
            _grid.CheckedChanged += (s, e) => _lblCount.Text = "Đã chọn " + _grid.CheckedCount + "/" + _choices.Alignments.Count + " tuyến";

            var btnBrowse = Btn("Chọn...", 90);
            btnBrowse.Click += (s, e) => Browse();
            var gOut = Group("Tệp Excel", Inline(_txtExcel, btnBrowse));

            var btnClose = Btn("Đóng", 90);
            _btnExport.Click += (s, e) => Export();
            btnClose.Click += (s, e) => Close();
            AcceptButton = _btnExport;
            BuildLayout("Xuất bảng tọa độ cọc các tuyến",
                "Dùng sau khi đã chốt cọc (tuyến chính, tuyến nút giao). Bảng đọc Sample Line đang có trong nhóm: cọc đã dời, đổi tên, "
                + "thêm tay đều được tính. Một tệp: sheet TỔNG HỢP và mỗi tuyến một sheet.",
                W, new Control[] { gTuyen, gOut }, _btnExport, btnClose);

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

        /// <summary>Nhấp đúp tên tuyến: tên tuyến cần phóng tới trên bản vẽ.</summary>
        public event Action<string>? ZoomRequested;

        private sealed class NullHost : IStakeExportHost
        {
            public StakeoutFormChoices LoadChoices() => new StakeoutFormChoices { Alignments = { "Tuyến 1" } };

            public void PickAlignments(Action<IReadOnlyList<string>> done) => done(new List<string>());

            public void Export(StakeExportInput input, Action<string?> done) => done(null);
        }
    }
}
