using System;

namespace YFaster.Core.Services
{
    /// <summary>
    /// Bản headless của một lệnh: nhận DTO đầu vào, trả DTO kết quả, không mở hộp thoại.
    /// Form WinForms chỉ thu tham số rồi gọi dịch vụ; AI agent (MCP bridge sau này) gọi thẳng dịch vụ.
    /// </summary>
    public interface ICommandService
    {
        /// <summary>Tên lệnh YT_ tương ứng.</summary>
        string CommandName { get; }
        CommandAccess Access { get; }
        Type InputType { get; }
        Type ResultType { get; }
        object Run(object input, ServiceContext context);
    }

    /// <summary>
    /// Lớp gốc cho dịch vụ có kiểu. Quy ước DTO: class có constructor không tham số, thuộc tính public get/set,
    /// kiểu dữ liệu: string, bool, int, long, double, enum, Nullable, List&lt;T&gt;, DTO lồng nhau.
    /// Mô tả cho JSON schema dùng [System.ComponentModel.Description].
    /// </summary>
    public abstract class CommandService<TInput, TResult> : ICommandService
        where TInput : class, new()
        where TResult : class
    {
        public abstract string CommandName { get; }
        public abstract CommandAccess Access { get; }
        public Type InputType => typeof(TInput);
        public Type ResultType => typeof(TResult);

        public TResult Run(TInput input, ServiceContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            return Execute(input ?? new TInput(), context);
        }

        object ICommandService.Run(object input, ServiceContext context)
        {
            if (input != null && !(input is TInput))
                throw new ArgumentException("Đầu vào phải là " + typeof(TInput).Name + ".", nameof(input));
            return Run((TInput)input!, context);
        }

        protected abstract TResult Execute(TInput input, ServiceContext context);

        /// <summary>Lấy kiểu đầu vào/kết quả từ một lớp dịch vụ mà không cần tạo đối tượng.</summary>
        public static bool TryGetIoTypes(Type serviceType, out Type input, out Type result)
        {
            for (var t = serviceType; t != null; t = t.BaseType)
            {
                if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(CommandService<,>))
                {
                    var args = t.GetGenericArguments();
                    input = args[0];
                    result = args[1];
                    return true;
                }
            }
            input = result = typeof(object);
            return false;
        }
    }
}
