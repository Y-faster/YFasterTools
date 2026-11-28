using System;

namespace YFaster.Core
{
    /// <summary>
    /// Gắn cùng với [CommandMethod] để lệnh tự xuất hiện trên Ribbon.
    /// Tên lệnh lấy từ [CommandMethod] (một nguồn sự thật duy nhất), attribute này chỉ mô tả phần hiển thị.
    /// </summary>
    /// <example>
    /// [CommandMethod("YF_TONGDAI")]
    /// [RibbonCommand(Discipline.Chung, "Tổng\nchiều dài", Glyph = "Σ", Tooltip = "...")]
    /// public void TongDai() { ... }
    /// </example>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class RibbonCommandAttribute : Attribute
    {
        public RibbonCommandAttribute(Discipline discipline, string label)
        {
            Discipline = discipline;
            Label = label;
        }

        public Discipline Discipline { get; }
        /// <summary>Nhãn nút. Dùng "\n" để xuống dòng với nút lớn.</summary>
        public string Label { get; }
        /// <summary>Tiêu đề tooltip (mặc định = Label).</summary>
        public string? TooltipTitle { get; set; }
        /// <summary>Mô tả ngắn hiện trong tooltip.</summary>
        public string? Tooltip { get; set; }
        /// <summary>1-2 ký tự vẽ lên icon tự sinh khi chưa có icon riêng.</summary>
        public string Glyph { get; set; } = "Y";
        /// <summary>Thứ tự trong panel (nhỏ đứng trước).</summary>
        public int Order { get; set; } = 100;
        /// <summary>Nút lớn (true) hay nút nhỏ xếp hàng (false).</summary>
        public bool Large { get; set; } = true;
        /// <summary>Lệnh chỉ dành cho Civil 3D (chỉ hiện khi Civil 3D đã nạp).</summary>
        public bool RequiresCivil3D { get; set; }
    }
}
