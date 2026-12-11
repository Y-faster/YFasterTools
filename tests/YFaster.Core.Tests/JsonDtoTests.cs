using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YFaster.Core.Json;

namespace YFaster.Core.Tests
{
    public enum DtoColor { Red = 0, GreenBlue = 1 }

    public sealed class DtoChild
    {
        public string Name { get; set; } = string.Empty;
        public double Value { get; set; }
    }

    public sealed class DtoSample
    {
        public string? Name { get; set; }
        public bool Flag { get; set; }
        public int Count { get; set; }
        public long BigCount { get; set; }
        public double Ratio { get; set; }
        public decimal Money { get; set; }
        public DtoColor Color { get; set; }
        public DtoColor? MaybeColor { get; set; }
        public int? MaybeInt { get; set; }
        public double? MaybeDouble { get; set; }
        public List<string>? Tags { get; set; }
        public int[]? Numbers { get; set; }
        public IReadOnlyList<double>? ReadOnlyValues { get; set; }
        public Dictionary<string, double>? Map { get; set; }
        public DtoChild? Child { get; set; }
        public List<DtoChild>? Children { get; set; }
        public JsonValue? Extra { get; set; }
    }

    public class JsonDtoTests
    {
        private static DtoSample Full() => new DtoSample
        {
            Name = "Tuyến N1 – đường chính",
            Flag = true,
            Count = -5,
            BigCount = 9_000_000_000L,
            Ratio = 0.1,
            Money = 12.34m,
            Color = DtoColor.GreenBlue,
            MaybeColor = DtoColor.Red,
            MaybeInt = 7,
            MaybeDouble = 1e-9,
            Tags = new List<string> { "a", "bê tông" },
            Numbers = new[] { 1, 2, 3 },
            ReadOnlyValues = new List<double> { 1.5, -2 },
            Map = new Dictionary<string, double> { ["D300"] = 0.003, ["D400"] = 0.0025 },
            Child = new DtoChild { Name = "con", Value = 2.5 },
            Children = new List<DtoChild> { new DtoChild { Name = "c1", Value = 1 }, new DtoChild { Name = "c2", Value = 2 } },
        };

        [Fact]
        public void Serialize_UsesCamelCase()
        {
            var v = JsonValue.Parse(JsonDto.Serialize(Full()));
            var keys = v.Properties.Select(p => p.Key).ToList();
            Assert.Contains("name", keys);
            Assert.Contains("bigCount", keys);
            Assert.Contains("maybeColor", keys);
            Assert.Contains("readOnlyValues", keys);
            Assert.DoesNotContain("Name", keys);
            Assert.Equal("con", v["child"]!["name"]!.AsString());
        }

        [Fact]
        public void Serialize_EnumAsName()
        {
            var v = JsonDto.ToJsonValue(Full());
            Assert.Equal(JsonKind.String, v["color"]!.Kind);
            Assert.Equal("GreenBlue", v["color"]!.AsString());
            Assert.Equal("Red", v["maybeColor"]!.AsString());
        }

        [Fact]
        public void Serialize_SkipsNulls()
        {
            var v = JsonDto.ToJsonValue(new DtoSample());
            Assert.Null(v["name"]);
            Assert.Null(v["maybeInt"]);
            Assert.Null(v["tags"]);
            Assert.Null(v["child"]);
            Assert.Null(v["extra"]);
            // kiểu giá trị vẫn được ghi
            Assert.NotNull(v["count"]);
            Assert.Equal(0.0, v["count"]!.AsNumber());
            Assert.False(v["flag"]!.AsBool());
            Assert.Equal("Red", v["color"]!.AsString());
        }

        [Fact]
        public void Serialize_Null_IsJsonNull()
        {
            Assert.Equal("null", JsonDto.Serialize(null, false));
            Assert.Equal(JsonKind.Null, JsonDto.ToJsonValue(null).Kind);
        }

        [Fact]
        public void Serialize_KindsAndCollections()
        {
            var v = JsonDto.ToJsonValue(Full());
            Assert.Equal(JsonKind.Bool, v["flag"]!.Kind);
            Assert.Equal(JsonKind.Number, v["count"]!.Kind);
            Assert.Equal(JsonKind.Array, v["tags"]!.Kind);
            Assert.Equal(JsonKind.Array, v["numbers"]!.Kind);
            Assert.Equal(JsonKind.Object, v["map"]!.Kind);
            Assert.Equal(0.003, v["map"]!["D300"]!.AsNumber());
            Assert.Equal("c2", v["children"]![1]["name"]!.AsString());
        }

        [Fact]
        public void Serialize_KeepsVietnamese()
        {
            string json = JsonDto.Serialize(Full(), false);
            Assert.Contains("Tuyến N1 – đường chính", json);
            Assert.Contains("bê tông", json);
        }

        [Fact]
        public void Serialize_IndentedAndCompactAreEquivalent()
        {
            var dto = Full();
            string compact = JsonDto.Serialize(dto, false);
            string indented = JsonDto.Serialize(dto, true);
            Assert.DoesNotContain("\n", compact);
            Assert.Contains("\n", indented);
            Assert.Equal(compact, JsonValue.Parse(indented).ToJson());
        }

        [Fact]
        public void RoundTrip_PreservesValues()
        {
            var src = Full();
            var back = JsonDto.Deserialize<DtoSample>(JsonDto.Serialize(src));
            Assert.Equal(src.Name, back.Name);
            Assert.Equal(src.Flag, back.Flag);
            Assert.Equal(src.Count, back.Count);
            Assert.Equal(src.BigCount, back.BigCount);
            Assert.Equal(0.1, back.Ratio);
            Assert.Equal(12.34m, back.Money);
            Assert.Equal(DtoColor.GreenBlue, back.Color);
            Assert.Equal(DtoColor.Red, back.MaybeColor);
            Assert.Equal(7, back.MaybeInt);
            Assert.Equal(1e-9, back.MaybeDouble);
            Assert.Equal(src.Tags, back.Tags);
            Assert.Equal(src.Numbers, back.Numbers);
            Assert.Equal(src.ReadOnlyValues, back.ReadOnlyValues);
            Assert.Equal(src.Map, back.Map);
            Assert.Equal("con", back.Child!.Name);
            Assert.Equal(2.5, back.Child.Value);
            Assert.Equal(new[] { "c1", "c2" }, back.Children!.Select(c => c.Name).ToArray());
            Assert.Equal(new[] { 1.0, 2.0 }, back.Children!.Select(c => c.Value).ToArray());
        }

        [Fact]
        public void RoundTrip_NullsStayNull()
        {
            var back = JsonDto.Deserialize<DtoSample>(JsonDto.Serialize(new DtoSample()));
            Assert.Null(back.Name);
            Assert.Null(back.MaybeInt);
            Assert.Null(back.MaybeColor);
            Assert.Null(back.Tags);
            Assert.Null(back.Child);
        }

        [Fact]
        public void Deserialize_UnknownKeysIgnored()
        {
            var d = JsonDto.Deserialize<DtoChild>("{\"name\":\"a\",\"khongCo\":[1,{\"x\":2}],\"value\":3}");
            Assert.Equal("a", d.Name);
            Assert.Equal(3.0, d.Value);
        }

        [Fact]
        public void Deserialize_KeysCaseInsensitive()
        {
            var d = JsonDto.Deserialize<DtoSample>("{\"NAME\":\"x\",\"Count\":4,\"maybeint\":9,\"COLOR\":\"GreenBlue\"}");
            Assert.Equal("x", d.Name);
            Assert.Equal(4, d.Count);
            Assert.Equal(9, d.MaybeInt);
            Assert.Equal(DtoColor.GreenBlue, d.Color);
        }

        [Fact]
        public void Deserialize_ExplicitNullForNullable()
        {
            var d = JsonDto.Deserialize<DtoSample>("{\"maybeInt\":null,\"name\":null,\"tags\":null}");
            Assert.Null(d.MaybeInt);
            Assert.Null(d.Name);
            Assert.Null(d.Tags);
        }

        [Fact]
        public void Deserialize_MissingKeysKeepDefaults()
        {
            var d = JsonDto.Deserialize<DtoChild>("{}");
            Assert.Equal(string.Empty, d.Name);
            Assert.Equal(0.0, d.Value);
        }

        [Fact]
        public void Deserialize_InterfaceListReadsAsList()
        {
            var d = JsonDto.Deserialize<DtoSample>("{\"readOnlyValues\":[1,2.5]}");
            Assert.IsType<List<double>>(d.ReadOnlyValues);
            Assert.Equal(new[] { 1.0, 2.5 }, d.ReadOnlyValues!.ToArray());
        }

        [Fact]
        public void Deserialize_NonGenericOverload()
        {
            var o = JsonDto.Deserialize("{\"name\":\"z\",\"value\":1.25}", typeof(DtoChild));
            var c = Assert.IsType<DtoChild>(o);
            Assert.Equal("z", c.Name);
            Assert.Equal(1.25, c.Value);
        }

        [Fact]
        public void FromJsonValue_Works()
        {
            var o = JsonDto.FromJsonValue(JsonValue.Parse("{\"name\":\"q\"}"), typeof(DtoChild));
            Assert.Equal("q", Assert.IsType<DtoChild>(o).Name);
        }

        [Fact]
        public void JsonValueProperty_PassedThrough()
        {
            var d = JsonDto.Deserialize<DtoSample>("{\"extra\":{\"k\":[1,2]}}");
            Assert.NotNull(d.Extra);
            Assert.Equal(2.0, d.Extra!["k"]![1].AsNumber());
            var v = JsonDto.ToJsonValue(d);
            Assert.Equal("{\"k\":[1,2]}", v["extra"]!.ToJson());
        }

        [Fact]
        public void Deserialize_TopLevelList()
        {
            var list = JsonDto.Deserialize<List<DtoChild>>("[{\"name\":\"a\"},{\"name\":\"b\"}]");
            Assert.Equal(new[] { "a", "b" }, list.Select(c => c.Name).ToArray());
        }

        [Fact]
        public void Deserialize_SyntaxError_JsonParseException() =>
            Assert.Throws<JsonParseException>(() => JsonDto.Deserialize<DtoChild>("{\"name\":"));

        [Theory]
        [InlineData("{\"count\":\"abc\"}", "count")]
        [InlineData("{\"flag\":1}", "flag")]
        [InlineData("{\"name\":123}", "name")]
        [InlineData("{\"color\":\"Tim\"}", "color")]
        [InlineData("{\"tags\":{\"a\":1}}", "tags")]
        [InlineData("{\"child\":[1]}", "child")]
        [InlineData("{\"count\":1.5}", "count")]
        public void Deserialize_WrongType_FormatExceptionNamesProperty(string json, string prop)
        {
            var ex = Assert.ThrowsAny<FormatException>(() => JsonDto.Deserialize<DtoSample>(json));
            Assert.IsNotType<JsonParseException>(ex);
            Assert.Contains(prop, ex.Message, StringComparison.OrdinalIgnoreCase);
        }
    }
}
