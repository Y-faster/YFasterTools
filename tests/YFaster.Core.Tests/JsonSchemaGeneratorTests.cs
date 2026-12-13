using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Xunit;
using YFaster.Core.GiaoThong;
using YFaster.Core.Json;

namespace YFaster.Core.Tests
{
    public enum SchemaKind { Tron = 0, ChuNhat = 1 }

    [Description("Một đoạn cống.")]
    public sealed class SchemaChild
    {
        [Description("Tên đoạn.")] public string Name { get; set; } = string.Empty;
        public double Length { get; set; }
    }

    [Description("DTO mẫu để kiểm thử schema.")]
    public sealed class SchemaSample
    {
        [Description("Số lượng.")] public int Count { get; set; }
        public long Big { get; set; }
        public bool Enabled { get; set; }
        public double? Slope { get; set; }
        public int? MaybeCount { get; set; }
        [Description("Ghi chú.")] public string? Note { get; set; }
        public string Title { get; set; } = string.Empty;
        public SchemaKind Kind { get; set; }
        public SchemaKind? MaybeKind { get; set; }
        public List<SchemaChild> Children { get; set; } = new List<SchemaChild>();
        public string[] Tags { get; set; } = Array.Empty<string>();
        public Dictionary<string, double> Limits { get; set; } = new Dictionary<string, double>();
        public decimal Price { get; set; }
        public SchemaChild? Main { get; set; }
    }

    public sealed class RecursiveNode
    {
        public string Name { get; set; } = string.Empty;
        public List<RecursiveNode> Children { get; set; } = new List<RecursiveNode>();
    }

    public sealed class SelfRef
    {
        public SelfRef? Next { get; set; }
    }

    public class JsonSchemaGeneratorTests
    {
        private static JsonValue Schema() => JsonSchemaGenerator.Generate(typeof(SchemaSample));
        private static JsonValue Prop(string name) => Schema()["properties"]![name]!;
        private static string[] Strings(JsonValue arr) => arr.Items.Select(i => i.AsString()).ToArray();

        [Fact]
        public void Root_HasSchemaTitleTypeDescription()
        {
            var s = Schema();
            Assert.Equal(JsonKind.String, s["$schema"]!.Kind);
            Assert.Contains("2020-12", s["$schema"]!.AsString());
            Assert.Equal("SchemaSample", s["title"]!.AsString());
            Assert.Equal("object", s["type"]!.AsString());
            Assert.Equal("DTO mẫu để kiểm thử schema.", s["description"]!.AsString());
            Assert.Equal(JsonKind.Bool, s["additionalProperties"]!.Kind);
            Assert.False(s["additionalProperties"]!.AsBool());
        }

        [Fact]
        public void SchemaKeyword_OnlyAtRoot()
        {
            var s = Schema();
            Assert.Null(s["properties"]!["children"]!["items"]!["$schema"]);
            Assert.Null(s["properties"]!["main"]!["$schema"]);
            Assert.DoesNotContain("$schema", s["properties"]!.ToJson());
        }

        [Fact]
        public void Properties_CamelCase_AllPresent()
        {
            var keys = Schema()["properties"]!.Properties.Select(p => p.Key).ToArray();
            Assert.Equal(new[]
            {
                "count", "big", "enabled", "slope", "maybeCount", "note", "title", "kind", "maybeKind",
                "children", "tags", "limits", "price", "main",
            }.OrderBy(x => x, StringComparer.Ordinal), keys.OrderBy(x => x, StringComparer.Ordinal));
        }

        [Fact]
        public void PrimitiveTypes()
        {
            Assert.Equal("integer", Prop("count")["type"]!.AsString());
            Assert.Equal("integer", Prop("big")["type"]!.AsString());
            Assert.Equal("boolean", Prop("enabled")["type"]!.AsString());
            Assert.Equal("number", Prop("slope")["type"]!.AsString());
            Assert.Equal("integer", Prop("maybeCount")["type"]!.AsString());
            Assert.Equal("string", Prop("note")["type"]!.AsString());
            Assert.Equal("string", Prop("title")["type"]!.AsString());
            Assert.Equal("number", Prop("price")["type"]!.AsString());
        }

        [Fact]
        public void Required_OnlyNonNullableValueTypes()
        {
            var req = Strings(Schema()["required"]!).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            Assert.Equal(new[] { "big", "count", "enabled", "kind", "price" }, req);
        }

        [Fact]
        public void Enum_StringWithNames()
        {
            var k = Prop("kind");
            Assert.Equal("string", k["type"]!.AsString());
            Assert.Equal(new[] { "Tron", "ChuNhat" }, Strings(k["enum"]!));
            var mk = Prop("maybeKind");
            Assert.Equal("string", mk["type"]!.AsString());
            Assert.Equal(new[] { "Tron", "ChuNhat" }, Strings(mk["enum"]!));
        }

        [Fact]
        public void List_HasItemsObjectSchema()
        {
            var c = Prop("children");
            Assert.Equal("array", c["type"]!.AsString());
            var item = c["items"]!;
            Assert.Equal("object", item["type"]!.AsString());
            Assert.False(item["additionalProperties"]!.AsBool());
            Assert.Equal("string", item["properties"]!["name"]!["type"]!.AsString());
            Assert.Equal("number", item["properties"]!["length"]!["type"]!.AsString());
            Assert.Equal(new[] { "length" }, Strings(item["required"]!));
            Assert.Equal("Một đoạn cống.", item["description"]!.AsString());
            Assert.Equal("Tên đoạn.", item["properties"]!["name"]!["description"]!.AsString());
        }

        [Fact]
        public void Array_HasItems()
        {
            var t = Prop("tags");
            Assert.Equal("array", t["type"]!.AsString());
            Assert.Equal("string", t["items"]!["type"]!.AsString());
        }

        [Fact]
        public void Dictionary_AdditionalPropertiesSchema()
        {
            var l = Prop("limits");
            Assert.Equal("object", l["type"]!.AsString());
            Assert.Equal(JsonKind.Object, l["additionalProperties"]!.Kind);
            Assert.Equal("number", l["additionalProperties"]!["type"]!.AsString());
        }

        [Fact]
        public void NestedDto_IsObjectWithAdditionalPropertiesFalse()
        {
            var m = Prop("main");
            Assert.Equal("object", m["type"]!.AsString());
            Assert.False(m["additionalProperties"]!.AsBool());
            Assert.NotNull(m["properties"]!["name"]);
        }

        [Fact]
        public void PropertyDescriptions()
        {
            Assert.Equal("Số lượng.", Prop("count")["description"]!.AsString());
            Assert.Equal("Ghi chú.", Prop("note")["description"]!.AsString());
            Assert.Null(Prop("big")["description"]);
        }

        [Fact]
        public void RecursiveType_NotSupported()
        {
            Assert.Throws<NotSupportedException>(() => JsonSchemaGenerator.Generate(typeof(RecursiveNode)));
            Assert.Throws<NotSupportedException>(() => JsonSchemaGenerator.Generate(typeof(SelfRef)));
        }

        [Fact]
        public void SameChildTypeTwice_IsNotRecursion()
        {
            // SchemaSample dùng SchemaChild hai lần (children, main) — không được coi là đệ quy.
            var ex = Record.Exception(() => JsonSchemaGenerator.Generate(typeof(SchemaSample)));
            Assert.Null(ex);
        }

        [Fact]
        public void AlignmentListInput_Schema()
        {
            var s = JsonSchemaGenerator.Generate(typeof(AlignmentListInput));
            Assert.Equal("AlignmentListInput", s["title"]!.AsString());
            Assert.Equal("object", s["type"]!.AsString());
            Assert.Equal("string", s["properties"]!["nameContains"]!["type"]!.AsString());
            Assert.False(string.IsNullOrEmpty(s["description"]!.AsString()));
            var req = s["required"];
            Assert.True(req == null || req.Items.Count == 0);
            JsonValue.Parse(s.ToJson(true));
        }

        [Fact]
        public void AlignmentListResult_Schema()
        {
            var s = JsonSchemaGenerator.Generate(typeof(AlignmentListResult));
            Assert.Equal("AlignmentListResult", s["title"]!.AsString());
            var p = s["properties"]!;
            Assert.Equal("array", p["items"]!["type"]!.AsString());
            Assert.Equal("object", p["items"]!["items"]!["type"]!.AsString());
            Assert.Equal("number", p["items"]!["items"]!["properties"]!["startStation"]!["type"]!.AsString());
            Assert.Equal("string", p["items"]!["items"]!["properties"]!["startStationText"]!["type"]!.AsString());
            Assert.Equal("integer", p["count"]!["type"]!.AsString());
            Assert.Equal("number", p["totalLength"]!["type"]!.AsString());
            var req = Strings(s["required"]!);
            Assert.Contains("count", req);
            Assert.Contains("totalLength", req);
            Assert.DoesNotContain("items", req);
        }
    }
}
