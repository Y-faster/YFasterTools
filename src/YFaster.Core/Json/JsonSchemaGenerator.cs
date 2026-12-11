using System;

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
        public static JsonValue Generate(Type type) => throw new NotImplementedException();
    }
}
