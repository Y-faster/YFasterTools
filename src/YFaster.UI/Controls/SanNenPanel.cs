using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core.Export;
using YFaster.Core.Geometry;
using YFaster.Core.SanNen;

namespace YFaster.UI.Controls
{
    /// <summary>Phần việc CAD mà bảng điều khiển San nền gọi tới (cài đặt ở YFaster.Civil3D).</summary>
    public interface ISanNenPanelHost
    {
        /// <summary>Thiết lập san nền của bản vẽ hiện hành; null = không có bản vẽ.</summary>
        SanNenSite? LoadSite();

        /// <summary>Ranh các lô (tọa độ bản vẽ) theo tên lô; lô đọc lỗi thì bỏ qua.</summary>
        IReadOnlyDictionary<string, IReadOnlyList<Pt2>> LotBoundaries();

        /// <summary>Tên các mặt Civil 3D trong bản vẽ.</summary>
        IReadOnlyList<string> SurfaceNames();

        /// <summary>Gửi lệnh tới dòng lệnh (lệnh có chọn đối tượng chạy theo cách thông thường).</summary>
        void SendCommand(string commandLine);

        /// <summary>Phóng tới ranh lô.</summary>
        void ZoomLot(string lotName);

        /// <summary>Xóa lô (đã hỏi xác nhận). Trả false nếu lỗi.</summary>
        bool DeleteLot(string lotName);

        /// <summary>Lưu thiết lập lưới và vẽ lưới; null nếu lỗi (host đã báo lỗi).</summary>
        GridSetupResult? SetupGrid(GridSetupInput input);

        /// <summary>Mở hộp "Select Color" của AutoCAD (tab Index Color) với màu đang chọn; trả chỉ số màu 1–255, null = hủy.</summary>
        int? PickColor(int current);

        /// <summary>Đổi tỉ lệ, màu block đã vẽ (YT_SN_HIENTHI); null nếu lỗi (host đã báo lỗi).</summary>
        DisplayResult? ApplyDisplay(DisplayInput input);

        /// <summary>Tính khối lượng; null nếu lỗi (host đã báo lỗi).</summary>
        MultiLotResult? Compute(MultiLotInput input);

        /// <summary>Hỏi điểm chèn rồi chèn bảng vào bản vẽ.</summary>
        void InsertTable(TableData table, double textHeight);
    }

    /// <summary>
    /// Bảng điều khiển San nền (YT_SN_QUANLY): 4 tab Lô đất, Lưới, Tính toán, Bảng &amp; xuất.
    /// Mỗi tab có khung xem trước hoặc hình minh họa và chú thích cho từng ô nhập.
    /// Dựng bằng mã (không Designer) để host trong PaletteSet của AutoCAD.
    /// </summary>
    public sealed class SanNenPanel : Design.GlassHost
    {
        private readonly ISanNenPanelHost _host;
        private readonly CultureInfo _cu = CultureInfo.CurrentCulture;
        private readonly ToolTip _tip = new ToolTip { AutoPopDelay = 20000, InitialDelay = 300, ReshowDelay = 100, ShowAlways = true };
        private SanNenSite? _site;
        private IReadOnlyDictionary<string, IReadOnlyList<Pt2>> _bounds = new Dictionary<string, IReadOnlyList<Pt2>>();
        private MultiLotResult? _last;
        private bool _loading;
        private double _storedAngle;
        private Font? _boldFont;
        private TabPage? _gridPage;
        private readonly Timer _previewTimer = new Timer { Interval = 250 };

        // Lô đất
        private readonly DataGridView _lots = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            RowHeadersVisible = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        };
        private readonly SitePreview _lotPreview = new SitePreview { Dock = DockStyle.Fill, ShowGrid = false };

        // Lưới
        private readonly ComboBox _eg = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
        private readonly ComboBox _fg = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
        private readonly NumericUpDown _cell = new NumericUpDown { Minimum = 1, Maximum = 500, DecimalPlaces = 1, Increment = 5, Value = 20, Width = 70 };
        private readonly RadioButton _angleAuto = new RadioButton { Text = "Tự động theo lô", AutoSize = true, Checked = true };
        private readonly RadioButton _angleManual = new RadioButton { Text = "Nhập góc", AutoSize = true };
        private readonly NumericUpDown _angle = new NumericUpDown { Minimum = -360, Maximum = 360, DecimalPlaces = 2, Increment = 5, Width = 80, Enabled = false };
        private readonly NumericUpDown _merge = new NumericUpDown { Minimum = 0, Maximum = 99, DecimalPlaces = 1, Value = 33.3m, Width = 70 };
        private readonly SitePreview _gridPreview = new SitePreview { Dock = DockStyle.Fill };
        private readonly Label _gridCount = new Label { AutoSize = true, Tag = "muted", ForeColor = ThemeHelper.Muted };

        // Tính toán
        private readonly CheckedListBox _calcLots = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
        private readonly ComboBox _method = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
        private readonly NumericUpDown _decimals = new NumericUpDown { Minimum = 0, Maximum = 6, Value = 2, Width = 50 };
        private readonly CheckBox _deleteOld = new CheckBox { Text = "Xóa kết quả cũ trước khi tính", Checked = true, AutoSize = true };
        private readonly CheckBox _drawGrid = new CheckBox { Text = "Vẽ lưới", Checked = true, AutoSize = true };
        private readonly CheckBox _drawCells = new CheckBox { Text = "Block ô", Checked = true, AutoSize = true };
        private readonly CheckBox _drawNodes = new CheckBox { Text = "Block nút", Checked = true, AutoSize = true };
        private readonly SanNenLegend _legend = new SanNenLegend { Dock = DockStyle.Fill };

        // Bảng
        private readonly DataGridView _table = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        };

        private readonly Label _status = new Label { Dock = DockStyle.Bottom, Height = 30, AutoEllipsis = true, Padding = new Padding(8, 6, 8, 2), Tag = "muted" };

        public SanNenPanel(ISanNenPanelHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            Dock = DockStyle.Fill;
            Font = Design.GlassRenderer.CreateFont(Design.GlassTokens.FontSize);
            _method.Items.AddRange(new object[] { "Tam giác", "Đa giác", "Ô vuông" });
            _method.SelectedIndex = 0;
            var tabs = new GlassTabControl { Dock = DockStyle.Fill };
            _previewTimer.Tick += (s, e) => { _previewTimer.Stop(); Safe(UpdateGridPreview); };
            tabs.TabPages.Add(LotsTab());
            tabs.TabPages.Add(_gridPage = GridTab());
            tabs.TabPages.Add(CalcTab());
            tabs.TabPages.Add(DisplayTab());
            tabs.TabPages.Add(TableTab());
            foreach (TabPage tp in tabs.TabPages) { tp.AutoScroll = true; tp.Padding = new Padding(8, 0, 8, 4); }
            tabs.SelectedIndexChanged += (s, e) => { if (tabs.SelectedTab == _gridPage) SchedulePreview(); };
            Tabs = tabs;
            Controls.Add(tabs);
            Controls.Add(_status);
            // Thanh trạng thái: đường phân cách mảnh phía trên (như FooterBar).
            _status.Paint += (s, e) => { using (var pen = new Pen(Design.GlassTokens.FooterBorder)) e.Graphics.DrawLine(pen, 0, 0, _status.Width, 0); };
            // Đồng bộ giao diện chung (Glass): palette không có form YFaster phía sau nên tự áp theme.
            ThemeHelper.Apply(this);
        }

        /// <summary>Các tab (để chụp ảnh tài liệu, chọn tab từ ngoài).</summary>
        public TabControl Tabs { get; }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _previewTimer.Dispose();
                _tip.Dispose();
                _boldFont?.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>Chạy một thao tác giao diện, bắt mọi lỗi (bảng không chặn: lỗi lọt ra có thể làm sập AutoCAD).</summary>
        private void Safe(Action a)
        {
            try
            {
                a();
            }
            catch (Exception ex)
            {
                Cursor = Cursors.Default;
                SetStatus("Lỗi: " + ex.Message);
                MessageBox.Show(this, ex.Message, "San nền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void SchedulePreview()
        {
            if (_loading) return;
            _previewTimer.Stop();
            _previewTimer.Start();
        }

        // ---------------- Tab Lô đất ----------------

        private TabPage LotsTab()
        {
            var page = new TabPage("Lô đất");
            void Col(string name, float weight, bool right)
            {
                int i = _lots.Columns.Add(name, name);
                var col = _lots.Columns[i];
                col.FillWeight = weight;
                col.SortMode = DataGridViewColumnSortMode.NotSortable;
                if (right) col.DefaultCellStyle.Alignment = col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            Col("Lô", 70, false);
            Col("Mặt TK", 90, false);
            Col("V đắp (m³)", 80, true);
            Col("V đào (m³)", 80, true);
            Col("Trạng thái", 80, false);
            _lots.SelectionChanged += (s, e) => _lotPreview.SelectedLot = LotNameAtSelection();
            _lots.CellDoubleClick += (s, e) => { if (e.RowIndex < 0) return; var n = SelectedLot(); if (n != null) _host.ZoomLot(n); };
            _tip.SetToolTip(_lots, "Danh sách lô lưu trong bản vẽ. Nhấp đúp để phóng tới lô.\nMặt TK: \"Chung\" = mặt thiết kế chung (tab Lưới); tên mặt = mặt riêng; \"Cốt\" = cốt san phẳng.");

            var bar = Buttons(
                ("Thêm", "Chọn polyline khép kín trên bản vẽ làm lô mới, đặt tên, chọn mặt thiết kế (chung, riêng hoặc cốt san phẳng).", () => _host.SendCommand("YT_SN_LO\nThem\n")),
                ("Sửa", "Đổi ranh, mặt thiết kế hoặc ô ghép thủ công của lô đang chọn.", () => { var n = SelectedLot(); if (n != null) _host.SendCommand("YT_SN_LO\nSua\n" + n + "\n"); }),
                ("Xóa", "Xóa lô đang chọn cùng mọi lưới, block mà tool đã vẽ cho lô. Đối tượng bạn tự vẽ không bị xóa.", DeleteSelected),
                ("Phóng tới", "Phóng màn hình tới lô đang chọn.", () => { var n = SelectedLot(); if (n != null) _host.ZoomLot(n); }),
                ("Làm mới", "Đọc lại dữ liệu từ bản vẽ.", RefreshSite));

            var help = Help("① Bấm Thêm, chọn polyline ranh lô trên bản vẽ.  ② Đặt tên lô (ví dụ A2_2).  ③ Chọn mặt thiết kế: mặt chung, mặt riêng hoặc cốt san phẳng. "
                            + "Hình dưới: ranh các lô, lô đang chọn tô cam.");
            _lots.Dock = DockStyle.Top;
            _lots.Height = 130;
            page.Controls.Add(_lotPreview);
            page.Controls.Add(_lots);
            page.Controls.Add(help);
            page.Controls.Add(bar);
            return page;
        }

        // ---------------- Tab Lưới ----------------

        private TabPage GridTab()
        {
            var page = new TabPage("Lưới");
            var form = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(4) };
            form.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            void Row(string label, Control c, string tip)
            {
                var l = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 4, 0, 0) };
                form.Controls.Add(l);
                form.Controls.Add(c);
                _tip.SetToolTip(l, tip);
                _tip.SetToolTip(c, tip);
            }
            Row("Mặt tự nhiên", _eg, "Mặt TIN địa hình hiện trạng (TN). Cao độ tự nhiên tại nút lưới lấy từ mặt này.");
            Row("Mặt TK chung", _fg, "Mặt thiết kế dùng cho mọi lô chọn \"Mặt chung\". Lô có mặt riêng hoặc cốt san phẳng không dùng mặt này.");
            Row("Cạnh ô (m)", _cell, "Kích thước ô lưới vuông. Thường 10 m hoặc 20 m. Ô nhỏ chính xác hơn nhưng bản vẽ nặng hơn.");
            var anglePanel = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            anglePanel.Controls.Add(_angleAuto);
            anglePanel.Controls.Add(_angleManual);
            anglePanel.Controls.Add(_angle);
            Row("Góc xoay", anglePanel, "Tự động: lưới song song cạnh dài của hình chữ nhật bao nhỏ nhất các lô (ít ô lẻ nhất).\n"
                                       + "Nhập góc: độ, ngược chiều kim đồng hồ từ trục X bản vẽ (0° = cột chạy theo hướng Đông).\n"
                                       + "Muốn lưới song song một cạnh ranh: dùng nút \"Theo cạnh / gốc trên bản vẽ…\".");
            Row("Tự ghép ô lẻ < (%)", _merge, "Ô lẻ (bị ranh cắt) có diện tích nhỏ hơn tỉ lệ này của ô đầy sẽ được ghép vào ô kề (viền vàng trên hình). 0 = không ghép. Mặc định 33,3 % (1/3 ô).");
            _angleManual.CheckedChanged += (s, e) => { _angle.Enabled = _angleManual.Checked; SchedulePreview(); };
            foreach (var c in new[] { _cell, _angle, _merge }) c.ValueChanged += (s, e) => SchedulePreview();

            var bar = Buttons(
                ("Áp dụng và vẽ lưới", "Lưu thiết lập vào bản vẽ, xóa lưới cũ của tool, vẽ lưới cắt theo ranh từng lô (layer YT_SN_LUOI).", ApplyGrid),
                ("Theo cạnh / gốc trên bản vẽ…", "Chạy YT_SN_LUOI trên dòng lệnh: chọn 2 điểm làm hướng lưới hoặc chọn điểm gốc lưới.", () => _host.SendCommand("YT_SN_LUOI\n")),
                ("Làm mới", "Đọc lại dữ liệu từ bản vẽ.", RefreshSite));
            var help = Help("Hình xem trước cập nhật ngay khi đổi cạnh ô, góc, tỉ lệ ghép (chưa ghi vào bản vẽ). Mũi tên đỏ = hướng cột tăng (C1, C2…), "
                            + "xanh = hướng hàng; H1 là hàng trên cùng. Bấm \"Áp dụng và vẽ lưới\" để ghi.");
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true };
            bottom.Controls.Add(_gridCount);
            page.Controls.Add(_gridPreview);
            page.Controls.Add(bottom);
            page.Controls.Add(help);
            page.Controls.Add(form);
            page.Controls.Add(bar);
            return page;
        }

        // ---------------- Tab Tính toán ----------------

        private readonly NumericUpDown _strip = new NumericUpDown { Minimum = 0, Maximum = 10, DecimalPlaces = 2, Increment = 0.05m, Width = 60 };
        private readonly NumericUpDown _muck = new NumericUpDown { Minimum = 0, Maximum = 10, DecimalPlaces = 2, Increment = 0.05m, Width = 60 };
        private readonly CheckBox _crossCheck = new CheckBox { Text = "So với Volume Surface Civil 3D", AutoSize = true };

        private TabPage CalcTab()
        {
            var page = new TabPage("Tính toán");
            var opts = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(4) };
            var r1 = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            var lm = new Label { Text = "Cách tính", AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
            var ld = new Label { Text = "Số lẻ", AutoSize = true, Padding = new Padding(8, 6, 0, 0) };
            r1.Controls.Add(lm);
            r1.Controls.Add(_method);
            r1.Controls.Add(ld);
            r1.Controls.Add(_decimals);
            var r2 = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            r2.Controls.Add(_drawGrid);
            r2.Controls.Add(_drawCells);
            r2.Controls.Add(_drawNodes);
            opts.Controls.Add(r1);
            opts.Controls.Add(r2);
            opts.Controls.Add(_deleteOld);
            var r3 = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            var ls = new Label { Text = "Bóc hữu cơ (m)", AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
            var lb = new Label { Text = "Vét bùn (m)", AutoSize = true, Padding = new Padding(8, 6, 0, 0) };
            r3.Controls.Add(ls);
            r3.Controls.Add(_strip);
            r3.Controls.Add(lb);
            r3.Controls.Add(_muck);
            opts.Controls.Add(r3);
            opts.Controls.Add(_crossCheck);
            const string stripTip = "Độ dày chung (m) theo hồ sơ khảo sát, lô có thể đặt riêng (YT_SN_LO → Sửa). Mặt tự nhiên hạ một lớp trước khi tính "
                                    + "đào đắp; khối lượng bóc/vét = diện tích × độ dày, thêm cột trong bảng tổng hợp. 0 = không.";
            foreach (Control c in new Control[] { ls, _strip, lb, _muck }) _tip.SetToolTip(c, stripTip);
            _tip.SetToolTip(_crossCheck, "Tạo TIN Volume Surface tạm (TN → TK của lô), đo đào/đắp trong ranh lô, báo % chênh rồi xóa mặt tạm. "
                                         + "Bỏ qua lô dùng cốt san phẳng hoặc có bóc hữu cơ.");
            const string methodTip = "Tam giác (mặc định): chia ô thành 2 tam giác, tính chính xác diện tích và khối lượng đào/đắp.\n"
                                     + "Đa giác: như bảng thống kê mẫu, V = S × chiều cao TB các đỉnh.\nÔ vuông: công thức giáo trình từ 4 góc.";
            _tip.SetToolTip(lm, methodTip);
            _tip.SetToolTip(_method, methodTip);
            _tip.SetToolTip(ld, "Số chữ số thập phân của diện tích và khối lượng trên block, bảng và Excel.");
            _tip.SetToolTip(_decimals, "Số chữ số thập phân của diện tích và khối lượng trên block, bảng và Excel.");
            _tip.SetToolTip(_deleteOld, "Xóa lưới, block ô, block nút, viền ô ghép mà tool đã vẽ cho các lô được chọn rồi vẽ lại. Không đụng tới đối tượng bạn tự vẽ.");
            _tip.SetToolTip(_drawGrid, "Vẽ lại đường lưới cắt theo ranh lô.");
            _tip.SetToolTip(_drawCells, "Block YT_SN_O tại mỗi ô: tên ô, diện tích, khối lượng ròng, chiều cao TB (hình minh họa bên dưới).");
            _tip.SetToolTip(_drawNodes, "Block YT_SN_NUT tại mỗi nút lưới trong lô: cao độ tự nhiên, thiết kế, chênh cao.");
            _tip.SetToolTip(_calcLots, "Tích chọn các lô cần tính. Lô không chọn giữ nguyên kết quả cũ.");
            _method.SelectedIndexChanged += (s, e) => _legend.Method = SelectedMethod();
            _decimals.ValueChanged += (s, e) => _legend.Decimals = (int)_decimals.Value;

            var bar = Buttons(
                ("Tính", "Tính các lô đã tích, vẽ block, hiện bảng tổng hợp ở tab Bảng & xuất.", Compute),
                ("Tính lại", "Tính lại mọi lô đã tính bằng thiết lập đã lưu (khi mặt TN/TK vừa sửa).", () => _host.SendCommand("YT_SN_TINHLAI\n")),
                ("Chọn hết", "Tích mọi lô.", () => CheckAll(true)),
                ("Bỏ chọn", "Bỏ tích mọi lô.", () => CheckAll(false)));
            _calcLots.Dock = DockStyle.Top;
            _calcLots.Height = 90;
            var bar2 = Buttons(false,
                ("Đường phân cách", "YT_SN_PHANCACH: vẽ đường h = 0 (ranh giới đào và đắp) trong các lô, layer YT_SN_PHANCACH (màu tím).", () => _host.SendCommand("YT_SN_PHANCACH\n")),
                ("Gộp ô…", "YT_SN_GOPO: chọn block ô lẻ rồi block ô kề cạnh trên bản vẽ; tool lưu ghép tay và tính lại lô.", () => _host.SendCommand("YT_SN_GOPO\n")),
                ("Xóa kết quả…", "YT_SN_XOALO: xóa lưới, block ô, block nút, viền ô ghép, đường phân cách hoặc nhãn ranh của lô (lô vẫn giữ).", () => _host.SendCommand("YT_SN_XOALO\n")),
                ("Nhãn ranh lô…", "YT_SN_NHANLO: ghi cao độ điểm trên ranh lô bằng nhãn MLEADER kéo được (hoặc block nút), vẽ lại lô đã tính, giữ vị trí nhãn đã kéo.", () => _host.SendCommand("YT_SN_NHANLO\n")),
                ("Cân bằng…", "YT_SN_CANBANG: tìm cốt san phẳng hoặc độ nâng mặt TK để đất đào dùng lại vừa đủ đắp (hệ số do bạn nhập).", () => _host.SendCommand("YT_SN_CANBANG\n")),
                ("Tô màu ô…", "YT_SN_TOMAU: hatch ô theo chiều cao đào đắp (đào đỏ, đắp xanh, đậm dần) kèm chú giải.", () => _host.SendCommand("YT_SN_TOMAU\n")),
                ("Biên mặt TK…", "YT_SN_BIENMAT: vẽ biên ngoài mặt thiết kế thành polyline, có thể tạo lô theo biên này.", () => _host.SendCommand("YT_SN_BIENMAT\n")));
            // Thẻ dài hơn palette: hình minh họa (Dock Fill) luôn đủ cao để hiện hết chú giải, phần thiếu thì thẻ cuộn.
            bool sizing = false;
            page.Layout += (s, e) =>
            {
                if (sizing) return;
                sizing = true;
                try
                {
                    int need = page.Padding.Vertical + bar.Height + bar2.Height + opts.Height + _calcLots.Height + _legend.ContentHeight;
                    if (page.AutoScrollMinSize.Height != need) page.AutoScrollMinSize = new Size(0, need);
                }
                finally { sizing = false; }
            };
            page.Controls.Add(_legend);
            page.Controls.Add(_calcLots);
            page.Controls.Add(opts);
            page.Controls.Add(bar2);
            page.Controls.Add(bar);
            return page;
        }

        // ---------------- Tab Hiển thị ----------------

        private readonly NumericUpDown _scale = new NumericUpDown { Minimum = 0, Maximum = 1000, DecimalPlaces = 3, Increment = 0.1m, Width = 80 };
        private readonly NumericUpDown _colCut = ColorBox(1), _colFill = ColorBox(2), _colTn = ColorBox(3), _colTk = ColorBox(1), _colCc = ColorBox(4);

        private bool _layerColorsTouched;
        private decimal _loadedScale = -1; // tỉ lệ đã nạp từ bản vẽ; không đổi thì không ghim (giữ quy tắc tự động 0,085 × cạnh ô)

        private static NumericUpDown ColorBox(int v) => new NumericUpDown { Minimum = 1, Maximum = 255, Value = v, Width = 60 };

        private TabPage DisplayTab()
        {
            var page = new TabPage("Hiển thị");
            var form = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, Padding = new Padding(4) };
            form.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            form.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            void Row(string label, NumericUpDown c, string tip, bool swatch)
            {
                var l = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 4, 0, 0) };
                form.Controls.Add(l);
                form.Controls.Add(c);
                if (swatch)
                {
                    var cell = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), Anchor = AnchorStyles.Left };
                    var sw = new Panel { Width = 40, Height = 18, BackColor = AciColor((int)c.Value), BorderStyle = BorderStyle.FixedSingle, Cursor = Cursors.Hand, Margin = new Padding(4, 7, 4, 4), Tag = "swatch" };
                    var pick = new GlassButton { Text = "Chọn màu…", Margin = new Padding(4, 2, 4, 2) };
                    c.ValueChanged += (s, e) => sw.BackColor = AciColor((int)c.Value);
                    void Pick()
                    {
                        int? v = _host.PickColor((int)c.Value);
                        if (v.HasValue && v.Value >= 1 && v.Value <= 255) c.Value = v.Value;
                    }
                    sw.Click += (s, e) => Pick();
                    pick.Click += (s, e) => Pick();
                    cell.Controls.Add(sw);
                    cell.Controls.Add(pick);
                    form.Controls.Add(cell);
                    const string swTip = "Màu mẫu của chỉ số màu AutoCAD (1–255). Bấm ô màu hoặc \"Chọn màu…\" để mở hộp Select Color của CAD.";
                    _tip.SetToolTip(sw, swTip);
                    _tip.SetToolTip(pick, swTip);
                }
                else form.Controls.Add(new Label { AutoSize = true });
                _tip.SetToolTip(l, tip);
                _tip.SetToolTip(c, tip);
            }
            Row("Tỉ lệ block ô, nút", _scale, "Tỉ lệ block YT_SN_O và YT_SN_NUT. 0 = mặc định 0,085 × cạnh ô (ô 10 m → 0,85 như mẫu của đơn vị).", false);
            Row("Màu chữ ô đào", _colCut, "Màu chữ khối lượng và chiều cao TB của ô có khối lượng ròng âm (đào). Mặc định 1 (đỏ).", true);
            Row("Màu chữ ô đắp", _colFill, "Màu chữ của ô có khối lượng ròng dương (đắp). Mặc định 2 (vàng).", true);
            Row("Màu CĐ tự nhiên", _colTn, "Màu layer YT_SN_TN: chữ cao độ tự nhiên bên trái nút.", true);
            Row("Màu CĐ thiết kế", _colTk, "Màu layer YT_SN_TK: chữ cao độ thiết kế bên phải nút.", true);
            Row("Màu chênh cao", _colCc, "Màu layer YT_SN_CC: chữ chênh cao dưới phải nút.", true);
            // Màu layer chỉ gửi khi người dùng đã đổi (không ghi đè màu layer chỉnh bằng lệnh LAYER)
            foreach (var c in new[] { _colTn, _colTk, _colCc }) c.ValueChanged += (s, e) => _layerColorsTouched = true;
            var bar = Buttons(
                ("Áp dụng cho mọi lô", "Đổi tỉ lệ và màu các block đã vẽ (không tính lại), lưu làm thiết lập cho lần vẽ sau.", ApplyDisplay),
                ("Làm mới", "Đọc lại thiết lập từ bản vẽ.", RefreshSite));
            var help = Help("Đổi hiển thị block đã vẽ mà không phải tính lại. Màu chữ ô theo dấu khối lượng ròng của ô. Màu cao độ nút là màu layer, bật/tắt từng loại chữ bằng layer.");
            page.Controls.Add(form);
            page.Controls.Add(help);
            page.Controls.Add(bar);
            return page;
        }

        private void ApplyDisplay()
        {
            if (_site == null) { SetStatus("Chưa có bản vẽ."); return; }
            var r = _host.ApplyDisplay(new DisplayInput
            {
                BlockScale = _scale.Value != _loadedScale ? (double)_scale.Value : (double?)null,
                ColorCut = (int)_colCut.Value, ColorFill = (int)_colFill.Value,
                ColorTn = _layerColorsTouched ? (int)_colTn.Value : (int?)null,
                ColorTk = _layerColorsTouched ? (int)_colTk.Value : (int?)null,
                ColorCc = _layerColorsTouched ? (int)_colCc.Value : (int?)null,
            });
            if (r == null) return;
            SetStatus("Đã cập nhật " + r.Updated + " block.");
            RefreshSite();
        }

        /// <summary>Màu RGB của chỉ số màu AutoCAD 1–255 (bảng ACI chuẩn).</summary>
        internal static Color AciColor(int i)
        {
            var c = YFaster.Core.AciPalette.Rgb(i);
            return Color.FromArgb(c.R, c.G, c.B);
        }

        // ---------------- Tab Bảng & xuất ----------------

        private TabPage TableTab()
        {
            var page = new TabPage("Bảng && xuất");
            var bar = Buttons(
                ("Xuất Excel…", "Sheet TONG HOP, THEO COT và mỗi lô một sheet thống kê chi tiết theo mẫu.", ExportExcel),
                ("Chèn bảng tổng hợp", "Chèn \"BẢNG TỔNG HỢP KHỐI LƯỢNG\" theo lô vào bản vẽ (bảng AutoCAD).", () => InsertTable(false)),
                ("Chèn bảng theo cột", "Chèn \"BẢNG KHỐI LƯỢNG\" theo cột lưới (Cột 1…n + TỔNG) vào bản vẽ.", () => InsertTable(true)));
            var help = Help("Bảng tổng hợp theo lô của lần tính gần nhất. Bảng theo cột lưới và Excel chi tiết cần bấm Tính trong phiên làm việc này.");
            page.Controls.Add(_table);
            page.Controls.Add(help);
            page.Controls.Add(bar);
            return page;
        }

        // ---------------- Tiện ích dựng giao diện ----------------

        private FlowLayoutPanel Buttons(params (string Text, string Tip, Action Click)[] items) => Buttons(true, items);

        /// <summary>Hàng nút; <paramref name="primaryFirst"/>: nút đầu là thao tác chính của thẻ (nút cam).</summary>
        private FlowLayoutPanel Buttons(bool primaryFirst, params (string Text, string Tip, Action Click)[] items)
        {
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 8, 0, 4) };
            bool first = true;
            foreach (var (text, tip, click) in items)
            {
                var b = new GlassButton
                {
                    Text = text, MinimumSize = new Size(64, Design.GlassTokens.ButtonHeight), Margin = new Padding(0, 0, 8, 4),
                    Kind = first && primaryFirst ? GlassButtonKind.Primary : GlassButtonKind.Secondary,
                };
                first = false;
                b.Click += (s, e) => Safe(click);
                _tip.SetToolTip(b, tip);
                bar.Controls.Add(b);
            }
            return bar;
        }

        /// <summary>Dòng hướng dẫn: tự tăng chiều cao theo số dòng khi bảng hẹp hoặc phóng chữ.</summary>
        private static Label Help(string text)
        {
            var l = new Label
            {
                Text = text, Dock = DockStyle.Top, AutoSize = false, Height = 46, Tag = "muted", ForeColor = ThemeHelper.Muted,
                Padding = new Padding(4, 2, 4, 2),
            };
            l.SizeChanged += (s, e) =>
            {
                int w = Math.Max(50, l.ClientSize.Width - l.Padding.Horizontal);
                int h = TextRenderer.MeasureText(l.Text, l.Font, new Size(w, 0), TextFormatFlags.WordBreak).Height + l.Padding.Vertical + 2;
                if (Math.Abs(h - l.Height) > 1) l.Height = h;
            };
            return l;
        }

        // ---------------- Dữ liệu ----------------

        /// <summary>Đọc lại thiết lập từ bản vẽ hiện hành (gọi khi mở bảng, đổi bản vẽ, sau khi lệnh chạy xong).</summary>
        /// <summary>Gọi khi đổi bản vẽ: bỏ kết quả tính của bản vẽ trước rồi đọc lại.</summary>
        public void OnDocumentChanged()
        {
            _last = null;
            RefreshSite();
        }

        public void RefreshSite()
        {
            _loading = true;
            try
            {
                try
                {
                    _site = _host.LoadSite();
                    _bounds = _site == null ? new Dictionary<string, IReadOnlyList<Pt2>>() : _host.LotBoundaries();
                }
                catch (Exception ex)
                {
                    _site = null;
                    _bounds = new Dictionary<string, IReadOnlyList<Pt2>>();
                    SetStatus("Không đọc được dữ liệu san nền: " + ex.Message);
                }
                FillLots();
                FillGridFields();
                _lotPreview.SetData(_site, _bounds, MissingLots());
                if (_last == null) FillTable(null);
                if (_site != null) SetStatus(_site.Lots.Count == 0 ? "Chưa có lô. Bấm Thêm ở tab Lô đất." : _site.Lots.Count + " lô.");
            }
            finally
            {
                _loading = false;
            }
            SchedulePreview();
        }

        private List<string> MissingLots()
            => _site == null ? new List<string>() : _site.Lots.Where(l => !_bounds.ContainsKey(l.Name)).Select(l => l.Name).ToList();

        private void FillLots()
        {
            var checkedNames = new HashSet<string>(_calcLots.CheckedItems.Cast<object>().Select(o => o.ToString() ?? string.Empty), StringComparer.OrdinalIgnoreCase);
            bool first = _calcLots.Items.Count == 0;
            _lots.Rows.Clear();
            _calcLots.Items.Clear();
            if (_site == null) return;
            foreach (var l in _site.Lots)
            {
                string design = l.DesignElevation.HasValue ? "Cốt " + l.DesignElevation.Value.ToString("0.00", _cu)
                    : string.IsNullOrWhiteSpace(l.DesignSurfaceName) ? "Chung" : l.DesignSurfaceName!;
                _lots.Rows.Add(
                    l.Name, design,
                    l.LastResult == null ? string.Empty : l.LastResult.Fill.ToString("N2", _cu),
                    l.LastResult == null ? string.Empty : l.LastResult.Cut.ToString("N2", _cu),
                    l.LastResult == null ? "Chưa tính" : "Đã tính");
                _calcLots.Items.Add(l.Name, first || checkedNames.Contains(l.Name));
            }
            _method.SelectedIndex = _site.Method == GridVolumeMethod.DaGiac ? 1 : _site.Method == GridVolumeMethod.OVuong ? 2 : 0;
            _decimals.Value = Math.Max(0, Math.Min(6, _site.Decimals));
        }

        private void FillGridFields()
        {
            var names = new List<string>();
            try { if (_site != null) names = _host.SurfaceNames().ToList(); } catch (Exception) { /* không có Civil 3D */ }
            void Fill(ComboBox cb, string current)
            {
                cb.Items.Clear();
                foreach (var n in names) cb.Items.Add(n);
                var match = names.FirstOrDefault(n => string.Equals(n, current, StringComparison.OrdinalIgnoreCase));
                if (!string.IsNullOrWhiteSpace(current) && match == null) cb.Items.Add(match = current);
                cb.SelectedItem = string.IsNullOrWhiteSpace(current) ? null : match;
            }
            Fill(_eg, _site?.ExistingSurfaceName ?? string.Empty);
            Fill(_fg, _site?.DesignSurfaceName ?? string.Empty);
            if (_site == null) return;
            _cell.Value = (decimal)Math.Max((double)_cell.Minimum, Math.Min((double)_cell.Maximum, _site.CellSize));
            _angleManual.Checked = _site.AngleMode == GridAngleMode.NhapTay;
            _angleAuto.Checked = _site.AngleMode != GridAngleMode.NhapTay;
            _storedAngle = _site.GridAngleDeg > 180 ? _site.GridAngleDeg - 360 : _site.GridAngleDeg;
            _angle.Value = (decimal)Math.Round(_storedAngle, 2);
            _merge.Value = (decimal)Math.Max(0, Math.Min(99, _site.MergeBelowPercent ?? 0));
            _scale.Value = (decimal)Math.Max(0, Math.Min(1000, Math.Round(_site.EffectiveBlockScale(), 3)));
            _loadedScale = _scale.Value;
            _colCut.Value = Math.Max(1, Math.Min(255, _site.ColorCut));
            _strip.Value = (decimal)Math.Max(0, Math.Min(10, _site.StripDepth));
            _muck.Value = (decimal)Math.Max(0, Math.Min(10, _site.MuckDepth));
            _colFill.Value = Math.Max(1, Math.Min(255, _site.ColorFill));
        }

        /// <summary>Bản xem trước lưới theo các ô nhập hiện tại (chưa ghi bản vẽ).</summary>
        private void UpdateGridPreview()
        {
            if (_loading) return;
            if (Tabs.SelectedTab != _gridPage) return; // chỉ dựng khi đang xem tab Lưới
            if (_site == null || _bounds.Count == 0)
            {
                _gridPreview.SetData(_site, _bounds, MissingLots());
                _gridCount.Text = string.Empty;
                return;
            }
            var pts = _bounds.Values.SelectMany(b => b).ToList();
            bool keepBase = KeepStoredGrid();
            double angle = _angleAuto.Checked ? GridFrame.MinAreaRectangleAngle(pts) : keepBase ? _site.GridAngleDeg : (double)_angle.Value;
            var frame = keepBase ? new GridFrame(_site.BaseX, _site.BaseY, angle) : GridFrame.Fit(pts, angle);
            var preview = new SanNenSite
            {
                CellSize = (double)_cell.Value, GridAngleDeg = frame.AngleDeg, BaseX = frame.BaseX, BaseY = frame.BaseY,
                MergeBelowPercent = (double)_merge.Value, Lots = _site.Lots,
            };
            _gridPreview.SetData(preview, _bounds, MissingLots());
            var c = _gridPreview.Counts;
            _gridCount.Text = c == null ? string.Empty
                : "Xem trước: " + c.Value.Full + " ô đầy, " + c.Value.Partial + " ô lẻ, " + c.Value.Merged + " ô ghép · góc "
                  + frame.AngleDeg.ToString("0.##", _cu) + "°";
        }

        /// <summary>
        /// Nhập góc và góc trên ô bằng góc đã lưu (làm tròn 2 số lẻ): giữ nguyên góc chính xác và gốc lưới đã chọn
        /// (ví dụ theo 2 điểm hoặc điểm gốc chọn trên bản vẽ), chỉ đổi cạnh ô / tỉ lệ ghép.
        /// </summary>
        private bool KeepStoredGrid()
            => _site != null && _angleManual.Checked && (_site.BaseX != 0 || _site.BaseY != 0)
               && Math.Abs((double)_angle.Value - Math.Round(_storedAngle, 2)) < 1e-9;

        private void ApplyGrid()
        {
            if (_site == null || _site.Lots.Count == 0) { SetStatus("Chưa có lô. Thêm lô ở tab Lô đất trước."); return; }
            if (_eg.SelectedItem == null) { SetStatus("Chọn mặt tự nhiên."); return; }
            bool needCommon = _site.Lots.Any(l => !l.DesignElevation.HasValue && string.IsNullOrWhiteSpace(l.DesignSurfaceName));
            if (needCommon && _fg.SelectedItem == null) { SetStatus("Có lô dùng mặt TK chung: chọn mặt thiết kế chung."); return; }
            var input = new GridSetupInput
            {
                ExistingSurfaceName = _eg.SelectedItem.ToString(),
                DesignSurfaceName = _fg.SelectedItem?.ToString(),
                CellSize = (double)_cell.Value,
                AngleMode = _angleAuto.Checked ? GridAngleMode.TuDong : GridAngleMode.NhapTay,
                GridAngleDeg = (double)_angle.Value,
                MergeBelowPercent = (double)_merge.Value,
                DrawGrid = true,
            };
            // Giữ góc chính xác và gốc đã chọn trên bản vẽ khi góc không đổi
            if (KeepStoredGrid())
            {
                input.GridAngleDeg = _site.GridAngleDeg;
                input.BaseX = _site.BaseX;
                input.BaseY = _site.BaseY;
            }
            var r = _host.SetupGrid(input);
            if (r == null) return;
            SetStatus("Đã lưu lưới và vẽ " + r.SegmentCount + " đoạn. " + string.Join(" ", r.Notes));
            RefreshSite();
        }

        private string? LotNameAtSelection()
            => _lots.SelectedRows.Count > 0 ? _lots.SelectedRows[0].Cells[0].Value as string : null;

        private string? SelectedLot()
        {
            var name = LotNameAtSelection();
            if (name == null) SetStatus("Chọn một lô trong danh sách.");
            return name;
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

        private GridVolumeMethod SelectedMethod()
            => _method.SelectedIndex == 1 ? GridVolumeMethod.DaGiac : _method.SelectedIndex == 2 ? GridVolumeMethod.OVuong : GridVolumeMethod.TamGiac;

        private void Compute()
        {
            var names = _calcLots.CheckedItems.Cast<object>().Select(o => o.ToString() ?? string.Empty).Where(s => s.Length > 0).ToList();
            if (names.Count == 0) { SetStatus("Chưa chọn lô nào để tính."); return; }
            var input = new MultiLotInput
            {
                LotNames = names,
                Method = SelectedMethod(),
                Decimals = (int)_decimals.Value,
                DeleteOld = _deleteOld.Checked,
                DrawGrid = _drawGrid.Checked,
                DrawCellBlocks = _drawCells.Checked,
                DrawNodeBlocks = _drawNodes.Checked,
                StripDepth = (double)_strip.Value,
                MuckDepth = (double)_muck.Value,
                CrossCheck = _crossCheck.Checked,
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

        /// <summary>Hiện kết quả tính (dùng khi host tính ngoài bảng, ví dụ để chụp ảnh tài liệu).</summary>
        public void ShowResult(MultiLotResult r)
        {
            _last = r ?? throw new ArgumentNullException(nameof(r));
            FillTable(r);
        }

        private void FillTable(MultiLotResult? r)
        {
            _table.Columns.Clear();
            _table.Rows.Clear();
            TableData t;
            if (r != null) t = MultiLotCalculator.LotSummaryTable(r);
            else if (_site != null && _site.Lots.Any(l => l.LastResult != null)) t = SummaryFromSite(_site);
            else return;
            for (int i = 0; i < t.Headers.Count; i++)
            {
                int k = _table.Columns.Add("c" + i.ToString(CultureInfo.InvariantCulture), t.Headers[i]);
                if (t.NumericColumns.Contains(i)) _table.Columns[k].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            foreach (var row in t.Rows) _table.Rows.Add(row.Cast<object>().ToArray());
            if (t.TotalRowIndex >= 0 && t.TotalRowIndex < _table.Rows.Count)
                _table.Rows[t.TotalRowIndex].DefaultCellStyle.Font = _boldFont ??= new Font(Font, FontStyle.Bold);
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
