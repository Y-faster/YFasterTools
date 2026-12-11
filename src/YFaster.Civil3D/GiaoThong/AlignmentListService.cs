using System.Collections.Generic;
using Autodesk.Civil.ApplicationServices;
using YFaster.AutoCAD.Services;
using YFaster.Core.GiaoThong;
using YFaster.Core.Services;
// Alias tránh xung đột tên giữa Autodesk.AutoCAD.DatabaseServices và Autodesk.Civil.DatabaseServices (Entity...)
using AcDb = Autodesk.AutoCAD.DatabaseServices;
using CivilDb = Autodesk.Civil.DatabaseServices;

namespace YFaster.Civil3D.GiaoThong
{
    /// <summary>
    /// Dịch vụ headless của YT_C3D_TUYEN: đọc mọi Alignment trong bản vẽ, trả danh sách đã lọc/sắp.
    /// Phần lọc, định dạng lý trình, tổng hợp nằm ở <see cref="AlignmentListBuilder"/> (Core, kiểm thử được).
    /// </summary>
    public sealed class AlignmentListService : CommandService<AlignmentListInput, AlignmentListResult>
    {
        public override string CommandName => "YT_C3D_TUYEN";
        public override CommandAccess Access => CommandAccess.ReadOnly;

        protected override AlignmentListResult Execute(AlignmentListInput input, ServiceContext context)
        {
            if (!(context is AcadServiceContext ctx))
                throw new ServiceException("YT_C3D_TUYEN cần chạy trong AutoCAD/Civil 3D (AcadServiceContext).");

            // Lấy CivilDocument theo đúng Database của ngữ cảnh lệnh (không phụ thuộc bản vẽ đang active).
            var civilDoc = CivilDocument.GetCivilDocument(ctx.Database)
                           ?? throw new ServiceException("Bản vẽ hiện hành không phải bản vẽ Civil 3D.");

            var raw = new List<AlignmentInfo>();
            foreach (AcDb.ObjectId id in civilDoc.GetAlignmentIds())
            {
                if (!(ctx.Transaction.GetObject(id, AcDb.OpenMode.ForRead) is CivilDb.Alignment al)) continue;
                raw.Add(new AlignmentInfo
                {
                    Name = al.Name ?? string.Empty,
                    StartStation = al.StartingStation,
                    EndStation = al.EndingStation,
                    Length = al.Length,
                    Type = al.AlignmentType.ToString(),
                });
            }

            return AlignmentListBuilder.Build(raw, input);
        }
    }
}
