#if FULL_DESKTOP
using System;
using System.Collections.Generic;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

// Preserve the data types used by existing settings, playsets and the WebView bridge.
// No type names, converters or executable types are read from a manifest.
namespace System.Web.Script.Serialization {
    internal sealed class JavaScriptSerializer {
        internal int MaxJsonLength { get; set; } = 2097152;
        internal int RecursionLimit { get; set; } = 100;
        static readonly JavaScriptEncoder Unicode = JavaScriptEncoder.Create(UnicodeRanges.All);
        JsonSerializerOptions Options() => new JsonSerializerOptions {
            IncludeFields=true, Encoder=Unicode, MaxDepth=RecursionLimit, AllowDuplicateProperties=false
        };
        void Check(string text) {
            if (text==null||text.Length>MaxJsonLength) throw new ArgumentException("JSON 超过长度限制。");
        }
        public string Serialize(object value) {
            string text=JsonSerializer.Serialize(value,Options());
            Check(text);return text;
        }
        public T Deserialize<T>(string text) {
            Check(text);
            try {return JsonSerializer.Deserialize<T>(text,Options());}
            catch(JsonException ex){throw new ArgumentException("JSON 格式无效。",ex);}
        }
        public object DeserializeObject(string text) {
            Check(text);
            try {
                using var doc=JsonDocument.Parse(text,new JsonDocumentOptions{MaxDepth=RecursionLimit,AllowDuplicateProperties=false});
                return Value(doc.RootElement);
            }catch(JsonException ex){throw new ArgumentException("JSON 格式无效。",ex);}
        }
        static object Value(JsonElement e) {
            switch(e.ValueKind){
                case JsonValueKind.Object:
                    var map=new Dictionary<string,object>(StringComparer.Ordinal);
                    foreach(var p in e.EnumerateObject())map.Add(p.Name,Value(p.Value));
                    return map;
                case JsonValueKind.Array:
                    var a=new object[e.GetArrayLength()];
                    int index=0;
                    foreach(var item in e.EnumerateArray())a[index++]=Value(item);
                    return a;
                case JsonValueKind.String:return e.GetString();
                case JsonValueKind.True:return true;
                case JsonValueKind.False:return false;
                case JsonValueKind.Null:return null;
                case JsonValueKind.Number:
                    if(e.TryGetInt32(out int i))return i;
                    if(e.TryGetInt64(out long l))return l;
                    if(e.TryGetDecimal(out decimal d))return d;
                    if(e.TryGetDouble(out double f)&&Double.IsFinite(f))return f;
                    throw new ArgumentException("JSON 数字超出范围。");
                default:throw new ArgumentException("JSON 格式无效。");
            }
        }
    }
}
#endif
