// Établi — AGPL-3.0
// Code 128 (spec §8.3) : jeux B et C avec basculement optimale, caractere
// de controle mod 103, zone de silence 10 modules, rendu rectangles
// (GDI+ ou PDF). Decode(bool[]) permet le test aller-retour.
// Table verifiee contre ISO/IEC 15417:2007 (valeurs 0-105 + stop 13 modules).
using System;
using System.Collections.Generic;
using System.Text;

namespace Etabli
{
    public static class Barcode128
    {
        // Largeurs bar/espace (6 nombres, total 11 modules) pour les valeurs
        // 0 a 105 ; 106 (stop) fait 13 modules (7 nombres).
        private static readonly string[] Patterns = new string[]
        {
            "212222", "222122", "222221", "121223", "121322", "131222",
            "122213", "122312", "132212", "221213", "221312", "231212",
            "112232", "122132", "122231", "113222", "123122", "123221",
            "223211", "221132", "221231", "213212", "223112", "312131",
            "311222", "321122", "321221", "312212", "322112", "322211",
            "212123", "212321", "232121", "111323", "131123", "131321",
            "112313", "132113", "132311", "211313", "231113", "231311",
            "112133", "112331", "132131", "113123", "113321", "133121",
            "313121", "211331", "231131", "213113", "213311", "213131",
            "311123", "311321", "331121", "312113", "312311", "332111",
            "314111", "221411", "431111", "111224", "111422", "121124",
            "121421", "141122", "141221", "112214", "112412", "122114",
            "122411", "142112", "142211", "241211", "221114", "413111",
            "241112", "134111", "111242", "121142", "121241", "114212",
            "124112", "124211", "411212", "421112", "421211", "212141",
            "214121", "412121", "111143", "111341", "131141", "114113",
            "114311", "411113", "411311", "113141", "114131", "311141",
            "411131", "211412", "211214", "211232"
        };
        private const string StopPattern = "2331112";
        public const int QuietModules = 10;

        public const int StartB = 104;
        public const int StartC = 105;
        public const int LatchB = 100;
        public const int LatchC = 101;
        public const int Stop = 106;

        // Encode : renvoie la suite des valeurs du symbole (start inclus,
        // controle inclus, stop exclu) puis le motif de modules.
        public static List<int> EncodeValues(string text)
        {
            if (text == null) throw new ArgumentException("Texte vide.");
            foreach (char c in text)
            {
                if (c < 32 || c > 126)
                    throw new ArgumentException("Caractère hors Code 128 jeu B : '" + c + "'.");
            }
            List<int> vals = new List<int>();
            bool inC = false;
            int i = 0;
            // depart : C si 4 chiffres consecutifs au debut
            int digits = CountDigits(text, 0);
            if (digits >= 4)
            {
                vals.Add(StartC);
                inC = true;
            }
            else
            {
                vals.Add(StartB);
            }
            while (i < text.Length)
            {
                int k = CountDigits(text, i);
                if (!inC && k >= 4)
                {
                    vals.Add(LatchC);
                    inC = true;
                }
                else if (inC && k < 2)
                {
                    vals.Add(LatchB);
                    inC = false;
                }
                else if (inC && k >= 2 && k < 4 && i + k < text.Length)
                {
                    // 2-3 chiffres au milieu d'autre chose : retour en B
                    vals.Add(LatchB);
                    inC = false;
                }
                if (inC)
                {
                    vals.Add(int.Parse(text.Substring(i, 2), System.Globalization.CultureInfo.InvariantCulture));
                    i += 2;
                }
                else
                {
                    vals.Add(text[i] - 32);
                    i++;
                }
            }
            // caractere de controle mod 103
            int sum = vals[0];
            for (int p = 1; p < vals.Count; p++) sum += vals[p] * p;
            vals.Add(sum % 103);
            return vals;
        }

        private static int CountDigits(string s, int from)
        {
            int n = 0;
            for (int i = from; i < s.Length && s[i] >= '0' && s[i] <= '9'; i++) n++;
            return n;
        }

        // Modules complets : silence + start + donnees + controle + stop +
        // silence. true = barre, false = espace.
        public static bool[] ToModules(string text)
        {
            List<int> vals = EncodeValues(text);
            List<bool> mods = new List<bool>();
            for (int q = 0; q < QuietModules; q++) mods.Add(false);
            foreach (int v in vals) AppendPattern(mods, Patterns[v]);
            AppendPattern(mods, StopPattern);
            for (int q = 0; q < QuietModules; q++) mods.Add(false);
            return mods.ToArray();
        }

        private static void AppendPattern(List<bool> mods, string pattern)
        {
            bool bar = true;
            foreach (char c in pattern)
            {
                int w = c - '0';
                for (int i = 0; i < w; i++) mods.Add(bar);
                bar = !bar;
            }
        }

        // Decodage (pour les tests) : retrouve le texte depuis les modules
        // (silences compris). Verifie le caractere de controle mod 103.
        public static string Decode(bool[] modules)
        {
            if (modules == null || modules.Length < QuietModules * 2 + 11)
                throw new ArgumentException("Symbole trop court.");
            int pos = 0;
            while (pos < modules.Length && !modules[pos]) pos++;   // silence de tete
            int start = MatchAt(modules, pos);
            if (start != StartB && start != StartC)
                throw new Exception("Motif de départ inconnu.");
            bool inC = start == StartC;
            pos += 11;
            List<int> vals = new List<int>();
            while (pos + 11 <= modules.Length)
            {
                if (pos + 13 <= modules.Length && MatchStop(modules, pos) >= 0) break;
                int v = MatchAt(modules, pos);
                if (v < 0 || v > 105) throw new Exception("Motif illisible à la position " + pos + ".");
                vals.Add(v);
                pos += 11;
                if (vals.Count > 5000) throw new Exception("Symbole anormalement long.");
            }
            if (vals.Count < 1) throw new Exception("Symbole sans caractère de contrôle.");
            int check = vals[vals.Count - 1];
            vals.RemoveAt(vals.Count - 1);
            int sum = start;
            for (int p = 0; p < vals.Count; p++) sum += vals[p] * (p + 1);
            if (sum % 103 != check) throw new Exception("Caractère de contrôle invalide.");
            StringBuilder sb = new StringBuilder();
            foreach (int v in vals)
            {
                if (v == LatchC) inC = true;
                else if (v == LatchB) inC = false;
                else if (inC) sb.Append(v.ToString("00", System.Globalization.CultureInfo.InvariantCulture));
                else if (v <= 94) sb.Append((char)(v + 32));
                else throw new Exception("Valeur inattendue dans le symbole : " + v + ".");
            }
            return sb.ToString();
        }

        // Mesure le motif de 6 largeurs demarrant a pos et retourne sa
        // valeur (-1 si inconnue).
        private static int MatchAt(bool[] modules, int pos)
        {
            StringBuilder sb = new StringBuilder();
            int i = pos;
            bool bar = true;
            int total = 0;
            while (sb.Length < 6 && i < modules.Length)
            {
                int w = 0;
                while (i < modules.Length && modules[i] == bar) { w++; i++; }
                if (w == 0) return -1;
                sb.Append(w.ToString());
                total += w;
                bar = !bar;
                if (total > 11) return -1;
            }
            if (total != 11) return -1;
            return Array.IndexOf(Patterns, sb.ToString());
        }

        private static int MatchStop(bool[] modules, int pos)
        {
            StringBuilder sb = new StringBuilder();
            int i = pos;
            bool bar = true;
            while (sb.Length < 7 && i < modules.Length)
            {
                int w = 0;
                while (i < modules.Length && modules[i] == bar) { w++; i++; }
                if (w == 0) return -1;
                sb.Append(w.ToString());
                bar = !bar;
            }
            return sb.ToString() == StopPattern ? 0 : -1;
        }

        // Largeur totale en modules du symbole (avec silences).
        public static int ModuleCount(string text)
        {
            return ToModules(text).Length;
        }
    }
}
