using System.Collections.Generic;

namespace YFaster.Core
{
    /// <summary>
    /// Quy tắc đặt tên lệnh để gõ được ngay khi bộ gõ tiếng Việt (Unikey/EVKey, kiểu Telex hoặc VNI) đang bật.
    /// Ví dụ: "YF" bị Telex đổi thành "Ỳ" (F = dấu huyền), người dùng phải tắt bộ gõ hoặc gõ lại -> mất thời gian.
    /// Vì vậy mọi lệnh dùng tiền tố "YT_" và tránh các tổ hợp phím sinh dấu.
    /// </summary>
    public static class CommandNameRules
    {
        public const string Prefix = "YT_";

        private const string Vowels = "AEIOUY";
        // Telex: S sắc, F huyền, R hỏi, X ngã, J nặng (tác dụng khi đứng sau nguyên âm trong cùng một từ).
        private const string TelexToneKeys = "SFRXJ";

        /// <summary>Trả về danh sách vi phạm (rỗng = hợp lệ).</summary>
        public static IReadOnlyList<string> Check(string name)
        {
            var issues = new List<string>();
            if (string.IsNullOrEmpty(name)) { issues.Add("Tên lệnh rỗng."); return issues; }

            string upper = name.ToUpperInvariant();
            if (!upper.StartsWith(Prefix)) issues.Add("Phải bắt đầu bằng \"" + Prefix + "\".");

            foreach (char c in upper)
            {
                if (!((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_'))
                {
                    issues.Add("Ký tự không hợp lệ '" + c + "' (chỉ dùng A-Z, 0-9, _).");
                    break;
                }
            }

            // Bộ gõ coi dấu "_" là ranh giới từ -> kiểm tra từng đoạn.
            foreach (string seg in upper.Split('_'))
            {
                if (seg.Length == 0) continue;
                if (seg.IndexOf('W') >= 0) issues.Add("Đoạn \"" + seg + "\" chứa W (Telex đổi thành Ư/Ơ/Ă).");

                for (int i = 1; i < seg.Length; i++)
                {
                    char a = seg[i - 1], b = seg[i];
                    if (a == b && (a == 'A' || a == 'E' || a == 'O' || a == 'D'))
                        issues.Add("Đoạn \"" + seg + "\" chứa \"" + a + b + "\" (Telex đổi thành Â/Ê/Ô/Đ).");
                }

                bool seenVowel = false;
                foreach (char c in seg)
                {
                    if (seenVowel && TelexToneKeys.IndexOf(c) >= 0)
                    {
                        issues.Add("Đoạn \"" + seg + "\": '" + c + "' sau nguyên âm bị Telex hiểu là phím dấu.");
                        break;
                    }
                    if (seenVowel && c >= '1' && c <= '9')
                    {
                        issues.Add("Đoạn \"" + seg + "\": số '" + c + "' sau nguyên âm bị VNI hiểu là phím dấu.");
                        break;
                    }
                    if (Vowels.IndexOf(c) >= 0) seenVowel = true;
                }
            }
            return issues;
        }

        public static bool IsValid(string name) => Check(name).Count == 0;
    }
}
