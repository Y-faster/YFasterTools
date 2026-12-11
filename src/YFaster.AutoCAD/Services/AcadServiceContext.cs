using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using YFaster.Core.Services;

namespace YFaster.AutoCAD.Services
{
    /// <summary>
    /// Ngữ cảnh chạy dịch vụ trong AutoCAD/Civil 3D: document đang mở, database và Transaction do
    /// <see cref="ServiceRunner"/> tạo. Dịch vụ chỉ đọc/ghi qua <see cref="Transaction"/>, KHÔNG tự Commit/Abort
    /// (runner quyết định dựa trên Access và DryRun).
    /// </summary>
    public sealed class AcadServiceContext : ServiceContext
    {
        public AcadServiceContext(Document document, Transaction transaction, bool dryRun = false)
            : base(dryRun)
        {
            Document = document ?? throw new ArgumentNullException(nameof(document));
            Transaction = transaction ?? throw new ArgumentNullException(nameof(transaction));
            Database = document.Database;
            Editor = document.Editor;
        }

        public Document Document { get; }
        public Database Database { get; }
        public Transaction Transaction { get; }

        /// <summary>Có thể null khi chạy không giao diện (ví dụ MCP bridge sau này). Dịch vụ không được hỏi người dùng.</summary>
        public Editor? Editor { get; }
    }
}
