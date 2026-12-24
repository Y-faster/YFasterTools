using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using YFaster.AutoCAD.Infrastructure;
using YFaster.Civil3D.Common;
using YFaster.Core.CapNuoc;
using YFaster.Core.Json;
using YFaster.Core.Services;

namespace YFaster.Civil3D.CapNuoc
{
    /// <summary>YT_CN_THONGKE: bảng ống, phụ kiện, thiết bị, tổng hợp và khối lượng hào. Chỉ đọc bản vẽ; ghi .xlsx nếu có ExcelPath.</summary>
    public sealed class WaterScheduleService : CommandService<WaterScheduleInput, WaterScheduleResult>
    {
        public override string CommandName => "YT_CN_THONGKE";
        public override CommandAccess Access => CommandAccess.ReadOnly;

        protected override WaterScheduleResult Execute(WaterScheduleInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var ground = string.IsNullOrWhiteSpace(input.GroundSurfaceName) ? null : CivilHelpers.RequireSurface(ctx, input.GroundSurfaceName, "đất");
            var snap = CnReader.Read(ctx, input.NetworkNames, ground, input.SampleStep, input.IncludeRawProperties);
            // Loại đã nhớ trên máy áp dụng cả khi gọi không qua hộp thoại; loại gửi kèm lần này được ưu tiên
            var rules = CnKindStore.Load();
            rules.AddRange(input.KindRules ?? new List<CnKindRule>());
            WaterScheduleResult res;
            try
            {
                res = WaterSchedule.Build(snap.Pipes, snap.Parts, new WaterScheduleInput { Use2DLength = input.Use2DLength, Trench = input.Trench, KindRules = rules });
            }
            catch (ArgumentException ex)
            {
                throw new ServiceException(ex.Message, ex);
            }
            res.RawProperties = snap.RawProperties;
            if (res.Trench.Compute && res.TrenchPipeCount > 0)
                res.Notes.Add("Cao độ đất tính hào lấy trên " + (ground == null ? "mặt tham chiếu của từng ống." : "mặt " + input.GroundSurfaceName + "."));
            if (!string.IsNullOrWhiteSpace(input.ExcelPath) && !context.DryRun)
            {
                WaterSchedule.ToWorkbook(res).Save(input.ExcelPath!);
                res.ExcelPath = input.ExcelPath!;
            }
            context.Info(res.Pipes.Count + " ống, tổng " + res.TotalLength.ToString("N2", CultureInfo.CurrentCulture) + " m; "
                         + snap.Parts.Count + " phụ kiện và thiết bị.");
            return res;
        }
    }

    /// <summary>Loại phụ kiện người dùng đã gán, nhớ giữa các phiên: %LOCALAPPDATA%\YFaster\cn-phan-loai.json.</summary>
    internal static class CnKindStore
    {
        public static string FilePath => Path.Combine(Path.GetDirectoryName(StandardsProvider.OverridePath) ?? string.Empty, "cn-phan-loai.json");

        public static List<CnKindRule> Load() => TryLoad(out var rules) ? rules : new List<CnKindRule>();

        /// <summary>false = tệp có nhưng không đọc được (khác với chưa có tệp).</summary>
        private static bool TryLoad(out List<CnKindRule> rules)
        {
            rules = new List<CnKindRule>();
            try
            {
                if (File.Exists(FilePath))
                    rules = JsonDto.Deserialize<RuleFile>(File.ReadAllText(FilePath)).Items.Where(r => r != null && !string.IsNullOrEmpty(r.Key)).ToList();
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Không đọc được " + FilePath, ex);
                return false;
            }
        }

        /// <summary>
        /// Thay loại của các họ <paramref name="shownKeys"/> bằng <paramref name="rules"/> (họ không có trong rules = bỏ gán).
        /// Tệp cũ không đọc được thì không ghi đè, để không mất các loại đã gán; trả false.
        /// </summary>
        public static bool Update(IEnumerable<string> shownKeys, IReadOnlyList<CnKindRule> rules)
        {
            if (!TryLoad(out var all)) return false;
            try
            {
                var shown = new HashSet<string>(shownKeys, StringComparer.OrdinalIgnoreCase);
                if (all.RemoveAll(x => shown.Contains(x.Key)) == 0 && rules.Count == 0) return true;
                all.AddRange(rules);
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, JsonDto.Serialize(new RuleFile { Items = all }), new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Không lưu được " + FilePath, ex);
                return false;
            }
        }

        internal sealed class RuleFile
        {
            public List<CnKindRule> Items { get; set; } = new List<CnKindRule>();
        }
    }
}
