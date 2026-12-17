using System;
using System.Drawing;
using System.Windows.Forms;

namespace YFaster.UI.Forms
{
    /// <summary>
    /// Form gốc của hộp thoại Giao thông: không modal (mở bằng Application.ShowModelessDialog, vẫn thao tác được bản vẽ),
    /// bố cục tọa độ cố định 96 dpi (AutoScaleMode.Dpi tự co giãn), các hàm dựng control dùng chung.
    /// </summary>
    public class GtFormBase : YTFormBase
    {
        protected readonly Label StatusLabel = new Label { AutoSize = false, Text = string.Empty };

        public GtFormBase()
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = true; // không modal: thu nhỏ được để nhìn bản vẽ
            StartPosition = FormStartPosition.CenterScreen;
        }

        /// <summary>Đang chờ AutoCAD (chọn trên màn hình, rải cọc, xuất bảng): khóa các nút để không gửi hai lệnh chồng nhau.</summary>
        protected bool Busy { get; private set; }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Đang chờ AutoCAD (chọn trên màn hình, rải cọc): không đóng, tránh callback chạy trên form đã hủy
            if (Busy && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                SetStatus("Đang chờ AutoCAD: nhấn Esc trên bản vẽ để hủy chọn, hoặc đợi lệnh chạy xong rồi đóng.", true);
            }
            base.OnFormClosing(e);
        }

        protected void SetBusy(bool busy, string? status = null)
        {
            if (IsDisposed) return;
            Busy = busy;
            UseWaitCursor = busy;
            foreach (Control c in Controls) SetEnabled(c, !busy);
            if (status != null) SetStatus(status, false);
        }

        private static void SetEnabled(Control c, bool on)
        {
            if (c is Button || c is GroupBox || c is DataGridView) c.Enabled = on;
        }

        protected void SetStatus(string text, bool error)
        {
            StatusLabel.ForeColor = error ? Color.IndianRed : SystemColors.ControlText;
            StatusLabel.Text = text ?? string.Empty;
        }

        protected static ComboBox Combo(int width = 300) => new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width };

        protected static CheckBox Check(string text) => new CheckBox { Text = text, AutoSize = true };

        protected static NumericUpDown Num(decimal min, decimal max, int decimals)
            => new NumericUpDown { Minimum = min, Maximum = max, DecimalPlaces = decimals, Width = 84, Increment = decimals > 1 ? 0.5m : 1 };

        protected static decimal Clamp(NumericUpDown n, double v)
            => double.IsNaN(v) || v <= (double)n.Minimum ? n.Minimum : v >= (double)n.Maximum ? n.Maximum : (decimal)v;

        protected GroupBox Group(string text, int x, int y, int w, int h)
        {
            var g = new GroupBox { Text = text, Location = new Point(x, y), Size = new Size(w, h) };
            Controls.Add(g);
            return g;
        }

        protected static Label Lbl(string text, string? tag = null) => new Label { Text = text, AutoSize = true, Tag = tag };

        protected static T Place<T>(Control parent, T c, int x, int y) where T : Control
        {
            c.Location = new Point(x, y);
            parent.Controls.Add(c);
            return c;
        }

        protected static Button Btn(string text, int width, string? tag = null) => new Button { Text = text, Size = new Size(width, 28), Tag = tag };

        protected static void SelectItem(ComboBox c, string? value)
        {
            int idx = -1;
            if (!string.IsNullOrWhiteSpace(value))
                for (int i = 0; i < c.Items.Count; i++)
                    if (string.Equals(c.Items[i] as string, value, StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
            c.SelectedIndex = idx >= 0 ? idx : (c.Items.Count > 0 ? 0 : -1);
        }

        protected static void Fill(ComboBox c, string first, System.Collections.Generic.IEnumerable<string> items)
        {
            string? keep = c.SelectedItem as string;
            c.Items.Clear();
            c.Items.Add(first);
            foreach (var it in items) c.Items.Add(it);
            SelectItem(c, keep);
        }
    }
}
