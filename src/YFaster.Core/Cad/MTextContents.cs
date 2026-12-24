using System;
using System.Text;

namespace YFaster.Core.Cad
{
    /// <summary>Xử lý chữ khi đọc/ghi TEXT, MTEXT và khi khứ hồi qua Excel.</summary>
    public static class MTextContents
    {
        /// <summary>Đưa mọi kiểu xuống dòng về "\n" (AutoCAD trả "\r\n", Excel trả "\n").</summary>
        public static string NormalizeNewLines(string? value) =>
            (value ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');

        /// <summary>Hai chuỗi giống nhau nếu chỉ khác kiểu xuống dòng.</summary>
        public static bool SameText(string? a, string? b) =>
            string.Equals(NormalizeNewLines(a), NormalizeNewLines(b), StringComparison.Ordinal);

        /// <summary>Chữ thường → nội dung MText: thoát \ { }, xuống dòng → \P.</summary>
        public static string Escape(string? value) =>
            NormalizeNewLines(value).Replace("\\", "\\\\").Replace("{", "\\{").Replace("}", "\\}").Replace("\n", "\\P");

        /// <summary>
        /// Thay phần chữ của nội dung MText, giữ các mã định dạng bọc ngoài (font, cao, màu, gạch chân, căn đoạn...).
        /// Trả null nếu định dạng thay đổi giữa chữ: thay chữ sẽ làm mất định dạng nên phải sửa tay.
        /// </summary>
        public static string? ReplaceText(string? contents, string? newText)
        {
            string s = contents ?? string.Empty;
            var prefix = new StringBuilder();
            int i = 0, braces = 0;
            while (i < s.Length)
            {
                if (s[i] == '{') { braces++; prefix.Append('{'); i++; continue; }
                int len = FormatCodeLength(s, i);
                if (len <= 0) break;
                prefix.Append(s, i, len);
                i += len;
            }

            // Phần chữ: chỉ được có ký tự thường và mã thoát; gặp ngoặc đóng hoặc mã tắt định dạng thì sang phần đuôi
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '}') break;
                if (c == '{') return null;
                if (c != '\\') { i++; continue; }
                if (i + 1 >= s.Length) return null;
                char n = s[i + 1];
                if (n == 'l' || n == 'o' || n == 'k') break;
                if (n == 'P' || n == '\\' || n == '{' || n == '}' || n == '~') { i += 2; continue; }
                if (n == 'U' && i + 2 < s.Length && s[i + 2] == '+') { i += 3; continue; }
                return null;
            }

            int tail = i;
            while (i < s.Length)
            {
                if (s[i] == '}') { if (--braces < 0) return null; i++; continue; }
                if (s[i] == '\\' && i + 1 < s.Length && (s[i + 1] == 'l' || s[i + 1] == 'o' || s[i + 1] == 'k')) { i += 2; continue; }
                return null;
            }
            if (braces != 0) return null;
            return prefix + Escape(newText) + s.Substring(tail);
        }

        /// <summary>Độ dài mã định dạng tại vị trí i, 0 nếu không phải mã định dạng.</summary>
        private static int FormatCodeLength(string s, int i)
        {
            if (s[i] != '\\' || i + 1 >= s.Length) return 0;
            char n = s[i + 1];
            if (n == 'L' || n == 'O' || n == 'K') return 2;
            if ("fFHCcWQTAp".IndexOf(n) < 0) return 0;
            int end = s.IndexOf(';', i + 2);
            return end < 0 ? 0 : end - i + 1;
        }
    }
}
