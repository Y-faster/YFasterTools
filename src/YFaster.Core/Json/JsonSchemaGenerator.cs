using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;

namespace YFaster.Core.Json
{
    /// <summary>
    /// Sinh JSON Schema (draft 2020-12, tập con) cho DTO, dùng làm "inputSchema" của tool MCP. HỢP ĐỒNG.
    /// Ánh xạ: string -> "string"; bool -> "boolean"; int/long -> "integer"; double/decimal -> "number";
    /// enum -> {"type":"string","enum":[tên...]}; List/mảng -> {"type":"array","items":...};
    /// Dictionary&lt;string,T&gt; -> {"type":"object","additionalProperties":...}; DTO -> {"type":"object","properties":{...},
    /// "required":[...] (thuộc tính kiểu giá trị không Nullable, hoặc có [System.ComponentModel.DataAnnotations]-free
    /// quy ước: không dùng), "additionalProperties": false}. Nullable&lt;T&gt; và kiểu tham chiếu không vào "required".
    /// [System.ComponentModel.Description] -> "description" (trên lớp và thuộc tính). Gốc có "$schema" và "title" = tên lớp.
    /// Kiểu đệ quy: ném NotSupportedException.
    /// </summary>
    public static class JsonSchemaGenerator
    {
        public const string SchemaUri = "https://json-schema.org/draft/2020-12/schema";

        public static JsonValue Generate(Type type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            var root = JsonValue.NewObject();
            root["$schema"] = JsonValue.From(SchemaUri);
            root["title"] = JsonValue.From(type.Name);
            // Ghép nội dung schema của kiểu vào sau "$schema"/"title" để thứ tự khóa dễ đọc
            var body = Build(type, new Stack<Type>(), null);
            foreach (var kv in body.Properties) root[kv.Key] = kv.Value;
            return root;
        }

        /// <param name="description">Mô tả của thuộc tính chứa kiểu này (ưu tiên hơn mô tả của lớp).</param>
        private static JsonValue Build(Type type, Stack<Type> visiting, string? description)
        {
            var kind = DtoReflection.Classify(type, out var elem);
            var s = JsonValue.NewObject();
            switch (kind)
            {
                case DtoTypeKind.JsonValue:
                case DtoTypeKind.Object:
                    // Giá trị JSON bất kỳ: schema rỗng
                    AddDescription(s, description);
                    return s;
                case DtoTypeKind.Nullable:
                    return Build(elem!, visiting, description);
                case DtoTypeKind.String:
                    AddDescription(s, description);
                    s["type"] = JsonValue.From("string");
                    return s;
                case DtoTypeKind.Bool:
                    AddDescription(s, description);
                    s["type"] = JsonValue.From("boolean");
                    return s;
                case DtoTypeKind.Integer:
                    AddDescription(s, description);
                    s["type"] = JsonValue.From("integer");
                    return s;
                case DtoTypeKind.Number:
                    AddDescription(s, description);
                    s["type"] = JsonValue.From("number");
                    return s;
                case DtoTypeKind.Enum:
                    {
                        AddDescription(s, description ?? DescriptionOf(type));
                        s["type"] = JsonValue.From("string");
                        var names = JsonValue.NewArray();
                        foreach (var n in Enum.GetNames(type)) names.Add(JsonValue.From(n));
                        s["enum"] = names;
                        return s;
                    }
                case DtoTypeKind.Array:
                    AddDescription(s, description);
                    s["type"] = JsonValue.From("array");
                    s["items"] = Build(elem!, visiting, null);
                    return s;
                case DtoTypeKind.Dictionary:
                    AddDescription(s, description);
                    s["type"] = JsonValue.From("object");
                    s["additionalProperties"] = Build(elem!, visiting, null);
                    return s;
                case DtoTypeKind.Dto:
                    return BuildDto(type, visiting, description);
                default:
                    throw new NotSupportedException("Không sinh được JSON Schema cho kiểu " + type.FullName + ".");
            }
        }

        private static JsonValue BuildDto(Type type, Stack<Type> visiting, string? description)
        {
            if (visiting.Contains(type))
                throw new NotSupportedException("Kiểu " + type.FullName + " đệ quy (tự chứa chính nó), không sinh được JSON Schema.");
            visiting.Push(type);
            try
            {
                var s = JsonValue.NewObject();
                AddDescription(s, description ?? DescriptionOf(type));
                s["type"] = JsonValue.From("object");
                var props = JsonValue.NewObject();
                var required = JsonValue.NewArray();
                // Cùng tập thuộc tính mà JsonDto xuất ra (public, có getter, bỏ Type/delegate)
                foreach (var p in DtoReflection.GetReadableProperties(type))
                {
                    string name = DtoReflection.ToCamelCase(p.Name);
                    props[name] = Build(p.PropertyType, visiting, DescriptionOf(p));
                    var t = p.PropertyType;
                    if (t.IsValueType && Nullable.GetUnderlyingType(t) == null) required.Add(JsonValue.From(name));
                }
                s["properties"] = props;
                if (required.Items.Count > 0) s["required"] = required;
                s["additionalProperties"] = JsonValue.From(false);
                return s;
            }
            finally
            {
                visiting.Pop();
            }
        }

        private static void AddDescription(JsonValue s, string? description)
        {
            if (!string.IsNullOrEmpty(description)) s["description"] = JsonValue.From(description);
        }

        private static string? DescriptionOf(MemberInfo member)
        {
            var attr = (DescriptionAttribute?)Attribute.GetCustomAttribute(member, typeof(DescriptionAttribute), true);
            return attr?.Description;
        }
    }
}
