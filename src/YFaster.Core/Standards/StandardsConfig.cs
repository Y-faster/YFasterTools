using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace YFaster.Core.Standards
{
    public enum VerificationStatus
    {
        /// <summary>Chưa đối chiếu với toàn văn tiêu chuẩn: chỉ dùng để thử, kết quả phải ghi cảnh báo.</summary>
        ChuaDoiChieu = 0,
        /// <summary>Đã đối chiếu toàn văn, ghi người và ngày đối chiếu.</summary>
        DaDoiChieu = 1,
    }

    [Description("Một ngưỡng tiêu chuẩn (độ dốc tối thiểu, độ sâu chôn ống...).")]
    public sealed class StandardThreshold
    {
        [Description("Mã duy nhất, dạng <module>.<ten>, ví dụ tn.doc_toi_thieu_d300.")] public string Id { get; set; } = string.Empty;
        [Description("Mô tả ngắn bằng tiếng Việt.")] public string Description { get; set; } = string.Empty;
        [Description("Giá trị; null = chưa nhập (lệnh dùng ngưỡng này sẽ báo thiếu).")] public double? Value { get; set; }
        [Description("Đơn vị: m, mm, %, ‰, m/s...")] public string Unit { get; set; } = string.Empty;
        [Description("Số hiệu văn bản, ví dụ TCVN 7957:2023.")] public string Standard { get; set; } = string.Empty;
        [Description("Điều, khoản, bảng.")] public string Clause { get; set; } = string.Empty;
        public VerificationStatus Status { get; set; } = VerificationStatus.ChuaDoiChieu;
        [Description("Người và ngày đối chiếu, khi Status = DaDoiChieu.")] public string? VerifiedBy { get; set; }
        public string? Note { get; set; }
    }

    public sealed class StandardsFile
    {
        public string SchemaVersion { get; set; } = "1";
        public List<StandardThreshold> Items { get; set; } = new List<StandardThreshold>();
    }

    /// <summary>Lỗi tra ngưỡng: thông điệp nêu mã, văn bản, điều khoản để người dùng tự bổ sung.</summary>
    public sealed class StandardsException : Exception
    {
        public StandardsException(string message) : base(message) { }
    }

    /// <summary>
    /// Bộ ngưỡng tiêu chuẩn đọc từ JSON. HỢP ĐỒNG — agent Lập trình Core hiện thực.
    /// File mặc định đi kèm bundle: Contents/Resources/standards.vi.json.
    /// File ghi đè của người dùng (tùy chọn): %APPDATA%\YFaster\standards.json — mục cùng Id thay thế mục mặc định,
    /// mục mới được thêm vào.
    /// </summary>
    public sealed class StandardsConfig
    {
        public IReadOnlyList<StandardThreshold> Items => throw new NotImplementedException();

        /// <summary>Đọc từ chuỗi JSON (định dạng <see cref="StandardsFile"/>).</summary>
        public static StandardsConfig Parse(string json) => throw new NotImplementedException();

        /// <summary>Gộp: mục của overlay thay mục cùng Id (không phân biệt hoa thường) của baseConfig, giữ thứ tự gốc, mục mới nối cuối.</summary>
        public static StandardsConfig Merge(StandardsConfig baseConfig, StandardsConfig overlay) => throw new NotImplementedException();

        /// <summary>Đọc file mặc định (bắt buộc tồn tại) và file ghi đè (bỏ qua nếu null hoặc không tồn tại).</summary>
        public static StandardsConfig LoadFiles(string defaultPath, string? overridePath) => throw new NotImplementedException();

        public bool TryGet(string id, out StandardThreshold threshold) => throw new NotImplementedException();

        /// <summary>
        /// Trả giá trị ngưỡng. Ném <see cref="StandardsException"/> nếu không có mã, hoặc Value = null
        /// (thông điệp nêu Id, Standard, Clause). Nếu Status = ChuaDoiChieu, thêm cảnh báo vào warnings (nếu khác null).
        /// </summary>
        public double GetValue(string id, ICollection<string>? warnings = null) => throw new NotImplementedException();

        /// <summary>Kiểm tra file: Id rỗng/trùng, thiếu Standard, thiếu Unit, DaDoiChieu mà thiếu VerifiedBy hoặc Value. Rỗng = hợp lệ.</summary>
        public IReadOnlyList<string> Validate() => throw new NotImplementedException();
    }
}
