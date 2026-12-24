using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core.Cad;

namespace YFaster.UI.Cad
{
    /// <summary>
    /// YT_IN_PDF: chọn nguồn tờ (layout / khung tên trong Model), xem danh sách tờ và khổ giấy dự kiến, sắp thứ tự,
    /// chọn đầu ra. Bấm In PDF → <see cref="Result"/> có tham số, DialogResult.OK; việc in do phía AutoCAD làm sau khi form đóng.
    /// </summary>
    public partial class PlotPdfForm : YFaster.UI.Forms.YTFormBase
    {
        private static readonly string[] Papers = { "A0", "A1", "A2", "A3", "A4" };
        private readonly string _drawingName = string.Empty;
        private readonly string _drawingFolder = string.Empty;
        private List<PlotSheetInfo> _sheets = new List<PlotSheetInfo>();
        private bool _loading;
        private string _loadedKey = string.Empty;

        /// <summary>Chỉ dùng cho Visual Studio Designer.</summary>
        public PlotPdfForm()
        {
            InitializeComponent();
        }

        /// <param name="settings">Cài đặt hiện tại (form sửa trên bản sao, xem <see cref="Settings"/>).</param>
        /// <param name="devices">Danh sách máy in AutoCAD thấy.</param>
        /// <param name="styleSheets">Danh sách bảng nét in.</param>
        /// <param name="drawingName">Tên bản vẽ (không phần mở rộng).</param>
        /// <param name="drawingFolder">Thư mục bản vẽ (mặc định khi thư mục xuất để trống).</param>
        public PlotPdfForm(CadSettings settings, IEnumerable<string> devices, IEnumerable<string> styleSheets,
                           string drawingName, string drawingFolder) : this()
        {
            Settings = (settings ?? new CadSettings()).Clone();
            _drawingName = drawingName ?? string.Empty;
            _drawingFolder = drawingFolder ?? string.Empty;
            lblStatus.Text = string.Empty;

            _loading = true;
            FillCombo(cboDevice, devices, Settings.PdfDevice);
            FillCombo(cboStyle, styleSheets, Settings.PlotStyle);
            FillCombo(cboPaper, Papers, Settings.DefaultPaper);
            txtFolder.Text = Settings.OutputFolder;
            txtPattern.Text = Settings.FileNamePattern;
            chkCombine.Checked = Settings.CombineToOneFile;
            chkOpenFolder.Checked = Settings.OpenFolderAfterPlot;
            txtFrameFilter.Text = Settings.EffectivePlotFrameNames;
            cboOrder.Items.AddRange(new object[] { "Theo hàng (trên → dưới, trái → phải)", "Theo cột (trái → phải, trên → dưới)" });
            cboOrder.SelectedIndex = Settings.ModelSheetOrder == SheetOrder.Columns ? 1 : 0;
            rbLayouts.Checked = true;
            _loading = false;
            UpdateSourceUi();
            UpdatePreview();
        }

        /// <summary>Bản sao cài đặt đã cập nhật theo lựa chọn trên form (phía AutoCAD lưu lại khi in).</summary>
        public CadSettings Settings { get; private set; } = new CadSettings();

        /// <summary>Tham số in khi người dùng bấm In PDF; null nếu đóng form.</summary>
        public PlotPdfInput? Result { get; private set; }

        /// <summary>Lấy danh sách tờ: (nguồn, mẫu tên block khung, thứ tự, máy in, khổ mặc định) → tờ. Phía AutoCAD gán.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Func<PlotSource, string, SheetOrder, string, string, List<PlotSheetInfo>>? LoadSheets { get; set; }

        /// <summary>Cho người dùng chọn một khung tên mẫu trên bản vẽ, trả tên block (null nếu hủy). Phía AutoCAD gán.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Func<IWin32Window, string?>? PickFrameBlockName { get; set; }

        /// <summary>
        /// Lấy đủ danh sách máy in khi người dùng mở ô "Máy in PDF" (lần đầu). Hỏi danh sách máy in có thể chậm khi
        /// Windows có máy in mạng không kết nối, nên không hỏi lúc mở form. Phía AutoCAD gán.
        /// </summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Func<IEnumerable<string>>? DeviceListProvider { get; set; }

        private bool _devicesLoaded;

        private void cboDevice_DropDown(object? sender, EventArgs e)
        {
            if (_devicesLoaded || DeviceListProvider == null) return;
            _devicesLoaded = true;
            var old = Cursor.Current;
            Cursor.Current = Cursors.WaitCursor;
            try
            {
                string cur = cboDevice.Text;
                bool wasLoading = _loading;
                _loading = true;
                FillCombo(cboDevice, DeviceListProvider(), cur);
                _loading = wasLoading;
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Không lấy được danh sách máy in: " + ex.Message;
            }
            finally { Cursor.Current = old; }
        }

        private PlotSource Source => rbModel.Checked ? PlotSource.ModelFrames : PlotSource.Layouts;
        private SheetOrder Order => cboOrder.SelectedIndex == 1 ? SheetOrder.Columns : SheetOrder.Rows;

        private static void FillCombo(ComboBox cbo, IEnumerable<string>? items, string current)
        {
            cbo.Items.Clear();
            foreach (var s in items ?? Enumerable.Empty<string>()) cbo.Items.Add(s);
            if (!string.IsNullOrEmpty(current) && !cbo.Items.Cast<object>().Any(i => string.Equals(i.ToString(), current, StringComparison.OrdinalIgnoreCase)))
                cbo.Items.Insert(0, current);
            cbo.Text = current;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ReloadSheets();
        }

        /// <summary>Nạp danh sách tờ (dùng cho kiểm thử giao diện không có AutoCAD).</summary>
        public void SetSheets(IEnumerable<PlotSheetInfo> sheets)
        {
            _sheets = (sheets ?? Enumerable.Empty<PlotSheetInfo>()).ToList();
            FillList();
        }

        private void ReloadSheets()
        {
            if (LoadSheets == null) { FillList(); return; }
            try
            {
                Cursor = Cursors.WaitCursor;
                _loadedKey = LoadKey();
                _sheets = LoadSheets(Source, txtFrameFilter.Text.Trim(), Order, cboDevice.Text.Trim(), cboPaper.Text.Trim());
                FillList();
                lblStatus.Text = _sheets.Count == 0
                    ? (Source == PlotSource.Layouts ? "Bản vẽ không có layout giấy." : "Không tìm thấy khung tên. Nhập tên block hoặc bấm Chọn khung mẫu.")
                    : string.Empty;
            }
            catch (Exception ex)
            {
                _sheets = new List<PlotSheetInfo>();
                FillList();
                lblStatus.Text = ex.Message;
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        /// <summary>Các tham số quyết định danh sách tờ; khác lần nạp trước → phải nạp lại trước khi in.</summary>
        private string LoadKey() => string.Join("|", Source, txtFrameFilter.Text.Trim(), Order, cboDevice.Text.Trim(), cboPaper.Text.Trim());

        private void FillList()
        {
            lvSheets.BeginUpdate();
            try
            {
                lvSheets.Items.Clear();
                for (int i = 0; i < _sheets.Count; i++)
                {
                    var s = _sheets[i];
                    var it = new ListViewItem((i + 1).ToString(CultureInfo.CurrentCulture)) { Checked = true, Tag = s };
                    it.SubItems.Add(s.Name);
                    it.SubItems.Add(PaperMatcher.Describe(s.Media) + (s.Rotate ? ", xoay 90°" : string.Empty));
                    it.SubItems.Add(s.Note);
                    if (!s.MediaMatched) it.ForeColor = System.Drawing.Color.DarkOrange;
                    lvSheets.Items.Add(it);
                }
            }
            finally
            {
                lvSheets.EndUpdate();
            }
            UpdateCount();
        }

        private void Renumber()
        {
            for (int i = 0; i < lvSheets.Items.Count; i++) lvSheets.Items[i].Text = (i + 1).ToString(CultureInfo.CurrentCulture);
        }

        private void UpdateCount()
        {
            int n = lvSheets.CheckedItems.Count;
            lblCount.Text = n + " / " + lvSheets.Items.Count + " tờ được chọn.";
            btnPlot.Enabled = n > 0;
            UpdatePreview();
        }

        private void UpdateSourceUi()
        {
            bool model = Source == PlotSource.ModelFrames;
            lblFrame.Enabled = txtFrameFilter.Enabled = btnPick.Enabled = lblOrder.Enabled = cboOrder.Enabled = model;
        }

        private void UpdatePreview()
        {
            var first = lvSheets.CheckedItems.Count > 0 ? (PlotSheetInfo)lvSheets.CheckedItems[0].Tag! : null;
            string name = chkCombine.Checked
                ? FileNamePattern.Sanitize(_drawingName)
                : FileNamePattern.Format(txtPattern.Text, _drawingName, first?.LayoutName ?? "Layout1", 1,
                                         Math.Max(1, lvSheets.CheckedItems.Count), first?.Attributes);
            string folder = string.IsNullOrWhiteSpace(txtFolder.Text) ? _drawingFolder : txtFolder.Text.Trim();
            lblPreview.Text = "Tệp: " + Path.Combine(folder, name + ".pdf") + (chkCombine.Checked ? "" : " ...");
            txtPattern.Enabled = !chkCombine.Checked;
        }

        private void Source_CheckedChanged(object? sender, EventArgs e)
        {
            if (_loading || !((RadioButton)sender!).Checked) return;
            UpdateSourceUi();
            ReloadSheets();
        }

        private void btnReload_Click(object? sender, EventArgs e) => ReloadSheets();

        private void btnPick_Click(object? sender, EventArgs e)
        {
            if (PickFrameBlockName == null) return;
            string? name = PickFrameBlockName(this);
            if (string.IsNullOrEmpty(name)) return;
            txtFrameFilter.Text = name;
            ReloadSheets();
        }

        private void cboOrder_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (!_loading && Source == PlotSource.ModelFrames) ReloadSheets();
        }

        private void btnUp_Click(object? sender, EventArgs e) => MoveSelected(-1);

        private void btnDown_Click(object? sender, EventArgs e) => MoveSelected(+1);

        private void MoveSelected(int delta)
        {
            if (lvSheets.SelectedIndices.Count != 1) return;
            int i = lvSheets.SelectedIndices[0], j = i + delta;
            if (j < 0 || j >= lvSheets.Items.Count) return;
            var it = lvSheets.Items[i];
            lvSheets.Items.RemoveAt(i);
            lvSheets.Items.Insert(j, it);
            it.Selected = true;
            it.Focused = true;
            Renumber();
            UpdatePreview();
        }

        private void btnAll_Click(object? sender, EventArgs e)
        {
            foreach (ListViewItem it in lvSheets.Items) it.Checked = true;
        }

        private void btnNone_Click(object? sender, EventArgs e)
        {
            foreach (ListViewItem it in lvSheets.Items) it.Checked = false;
        }

        private void lvSheets_ItemChecked(object? sender, ItemCheckedEventArgs e) => UpdateCount();

        private void Output_Changed(object? sender, EventArgs e)
        {
            if (!_loading) UpdatePreview();
        }

        private void cboDevice_SelectionChangeCommitted(object? sender, EventArgs e)
        {
            // Khổ giấy phụ thuộc máy in: lập lại danh sách sau khi chọn xong
            BeginInvoke(new Action(ReloadSheets));
        }

        private void btnBrowse_Click(object? sender, EventArgs e)
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Thư mục ghi tệp PDF";
                dlg.SelectedPath = string.IsNullOrWhiteSpace(txtFolder.Text) ? _drawingFolder : txtFolder.Text;
                if (dlg.ShowDialog(this) == DialogResult.OK) txtFolder.Text = dlg.SelectedPath;
            }
        }

        private void btnPlot_Click(object? sender, EventArgs e)
        {
            if (LoadSheets != null && LoadKey() != _loadedKey)
            {
                ReloadSheets();
                lblStatus.Text = "Đã nạp lại danh sách theo thay đổi (máy in, khổ, tên khung). Kiểm tra rồi bấm In PDF lần nữa.";
                return;
            }
            var chosen = lvSheets.Items.Cast<ListViewItem>().Where(i => i.Checked).Select(i => (PlotSheetInfo)i.Tag!).ToList();
            if (chosen.Count == 0) return;

            Settings.PdfDevice = cboDevice.Text.Trim();
            Settings.PlotStyle = cboStyle.Text.Trim();
            Settings.DefaultPaper = cboPaper.Text.Trim();
            Settings.OutputFolder = txtFolder.Text.Trim();
            Settings.FileNamePattern = txtPattern.Text.Trim();
            Settings.CombineToOneFile = chkCombine.Checked;
            Settings.OpenFolderAfterPlot = chkOpenFolder.Checked;
            Settings.ModelSheetOrder = Order;
            if (Source == PlotSource.ModelFrames && !string.IsNullOrWhiteSpace(txtFrameFilter.Text))
                Settings.PlotFrameNames = txtFrameFilter.Text.Trim();
            Settings.Normalize();

            Result = new PlotPdfInput
            {
                Source = Source,
                Layouts = Source == PlotSource.Layouts ? chosen.Select(s => s.Key).ToList() : new List<string>(),
                FrameHandles = Source == PlotSource.ModelFrames ? chosen.Select(s => s.Key).ToList() : new List<string>(),
                FrameBlockFilter = txtFrameFilter.Text.Trim(),
                Order = Order,
                Device = Settings.PdfDevice,
                StyleSheet = Settings.PlotStyle,
                DefaultMedia = Settings.DefaultPaper,
                OutputFolder = Settings.OutputFolder,
                FileNamePattern = Settings.FileNamePattern,
                CombineToOneFile = Settings.CombineToOneFile,
            };
            DialogResult = DialogResult.OK;
            Close();
        }

        private void btnClose_Click(object? sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }
}
