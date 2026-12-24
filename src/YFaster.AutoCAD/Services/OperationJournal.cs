using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using YFaster.Core.Services;

namespace YFaster.AutoCAD.Services
{
    /// <summary>Một mục nhật ký: một lần chạy dịch vụ.</summary>
    public sealed class JournalEntry
    {
        public DateTime Time { get; set; }
        public string CommandName { get; set; } = string.Empty;
        public CommandAccess Access { get; set; }
        public bool DryRun { get; set; }
        public bool Success { get; set; }
        public string? Error { get; set; }
        public int MessageCount { get; set; }
        /// <summary>Đầu vào dạng JSON một dòng (JsonDto.Serialize(input, false)).</summary>
        public string? InputJson { get; set; }
        /// <summary>Thông báo của lệnh (gộp một dòng, cắt bớt), để soát lỗi từ file nhật ký.</summary>
        public string? Messages { get; set; }

        /// <summary>Một dòng văn bản, phân tách bằng tab, để ghi file.</summary>
        public string ToLine()
        {
            return string.Join("\t", new[]
            {
                Time.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
                CommandName,
                Access.ToString(),
                DryRun ? "dryRun" : "run",
                Success ? "OK" : "LOI",
                "msg=" + MessageCount.ToString(CultureInfo.InvariantCulture),
                OneLine(InputJson),
                OneLine(Error),
                OneLine(Messages),
            });
        }

        private static string OneLine(string? s) =>
            string.IsNullOrEmpty(s) ? string.Empty : s!.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
    }

    /// <summary>
    /// Nhật ký thao tác của dịch vụ: giữ tối đa <see cref="Capacity"/> mục trong bộ nhớ và ghi nối vào
    /// %LOCALAPPDATA%\YFaster\journal.log. Lỗi ghi file bị nuốt (không làm hỏng lệnh).
    /// </summary>
    public static class OperationJournal
    {
        public const int Capacity = 200;

        private static readonly object Sync = new object();
        private static readonly LinkedList<JournalEntry> Entries = new LinkedList<JournalEntry>();

        public static string LogFilePath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YFaster", "journal.log");

        public static void Add(JournalEntry entry)
        {
            if (entry == null) return;
            lock (Sync)
            {
                Entries.AddLast(entry);
                while (Entries.Count > Capacity) Entries.RemoveFirst();
            }
            AppendToFile(entry);
        }

        /// <summary>Bản sao các mục trong bộ nhớ, cũ trước mới sau.</summary>
        public static IReadOnlyList<JournalEntry> Snapshot()
        {
            lock (Sync) return new List<JournalEntry>(Entries);
        }

        private static void AppendToFile(JournalEntry entry)
        {
            try
            {
                var path = LogFilePath;
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                lock (Sync)
                    File.AppendAllText(path, entry.ToLine() + Environment.NewLine, new UTF8Encoding(false));
            }
            catch
            {
                // Không để lỗi ghi nhật ký (quyền, ổ đĩa đầy...) làm hỏng lệnh.
            }
        }
    }
}
