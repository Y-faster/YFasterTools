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

            // Progress<T> tạo ở luồng giao diện nên Report từ luồng nền được chuyển về luồng giao diện.
            var progress = new Progress<ExportProgress>(progressForm.Report);
            var ui = TaskScheduler.FromCurrentSynchronizationContext();
            var sw = Stopwatch.StartNew();

            Task.Run(() => work(temp, progress, cts.Token), cts.Token).ContinueWith(t =>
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
            }, CancellationToken.None, TaskContinuationOptions.None, ui);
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
}
