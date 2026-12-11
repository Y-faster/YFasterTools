using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace YFaster.Core.Json
{
    /// <summary>Phân loại kiểu khi ánh xạ DTO &lt;-&gt; JSON. Dùng chung cho JsonDto và JsonSchemaGenerator.</summary>
    internal enum DtoTypeKind
    {
        JsonValue, Object, String, Bool, Integer, Number, Enum, Nullable, Array, Dictionary, Dto, Unsupported,
    }

    /// <summary>Tiện ích reflection nội bộ: danh sách thuộc tính, tên camelCase, phân loại kiểu.</summary>
    internal static class DtoReflection
    {
        private static readonly ConcurrentDictionary<Type, PropertyInfo[]> ReadableCache = new ConcurrentDictionary<Type, PropertyInfo[]>();
        private static readonly ConcurrentDictionary<Type, PropertyInfo[]> WritableCache = new ConcurrentDictionary<Type, PropertyInfo[]>();

        /// <summary>Kiểu bị bỏ qua: System.Type và delegate (không có nghĩa trong JSON).</summary>
        public static bool IsIgnoredType(Type t) =>
            typeof(Type).IsAssignableFrom(t) || typeof(Delegate).IsAssignableFrom(t);

        /// <summary>Thuộc tính public instance có getter public, không phải indexer; thứ tự: lớp gốc trước, theo thứ tự khai báo.</summary>
        public static PropertyInfo[] GetReadableProperties(Type type) =>
            ReadableCache.GetOrAdd(type, t => OrderedProperties(t).Where(p => p.GetGetMethod() != null).ToArray());

        /// <summary>Thuộc tính public instance có setter public (thuộc tính chỉ có getter bị bỏ qua khi đọc).</summary>
        public static PropertyInfo[] GetWritableProperties(Type type) =>
            WritableCache.GetOrAdd(type, t => OrderedProperties(t).Where(p => p.GetSetMethod() != null).ToArray());

        private static IEnumerable<PropertyInfo> OrderedProperties(Type t)
        {
            // Phân cấp từ lớp gốc tới lớp con để thứ tự ổn định và dễ đoán
            var chain = new List<Type>();
            for (var c = t; c != null && c != typeof(object); c = c.BaseType) chain.Insert(0, c);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var result = new List<PropertyInfo>();
            // Duyệt từ lớp con lên để thuộc tính "new" ở lớp con che lớp cha, rồi sắp lại theo chuỗi kế thừa
            var byLevel = new List<PropertyInfo>[chain.Count];
            for (int level = chain.Count - 1; level >= 0; level--)
            {
                byLevel[level] = chain[level]
                    .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .Where(p => p.GetIndexParameters().Length == 0 && !IsIgnoredType(p.PropertyType))
                    .Where(p => seen.Add(p.Name))
                    .OrderBy(p => p.MetadataToken)
                    .ToList();
            }
            foreach (var level in byLevel) result.AddRange(level);
            return result;
        }

        /// <summary>
        /// camelCase theo cách của System.Text.Json: hạ chữ hoa đầu; với cụm chữ hoa đầu ("URLName")
        /// hạ cả cụm trừ chữ cuối nếu nó mở đầu từ tiếp theo ("urlName"). "Id" -> "id", "ID" -> "id".
        /// </summary>
        public static string ToCamelCase(string name)
        {
            if (string.IsNullOrEmpty(name) || !char.IsUpper(name[0])) return name;
            var chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (i == 1 && !char.IsUpper(chars[i])) break;
                bool hasNext = i + 1 < chars.Length;
                if (i > 0 && hasNext && !char.IsUpper(chars[i + 1]))
                {
                    if (chars[i + 1] == ' ') chars[i] = char.ToLowerInvariant(chars[i]);
                    break;
                }
                chars[i] = char.ToLowerInvariant(chars[i]);
            }
            return new string(chars);
        }

        public static DtoTypeKind Classify(Type t, out Type? elementType)
        {
            elementType = null;
            if (t == typeof(JsonValue)) return DtoTypeKind.JsonValue;
            if (t == typeof(object)) return DtoTypeKind.Object;
            if (t == typeof(string)) return DtoTypeKind.String;
            if (t == typeof(bool)) return DtoTypeKind.Bool;
            if (t.IsEnum) return DtoTypeKind.Enum;
            if (IsInteger(t)) return DtoTypeKind.Integer;
            if (t == typeof(double) || t == typeof(float) || t == typeof(decimal)) return DtoTypeKind.Number;
            var underlying = Nullable.GetUnderlyingType(t);
            if (underlying != null) { elementType = underlying; return DtoTypeKind.Nullable; }
            if (IsIgnoredType(t)) return DtoTypeKind.Unsupported;
            if (t.IsArray)
            {
                if (t.GetArrayRank() != 1) return DtoTypeKind.Unsupported;
                elementType = t.GetElementType();
                return DtoTypeKind.Array;
            }
            if (t.IsGenericType)
            {
                var def = t.GetGenericTypeDefinition();
                var args = t.GetGenericArguments();
                if ((def == typeof(Dictionary<,>) || def == typeof(IDictionary<,>) || def == typeof(IReadOnlyDictionary<,>))
                    && args[0] == typeof(string))
                {
                    elementType = args[1];
                    return DtoTypeKind.Dictionary;
                }
                if (def == typeof(List<>) || def == typeof(IList<>) || def == typeof(ICollection<>)
                    || def == typeof(IEnumerable<>) || def == typeof(IReadOnlyList<>) || def == typeof(IReadOnlyCollection<>))
                {
                    elementType = args[0];
                    return DtoTypeKind.Array;
                }
            }
            if (t.IsClass && !t.IsAbstract && !t.IsGenericTypeDefinition) return DtoTypeKind.Dto;
            return DtoTypeKind.Unsupported;
        }

        public static bool IsInteger(Type t) =>
            t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte)
            || t == typeof(uint) || t == typeof(ulong) || t == typeof(ushort) || t == typeof(sbyte);
    }
}
