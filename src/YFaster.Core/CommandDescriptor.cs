namespace YFaster.Core
{
    /// <summary>Mô tả một lệnh đã đăng ký, dùng để dựng Ribbon (độc lập AutoCAD).</summary>
    public sealed class CommandDescriptor
    {
        public CommandDescriptor(string globalName, RibbonCommandAttribute meta)
        {
            GlobalName = globalName;
            Meta = meta;
        }

        public string GlobalName { get; }
        public RibbonCommandAttribute Meta { get; }

        /// <summary>Chuỗi gửi vào dòng lệnh: "_." tránh lệnh bị định nghĩa lại/ngôn ngữ bản địa.</summary>
        public string Macro => "_." + GlobalName + " ";
    }
}
