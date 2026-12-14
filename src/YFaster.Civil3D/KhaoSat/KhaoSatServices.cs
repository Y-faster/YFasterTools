using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.Geometry;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Core.Export;
using YFaster.Core.KhaoSat;
using YFaster.Core.Services;
using AcDb = Autodesk.AutoCAD.DatabaseServices;
using CivilDb = Autodesk.Civil.DatabaseServices;

namespace YFaster.Civil3D.KhaoSat
{
    /// <summary>YT_KS_NHAPDIEM: đọc tệp điểm, soát, tạo COGO point và Point Group.</summary>
    public sealed class ImportPointsService : CommandService<ImportPointsInput, ImportPointsResult>
    {
        public override string CommandName => "YT_KS_NHAPDIEM";
        public override CommandAccess Access => CommandAccess.Write;

        protected override ImportPointsResult Execute(ImportPointsInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            if (string.IsNullOrWhiteSpace(input.FilePath) || !File.Exists(input.FilePath))
                throw new ServiceException("Không tìm thấy tệp điểm: " + input.FilePath);

            var parsed = PointFileParser.ParseFile(input.FilePath, input.Order, input.Delimiter);
            var res = new ImportPointsResult
            {
                ParsedCount = parsed.Points.Count,
                Order = parsed.Order,
                Delimiter = parsed.Delimiter,
                ParseErrors = parsed.Errors,
                Notes = parsed.Notes,
                Check = PointChecker.Check(parsed.Points, input.Check),
                PointGroupName = string.IsNullOrWhiteSpace(input.PointGroupName)
                    ? Path.GetFileNameWithoutExtension(input.FilePath) : input.PointGroupName!.Trim(),
            };
            if (parsed.Points.Count == 0) throw new ServiceException("Tệp không có điểm hợp lệ nào.");

            if (input.StopOnErrors && res.Check.ErrorCount > 0)
            {
                context.Warn("Dừng: soát điểm có " + res.Check.ErrorCount + " lỗi (StopOnErrors). Chưa tạo điểm nào.");
                return res;
            }
            if (context.DryRun)
            {
                context.Info("Xem trước: sẽ tạo " + parsed.Points.Count + " COGO point trong nhóm \"" + res.PointGroupName + "\".");
                return res;
            }

            CreatePoints(ctx, context, parsed.Points, res);
            return res;
        }

        /// <summary>Tạo COGO point (tên, mô tả) và đưa vào Point Group res.PointGroupName; ghi số hiệu vào res.</summary>
        internal static void CreatePoints(AcadServiceContext ctx, ServiceContext context, List<SurveyPoint> points, ImportPointsResult res)
        {
            var doc = CivilHelpers.CivilDoc(ctx);
            var tr = ctx.Transaction;
            var numbers = new List<uint>();
            int renameFailed = 0;
            foreach (var p in points)
            {
                AcDb.ObjectId id = doc.CogoPoints.Add(new Point3d(p.Easting, p.Northing, p.Elevation), p.Description ?? string.Empty, true);
                var cp = (CivilDb.CogoPoint)tr.GetObject(id, AcDb.OpenMode.ForWrite);
                if (!string.IsNullOrWhiteSpace(p.Name))
                {
                    try { cp.PointName = p.Name; }
                    catch (Exception) { renameFailed++; } // trùng tên điểm đã có trong bản vẽ
                }
                numbers.Add(cp.PointNumber);
            }
            res.CreatedCount = numbers.Count;
            if (numbers.Count == 0) return;
            res.FirstPointNumber = numbers.Min();
            res.LastPointNumber = numbers.Max();
            if (renameFailed > 0)
                context.Warn(renameFailed + " điểm không đặt được tên (trùng tên điểm có sẵn trong bản vẽ): giữ tên mặc định.");

            AddToPointGroup(ctx, res.PointGroupName, numbers);
            context.Info("Đã tạo " + res.CreatedCount + " COGO point (số " + res.FirstPointNumber + "–" + res.LastPointNumber
                         + "), nhóm \"" + res.PointGroupName + "\".");
        }

        /// <summary>Tạo Point Group (hoặc thêm vào nhóm có sẵn dùng truy vấn chuẩn) với danh sách số hiệu điểm.</summary>
        private static void AddToPointGroup(AcadServiceContext ctx, string name, List<uint> numbers)
        {
            var doc = CivilHelpers.CivilDoc(ctx);
            string ranges = Ranges(numbers);
            AcDb.ObjectId pgId = doc.PointGroups.Contains(name) ? doc.PointGroups[name] : doc.PointGroups.Add(name);
            var pg = (CivilDb.PointGroup)ctx.Transaction.GetObject(pgId, AcDb.OpenMode.ForWrite);
            var query = pg.GetQuery() as CivilDb.StandardPointGroupQuery ?? new CivilDb.StandardPointGroupQuery();
            query.IncludeNumbers = string.IsNullOrWhiteSpace(query.IncludeNumbers) ? ranges : query.IncludeNumbers + "," + ranges;
            pg.SetQuery(query);
            pg.Update();
        }

        /// <summary>Gộp số hiệu thành chuỗi khoảng "1-50,53,60-61".</summary>
        internal static string Ranges(IEnumerable<uint> numbers)
        {
            var s = numbers.Distinct().OrderBy(n => n).ToList();
            var sb = new StringBuilder();
            for (int i = 0; i < s.Count; i++)
            {
                uint start = s[i];
                while (i + 1 < s.Count && s[i + 1] == s[i] + 1) i++;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(start.ToString(CultureInfo.InvariantCulture));
                if (s[i] != start) sb.Append('-').Append(s[i].ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }
    }

    /// <summary>YT_KS_CHUDIEM: chữ cao độ (TEXT/MTEXT) → COGO point.</summary>
    public sealed class TextToPointsService : CommandService<TextToPointsInput, ImportPointsResult>
    {
        public override string CommandName => "YT_KS_CHUDIEM";
        public override CommandAccess Access => CommandAccess.Write;

        protected override ImportPointsResult Execute(TextToPointsInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var conv = TextElevation.ToPoints(CivilHelpers.ReadTexts(ctx, input.Handles), input.Layers);
            if (conv.Points.Count == 0) throw new ServiceException("Không có chữ cao độ nào (TEXT/MTEXT chứa một số) trong phạm vi đã chọn.");
            var res = new ImportPointsResult
            {
                ParsedCount = conv.Points.Count,
                Notes = conv.Notes,
                Check = PointChecker.Check(conv.Points, input.Check),
                PointGroupName = string.IsNullOrWhiteSpace(input.PointGroupName) ? "CHU_CAO_DO" : input.PointGroupName.Trim(),
            };
            if (context.DryRun)
            {
                context.Info("Xem trước: sẽ tạo " + conv.Points.Count + " COGO point từ chữ cao độ.");
                return res;
            }
            ImportPointsService.CreatePoints(ctx, context, conv.Points, res);
            return res;
        }
    }

    /// <summary>YT_KS_SOATDIEM: soát điểm từ tệp hoặc COGO point.</summary>
    public sealed class CheckPointsService : CommandService<CheckPointsInput, CheckPointsResult>
    {
        public override string CommandName => "YT_KS_SOATDIEM";
        public override CommandAccess Access => CommandAccess.ReadOnly;

        protected override CheckPointsResult Execute(CheckPointsInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var res = new CheckPointsResult();
            var pts = CivilHelpers.ReadPoints(ctx, input.Points, res.ParseErrors, res.Notes);
            res.Check = PointChecker.Check(pts, input.Options);
            return res;
        }
    }

    /// <summary>YT_KS_TAOMAT: dựng TinSurface từ điểm (đã lọc điểm trống/trùng).</summary>
    public sealed class BuildSurfaceService : CommandService<BuildSurfaceInput, BuildSurfaceResult>
    {
        public override string CommandName => "YT_KS_TAOMAT";
        public override CommandAccess Access => CommandAccess.Write;

        protected override BuildSurfaceResult Execute(BuildSurfaceInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            if (string.IsNullOrWhiteSpace(input.SurfaceName)) throw new ServiceException("Chưa nhập tên mặt.");
            string name = input.SurfaceName.Trim();
            if (CivilHelpers.FindSurface(ctx, name) != null)
                throw new ServiceException("Đã có mặt tên \"" + name + "\". Chọn tên khác (lệnh không ghi đè mặt có sẵn).");

            var res = new BuildSurfaceResult { SurfaceName = name };
            var errors = new List<PointParseError>();
            var pts = CivilHelpers.ReadPoints(ctx, input.Points, errors, res.Notes);
            if (errors.Count > 0) res.Notes.Add(errors.Count + " dòng trong tệp không đọc được (bỏ qua).");
            res.InputPointCount = pts.Count;

            var check = PointChecker.Check(pts, new PointCheckOptions
            {
                DuplicateTolerance = input.DuplicateTolerance,
                SpikeThreshold = null,
                FlagEmptyElevation = input.ExcludeEmptyElevation,
            });
            var drop = new HashSet<int>();
            var byKey = pts.Select((p, i) => new { p, i }).ToList();
            foreach (var issue in check.Issues)
            {
                bool dropIt = (input.ExcludeEmptyElevation && issue.Kind == PointIssueKind.CaoDoTrong)
                              || (input.ExcludeDuplicates && (issue.Kind == PointIssueKind.TrungViTri || issue.Kind == PointIssueKind.TrungViTriKhacCao));
                if (!dropIt) continue;
                // Điểm của issue là điểm sau (điểm đầu được giữ); khớp theo tên + tọa độ
                var hit = byKey.FirstOrDefault(x => !drop.Contains(x.i) && x.p.Name == issue.PointName
                                                    && x.p.Easting == issue.Easting && x.p.Northing == issue.Northing && x.p.Elevation == issue.Elevation);
                if (hit == null) continue;
                drop.Add(hit.i);
                if (issue.Kind == PointIssueKind.CaoDoTrong) res.ExcludedEmpty++; else res.ExcludedDuplicates++;
            }
            var used = pts.Where((p, i) => !drop.Contains(i)).ToList();
            res.UsedPointCount = used.Count;
            if (used.Count < 3) throw new ServiceException("Cần ít nhất 3 điểm hợp lệ để dựng mặt (còn " + used.Count + ").");
            res.MinElevation = used.Min(p => p.Elevation);
            res.MaxElevation = used.Max(p => p.Elevation);

            if (context.DryRun)
            {
                context.Info("Xem trước: sẽ dựng mặt \"" + name + "\" từ " + used.Count + " điểm.");
                return res;
            }

            var doc = CivilHelpers.CivilDoc(ctx);
            AcDb.ObjectId surfId;
            if (!string.IsNullOrWhiteSpace(input.StyleName))
            {
                if (!doc.Styles.SurfaceStyles.Contains(input.StyleName))
                    throw new ServiceException("Không có Surface Style \"" + input.StyleName + "\".");
                surfId = CivilDb.TinSurface.Create(name, doc.Styles.SurfaceStyles[input.StyleName]);
            }
            else
            {
                surfId = CivilDb.TinSurface.Create(ctx.Database, name);
            }

            var tin = (CivilDb.TinSurface)ctx.Transaction.GetObject(surfId, AcDb.OpenMode.ForWrite);
            if (input.MaxEdgeLength.HasValue && input.MaxEdgeLength.Value > 0)
            {
                tin.BuildOptions.UseMaximumTriangleLength = true;
                tin.BuildOptions.MaximumTriangleLength = input.MaxEdgeLength.Value;
            }
            var coll = new Point3dCollection();
            foreach (var p in used) coll.Add(new Point3d(p.Easting, p.Northing, p.Elevation));
            tin.AddVertices(coll);
            tin.Rebuild();
            res.Handle = tin.Handle.ToString();
            context.Info("Đã dựng mặt \"" + name + "\" từ " + used.Count + " điểm (bỏ " + res.ExcludedEmpty + " điểm cao độ trống, "
                         + res.ExcludedDuplicates + " điểm trùng).");
            return res;
        }
    }

    /// <summary>YT_KS_BANGTOADO: bảng tọa độ, ghi .xlsx nếu có đường dẫn.</summary>
    public sealed class CoordinateTableService : CommandService<CoordinateTableInput, CoordinateTableResult>
    {
        public override string CommandName => "YT_KS_BANGTOADO";
        public override CommandAccess Access => CommandAccess.ReadOnly;

        protected override CoordinateTableResult Execute(CoordinateTableInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var res = new CoordinateTableResult();
            var pts = CivilHelpers.ReadPoints(ctx, input.Points, res.ParseErrors, res.Notes);
            res.Rows = CoordinateTable.Build(pts, input.SortByName);
            res.Count = res.Rows.Count;
            if (!string.IsNullOrWhiteSpace(input.ExcelPath))
            {
                // Ghi tệp ngoài bản vẽ: vẫn ghi khi dry-run? Không — dry-run chỉ báo.
                if (context.DryRun)
                {
                    context.Info("Xem trước: sẽ ghi " + res.Count + " dòng vào " + input.ExcelPath);
                }
                else
                {
                    var wb = new XlsxWorkbook();
                    CoordinateTable.ToSheet(wb, res.Rows, input.Title, input.CoordinateDecimals, input.ElevationDecimals);
                    wb.Save(input.ExcelPath!);
                    res.ExcelPath = input.ExcelPath!;
                    context.Info("Đã ghi bảng tọa độ: " + input.ExcelPath);
                }
            }
            return res;
        }
    }
}
