using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;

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
        private const int MaxDepth = 64;

        public static string Serialize(object? value, bool indented = true) => ToJsonValue(value).ToJson(indented);

        public static JsonValue ToJsonValue(object? value) =>
            ToJson(value, new HashSet<object>(ReferenceComparer.Instance), 0);

        public static T Deserialize<T>(string json) => (T)Deserialize(json, typeof(T))!;

        /// <summary>Ném <see cref="JsonParseException"/> khi sai cú pháp, FormatException khi sai kiểu (thông điệp nêu tên thuộc tính).</summary>
        public static object? Deserialize(string json, Type type)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            if (type == null) throw new ArgumentNullException(nameof(type));
            return FromJsonValue(JsonValue.Parse(json), type);
        }

        public static object? FromJsonValue(JsonValue value, Type type)
        {
            if (value == null) throw new ArgumentNullException(nameof(value));
            if (type == null) throw new ArgumentNullException(nameof(type));
            return Read(value, type, string.Empty, 0);
        }

        // ================= Ghi =================

        private static JsonValue ToJson(object? value, HashSet<object> inProgress, int depth)
        {
            if (value == null) return JsonValue.Null;
            if (depth > MaxDepth) throw new InvalidOperationException("Đối tượng lồng quá sâu khi chuyển sang JSON.");

            switch (value)
            {
                case JsonValue jv: return jv;
                case string s: return JsonValue.From(s);
                case bool b: return JsonValue.From(b);
                case Enum e: return JsonValue.From(e.ToString());
                case double d: return JsonValue.From(d);
                case float f: return JsonValue.From((double)f);
                case decimal m: return JsonValue.From((double)m);
            }

            var type = value.GetType();
            if (DtoReflection.IsInteger(type)) return JsonValue.From(Convert.ToDouble(value, CultureInfo.InvariantCulture));
            if (DtoReflection.IsIgnoredType(type))
                throw new NotSupportedException("Không chuyển được kiểu " + type.FullName + " sang JSON.");

            if (!type.IsValueType && !inProgress.Add(value))
                throw new InvalidOperationException("Đối tượng kiểu " + type.Name + " tham chiếu vòng, không chuyển được sang JSON.");
            try
            {
                if (value is IDictionary dict)
                {
                    var obj = JsonValue.NewObject();
                    foreach (DictionaryEntry entry in dict)
                    {
                        if (!(entry.Key is string key))
                            throw new NotSupportedException("Chỉ hỗ trợ Dictionary có khóa string (gặp " + type.Name + ").");
                        obj[key] = ToJson(entry.Value, inProgress, depth + 1);
                    }
                    return obj;
                }
                if (value is IEnumerable seq)
                {
                    var arr = JsonValue.NewArray();
                    foreach (var item in seq) arr.Add(ToJson(item, inProgress, depth + 1));
                    return arr;
                }
                if (type.IsValueType)
                    throw new NotSupportedException("Không hỗ trợ kiểu " + type.FullName + " trong JSON DTO.");

                var o = JsonValue.NewObject();
                foreach (var p in DtoReflection.GetReadableProperties(type))
                {
                    var v = p.GetValue(value, null);
                    if (v == null) continue; // null bị bỏ qua khi ghi
                    o[DtoReflection.ToCamelCase(p.Name)] = ToJson(v, inProgress, depth + 1);
                }
                return o;
            }
            finally
            {
                if (!type.IsValueType) inProgress.Remove(value);
            }
        }

        // ================= Đọc =================

        private static object? Read(JsonValue v, Type type, string path, int depth)
        {
            if (depth > MaxDepth) throw Fail(path, "lồng quá sâu");
            var kind = DtoReflection.Classify(type, out var elem);

            if (kind == DtoTypeKind.JsonValue) return v;
            if (v.Kind == JsonKind.Null)
            {
                if (!type.IsValueType || kind == DtoTypeKind.Nullable) return null;
                throw Fail(path, "không được null (cần " + Describe(type) + ")");
            }

            switch (kind)
            {
                case DtoTypeKind.Object:
                    return ReadUntyped(v);
                case DtoTypeKind.String:
                    Expect(v, JsonKind.String, type, path);
                    return v.AsString();
                case DtoTypeKind.Bool:
                    Expect(v, JsonKind.Bool, type, path);
                    return v.AsBool();
                case DtoTypeKind.Integer:
                    return ReadInteger(v, type, path);
                case DtoTypeKind.Number:
                    Expect(v, JsonKind.Number, type, path);
                    try
                    {
                        if (type == typeof(double)) return v.AsNumber();
                        if (type == typeof(float)) return (float)v.AsNumber();
                        return (decimal)v.AsNumber();
                    }
                    catch (OverflowException) { throw Fail(path, "giá trị vượt phạm vi " + Describe(type)); }
                case DtoTypeKind.Enum:
                    return ReadEnum(v, type, path);
                case DtoTypeKind.Nullable:
                    return Read(v, elem!, path, depth);
                case DtoTypeKind.Array:
                    return ReadArray(v, type, elem!, path, depth);
                case DtoTypeKind.Dictionary:
                    return ReadDictionary(v, type, elem!, path, depth);
                case DtoTypeKind.Dto:
                    return ReadDto(v, type, path, depth);
                default:
                    throw new NotSupportedException("Không hỗ trợ đọc JSON vào kiểu " + type.FullName + (path.Length > 0 ? " (thuộc tính '" + path + "')" : "") + ".");
            }
        }

        private static object ReadInteger(JsonValue v, Type type, string path)
        {
            Expect(v, JsonKind.Number, type, path);
            double d = v.AsNumber();
            if (Math.Floor(d) != d) throw Fail(path, "cần số nguyên, nhận " + JsonValue.FormatNumber(d));
            try
            {
                // decimal làm trung gian để kiểm tra tràn chính xác cho long/ulong
                if (Math.Abs(d) > 7.9e28) throw new OverflowException();
                var m = (decimal)d;
                if (type == typeof(int)) return (int)m;
                if (type == typeof(long)) return (long)m;
                if (type == typeof(short)) return (short)m;
                if (type == typeof(byte)) return (byte)m;
                if (type == typeof(uint)) return (uint)m;
                if (type == typeof(ulong)) return (ulong)m;
                if (type == typeof(ushort)) return (ushort)m;
                return (sbyte)m;
            }
            catch (OverflowException)
            {
                throw Fail(path, "giá trị " + JsonValue.FormatNumber(d) + " vượt phạm vi " + Describe(type));
            }
        }

        private static object ReadEnum(JsonValue v, Type type, string path)
        {
            if (v.Kind != JsonKind.String)
                throw Fail(path, "cần tên giá trị enum " + type.Name + " dạng chuỗi, nhận " + KindName(v.Kind));
            string s = v.AsString().Trim();
            foreach (var name in Enum.GetNames(type))
                if (string.Equals(name, s, StringComparison.OrdinalIgnoreCase))
                    return Enum.Parse(type, name);
            throw Fail(path, "giá trị '" + s + "' không thuộc enum " + type.Name + " (" + string.Join(", ", Enum.GetNames(type)) + ")");
        }

        private static object ReadArray(JsonValue v, Type type, Type elem, string path, int depth)
        {
            Expect(v, JsonKind.Array, type, path);
            var items = v.Items;
            var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(elem))!;
            for (int i = 0; i < items.Count; i++)
                list.Add(Read(items[i], elem, path + "[" + i.ToString(CultureInfo.InvariantCulture) + "]", depth + 1));
            if (!type.IsArray) return list;
            var arr = Array.CreateInstance(elem, list.Count);
            list.CopyTo(arr, 0);
            return arr;
        }

        private static object ReadDictionary(JsonValue v, Type type, Type elem, string path, int depth)
        {
            Expect(v, JsonKind.Object, type, path);
            var dict = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string), elem))!;
            foreach (var kv in v.Properties)
                dict[kv.Key] = Read(kv.Value, elem, Join(path, kv.Key), depth + 1);
            return dict;
        }

        private static object ReadDto(JsonValue v, Type type, string path, int depth)
        {
            Expect(v, JsonKind.Object, type, path);
            if (type.GetConstructor(Type.EmptyTypes) == null)
                throw new NotSupportedException("Kiểu " + type.FullName + " cần constructor public không tham số để đọc từ JSON.");
            var obj = Activator.CreateInstance(type)!;
            var props = DtoReflection.GetWritableProperties(type);
            foreach (var kv in v.Properties)
            {
                PropertyInfo? target = null;
                // Ưu tiên khớp tên camelCase/chính xác, sau đó mới không phân biệt hoa thường
                foreach (var p in props)
                    if (string.Equals(DtoReflection.ToCamelCase(p.Name), kv.Key, StringComparison.Ordinal)) { target = p; break; }
                if (target == null)
                    foreach (var p in props)
                        if (string.Equals(p.Name, kv.Key, StringComparison.OrdinalIgnoreCase)) { target = p; break; }
                if (target == null) continue; // khóa lạ: bỏ qua
                var value = Read(kv.Value, target.PropertyType, Join(path, DtoReflection.ToCamelCase(target.Name)), depth + 1);
                target.SetValue(obj, value, null);
            }
            return obj;
        }

        /// <summary>Đọc vào kiểu object: null, bool, double, string, List&lt;object?&gt;, Dictionary&lt;string, object?&gt;.</summary>
        private static object? ReadUntyped(JsonValue v)
        {
            switch (v.Kind)
            {
                case JsonKind.Bool: return v.AsBool();
                case JsonKind.Number: return v.AsNumber();
                case JsonKind.String: return v.AsString();
                case JsonKind.Array:
                    {
                        var list = new List<object?>();
                        foreach (var item in v.Items) list.Add(ReadUntyped(item));
                        return list;
                    }
                case JsonKind.Object:
                    {
                        var dict = new Dictionary<string, object?>();
                        foreach (var kv in v.Properties) dict[kv.Key] = ReadUntyped(kv.Value);
                        return dict;
                    }
                default: return null;
            }
        }

        // ================= Tiện ích =================

        private static void Expect(JsonValue v, JsonKind kind, Type type, string path)
        {
            if (v.Kind != kind) throw Fail(path, "cần " + Describe(type) + ", nhận " + KindName(v.Kind));
        }

        private static FormatException Fail(string path, string detail) =>
            new FormatException(path.Length > 0
                ? "Thuộc tính '" + path + "': " + detail + "."
                : "Giá trị JSON gốc: " + detail + ".");

        private static string Join(string path, string name) => path.Length == 0 ? name : path + "." + name;

        private static string KindName(JsonKind k)
        {
            switch (k)
            {
                case JsonKind.Null: return "null";
                case JsonKind.Bool: return "true/false";
                case JsonKind.Number: return "số";
                case JsonKind.String: return "chuỗi";
                case JsonKind.Array: return "mảng";
                default: return "object";
            }
        }

        private static string Describe(Type t)
        {
            var kind = DtoReflection.Classify(t, out var elem);
            switch (kind)
            {
                case DtoTypeKind.String: return "chuỗi";
                case DtoTypeKind.Bool: return "true/false";
                case DtoTypeKind.Integer: return "số nguyên";
                case DtoTypeKind.Number: return "số";
                case DtoTypeKind.Enum: return "enum " + t.Name;
                case DtoTypeKind.Nullable: return Describe(elem!);
                case DtoTypeKind.Array: return "mảng";
                case DtoTypeKind.Dictionary: return "object";
                default: return "object " + t.Name;
            }
        }

        /// <summary>So sánh theo tham chiếu (netstandard2.0 chưa có ReferenceEqualityComparer).</summary>
        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceComparer Instance = new ReferenceComparer();
            public new bool Equals(object? x, object? y) => ReferenceEquals(x, y);
            public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
        }
    }
}
