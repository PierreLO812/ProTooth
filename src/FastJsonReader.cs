// Établi — AGPL-3.0
// FastJsonReader : lecteur JSON rapide pour le chargement du conteneur.
// JavaScriptSerializer (reflexion pure) demande plusieurs secondes sur un
// conteneur de 20 000 travaux, ce qui depasse le budget de Load() (< 3 s,
// seuil teste). Ici les accesseurs publics (champs + proprietes) sont
// compiles une fois par type (arbres d'expressions) puis reutilises.
// Le format lu est celui de FastJsonWriter (et JavaScriptSerializer) :
// memes noms de membres, booleens/nombres en invariant, dates en
// \/Date(ms)\/. Les membres inconnus du JSON sont ignores ; les membres
// absents gardent la valeur par defaut de l'objet cree.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;

namespace Etabli
{
    public static class FastJsonReader
    {
        private sealed class TypeInfo
        {
            public sealed class Slot
            {
                public Type MemberType;
                public Action<object, object> Set;
            }
            public Dictionary<string, Slot> Slots =
                new Dictionary<string, Slot>(StringComparer.Ordinal);
            public Func<object> Create = null;
        }

        // Application mono-thread (interface Windows Forms) : pas de verrou.
        private static readonly Dictionary<Type, TypeInfo> _types =
            new Dictionary<Type, TypeInfo>();

        public static T Deserialize<T>(string json) where T : class
        {
            Parser p = new Parser(json);
            object o = p.ReadValue(typeof(T), 0);
            return o as T;
        }

        private static TypeInfo Info(Type t)
        {
            TypeInfo ti;
            if (_types.TryGetValue(t, out ti)) return ti;
            ti = new TypeInfo();
            foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.IsInitOnly) continue;
                TypeInfo.Slot slot = new TypeInfo.Slot();
                slot.MemberType = f.FieldType;
                slot.Set = CompileField(t, f);
                ti.Slots[f.Name] = slot;
            }
            foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!p.CanRead || !p.CanWrite) continue;
                if (p.GetIndexParameters().Length > 0) continue;
                TypeInfo.Slot slot = new TypeInfo.Slot();
                slot.MemberType = p.PropertyType;
                slot.Set = CompileProperty(t, p);
                ti.Slots[p.Name] = slot;
            }
            ConstructorInfo ctor = t.GetConstructor(Type.EmptyTypes);
            if (ctor != null)
            {
                Expression<Func<object>> lambda = Expression.Lambda<Func<object>>(
                    Expression.Convert(Expression.New(ctor), typeof(object)));
                ti.Create = lambda.Compile();
            }
            _types[t] = ti;
            return ti;
        }

        private static Action<object, object> CompileField(Type t, FieldInfo f)
        {
            ParameterExpression o = Expression.Parameter(typeof(object), "o");
            ParameterExpression v = Expression.Parameter(typeof(object), "v");
            Expression body = Expression.Assign(Expression.Field(Expression.Convert(o, t), f),
                Expression.Convert(v, f.FieldType));
            Expression<Action<object, object>> lambda =
                Expression.Lambda<Action<object, object>>(body, o, v);
            return lambda.Compile();
        }

        private static Action<object, object> CompileProperty(Type t, PropertyInfo p)
        {
            ParameterExpression o = Expression.Parameter(typeof(object), "o");
            ParameterExpression v = Expression.Parameter(typeof(object), "v");
            Expression body = Expression.Assign(Expression.Property(Expression.Convert(o, t), p),
                Expression.Convert(v, p.PropertyType));
            Expression<Action<object, object>> lambda =
                Expression.Lambda<Action<object, object>>(body, o, v);
            return lambda.Compile();
        }

        private sealed class Parser
        {
            private string _s;
            private int _i;
            private const int MaxDepth = 64;

            public Parser(string s)
            {
                _s = s;
                _i = 0;
            }

            public object ReadValue(Type target, int depth)
            {
                if (depth > MaxDepth) throw new Exception("JSON trop imbriqué.");
                SkipSpace();
                if (_i >= _s.Length) return null;
                char c = _s[_i];
                if (c == '{')
                {
                    if (typeof(IDictionary).IsAssignableFrom(target) && IsGenericDict(target))
                        return ReadDict(target, depth);
                    return ReadObject(target, depth);
                }
                if (c == '[') return ReadList(target, depth);
                if (c == '"')
                {
                    string str = ReadString();
                    return ConvertString(str, target);
                }
                if (c == 't' || c == 'f')
                {
                    bool b = c == 't';
                    ExpectWord(c == 't' ? "true" : "false");
                    return b;
                }
                if (c == 'n')
                {
                    ExpectWord("null");
                    return null;
                }
                return ReadNumber(target);
            }

            private static bool IsGenericDict(Type t)
            {
                return t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Dictionary<,>);
            }

            private object ReadObject(Type target, int depth)
            {
                _i++;   // '{'
                TypeInfo ti = Info(target);
                object instance = ti.Create != null ? ti.Create() : Activator.CreateInstance(target);
                SkipSpace();
                if (_i < _s.Length && _s[_i] == '}')
                {
                    _i++;
                    return instance;
                }
                while (true)
                {
                    SkipSpace();
                    if (_i >= _s.Length || _s[_i] != '"') throw new Exception("JSON invalide (membre attendu).");
                    string name = ReadString();
                    SkipSpace();
                    if (_i >= _s.Length || _s[_i] != ':') throw new Exception("JSON invalide (':' attendu).");
                    _i++;
                    TypeInfo.Slot slot;
                    if (ti.Slots.TryGetValue(name, out slot))
                    {
                        object value = ReadValue(slot.MemberType, depth + 1);
                        if (value != null) slot.Set(instance, value);
                    }
                    else
                    {
                        SkipValue(depth + 1);
                    }
                    SkipSpace();
                    if (_i >= _s.Length) throw new Exception("JSON invalide (fin prématurée).");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == '}') { _i++; return instance; }
                    throw new Exception("JSON invalide ('}' ou ',' attendu).");
                }
            }

            private object ReadList(Type target, int depth)
            {
                _i++;   // '['
                if (target.IsArray) throw new Exception("Tableaux non lus par cet outil.");
                IList list = (IList)Activator.CreateInstance(target);
                Type itemType = typeof(object);
                if (target.IsGenericType)
                {
                    Type[] args = target.GetGenericArguments();
                    if (args.Length == 1) itemType = args[0];
                }
                SkipSpace();
                if (_i < _s.Length && _s[_i] == ']')
                {
                    _i++;
                    return list;
                }
                while (true)
                {
                    object value = ReadValue(itemType, depth + 1);
                    if (value != null || !itemType.IsValueType) list.Add(value);
                    SkipSpace();
                    if (_i >= _s.Length) throw new Exception("JSON invalide (fin prématurée).");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == ']') { _i++; return list; }
                    throw new Exception("JSON invalide (']' ou ',' attendu).");
                }
            }

            private object ReadDict(Type target, int depth)
            {
                _i++;   // '{'
                IDictionary dict = (IDictionary)Activator.CreateInstance(target);
                Type[] args = target.GetGenericArguments();
                Type valueType = args.Length > 1 ? args[1] : typeof(object);
                SkipSpace();
                if (_i < _s.Length && _s[_i] == '}')
                {
                    _i++;
                    return dict;
                }
                while (true)
                {
                    SkipSpace();
                    if (_i >= _s.Length || _s[_i] != '"') throw new Exception("JSON invalide (cle attendue).");
                    string key = ReadString();
                    SkipSpace();
                    if (_i >= _s.Length || _s[_i] != ':') throw new Exception("JSON invalide (':' attendu).");
                    _i++;
                    object value = ReadValue(valueType, depth + 1);
                    dict[key] = value;
                    SkipSpace();
                    if (_i >= _s.Length) throw new Exception("JSON invalide (fin prématurée).");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == '}') { _i++; return dict; }
                    throw new Exception("JSON invalide ('}' ou ',' attendu).");
                }
            }

            private static object ConvertString(string s, Type target)
            {
                if (target == typeof(string)) return s;
                if (target == typeof(DateTime)) return DateFromMs(s);
                if (target == typeof(char)) return s.Length > 0 ? s[0] : '\0';
                return s;
            }

            private static DateTime DateFromMs(string s)
            {
                // format \/Date(ms)\/ (compatible JavaScriptSerializer)
                if (s != null && s.Length > 7 && s.StartsWith("/Date(", StringComparison.Ordinal))
                {
                    int close = s.IndexOf(')');
                    if (close > 6)
                    {
                        long ms;
                        if (long.TryParse(s.Substring(6, close - 6), NumberStyles.Integer,
                            CultureInfo.InvariantCulture, out ms))
                        {
                            DateTime dt = new DateTime(1970, 1, 1).AddMilliseconds(ms);
                            return DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToLocalTime();
                        }
                    }
                }
                DateTime parsed;
                if (DateTime.TryParse(s, CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out parsed)) return parsed;
                return new DateTime();
            }

            private object ReadNumber(Type target)
            {
                int start = _i;
                if (_i < _s.Length && _s[_i] == '-') _i++;
                bool hasDot = false;
                while (_i < _s.Length)
                {
                    char c = _s[_i];
                    if (c >= '0' && c <= '9') _i++;
                    else if (c == '.' || c == 'e' || c == 'E' || c == '+' || c == '-') { hasDot = true; _i++; }
                    else break;
                }
                string num = _s.Substring(start, _i - start);
                if (num.Length == 0) throw new Exception("JSON invalide (nombre attendu).");
                if (!hasDot)
                {
                    long l;
                    if (long.TryParse(num, NumberStyles.Integer, CultureInfo.InvariantCulture, out l))
                    {
                        if (target == typeof(int)) return (int)l;
                        if (target == typeof(long)) return l;
                        if (target == typeof(short)) return (short)l;
                        if (target == typeof(byte)) return (byte)l;
                        if (target == typeof(double)) return (double)l;
                        if (target == typeof(float)) return (float)l;
                        if (target == typeof(decimal)) return (decimal)l;
                        return l;
                    }
                }
                double d = double.Parse(num, CultureInfo.InvariantCulture);
                if (target == typeof(float)) return (float)d;
                if (target == typeof(decimal)) return (decimal)d;
                return d;
            }

            private string ReadString()
            {
                int start = _i + 1;
                // chemin rapide : chaine sans echappement (Index des chars
                // natif, beaucoup plus rapide qu'une boucle char par char)
                int close = _s.IndexOf('"', start);
                if (close < 0) throw new Exception("JSON invalide (chaîne non fermée).");
                if (_s.IndexOf('\\', start, close - start) < 0)
                {
                    _i = close + 1;
                    return _s.Substring(start, close - start);
                }
                // chemin lent : des echappements existent avant la premiere
                // fermeture naive ; on cherche la VRAIE fermeture (quote non
                // precedee d'un antislash) puis on decode tout le segment
                int k = start;
                while (k < _s.Length)
                {
                    char c = _s[k];
                    if (c == '\\') { k += 2; continue; }
                    if (c == '"') break;
                    k++;
                }
                if (k >= _s.Length) throw new Exception("JSON invalide (chaîne non fermée).");
                close = k;
                StringBuilder sb = new StringBuilder(close - start);
                int j = start;
                while (j < close)
                {
                    char c = _s[j];
                    if (c == '\\' && j + 1 < close)
                    {
                        char e = _s[j + 1];
                        if (e == 'n') { sb.Append('\n'); j += 2; }
                        else if (e == 'r') { sb.Append('\r'); j += 2; }
                        else if (e == 't') { sb.Append('\t'); j += 2; }
                        else if (e == 'b') { sb.Append('\b'); j += 2; }
                        else if (e == 'f') { sb.Append('\f'); j += 2; }
                        else if (j + 5 < close && e == 'u')
                        {
                            int code = int.Parse(_s.Substring(j + 2, 4), NumberStyles.HexNumber,
                                CultureInfo.InvariantCulture);
                            sb.Append((char)code);
                            j += 6;
                        }
                        else { sb.Append(e); j += 2; }
                    }
                    else { sb.Append(c); j++; }
                }
                _i = close + 1;
                return sb.ToString();
            }

            private void SkipValue(int depth)
            {
                if (depth > MaxDepth) throw new Exception("JSON trop imbriqué.");
                SkipSpace();
                if (_i >= _s.Length) return;
                char c = _s[_i];
                if (c == '"') { ReadString(); return; }
                if (c == '{' || c == '[')
                {
                    int nest = 0;
                    while (_i < _s.Length)
                    {
                        char d = _s[_i];
                        if (d == '"') { ReadString(); continue; }
                        if (d == '{' || d == '[') nest++;
                        else if (d == '}' || d == ']') nest--;
                        _i++;
                        if (nest == 0) return;
                    }
                    return;
                }
                while (_i < _s.Length)
                {
                    char d = _s[_i];
                    if (d == ',' || d == '}' || d == ']') return;
                    _i++;
                }
            }

            private void SkipSpace()
            {
                while (_i < _s.Length)
                {
                    char c = _s[_i];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n') _i++;
                    else break;
                }
            }

            private void ExpectWord(string word)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0)
                    throw new Exception("JSON invalide (" + word + " attendu).");
                _i += word.Length;
            }
        }
    }
}
