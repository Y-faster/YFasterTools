using System;

namespace YFaster.Core.Json
{
    /// <summary>
    /// Chuyển DTO &lt;-&gt; JSON bằng reflection. HỢP ĐỒNG — agent Lập trình Core hiện thực.
    /// Quy ước: tên thuộc tính JSON = camelCase của tên thuộc tính C#; enum ghi dạng chuỗi tên;
    /// null bị bỏ qua khi ghi; khóa không biết bị bỏ qua khi đọc; khóa so khớp không phân biệt hoa thường.
    /// Kiểu hỗ trợ: string, bool, int, long, double, decimal, enum, Nullable&lt;T&gt;, List&lt;T&gt;, T[],
    /// IReadOnlyList&lt;T&gt;/IList&lt;T&gt;/IEnumerable&lt;T&gt; (đọc ra List&lt;T&gt;), Dictionary&lt;string,T&gt;, DTO lồng nhau, JsonValue.
    /// </summary>
    public static class JsonDto
    {
        public static string Serialize(object? value, bool indented = true) => throw new NotImplementedException();
        public static JsonValue ToJsonValue(object? value) => throw new NotImplementedException();
        public static T Deserialize<T>(string json) => throw new NotImplementedException();
        /// <summary>Ném <see cref="JsonParseException"/> khi sai cú pháp, FormatException khi sai kiểu (thông điệp nêu tên thuộc tính).</summary>
        public static object? Deserialize(string json, Type type) => throw new NotImplementedException();
        public static object? FromJsonValue(JsonValue value, Type type) => throw new NotImplementedException();
    }
}
