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
                public string Name;
                public Type MemberType;
                public int Kind; // 0=Other, 1=String, 2=Int, 3=Long, 4=Bool
                public Action<object, object> Set;
                public Action<object, string> SetString;
                public Action<object, int> SetInt;
                public Action<object, long> SetLong;
                public Action<object, bool> SetBool;
            }
            public Dictionary<string, Slot> Slots =
                new Dictionary<string, Slot>(StringComparer.Ordinal);
            public Slot[][] ByLength;
            public Func<object> Create = null;
            public Type ListItemType = null;
            public bool IsDict = false;
            public Type DictValueType = null;

            public void BuildLengthTable()
            {
                int maxLen = 0;
                foreach (string k in Slots.Keys)
                    if (k.Length > maxLen) maxLen = k.Length;
                List<Slot>[] buckets = new List<Slot>[maxLen + 1];
                foreach (Slot s in Slots.Values)
                {
                    int len = s.Name.Length;
                    if (buckets[len] == null) buckets[len] = new List<Slot>();
                    buckets[len].Add(s);
                }
                ByLength = new Slot[maxLen + 1][];
                for (int i = 0; i <= maxLen; i++)
                    if (buckets[i] != null) ByLength[i] = buckets[i].ToArray();
            }

            public Slot FindSlot(string s, int start, int len)
            {
                if (len < ByLength.Length)
                {
                    Slot[] bucket = ByLength[len];
                    if (bucket != null)
                    {
                        for (int i = 0; i < bucket.Length; i++)
                        {
                            Slot sl = bucket[i];
                            if (len > 0 && s[start] != sl.Name[0]) continue;
                            if (string.CompareOrdinal(s, start, sl.Name, 0, len) == 0) return sl;
                        }
                    }
                    return null;
                }
                Slot res;
                Slots.TryGetValue(s.Substring(start, len), out res);
                return res;
            }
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
                ParameterExpression o = Expression.Parameter(typeof(object), "o");
                Expression member = Expression.Field(Expression.Convert(o, t), f);
                ti.Slots[f.Name] = BuildSlot(f.Name, f.FieldType, o, member);
            }
            foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!p.CanRead || !p.CanWrite) continue;
                if (p.GetIndexParameters().Length > 0) continue;
                ParameterExpression o = Expression.Parameter(typeof(object), "o");
                Expression member = Expression.Property(Expression.Convert(o, t), p);
                ti.Slots[p.Name] = BuildSlot(p.Name, p.PropertyType, o, member);
            }
            ti.BuildLengthTable();
            ConstructorInfo ctor = t.GetConstructor(Type.EmptyTypes);
            if (ctor != null)
            {
                Expression<Func<object>> lambda = Expression.Lambda<Func<object>>(
                    Expression.Convert(Expression.New(ctor), typeof(object)));
                ti.Create = lambda.Compile();
            }
            if (typeof(IDictionary).IsAssignableFrom(t) && t.IsGenericType &&
                t.GetGenericTypeDefinition() == typeof(Dictionary<,>))
            {
                ti.IsDict = true;
                Type[] args = t.GetGenericArguments();
                ti.DictValueType = args.Length > 1 ? args[1] : typeof(object);
            }
            else if (typeof(IList).IsAssignableFrom(t))
            {
                Type itemType = typeof(object);
                if (t.IsGenericType)
                {
                    Type[] args = t.GetGenericArguments();
                    if (args.Length == 1) itemType = args[0];
                }
                ti.ListItemType = itemType;
            }
            _types[t] = ti;
            return ti;
        }

        private static TypeInfo.Slot BuildSlot(string name, Type mType, ParameterExpression o, Expression member)
        {
            TypeInfo.Slot slot = new TypeInfo.Slot();
            slot.Name = name;
            slot.MemberType = mType;
            if (mType == typeof(string))
            {
                slot.Kind = 1;
                slot.SetString = CompileTyped<string>(o, member);
            }
            else if (mType == typeof(int))
            {
                slot.Kind = 2;
                slot.SetInt = CompileTyped<int>(o, member);
            }
            else if (mType == typeof(long))
            {
                slot.Kind = 3;
                slot.SetLong = CompileTyped<long>(o, member);
            }
            else if (mType == typeof(bool))
            {
                slot.Kind = 4;
                slot.SetBool = CompileTyped<bool>(o, member);
            }
            ParameterExpression v = Expression.Parameter(typeof(object), "v");
            Expression body = Expression.Assign(member, Expression.Convert(v, mType));
            slot.Set = Expression.Lambda<Action<object, object>>(body, o, v).Compile();
            return slot;
        }

        private static Action<object, TVal> CompileTyped<TVal>(ParameterExpression o, Expression member)
        {
            ParameterExpression v = Expression.Parameter(typeof(TVal), "v");
            Expression body = Expression.Assign(member, v);
            return Expression.Lambda<Action<object, TVal>>(body, o, v).Compile();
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
                    TypeInfo ti = Info(target);
                    if (ti.IsDict) return ReadDict(ti, target, depth);
                    return ReadObject(ti, target, depth);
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

            private object ReadObject(TypeInfo ti, Type target, int depth)
            {
                _i++;   // '{'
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
                    TypeInfo.Slot slot;
                    int start = _i + 1;
                    int close = _s.IndexOf('"', start);
                    if (close < 0) throw new Exception("JSON invalide (chaîne non fermée).");
                    if (_s.IndexOf('\\', start, close - start) < 0)
                    {
                        _i = close + 1;
                        slot = ti.FindSlot(_s, start, close - start);
                    }
                    else
                    {
                        string name = ReadString();
                        ti.Slots.TryGetValue(name, out slot);
                    }
                    SkipSpace();
                    if (_i >= _s.Length || _s[_i] != ':') throw new Exception("JSON invalide (':' attendu).");
                    _i++;
                    if (slot != null)
                    {
                        if (slot.Kind == 1)
                        {
                            SkipSpace();
                            if (_i < _s.Length && _s[_i] == '"')
                                slot.SetString(instance, ReadString());
                            else if (_i < _s.Length && _s[_i] == 'n')
                                ExpectWord("null");
                            else
                            {
                                object value = ReadValue(slot.MemberType, depth + 1);
                                if (value != null) slot.Set(instance, value);
                            }
                        }
                        else if (slot.Kind == 2)
                        {
                            SkipSpace();
                            if (_i < _s.Length && _s[_i] == 'n')
                                ExpectWord("null");
                            else
                                slot.SetInt(instance, (int)ReadLongFast());
                        }
                        else if (slot.Kind == 3)
                        {
                            SkipSpace();
                            if (_i < _s.Length && _s[_i] == 'n')
                                ExpectWord("null");
                            else
                                slot.SetLong(instance, ReadLongFast());
                        }
                        else if (slot.Kind == 4)
                        {
                            SkipSpace();
                            if (_i < _s.Length && _s[_i] == 't') { ExpectWord("true"); slot.SetBool(instance, true); }
                            else if (_i < _s.Length && _s[_i] == 'f') { ExpectWord("false"); slot.SetBool(instance, false); }
                            else if (_i < _s.Length && _s[_i] == 'n') ExpectWord("null");
                            else
                            {
                                object value = ReadValue(slot.MemberType, depth + 1);
                                if (value != null) slot.Set(instance, value);
                            }
                        }
                        else
                        {
                            object value = ReadValue(slot.MemberType, depth + 1);
                            if (value != null) slot.Set(instance, value);
                        }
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
                TypeInfo ti = Info(target);
                IList list = (IList)(ti.Create != null ? ti.Create() : Activator.CreateInstance(target));
                Type itemType = ti.ListItemType ?? typeof(object);
                SkipSpace();
                if (_i < _s.Length && _s[_i] == ']')
                {
                    _i++;
                    return list;
                }
                if (!itemType.IsValueType && itemType != typeof(string) && itemType != typeof(object))
                {
                    TypeInfo itemTi = Info(itemType);
                    if (!itemTi.IsDict && itemTi.ListItemType == null)
                    {
                        while (true)
                        {
                            SkipSpace();
                            object value;
                            if (_i < _s.Length && _s[_i] == '{') value = ReadObject(itemTi, itemType, depth + 1);
                            else value = ReadValue(itemType, depth + 1);
                            list.Add(value);
                            SkipSpace();
                            if (_i >= _s.Length) throw new Exception("JSON invalide (fin prématurée).");
                            if (_s[_i] == ',') { _i++; continue; }
                            if (_s[_i] == ']') { _i++; return list; }
                            throw new Exception("JSON invalide (']' ou ',' attendu).");
                        }
                    }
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

            private object ReadDict(TypeInfo ti, Type target, int depth)
            {
                _i++;   // '{'
                IDictionary dict = (IDictionary)(ti.Create != null ? ti.Create() : Activator.CreateInstance(target));
                Type valueType = ti.DictValueType ?? typeof(object);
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

            private long ReadLongFast()
            {
                int start = _i;
                bool neg = false;
                if (_i < _s.Length && _s[_i] == '-') { neg = true; _i++; }
                long val = 0;
                int digits = 0;
                while (_i < _s.Length)
                {
                    char c = _s[_i];
                    if (c >= '0' && c <= '9')
                    {
                        if (digits < 18) val = val * 10 + (c - '0');
                        digits++;
                        _i++;
                    }
                    else if (c == '.' || c == 'e' || c == 'E' || c == '+' || c == '-')
                    {
                        _i = start;
                        object d = ReadNumber(typeof(long));
                        return Convert.ToInt64(d, CultureInfo.InvariantCulture);
                    }
                    else break;
                }
                if (digits == 0) throw new Exception("JSON invalide (nombre attendu).");
                if (digits >= 19)
                {
                    long l;
                    string num = _s.Substring(start, _i - start);
                    if (long.TryParse(num, NumberStyles.Integer, CultureInfo.InvariantCulture, out l)) return l;
                    throw new Exception("JSON invalide (nombre hors limites).");
                }
                return neg ? -val : val;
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
                if (start < _s.Length && _s[start] == '"')
                {
                    _i = start + 1;
                    return "";
                }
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
