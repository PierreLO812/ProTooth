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
        private sealed class TypeInfo
        {
            public List<string> Names = new List<string>();
            public List<Func<object, object>> Getters = new List<Func<object, object>>();
        }

        // Application mono-thread (interface Windows Forms) : pas de verrou.
        private static readonly Dictionary<Type, TypeInfo> _types =
            new Dictionary<Type, TypeInfo>();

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
            ti = new TypeInfo();
            foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.IsInitOnly) continue;
                ti.Names.Add(f.Name);
                ti.Getters.Add(CompileField(t, f));
            }
            foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!p.CanRead || !p.CanWrite) continue;
                if (p.GetIndexParameters().Length > 0) continue;
                ti.Names.Add(p.Name);
                ti.Getters.Add(CompileProperty(t, p));
            }
            _types[t] = ti;
            return ti;
        }

        private static Func<object, object> CompileProperty(Type t, PropertyInfo p)
        {
            ParameterExpression o = Expression.Parameter(typeof(object), "o");
            Expression body = Expression.Property(Expression.Convert(o, t), p);
            Expression<Func<object, object>> lambda =
                Expression.Lambda<Func<object, object>>(Expression.Convert(body, typeof(object)), o);
            return lambda.Compile();
        }

        private static Func<object, object> CompileField(Type t, FieldInfo f)
        {
            ParameterExpression o = Expression.Parameter(typeof(object), "o");
            Expression body = Expression.Field(Expression.Convert(o, t), f);
            Expression<Func<object, object>> lambda =
                Expression.Lambda<Func<object, object>>(Expression.Convert(body, typeof(object)), o);
            return lambda.Compile();
        }

        private static void WriteValue(StringBuilder sb, object value)
        {
            if (value == null) { sb.Append("null"); return; }
            Type t = value.GetType();
            if (t == typeof(string)) { WriteString(sb, (string)value); return; }
            if (t == typeof(bool)) { sb.Append((bool)value ? "true" : "false"); return; }
            if (t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte))
            {
                sb.Append(((IConvertible)value).ToString(CultureInfo.InvariantCulture));
                return;
            }
            if (t == typeof(double) || t == typeof(float) || t == typeof(decimal))
            {
                double d = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append("0"); return; }
                sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            if (t == typeof(DateTime))
            {
                DateTime dt = (DateTime)value;
                long ms = (long)(dt.ToUniversalTime() - new DateTime(1970, 1, 1)).TotalMilliseconds;
                sb.Append("\"\\/Date(").Append(ms).Append(")\\/\"");
                return;
            }
            if (value is IDictionary) { WriteDict(sb, (IDictionary)value); return; }
            if (value is IEnumerable) { WriteList(sb, (IEnumerable)value); return; }
            WriteObject(sb, value);
        }

        private static void WriteObject(StringBuilder sb, object value)
        {
            TypeInfo ti = Info(value.GetType());
            sb.Append('{');
            for (int i = 0; i < ti.Names.Count; i++)
            {
                if (i > 0) sb.Append(',');
                WriteString(sb, ti.Names[i]);
                sb.Append(':');
                object v;
                try { v = ti.Getters[i](value); }
                catch { v = null; }   // accesseur qui lève : membre omis, jamais un crash de sauvegarde
                WriteValue(sb, v);
            }
            sb.Append('}');
        }

        private static void WriteList(StringBuilder sb, IEnumerable list)
        {
            sb.Append('[');
            bool first = true;
            foreach (object o in list)
            {
                if (!first) sb.Append(',');
                first = false;
                WriteValue(sb, o);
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
            sb.Append('"');
            if (!string.IsNullOrEmpty(s))
            {
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    if (c == '"') sb.Append("\\\"");
                    else if (c == '\\') sb.Append("\\\\");
                    else if (c == '\n') sb.Append("\\n");
                    else if (c == '\r') sb.Append("\\r");
                    else if (c == '\t') sb.Append("\\t");
                    else if (c == '\b') sb.Append("\\b");
                    else if (c == '\f') sb.Append("\\f");
                    else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else sb.Append(c);
                }
            }
            sb.Append('"');
        }
    }
}
