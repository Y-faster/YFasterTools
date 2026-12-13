using System;
using System.Collections.Generic;

namespace YFaster.Core.Services
{
    /// <summary>
    /// Ngữ cảnh một lần chạy dịch vụ. Core không biết AutoCAD: lớp AutoCAD/Civil 3D kế thừa để thêm
    /// Document, Database, Transaction (xem YFaster.AutoCAD.Services.AcadServiceContext).
    /// </summary>
    public class ServiceContext
    {
        private readonly List<ServiceMessage> _messages = new List<ServiceMessage>();

        public ServiceContext(bool dryRun = false)
        {
            DryRun = dryRun;
        }

        /// <summary>
        /// Chế độ xem trước: dịch vụ chạy đủ logic nhưng mọi thay đổi bị hủy (runner không commit Transaction).
        /// Dịch vụ ghi nên mô tả thay đổi dự kiến qua <see cref="Info"/>.
        /// </summary>
        public bool DryRun { get; }

        public IReadOnlyList<ServiceMessage> Messages => _messages;

        public void Info(string text) => _messages.Add(new ServiceMessage(ServiceMessageLevel.Info, text));
        public void Warn(string text) => _messages.Add(new ServiceMessage(ServiceMessageLevel.Warning, text));
    }

    public enum ServiceMessageLevel { Info = 0, Warning = 1 }

    public sealed class ServiceMessage
    {
        public ServiceMessage(ServiceMessageLevel level, string text)
        {
            Level = level;
            Text = text ?? string.Empty;
        }

        public ServiceMessageLevel Level { get; }
        public string Text { get; }
        public override string ToString() => (Level == ServiceMessageLevel.Warning ? "Cảnh báo: " : string.Empty) + Text;
    }

    /// <summary>Lỗi nghiệp vụ có thông điệp dành cho người dùng (đầu vào sai, thiếu dữ liệu...).</summary>
    public class ServiceException : Exception
    {
        public ServiceException(string message) : base(message) { }
        public ServiceException(string message, Exception inner) : base(message, inner) { }
    }
}
