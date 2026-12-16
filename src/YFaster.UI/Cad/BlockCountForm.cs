using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core.Cad;

namespace YFaster.UI.Cad
{
    /// <summary>
    /// Kết quả YT_DEMBLOCK: bảng đếm block, đổi cách nhóm ngay trên form (lọc tên, nhóm theo layer, theo thuộc tính)
    /// mà không phải chọn lại đối tượng.
    /// </summary>
    public partial class BlockCountForm : YFaster.UI.Forms.YTFormBase
    {
        private const string NoAttribute = "(không nhóm)";
        private readonly IReadOnlyList<BlockInstance> _instances = new BlockInstance[0];
        private BlockCountResult _last = new BlockCountResult();

        /// <summary>Chỉ dùng cho Visual Studio Designer.</summary>
        public BlockCountForm()
        {
            InitializeComponent();
        }

        /// <param name="instances">Các block đã đọc từ bản vẽ.</param>
        /// <param name="subtitle">Phạm vi đã chọn, tên bản vẽ.</param>
        public BlockCountForm(IReadOnlyList<BlockInstance> instances, string subtitle) : this()
        {
            _instances = instances ?? new BlockInstance[0];
            lblSubtitle.Text = subtitle ?? string.Empty;
            lblStatus.Text = string.Empty;

            cboAttribute.Items.Add(NoAttribute);
            foreach (var t in BlockCounter.AttributeTags(_instances)) cboAttribute.Items.Add(t);
            cboAttribute.SelectedIndex = 0;
            cboAttribute.Enabled = cboAttribute.Items.Count > 1;
            Regroup();
        }

        /// <summary>Tùy chọn nhóm hiện tại trên form.</summary>
        public BlockCountOptions CurrentOptions => new BlockCountOptions
        {
            NameFilter = txtFilter.Text,
            GroupByLayer = chkByLayer.Checked,
            GroupByAttribute = cboAttribute.SelectedIndex > 0 ? cboAttribute.SelectedItem?.ToString() ?? string.Empty : string.Empty,
        };

        private void Regroup()
        {
            var opt = CurrentOptions;
            _last = BlockCounter.Group(_instances, opt);
            var headers = Headers(opt);
            var rows = _last.Groups.Select(g => (IReadOnlyList<string>)Row(g, opt, CultureInfo.CurrentCulture)).ToList();
            resultGrid.SetData(headers, rows);
            lblFooter.Text = "Tổng: " + _last.Total.ToString("N0", CultureInfo.CurrentCulture) + " block, "
                             + _last.DistinctNames + " loại, " + _last.Groups.Count + " dòng.";
        }

        private static List<string> Headers(BlockCountOptions opt)
        {
            var h = new List<string> { "Tên block" };
            if (opt.GroupByLayer) h.Add("Layer");
            if (!string.IsNullOrEmpty(opt.GroupByAttribute)) h.Add(opt.GroupByAttribute);
            h.Add("Số lượng");
            return h;
        }

        private static List<string> Row(BlockCountGroup g, BlockCountOptions opt, CultureInfo culture)
        {
            var r = new List<string> { g.Name };
            if (opt.GroupByLayer) r.Add(g.Layer);
            if (!string.IsNullOrEmpty(opt.GroupByAttribute)) r.Add(g.AttributeValue);
            r.Add(g.Count.ToString(culture));
            return r;
        }

        private void Options_Changed(object? sender, EventArgs e) => Regroup();

        private void btnCopy_Click(object? sender, EventArgs e)
        {
            try
            {
                resultGrid.CopyToClipboard();
                lblStatus.Text = "Đã sao chép " + resultGrid.RowCount + " dòng. Dán (Ctrl+V) vào Excel.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Không sao chép được: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnExport_Click(object? sender, EventArgs e)
        {
            var opt = CurrentOptions;
            var headers = Headers(opt);
            // Số lượng ghi dạng số (văn hóa bất biến) để Excel cộng được
            var rows = _last.Groups.Select(g => (IReadOnlyList<string>)Row(g, opt, CultureInfo.InvariantCulture)).ToList();
            var totalRow = new List<string>(Enumerable.Repeat(string.Empty, headers.Count));
            totalRow[0] = "TỔNG CỘNG";
            totalRow[headers.Count - 1] = _last.Total.ToString(CultureInfo.InvariantCulture);
            rows.Add(totalRow);
            string? path = CadUi.SaveTable(this, "Thống kê block", "Thống kê block", headers, rows,
                                           new HashSet<int> { headers.Count - 1 }, new[] { "THỐNG KÊ BLOCK", lblSubtitle.Text });
            if (path != null) lblStatus.Text = "Đã lưu: " + path;
        }

        private void btnClose_Click(object? sender, EventArgs e) => Close();
    }
}
