using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

namespace BlueLauncher
{
    public static class Json
    {
        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer
        {
            MaxJsonLength = int.MaxValue,
            RecursionLimit = 256
        };

        public static Dictionary<string, object> Obj(string json)
        {
            return Serializer.Deserialize<Dictionary<string, object>>(json);
        }

        public static string ToJson(object value)
        {
            return Serializer.Serialize(value);
        }

        public static T FromJson<T>(string json)
        {
            return Serializer.Deserialize<T>(json);
        }

        public static object[] A(Dictionary<string, object> o, string key)
        {
            return List(o, key).ToArray();
        }

        public static List<object> List(Dictionary<string, object> o, string key)
        {
            object v = null;
            if (o != null) o.TryGetValue(key, out v);
            return FromObject(v);
        }

        public static List<object> FromObject(object v)
        {
            List<object> result = new List<object>();
            if (v == null || v is string) return result;
            System.Collections.IEnumerable en = v as System.Collections.IEnumerable;
            if (en == null) return result;
            foreach (object item in en) result.Add(item);
            return result;
        }

        public static Dictionary<string, object> O(Dictionary<string, object> o, string key)
        {
            object v;
            if (o != null && o.TryGetValue(key, out v) && v is Dictionary<string, object>)
                return (Dictionary<string, object>)v;
            return null;
        }

        public static string S(Dictionary<string, object> o, string key, string def)
        {
            object v;
            if (o != null && o.TryGetValue(key, out v) && v != null)
                return Convert.ToString(v, CultureInfo.InvariantCulture);
            return def;
        }

        public static string S(Dictionary<string, object> o, string key)
        {
            return S(o, key, "");
        }

        public static bool B(Dictionary<string, object> o, string key, bool def)
        {
            object v;
            if (o != null && o.TryGetValue(key, out v) && v != null)
            {
                if (v is bool) return (bool)v;
                bool b;
                if (bool.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), out b)) return b;
            }
            return def;
        }

        public static long L(Dictionary<string, object> o, string key, long def)
        {
            object v;
            if (o != null && o.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToInt64(v, CultureInfo.InvariantCulture); }
                catch { }
            }
            return def;
        }

        public static int I(Dictionary<string, object> o, string key, int def)
        {
            return (int)L(o, key, def);
        }

        public static bool Has(Dictionary<string, object> o, string key)
        {
            return o != null && o.ContainsKey(key) && o[key] != null;
        }
    }
}
