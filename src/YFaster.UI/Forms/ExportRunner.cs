using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace YFaster.UI.Forms
{
    /// <summary>Một bước tiến độ báo về hộp tiến trình.</summary>
    public sealed class ExportProgress
    {
        public ExportProgress(int percent, string message, string? detail = null)
        {
            Percent = Math.Max(0, Math.Min(100, percent));
            Message = message ?? string.Empty;
            Detail = detail;
        }

        /// <summary>0–100.</summary>
        public int Percent { get; }
        /// <summary>Dòng chính, ví dụ "Đang ghi sheet Tọa độ cọc · Tuyến N3".</summary>
        public string Message { get; }
        /// <summary>Dòng phụ, ví dụ "Sheet 3/5 · 812/1.304 dòng". Null = giữ nguyên.</summary>
        public string? Detail { get; }
    }

    /// <summary>
    /// Chạy một lệnh xuất tệp (Excel, CSV...) ở luồng nền theo quy ước chung (Yan 2026-12-17):
    /// hộp tiến trình không khóa màn hình, có nút Hủy; xong thì báo kết quả và hỏi mở tệp / mở thư mục.
    /// </summary>
    /// <remarks>
    /// <para><b>Luồng nền không được chạm vào CSDL AutoCAD</b> (Database, Transaction, Editor). Đọc hết dữ liệu bản vẽ
    /// ở luồng chính trước, chỉ đưa dữ liệu thuần (DTO, XlsxWorkbook đã dựng) vào <c>work</c>.</para>
    /// <para><c>work</c> ghi vào đường dẫn tạm cùng thư mục; chạy xong mới chép đè tệp đích, nên tệp cũ không hỏng khi hủy
    /// hoặc lỗi, và nếu tệp đích đang mở trong Excel thì người dùng được hỏi Thử lại.</para>
    /// </remarks>
    public static class ExportRunner
    {
        /// <param name="owner">Cửa sổ cha (form đang mở hoặc cửa sổ AutoCAD). Null được.</param>
        /// <param name="title">Tiêu đề, ví dụ "Xuất bảng thống kê ra Excel".</param>
        /// <param name="outputPath">Tệp đích.</param>
        /// <param name="work">Ghi tệp vào đường dẫn tạm (tham số 1), báo tiến độ, kiểm tra hủy;
        /// trả về mô tả kết quả ngắn, ví dụ "5 sheet, 1.304 dòng".</param>
        /// <param name="completed">Gọi ở luồng giao diện khi xuất xong thành công (đường dẫn tệp đích). Null được.</param>
        public static void Run(IWin32Window? owner, string title, string outputPath,
                               Func<string, IProgress<ExportProgress>, CancellationToken, string> work,
                               Action<string>? completed = null)
        {
            if (string.IsNullOrWhiteSpace(outputPath)) throw new ArgumentException("Thiếu đường dẫn tệp.", nameof(outputPath));
            if (work == null) throw new ArgumentNullException(nameof(work));

            string fullPath = Path.GetFullPath(outputPath);
            string dir = Path.GetDirectoryName(fullPath) ?? Path.GetTempPath();
            string temp = Path.Combine(dir, "~yt_" + Guid.NewGuid().ToString("N").Substring(0, 8) + Path.GetExtension(fullPath));

            var cts = new CancellationTokenSource();
            var progressForm = new ExportProgressForm(title, Path.GetFileName(fullPath), cts);
            progressForm.Show(owner); // không modal
            progressForm.Refresh();

            // Không dựa vào SynchronizationContext hiện hành: trong ngữ cảnh lệnh AutoCAD (ExecuteInCommandContextAsync)
            // nó có thể không phải của WinForms. Mọi cập nhật giao diện đi qua BeginInvoke của chính hộp tiến trình.
            var progress = new FormProgress(progressForm);
            var sw = Stopwatch.StartNew();

            Task.Run(() => work(temp, progress, cts.Token), cts.Token).ContinueWith(t =>
            {
                if (progressForm.IsDisposed || !progressForm.IsHandleCreated)
                {
                    // Cửa sổ cha đóng khi đang ghi (không phải người dùng bấm Hủy): vẫn đưa tệp vào chỗ, không để sót tệp tạm
                    bool ok = t.Status == TaskStatus.RanToCompletion && !cts.IsCancellationRequested;
                    cts.Dispose();
                    try
                    {
                        if (ok) File.Copy(temp, fullPath, overwrite: true);
                        TryDelete(temp);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        MessageBox.Show("Không ghi được " + fullPath + ".\nBản vừa xuất còn ở " + temp + ".\n\n" + ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    return;
                }
                progressForm.BeginInvoke((Action)(() => Complete(t, owner, title, temp, fullPath, sw, progressForm, cts, completed)));
            }, TaskScheduler.Default);
        }

        private static void Complete(Task<string> t, IWin32Window? owner, string title, string temp, string fullPath,
                                     Stopwatch sw, ExportProgressForm progressForm, CancellationTokenSource cts, Action<string>? completed)
        {
            sw.Stop();
            progressForm.Finish();
            cts.Dispose();

            if (t.IsCanceled || (t.IsFaulted && t.Exception?.GetBaseException() is OperationCanceledException))
            {
                TryDelete(temp);
                return;
            }
            if (t.IsFaulted)
            {
                TryDelete(temp);
                var ex = t.Exception?.GetBaseException();
                MessageBox.Show(owner, "Không xuất được tệp:\n" + (ex?.Message ?? "lỗi không rõ"), title,
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!MoveIntoPlace(owner, title, temp, fullPath)) return;

            var done = new ExportDoneForm(title, fullPath, t.Result, sw.Elapsed);
            done.Show(owner);
            completed?.Invoke(fullPath);
        }

        /// <summary>IProgress chuyển từng báo cáo về luồng giao diện của hộp tiến trình.</summary>
        private sealed class FormProgress : IProgress<ExportProgress>
        {
            private readonly ExportProgressForm _form;
            public FormProgress(ExportProgressForm form) { _form = form; }

            public void Report(ExportProgress value)
            {
                if (_form.IsDisposed || !_form.IsHandleCreated) return;
                try { _form.BeginInvoke((Action)(() => _form.Report(value))); }
                catch (InvalidOperationException) { } // form vừa đóng
            }
        }

        /// <summary>Chép tệp tạm đè tệp đích; tệp đích đang bị khóa (mở trong Excel) thì hỏi Thử lại.</summary>
        private static bool MoveIntoPlace(IWin32Window? owner, string title, string temp, string target)
        {
            while (true)
            {
                try
                {
                    File.Copy(temp, target, overwrite: true);
                    TryDelete(temp);
                    return true;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    var answer = MessageBox.Show(owner,
                        "Không ghi được " + Path.GetFileName(target) + " (tệp đang mở trong Excel?).\n" +
                        "Đóng tệp rồi bấm Thử lại.\n\n" + ex.Message, title,
                        MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning);
                    if (answer != DialogResult.Retry)
                    {
                        TryDelete(temp);
                        return false;
                    }
                }
            }
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>Mở tệp bằng chương trình mặc định (Excel).</summary>
        internal static void OpenFile(string path) =>
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });

        /// <summary>Mở Explorer và chọn sẵn tệp.</summary>
        internal static void OpenFolder(string path) =>
            Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true });
    }

    /// <summary>
    /// Xuất một <see cref="XlsxWorkbook"/> theo quy ước chung: dựng workbook ở luồng gọi (được đọc dữ liệu đã lấy từ bản vẽ),
    /// ghi tệp ở luồng nền qua <see cref="ExportRunner"/> (tiến trình, Hủy, báo xong, hỏi mở tệp).
    /// </summary>
    public static class ExcelExport
    {
        /// <returns>true nếu đã bắt đầu ghi; false nếu dựng workbook lỗi (đã báo bằng hộp thoại).</returns>
        public static bool SaveWithProgress(IWin32Window? owner, string path, Func<YFaster.Core.Export.XlsxWorkbook> build,
                                            string? summary = null, string title = "Xuất Excel", Action<string>? completed = null)
        {
            if (build == null) throw new ArgumentNullException(nameof(build));
            YFaster.Core.Export.XlsxWorkbook wb;
            try
            {
                wb = build();
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is NotSupportedException)
            {
                MessageBox.Show(owner, "Không tạo được bảng Excel:\n" + ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (string.IsNullOrWhiteSpace(summary))
            {
                int rows = 0;
                foreach (var sh in wb.Sheets) rows += sh.Rows.Count;
                summary = wb.Sheets.Count + " sheet, " + rows.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("vi-VN")) + " dòng";
            }
            string text = summary!;
            try
            {
                ExportRunner.Run(owner, title, path, (temp, progress, ct) =>
                {
                    progress.Report(new ExportProgress(40, "Đang ghi " + Path.GetFileName(path) + "…", text));
                    ct.ThrowIfCancellationRequested();
                    wb.Save(temp);
                    return text;
                }, completed);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
            {
                MessageBox.Show(owner, "Đường dẫn tệp không hợp lệ:\n" + ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            return true;
        }
    }
}
