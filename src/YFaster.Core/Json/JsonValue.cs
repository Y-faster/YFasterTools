using System;
using System.Collections.Generic;

namespace YFaster.Core.Json
{
    public enum JsonKind { Null, Bool, Number, String, Array, Object }

    /// <summary>Lỗi cú pháp JSON, kèm vị trí ký tự.</summary>
    public sealed class JsonParseException : FormatException
    {
        public JsonParseException(string message, int position) : base(message + " (vị trí " + position + ")") { Position = position; }
        public int Position { get; }
    }

    /// <summary>
    /// Cây JSON tối giản (RFC 8259), không phụ thuộc thư viện ngoài để tránh xung đột phiên bản DLL
    /// trong tiến trình AutoCAD (.NET Framework 4.8). HỢP ĐỒNG — agent Lập trình Core hiện thực.
    /// Thứ tự thuộc tính của object được giữ nguyên như khi thêm/đọc.
    /// </summary>
    public sealed class JsonValue
    {
        public JsonKind Kind => throw new NotImplementedException();

        public static JsonValue Null => throw new NotImplementedException();
        public static JsonValue From(bool value) => throw new NotImplementedException();
        public static JsonValue From(double value) => throw new NotImplementedException();
        public static JsonValue From(string? value) => throw new NotImplementedException(); // null -> Null
        public static JsonValue NewObject() => throw new NotImplementedException();
        public static JsonValue NewArray() => throw new NotImplementedException();

        /// <summary>Phân tích chuỗi JSON. Ném <see cref="JsonParseException"/> khi sai cú pháp hoặc còn ký tự thừa.</summary>
        public static JsonValue Parse(string json) => throw new NotImplementedException();

        /// <summary>Xuất JSON. indented = true: thụt lề 2 dấu cách, xuống dòng "\n". Số dùng InvariantCulture, dạng "R".</summary>
        public string ToJson(bool indented = false) => throw new NotImplementedException();

        /// <summary>Object: đọc (trả null nếu không có khóa) / ghi (thêm hoặc thay). Ném InvalidOperationException nếu không phải object.</summary>
        public JsonValue? this[string key] { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        /// <summary>Array: phần tử thứ i.</summary>
        public JsonValue this[int index] => throw new NotImplementedException();
        /// <summary>Array: thêm phần tử.</summary>
        public void Add(JsonValue item) => throw new NotImplementedException();

        public IReadOnlyList<KeyValuePair<string, JsonValue>> Properties => throw new NotImplementedException();
        public IReadOnlyList<JsonValue> Items => throw new NotImplementedException();

        public bool AsBool() => throw new NotImplementedException();
        public double AsNumber() => throw new NotImplementedException();
        public string AsString() => throw new NotImplementedException();
    }
}
