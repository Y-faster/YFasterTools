using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core.Export;
using YFaster.UI.Controls;
using YFaster.UI.Forms.ThoatNuoc;

namespace YFaster.UI.Forms.CapDien
{
    /// <summary>
    /// Khung chung của hộp thoại Cấp điện: phần giữa cuộn được, dòng trạng thái và hàng nút luôn ở đáy, không modal.
    /// </summary>
    public abstract class CdFormBase : YTFormBase
    {
        private readonly Panel _root = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(12, 12, 12, 4) };
        private readonly Label _status = new Label { Dock = DockStyle.Bottom, AutoSize = true, MinimumSize = new Size(0, 22), Padding = new Padding(12, 4, 12, 4), Tag = "muted" };

        protected CdFormBase(string title, int width, int height)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimumSize = new Size(Math.Min(560, width), 380);
            MinimizeBox = false;
            MaximizeBox = false;
            ClientSize = new Size(width, height);
        }

        /// <summary>Xếp các nhóm từ trên xuống, rồi hàng nút (nút đầu là nút chính, Đóng ngoài cùng bên phải).</summary>
        protected void Build(IEnumerable<Control> groups, params Button[] buttons)
        {
            // Dock = Top: thêm sau nằm trên
            foreach (var c in groups.Reverse())
            {
                if (_root.Controls.Count > 0) _root.Controls.Add(TnFormKit.Gap());
                _root.Controls.Add(c);
            }
            var close = new GlassButton { Text = "Đóng", DialogResult = DialogResult.Cancel };
            close.Click += (s, e) => Close();
            CancelButton = close;
            Controls.Add(_root);
            Controls.Add(_status);
            Controls.Add(Footer(buttons.Concat(new[] { close }).ToArray()));
        }

        /// <summary>Dải nút đáy theo giao diện chung, nút dồn về bên phải.</summary>
        private static FooterBar Footer(Button[] buttons)
        {
            var bar = new FooterBar
            {
                Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = buttons.Length + 1, RowCount = 1,
                Padding = new Padding(12, 8, 12, 8),
            };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            for (int i = 0; i < buttons.Length; i++)
            {
                bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                buttons[i].Anchor = AnchorStyles.Right;
                buttons[i].Margin = new Padding(6, 0, 0, 0);
                bar.Controls.Add(buttons[i], i + 1, 0);
            }
            return bar;
        }

        /// <summary>Dòng trạng thái dưới form.</summary>
        public void SetStatus(string? text)
        {
            if (IsDisposed) return;
            _status.Text = text ?? string.Empty;
            _status.Refresh();
        }

        protected static Button Button(string text, Action click, bool primary = false)
        {
            var b = new GlassButton { Text = text, Kind = primary ? GlassButtonKind.Primary : GlassButtonKind.Secondary };
            b.Click += (s, e) => click();
            return b;
        }

        /// <summary>Hàng nút nhỏ trong nhóm, tự xuống dòng khi hẹp.</summary>
        protected static FlowLayoutPanel Row(params Control[] items)
        {
            var f = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, Margin = new Padding(0, 2, 0, 0) };
            foreach (var c in items)
            {
                if (c is Button) c.Margin = new Padding(0, 2, 6, 2);
                f.Controls.Add(c);
            }
            return f;
        }

        protected static RadioButton Radio(string text, bool on)
            => new RadioButton { Text = text, Checked = on, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 4, 16, 2) };

        protected static DataGridView NewGrid(bool addRows)
        {
            var g = new DataGridView
            {
                AllowUserToAddRows = addRows, AllowUserToDeleteRows = addRows, AllowUserToResizeRows = false, RowHeadersVisible = addRows, RowHeadersWidth = 28,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, EditMode = DataGridViewEditMode.EditOnEnter, BorderStyle = BorderStyle.FixedSingle,
            };
            // Nhận giá trị ngay khi chọn, không đợi rời ô (bấm nút liền sau khi chọn)
            g.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (g.IsCurrentCellDirty && !(g.CurrentCell is DataGridViewTextBoxCell)) g.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            g.DataError += (s, e) => e.ThrowException = false;
            return g;
        }

        protected static DataGridViewTextBoxColumn TextColumn(string header, int weight, bool readOnly = false)
            => new DataGridViewTextBoxColumn { HeaderText = header, FillWeight = weight, ReadOnly = readOnly, SortMode = DataGridViewColumnSortMode.NotSortable };

        protected static string Cell(DataGridViewRow r, int i) => Convert.ToString(r.Cells[i].Value, CultureInfo.CurrentCulture)?.Trim() ?? string.Empty;

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (!SizeRestored) Width = Math.Min(TnFormKit.ScaleToFont(this, Width), Screen.FromControl(this).WorkingArea.Width);
            TnFormKit.FitHeight(this, _root);
        }

        /// <summary>Hỏi khi dự phòng cáp còn bằng 0 (Yan chốt 22/12/2026). True = tiếp tục với 0; false = quay lại nhập.</summary>
        public static bool ConfirmZeroAllowance(IWin32Window owner, IReadOnlyList<string> zero)
        {
            using (var f = new ZeroAllowanceDialog(zero)) return f.ShowDialog(owner) == DialogResult.OK;
        }

        private sealed class ZeroAllowanceDialog : YTFormBase
        {
            public ZeroAllowanceDialog(IReadOnlyList<string> zero)
            {
                Text = "Chưa nhập dự phòng cáp";
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MinimizeBox = MaximizeBox = false;
                AutoSize = true;
                AutoSizeMode = AutoSizeMode.GrowAndShrink;
                Padding = new Padding(14);
                // Không dùng Dock = Top: form tự co theo nội dung nên nội dung phải có bề rộng riêng
                var t = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Location = new Point(14, 14) };
                t.Controls.Add(new Label
                {
                    AutoSize = true, MaximumSize = new Size(420, 0), Margin = new Padding(0, 0, 0, 10),
                    Text = "Các mức sau đang bằng 0:\n  •  " + string.Join("\n  •  ", zero)
                           + "\n\nChiều dài cáp sẽ thiếu phần này. Bảng kết quả sẽ ghi rõ là chưa tính dự phòng.",
                }, 0, 0);
                var enter = new GlassButton { Text = "Nhập dự phòng", DialogResult = DialogResult.Cancel, Kind = GlassButtonKind.Primary };
                var go = new GlassButton { Text = "Tiếp tục với 0", DialogResult = DialogResult.OK };
                var buttons = Row(enter, go);
                buttons.Dock = DockStyle.None;
                buttons.Anchor = AnchorStyles.Right;
                t.Controls.Add(buttons, 0, 1);
                Controls.Add(t);
                AcceptButton = enter;
                CancelButton = enter;
            }
        }
    }

    /// <summary>Hỏi nơi lưu rồi ghi Excel có thanh tiến trình.</summary>
    internal static class CdExcelDialog
    {
        public static bool Save(IWin32Window owner, string fileName, Func<XlsxWorkbook> build, string summary)
        {
            using (var dlg = new SaveFileDialog { Filter = "Excel (*.xlsx)|*.xlsx", DefaultExt = "xlsx", AddExtension = true, OverwritePrompt = true, FileName = fileName })
                return dlg.ShowDialog(owner) == DialogResult.OK && ExcelExport.SaveWithProgress(owner, dlg.FileName, build, summary);
        }

        /// <summary>Chọn và đọc sheet đầu của tệp Excel; null khi hủy hoặc lỗi (đã báo).</summary>
        public static List<List<string>>? Open(IWin32Window owner)
        {
            using (var dlg = new OpenFileDialog { Filter = "Excel (*.xlsx)|*.xlsx" })
            {
                if (dlg.ShowDialog(owner) != DialogResult.OK) return null;
                try
                {
                    return XlsxReader.ReadSheet(dlg.FileName);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is System.Xml.XmlException)
                {
                    MessageBox.Show(owner, "Không đọc được tệp: " + ex.Message, "YFaster", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return null;
                }
            }
        }
    }
}
