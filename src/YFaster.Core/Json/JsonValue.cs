using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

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
        // Giới hạn độ sâu lồng nhau khi phân tích/xuất, tránh tràn ngăn xếp với dữ liệu xấu.
        private const int MaxDepth = 256;

        private static readonly JsonValue NullInstance = new JsonValue(JsonKind.Null);
        private static readonly JsonValue TrueInstance = new JsonValue(JsonKind.Bool) { _bool = true };
        private static readonly JsonValue FalseInstance = new JsonValue(JsonKind.Bool) { _bool = false };

        private readonly JsonKind _kind;
        private bool _bool;
        private double _number;
        private string? _string;
        private List<KeyValuePair<string, JsonValue>>? _properties;
        private List<JsonValue>? _items;

        private JsonValue(JsonKind kind)
        {
            _kind = kind;
            if (kind == JsonKind.Object) _properties = new List<KeyValuePair<string, JsonValue>>();
            else if (kind == JsonKind.Array) _items = new List<JsonValue>();
        }

        public JsonKind Kind => _kind;

        // Null/true/false là bất biến nên dùng chung một đối tượng.
        public static JsonValue Null => NullInstance;
        public static JsonValue From(bool value) => value ? TrueInstance : FalseInstance;
        public static JsonValue From(double value) => new JsonValue(JsonKind.Number) { _number = value };
        public static JsonValue From(string? value) => value == null ? NullInstance : new JsonValue(JsonKind.String) { _string = value }; // null -> Null
        public static JsonValue NewObject() => new JsonValue(JsonKind.Object);
        public static JsonValue NewArray() => new JsonValue(JsonKind.Array);

        /// <summary>Phân tích chuỗi JSON. Ném <see cref="JsonParseException"/> khi sai cú pháp hoặc còn ký tự thừa.</summary>
        public static JsonValue Parse(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            var parser = new Parser(json);
            return parser.ParseDocument();
        }

        /// <summary>Xuất JSON. indented = true: thụt lề 2 dấu cách, xuống dòng "\n". Số dùng InvariantCulture, dạng "R".</summary>
        public string ToJson(bool indented = false)
        {
            var sb = new StringBuilder();
            Write(sb, indented, 0);
            return sb.ToString();
        }

        public override string ToString() => ToJson(false);

        /// <summary>Object: đọc (trả null nếu không có khóa) / ghi (thêm hoặc thay). Ném InvalidOperationException nếu không phải object.</summary>
        public JsonValue? this[string key]
        {
            get
            {
                var props = RequireObject();
                if (key == null) throw new ArgumentNullException(nameof(key));
                int i = IndexOfKey(props, key);
                return i >= 0 ? props[i].Value : null;
            }
            set
            {
                var props = RequireObject();
                if (key == null) throw new ArgumentNullException(nameof(key));
                var v = value ?? NullInstance; // gán null C# = giá trị JSON null
                int i = IndexOfKey(props, key);
                if (i >= 0) props[i] = new KeyValuePair<string, JsonValue>(key, v); // thay tại chỗ, giữ thứ tự
                else props.Add(new KeyValuePair<string, JsonValue>(key, v));
            }
        }

        /// <summary>Array: phần tử thứ i.</summary>
        public JsonValue this[int index]
        {
            get
            {
                var items = RequireArray();
                if (index < 0 || index >= items.Count) throw new ArgumentOutOfRangeException(nameof(index));
                return items[index];
            }
        }

        /// <summary>Array: thêm phần tử.</summary>
        public void Add(JsonValue item) => RequireArray().Add(item ?? NullInstance);

        public IReadOnlyList<KeyValuePair<string, JsonValue>> Properties => RequireObject();
        public IReadOnlyList<JsonValue> Items => RequireArray();

        public bool AsBool() => _kind == JsonKind.Bool ? _bool : throw WrongKind("bool");
        public double AsNumber() => _kind == JsonKind.Number ? _number : throw WrongKind("số");
        public string AsString() => _kind == JsonKind.String ? _string! : throw WrongKind("chuỗi");

        // ---------- nội bộ ----------

        private List<KeyValuePair<string, JsonValue>> RequireObject() =>
            _properties ?? throw new InvalidOperationException("Giá trị JSON không phải object (đang là " + _kind + ").");

        private List<JsonValue> RequireArray() =>
            _items ?? throw new InvalidOperationException("Giá trị JSON không phải mảng (đang là " + _kind + ").");

        private InvalidOperationException WrongKind(string expected) =>
            new InvalidOperationException("Giá trị JSON không phải " + expected + " (đang là " + _kind + ").");

        private static int IndexOfKey(List<KeyValuePair<string, JsonValue>> props, string key)
        {
            for (int i = 0; i < props.Count; i++)
                if (string.Equals(props[i].Key, key, StringComparison.Ordinal)) return i;
            return -1;
        }

        private void Write(StringBuilder sb, bool indented, int depth)
        {
            if (depth > MaxDepth) throw new InvalidOperationException("Cây JSON lồng quá sâu (có thể bị vòng lặp).");
            switch (_kind)
            {
                case JsonKind.Null: sb.Append("null"); break;
                case JsonKind.Bool: sb.Append(_bool ? "true" : "false"); break;
                case JsonKind.Number: sb.Append(FormatNumber(_number)); break;
                case JsonKind.String: WriteString(sb, _string!); break;
                case JsonKind.Array:
                    {
                        var items = _items!;
                        if (items.Count == 0) { sb.Append("[]"); break; }
                        sb.Append('[');
                        for (int i = 0; i < items.Count; i++)
                        {
                            if (i > 0) sb.Append(',');
                            if (indented) NewLine(sb, depth + 1);
                            items[i].Write(sb, indented, depth + 1);
                        }
                        if (indented) NewLine(sb, depth);
                        sb.Append(']');
                        break;
                    }
                case JsonKind.Object:
                    {
                        var props = _properties!;
                        if (props.Count == 0) { sb.Append("{}"); break; }
                        sb.Append('{');
                        for (int i = 0; i < props.Count; i++)
                        {
                            if (i > 0) sb.Append(',');
                            if (indented) NewLine(sb, depth + 1);
                            WriteString(sb, props[i].Key);
                            sb.Append(indented ? ": " : ":");
                            props[i].Value.Write(sb, indented, depth + 1);
                        }
                        if (indented) NewLine(sb, depth);
                        sb.Append('}');
                        break;
                    }
            }
        }

        private static void NewLine(StringBuilder sb, int depth)
        {
            sb.Append('\n');
            sb.Append(' ', depth * 2);
        }

        /// <summary>Số dạng "R" InvariantCulture (3.0 -> "3"). JSON không biểu diễn được NaN/Infinity.</summary>
        internal static string FormatNumber(double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d))
                throw new InvalidOperationException("JSON không biểu diễn được giá trị số " + d.ToString(CultureInfo.InvariantCulture) + ".");
            return d.ToString("R", CultureInfo.InvariantCulture);
        }

        /// <summary>Escape ", \ và ký tự điều khiển &lt; 0x20; giữ nguyên Unicode (tiếng Việt) không escape.</summary>
        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        /// <summary>Bộ phân tích đệ quy xuống theo ngữ pháp RFC 8259.</summary>
        private sealed class Parser
        {
            private readonly string _s;
            private int _pos;

            public Parser(string s) { _s = s; }

            public JsonValue ParseDocument()
            {
                SkipWhitespace();
                var v = ParseValue(0);
                SkipWhitespace();
                if (_pos < _s.Length) throw Error("Còn ký tự thừa sau giá trị JSON");
                return v;
            }

            private JsonParseException Error(string message) => new JsonParseException(message, _pos);

            private void SkipWhitespace()
            {
                while (_pos < _s.Length)
                {
                    char c = _s[_pos];
                    if (c == ' ' || c == '\t' || c == '\n' || c == '\r') _pos++;
                    else break;
                }
            }

            private JsonValue ParseValue(int depth)
            {
                if (depth > MaxDepth) throw Error("JSON lồng quá sâu");
                if (_pos >= _s.Length) throw Error("Thiếu giá trị JSON (hết chuỗi)");
                char c = _s[_pos];
                switch (c)
                {
                    case '{': return ParseObject(depth);
                    case '[': return ParseArray(depth);
                    case '"': return From(ParseString());
                    case 't': ExpectLiteral("true"); return TrueInstance;
                    case 'f': ExpectLiteral("false"); return FalseInstance;
                    case 'n': ExpectLiteral("null"); return NullInstance;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();
                        throw Error("Ký tự không hợp lệ '" + Printable(c) + "'");
                }
            }

            private static string Printable(char c) => c < 0x20 ? "\\u" + ((int)c).ToString("x4", CultureInfo.InvariantCulture) : c.ToString();

            private void ExpectLiteral(string lit)
            {
                if (_pos + lit.Length > _s.Length || string.CompareOrdinal(_s, _pos, lit, 0, lit.Length) != 0)
                    throw Error("Từ khóa không hợp lệ, cần '" + lit + "'");
                _pos += lit.Length;
            }

            private JsonValue ParseObject(int depth)
            {
                var obj = NewObject();
                _pos++; // '{'
                SkipWhitespace();
                if (_pos < _s.Length && _s[_pos] == '}') { _pos++; return obj; }
                while (true)
                {
                    SkipWhitespace();
                    if (_pos >= _s.Length) throw Error("Object chưa đóng, thiếu '}'");
                    if (_s[_pos] != '"') throw Error("Cần tên thuộc tính dạng chuỗi");
                    string key = ParseString();
                    SkipWhitespace();
                    if (_pos >= _s.Length || _s[_pos] != ':') throw Error("Thiếu ':' sau tên thuộc tính");
                    _pos++;
                    SkipWhitespace();
                    var value = ParseValue(depth + 1);
                    obj[key] = value; // khóa trùng: giá trị sau thay giá trị trước, giữ vị trí đầu
                    SkipWhitespace();
                    if (_pos >= _s.Length) throw Error("Object chưa đóng, thiếu '}'");
                    char c = _s[_pos];
                    if (c == ',') { _pos++; continue; }
                    if (c == '}') { _pos++; return obj; }
                    throw Error("Cần ',' hoặc '}' trong object");
                }
            }

            private JsonValue ParseArray(int depth)
            {
                var arr = NewArray();
                _pos++; // '['
                SkipWhitespace();
                if (_pos < _s.Length && _s[_pos] == ']') { _pos++; return arr; }
                while (true)
                {
                    SkipWhitespace();
                    arr.Add(ParseValue(depth + 1));
                    SkipWhitespace();
                    if (_pos >= _s.Length) throw Error("Mảng chưa đóng, thiếu ']'");
                    char c = _s[_pos];
                    if (c == ',') { _pos++; continue; }
                    if (c == ']') { _pos++; return arr; }
                    throw Error("Cần ',' hoặc ']' trong mảng");
                }
            }

            private string ParseString()
            {
                int start = _pos;
                _pos++; // '"'
                StringBuilder? sb = null;
                int runStart = _pos;
                while (true)
                {
                    if (_pos >= _s.Length) { _pos = start; throw Error("Chuỗi chưa đóng, thiếu '\"'"); }
                    char c = _s[_pos];
                    if (c == '"')
                    {
                        string result = sb == null
                            ? _s.Substring(runStart, _pos - runStart)
                            : sb.Append(_s, runStart, _pos - runStart).ToString();
                        _pos++;
                        return result;
                    }
                    if (c < 0x20) throw Error("Ký tự điều khiển chưa escape trong chuỗi");
                    if (c != '\\') { _pos++; continue; }

                    // Gặp escape: chuyển sang dựng chuỗi bằng StringBuilder
                    if (sb == null) sb = new StringBuilder();
                    sb.Append(_s, runStart, _pos - runStart);
                    _pos++;
                    if (_pos >= _s.Length) throw Error("Escape không hoàn chỉnh");
                    char e = _s[_pos];
                    switch (e)
                    {
                        case '"': sb.Append('"'); _pos++; break;
                        case '\\': sb.Append('\\'); _pos++; break;
                        case '/': sb.Append('/'); _pos++; break;
                        case 'b': sb.Append('\b'); _pos++; break;
                        case 'f': sb.Append('\f'); _pos++; break;
                        case 'n': sb.Append('\n'); _pos++; break;
                        case 'r': sb.Append('\r'); _pos++; break;
                        case 't': sb.Append('\t'); _pos++; break;
                        case 'u':
                            {
                                _pos++;
                                // \uXXXX; cặp surrogate 😀 ghép tự nhiên vì chuỗi .NET là UTF-16.
                                // Surrogate lẻ được giữ nguyên (RFC 8259 cho phép về ngữ pháp).
                                sb.Append(ReadHex4());
                                break;
                            }
                        default:
                            throw Error("Escape không hợp lệ '\\" + Printable(e) + "'");
                    }
                    runStart = _pos;
                }
            }

            private char ReadHex4()
            {
                if (_pos + 4 > _s.Length) throw Error("Escape \\u cần 4 chữ số hex");
                int v = 0;
                for (int i = 0; i < 4; i++)
                {
                    char h = _s[_pos + i];
                    int d;
                    if (h >= '0' && h <= '9') d = h - '0';
                    else if (h >= 'a' && h <= 'f') d = h - 'a' + 10;
                    else if (h >= 'A' && h <= 'F') d = h - 'A' + 10;
                    else { _pos += i; throw Error("Chữ số hex không hợp lệ trong escape \\u"); }
                    v = (v << 4) | d;
                }
                _pos += 4;
                return (char)v;
            }

            private JsonValue ParseNumber()
            {
                int start = _pos;
                if (_s[_pos] == '-') _pos++;
                if (_pos >= _s.Length) throw Error("Số không hợp lệ");
                if (_s[_pos] == '0')
                {
                    _pos++;
                    if (_pos < _s.Length && IsDigit(_s[_pos])) throw Error("Số không được có chữ số 0 đứng đầu");
                }
                else if (_s[_pos] >= '1' && _s[_pos] <= '9')
                {
                    while (_pos < _s.Length && IsDigit(_s[_pos])) _pos++;
                }
                else throw Error("Số không hợp lệ");

                if (_pos < _s.Length && _s[_pos] == '.')
                {
                    _pos++;
                    if (_pos >= _s.Length || !IsDigit(_s[_pos])) throw Error("Cần chữ số sau dấu '.'");
                    while (_pos < _s.Length && IsDigit(_s[_pos])) _pos++;
                }
                if (_pos < _s.Length && (_s[_pos] == 'e' || _s[_pos] == 'E'))
                {
                    _pos++;
                    if (_pos < _s.Length && (_s[_pos] == '+' || _s[_pos] == '-')) _pos++;
                    if (_pos >= _s.Length || !IsDigit(_s[_pos])) throw Error("Cần chữ số ở phần mũ");
                    while (_pos < _s.Length && IsDigit(_s[_pos])) _pos++;
                }

                string text = _s.Substring(start, _pos - start);
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
                    || double.IsInfinity(d))
                {
                    _pos = start;
                    throw Error("Số vượt phạm vi double");
                }
                return From(d);
            }

            private static bool IsDigit(char c) => c >= '0' && c <= '9';
        }
    }
}
