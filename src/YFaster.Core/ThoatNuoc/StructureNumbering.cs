using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;

namespace YFaster.Core.ThoatNuoc
{
    public enum NumberingMode
    {
        [Description("Theo lý trình trên một Alignment")] TheoTuyen = 0,
        [Description("Theo dòng chảy từ một giếng bắt đầu")] TheoDongChay = 1,
    }

    [Description("Tham số lệnh YT_TN_GIENG: đánh số lại giếng (và tùy chọn tên cống) trong một mạng cống.")]
    public sealed class StructureNumberingInput
    {
        [Description("Tên mạng cống (bắt buộc).")] public string NetworkName { get; set; } = string.Empty;
        public NumberingMode Mode { get; set; } = NumberingMode.TheoTuyen;
        [Description("Tên Alignment khi Mode = TheoTuyen.")] public string? AlignmentName { get; set; }
        [Description("Chỉ đánh số giếng cách tuyến không quá giá trị này (m); mặc định 1 m = giếng nằm trên tuyến. null = MỌI giếng chiếu được lên tuyến (kể cả giếng xa tuyến).")]
        public double? MaxOffset { get; set; } = 1.0;
        [Description("Tên giếng bắt đầu (thượng lưu) khi Mode = TheoDongChay.")] public string? StartStructureName { get; set; }
        [Description("TheoDongChay: đi xuôi dòng tới giếng đã được đánh số ở lần áp dụng trước thì dừng (giếng đó giữ tên). Dùng khi đánh lần lượt từng nhánh cùng chảy về một cửa xả.")]
        public bool StopAtNumbered { get; set; } = true;
        [Description("true = chỉ xóa đánh dấu \"đã đánh số\" của mọi giếng trong mạng (để đánh số lại từ đầu), không đổi tên gì.")]
        public bool ClearNumberedMarks { get; set; }
        public string Prefix { get; set; } = "G";
        public int StartNumber { get; set; } = 1;
        public int Step { get; set; } = 1;
        [Description("Số chữ số tối thiểu (1 → G1, 2 → G01).")] public int Digits { get; set; } = 1;
        public string Suffix { get; set; } = string.Empty;
        [Description("Bỏ qua Null Structure (điểm nối không có giếng).")] public bool SkipNullStructures { get; set; } = true;
        [Description("Đổi tên cống nối giữa các giếng được đánh số.")] public bool RenamePipes { get; set; }
        [Description("Mẫu tên cống: {tu} = giếng thượng lưu, {den} = giếng hạ lưu.")] public string PipeTemplate { get; set; } = "{tu}-{den}";
    }

    [Description("Một đối tượng được đổi tên.")]
    public sealed class RenameItem
    {
        [Description("\"Giếng\" hoặc \"Cống\".")] public string Kind { get; set; } = string.Empty;
        public string Handle { get; set; } = string.Empty;
        public string OldName { get; set; } = string.Empty;
        public string NewName { get; set; } = string.Empty;
        [Description("Lý trình (m) khi đánh số theo tuyến.")] public double? Station { get; set; }
        [Description("Khoảng cách lệch tuyến (m), âm = bên trái.")] public double? Offset { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
    }

    /// <summary>So hai phương án đánh số (đối tượng, tên cũ, tên mới): dùng trước khi áp dụng để chắc bản vẽ chưa đổi kể từ lúc xem trước.</summary>
    public static class RenamePlanCompare
    {
        public static bool Same(IReadOnlyList<RenameItem>? a, IReadOnlyList<RenameItem>? b)
        {
            if (a == null || b == null) return a == b;
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (!string.Equals(a[i].Handle, b[i].Handle, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(a[i].OldName, b[i].OldName, StringComparison.Ordinal)
                    || !string.Equals(a[i].NewName, b[i].NewName, StringComparison.Ordinal))
                    return false;
            }
            return true;
        }
    }

    [Description("Kết quả lệnh YT_TN_GIENG.")]
    public sealed class StructureNumberingResult
    {
        public List<RenameItem> Items { get; set; } = new List<RenameItem>();
        [Description("Số đối tượng có tên thay đổi.")] public int ChangedCount { get; set; }
        [Description("true = đã ghi vào bản vẽ; false = xem trước.")] public bool Applied { get; set; }
        [Description("Số thứ tự kế tiếp sau giếng cuối của lần này (dùng làm số bắt đầu cho tuyến/nhánh tiếp theo).")] public long NextNumber { get; set; }
        [Description("Giếng dừng (đã đánh số trước) khi TheoDongChay; rỗng = đi tới cửa xả.")] public string StoppedAt { get; set; } = string.Empty;
        public List<string> Notes { get; set; } = new List<string>();
    }

    /// <summary>Vị trí của giếng so với tuyến.</summary>
    public struct StationOffset
    {
        public StationOffset(double station, double offset) { Station = station; Offset = offset; }
        public double Station { get; }
        public double Offset { get; }
    }

    /// <summary>Lập phương án đánh số giếng (YT_TN_GIENG), không cần Civil 3D.</summary>
    public static class StructureNumbering
    {
        /// <summary>
        /// Lập danh sách đổi tên. <paramref name="stationOf"/> (Mode TheoTuyen) trả lý trình/lệch tuyến của giếng, null nếu
        /// không chiếu được lên tuyến. Lỗi tham số hoặc trùng tên → <see cref="ArgumentException"/> với thông điệp tiếng Việt.
        /// </summary>
        public static StructureNumberingResult Plan(IEnumerable<TnPipe> pipes, IEnumerable<TnStructure> structures,
                                                    StructureNumberingInput input, Func<TnStructure, StationOffset?>? stationOf)
        {
            if (pipes == null) throw new ArgumentNullException(nameof(pipes));
            if (structures == null) throw new ArgumentNullException(nameof(structures));
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (input.Step == 0) throw new ArgumentException("Bước đánh số phải khác 0.");
            if (input.Digits < 1 || input.Digits > 6) throw new ArgumentException("Số chữ số phải từ 1 đến 6.");
            if (string.IsNullOrWhiteSpace(input.NetworkName)) throw new ArgumentException("Chưa chọn mạng cống.");

            var net = input.NetworkName.Trim();
            var pl = pipes.Where(p => p != null && string.Equals(p.Network, net, StringComparison.OrdinalIgnoreCase)).ToList();
            var sl = structures.Where(s => s != null && string.Equals(s.Network, net, StringComparison.OrdinalIgnoreCase)).ToList();
            if (sl.Count == 0) throw new ArgumentException("Mạng \"" + net + "\" không có giếng nào.");

            var res = new StructureNumberingResult();
            TnStructure? stopAt = null;
            var ordered = new List<(TnStructure S, StationOffset? Pos)>();

            if (input.Mode == NumberingMode.TheoTuyen)
            {
                if (stationOf == null) throw new ArgumentException("Đánh số theo tuyến cần chọn Alignment.");
                int skippedOffset = 0, skippedOut = 0;
                foreach (var s in sl)
                {
                    if (input.SkipNullStructures && s.IsNullStructure) continue;
                    var pos = stationOf(s);
                    if (!pos.HasValue) { skippedOut++; continue; }
                    if (input.MaxOffset.HasValue && Math.Abs(pos.Value.Offset) > input.MaxOffset.Value + 1e-9) { skippedOffset++; continue; }
                    ordered.Add((s, pos));
                }
                ordered = ordered.OrderBy(o => o.Pos!.Value.Station).ThenBy(o => Math.Abs(o.Pos!.Value.Offset)).ToList();
                if (skippedOut > 0) res.Notes.Add(skippedOut + " giếng không chiếu được lên tuyến (ngoài phạm vi lý trình): giữ tên cũ.");
                if (skippedOffset > 0) res.Notes.Add(skippedOffset + " giếng cách tuyến quá " + input.MaxOffset!.Value.ToString("0.##", CultureInfo.CurrentCulture) + " m: giữ tên cũ.");
            }
            else
            {
                var map = TnPipeMath.StructureMap(sl);
                if (string.IsNullOrWhiteSpace(input.StartStructureName) || !map.TryGetValue(input.StartStructureName!.Trim(), out var cur))
                    throw new ArgumentException("Không có giếng bắt đầu \"" + input.StartStructureName + "\" trong mạng \"" + net + "\".");
                var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                bool loop = false;
                var start = cur;
                while (cur != null)
                {
                    if (!visited.Add(cur.Name)) { loop = true; break; }
                    if (input.StopAtNumbered && cur != start && cur.Numbered)
                    {
                        stopAt = cur;
                        res.StoppedAt = cur.Name;
                        res.Notes.Add("Dừng tại giếng " + cur.Name + " (đã đánh số ở lần trước): giữ tên.");
                        break;
                    }
                    if (!(input.SkipNullStructures && cur.IsNullStructure)) ordered.Add((cur, null));
                    var outs = pl.Where(p => !TnPipeMath.IsBidirectional(p) && TnPipeMath.Flow(p, out _) != TnFlow.KhongXacDinh
                                             && TnPipeMath.Same(TnPipeMath.UpDown(p).Up, cur.Name))
                                 .OrderBy(p => p.Name, NaturalComparer.Instance).ToList();
                    if (outs.Count == 0) break;
                    if (outs.Count > 1)
                        res.Notes.Add("Giếng " + cur.Name + " có " + outs.Count + " cống ra; đi theo " + outs[0].Name + ". Các nhánh khác đánh số ở lần chạy sau.");
                    string next = TnPipeMath.UpDown(outs[0]).Down;
                    cur = string.IsNullOrEmpty(next) || !map.TryGetValue(next, out var n) ? null : n;
                }
                if (loop) res.Notes.Add("Dòng chảy quay lại giếng " + cur!.Name + " (vòng kín): dừng.");
            }

            if (ordered.Count == 0) throw new ArgumentException("Không có giếng nào để đánh số theo tham số đã chọn.");

            // Tên mới cho giếng
            var newName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            long number = input.StartNumber;
            foreach (var (s, pos) in ordered)
            {
                if (number < 0) throw new ArgumentException("Số thứ tự bị âm: kiểm tra số bắt đầu và bước.");
                string name = (input.Prefix ?? string.Empty) + number.ToString(new string('0', input.Digits), CultureInfo.InvariantCulture) + (input.Suffix ?? string.Empty);
                newName[s.Name] = name;
                res.Items.Add(new RenameItem
                {
                    Kind = "Giếng", Handle = s.Handle, OldName = s.Name, NewName = name,
                    Station = pos?.Station, Offset = pos?.Offset, X = s.X, Y = s.Y,
                });
                number += input.Step;
            }
            res.NextNumber = number;
            CheckConflicts("giếng", sl.Select(s => s.Name), res.Items.Where(i => i.Kind == "Giếng").ToList());
            // Cống nối giếng cuối nhánh với giếng dừng: đặt tên theo tên hiện có của giếng dừng
            if (stopAt != null && !newName.ContainsKey(stopAt.Name)) newName[stopAt.Name] = stopAt.Name;

            // Tên mới cho cống
            if (input.RenamePipes)
            {
                string tpl = string.IsNullOrWhiteSpace(input.PipeTemplate) ? "{tu}-{den}" : input.PipeTemplate;
                var pipeItems = new List<RenameItem>();
                var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in pl.OrderBy(p => p.Name, NaturalComparer.Instance))
                {
                    var (up, down) = TnPipeMath.UpDown(p);
                    bool a = !string.IsNullOrEmpty(up) && newName.ContainsKey(up), b = !string.IsNullOrEmpty(down) && newName.ContainsKey(down);
                    if (!a || !b) continue;
                    string baseName = tpl.Replace("{tu}", newName[up]).Replace("{den}", newName[down]);
                    string name = baseName;
                    for (int k = 2; !used.Add(name); k++) name = baseName + "_" + k.ToString(CultureInfo.InvariantCulture);
                    pipeItems.Add(new RenameItem
                    {
                        Kind = "Cống", Handle = p.Handle, OldName = p.Name, NewName = name,
                        X = (p.StartX + p.EndX) / 2, Y = (p.StartY + p.EndY) / 2,
                    });
                }
                CheckConflicts("cống", pl.Select(p => p.Name), pipeItems);
                res.Items.AddRange(pipeItems);
                int partial = pl.Count(p =>
                {
                    var (up, down) = TnPipeMath.UpDown(p);
                    bool a = !string.IsNullOrEmpty(up) && newName.ContainsKey(up), b = !string.IsNullOrEmpty(down) && newName.ContainsKey(down);
                    return a ^ b;
                });
                if (partial > 0) res.Notes.Add(partial + " cống chỉ có một đầu thuộc giếng được đánh số: giữ tên cũ.");
            }

            res.ChangedCount = res.Items.Count(i => !string.Equals(i.OldName, i.NewName, StringComparison.Ordinal));
            return res;
        }

        /// <summary>Tên mới không được trùng nhau, và không trùng tên của đối tượng cùng loại không được đổi tên.</summary>
        private static void CheckConflicts(string what, IEnumerable<string> allNames, List<RenameItem> items)
        {
            var renamed = new HashSet<string>(items.Select(i => i.OldName), StringComparer.OrdinalIgnoreCase);
            var keep = new HashSet<string>(allNames.Where(n => !renamed.Contains(n)), StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var dup = new List<string>();
            foreach (var i in items)
            {
                if (string.IsNullOrWhiteSpace(i.NewName)) throw new ArgumentException("Tên " + what + " mới bị rỗng.");
                if (!seen.Add(i.NewName) || keep.Contains(i.NewName)) dup.Add(i.NewName);
            }
            if (dup.Count > 0)
                throw new ArgumentException("Tên " + what + " mới trùng với " + what + " khác trong mạng: " + string.Join(", ", dup.Distinct().Take(10))
                                            + ". Đổi tiền tố/số bắt đầu hoặc đổi tên các " + what + " đó trước.");
        }
    }
}
