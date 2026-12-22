using System;
using System.Collections.Generic;
using System.Linq;
using YFaster.Core.Json;
using YFaster.Core.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace YFaster.AutoCAD.Services
{
    /// <summary>Kết quả chạy dịch vụ kèm thông điệp dịch vụ đã ghi.</summary>
    public sealed class ServiceRunResult<TResult>
    {
        public ServiceRunResult(TResult result, IReadOnlyList<ServiceMessage> messages)
        {
            Result = result;
            Messages = messages;
        }

        public TResult Result { get; }
        public IReadOnlyList<ServiceMessage> Messages { get; }
    }

    /// <summary>
    /// Chạy một dịch vụ headless trên document đang mở: khóa document, mở Transaction, gọi dịch vụ,
    /// Commit (lệnh ghi) hoặc Abort (lệnh chỉ đọc / dry-run / lỗi), ghi nhật ký.
    /// </summary>
    /// <remarks>
    /// Undo: lệnh gọi từ dòng lệnh hoặc Ribbon (SendStringToExecute) đã là một nhóm Undo của AutoCAD,
    /// nên mọi thay đổi trong một lần Run được hoàn tác bằng một lần U.
    /// MCP bridge sau này (gọi từ luồng/ngữ cảnh ứng dụng, không phải từ lệnh) PHẢI bọc lời gọi trong
    /// <c>AcApp.DocumentManager.ExecuteInCommandContextAsync(...)</c> để giữ nguyên tắc
    /// "mỗi lần gọi là một nhóm Undo" và để có ngữ cảnh document hợp lệ.
    /// </remarks>
    public static class ServiceRunner
    {
        /// <summary>Chạy dịch vụ, in thông điệp dịch vụ ra dòng lệnh, trả kết quả.</summary>
        public static TResult Run<TInput, TResult>(CommandService<TInput, TResult> service, TInput input, bool dryRun = false)
            where TInput : class, new()
            where TResult : class
        {
            var run = RunDetailed(service, input, dryRun);
            var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
            if (ed != null)
            {
                foreach (var m in run.Messages)
                    ed.WriteMessage("\n[YFaster] " + m);
            }
            return run.Result;
        }

        /// <summary>Chạy dịch vụ, trả kết quả kèm danh sách thông điệp (không in ra dòng lệnh).</summary>
        public static ServiceRunResult<TResult> RunDetailed<TInput, TResult>(CommandService<TInput, TResult> service, TInput input, bool dryRun = false)
            where TInput : class, new()
            where TResult : class
        {
            if (service == null) throw new ArgumentNullException(nameof(service));
            input ??= new TInput();

            var entry = new JournalEntry
            {
                Time = DateTime.Now,
                CommandName = service.CommandName,
                Access = service.Access,
                DryRun = dryRun,
                InputJson = TrySerialize(input),
            };

            AcadServiceContext? ctx = null;
            try
            {
                var doc = AcApp.DocumentManager.MdiActiveDocument
                          ?? throw new ServiceException("Không có bản vẽ nào đang mở.");

                // Khóa document: bắt buộc khi gọi ngoài ngữ cảnh lệnh (ví dụ từ form không modal / bridge);
                // gọi lồng trong lệnh vẫn an toàn.
                using (doc.LockDocument())
                // StartTransaction (không phải OpenCloseTransaction) để Abort hủy được mọi thay đổi.
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    ctx = new AcadServiceContext(doc, tr, dryRun);
                    TResult result;
                    try
                    {
                        result = service.Run(input, ctx);
                    }
                    catch
                    {
                        tr.Abort();
                        throw;
                    }

                    if (service.Access == CommandAccess.ReadOnly || dryRun)
                        tr.Abort();
                    else
                        tr.Commit();

                    entry.Success = true;
                    entry.MessageCount = ctx.Messages.Count;
                    entry.Messages = JoinMessages(ctx.Messages);
                    return new ServiceRunResult<TResult>(result, ctx.Messages);
                }
            }
            catch (Exception ex)
            {
                entry.Success = false;
                entry.Error = ex.GetType().Name + ": " + ex.Message;
                entry.MessageCount = ctx?.Messages.Count ?? 0;
                if (ctx != null) entry.Messages = JoinMessages(ctx.Messages);
                throw;
            }
            finally
            {
                OperationJournal.Add(entry);
            }
        }

        private static string? TrySerialize(object input)
        {
            try { return JsonDto.Serialize(input, false); }
            catch (Exception ex) { return "(không ghi được JSON đầu vào: " + ex.GetType().Name + ")"; }
        }

        private static string JoinMessages(IEnumerable<ServiceMessage> messages)
        {
            var t = string.Join(" | ", messages.Select(m => m.Level + ": " + m.Text));
            return t.Length > 4000 ? t.Substring(0, 4000) + "…" : t;
        }
    }
}
