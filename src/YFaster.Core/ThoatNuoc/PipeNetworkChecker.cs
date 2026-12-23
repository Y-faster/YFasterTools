using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;

namespace YFaster.Core.ThoatNuoc
{
    public enum TnSeverity { CanhBao = 0, Loi = 1 }

    public enum TnIssueKind
    {
        DocNhoHonToiThieu = 0,
        DocNguoc = 1,
        DocBang = 2,
        DoSauChonThieu = 3,
        KhoangCachGiengVuot = 4,
        DayCongRaCaoHon = 5,
        DayGiengCaoHon = 6,
        CongRaNhoHon = 7,
        DayCongNhoThapHon = 8,
        NoiDinhSai = 9,
        NhieuCongRa = 10,
        CongHo = 11,
        ThieuCaoDoDat = 12,
    }

    [Description("Tham số lệnh YT_TN_QAQC: soát mạng cống thoát nước theo ngưỡng TCVN 7957 trong standards.vi.json.")]
    public sealed class PipeCheckInput
    {
        [Description("Tên mạng cống (Pipe Network) cần soát; rỗng = mọi mạng.")] public List<string> NetworkNames { get; set; } = new List<string>();
        [Description("Mặt đất (Civil 3D surface) để tính độ sâu chôn; rỗng = dùng cao độ nắp giếng hai đầu cống.")] public string? GroundSurfaceName { get; set; }
        [Description("Khoảng cách lấy mẫu cao độ đất dọc cống (m).")] public double SampleStep { get; set; } = 5;
        [Description("Vị trí đặt cống để chọn ngưỡng độ sâu chôn.")] public CoverLocation Location { get; set; } = CoverLocation.DuoiDuong;
        [Description("Nhập tay độ sâu chôn tối thiểu (m), thay cho ngưỡng trong cấu hình.")] public double? MinCoverOverride { get; set; }
        [Description("Dung sai so sánh cao độ đáy (m).")] public double InvertTolerance { get; set; } = 0.005;
        [Description("Kiểm tra độ dốc tối thiểu và dốc ngược.")] public bool CheckSlope { get; set; } = true;
        [Description("Kiểm tra độ sâu chôn.")] public bool CheckCover { get; set; } = true;
        [Description("Kiểm tra khoảng cách giếng tối đa.")] public bool CheckSpacing { get; set; } = true;
        [Description("Kiểm tra nối cống tại giếng (đáy cống ra, đáy giếng, cống nhỏ/lớn).")] public bool CheckJunction { get; set; } = true;
        [Description("Cảnh báo khi không nối theo đỉnh cống (đỉnh trong cống ra cao hơn đỉnh cống vào).")] public bool CheckCrownJoin { get; set; }
    }

    [Description("Một lỗi/cảnh báo của YT_TN_QAQC.")]
    public sealed class PipeCheckIssue
    {
        public TnSeverity Severity { get; set; }
        public TnIssueKind Kind { get; set; }
        [Description("\"Cống\" hoặc \"Giếng\".")] public string ObjectKind { get; set; } = string.Empty;
        public string Network { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Handle { get; set; } = string.Empty;
        [Description("Giá trị đo được.")] public double? Value { get; set; }
        [Description("Ngưỡng so sánh.")] public double? Limit { get; set; }
        public string Unit { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        [Description("Vị trí để phóng tới (x Đông).")] public double X { get; set; }
        [Description("Vị trí để phóng tới (y Bắc).")] public double Y { get; set; }
    }

    [Description("Kết quả lệnh YT_TN_QAQC.")]
    public sealed class PipeCheckResult
    {
        public List<PipeCheckIssue> Issues { get; set; } = new List<PipeCheckIssue>();
        public int NetworkCount { get; set; }
        public int PipeCount { get; set; }
        public int StructureCount { get; set; }
        public int ErrorCount { get; set; }
        public int WarningCount { get; set; }
        [Description("Ghi chú: ngưỡng chưa nhập, bước kiểm tra bị bỏ qua, cách tra ngưỡng.")] public List<string> Notes { get; set; } = new List<string>();
    }

    /// <summary>Logic soát mạng cống (YT_TN_QAQC), không cần Civil 3D.</summary>
    public static class PipeNetworkChecker
    {
        private static readonly CultureInfo Iv = CultureInfo.InvariantCulture;

        public static string KindText(TnIssueKind k)
        {
            switch (k)
            {
                case TnIssueKind.DocNhoHonToiThieu: return "Dốc nhỏ hơn tối thiểu";
                case TnIssueKind.DocNguoc: return "Dốc ngược chiều chảy";
                case TnIssueKind.DocBang: return "Cống dốc bằng 0";
                case TnIssueKind.DoSauChonThieu: return "Độ sâu chôn thiếu";
                case TnIssueKind.KhoangCachGiengVuot: return "Khoảng cách giếng vượt";
                case TnIssueKind.DayCongRaCaoHon: return "Đáy cống ra cao hơn cống vào";
                case TnIssueKind.DayGiengCaoHon: return "Đáy giếng cao hơn đáy cống";
                case TnIssueKind.CongRaNhoHon: return "Cống ra nhỏ hơn cống vào";
                case TnIssueKind.DayCongNhoThapHon: return "Đáy cống nhỏ thấp hơn cống lớn";
                case TnIssueKind.NoiDinhSai: return "Không nối theo đỉnh cống";
                case TnIssueKind.NhieuCongRa: return "Giếng có nhiều cống ra";
                case TnIssueKind.CongHo: return "Đầu cống không nối giếng";
                case TnIssueKind.ThieuCaoDoDat: return "Thiếu cao độ mặt đất";
                default: return k.ToString();
            }
        }

        public static PipeCheckResult Check(IEnumerable<TnPipe> pipes, IEnumerable<TnStructure> structures,
                                            TnThresholds thresholds, PipeCheckInput? input)
        {
            if (pipes == null) throw new ArgumentNullException(nameof(pipes));
            if (structures == null) throw new ArgumentNullException(nameof(structures));
            thresholds ??= new TnThresholds();
            input ??= new PipeCheckInput();
            double tol = input.InvertTolerance >= 0 ? input.InvertTolerance : 0;

            var pl = pipes.Where(p => p != null).ToList();
            var sl = structures.Where(s => s != null).ToList();
            var res = new PipeCheckResult
            {
                PipeCount = pl.Count,
                StructureCount = sl.Count,
                NetworkCount = pl.Select(p => p.Network).Concat(sl.Select(s => s.Network)).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            };
            res.Notes.AddRange(thresholds.Notes);

            // Ngưỡng dùng được hay không → ghi chú bỏ qua một lần
            bool doSlope = input.CheckSlope, doCover = input.CheckCover, doSpacing = input.CheckSpacing;
            if (doSlope && thresholds.MinSlope.Count == 0)
                res.Notes.Add("Bỏ qua kiểm tra độ dốc tối thiểu: chưa có ngưỡng tn.doc_toi_thieu_d<mm> nào có giá trị (vẫn kiểm dốc ngược).");
            double? minCover = input.MinCoverOverride ?? thresholds.CoverFor(input.Location);
            if (doCover && !minCover.HasValue)
            {
                res.Notes.Add("Bỏ qua kiểm tra độ sâu chôn: chưa nhập " + (input.Location == CoverLocation.ViaHe ? TnThresholds.CoverSidewalkId : TnThresholds.CoverRoadId) + ".");
                doCover = false;
            }
            else if (doCover && input.MinCoverOverride.HasValue)
            {
                res.Notes.Add("Độ sâu chôn tối thiểu nhập tay: " + input.MinCoverOverride.Value.ToString("0.###", Iv) + " m.");
            }
            if (doSpacing && thresholds.MaxSpacing.Count == 0)
            {
                res.Notes.Add("Bỏ qua kiểm tra khoảng cách giếng: chưa có ngưỡng tn.kc_gieng_tham_toi_da_d<mm> nào có giá trị.");
                doSpacing = false;
            }
            var approx = new SortedSet<string>(StringComparer.Ordinal);

            foreach (var net in pl.GroupBy(p => p.Network ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            {
                var netStructs = TnPipeMath.StructureMap(sl.Where(s => string.Equals(s.Network ?? string.Empty, net.Key, StringComparison.OrdinalIgnoreCase)));
                foreach (var p in net)
                    CheckPipe(p, netStructs, thresholds, input, doSlope, doCover, minCover, doSpacing, tol, res, approx);
                if (input.CheckJunction || input.CheckCrownJoin)
                    CheckJunctions(net.ToList(), netStructs, input, tol, res);
            }

            if (approx.Count > 0) res.Notes.Add("Tra ngưỡng theo mục gần nhất (D lớn nhất ≤ D thực): " + string.Join("; ", approx) + ".");
            res.Issues = res.Issues
                .OrderByDescending(i => i.Severity)
                .ThenBy(i => i.Network, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(i => i.Kind)
                .ToList();
            res.ErrorCount = res.Issues.Count(i => i.Severity == TnSeverity.Loi);
            res.WarningCount = res.Issues.Count - res.ErrorCount;
            return res;
        }

        private static void CheckPipe(TnPipe p, Dictionary<string, TnStructure> structs, TnThresholds th, PipeCheckInput input,
                                      bool doSlope, bool doCover, double? minCover, bool doSpacing, double tol,
                                      PipeCheckResult res, SortedSet<string> approx)
        {
            double mx = (p.StartX + p.EndX) / 2, my = (p.StartY + p.EndY) / 2;
            void Add(TnSeverity sev, TnIssueKind kind, double? value, double? limit, string unit, string msg, double x, double y)
                => res.Issues.Add(new PipeCheckIssue
                {
                    Severity = sev, Kind = kind, ObjectKind = "Cống", Network = p.Network, Name = p.Name, Handle = p.Handle,
                    Value = value, Limit = limit, Unit = unit, Message = msg, X = x, Y = y,
                });

            if (string.IsNullOrEmpty(p.StartStructure))
                Add(TnSeverity.CanhBao, TnIssueKind.CongHo, null, null, string.Empty, "Đầu Start không nối giếng.", p.StartX, p.StartY);
            if (string.IsNullOrEmpty(p.EndStructure))
                Add(TnSeverity.CanhBao, TnIssueKind.CongHo, null, null, string.Empty, "Đầu End không nối giếng.", p.EndX, p.EndY);

            int d = p.DiameterMm;
            if (input.CheckSlope)
            {
                var flow = TnPipeMath.Flow(p, out bool declared);
                double raw = p.Length2D > 1e-9 ? (p.StartInvert - p.EndInvert) / p.Length2D * 1000 : 0; // Start→End
                double slope = TnPipeMath.SlopePermille(p);
                if (declared && !TnPipeMath.IsBidirectional(p))
                {
                    double along = flow == TnFlow.XuoiStartEnd ? raw : -raw;
                    if (along < -1e-9)
                        Add(TnSeverity.Loi, TnIssueKind.DocNguoc, along, 0, "‰",
                            "Chiều chảy đặt " + p.FlowMethod + " nhưng đáy hạ lưu cao hơn thượng lưu (i = " + F(along, 2) + "‰).", mx, my);
                    else if (Math.Abs(along) <= 1e-9)
                        Add(TnSeverity.Loi, TnIssueKind.DocBang, 0, null, "‰", "Hai đầu cống cùng cao độ đáy.", mx, my);
                    slope = along;
                }
                else if (!TnPipeMath.IsBidirectional(p) && flow == TnFlow.KhongXacDinh)
                {
                    Add(TnSeverity.Loi, TnIssueKind.DocBang, 0, null, "‰", "Hai đầu cống cùng cao độ đáy.", mx, my);
                }

                if (doSlope && slope > 1e-9)
                {
                    var hit = TnThresholds.Lookup(th.MinSlope, d, out bool exact);
                    if (hit != null)
                    {
                        if (!exact) approx.Add("D" + d + " dùng " + hit.Id);
                        if (slope < hit.Value - 1e-9)
                            Add(TnSeverity.Loi, TnIssueKind.DocNhoHonToiThieu, slope, hit.Value, "‰",
                                "D" + d + ": i = " + F(slope, 2) + "‰ < " + F(hit.Value, 2) + "‰ (" + hit.Id + ").", mx, my);
                    }
                }
            }

            if (doSpacing)
            {
                double len = p.CenterToCenterLength > 1e-9 ? p.CenterToCenterLength : p.Length2D;
                var hit = TnThresholds.Lookup(th.MaxSpacing, d, out bool exact);
                if (hit != null)
                {
                    if (!exact) approx.Add("D" + d + " dùng " + hit.Id);
                    if (len > hit.Value + 1e-6)
                        Add(TnSeverity.Loi, TnIssueKind.KhoangCachGiengVuot, len, hit.Value, "m",
                            "D" + d + ": khoảng cách giếng " + F(len, 2) + " m > " + F(hit.Value, 2) + " m (" + hit.Id + ").", mx, my);
                }
            }

            if (doCover && minCover.HasValue)
            {
                double L = p.Length2D;
                double? worst = TnPipeMath.MinCover(p, structs, out double worstS, out int missing, out int samples);
                double t = L > 1e-9 ? worstS / L : 0;
                double wx = p.StartX + ((p.EndX - p.StartX) * t), wy = p.StartY + ((p.EndY - p.StartY) * t);
                if (missing > 0)
                    Add(TnSeverity.CanhBao, TnIssueKind.ThieuCaoDoDat, missing, null, "điểm",
                        missing + "/" + samples + " điểm dọc cống không có cao độ đất (ngoài mặt hoặc giếng không có cao độ nắp).", mx, my);
                if (worst.HasValue && worst.Value < minCover.Value - 1e-6)
                    Add(TnSeverity.Loi, TnIssueKind.DoSauChonThieu, worst.Value, minCover.Value, "m",
                        "Độ sâu chôn nhỏ nhất " + F(worst.Value, 2) + " m tại " + F(worstS, 1) + " m từ đầu Start < " + F(minCover.Value, 2) + " m."
                        + C3dCoverText(p), wx, wy);
            }
        }

        /// <summary>Đối chiếu với Minimum Cover của Civil 3D (cùng định nghĩa, mặt có thể khác).</summary>
        internal static string C3dCoverText(TnPipe p)
        {
            if (!p.C3dMinCover.HasValue)
                return string.IsNullOrEmpty(p.C3dReferenceSurface) ? " Civil 3D: cống chưa gán Reference Surface." : string.Empty;
            return " Civil 3D Minimum Cover: " + F(p.C3dMinCover.Value, 2) + " m (mặt " + p.C3dReferenceSurface + ").";
        }

        private static void CheckJunctions(List<TnPipe> pipes, Dictionary<string, TnStructure> structs, PipeCheckInput input, double tol, PipeCheckResult res)
        {
            foreach (var s in structs.Values)
            {
                var connected = pipes.Where(p => TnPipeMath.Same(p.StartStructure, s.Name) || TnPipeMath.Same(p.EndStructure, s.Name)).ToList();
                if (connected.Count == 0) continue;
                var incoming = new List<TnPipe>();
                var outgoing = new List<TnPipe>();
                foreach (var p in connected)
                {
                    if (TnPipeMath.IsBidirectional(p) || TnPipeMath.Flow(p, out _) == TnFlow.KhongXacDinh) continue;
                    var (up, down) = TnPipeMath.UpDown(p);
                    if (TnPipeMath.Same(down, s.Name)) incoming.Add(p);
                    else if (TnPipeMath.Same(up, s.Name)) outgoing.Add(p);
                }

                string Role(TnPipe p) => incoming.Contains(p) ? "Cống vào" : outgoing.Contains(p) ? "Cống ra" : "Cống";

                void Add(TnSeverity sev, TnIssueKind kind, double? value, double? limit, string unit, string msg)
                    => res.Issues.Add(new PipeCheckIssue
                    {
                        Severity = sev, Kind = kind, ObjectKind = "Giếng", Network = s.Network, Name = s.Name, Handle = s.Handle,
                        Value = value, Limit = limit, Unit = unit, Message = msg, X = s.X, Y = s.Y,
                    });

                if (input.CheckJunction)
                {
                    double minInv = connected.Select(p => TnPipeMath.InvertAt(p, s.Name) ?? double.MaxValue).Min();
                    if (s.SumpElevation.HasValue && minInv < double.MaxValue && s.SumpElevation.Value > minInv + tol)
                        Add(TnSeverity.Loi, TnIssueKind.DayGiengCaoHon, s.SumpElevation.Value, minInv, "m",
                            "Đáy giếng " + F(s.SumpElevation.Value, 3) + " cao hơn đáy cống thấp nhất " + F(minInv, 3) + ".");

                    if (outgoing.Count > 1)
                        Add(TnSeverity.CanhBao, TnIssueKind.NhieuCongRa, outgoing.Count, 1, "cống",
                            "Giếng có " + outgoing.Count + " cống ra: " + string.Join(", ", outgoing.Select(p => p.Name)) + ".");

                    if (incoming.Count > 0 && outgoing.Count > 0)
                    {
                        double minIn = incoming.Min(p => TnPipeMath.InvertAt(p, s.Name)!.Value);
                        int maxInD = incoming.Max(p => p.DiameterMm);
                        foreach (var o in outgoing)
                        {
                            double inv = TnPipeMath.InvertAt(o, s.Name)!.Value;
                            if (inv > minIn + tol)
                                Add(TnSeverity.Loi, TnIssueKind.DayCongRaCaoHon, inv, minIn, "m",
                                    "Cống ra " + o.Name + " đáy " + F(inv, 3) + " cao hơn đáy cống vào thấp nhất " + F(minIn, 3) + " (" + F((inv - minIn) * 1000, 0) + " mm).");
                            if (o.DiameterMm < maxInD)
                                Add(TnSeverity.CanhBao, TnIssueKind.CongRaNhoHon, o.DiameterMm, maxInD, "mm",
                                    "Cống ra " + o.Name + " D" + o.DiameterMm + " nhỏ hơn cống vào D" + maxInD + ".");
                        }
                    }

                    // Đáy cống nhỏ không thấp hơn đáy cống lớn (mọi cống nối vào giếng)
                    var byD = connected.Select(p => new { P = p, Inv = TnPipeMath.InvertAt(p, s.Name)!.Value }).ToList();
                    foreach (var small in byD)
                    {
                        var lower = byD.Where(b => b.P.DiameterMm > small.P.DiameterMm && small.Inv < b.Inv - tol).OrderBy(b => b.Inv).LastOrDefault();
                        if (lower != null)
                            Add(TnSeverity.CanhBao, TnIssueKind.DayCongNhoThapHon, small.Inv, lower.Inv, "m",
                                Role(small.P) + " " + small.P.Name + " D" + small.P.DiameterMm + " đáy " + F(small.Inv, 3) + " thấp hơn "
                                + Role(lower.P).ToLowerInvariant() + " " + lower.P.Name + " D" + lower.P.DiameterMm + " đáy " + F(lower.Inv, 3)
                                + " (" + F((lower.Inv - small.Inv) * 1000, 0) + " mm). "
                                + (incoming.Contains(small.P) && incoming.Contains(lower.P)
                                    ? "Hai cống cùng chảy vào giếng: nước từ cống lớn có thể dâng ngược vào cống nhỏ; thường nối theo đỉnh cống hoặc mực nước."
                                    : "Cống nhỏ đặt thấp hơn cống lớn nối cùng giếng; thường nối theo đỉnh cống hoặc mực nước."));
                    }
                }

                if (input.CheckCrownJoin && incoming.Count > 0 && outgoing.Count > 0)
                {
                    double minCrownIn = incoming.Min(p => TnPipeMath.InvertAt(p, s.Name)!.Value + p.InnerHeight);
                    foreach (var o in outgoing)
                    {
                        double crown = TnPipeMath.InvertAt(o, s.Name)!.Value + o.InnerHeight;
                        if (crown > minCrownIn + tol)
                            Add(TnSeverity.CanhBao, TnIssueKind.NoiDinhSai, crown, minCrownIn, "m",
                                "Đỉnh trong cống ra " + o.Name + " " + F(crown, 3) + " cao hơn đỉnh cống vào thấp nhất " + F(minCrownIn, 3) + ".");
                    }
                }
            }
        }

        private static string F(double v, int digits) => v.ToString("N" + digits, CultureInfo.CurrentCulture);
    }
}
