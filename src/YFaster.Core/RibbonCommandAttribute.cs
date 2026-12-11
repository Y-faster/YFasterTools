using System;
using YFaster.Core.Services;

namespace YFaster.Core
{
    /// <summary>
    /// Gắn cùng với [CommandMethod] để lệnh tự xuất hiện trên Ribbon VÀ trong danh mục lệnh cho AI agent.
    /// Tên lệnh lấy từ [CommandMethod] (một nguồn sự thật duy nhất).
    /// </summary>
    /// <example>
    /// [CommandMethod("YT_C3D_TUYEN")]
    /// [RibbonCommand(Discipline.GiaoThong, "Danh sách\ntuyến", Glyph = "A",
    ///     Description = "Liệt kê mọi Alignment...", Service = typeof(AlignmentListService))]
    /// public void DanhSachTuyen() { ... }
    /// </example>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class RibbonCommandAttribute : Attribute
    {
        private bool _requiresCivil3D;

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
        /// <summary>
        /// Mô tả đầy đủ cho danh mục lệnh / AI agent: lệnh làm gì, đầu vào, đầu ra, giới hạn.
        /// Mặc định dùng Tooltip.
        /// </summary>
        public string? Description { get; set; }
        /// <summary>Lệnh chỉ đọc hay có ghi vào bản vẽ.</summary>
        public CommandAccess Access { get; set; } = CommandAccess.ReadOnly;
        /// <summary>
        /// Lớp dịch vụ headless của lệnh (kế thừa <see cref="CommandService{TInput,TResult}"/>).
        /// Null = lệnh chỉ có giao diện, AI agent chưa gọi được.
        /// </summary>
        public Type? Service { get; set; }
        /// <summary>1-2 ký tự vẽ lên icon tự sinh khi chưa có icon riêng.</summary>
        public string Glyph { get; set; } = "Y";
        /// <summary>Thứ tự trong panel (nhỏ đứng trước).</summary>
        public int Order { get; set; } = 100;
        /// <summary>Nút lớn (true) hay nút nhỏ xếp hàng (false).</summary>
        public bool Large { get; set; } = true;

        /// <summary>
        /// Lệnh chỉ dành cho Civil 3D. Luôn true khi panel thuộc tab Civil 3D;
        /// có thể đặt true cho lệnh tab CAD cần API Civil 3D.
        /// </summary>
        public bool RequiresCivil3D
        {
            get => _requiresCivil3D || DisciplineInfo.Get(Discipline).Tab == RibbonTabKind.Civil3D;
            set => _requiresCivil3D = value;
        }

        /// <summary>Mô tả hiệu lực: Description, nếu không có thì Tooltip, nếu không có thì nhãn.</summary>
        public string EffectiveDescription => Description ?? Tooltip ?? Label.Replace("\n", " ");
    }
}
