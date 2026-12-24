using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core.GiaoThong;

namespace YFaster.UI.Forms
{
    /// <summary>
    /// Kết quả rải cọc từng tuyến (không modal): đạt / thiếu cọc / bỏ, số cọc, số Sample Line tạo và không tạo được, ghi chú.
    /// Tuyến lỗi đứng đầu. Nút mở tệp nhật ký chẩn đoán (gửi cho người phát triển khi Civil 3D từ chối tạo Sample Line).
    /// </summary>
    public sealed class StakeoutReportForm : GtFormBase
    {
        public const string StatusOk = "Đạt";
        public const string StatusPartial = "Thiếu cọc";
        public const string StatusNone = "Không tạo được";
        public const string StatusSkipped = "Bỏ qua";

        /// <summary>Chỉ dùng cho Visual Studio Designer.</summary>
        public StakeoutReportForm()
            : this(new StakeoutBatchResult(), new List<string>(), null)
        {
        }

        /// <param name="result">Kết quả lệnh.</param>
        /// <param name="targets">Các tuyến đã yêu cầu rải (để hiện cả tuyến bị bỏ).</param>
        /// <param name="logPath">Tệp nhật ký chẩn đoán (null = không có).</param>
        public StakeoutReportForm(StakeoutBatchResult result, IReadOnlyList<string> targets, string? logPath)
        {
            result ??= new StakeoutBatchResult();
            Text = "Kết quả rải cọc";
            const int W = 860, M = 12;
            var rows = Rows(result, targets ?? new List<string>());
            int ok = rows.Count(r => r.Status == StatusOk);

            var title = new Label
            {
                Text = ok + "/" + rows.Count + " tuyến đạt · " + result.StakeCount + " cọc · tạo " + result.CreatedCount + " Sample Line",
                AutoSize = true, Font = new Font(Font.FontFamily, 11F, FontStyle.Bold), Location = new Point(M, M),
            };
            Controls.Add(title);

            var grid = new DataGridView
            {
                Location = new Point(M, M + 30), Size = new Size(W - (2 * M), 380), ReadOnly = true, AllowUserToAddRows = false,
                AllowUserToDeleteRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            };
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tuyến", FillWeight = 16 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Kết quả", FillWeight = 13 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cọc", FillWeight = 7 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Đã tạo", FillWeight = 8 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Lỗi", FillWeight = 7 });
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Ghi chú", FillWeight = 49, DefaultCellStyle = { WrapMode = DataGridViewTriState.True },
            });
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            foreach (var r in rows)
            {
                int i = grid.Rows.Add(r.Alignment, r.Status, r.Stakes, r.Created, r.Failed, r.Note);
                if (r.Status != StatusOk) grid.Rows[i].Cells[1].Style.ForeColor = r.Status == StatusPartial ? ThemeHelper.Warn : ThemeHelper.Danger;
            }
            Controls.Add(grid);
            Shown += (s, e) => grid.ClearSelection();

            int y = grid.Bottom + 10;
            var other = result.Notes.Where(n => !rows.Any(r => n.Contains("\"" + r.Alignment + "\""))).ToList();
            if (other.Count > 0)
            {
                Controls.Add(new Label { Text = string.Join(Environment.NewLine, other.Take(4)), Location = new Point(M, y), Size = new Size(W - (2 * M), 48), Tag = "muted" });
                y += 52;
            }
            var btnLog = Btn("Mở tệp nhật ký", 130);
            btnLog.Location = new Point(M, y);
            btnLog.Enabled = !string.IsNullOrEmpty(logPath);
            btnLog.Click += (s, e) =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(logPath!) { UseShellExecute = true }); }
                catch (Exception ex) { SetStatus("Không mở được tệp: " + ex.Message, true); }
            };
            Controls.Add(btnLog);
            StatusLabel.Location = new Point(M + 140, y + 6);
            StatusLabel.Size = new Size(W - (2 * M) - 240, 24);
            StatusLabel.Text = string.IsNullOrEmpty(logPath) ? string.Empty : logPath;
            StatusLabel.Tag = "muted";
            Controls.Add(StatusLabel);
            var btnClose = Btn("Đóng", 90);
            btnClose.Location = new Point(W - M - 90, y);
            btnClose.Click += (s, e) => Close();
            Controls.Add(btnClose);
            CancelButton = btnClose;
            ClientSize = new Size(W, y + 28 + M);
        }

        /// <summary>Một dòng báo cáo.</summary>
        public sealed class Row
        {
            public string Alignment = string.Empty;
            public string Status = string.Empty;
            public int Stakes, Created, Failed;
            public string Note = string.Empty;
        }

        /// <summary>Dòng báo cáo theo tuyến, tuyến lỗi đứng đầu (thứ tự: không tạo được, bỏ qua, thiếu cọc, đạt).</summary>
        public static List<Row> Rows(StakeoutBatchResult result, IReadOnlyList<string> targets)
        {
            var list = new List<Row>();
            foreach (var a in result.Alignments)
            {
                string status = a.FailedCount == 0 ? StatusOk : a.CreatedCount == 0 ? StatusNone : StatusPartial;
                list.Add(new Row
                {
                    Alignment = a.AlignmentName, Status = status, Stakes = a.Stakes.Count, Created = a.CreatedCount, Failed = a.FailedCount,
                    Note = string.Join(" ", a.Notes),
                });
            }
            foreach (var t in targets.Where(t => !result.Alignments.Any(a => string.Equals(a.AlignmentName, t, StringComparison.OrdinalIgnoreCase))))
                list.Add(new Row
                {
                    Alignment = t, Status = StatusSkipped,
                    Note = string.Join(" ", result.Notes.Where(n => n.Contains("\"" + t + "\""))),
                });
            int Order(string s) => s == StatusNone ? 0 : s == StatusSkipped ? 1 : s == StatusPartial ? 2 : 3;
            return list.OrderBy(r => Order(r.Status)).ThenBy(r => r.Alignment, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
    }
}
