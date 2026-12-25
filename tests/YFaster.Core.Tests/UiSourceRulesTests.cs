using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace YFaster.Core.Tests
{
    /// <summary>
    /// Quy tắc mã nguồn giao diện (review giao diện 24/12): form và control bộ môn lấy màu qua token
    /// (ThemeHelper.Fore/Muted/Ok/Warn/Danger, GlassTokens), không viết thẳng Color.Tên hay SystemColors,
    /// vì màu hệ thống/tên màu có thể ra chữ đen trên nền tối (từng gặp 1,27:1).
    /// </summary>
    public class UiSourceRulesTests
    {
        // Được phép: trong suốt, rỗng, trắng/đen tuyệt đối (thường cho chữ trên nền màu đã đo).
        private static readonly Regex NamedColor = new Regex(@"\bColor\.(?!FromArgb|FromName|FromKnownColor|Transparent|Empty|White\b|Black\b)[A-Z][A-Za-z]+\b");
        private static readonly Regex SystemColor = new Regex(@"\bSystemColors\.");

        private static string? UiRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Directory.Build.props"))) dir = dir.Parent;
            return dir == null ? null : Path.Combine(dir.FullName, "src", "YFaster.UI");
        }

        [Fact]
        public void FormsAndControls_UseTokens_NotNamedOrSystemColors()
        {
            var root = UiRoot();
            Assert.False(root == null || !Directory.Exists(root), "Không tìm thấy src/YFaster.UI từ " + AppContext.BaseDirectory);

            var offenders = new[] { "Forms", "Controls", "Cad" }
                .SelectMany(d => Directory.EnumerateFiles(Path.Combine(root!, d), "*.cs", SearchOption.AllDirectories))
                // Khung xem trước bản vẽ mô phỏng màu AutoCAD/ACI, không phải màu giao diện.
                .Where(f => !f.EndsWith("Preview.cs", StringComparison.OrdinalIgnoreCase))
                .SelectMany(f => File.ReadAllLines(f).Select((line, i) => new { f, line, n = i + 1 }))
                .Where(x => !x.line.TrimStart().StartsWith("//", StringComparison.Ordinal)
                            && (NamedColor.IsMatch(x.line) || SystemColor.IsMatch(x.line)))
                .Select(x => Path.GetFileName(x.f) + ":" + x.n + "  " + x.line.Trim())
                .ToList();

            Assert.True(offenders.Count == 0, "Dùng ThemeHelper.Fore/Muted/Ok/Warn/Danger hoặc GlassTokens thay cho:\n" + string.Join("\n", offenders));
        }

        /// <summary>
        /// Quy tắc Yan 17/12: hộp thoại YFaster không khóa bản vẽ. Mở form bằng UiHost.ShowModeless/Show/ShowReplacing,
        /// bảng kết quả bằng ResultDialogs.Show; ghi bản vẽ từ nút của form qua UiHost.RunInCommandContext.
        /// (Hộp thoại chọn tệp/thư mục của Windows vẫn modal: không bị kiểm.)
        /// </summary>
        [Fact]
        public void NoModalYFasterDialogs()
        {
            var ui = UiRoot();
            Assert.False(ui == null, "Không tìm thấy src");
            var src = Path.GetDirectoryName(ui!)!;
            var offenders = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar))
                .SelectMany(f => File.ReadAllLines(f).Select((line, i) => new { f, line, n = i + 1 }))
                .Where(x => !x.line.TrimStart().StartsWith("//", StringComparison.Ordinal) && x.line.Contains("ShowModalDialog("))
                .Select(x => Path.GetFileName(x.f) + ":" + x.n + "  " + x.line.Trim())
                .ToList();
            Assert.True(offenders.Count == 0, "Dùng UiHost.ShowModeless (không modal) thay cho:\n" + string.Join("\n", offenders));
        }
    }
}
