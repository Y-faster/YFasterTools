using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core.Export;
using YFaster.Core.SanNen;

namespace YFaster.UI.Controls
{
    /// <summary>Phần việc CAD mà bảng điều khiển San nền gọi tới (cài đặt ở YFaster.Civil3D).</summary>
    public interface ISanNenPanelHost
    {
        /// <summary>Thiết lập san nền của bản vẽ hiện hành; null = không có bản vẽ.</summary>
        SanNenSite? LoadSite();

        /// <summary>Gửi lệnh tới dòng lệnh (lệnh có chọn đối tượng chạy theo cách thông thường).</summary>
        void SendCommand(string commandLine);

        /// <summary>Phóng tới ranh lô.</summary>
        void ZoomLot(string lotName);

        /// <summary>Xóa lô (đã hỏi xác nhận). Trả false nếu lỗi.</summary>
        bool DeleteLot(string lotName);

        /// <summary>Tính khối lượng; null nếu lỗi (host đã báo lỗi).</summary>
        MultiLotResult? Compute(MultiLotInput input);

        /// <summary>Hỏi điểm chèn rồi chèn bảng vào bản vẽ.</summary>
        void InsertTable(TableData table, double textHeight);
    }

    /// <summary>
    /// Bảng điều khiển San nền (YT_SN_QUANLY): 4 tab Lô đất, Lưới, Tính toán, Bảng &amp; xuất.
    /// Dựng bằng mã (không Designer) để host trong PaletteSet của AutoCAD.
    /// </summary>
    public sealed class SanNenPanel : UserControl
    {
        private readonly ISanNenPanelHost _host;
        private readonly CultureInfo _cu = CultureInfo.CurrentCulture;
        private SanNenSite? _site;
        private MultiLotResult? _last;

        private readonly ListView _lots = new ListView { View = View.Details, FullRowSelect = true, HideSelection = false, Dock = DockStyle.Fill, MultiSelect = false };
        private readonly Label _gridInfo = new Label { Dock = DockStyle.Fill, AutoSize = false };
        private readonly CheckedListBox _calcLots = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
        private readonly ComboBox _method = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
        private readonly NumericUpDown _decimals = new NumericUpDown { Minimum = 0, Maximum = 6, Value = 2, Width = 60 };
        private readonly CheckBox _deleteOld = new CheckBox { Text = "Xóa kết quả cũ trước khi tính", Checked = true, AutoSize = true };
        private readonly CheckBox _drawGrid = new CheckBox { Text = "Vẽ lưới", Checked = true, AutoSize = true };
        private readonly CheckBox _drawCells = new CheckBox { Text = "Block ô", Checked = true, AutoSize = true };
        private readonly CheckBox _drawNodes = new CheckBox { Text = "Block nút", Checked = true, AutoSize = true };
        private readonly DataGridView _table = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        };
        private readonly Label _status = new Label { Dock = DockStyle.Bottom, Height = 36, AutoEllipsis = true };

        public SanNenPanel(ISanNenPanelHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            Dock = DockStyle.Fill;
            Font = new Font("Segoe UI", 9f);
            var tabs = new TabControl { Dock = DockStyle.Fill };
            tabs.TabPages.Add(LotsTab());
            tabs.TabPages.Add(GridTab());
            tabs.TabPages.Add(CalcTab());
            tabs.TabPages.Add(TableTab());
            Controls.Add(tabs);
            Controls.Add(_status);
            _method.Items.AddRange(new object[] { "Tam giác", "Đa giác", "Ô vuông" });
            _method.SelectedIndex = 0;
        }

        // ---------------- Tab ----------------

        private TabPage LotsTab()
        {
            var page = new TabPage("Lô đất");
            _lots.Columns.Add("Lô", 70);
            _lots.Columns.Add("Mặt TK", 90);
            _lots.Columns.Add("V đắp (m³)", 80, HorizontalAlignment.Right);
            _lots.Columns.Add("V đào (m³)", 80, HorizontalAlignment.Right);
            _lots.Columns.Add("Trạng thái", 90);
            _lots.DoubleClick += (s, e) => { var n = SelectedLot(); if (n != null) _host.ZoomLot(n); };
            var bar = Buttons(
                ("Thêm", () => _host.SendCommand("YT_SN_LO\nThem\n")),
                ("Sửa", () => { var n = SelectedLot(); if (n != null) _host.SendCommand("YT_SN_LO\nSua\n" + n + "\n"); }),
                ("Xóa", DeleteSelected),
                ("Phóng tới", () => { var n = SelectedLot(); if (n != null) _host.ZoomLot(n); }),
                ("Làm mới", RefreshSite));
            page.Controls.Add(_lots);
            page.Controls.Add(bar);
            return page;
        }

        private TabPage GridTab()
        {
            var page = new TabPage("Lưới");
            _gridInfo.Padding = new Padding(6);
            var bar = Buttons(("Thiết lập lưới…", () => _host.SendCommand("YT_SN_LUOI\n")), ("Làm mới", RefreshSite));
            page.Controls.Add(_gridInfo);
            page.Controls.Add(bar);
            return page;
        }

        private TabPage CalcTab()
        {
            var page = new TabPage("Tính toán");
            var opts = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(4) };
            var r1 = new FlowLayoutPanel { AutoSize = true };
            r1.Controls.Add(new Label { Text = "Cách tính", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            r1.Controls.Add(_method);
            r1.Controls.Add(new Label { Text = "Số lẻ", AutoSize = true, Padding = new Padding(8, 6, 0, 0) });
            r1.Controls.Add(_decimals);
            var r2 = new FlowLayoutPanel { AutoSize = true };
            r2.Controls.Add(_drawGrid);
            r2.Controls.Add(_drawCells);
            r2.Controls.Add(_drawNodes);
            opts.Controls.Add(r1);
            opts.Controls.Add(r2);
            opts.Controls.Add(_deleteOld);
            var bar = Buttons(("Tính", Compute), ("Tính lại", () => _host.SendCommand("YT_SN_TINHLAI\n")), ("Chọn hết", () => CheckAll(true)), ("Bỏ chọn", () => CheckAll(false)));
            page.Controls.Add(_calcLots);
            page.Controls.Add(opts);
            page.Controls.Add(bar);
            return page;
        }

        private TabPage TableTab()
        {
            var page = new TabPage("Bảng & xuất");
            var bar = Buttons(("Xuất Excel…", ExportExcel), ("Chèn bảng tổng hợp", () => InsertTable(false)), ("Chèn bảng theo cột", () => InsertTable(true)));
            page.Controls.Add(_table);
            page.Controls.Add(bar);
            return page;
        }

        private static FlowLayoutPanel Buttons(params (string Text, Action Click)[] items)
        {
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };
            foreach (var (text, click) in items)
            {
                var b = new Button { Text = text, AutoSize = true, MinimumSize = new Size(64, 26) };
                b.Click += (s, e) => click();
                bar.Controls.Add(b);
            }
            return bar;
        }

        // ---------------- Dữ liệu ----------------

        /// <summary>Đọc lại thiết lập từ bản vẽ hiện hành (gọi khi mở bảng, đổi bản vẽ, sau khi lệnh chạy xong).</summary>
        public void RefreshSite()
        {
            try
            {
                _site = _host.LoadSite();
            }
            catch (Exception ex)
            {
                _site = null;
                SetStatus("Không đọc được dữ liệu san nền: " + ex.Message);
            }
            var checkedNames = new HashSet<string>(_calcLots.CheckedItems.Cast<object>().Select(o => o.ToString() ?? string.Empty), StringComparer.OrdinalIgnoreCase);
            bool first = _calcLots.Items.Count == 0;
            _lots.Items.Clear();
            _calcLots.Items.Clear();
            if (_site == null)
            {
                _gridInfo.Text = "Không có bản vẽ.";
                FillTable(null);
                return;
            }
            foreach (var l in _site.Lots)
            {
                string design = l.DesignElevation.HasValue ? "Cốt " + l.DesignElevation.Value.ToString("0.00", _cu)
                    : string.IsNullOrWhiteSpace(l.DesignSurfaceName) ? "Chung" : l.DesignSurfaceName!;
                var it = new ListViewItem(new[]
                {
                    l.Name, design,
                    l.LastResult == null ? string.Empty : l.LastResult.Fill.ToString("N2", _cu),
                    l.LastResult == null ? string.Empty : l.LastResult.Cut.ToString("N2", _cu),
                    l.LastResult == null ? "Chưa tính" : "Đã tính",
                });
                _lots.Items.Add(it);
                _calcLots.Items.Add(l.Name, first || checkedNames.Contains(l.Name));
            }
            _method.SelectedIndex = _site.Method == GridVolumeMethod.DaGiac ? 1 : _site.Method == GridVolumeMethod.OVuong ? 2 : 0;
            _decimals.Value = Math.Max(0, Math.Min(6, _site.Decimals));
            _gridInfo.Text =
                "Mặt tự nhiên: " + Or(_site.ExistingSurfaceName) + Environment.NewLine +
                "Mặt thiết kế chung: " + Or(_site.DesignSurfaceName) + Environment.NewLine +
                "Cạnh ô: " + _site.CellSize.ToString("0.##", _cu) + " m" + Environment.NewLine +
                "Góc xoay: " + _site.GridAngleDeg.ToString("0.###", _cu) + "°" + Environment.NewLine +
                "Gốc lưới: " + _site.BaseX.ToString("0.###", _cu) + ", " + _site.BaseY.ToString("0.###", _cu) + Environment.NewLine +
                "Tự ghép ô lẻ < " + (_site.MergeBelowPercent ?? 0).ToString("0.##", _cu) + " % ô đầy" + Environment.NewLine +
                "Số lô: " + _site.Lots.Count;
            if (_last == null) FillTable(null);
            SetStatus(_site.Lots.Count == 0 ? "Chưa có lô. Bấm Thêm ở tab Lô đất." : _site.Lots.Count + " lô.");
        }

        private static string Or(string? s) => string.IsNullOrWhiteSpace(s) ? "(chưa chọn)" : s!;

        private string? SelectedLot()
        {
            if (_lots.SelectedItems.Count == 0) { SetStatus("Chọn một lô trong danh sách."); return null; }
            return _lots.SelectedItems[0].Text;
        }

        private void DeleteSelected()
        {
            var n = SelectedLot();
            if (n == null) return;
            if (MessageBox.Show(this, "Xóa lô " + n + " và mọi đối tượng tool đã vẽ cho lô?", "San nền", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            if (_host.DeleteLot(n)) RefreshSite();
        }

        private void CheckAll(bool on)
        {
            for (int i = 0; i < _calcLots.Items.Count; i++) _calcLots.SetItemChecked(i, on);
        }

        private void Compute()
        {
            var names = _calcLots.CheckedItems.Cast<object>().Select(o => o.ToString() ?? string.Empty).Where(s => s.Length > 0).ToList();
            if (names.Count == 0) { SetStatus("Chưa chọn lô nào để tính."); return; }
            var input = new MultiLotInput
            {
                LotNames = names,
                Method = _method.SelectedIndex == 1 ? GridVolumeMethod.DaGiac : _method.SelectedIndex == 2 ? GridVolumeMethod.OVuong : GridVolumeMethod.TamGiac,
                Decimals = (int)_decimals.Value,
                DeleteOld = _deleteOld.Checked,
                DrawGrid = _drawGrid.Checked,
                DrawCellBlocks = _drawCells.Checked,
                DrawNodeBlocks = _drawNodes.Checked,
            };
            Cursor = Cursors.WaitCursor;
            try
            {
                var r = _host.Compute(input);
                if (r == null) return;
                _last = r;
                FillTable(r);
                SetStatus("Đắp " + r.TotalFill.ToString("N2", _cu) + " m³, đào " + r.TotalCut.ToString("N2", _cu) + " m³, đắp − đào " + r.Balance.ToString("N2", _cu) + " m³.");
            }
            finally
            {
                Cursor = Cursors.Default;
            }
            RefreshSite();
        }

        private void FillTable(MultiLotResult? r)
        {
            _table.Columns.Clear();
            _table.Rows.Clear();
            TableData t;
            if (r != null) t = MultiLotCalculator.LotSummaryTable(r);
            else if (_site != null && _site.Lots.Any(l => l.LastResult != null)) t = SummaryFromSite(_site);
            else return;
            foreach (var h in t.Headers) _table.Columns.Add(h, h);
            foreach (var row in t.Rows) _table.Rows.Add(row.Cast<object>().ToArray());
        }

        /// <summary>Bảng tổng hợp lấy từ kết quả đã lưu (khi chưa tính trong phiên này).</summary>
        private static TableData SummaryFromSite(SanNenSite site)
        {
            var fake = new MultiLotResult { Decimals = site.Decimals };
            foreach (var l in site.Lots.Where(l => l.LastResult != null))
            {
                fake.Lots.Add(new GridVolumeResult
                {
                    AreaName = l.Name, TotalFillArea = l.LastResult!.FillArea, TotalFill = l.LastResult.Fill,
                    TotalCutArea = l.LastResult.CutArea, TotalCut = l.LastResult.Cut,
                });
            }
            return MultiLotCalculator.LotSummaryTable(fake);
        }

        private void ExportExcel()
        {
            if (_last == null) { SetStatus("Bấm Tính ở tab Tính toán trước (Excel cần bảng chi tiết từng ô)."); return; }
            using (var dlg = new SaveFileDialog { Title = "Xuất Excel khối lượng san nền", Filter = "Excel (*.xlsx)|*.xlsx", FileName = "KhoiLuongSanNen.xlsx", OverwritePrompt = true })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    MultiLotCalculator.ToWorkbook(_last).Save(dlg.FileName);
                    SetStatus("Đã lưu: " + dlg.FileName);
                }
                catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
                {
                    MessageBox.Show(this, "Không lưu được tệp (tệp đang mở trong Excel?): " + ex.Message, "San nền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void InsertTable(bool byColumn)
        {
            double th = 0.125 * (_site?.CellSize ?? 20);
            if (byColumn)
            {
                if (_last == null) { SetStatus("Bảng theo cột lưới cần tính trong phiên này: bấm Tính trước."); return; }
                _host.InsertTable(MultiLotCalculator.ColumnTable(_last), th);
                return;
            }
            if (_last != null) { _host.InsertTable(MultiLotCalculator.LotSummaryTable(_last), th); return; }
            if (_site != null && _site.Lots.Any(l => l.LastResult != null)) { _host.InsertTable(SummaryFromSite(_site), th); return; }
            SetStatus("Chưa có kết quả. Bấm Tính trước.");
        }

        private void SetStatus(string s) => _status.Text = s;
    }
}
