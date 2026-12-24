using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core.ThoatNuoc;
using YFaster.UI.Controls;

namespace YFaster.UI.Forms.ThoatNuoc
{
    /// <summary>
    /// Hộp thoại YT_TN_GIENG: chọn mạng, cách sắp (theo tuyến / theo dòng chảy), mẫu tên; nút Xem trước gọi
    /// <c>preview</c> (dịch vụ chạy dry-run) và hiện bảng tên cũ → tên mới; Áp dụng trả <see cref="Input"/>.
    /// </summary>
    public sealed class TnNumberingForm : YTFormBase
    {
        private static readonly string[] PreviewHeaders = { "Loại", "Tên cũ", "Tên mới", "Lý trình (m)", "Lệch tuyến (m)" };

        private readonly Func<string, IReadOnlyList<string>> _structuresOf;
        private readonly Func<StructureNumberingInput, StructureNumberingResult> _preview;
        private readonly ComboBox _network, _alignment, _start;
        private readonly RadioButton _byAlign, _byFlow;
        private readonly CheckBox _useOffset, _skipNull, _pipes, _stopNumbered;
        private readonly Button _pickAlign, _pickStart, _clearMarks;
        private readonly NumericUpDown _offset, _startNo, _stepNo, _digits;
        private readonly TextBox _prefix, _suffix, _pipeTpl;
        private readonly Label _example, _status;
        private readonly ResultGrid _grid;
        private readonly Button _apply;
        private string _previewKey = string.Empty;
        private readonly Panel _left;

        /// <summary>
        /// Người dùng bấm nút chạy. Có người nghe (lệnh ghi bản vẽ rồi gọi <see cref="Applied"/>) = hộp thoại KHÔNG modal: form giữ nguyên để chạy lại, lệnh báo kết quả qua <see cref="SetStatus"/>.
        /// Không có người nghe = dùng như hộp thoại modal (DialogResult = OK).
        /// </summary>
        public event Action<StructureNumberingInput>? ApplyRequested;

        /// <summary>Bấm "Chọn" cạnh ô Tuyến: lệnh cho pick Alignment trên mặt bằng rồi gọi <see cref="SelectAlignment"/>.</summary>
        public event Action? PickAlignmentRequested;

        /// <summary>Bấm "Chọn" cạnh ô Giếng bắt đầu: lệnh cho pick giếng rồi gọi <see cref="SelectStart"/>.</summary>
        public event Action? PickStartRequested;

        /// <summary>Bấm "Xóa dấu": xóa dấu "đã đánh số" của mọi giếng trong mạng (tham số = tên mạng).</summary>
        public event Action<string>? ClearMarksRequested;

        /// <param name="networks">Tên Pipe Network.</param>
        /// <param name="alignments">Tên Alignment.</param>
        /// <param name="structuresOf">Tên giếng của một mạng (cho ô giếng bắt đầu).</param>
        /// <param name="preview">Chạy lập phương án (không ghi bản vẽ); ném lỗi có thông điệp khi tham số sai.</param>
        public TnNumberingForm(IReadOnlyList<string> networks, IReadOnlyList<string> alignments,
                               Func<string, IReadOnlyList<string>> structuresOf,
                               Func<StructureNumberingInput, StructureNumberingResult> preview,
                               StructureNumberingInput? last)
        {
            _structuresOf = structuresOf ?? (n => new string[0]);
            _preview = preview ?? throw new ArgumentNullException(nameof(preview));
            last ??= new StructureNumberingInput();
            Text = "Đánh số giếng, hố ga (YT_TN_GIENG)";
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            ClientSize = new Size(820, 560);
            MinimumSize = new Size(760, 480);
            Padding = new Padding(12);

            // ---- Cột trái: tham số ----
            var left = _left = new Panel { Dock = DockStyle.Left, Width = 360, Padding = new Padding(0, 0, 10, 0), AutoScroll = true };

            var tn = TnFormKit.Grid(2);
            _network = TnFormKit.Combo(networks ?? new string[0], last.NetworkName, 220);
            tn.Controls.Add(TnFormKit.Label("Mạng cống:"), 0, 0);
            tn.Controls.Add(_network, 1, 0);
            var gNet = TnFormKit.Group("Mạng", tn);

            var to = TnFormKit.Grid(3);
            _byAlign = new RadioButton { Text = "Theo lý trình trên tuyến", AutoSize = true, Checked = last.Mode == NumberingMode.TheoTuyen, Margin = new Padding(0, 4, 0, 2) };
            to.Controls.Add(_byAlign, 0, 0); to.SetColumnSpan(_byAlign, 3);
            to.Controls.Add(Indent(TnFormKit.Label("Tuyến:")), 0, 1);
            _alignment = TnFormKit.Combo(alignments ?? new string[0], last.AlignmentName, 170);
            to.Controls.Add(_alignment, 1, 1);
            _pickAlign = PickButton();
            to.Controls.Add(_pickAlign, 2, 1);
            _useOffset = TnFormKit.Check("Chỉ giếng nằm trên tuyến, lệch ≤ (m):", last.MaxOffset.HasValue);
            to.Controls.Add(Indent(_useOffset), 0, 2); to.SetColumnSpan(_useOffset, 2);
            _offset = TnFormKit.Number((decimal)(last.MaxOffset ?? 1.0), 0, 1000, 1, 0.5m);
            to.Controls.Add(_offset, 2, 2);
            _byFlow = new RadioButton { Text = "Theo dòng chảy (xuôi dòng)", AutoSize = true, Checked = last.Mode == NumberingMode.TheoDongChay, Margin = new Padding(0, 8, 0, 2) };
            to.Controls.Add(_byFlow, 0, 3); to.SetColumnSpan(_byFlow, 3);
            to.Controls.Add(Indent(TnFormKit.Label("Giếng bắt đầu:")), 0, 4);
            _start = TnFormKit.Combo(new string[0], null, 170);
            to.Controls.Add(_start, 1, 4);
            _pickStart = PickButton();
            to.Controls.Add(_pickStart, 2, 4);
            _stopNumbered = TnFormKit.Check("Dừng ở giếng đã đánh số lần trước", last.StopAtNumbered);
            to.Controls.Add(Indent(_stopNumbered), 0, 5); to.SetColumnSpan(_stopNumbered, 2);
            _clearMarks = new Button { Text = "Xóa dấu", AutoSize = true, Anchor = AnchorStyles.Left };
            to.Controls.Add(_clearMarks, 2, 5);
            var stopHint = TnFormKit.Label("Đánh lần lượt từng nhánh: nhánh sau tự dừng ở giếng nhập dòng đã có tên. \"Xóa dấu\" để đánh số lại từ đầu.", true);
            to.Controls.Add(Indent(stopHint), 0, 6); to.SetColumnSpan(stopHint, 3);
            var gOrder = TnFormKit.Group("Thứ tự", to);

            var tf = TnFormKit.Grid(4);
            tf.Controls.Add(TnFormKit.Label("Tiền tố:"), 0, 0);
            _prefix = new TextBox { Width = 70, Text = last.Prefix ?? string.Empty, Anchor = AnchorStyles.Left };
            tf.Controls.Add(_prefix, 1, 0);
            tf.Controls.Add(TnFormKit.Label("Hậu tố:"), 2, 0);
            _suffix = new TextBox { Width = 70, Text = last.Suffix ?? string.Empty, Anchor = AnchorStyles.Left };
            tf.Controls.Add(_suffix, 3, 0);
            tf.Controls.Add(TnFormKit.Label("Số bắt đầu:"), 0, 1);
            _startNo = TnFormKit.Number(last.StartNumber, 0, 99999, 0, 1);
            _startNo.Width = 70;
            tf.Controls.Add(_startNo, 1, 1);
            tf.Controls.Add(TnFormKit.Label("Bước:"), 2, 1);
            _stepNo = TnFormKit.Number(last.Step == 0 ? 1 : last.Step, 1, 1000, 0, 1);
            _stepNo.Width = 70;
            tf.Controls.Add(_stepNo, 3, 1);
            tf.Controls.Add(TnFormKit.Label("Số chữ số:"), 0, 2);
            _digits = TnFormKit.Number(last.Digits, 1, 6, 0, 1);
            _digits.Width = 70;
            tf.Controls.Add(_digits, 1, 2);
            _example = TnFormKit.Label(string.Empty, true);
            tf.Controls.Add(_example, 2, 2); tf.SetColumnSpan(_example, 2);
            _skipNull = TnFormKit.Check("Bỏ qua Null Structure", last.SkipNullStructures);
            tf.Controls.Add(_skipNull, 0, 3); tf.SetColumnSpan(_skipNull, 4);
            _pipes = TnFormKit.Check("Đổi tên cống theo giếng, mẫu:", last.RenamePipes);
            tf.Controls.Add(_pipes, 0, 4); tf.SetColumnSpan(_pipes, 2);
            _pipeTpl = new TextBox { Width = 120, Text = last.PipeTemplate ?? "{tu}-{den}", Anchor = AnchorStyles.Left };
            tf.Controls.Add(_pipeTpl, 2, 4); tf.SetColumnSpan(_pipeTpl, 2);
            var tplHint = TnFormKit.Label("{tu} = giếng thượng lưu, {den} = giếng hạ lưu", true);
            tf.Controls.Add(tplHint, 0, 5); tf.SetColumnSpan(tplHint, 4);
            var gName = TnFormKit.Group("Tên mới", tf);

            left.Controls.Add(gName);
            left.Controls.Add(TnFormKit.Gap());
            left.Controls.Add(gOrder);
            left.Controls.Add(TnFormKit.Gap());
            left.Controls.Add(gNet);

            // ---- Cột phải: xem trước ----
            _grid = new ResultGrid { Dock = DockStyle.Fill };
            _grid.SetData(PreviewHeaders, new List<IReadOnlyList<string>>());
            var gPrev = new GroupBox { Text = "Xem trước", Dock = DockStyle.Fill, Padding = new Padding(8) };
            gPrev.Controls.Add(_grid);

            _status = new Label { Dock = DockStyle.Bottom, AutoSize = true, MinimumSize = new Size(0, 40), Padding = new Padding(0, 4, 0, 2), Tag = "muted" };
            var previewBtn = new Button { Text = "Xem trước" };
            _apply = new Button { Text = "Áp dụng", Tag = "primary", Enabled = false };
            var cancel = new Button { Text = "Đóng", DialogResult = DialogResult.Cancel };
            cancel.Click += (s, e) => Close();
            previewBtn.Click += (s, e) => RunPreview();
            _pickAlign.Click += (s, e) => PickAlignmentRequested?.Invoke();
            _pickStart.Click += (s, e) => PickStartRequested?.Invoke();
            _clearMarks.Click += (s, e) =>
            {
                string net = _network.SelectedItem?.ToString() ?? string.Empty;
                if (net.Length == 0 || ClearMarksRequested == null) return;
                if (MessageBox.Show(this, "Xóa dấu \"đã đánh số\" của mọi giếng trong mạng " + net + "?\nLần đánh số theo dòng chảy tiếp theo sẽ đi tới cửa xả.",
                        Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                ClearMarksRequested(net);
            };
            _apply.Click += (s, e) => Accept();
            CancelButton = cancel;

            Controls.Add(gPrev);
            Controls.Add(left);
            Controls.Add(_status);
            Controls.Add(TnFormKit.ButtonBar(cancel, _apply, previewBtn));

            // Sự kiện
            _network.SelectedIndexChanged += (s, e) => { FillStarts(null); Changed(); };
            _byAlign.CheckedChanged += (s, e) => { UpdateEnabled(); Changed(); };
            _useOffset.CheckedChanged += (s, e) => { UpdateEnabled(); Changed(); };
            foreach (var c in new Control[] { _stopNumbered, _alignment, _start, _offset, _startNo, _stepNo, _digits, _prefix, _suffix, _skipNull, _pipes, _pipeTpl })
            {
                if (c is ComboBox cb) cb.SelectedIndexChanged += (s, e) => Changed();
                else if (c is NumericUpDown n) n.ValueChanged += (s, e) => Changed();
                else if (c is CheckBox ch) ch.CheckedChanged += (s, e) => Changed();
                else c.TextChanged += (s, e) => Changed();
            }
            _pipes.CheckedChanged += (s, e) => _pipeTpl.Enabled = _pipes.Checked;
            _pipeTpl.Enabled = _pipes.Checked;
            FillStarts(last.StartStructureName);
            UpdateEnabled();
            Changed();
            if ((networks ?? new string[0]).Count == 0) { previewBtn.Enabled = false; _status.Text = "Bản vẽ chưa có Pipe Network nào."; }
        }

        /// <summary>Tham số đã duyệt (lần bấm Áp dụng gần nhất).</summary>
        public StructureNumberingInput Input { get; private set; } = new StructureNumberingInput();

        /// <summary>Kết quả xem trước gần nhất (để lệnh dùng hoặc kiểm thử).</summary>
        public StructureNumberingResult? LastPreview { get; private set; }

        /// <summary>Dòng trạng thái dưới form.</summary>
        public void SetStatus(string text) { if (!IsDisposed) _status.Text = text ?? string.Empty; }

        /// <summary>Hiển thị sẵn một kết quả xem trước (dùng khi chụp ảnh giao diện / kiểm thử).</summary>
        public void ShowPreview(StructureNumberingResult r)
        {
            LastPreview = r;
            var c = CultureInfo.CurrentCulture;
            var rows = r.Items.Select(i => (IReadOnlyList<string>)new[]
            {
                i.Kind, i.OldName, i.NewName,
                i.Station.HasValue ? i.Station.Value.ToString("N2", c) : string.Empty,
                i.Offset.HasValue ? i.Offset.Value.ToString("N2", c) : string.Empty,
            }).ToList();
            _grid.SetData(PreviewHeaders, rows);
            _status.Text = r.ChangedCount + " đối tượng đổi tên / " + r.Items.Count + " trong danh sách."
                           + (r.Notes.Count > 0 ? " " + string.Join(" ", r.Notes) : string.Empty);
            _previewKey = Key(Collect());
            _apply.Enabled = r.Items.Count > 0;
        }

        private void RunPreview()
        {
            var input = Collect();
            try
            {
                Cursor = Cursors.WaitCursor;
                ShowPreview(_preview(input));
            }
            catch (Exception ex)
            {
                _grid.SetData(PreviewHeaders, new List<IReadOnlyList<string>>());
                _status.Text = ex.Message;
                _apply.Enabled = false;
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void Accept()
        {
            var input = Collect();
            if (Key(input) != _previewKey) { _status.Text = "Tham số đã đổi: bấm Xem trước lại trước khi áp dụng."; _apply.Enabled = false; return; }
            Input = input;
            if (ApplyRequested != null)
            {
                _apply.Enabled = false;
                _status.Text = "Đang đổi tên...";
                ApplyRequested(input);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        }

        /// <summary>
        /// Lệnh báo đã ghi xong (hoặc lỗi): xóa bảng xem trước (tên trong bản vẽ đã đổi), nạp lại danh sách giếng bắt đầu,
        /// phải Xem trước lại mới áp dụng tiếp.
        /// </summary>
        public void Applied(string message, bool success, long? nextNumber = null)
        {
            if (IsDisposed) return;
            if (success)
            {
                // Số bắt đầu cho tuyến/nhánh tiếp theo
                if (nextNumber.HasValue && nextNumber.Value >= _startNo.Minimum && nextNumber.Value <= _startNo.Maximum)
                    _startNo.Value = nextNumber.Value;
                _grid.SetData(PreviewHeaders, new List<IReadOnlyList<string>>());
                LastPreview = null;
                _previewKey = string.Empty;
                FillStarts(null);
            }
            _apply.Enabled = false;
            _status.Text = message ?? string.Empty;
        }

        /// <summary>Chọn tuyến theo tên (sau khi pick trên mặt bằng); chuyển sang chế độ Theo lý trình.</summary>
        public void SelectAlignment(string name)
        {
            if (IsDisposed || string.IsNullOrEmpty(name)) return;
            int i = _alignment.Items.IndexOf(name);
            if (i < 0) i = _alignment.Items.Add(name);
            _alignment.SelectedIndex = i;
            _byAlign.Checked = true;
        }

        /// <summary>Chọn giếng bắt đầu (sau khi pick); đổi mạng nếu giếng thuộc mạng khác; chuyển sang chế độ Theo dòng chảy.</summary>
        public void SelectStart(string network, string name)
        {
            if (IsDisposed || string.IsNullOrEmpty(name)) return;
            int n = _network.Items.IndexOf(network);
            if (n >= 0 && _network.SelectedIndex != n) _network.SelectedIndex = n; // nạp lại danh sách giếng
            int i = _start.Items.IndexOf(name);
            if (i < 0) i = _start.Items.Add(name);
            _start.SelectedIndex = i;
            _byFlow.Checked = true;
        }

        private static Button PickButton() => new Button { Text = "Chọn", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(4, 2, 0, 2) };

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            var wa = Screen.FromControl(this).WorkingArea;
            int grow = TnFormKit.ScaleToFont(this, _left.Width) - _left.Width;
            if (grow > 0) _left.Width += grow;
            if (SizeRestored) return; // cỡ của lần mở trước đã phóng theo chữ
            if (grow > 0) Width = Math.Min(Width + grow, wa.Width);
            Height = Math.Min(TnFormKit.ScaleToFont(this, Height), wa.Height);
        }

        private StructureNumberingInput Collect() => new StructureNumberingInput
        {
            NetworkName = _network.SelectedItem?.ToString() ?? string.Empty,
            Mode = _byFlow.Checked ? NumberingMode.TheoDongChay : NumberingMode.TheoTuyen,
            AlignmentName = _alignment.SelectedItem?.ToString(),
            MaxOffset = _useOffset.Checked ? (double)_offset.Value : (double?)null,
            StartStructureName = _start.SelectedItem?.ToString(),
            StopAtNumbered = _stopNumbered.Checked,
            Prefix = _prefix.Text ?? string.Empty,
            Suffix = _suffix.Text ?? string.Empty,
            StartNumber = (int)_startNo.Value,
            Step = (int)_stepNo.Value,
            Digits = (int)_digits.Value,
            SkipNullStructures = _skipNull.Checked,
            RenamePipes = _pipes.Checked,
            PipeTemplate = _pipeTpl.Text ?? "{tu}-{den}",
        };

        private static string Key(StructureNumberingInput i) => YFaster.Core.Json.JsonDto.Serialize(i);

        private void Changed()
        {
            int d = (int)_digits.Value, a = (int)_startNo.Value, s = (int)_stepNo.Value;
            string fmt = new string('0', d);
            _example.Text = "Ví dụ: " + string.Join(", ", Enumerable.Range(0, 3).Select(k => _prefix.Text + (a + (k * s)).ToString(fmt, CultureInfo.InvariantCulture) + _suffix.Text));
            if (_apply.Enabled && Key(Collect()) != _previewKey) _apply.Enabled = false;
        }

        private void UpdateEnabled()
        {
            bool al = _byAlign.Checked;
            _alignment.Enabled = _useOffset.Enabled = al;
            _offset.Enabled = al && _useOffset.Checked;
            _start.Enabled = _stopNumbered.Enabled = !al;
        }

        private void FillStarts(string? select)
        {
            _start.Items.Clear();
            string net = _network.SelectedItem?.ToString() ?? string.Empty;
            if (net.Length > 0)
                foreach (var n in _structuresOf(net)) _start.Items.Add(n);
            int i = select == null ? -1 : _start.Items.IndexOf(select);
            if (i < 0 && _start.Items.Count > 0) i = 0;
            _start.SelectedIndex = i;
        }

        private static Control Indent(Control c)
        {
            c.Margin = new Padding(18, c.Margin.Top, c.Margin.Right, c.Margin.Bottom);
            return c;
        }
    }
}
