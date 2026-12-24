using System.Collections.Generic;
using System.ComponentModel;
using YFaster.Core.Geometry;

namespace YFaster.Core.CapDien
{
    [Description("Loại cáp gán cho một đường hoặc một layer.")]
    public sealed class CableSpec
    {
        [Description("Loại cáp, ví dụ \"Cu/XLPE/PVC/DSTA/PVC\".")] public string CableType { get; set; } = string.Empty;
        [Description("Tiết diện, ví dụ \"4x16\".")] public string Section { get; set; } = string.Empty;
        [Description("Số sợi cáp đi song song trên một đường vẽ (m trong công thức), từ 1.")] public int Strands { get; set; } = 1;
        [Description("Ống luồn, ví dụ \"HDPE D65/50\". Rỗng = không luồn ống.")] public string Conduit { get; set; } = string.Empty;

        public bool IsEmpty => string.IsNullOrWhiteSpace(CableType) && string.IsNullOrWhiteSpace(Section);

        /// <summary>Hai khai báo giống nhau (bỏ hoa thường, khoảng trắng đầu cuối).</summary>
        public bool Same(CableSpec? o)
            => o != null && Eq(CableType, o.CableType) && Eq(Section, o.Section) && Strands == o.Strands && Eq(Conduit, o.Conduit);

        private static bool Eq(string? a, string? b) => string.Equals((a ?? string.Empty).Trim(), (b ?? string.Empty).Trim(), System.StringComparison.OrdinalIgnoreCase);
    }

    [Description("Loại cáp của mọi đường trên một layer.")]
    public sealed class CableLayerSpec
    {
        public string Layer { get; set; } = string.Empty;
        public CableSpec Spec { get; set; } = new CableSpec();
    }

    [Description("Tham số YT_CD_CAP: chiều dài cáp có dự phòng, tổng hợp theo loại và tiết diện.")]
    public sealed class CableInput
    {
        [Description("Handle các đường cần tính. Rỗng = mọi đường trong Model Space có loại cáp (gán riêng hoặc theo layer).")] public List<string> Handles { get; set; } = new List<string>();
        [Description("Loại cáp theo layer. Loại gán riêng cho từng đường (YT_CD_GANCAP) được ưu tiên.")] public List<CableLayerSpec> Layers { get; set; } = new List<CableLayerSpec>();
        [Description("Dự phòng theo chiều dài (%), k trong công thức.")] public double AllowancePercent { get; set; }
        [Description("Chiều dài cáp lên hoặc xuống tại một cột (m).")] public double DropAtPole { get; set; }
        [Description("Chiều dài cáp lên hoặc xuống tại một tủ (m).")] public double DropAtCabinet { get; set; }
        [Description("Dung sai (m): đường cáp cách điểm chèn cột, tủ không quá giá trị này thì coi là nối vào.")] public double Tolerance { get; set; } = 0.5;
        [Description("Các layer vẽ hào cáp. Chiều dài hào lấy từ đường trên các layer này, không suy ra từ cáp.")] public List<string> TrenchLayers { get; set; } = new List<string>();
        [Description("Khai báo thiết bị bổ sung (block nào là cột, tủ). Bảng khai báo đã lưu trên máy luôn được dùng.")] public List<CdDevice> Devices { get; set; } = new List<CdDevice>();
        [Description("Đường dẫn .xlsx để ghi kết quả. Rỗng = không ghi.")] public string? ExcelPath { get; set; }
    }

    /// <summary>Một đường vẽ đọc từ bản vẽ, đã chia cung thành đoạn thẳng.</summary>
    public sealed class CablePath
    {
        public string Handle { get; set; } = string.Empty;
        public string Layer { get; set; } = string.Empty;
        public List<Pt2> Points { get; set; } = new List<Pt2>();
        /// <summary>Chiều dài thật của đường (m), 3D nếu là 3D polyline.</summary>
        public double Length { get; set; }
        /// <summary>Loại cáp gán riêng cho đường; null = theo layer.</summary>
        public CableSpec? Spec { get; set; }
    }

    /// <summary>Cột hoặc tủ mà cáp nối vào.</summary>
    public sealed class CableNode
    {
        public string Name { get; set; } = string.Empty;
        public CdKind Kind { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
    }

    [Description("Một đường cáp.")]
    public sealed class CableRow
    {
        public string Handle { get; set; } = string.Empty;
        public string Layer { get; set; } = string.Empty;
        public CableSpec Spec { get; set; } = new CableSpec();
        [Description("Cột hoặc tủ ở đầu đường. Rỗng = đầu hở.")] public string StartNode { get; set; } = string.Empty;
        [Description("Cột hoặc tủ ở cuối đường. Rỗng = đầu hở.")] public string EndNode { get; set; } = string.Empty;
        [Description("Số lần cáp đi qua cột, tủ ở giữa đường.")] public int PassCount { get; set; }
        [Description("Chiều dài đường vẽ (m).")] public double Length { get; set; }
        [Description("Tổng chiều dài lên, xuống cột và tủ của một sợi (m).")] public double Drop { get; set; }
        [Description("Chiều dài cáp có dự phòng, gồm mọi sợi (m).")] public double Total { get; set; }
        public string Note { get; set; } = string.Empty;
        public double MidX { get; set; }
        public double MidY { get; set; }
    }

    [Description("Đường không cộng vào tổng: chồng khít hoặc chưa gán loại cáp.")]
    public sealed class CableIssue
    {
        public string Handle { get; set; } = string.Empty;
        public string Layer { get; set; } = string.Empty;
        public double Length { get; set; }
        public string Reason { get; set; } = string.Empty;
        public double MidX { get; set; }
        public double MidY { get; set; }
    }

    [Description("Tổng theo loại cáp và tiết diện, hoặc theo ống luồn.")]
    public sealed class CableSum
    {
        public string Name { get; set; } = string.Empty;
        public string Section { get; set; } = string.Empty;
        [Description("Số đường vẽ.")] public int Count { get; set; }
        [Description("Chiều dài đường vẽ (m).")] public double Length { get; set; }
        [Description("Chiều dài cáp có dự phòng (m).")] public double Total { get; set; }
    }

    [Description("Kết quả YT_CD_CAP.")]
    public sealed class CableResult
    {
        public List<CableRow> Cables { get; set; } = new List<CableRow>();
        public List<CableIssue> Excluded { get; set; } = new List<CableIssue>();
        public List<CableSum> CableSummary { get; set; } = new List<CableSum>();
        [Description("Chiều dài tuyến ống luồn theo loại, bằng chiều dài đường vẽ, không nhân số sợi.")] public List<CableSum> ConduitSummary { get; set; } = new List<CableSum>();
        [Description("Chiều dài hào cáp theo layer.")] public List<CableSum> TrenchSummary { get; set; } = new List<CableSum>();
        public double TotalLength { get; set; }
        public double TotalTrench { get; set; }
        [Description("Số đầu cáp hở.")] public int OpenEnds { get; set; }
        [Description("Cảnh báo cần người dùng xem, ví dụ dự phòng đang để 0.")] public List<string> Warnings { get; set; } = new List<string>();
        public List<string> Notes { get; set; } = new List<string>();
        public double AllowancePercent { get; set; }
        public double DropAtPole { get; set; }
        public double DropAtCabinet { get; set; }
        public string ExcelPath { get; set; } = string.Empty;
    }

    [Description("Tham số YT_CD_GANCAP: gán loại cáp cho từng đường.")]
    public sealed class CableAssignInput
    {
        [Description("Handle các đường.")] public List<string> Handles { get; set; } = new List<string>();
        public CableSpec Spec { get; set; } = new CableSpec();
        [Description("True = xóa loại cáp gán riêng, đường trở lại theo layer.")] public bool Clear { get; set; }
    }

    [Description("Kết quả YT_CD_GANCAP.")]
    public sealed class CableAssignResult
    {
        public int Count { get; set; }
        [Description("Số đối tượng bị bỏ: không phải đường, hoặc nằm trên layer khóa.")] public int Skipped { get; set; }
    }
}
