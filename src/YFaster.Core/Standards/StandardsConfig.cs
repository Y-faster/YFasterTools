using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using YFaster.Core.Json;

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
        private readonly List<StandardThreshold> _items;

        private StandardsConfig(List<StandardThreshold> items)
        {
            _items = items;
        }

        public IReadOnlyList<StandardThreshold> Items => _items;

        /// <summary>Đọc từ chuỗi JSON (định dạng <see cref="StandardsFile"/>).</summary>
        public static StandardsConfig Parse(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            var file = JsonDto.Deserialize<StandardsFile>(json)
                ?? throw new FormatException("File ngưỡng tiêu chuẩn rỗng (null).");
            // Phần tử null trong mảng items bị bỏ qua
            var items = (file.Items ?? new List<StandardThreshold>()).Where(i => i != null).ToList();
            return new StandardsConfig(items);
        }

        /// <summary>Gộp: mục của overlay thay mục cùng Id (không phân biệt hoa thường) của baseConfig, giữ thứ tự gốc, mục mới nối cuối.</summary>
        public static StandardsConfig Merge(StandardsConfig baseConfig, StandardsConfig overlay)
        {
            if (baseConfig == null) throw new ArgumentNullException(nameof(baseConfig));
            if (overlay == null) throw new ArgumentNullException(nameof(overlay));
            var result = new List<StandardThreshold>(baseConfig._items);
            foreach (var item in overlay._items)
            {
                int i = result.FindIndex(x => string.Equals(x.Id, item.Id, StringComparison.OrdinalIgnoreCase));
                if (i >= 0) result[i] = item;
                else result.Add(item);
            }
            return new StandardsConfig(result);
        }

        /// <summary>Đọc file mặc định (bắt buộc tồn tại) và file ghi đè (bỏ qua nếu null hoặc không tồn tại).</summary>
        public static StandardsConfig LoadFiles(string defaultPath, string? overridePath)
        {
            if (defaultPath == null) throw new ArgumentNullException(nameof(defaultPath));
            // File.ReadAllText với UTF8 tự bỏ BOM nếu có; thiếu file mặc định -> FileNotFoundException
            var config = Parse(File.ReadAllText(defaultPath, Encoding.UTF8));
            if (!string.IsNullOrWhiteSpace(overridePath) && File.Exists(overridePath))
                config = Merge(config, Parse(File.ReadAllText(overridePath, Encoding.UTF8)));
            return config;
        }

        public bool TryGet(string id, out StandardThreshold threshold)
        {
            if (id != null)
            {
                foreach (var item in _items)
                {
                    if (string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase))
                    {
                        threshold = item;
                        return true;
                    }
                }
            }
            threshold = null!;
            return false;
        }

        /// <summary>
        /// Trả giá trị ngưỡng. Ném <see cref="StandardsException"/> nếu không có mã, hoặc Value = null
        /// (thông điệp nêu Id, Standard, Clause). Nếu Status = ChuaDoiChieu, thêm cảnh báo vào warnings (nếu khác null).
        /// </summary>
        public double GetValue(string id, ICollection<string>? warnings = null)
        {
            if (!TryGet(id, out var t))
                throw new StandardsException("Không có ngưỡng " + id + " trong cấu hình tiêu chuẩn. Bổ sung trong standards.json.");
            if (t.Value == null)
                throw new StandardsException("Chưa nhập giá trị ngưỡng " + t.Id + " theo " + t.Standard + ", " + t.Clause + ". Bổ sung trong standards.json.");
            if (t.Status == VerificationStatus.ChuaDoiChieu && warnings != null)
                warnings.Add("Ngưỡng " + t.Id + " (" + t.Standard + " " + t.Clause + ") chưa đối chiếu toàn văn tiêu chuẩn.");
            return t.Value.Value;
        }

        /// <summary>Kiểm tra file: Id rỗng/trùng, thiếu Standard, thiếu Unit, DaDoiChieu mà thiếu VerifiedBy hoặc Value. Rỗng = hợp lệ.</summary>
        public IReadOnlyList<string> Validate()
        {
            var errors = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _items.Count; i++)
            {
                var t = _items[i];
                string label;
                if (string.IsNullOrWhiteSpace(t.Id))
                {
                    label = "Mục thứ " + (i + 1).ToString(CultureInfo.InvariantCulture);
                    errors.Add(label + ": thiếu Id.");
                }
                else
                {
                    label = "Ngưỡng " + t.Id;
                    if (!seen.Add(t.Id.Trim())) errors.Add(label + ": Id bị trùng.");
                }
                if (string.IsNullOrWhiteSpace(t.Standard)) errors.Add(label + ": thiếu Standard (số hiệu văn bản).");
                if (string.IsNullOrWhiteSpace(t.Unit)) errors.Add(label + ": thiếu Unit (đơn vị).");
                if (t.Status == VerificationStatus.DaDoiChieu)
                {
                    if (string.IsNullOrWhiteSpace(t.VerifiedBy)) errors.Add(label + ": đã đối chiếu nhưng thiếu VerifiedBy (người và ngày đối chiếu).");
                    if (t.Value == null) errors.Add(label + ": đã đối chiếu nhưng thiếu Value.");
                }
            }
            return errors;
        }
    }
}
