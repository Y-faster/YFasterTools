using System;
using System.Collections.Generic;
using YFaster.Core.GiaoThong;

namespace YFaster.UI.Forms
{
    /// <summary>
    /// Dữ liệu chọn cho hộp thoại Giao thông, đọc từ bản vẽ: tuyến, trắc dọc, nhóm Sample Line, tình trạng cọc, mặt,
    /// style và label style Sample Line (từ template).
    /// </summary>
    public sealed class StakeoutFormChoices
    {
        /// <summary>Tình trạng của tuyến chưa có nhóm Sample Line nào.</summary>
        public const string NotStaked = "Chưa rải";

        /// <summary>Tên bản vẽ đã đọc (hiện trên tiêu đề hộp thoại).</summary>
        public string DocumentName { get; set; } = string.Empty;

        public List<string> Alignments { get; } = new List<string>();
        public List<string> Surfaces { get; } = new List<string>();
        public List<string> SampleLineStyles { get; } = new List<string>();
        public List<string> LabelStyles { get; } = new List<string>();

        /// <summary>Tên layer của bản vẽ (chọn layer bó vỉa cho cọc nút giao).</summary>
        public List<string> Layers { get; } = new List<string>();
        public Dictionary<string, List<string>> Profiles { get; } = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, List<string>> Groups { get; } = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Tình trạng cọc theo tuyến ("Chưa rải", "Đã rải 35 cọc"...).</summary>
        public Dictionary<string, string> Status { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Trắc dọc đã dùng lần rải trước (ghi trong nhóm cọc), làm mặc định.</summary>
        public Dictionary<string, string> LastProfiles { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Nhóm cọc có sẵn của tuyến (do YT_GT_COC tạo), làm mặc định khi xuất bảng.</summary>
        public Dictionary<string, string> StakeGroups { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<string> ProfilesOf(string alignment) => Profiles.TryGetValue(alignment, out var l) ? l : new List<string>();

        public IReadOnlyList<string> GroupsOf(string alignment) => Groups.TryGetValue(alignment, out var l) ? l : new List<string>();

        public string StatusOf(string alignment) => Status.TryGetValue(alignment, out var s) ? s : NotStaked;

        public string? DefaultProfileOf(string alignment) => LastProfiles.TryGetValue(alignment, out var p) && p.Length > 0 ? p : null;

        /// <summary>Nhóm mặc định: nhóm cọc YFaster có sẵn; không có thì "&lt;tuyến&gt; - Cọc" (khi được tạo nhóm mới) hoặc nhóm đầu tiên.</summary>
        public string DefaultGroupOf(string alignment, bool offerNew)
        {
            if (StakeGroups.TryGetValue(alignment, out var g) && g.Length > 0) return g;
            if (offerNew) return alignment + " - Cọc";
            var groups = GroupsOf(alignment);
            return groups.Count > 0 ? groups[0] : string.Empty;
        }
    }

    /// <summary>Phía AutoCAD của hộp thoại rải cọc (không modal): đọc bản vẽ, chọn tuyến trên màn hình, chạy lệnh.</summary>
    public interface IStakeoutHost
    {
        /// <summary>Đọc lại tuyến, trắc dọc, nhóm, tình trạng cọc, mặt, style từ bản vẽ đang mở.</summary>
        StakeoutFormChoices LoadChoices();

        /// <summary>Cho người dùng chọn tuyến trên màn hình; <paramref name="done"/> nhận tên các tuyến (rỗng nếu hủy).</summary>
        void PickAlignments(Action<IReadOnlyList<string>> done);

        /// <summary>Rải cọc; <paramref name="done"/> nhận dòng tóm tắt (null nếu lỗi, lỗi đã báo ở dòng lệnh).</summary>
        void Run(StakeoutInput input, Action<string?> done);

        /// <summary>
        /// Tìm cọc nút giao theo AutoIntersections/AutoCurbReturns/CurbLayer... của <paramref name="input"/> trên các tuyến đã chọn
        /// (chỉ đọc bản vẽ); <paramref name="done"/> nhận cọc tìm được và ghi chú, null nếu lỗi.
        /// </summary>
        void FindJunctions(StakeoutInput input, Action<JunctionPreview?> done);

        /// <summary>
        /// Cho người dùng bấm điểm trên màn hình (Enter để xong); mỗi điểm thành một cọc bổ sung trên tuyến gần nhất trong
        /// <paramref name="alignments"/> (rỗng = mọi tuyến), lý trình là chân vuông góc.
        /// </summary>
        void PickStations(IReadOnlyList<string> alignments, Action<IReadOnlyList<ExtraStake>> done);
    }

    /// <summary>Cọc nút giao tìm được (xem trước trong bảng cọc bổ sung).</summary>
    public sealed class JunctionPreview
    {
        public List<ExtraStake> Stakes { get; } = new List<ExtraStake>();
        public List<string> Notes { get; } = new List<string>();
    }

    /// <summary>Phía AutoCAD của hộp thoại xuất bảng tọa độ cọc (không modal).</summary>
    public interface IStakeExportHost
    {
        StakeoutFormChoices LoadChoices();

        void PickAlignments(Action<IReadOnlyList<string>> done);

        /// <summary>Đọc cọc và ghi Excel (có thanh tiến trình, hỏi mở tệp); <paramref name="done"/> nhận dòng tóm tắt hoặc null.</summary>
        void Export(StakeExportInput input, Action<string?> done);
    }
}
