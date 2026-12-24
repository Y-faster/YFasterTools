using System.Collections.Generic;
using System.ComponentModel;

namespace YFaster.Core.CapDien
{
    /// <summary>Cách bố trí cột trên mặt cắt ngang.</summary>
    public enum PoleArrangement { BenTrai = 0, BenPhai = 1, HaiBenDoiXung = 2, HaiBenSoLe = 3, DaiPhanCach = 4 }

    /// <summary>Cách chia bước cột.</summary>
    public enum PoleSpacingMode
    {
        /// <summary>Bước cố định, báo chiều dài lẻ ở cuối đoạn.</summary>
        CoDinh = 0,
        /// <summary>Chia đều, bước thực không vượt bước nhập, có cột ở cả hai đầu đoạn.</summary>
        ChiaDeu = 1,
    }

    /// <summary>Hàng cột, trái/phải tính theo chiều lý trình tăng.</summary>
    public enum PoleSide { Trai = 0, Phai = 1, Giua = 2 }

    /// <summary>Việc cần làm của YT_CD_COT.</summary>
    public enum PoleAction { RaiCot = 0, ThemCot = 1, CapNhat = 2 }

    /// <summary>Cách xử lý cột người dùng đã dời tay khi cập nhật.</summary>
    public enum MovedPoleChoice
    {
        /// <summary>Giữ nguyên vị trí, chỉ liệt kê.</summary>
        GiuNguyen = 0,
        /// <summary>Nhận vị trí mới làm vị trí chuẩn (tính lại lý trình, khoảng cách tới tim).</summary>
        NhanViTriMoi = 1,
        /// <summary>Đưa cột về lý trình và khoảng cách ban đầu.</summary>
        DuaVeTuyen = 2,
    }

    [Description("Một tuyến cần rải cột, có thể giới hạn đoạn lý trình.")]
    public sealed class PoleTarget
    {
        [Description("Tên tuyến (Alignment).")] public string AlignmentName { get; set; } = string.Empty;
        [Description("Lý trình đầu đoạn rải (m). Bỏ trống = đầu tuyến.")] public double? StartStation { get; set; }
        [Description("Lý trình cuối đoạn rải (m). Bỏ trống = cuối tuyến.")] public double? EndStation { get; set; }
    }

    [Description("Một điểm đặt cột thêm bằng tay.")]
    public sealed class PolePoint
    {
        [Description("X (Bắc).")] public double Northing { get; set; }
        [Description("Y (Đông).")] public double Easting { get; set; }
    }

    [Description("Tham số YT_CD_COT: rải cột đèn, cột điện theo tuyến.")]
    public sealed class PoleLayoutInput
    {
        [Description("RaiCot: rải theo bước. ThemCot: thêm cột tại Points. CapNhat: đưa cột đã rải về đúng lý trình sau khi tuyến thay đổi.")]
        public PoleAction Action { get; set; }
        [Description("Các tuyến. RaiCot: bắt buộc. ThemCot, CapNhat: rỗng = mọi tuyến.")] public List<PoleTarget> Alignments { get; set; } = new List<PoleTarget>();
        [Description("Tên block cột có trong bản vẽ. Rỗng = block mặc định YT_CD_COT do lệnh tạo.")] public string BlockName { get; set; } = string.Empty;
        [Description("Tỉ lệ chèn block.")] public double BlockScale { get; set; } = 1;
        [Description("Xoay trục Y của block hướng vào tim tuyến (dải phân cách: hướng sang trái). False = góc 0.")] public bool RotateToRoad { get; set; } = true;
        [Description("Góc cộng thêm (độ), dùng khi cần đèn trong block không nằm theo trục Y.")] public double RotationDeg { get; set; }
        [Description("Bố trí cột.")] public PoleArrangement Arrangement { get; set; }
        [Description("Khoảng cách từ tim tuyến tới hàng cột (m). Bố trí hai bên: hàng trái. Dải phân cách: không dùng.")] public double Offset { get; set; }
        [Description("Khoảng cách từ tim tới hàng cột bên phải khi bố trí hai bên (m). Bỏ trống = bằng Offset.")] public double? OffsetRight { get; set; }
        [Description("Bước cột (m), đo dọc hàng cột. Bắt buộc khi RaiCot, lấy từ kết quả tính chiếu sáng.")] public double Spacing { get; set; }
        [Description("Bước cột trong đường cong (m). Bỏ trống = bằng Spacing.")] public double? CurveSpacing { get; set; }
        [Description("CoDinh: bước cố định, báo đoạn lẻ. ChiaDeu: chia đều không vượt bước nhập.")] public PoleSpacingMode Mode { get; set; }
        [Description("Ngắt hàng cột tại nút giao với các tuyến tim khác.")] public bool BreakAtJunctions { get; set; }
        [Description("Khoảng ngắt mỗi phía tính từ điểm giao tim (m).")] public double JunctionGap { get; set; }
        [Description("Mẫu tên cột: {tuyen}, {ben} (T, P, G), {so} hoặc {so:00}.")] public string NamePattern { get; set; } = "{tuyen}-{ben}{so:00}";
        [Description("Số bắt đầu, riêng cho từng hàng cột của từng tuyến.")] public int StartNumber { get; set; } = 1;
        [Description("Đánh số lại mọi cột của tuyến theo lý trình. False = giữ tên cột đang có, cột mới lấy số còn trống.")] public bool Renumber { get; set; } = true;
        [Description("RaiCot: xóa cột lệnh đã rải trước đó cùng bên (trái, phải, giữa), cùng đoạn, kể cả khi cách tim khác. Rải thêm hàng thứ hai cùng bên thì để false. Cột dời tay và cột thêm tay luôn được giữ.")] public bool ReplaceOld { get; set; } = true;
        [Description("CapNhat: cách xử lý cột đã dời tay.")] public MovedPoleChoice MovedPoles { get; set; }
        [Description("ThemCot: các điểm đặt cột.")] public List<PolePoint> Points { get; set; } = new List<PolePoint>();
        [Description("Đường dẫn .xlsx để ghi bảng tọa độ cột. Rỗng = không ghi.")] public string? ExcelPath { get; set; }
    }

    /// <summary>Trạng thái cột sau khi chạy lệnh.</summary>
    public enum PoleStatus { Moi = 0, GiuNguyen = 1, CapNhat = 2, DaDoiTay = 3, NgoaiTuyen = 4 }

    [Description("Một cột.")]
    public sealed class PoleRow
    {
        public string AlignmentName { get; set; } = string.Empty;
        public PoleSide Side { get; set; }
        public string Name { get; set; } = string.Empty;
        [Description("Lý trình (m).")] public double Station { get; set; }
        [Description("Khoảng cách tới tim (m), dương = bên phải.")] public double Offset { get; set; }
        [Description("X (Bắc).")] public double Northing { get; set; }
        [Description("Y (Đông).")] public double Easting { get; set; }
        [Description("Khoảng cách tới cột trước cùng hàng (m), đo dọc hàng cột. Null = cột đầu hàng.")] public double? Distance { get; set; }
        public PoleStatus Status { get; set; }
        public string Note { get; set; } = string.Empty;
        [Description("Handle block cột.")] public string Handle { get; set; } = string.Empty;
    }

    [Description("Một đoạn rải liên tục giữa hai chỗ ngắt.")]
    public sealed class PoleInterval
    {
        public string AlignmentName { get; set; } = string.Empty;
        [Description("Lý trình đầu đoạn (m).")] public double StartStation { get; set; }
        [Description("Lý trình cuối đoạn (m).")] public double EndStation { get; set; }
        [Description("Số cột theo cách chia bước, mọi hàng.")] public int Count { get; set; }
        [Description("Chiều dài đo dọc hàng cột (hai bên: hàng dài hơn tại từng vị trí) (m).")] public double RowLength { get; set; }
        [Description("Bước thực trung bình (m), 0 khi đoạn chỉ có một cột mỗi hàng.")] public double ActualSpacing { get; set; }
        [Description("Chiều dài lẻ từ cột cuối tới cuối đoạn (m).")] public double Leftover { get; set; }
    }

    [Description("Kết quả YT_CD_COT.")]
    public sealed class PoleLayoutResult
    {
        public List<PoleRow> Poles { get; set; } = new List<PoleRow>();
        public List<PoleInterval> Intervals { get; set; } = new List<PoleInterval>();
        [Description("Số cột tạo mới.")] public int Created { get; set; }
        [Description("Số cột cũ bị xóa để rải lại.")] public int Erased { get; set; }
        [Description("Số cột được đưa về vị trí mới.")] public int Updated { get; set; }
        [Description("Số cột dời tay được giữ nguyên.")] public int KeptMoved { get; set; }
        public List<string> Notes { get; set; } = new List<string>();
        public string ExcelPath { get; set; } = string.Empty;
    }
}
