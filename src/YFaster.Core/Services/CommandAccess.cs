namespace YFaster.Core.Services
{
    /// <summary>Mức tác động của lệnh lên bản vẽ. AI agent dùng để biết lệnh nào cần kỹ sư xác nhận.</summary>
    public enum CommandAccess
    {
        /// <summary>Chỉ đọc bản vẽ, không thay đổi gì.</summary>
        ReadOnly = 0,
        /// <summary>Có tạo/sửa/xóa đối tượng: phải hỗ trợ dry-run, chạy trong một nhóm Undo, có nhật ký.</summary>
        Write = 1,
    }
}
