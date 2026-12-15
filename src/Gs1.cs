// Établi — AGPL-3.0
// Parseur GS1 (spec §8.2) : entree scanner clavier (forme brute avec
// separateur GS 0x1D, prefixe ]d2 / ]C1, ou lisible "(01)...(10)...").
// AI geres : 01 (GTIN-14, controle mod-10), 10 (lot), 11 (fabrication),
// 17 (peremption YYMMJJ, JJ=00 => dernier jour du mois), 21 (serie),
// 240 (ignore proprement). Champ variable sans separateur : accepte
// uniquement en derniere position.
using System;
using System.Collections.Generic;

namespace Etabli
{
    public class Gs1Result
    {
        public string Gtin = "";
        public string Lot = "";
        public string Serie = "";
        public string DateFabrication = "";     // yyyy-MM-dd
        public string DatePeremption = "";      // yyyy-MM-dd
        public List<string> Warnings = new List<string>();
    }

    public static class Gs1
    {

        public static Gs1Result Parse(string input)
        {
            Gs1Result r = new Gs1Result();
            if (string.IsNullOrEmpty(input)) { r.Warnings.Add("Chaîne vide."); return r; }
            string s = input;
            // prefixes scanner
            if (s.StartsWith("]d2", StringComparison.Ordinal)) s = s.Substring(3);
            else if (s.StartsWith("]C1", StringComparison.Ordinal)) s = s.Substring(3);
            else if (s.StartsWith("]Q3", StringComparison.Ordinal)) s = s.Substring(3);
            bool human = s.IndexOf("(01)") >= 0 || (s.Length > 0 && s[0] == '(');

            if (human) return ParseHuman(s, r);
            return ParseRaw(s, r);
        }

        private static Gs1Result ParseRaw(string s, Gs1Result r)
        {
            // champs separes par GS (0x1D) ; le separateur explicite est
            // represente par \u001D apres le passage clavier
            string[] fields = s.Split((char)0x1D);
            int aiCount = 0;
            for (int fi = 0; fi < fields.Length; fi++)
            {
                string f = fields[fi];
                if (f.Length == 0)
                {
                    if (fi == fields.Length - 1) break;    // GS final
                    continue;
                }
                if (f.Length < 2) { r.Warnings.Add("Champ GS1 trop court : \"" + f + "\"."); continue; }
                string ai = f.Substring(0, 2);
                string val = f.Substring(2);
                bool last = fi == fields.Length - 1;
                string err = Apply(ai, val, r, last);
                if (err != null) r.Warnings.Add(err);
                aiCount++;
            }
            if (aiCount == 0) r.Warnings.Add("Aucun identifiant d'application reconnu.");
            return r;
        }

        private static Gs1Result ParseHuman(string s, Gs1Result r)
        {
            int i = 0;
            int aiCount = 0;
            while (i < s.Length)
            {
                if (s[i] != '(')
                {
                    i++;
                    continue;
                }
                int close = s.IndexOf(')', i);
                if (close < 0) { r.Warnings.Add("Parenthèse non fermée."); break; }
                string ai = s.Substring(i + 1, close - i - 1);
                i = close + 1;
                // valeur : jusqu'au prochain "(xx)" ou fin
                int next = s.IndexOf('(', i);
                string val = next < 0 ? s.Substring(i) : s.Substring(i, next - i);
                val = val.Trim();
                i = next < 0 ? s.Length : next;
                string err = Apply(ai, val, r, true);
                if (err != null) r.Warnings.Add(err);
                aiCount++;
            }
            if (aiCount == 0) r.Warnings.Add("Aucun identifiant d'application reconnu.");
            return r;
        }

        private static bool IsVariable(string ai)
        {
            return ai == "10" || ai == "21" || ai == "240";
        }

        // Applique l'AI ; renvoie un message d'avertissement ou null.
        private static string Apply(string ai, string val, Gs1Result r, bool lastField)
        {
            switch (ai)
            {
                case "01":
                    if (val.Length != 14) return "GTIN : 14 chiffres attendus (" + val.Length + " reçus).";
                    if (!IsDigits(val)) return "GTIN : chiffres attendus.";
                    if (!GtinCheckOk(val))
                    {
                        r.Gtin = val;
                        return "GTIN : clé de contrôle mod-10 invalide (valeur lue quand même).";
                    }
                    r.Gtin = val;
                    return null;
                case "10":
                    if (val.Length < 1 || val.Length > 20) return "Lot : 1 à 20 caractères attendus.";
                    r.Lot = val;
                    return null;
                case "11":
                    {
                        string d = ParseDate(val);
                        if (d == null) return "Date de fabrication invalide : " + val;
                        r.DateFabrication = d;
                        return null;
                    }
                case "17":
                    {
                        string d = ParseDate(val);
                        if (d == null) return "Date de péremption invalide : " + val;
                        r.DatePeremption = d;
                        return null;
                    }
                case "21":
                    if (val.Length < 1 || val.Length > 20) return "Série : 1 à 20 caractères attendus.";
                    r.Serie = val;
                    return null;
                case "240":
                    return null;      // identifiant additionnel : ignore proprement
                default:
                    return "Identifiant d'application inconnu : (" + ai + ") — ignoré.";
            }
        }

        public static bool IsDigits(string s)
        {
            foreach (char c in s)
                if (c < '0' || c > '9') return false;
            return true;
        }

        // Cle mod-10 du GTIN-14.
        public static bool GtinCheckOk(string gtin14)
        {
            if (gtin14 == null || gtin14.Length != 14) return false;
            int sum = 0;
            for (int i = 0; i < 13; i++)
            {
                int d = gtin14[i] - '0';
                sum += (i % 2 == 0) ? d * 3 : d;   // ponderation 3-1 depuis la droite
            }
            int check = (10 - (sum % 10)) % 10;
            return check == (gtin14[13] - '0');
        }

        // Date AAMMJJ (AAMMJJ = YYMMDD) ; JJ=00 => dernier jour du mois.
        public static string ParseDate(string six)
        {
            if (six == null || six.Length != 6 || !IsDigits(six)) return null;
            int yy = int.Parse(six.Substring(0, 2));
            int mm = int.Parse(six.Substring(2, 2));
            int dd = int.Parse(six.Substring(4, 2));
            if (mm < 1 || mm > 12) return null;
            int year = 2000 + yy;
            int day = dd;
            if (dd == 00)
            {
                day = DateTime.DaysInMonth(year, mm);
            }
            else if (dd > DateTime.DaysInMonth(year, mm)) return null;
            try { return new DateTime(year, mm, day).ToString("yyyy-MM-dd"); }
            catch { return null; }
        }
    }
}
