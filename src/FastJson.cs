// Établi — AGPL-3.0 (adapté de ToothVibe 1.1.2, AGPL-3.0)
// FastJsonWriter : serialiseur JSON rapide pour la sauvegarde du conteneur.
// JavaScriptSerializer (reflexion pure) demande ~2 s avec 40 000 rendez-vous,
// ce qui depasse le budget de Save() (< 700 ms, seuil teste). Ici les
// accesseurs publics (champs + proprietes) sont compiles une fois par type
// (arbres d'expressions) puis reutilises. Le format produit est compatible
// avec JavaScriptSerializer (utilise pour la lecture) : memes noms de membres,
// booleens/nombres en invariant, dates en \/Date(ms)\/.
// Les proprietes calculees sans setter (StartDt, EndDt...) sont ignorees :
// elles ne sont jamais persistees et restent calculees au chargement.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;

namespace Etabli
{
    public static class FastJsonWriter
    {
        private sealed class MemberWriter
        {
            public string Prefix;
            public Action<StringBuilder, object> Write;
        }

        private sealed class TypeInfo
        {
            public MemberWriter[] Members;
        }

        // Application mono-thread (interface Windows Forms) : pas de verrou.
        private static readonly Dictionary<Type, TypeInfo> _types =
            new Dictionary<Type, TypeInfo>();

        [ThreadStatic]
        private static char[] _numBuf;

        private static readonly DateTime EpochUtc = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static string Serialize(object root)
        {
            StringBuilder sb = new StringBuilder(1024 * 256);
            WriteValue(sb, root);
            return sb.ToString();
        }

        private static TypeInfo Info(Type t)
        {
            TypeInfo ti;
            if (_types.TryGetValue(t, out ti)) return ti;
            List<MemberWriter> list = new List<MemberWriter>();
            int idx = 0;
            foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.IsInitOnly) continue;
                ParameterExpression o = Expression.Parameter(typeof(object), "o");
                Expression access = Expression.Field(Expression.Convert(o, t), f);
                list.Add(BuildMember(idx++, f.Name, f.FieldType, o, access, false));
            }
            foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!p.CanRead || !p.CanWrite) continue;
                if (p.GetIndexParameters().Length > 0) continue;
                ParameterExpression o = Expression.Parameter(typeof(object), "o");
                Expression access = Expression.Property(Expression.Convert(o, t), p);
                list.Add(BuildMember(idx++, p.Name, p.PropertyType, o, access, true));
            }
            ti = new TypeInfo();
            ti.Members = list.ToArray();
            _types[t] = ti;
            return ti;
        }

        private static MemberWriter BuildMember(int index, string name, Type mType,
            ParameterExpression o, Expression access, bool guardThrow)
        {
            StringBuilder psb = new StringBuilder(name.Length + 4);
            if (index > 0) psb.Append(',');
            WriteString(psb, name);
            psb.Append(':');

            MemberWriter mw = new MemberWriter();
            mw.Prefix = psb.ToString();

            if (!guardThrow)
            {
                if (mType == typeof(string))
                {
                    Func<object, string> get = Expression.Lambda<Func<object, string>>(access, o).Compile();
                    mw.Write = delegate(StringBuilder sb, object obj)
                    {
                        string s = get(obj);
                        if (s == null) sb.Append("null");
                        else WriteString(sb, s);
                    };
                    return mw;
                }
                if (mType == typeof(int))
                {
                    Func<object, int> get = Expression.Lambda<Func<object, int>>(access, o).Compile();
                    mw.Write = delegate(StringBuilder sb, object obj) { AppendLong(sb, get(obj)); };
                    return mw;
                }
                if (mType == typeof(long))
                {
                    Func<object, long> get = Expression.Lambda<Func<object, long>>(access, o).Compile();
                    mw.Write = delegate(StringBuilder sb, object obj) { AppendLong(sb, get(obj)); };
                    return mw;
                }
                if (mType == typeof(bool))
                {
                    Func<object, bool> get = Expression.Lambda<Func<object, bool>>(access, o).Compile();
                    mw.Write = delegate(StringBuilder sb, object obj) { sb.Append(get(obj) ? "true" : "false"); };
                    return mw;
                }
                if (mType == typeof(double))
                {
                    Func<object, double> get = Expression.Lambda<Func<object, double>>(access, o).Compile();
                    mw.Write = delegate(StringBuilder sb, object obj)
                    {
                        double d = get(obj);
                        if (double.IsNaN(d) || double.IsInfinity(d)) sb.Append('0');
                        else sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                    };
                    return mw;
                }
                if (mType == typeof(DateTime))
                {
                    Func<object, DateTime> get = Expression.Lambda<Func<object, DateTime>>(access, o).Compile();
                    mw.Write = delegate(StringBuilder sb, object obj) { WriteDate(sb, get(obj)); };
                    return mw;
                }
            }

            Func<object, object> boxGet = Expression.Lambda<Func<object, object>>(
                Expression.Convert(access, typeof(object)), o).Compile();
            if (guardThrow)
            {
                mw.Write = delegate(StringBuilder sb, object obj)
                {
                    object v;
                    try { v = boxGet(obj); }
                    catch { v = null; }
                    WriteValue(sb, v);
                };
            }
            else
            {
                mw.Write = delegate(StringBuilder sb, object obj)
                {
                    WriteValue(sb, boxGet(obj));
                };
            }
            return mw;
        }

        private static void WriteDate(StringBuilder sb, DateTime dt)
        {
            long ms = (long)(dt.ToUniversalTime() - EpochUtc).TotalMilliseconds;
            sb.Append("\"\\/Date(");
            AppendLong(sb, ms);
            sb.Append(")\\/\"");
        }

        private static void AppendLong(StringBuilder sb, long n)
        {
            if (n >= 0 && n < 10)
            {
                sb.Append((char)('0' + (int)n));
                return;
            }
            if (n == long.MinValue)
            {
                sb.Append("-9223372036854775808");
                return;
            }
            char[] buf = _numBuf;
            if (buf == null) { buf = new char[24]; _numBuf = buf; }
            bool neg = n < 0;
            ulong u = neg ? (ulong)(-n) : (ulong)n;
            int pos = buf.Length;
            do
            {
                buf[--pos] = (char)('0' + (int)(u % 10));
                u /= 10;
            } while (u != 0);
            if (neg) buf[--pos] = '-';
            sb.Append(buf, pos, buf.Length - pos);
        }

        private static void WriteValue(StringBuilder sb, object value)
        {
            if (value == null) { sb.Append("null"); return; }
            Type t = value.GetType();
            if (t == typeof(string)) { WriteString(sb, (string)value); return; }
            if (t == typeof(bool)) { sb.Append((bool)value ? "true" : "false"); return; }
            if (t == typeof(int)) { AppendLong(sb, (int)value); return; }
            if (t == typeof(long)) { AppendLong(sb, (long)value); return; }
            if (t == typeof(short) || t == typeof(byte))
            {
                AppendLong(sb, ((IConvertible)value).ToInt64(CultureInfo.InvariantCulture));
                return;
            }
            if (t == typeof(double) || t == typeof(float) || t == typeof(decimal))
            {
                double d = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append('0'); return; }
                sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            if (t == typeof(DateTime))
            {
                WriteDate(sb, (DateTime)value);
                return;
            }
            if (value is IDictionary) { WriteDict(sb, (IDictionary)value); return; }
            if (value is IEnumerable) { WriteList(sb, (IEnumerable)value); return; }
            WriteObject(sb, value);
        }

        private static void WriteObject(StringBuilder sb, object value)
        {
            TypeInfo ti = Info(value.GetType());
            MemberWriter[] members = ti.Members;
            sb.Append('{');
            for (int i = 0; i < members.Length; i++)
            {
                sb.Append(members[i].Prefix);
                members[i].Write(sb, value);
            }
            sb.Append('}');
        }

        private static void WriteList(StringBuilder sb, IEnumerable list)
        {
            sb.Append('[');
            IList il = list as IList;
            if (il != null)
            {
                int count = il.Count;
                for (int i = 0; i < count; i++)
                {
                    if (i > 0) sb.Append(',');
                    WriteValue(sb, il[i]);
                }
            }
            else
            {
                bool first = true;
                foreach (object o in list)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    WriteValue(sb, o);
                }
            }
            sb.Append(']');
        }

        private static void WriteDict(StringBuilder sb, IDictionary dict)
        {
            sb.Append('{');
            bool first = true;
            foreach (DictionaryEntry e in dict)
            {
                if (!first) sb.Append(',');
                first = false;
                WriteString(sb, Convert.ToString(e.Key, CultureInfo.InvariantCulture));
                sb.Append(':');
                WriteValue(sb, e.Value);
            }
            sb.Append('}');
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                sb.Append("\"\"");
                return;
            }
            int len = s.Length;
            int runStart = 0;
            for (int i = 0; i < len; i++)
            {
                char c = s[i];
                if (c == '"' || c == '\\' || c < ' ')
                {
                    if (runStart == 0) sb.Append('"');
                    if (i > runStart) sb.Append(s, runStart, i - runStart);
                    if (c == '"') sb.Append("\\\"");
                    else if (c == '\\') sb.Append("\\\\");
                    else if (c == '\n') sb.Append("\\n");
                    else if (c == '\r') sb.Append("\\r");
                    else if (c == '\t') sb.Append("\\t");
                    else if (c == '\b') sb.Append("\\b");
                    else if (c == '\f') sb.Append("\\f");
                    else sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    runStart = i + 1;
                }
            }
            if (runStart == 0)
            {
                sb.Append('"').Append(s).Append('"');
            }
            else
            {
                if (len > runStart) sb.Append(s, runStart, len - runStart);
                sb.Append('"');
            }
        }
    }
}
