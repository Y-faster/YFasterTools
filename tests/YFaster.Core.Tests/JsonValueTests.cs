using System;
using System.Linq;
using Xunit;
using YFaster.Core.Json;

namespace YFaster.Core.Tests
{
    public class JsonValueTests
    {
        [Fact]
        public void Parse_Scalars()
        {
            Assert.Equal(JsonKind.Null, JsonValue.Parse("null").Kind);
            Assert.Equal(JsonKind.Bool, JsonValue.Parse("true").Kind);
            Assert.True(JsonValue.Parse("true").AsBool());
            Assert.False(JsonValue.Parse("false").AsBool());
            Assert.Equal(JsonKind.Number, JsonValue.Parse("42").Kind);
            Assert.Equal(42.0, JsonValue.Parse("42").AsNumber());
            Assert.Equal(JsonKind.String, JsonValue.Parse("\"abc\"").Kind);
            Assert.Equal("abc", JsonValue.Parse("\"abc\"").AsString());
            Assert.Equal(JsonKind.Array, JsonValue.Parse("[]").Kind);
            Assert.Equal(JsonKind.Object, JsonValue.Parse("{}").Kind);
        }

        [Fact]
        public void Parse_AllowsSurroundingWhitespace() =>
            Assert.Equal(1.0, JsonValue.Parse(" \r\n\t 1 \n").AsNumber());

        [Theory]
        [InlineData("-12.5", -12.5)]
        [InlineData("1.5e3", 1500.0)]
        [InlineData("1.5E+3", 1500.0)]
        [InlineData("2e-3", 0.002)]
        [InlineData("0", 0.0)]
        [InlineData("-0.25", -0.25)]
        public void Parse_Numbers(string json, double expected) =>
            Assert.Equal(expected, JsonValue.Parse(json).AsNumber(), 12);

        [Fact]
        public void Parse_Nested()
        {
            var v = JsonValue.Parse("{\"a\":[1,{\"b\":[true,null]},\"x\"],\"c\":{\"d\":{\"e\":-1}}}");
            Assert.Equal(JsonKind.Object, v.Kind);
            var a = v["a"]!;
            Assert.Equal(3, a.Items.Count);
            Assert.Equal(1.0, a[0].AsNumber());
            Assert.True(a[1]["b"]![0].AsBool());
            Assert.Equal(JsonKind.Null, a[1]["b"]![1].Kind);
            Assert.Equal("x", a[2].AsString());
            Assert.Equal(-1.0, v["c"]!["d"]!["e"]!.AsNumber());
        }

        [Fact]
        public void Parse_Escapes()
        {
            Assert.Equal("a\nb", JsonValue.Parse("\"a\\nb\"").AsString());
            Assert.Equal("say \"hi\"", JsonValue.Parse("\"say \\\"hi\\\"\"").AsString());
            Assert.Equal("C:\\x", JsonValue.Parse("\"C:\\\\x\"").AsString());
            Assert.Equal("a/b\t\r\b\f", JsonValue.Parse("\"a\\/b\\t\\r\\b\\f\"").AsString());
            Assert.Equal("é", JsonValue.Parse("\"\\u00e9\"").AsString());
            Assert.Equal("é", JsonValue.Parse("\"\\u00E9\"").AsString());
            Assert.Equal("😀", JsonValue.Parse("\"\\ud83d\\ude00\"").AsString());
        }

        [Fact]
        public void Parse_RawUnicode()
        {
            Assert.Equal("Đường ống D300 – thoát nước", JsonValue.Parse("\"Đường ống D300 – thoát nước\"").AsString());
            Assert.Equal("😀", JsonValue.Parse("\"😀\"").AsString());
        }

        [Fact]
        public void ToJson_KeepsVietnameseUnescaped()
        {
            var o = JsonValue.NewObject();
            o["tên"] = JsonValue.From("Cống tròn bê tông cốt thép");
            string json = o.ToJson();
            Assert.Contains("Cống tròn bê tông cốt thép", json);
            Assert.Contains("\"tên\"", json);
            Assert.DoesNotContain("\\u", json);
        }

        [Fact]
        public void ToJson_EscapesSpecialCharacters()
        {
            var s = "a\"b\\c\nd\te";
            string json = JsonValue.From(s).ToJson();
            Assert.Contains("\\\"", json);
            Assert.Contains("\\\\", json);
            Assert.Contains("\\n", json);
            Assert.DoesNotContain("\n", json);
            Assert.Equal(s, JsonValue.Parse(json).AsString());
        }

        [Fact]
        public void ToJson_ControlCharEscaped()
        {
            string json = JsonValue.From("x\u0001y").ToJson();
            Assert.True(json.IndexOf('\u0001') < 0, json); // so sánh ordinal: DoesNotContain dùng culture, ICU bỏ qua ký tự điều khiển
            Assert.Equal("x\u0001y", JsonValue.Parse(json).AsString());
        }

        [Fact]
        public void ToJson_Scalars()
        {
            Assert.Equal("null", JsonValue.Null.ToJson());
            Assert.Equal("true", JsonValue.From(true).ToJson());
            Assert.Equal("false", JsonValue.From(false).ToJson());
            Assert.Equal("\"abc\"", JsonValue.From("abc").ToJson());
            Assert.Equal(JsonKind.Null, JsonValue.From((string?)null).Kind);
        }

        [Fact]
        public void ToJson_IntegralDoubleHasNoFraction()
        {
            Assert.Equal("3", JsonValue.From(3.0).ToJson());
            Assert.Equal("3", JsonValue.Parse("3.0").ToJson());
            Assert.Equal("-7", JsonValue.From(-7.0).ToJson());
        }

        [Fact]
        public void ToJson_NumbersInvariantRoundTrip()
        {
            Assert.Equal("0.1", JsonValue.From(0.1).ToJson());
            Assert.Equal("-12.5", JsonValue.From(-12.5).ToJson());
            foreach (var d in new[] { 0.1, 1e-9, 1.0 / 3.0, 123456789.123, -1e20, double.Epsilon })
                Assert.Equal(d, JsonValue.Parse(JsonValue.From(d).ToJson()).AsNumber());
        }

        [Fact]
        public void ToJson_NaN_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => JsonValue.From(double.NaN).ToJson());
            Assert.Throws<InvalidOperationException>(() => JsonValue.From(double.PositiveInfinity).ToJson());
        }

        [Fact]
        public void ToJson_Compact_HasNoWhitespace()
        {
            var v = JsonValue.Parse("{ \"a\" : [ 1 , 2 ] , \"b\" : { } }");
            Assert.Equal("{\"a\":[1,2],\"b\":{}}", v.ToJson());
        }

        [Fact]
        public void ToJson_Indented_UsesTwoSpaces()
        {
            var v = JsonValue.Parse("{\"a\":{\"b\":1},\"c\":[2]}");
            string json = v.ToJson(indented: true);
            Assert.DoesNotContain("\t", json);
            Assert.DoesNotContain("\r", json);
            var lines = json.Split('\n');
            Assert.Equal("{", lines[0]);
            Assert.Equal("}", lines[lines.Length - 1]);
            Assert.StartsWith("  \"a\"", lines[1]);
            Assert.False(lines[1].StartsWith("   "));
            Assert.Contains(lines, l => l.StartsWith("    \"b\"") && !l.StartsWith("     "));
            Assert.Contains(lines, l => l.StartsWith("  \"c\"") && !l.StartsWith("   "));
            Assert.Contains(lines, l => l == "    2");
            // Thụt lề không đổi nội dung
            Assert.Equal(v.ToJson(), JsonValue.Parse(json).ToJson());
        }

        [Fact]
        public void RoundTrip_ParseToJsonParse()
        {
            const string src = "{\"tên\":\"Tuyến N1\",\"lý trình\":[0,125.5,-3.25e-4],\"ok\":true,\"x\":null,\"o\":{\"s\":\"a\\\"b\\\\c\\n😀\"}}";
            var v1 = JsonValue.Parse(src);
            string j1 = v1.ToJson();
            var v2 = JsonValue.Parse(j1);
            Assert.Equal(j1, v2.ToJson());
            Assert.Equal(j1, JsonValue.Parse(v1.ToJson(true)).ToJson());
            Assert.Equal("a\"b\\c\n😀", v2["o"]!["s"]!.AsString());
            Assert.Equal(-3.25e-4, v2["lý trình"]![2].AsNumber());
        }

        [Fact]
        public void Object_KeepsPropertyOrder()
        {
            var v = JsonValue.Parse("{\"z\":1,\"a\":2,\"m\":3}");
            Assert.Equal(new[] { "z", "a", "m" }, v.Properties.Select(p => p.Key).ToArray());
            Assert.Equal("{\"z\":1,\"a\":2,\"m\":3}", v.ToJson());

            var o = JsonValue.NewObject();
            o["y"] = JsonValue.From(1);
            o["b"] = JsonValue.From(2);
            o["k"] = JsonValue.From(3);
            Assert.Equal(new[] { "y", "b", "k" }, o.Properties.Select(p => p.Key).ToArray());
        }

        [Fact]
        public void Object_SetExistingKey_Replaces()
        {
            var o = JsonValue.NewObject();
            o["a"] = JsonValue.From(1);
            o["a"] = JsonValue.From("x");
            Assert.Single(o.Properties);
            Assert.Equal("x", o["a"]!.AsString());
        }

        [Fact]
        public void Object_MissingKey_ReturnsNull()
        {
            var o = JsonValue.Parse("{\"a\":1}");
            Assert.Null(o["b"]);
            Assert.Null(JsonValue.NewObject()["a"]);
        }

        [Fact]
        public void Indexer_OnNonObject_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => JsonValue.NewArray()["a"]);
            Assert.Throws<InvalidOperationException>(() => { JsonValue.From(1)["a"] = JsonValue.Null; });
        }

        [Fact]
        public void Array_AddAndIndex()
        {
            var a = JsonValue.NewArray();
            a.Add(JsonValue.From(1));
            a.Add(JsonValue.From("hai"));
            a.Add(JsonValue.Null);
            Assert.Equal(3, a.Items.Count);
            Assert.Equal("hai", a[1].AsString());
            Assert.Equal("[1,\"hai\",null]", a.ToJson());
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("[1,2,]")]
        [InlineData("{\"a\":1,}")]
        [InlineData("\"abc")]
        [InlineData("{\"a\":\"abc}")]
        [InlineData("1 2")]
        [InlineData("{} x")]
        [InlineData("[1]]")]
        [InlineData("{a:1}")]
        [InlineData("{\"a\" 1}")]
        [InlineData("[1 2]")]
        [InlineData("tru")]
        [InlineData("nul")]
        [InlineData("'abc'")]
        [InlineData("\"\\x\"")]
        [InlineData("[")]
        [InlineData("{")]
        public void Parse_SyntaxError_Throws(string json) =>
            Assert.Throws<JsonParseException>(() => JsonValue.Parse(json));

        [Fact]
        public void ParseException_IsFormatException_WithPosition()
        {
            var ex = Assert.Throws<JsonParseException>(() => JsonValue.Parse("[1,2,]"));
            Assert.IsAssignableFrom<FormatException>(ex);
            Assert.True(ex.Position >= 0);
        }
    }
}
