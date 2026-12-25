using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using YFaster.AutoCAD.CapDien;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Civil3D.GiaoThong;
using YFaster.Civil3D.SanNen;
using YFaster.Core;
using YFaster.Core.CapDien;
using YFaster.Core.GiaoThong;
using YFaster.Core.Services;
using YFaster.Core.ThoatNuoc;
using CivilDb = Autodesk.Civil.DatabaseServices;

namespace YFaster.Civil3D.CapDien
{
    /// <summary>YT_CD_COT: rải cột theo tuyến, thêm cột tại điểm, đưa cột về đúng lý trình sau khi tuyến thay đổi.</summary>
    public sealed class PoleLayoutService : CommandService<PoleLayoutInput, PoleLayoutResult>
    {
        /// <summary>Lệch dưới giá trị này (m) coi là cùng vị trí.</summary>
        private const double SamePlace = 0.001;

        public override string CommandName => "YT_CD_COT";
        public override CommandAccess Access => CommandAccess.Write;

        /// <summary>Một cột trong bản vẽ hoặc sắp tạo, cùng dòng của nó trong bảng.</summary>
        private sealed class Item
        {
            public PoleRow Row = new PoleRow();
            public PoleTag Tag = new PoleTag();
            /// <summary>Null = cột mới.</summary>
            public BlockReference? Ref;
            public CivilDb.Alignment? Alignment;
            /// <summary>Id tuyến (Null = mất tuyến). So sánh tuyến bằng id, không bằng đối tượng .NET.</summary>
            public ObjectId Route => Alignment == null ? ObjectId.Null : Alignment.ObjectId;
            /// <summary>Người dùng đã dời cột sau lần lệnh đặt gần nhất. Dòng bảng khi đó ghi lý trình theo vị trí thật.</summary>
            public bool Moved;
            /// <summary>Bản sao của một cột khác (chép block thì dữ liệu cũng bị chép): không chiếm chỗ, không đánh số.</summary>
            public bool Copy;
            /// <summary>Cột và tuyến được dời cùng nhau: vị trí vẫn đúng theo tuyến, chỉ cần ghi lại tọa độ.</summary>
            public bool Carried;
            /// <summary>Cần ghi vị trí mới (cột cũ).</summary>
            public bool Relocate;
        }

        protected override PoleLayoutResult Execute(PoleLayoutInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            input.Alignments ??= new List<PoleTarget>();
            input.Points ??= new List<PolePoint>();
            input.BlockName = (input.BlockName ?? string.Empty).Trim();
            try
            {
                PolePlanner.Validate(input);
                var res = new PoleLayoutResult();
                var items = ReadPoles(ctx);
                List<Item> touched;
                switch (input.Action)
                {
                    case PoleAction.ThemCot: touched = Add(ctx, input, items); break;
                    case PoleAction.CapNhat: touched = Refresh(ctx, input, items, res); break;
                    default: touched = Layout(ctx, input, items, res); break;
                }
                Finish(ctx, input, items, touched, res);
                res.ExcelPath = CdExcel.Write(context, input.ExcelPath, () => PoleTable.ToWorkbook(res));
                foreach (string n in res.Notes) context.Warn(n);
                context.Info((context.DryRun ? "Xem trước: " : string.Empty) + res.Created + " cột mới, xóa " + res.Erased + ", cập nhật " + res.Updated + ", giữ nguyên " + res.KeptMoved + " cột đã dời tay.");
                return res;
            }
            catch (ArgumentException ex)
            {
                throw new ServiceException(ex.Message, ex);
            }
        }

        // ---------- đọc ----------

        private static List<Item> ReadPoles(AcadServiceContext ctx)
        {
            var als = AlignmentReader.All(ctx);
            var byHandle = als.ToDictionary(a => a.Handle.ToString(), StringComparer.OrdinalIgnoreCase);
            var byName = new Dictionary<string, CivilDb.Alignment>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in als) byName[a.Name] = a;

            var list = new List<Item>();
            foreach (var id in CdReader.Ids(ctx, null))
            {
                if (id.ObjectClass.DxfName != "INSERT" || !(ctx.Transaction.GetObject(id, OpenMode.ForRead) is BlockReference br)) continue;
                var tag = CdXData.ReadPole(br);
                if (tag == null) continue;
                // Tuyến xóa rồi vẽ lại cùng tên có handle khác: tìm theo tên
                if (!byHandle.TryGetValue(tag.AlignmentHandle, out var al)) byName.TryGetValue(tag.AlignmentName, out al);
                var it = new Item { Tag = tag, Ref = br, Alignment = al, Moved = CdReader.IsMoved(br, tag) };
                if (it.Moved && al != null && tag.Station >= al.StartingStation - SamePlace && tag.Station <= al.EndingStation + SamePlace)
                {
                    // Lý trình cuối tuyến có thể lệch phần rất nhỏ sau khi dời tuyến
                    var p = At(al, Math.Min(Math.Max(tag.Station, al.StartingStation), al.EndingStation), tag.Offset);
                    it.Carried = Math.Abs(p.X - br.Position.X) <= 0.01 && Math.Abs(p.Y - br.Position.Y) <= 0.01;
                    if (it.Carried) it.Moved = false;
                }
                it.Row = new PoleRow
                {
                    AlignmentName = al?.Name ?? tag.AlignmentName, Side = tag.Side, Name = tag.PoleName, Station = tag.Station, Offset = tag.Offset,
                    Northing = br.Position.Y, Easting = br.Position.X, Status = PoleStatus.GiuNguyen, Handle = br.Handle.ToString(),
                };
                if (it.Moved)
                {
                    it.Row.Status = PoleStatus.DaDoiTay;
                    it.Row.Note = "Lý trình đã ghi " + StationFormatter.Format(tag.Station);
                    if (al != null && Project(al, br.Position.X, br.Position.Y, out double sta, out double off))
                    {
                        it.Row.Station = sta;
                        it.Row.Offset = off;
                    }
                }
                list.Add(it);
            }
            // Cột chép ra mang handle của cột gốc. Block chép nằm đúng chỗ đã ghi được thay cột gốc khi cột gốc không còn ở đó
            // (đã xóa, cắt dán tại chỗ, hoặc đã dời đi); còn lại là bản sao.
            var own = new HashSet<string>(list.Where(i => i.Tag.Self == i.Ref!.Handle.ToString()).Select(i => i.Tag.Self));
            var slots = new HashSet<string>(list.Where(i => !i.Moved && i.Tag.Self == i.Ref!.Handle.ToString()).Select(Slot));
            foreach (var i in list.Where(i => !i.Carried && i.Tag.Self != i.Ref!.Handle.ToString()))
            {
                i.Copy = i.Moved || !slots.Add(Slot(i));
                if (!i.Copy && own.Contains(i.Tag.Self)) i.Row.Name = string.Empty; // cột gốc còn giữ tên cũ
            }
            return list;
        }

        private static bool Project(CivilDb.Alignment al, double x, double y, out double station, out double offset)
        {
            station = offset = 0;
            try
            {
                al.StationOffset(x, y, ref station, ref offset);
                return true;
            }
            catch (Exception)
            {
                return false; // hình chiếu nằm ngoài đầu, cuối tuyến
            }
        }

        private static PoleTrack Track(CivilDb.Alignment al, List<string> notes)
            => new PoleTrack(al.Name, al.StartingStation, al.EndingStation, AlignmentReader.Read(al, notes).Segments, (s, o) => At(al, s, o));

        private static Core.Geometry.Pt2 At(CivilDb.Alignment al, double station, double offset)
        {
            double e = 0, n = 0;
            al.PointLocation(station, offset, ref e, ref n);
            return new Core.Geometry.Pt2(e, n);
        }

        // ---------- rải cột ----------

        private static List<Item> Layout(AcadServiceContext ctx, PoleLayoutInput input, List<Item> items, PoleLayoutResult res)
        {
            if (input.Alignments.Count == 0) throw new ServiceException("Chưa chọn tuyến nào.");
            var targets = input.Alignments.Select(t => (Target: t, Al: AlignmentReader.RequireAlignment(ctx, t.AlignmentName))).ToList();
            var twice = targets.GroupBy(t => t.Al.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
            if (twice != null) throw new ServiceException("Tuyến " + twice.Key + " có hai lần trong danh sách. Chạy từng đoạn riêng.");

            var junctions = new List<ExtraStake>();
            if (input.BreakAtJunctions)
            {
                junctions = JunctionReader.Find(ctx, new StakeoutInput { AutoIntersections = true, AutoCurbReturns = false }, targets.Select(t => t.Al.Name), res.Notes)
                    .Where(j => j.Kind == StakeKind.NutGiao).ToList();
                foreach (var t in targets.Where(t => !junctions.Any(j => SameName(j.AlignmentName, t.Al.Name))))
                    res.Notes.Add("Tuyến " + t.Al.Name + ": không tìm thấy nút giao nào để ngắt.");
            }

            foreach (var (target, al) in targets)
            {
                var plan = PolePlanner.Plan(Track(al, res.Notes), target.StartStation, target.EndStation,
                                            junctions.Where(j => SameName(j.AlignmentName, al.Name)).Select(j => j.Station), input);
                res.Notes.AddRange(plan.Notes);
                res.Intervals.AddRange(plan.Intervals);

                double s0 = Math.Max(al.StartingStation, target.StartStation ?? al.StartingStation) - 0.01, s1 = Math.Min(al.EndingStation, target.EndStation ?? al.EndingStation) + 0.01;
                var cut = junctions.Where(j => SameName(j.AlignmentName, al.Name) && j.Station + input.JunctionGap > s0 + 0.01 && j.Station - input.JunctionGap < s1 - 0.01).ToList();
                if (cut.Count > 0)
                    res.Notes.Add("Tuyến " + al.Name + ": ngắt tại " + cut.Count + " nút, " + string.Join(", ", cut.Take(10).Select(j => StationFormatter.Format(j.Station) + " (" + j.Note + ")"))
                                  + (cut.Count > 10 ? "..." : string.Empty) + ".");
                var sides = Sides(input.Arrangement);
                var here = items.Where(i => i.Route == al.ObjectId && !i.Copy && sides.Contains(i.Row.Side) && i.Row.Station >= s0 && i.Row.Station <= s1).ToList();
                var erased = new List<PoleTag>();
                if (input.ReplaceOld)
                {
                    int other = here.Count(i => !i.Moved && !i.Tag.Manual && !plan.Spots.Any(s => s.Side == i.Row.Side && Math.Abs(s.Offset - i.Tag.Offset) < 0.01));
                    if (other > 0) res.Notes.Add("Tuyến " + al.Name + ": trong số cột cũ bị xóa có " + other + " cột cách tim khác hàng mới. Nếu đó là hàng cột riêng, hoàn tác rồi bỏ chọn Xóa cột cũ.");
                    foreach (var i in here.Where(i => !i.Moved && !i.Tag.Manual).ToList())
                    {
                        Unlocked(ctx, i.Ref!).Erase();
                        items.Remove(i);
                        here.Remove(i);
                        erased.Add(i.Tag);
                        res.Erased++;
                    }
                    // Block chép chồng đúng lên cột gốc: xóa, nếu không sẽ có hai cột tại một chỗ
                    var stacked = items.Where(i => i.Route == al.ObjectId && i.Copy && !i.Moved && sides.Contains(i.Row.Side) && i.Row.Station >= s0 && i.Row.Station <= s1).ToList();
                    foreach (var i in stacked)
                    {
                        Unlocked(ctx, i.Ref!).Erase();
                        items.Remove(i);
                        res.Erased++;
                    }
                    if (stacked.Count > 0) res.Notes.Add("Tuyến " + al.Name + ": xóa " + stacked.Count + " block chép chồng đúng lên cột gốc.");
                }
                res.KeptMoved += here.Count(i => i.Moved);
                // Không xóa cột cũ = đang rải thêm hàng: cột dời tay của hàng cách tim khác không thay vị trí của hàng mới
                var kept = items.Where(i => i.Ref != null && i.Route == al.ObjectId && !i.Copy && sides.Contains(i.Row.Side) && !FarOff(i, input.Spacing / 2)
                                            && (input.ReplaceOld || !i.Moved || i.Tag.Placed || plan.Spots.Any(s => s.Side == i.Tag.Side && Math.Abs(s.Offset - i.Tag.Offset) < PolePlanner.MinSpacing))).ToList();
                int skip = Occupy(plan, kept.Where(here.Contains), input);
                // Cột ngoài đoạn đang rải vẫn thay vị trí chuẩn nó đã rời đi, nhưng không thay chỗ của cột vừa xóa để rải lại
                var again = plan.Spots.Where(s => erased.Any(t => t.Side == s.Side && Math.Abs(t.Station - s.Station) < input.Spacing / 2 && Math.Abs(t.Offset - s.Offset) < input.Spacing / 2)).ToList();
                plan.Spots.RemoveAll(again.Contains);
                skip += Occupy(plan, kept.Where(i => !here.Contains(i)), input);
                plan.Spots.AddRange(again);
                if (skip > 0) res.Notes.Add("Tuyến " + al.Name + ": bỏ " + skip + " vị trí mới vì đã có cột được giữ (cột dời tay, cột thêm tay hoặc cột cũ).");

                foreach (var s in plan.Spots) items.Add(NewItem(al, s.Station, s.Offset, s.Side, At(al, s.Station, s.Offset), input, false));
            }
            int copies = items.Count(i => i.Copy && targets.Any(t => t.Al.ObjectId == i.Route));
            if (copies > 0) res.Notes.Add(copies + " cột là bản sao của cột khác: không tính vào hàng cột, không đánh số. Cập nhật với Nhận vị trí mới để biến thành cột riêng.");
            return items.Where(i => i.Alignment != null && !i.Copy && targets.Any(t => t.Al.ObjectId == i.Route)).ToList();
        }

        private static int Occupy(PolePlan plan, IEnumerable<Item> kept, PoleLayoutInput input)
            => PolePlanner.SkipOccupied(plan, kept.Select(i => (i.Row.Station, i.Row.Offset, i.Row.Side, (i.Moved && !i.Tag.Manual) || i.Tag.Placed)), input.Spacing);

        /// <summary>Cột dời ra ngoài đầu tuyến (không chiếu được, bảng còn giữ lý trình cũ) và cách chỗ cũ quá <paramref name="limit"/> m.</summary>
        private static bool FarOff(Item i, double limit)
        {
            if (!i.Moved || i.Ref == null || Project(i.Alignment!, i.Ref.Position.X, i.Ref.Position.Y, out _, out _)) return false;
            double dx = i.Ref.Position.X - i.Tag.X, dy = i.Ref.Position.Y - i.Tag.Y;
            return Math.Sqrt((dx * dx) + (dy * dy)) > limit;
        }

        private static PoleSide[] Sides(PoleArrangement a)
        {
            switch (a)
            {
                case PoleArrangement.BenTrai: return new[] { PoleSide.Trai };
                case PoleArrangement.BenPhai: return new[] { PoleSide.Phai };
                case PoleArrangement.DaiPhanCach: return new[] { PoleSide.Giua };
                default: return new[] { PoleSide.Trai, PoleSide.Phai };
            }
        }

        private static bool SameName(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static Item NewItem(CivilDb.Alignment al, double station, double offset, PoleSide side, Core.Geometry.Pt2 at, PoleLayoutInput input, bool manual)
        {
            var tag = new PoleTag
            {
                AlignmentHandle = al.Handle.ToString(), AlignmentName = al.Name, Side = side, Station = station, Offset = offset, X = at.X, Y = at.Y,
                RotateToRoad = input.RotateToRoad, ExtraRotation = input.RotationDeg * Math.PI / 180, Manual = manual,
            };
            tag.Rotation = RuleRotation(al, tag);
            return new Item
            {
                Alignment = al, Tag = tag,
                Row = new PoleRow { AlignmentName = al.Name, Side = side, Station = station, Offset = offset, Northing = at.Y, Easting = at.X, Status = PoleStatus.Moi },
            };
        }

        /// <summary>Góc block (rad) theo quy tắc: trục Y hướng vào tim tuyến; cột ở dải phân cách hướng sang trái.</summary>
        private static double RuleRotation(CivilDb.Alignment al, PoleTag t)
        {
            if (!t.RotateToRoad) return t.ExtraRotation;
            double toward = t.Side == PoleSide.Giua || Math.Abs(t.Offset) < 1e-6 ? t.Offset - 1 : t.Offset - Math.Sign(t.Offset);
            var a = At(al, t.Station, t.Offset);
            var b = At(al, t.Station, toward);
            return Math.Atan2(b.Y - a.Y, b.X - a.X) - (Math.PI / 2) + t.ExtraRotation;
        }

        // ---------- thêm cột ----------

        private static List<Item> Add(AcadServiceContext ctx, PoleLayoutInput input, List<Item> items)
        {
            if (input.Points.Count == 0) throw new ServiceException("Chưa có điểm đặt cột.");
            var als = input.Alignments.Count > 0
                ? input.Alignments.Select(t => AlignmentReader.RequireAlignment(ctx, t.AlignmentName)).ToList()
                : AlignmentReader.All(ctx).Where(CdRouteLocator.IsRoute).ToList();
            if (als.Count == 0) throw new ServiceException("Bản vẽ chưa có tuyến tim đường nào.");
            var hit = new HashSet<ObjectId>();
            foreach (var p in input.Points)
            {
                CivilDb.Alignment? best = null;
                double station = 0, offset = 0;
                foreach (var al in als)
                    if (Project(al, p.Easting, p.Northing, out double s, out double o) && (best == null || Math.Abs(o) < Math.Abs(offset)))
                    {
                        best = al;
                        station = s;
                        offset = o;
                    }
                if (best == null)
                    throw new ServiceException("Điểm X = " + p.Northing.ToString("N3", CultureInfo.CurrentCulture) + ", Y = " + p.Easting.ToString("N3", CultureInfo.CurrentCulture)
                                               + " không chiếu vuông góc được lên tuyến nào.");
                items.Add(NewItem(best, station, offset, SideOf(offset), new Core.Geometry.Pt2(p.Easting, p.Northing), input, true));
                hit.Add(best.ObjectId);
            }
            return items.Where(i => i.Alignment != null && !i.Copy && hit.Contains(i.Route)).ToList();
        }

        private static PoleSide SideOf(double offset) => Math.Abs(offset) < 0.05 ? PoleSide.Giua : offset < 0 ? PoleSide.Trai : PoleSide.Phai;

        // ---------- cập nhật ----------

        private static List<Item> Refresh(AcadServiceContext ctx, PoleLayoutInput input, List<Item> items, PoleLayoutResult res)
        {
            var only = input.Alignments.Select(t => AlignmentReader.RequireAlignment(ctx, t.AlignmentName).ObjectId).ToList();
            var touched = items.Where(i => only.Count == 0 || (i.Alignment != null && only.Contains(i.Route))).ToList();
            if (touched.Count == 0) throw new ServiceException("Không có cột nào do YT_CD_COT rải trên tuyến đã chọn.");

            var standing = touched.Where(i => !i.Moved && !i.Copy).ToList();
            int copies = 0;
            foreach (var i in touched)
            {
                if (i.Alignment == null)
                {
                    i.Row.Status = PoleStatus.NgoaiTuyen;
                    i.Row.Note = "Không còn tuyến " + i.Tag.AlignmentName + " trong bản vẽ";
                    continue;
                }
                var pos = i.Ref!.Position;
                if (i.Moved && input.MovedPoles == MovedPoleChoice.GiuNguyen) { res.KeptMoved++; continue; }
                if (i.Moved && input.MovedPoles == MovedPoleChoice.NhanViTriMoi)
                {
                    if (!Project(i.Alignment, pos.X, pos.Y, out double sta, out double off))
                    {
                        i.Row.Note = "Vị trí mới nằm ngoài tuyến, giữ nguyên";
                        res.KeptMoved++;
                        continue;
                    }
                    i.Tag.Station = sta;
                    i.Tag.Offset = off;
                    i.Tag.Side = SideOf(off);
                    i.Tag.Placed = !i.Copy && (i.Tag.Placed || !i.Tag.Manual); // chỉ cột vốn thuộc hàng chuẩn mới thay vị trí chuẩn
                    i.Tag.Manual = true; // vị trí do người dùng chọn: rải lại không xóa
                    if (i.Copy) { i.Copy = false; i.Row.Name = string.Empty; } // cột riêng, đặt tên mới
                    Settle(i, new Core.Geometry.Pt2(pos.X, pos.Y), res);
                    i.Row.Status = PoleStatus.CapNhat;
                    i.Row.Note = "Đã nhận vị trí mới";
                    continue;
                }
                if (i.Copy)
                {
                    // Cột chép từ cột khác: đưa về chỗ cũ sẽ nằm chồng lên cột gốc
                    copies++;
                    res.KeptMoved++;
                    i.Row.Note = i.Moved ? "Bản sao của cột tại " + StationFormatter.Format(i.Tag.Station) + ", giữ nguyên" : "Nằm chồng đúng lên cột gốc, hãy xóa một trong hai";
                    continue;
                }
                if (i.Moved && standing.Any(k => SamePole(k, i)))
                {
                    res.KeptMoved++;
                    i.Row.Note = "Chỗ cũ tại " + StationFormatter.Format(i.Tag.Station) + " đã có cột khác, giữ nguyên";
                    continue;
                }
                if (i.Tag.Station < i.Alignment.StartingStation - SamePlace || i.Tag.Station > i.Alignment.EndingStation + SamePlace)
                {
                    i.Row.Status = PoleStatus.NgoaiTuyen;
                    i.Row.Note = "Lý trình nằm ngoài tuyến sau khi thay đổi";
                    continue;
                }
                double s = Math.Min(Math.Max(i.Tag.Station, i.Alignment.StartingStation), i.Alignment.EndingStation);
                i.Tag.Station = s;
                if (i.Moved) standing.Add(i);
                Settle(i, At(i.Alignment, s, i.Tag.Offset), res);
            }
            int outside = touched.Count(i => i.Row.Status == PoleStatus.NgoaiTuyen);
            if (outside > 0) res.Notes.Add(outside + " cột nằm ngoài tuyến hoặc mất tuyến: giữ nguyên, xem cột Trạng thái để xóa hoặc dời.");
            if (copies > 0) res.Notes.Add(copies + " cột là bản sao của cột khác: giữ nguyên. Chọn Nhận vị trí mới để biến thành cột riêng.");
            if (res.KeptMoved > 0) res.Notes.Add(res.KeptMoved + " cột đã dời tay được giữ nguyên, xem cột Ghi chú.");
            return touched;
        }

        /// <summary>Hai cột cùng hàng cách nhau dưới 1 m tính theo vị trí đã ghi: coi là cùng một chỗ.</summary>
        private static bool SamePole(Item a, Item b)
            => a.Route == b.Route && a.Tag.Side == b.Tag.Side && Math.Abs(a.Tag.Station - b.Tag.Station) < PolePlanner.MinSpacing && Math.Abs(a.Tag.Offset - b.Tag.Offset) < PolePlanner.MinSpacing;

        private static string Slot(Item i)
            => (i.Alignment?.Handle.ToString() ?? i.Tag.AlignmentName) + "|" + i.Tag.Side + "|" + i.Tag.Station.ToString("0.000", CultureInfo.InvariantCulture) + "|"
               + i.Tag.Offset.ToString("0.000", CultureInfo.InvariantCulture);

        /// <summary>Đặt vị trí chuẩn mới cho cột cũ; chỉ đánh dấu cần ghi khi vị trí hoặc góc thật sự đổi.</summary>
        private static void Settle(Item i, Core.Geometry.Pt2 at, PoleLayoutResult res)
        {
            var pos = i.Ref!.Position;
            double rule = RuleRotation(i.Alignment!, i.Tag);
            bool turned = Math.Abs(Math.IEEERemainder(rule - i.Tag.Rotation, 2 * Math.PI)) > 1e-6;
            bool shifted = Math.Abs(pos.X - at.X) > SamePlace || Math.Abs(pos.Y - at.Y) > SamePlace;
            i.Row.Station = i.Tag.Station;
            i.Row.Offset = i.Tag.Offset;
            i.Row.Side = i.Tag.Side;
            i.Row.Easting = at.X;
            i.Row.Northing = at.Y;
            i.Row.Note = string.Empty;
            i.Relocate = turned || shifted || i.Moved || i.Carried;
            i.Row.Status = i.Relocate ? PoleStatus.CapNhat : PoleStatus.GiuNguyen;
            if (i.Relocate) res.Updated++;
        }

        // ---------- ghi ----------

        private static void Finish(AcadServiceContext ctx, PoleLayoutInput input, List<Item> all, List<Item> touched, PoleLayoutResult res)
        {
            var tr = ctx.Transaction;
            var db = ctx.Database;
            // Cột mất tuyến không có lý trình tin được: không đánh số lại, tên của chúng coi như đã dùng
            var named = touched.Where(i => i.Alignment != null && !i.Copy).ToList();
            var taken = all.Where(i => !i.Copy).Except(named).Select(i => i.Row.Name).Where(n => n.Length > 0).ToList();
            PolePlanner.Number(named.Select(i => i.Row).ToList(), input.NamePattern, input.StartNumber, input.Renumber, taken);

            var block = ObjectId.Null;
            if (named.Any(i => i.Ref == null))
            {
                CdXData.CheckText(input.BlockName, "Tên block");
                block = PoleBlock.Resolve(tr, db, input.BlockName, res.Notes);
                var layer = (LayerTableRecord)tr.GetObject(DrawingHelpers.EnsureLayer(tr, db, PoleBlock.Layer, 3), OpenMode.ForRead);
                if (layer.IsLocked) throw new ServiceException("Layer " + PoleBlock.Layer + " đang khóa. Mở khóa rồi chạy lại.");
            }

            foreach (var i in named)
            {
                i.Tag.PoleName = i.Row.Name;
                i.Tag.AlignmentName = i.Alignment!.Name;
                i.Tag.AlignmentHandle = i.Alignment.Handle.ToString();
                CdXData.CheckText(i.Tag.AlignmentName, "Tên tuyến");
                CdXData.CheckText(i.Tag.PoleName, "Tên cột");
                var values = PoleBlock.Values(i.Row.Name, i.Tag.AlignmentName, i.Row.Station);
                if (i.Ref == null)
                {
                    PoleBlock.AddDefaults(tr, block, values);
                    i.Ref = SanNenDraw.InsertBlock(tr, db, block, new Point3d(i.Tag.X, i.Tag.Y, 0), input.BlockScale, i.Tag.Rotation, PoleBlock.Layer, values);
                    PoleBlock.AlignText(tr, i.Ref);
                    CdXData.WritePole(tr, db, i.Ref, i.Tag);
                    if (!ctx.DryRun) i.Row.Handle = i.Ref.Handle.ToString(); // xem trước: block bị hủy, handle không dùng được
                    res.Created++;
                    continue;
                }
                var old = CdXData.ReadPole(i.Ref)!;
                if (!i.Relocate && old.PoleName == i.Tag.PoleName && old.AlignmentName == i.Tag.AlignmentName && old.AlignmentHandle == i.Tag.AlignmentHandle
                    && old.Self == i.Ref.Handle.ToString()) continue;
                var br = Unlocked(ctx, i.Ref);
                if (i.Relocate)
                {
                    double rule = RuleRotation(i.Alignment, i.Tag);
                    // Người dùng xoay thêm block thì phần xoay thêm được giữ
                    PoleBlock.Move(tr, br, new Point3d(i.Row.Easting, i.Row.Northing, br.Position.Z), i.Carried ? br.Rotation : br.Rotation + (rule - i.Tag.Rotation));
                    i.Tag.X = i.Row.Easting;
                    i.Tag.Y = i.Row.Northing;
                    i.Tag.Rotation = rule;
                }
                PoleBlock.Write(tr, br, values);
                CdXData.WritePole(tr, db, br, i.Tag);
            }

            foreach (var g in named.GroupBy(i => i.Route))
                PolePlanner.FillDistances(g.Select(i => i.Row).ToList(), Track(g.First().Alignment!, new List<string>()));
            res.Poles = touched.Select(i => i.Row).OrderBy(r => r.AlignmentName, NaturalComparer.Instance).ThenBy(r => r.Side).ThenBy(r => r.Station).ToList();
            var dup = res.Poles.Where(r => r.Name.Length > 0).GroupBy(r => r.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (dup.Count > 0) res.Notes.Add("Tên cột trùng: " + string.Join(", ", dup.Take(10)) + (dup.Count > 10 ? "..." : string.Empty) + ". Bật Đánh số lại để đặt tên mới.");
        }

        /// <summary>Mở block để ghi; layer khóa → báo tên layer và dừng, không ghi dở dang.</summary>
        private static BlockReference Unlocked(AcadServiceContext ctx, BlockReference br)
        {
            if (CdLayers.IsLocked(ctx.Transaction, br)) throw new ServiceException("Layer " + br.Layer + " đang khóa nên không sửa được cột trên đó. Mở khóa rồi chạy lại.");
            if (!br.IsWriteEnabled) br.UpgradeOpen();
            return br;
        }
    }
}
