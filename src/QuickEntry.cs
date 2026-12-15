// Établi — AGPL-3.0
// Saisie rapide (spec §8.1) : UN analyseur pur, sans dependance UI,
// insensible a la casse et aux accents. Exemple :
//   dupont @martin 36 zir A2 +37 +38 pont zir B1 liv=+7j
// => 3 lignes unitaires (36,37,38 en zircone teinte A2) + 1 ligne pont.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Etabli
{
    public class QuickLine
    {
        public string ProduitId = "";
        public string Designation = "";
        public string Dents = "";
        public string Teinte = "";
        public string Materiau = "";
        public int Quantite = 1;
    }

    public class QuickResult
    {
        public string ClientTerm = "";           // texte de recherche cabinet
        public List<Client> ClientCandidates = new List<Client>();
        public string PatientTerm = "";          // nom libre ou code P-...
        public bool NewPatient;
        public List<QuickLine> Lines = new List<QuickLine>();
        public string DueDate = "";              // yyyy-MM-dd
        public string FitDate = "";
        public bool Urgent = false;
        public string Notes = "";
        public List<string> Warnings = new List<string>();
        public List<string> Ambiguities = new List<string>();
        public bool HasError { get { return Warnings.Count > 0 || Ambiguities.Count > 0; } }
    }

    public static class QuickEntry
    {
        // Groupe en cours : dernier produit nomme + dents accumulees.
        private class Group
        {
            public string ProduitId = "";
            public string Designation = "";
            public bool Ensemble = false;
            public string Teinte = "";
            public string Materiau = "";
            public int QtyOverride = 0;
            public List<int> Teeth = new List<int>();
            public bool Seen;
        }

        public static QuickResult Parse(string input)
        {
            QuickResult r = new QuickResult();
            if (string.IsNullOrEmpty(input)) { r.Warnings.Add("Saisie vide."); return r; }

            // notes : # reste de la ligne
            int hash = input.IndexOf('#');
            if (hash >= 0)
            {
                r.Notes = input.Substring(hash + 1).Trim();
                input = input.Substring(0, hash);
            }

            string[] tokens = input.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            Group g = new Group();
            bool toothSeen = false;
            List<int> leadTeeth = new List<int>();   // dents avant le premier produit

            for (int i = 0; i < tokens.Length; i++)
            {
                string tok = tokens[i];
                string low = Store.Normalize(tok);

                // cabinet : @texte ou cab=texte
                if (tok.StartsWith("@", StringComparison.Ordinal)) { ParseClient(tok.Substring(1), r); continue; }
                if (low.StartsWith("cab=")) { ParseClient(tok.Substring(4), r); continue; }

                // dates
                if (low.StartsWith("liv="))
                {
                    string d = ParseDateExpr(tok.Substring(4), false);
                    if (d == null) r.Warnings.Add("Date de livraison illisible : " + tok);
                    else r.DueDate = d;
                    continue;
                }
                if (low.StartsWith("ess="))
                {
                    string d = ParseDateExpr(tok.Substring(4), false);
                    if (d == null) r.Warnings.Add("Date d'essayage illisible : " + tok);
                    else r.FitDate = d;
                    continue;
                }

                if (tok == "!") { r.Urgent = true; continue; }

                // quantite x2 / *2 : s'applique au groupe courant
                if ((tok.Length > 1) && (tok[0] == 'x' || tok[0] == 'X' || tok[0] == '*') && IsInt(tok.Substring(1)))
                {
                    int q = int.Parse(tok.Substring(1), CultureInfo.InvariantCulture);
                    if (g.Seen) g.QtyOverride = q;
                    else if (leadTeeth.Count > 0 || g.ProduitId.Length == 0)
                        r.Warnings.Add("Quantité \"" + tok + "\" sans produit : refusé.");
                    continue;
                }

                // dent ajoutee au groupe courant : +37
                if (tok.Length > 1 && tok[0] == '+')
                {
                    int tooth;
                    if (!int.TryParse(tok.Substring(1), out tooth) || !IsValidToothNum(tooth))
                    {
                        r.Warnings.Add("Dent invalide : " + tok);
                        continue;
                    }
                    toothSeen = true;
                    if (g.Seen) AddTooth(g, tooth);
                    else leadTeeth.Add(tooth);
                    continue;
                }

                // dents : liste, plage, dent simple
                int[] teeth;
                if (TryParseTeeth(tok, out teeth))
                {
                    toothSeen = true;
                    if (g.Seen)
                    {
                        foreach (int th in teeth) AddTooth(g, th);
                    }
                    else leadTeeth.AddRange(teeth);
                    continue;
                }

                // teinte : s'applique a la ligne courante (ou aux suivantes)
                if (IsShade(tok))
                {
                    g.Teinte = tok.ToUpperInvariant();
                    continue;
                }

                // produit (code ou alias) : le dernier produit nomme
                // s'applique aux dents qui suivent
                Produit prod = Store.ResolveProduit(tok);
                if (prod != null)
                {
                    if (g.Seen) FlushGroup(g, r);
                    g = new Group();
                    g.ProduitId = prod.Id;
                    g.Designation = prod.Libelle;
                    g.Ensemble = prod.UnitePar == "ensemble";
                    g.Seen = true;
                    // le produit reclame les dents en attente
                    g.Teeth.AddRange(leadTeeth);
                    leadTeeth = new List<int>();
                    continue;
                }

                // materiau : alias resolu, sinon texte libre conserve
                Materiau mat = Store.ResolveMateriau(tok);
                if (mat != null)
                {
                    g.Materiau = mat.Libelle;
                    continue;
                }

                // mot libre
                if (!toothSeen)
                {
                    // avant la premiere dent : patient (nom ou code)
                    if (r.PatientTerm.Length == 0) r.PatientTerm = tok;
                    else r.PatientTerm += " " + tok;
                    continue;
                }
                // apres des dents, inconnu : materiau en texte libre
                g.Materiau = tok;
            }
            FlushGroup(g, r);
            if (leadTeeth.Count > 0)
                r.Warnings.Add("Dents sans produit : " + JoinTeeth(leadTeeth) + ".");

            // patient : code exact P-... sinon nom ; aucun trouve => nouveau
            if (r.PatientTerm.Length > 0)
            {
                if (r.PatientTerm.StartsWith("P-", StringComparison.OrdinalIgnoreCase))
                {
                    Patient byCode = Store.Data.Patients.FirstOrDefault(p => p.Code == r.PatientTerm);
                    if (byCode == null) r.NewPatient = true;
                }
                else
                {
                    string norm = Store.Normalize(r.PatientTerm);
                    Patient match = null;
                    if (r.ClientCandidates.Count == 1)
                    {
                        string cid = r.ClientCandidates[0].Id;
                        match = Store.Data.Patients.FirstOrDefault(p =>
                            p.ClientId == cid && Store.Normalize(p.Nom) == norm);
                    }
                    if (match == null)
                    {
                        match = Store.Data.Patients.FirstOrDefault(p =>
                            Store.Normalize(p.Nom).Contains(norm) ||
                            Store.Normalize(p.Nom + " " + p.Prenom).Contains(norm));
                    }
                    if (match == null) r.NewPatient = true;
                }
            }
            if (r.Lines.Count == 0 && leadTeeth.Count == 0)
                r.Warnings.Add("Aucune ligne de travail reconnue (produit et dents requis).");
            return r;
        }

        private static void ParseClient(string term, QuickResult r)
        {
            r.ClientTerm = term;
            r.ClientCandidates = Store.SearchClients(term);
            if (r.ClientCandidates.Count == 0)
                r.Warnings.Add("Aucun cabinet ne correspond à \"" + term + "\".");
            else if (r.ClientCandidates.Count > 1)
                r.Ambiguities.Add(r.ClientCandidates.Count + " cabinets correspondent à \"" +
                    term + "\" : " + JoinNames(r.ClientCandidates) + ".");
        }

        private static string JoinNames(List<Client> clients)
        {
            List<string> names = new List<string>();
            foreach (Client c in clients)
            {
                names.Add(c.Nom);
                if (names.Count >= 3) break;
            }
            return string.Join(", ", names.ToArray());
        }

        private static string JoinTeeth(List<int> teeth)
        {
            List<string> s = new List<string>();
            foreach (int t in teeth) s.Add(t.ToString(CultureInfo.InvariantCulture));
            return string.Join(",", s.ToArray());
        }

        // Ferme le groupe : une ligne par dent (UnitePar=dent) ou une ligne
        // unique de quantite = nombre d'elements (ensemble).
        private static void FlushGroup(Group g, QuickResult r)
        {
            if (!g.Seen || string.IsNullOrEmpty(g.ProduitId)) return;
            string teethStr = JoinTeeth(g.Teeth);
            if (g.Ensemble)
            {
                QuickLine l = new QuickLine();
                l.ProduitId = g.ProduitId;
                l.Designation = g.Designation;
                l.Dents = teethStr;
                l.Teinte = g.Teinte;
                l.Materiau = g.Materiau;
                l.Quantite = g.QtyOverride > 0 ? g.QtyOverride : Math.Max(1, g.Teeth.Count);
                r.Lines.Add(l);
            }
            else
            {
                if (g.Teeth.Count == 0)
                {
                    r.Warnings.Add("Produit \"" + g.Designation + "\" sans dent : ligne sans dent.");
                }
                foreach (int tooth in g.Teeth)
                {
                    QuickLine l = new QuickLine();
                    l.ProduitId = g.ProduitId;
                    l.Designation = g.Designation;
                    l.Dents = tooth.ToString(CultureInfo.InvariantCulture);
                    l.Teinte = g.Teinte;
                    l.Materiau = g.Materiau;
                    l.Quantite = g.QtyOverride > 0 ? g.QtyOverride : 1;
                    r.Lines.Add(l);
                }
            }
        }

        private static void AddTooth(Group g, int tooth)
        {
            if (!g.Teeth.Contains(tooth)) g.Teeth.Add(tooth);
            g.Teeth.Sort();
        }

        private static bool IsInt(string s)
        {
            if (s.Length == 0) return false;
            foreach (char c in s)
                if (c < '0' || c > '9') return false;
            return true;
        }

        // Dents valides : 11-18, 21-28, 31-38, 41-48 (adulte), 51-55, 61-65,
        // 71-75, 81-85 (temporaires).
        public static bool IsValidTooth(string s)
        {
            int t;
            if (!int.TryParse(s, out t)) return false;
            return IsValidToothNum(t);
        }

        public static bool IsValidToothNum(int t)
        {
            if (t >= 11 && t <= 18) return true;
            if (t >= 21 && t <= 28) return true;
            if (t >= 31 && t <= 38) return true;
            if (t >= 41 && t <= 48) return true;
            if (t >= 51 && t <= 55) return true;
            if (t >= 61 && t <= 65) return true;
            if (t >= 71 && t <= 75) return true;
            if (t >= 81 && t <= 85) return true;
            return false;
        }

        // Liste "36,37" ou plage "36-38" (meme quadrant, ordre croissant).
        public static bool TryParseTeeth(string tok, out int[] teeth)
        {
            teeth = null;
            if (tok.Length < 2 || !IsDigitsOrSep(tok)) return false;
            if (tok.IndexOf('-') >= 0)
            {
                string[] parts = tok.Split('-');
                if (parts.Length != 2) return false;
                int a, b;
                if (!int.TryParse(parts[0], out a) || !int.TryParse(parts[1], out b)) return false;
                if (!IsValidToothNum(a) || !IsValidToothNum(b)) return false;
                if (a >= b) return false;
                if (a / 10 != b / 10) return false;       // meme quadrant (36-48 refuse)
                List<int> list = new List<int>();
                for (int t = a; t <= b; t++) list.Add(t);
                teeth = list.ToArray();
                return true;
            }
            if (tok.IndexOf(',') >= 0)
            {
                string[] parts = tok.Split(',');
                List<int> list = new List<int>();
                foreach (string p in parts)
                {
                    int t;
                    if (!int.TryParse(p, out t) || !IsValidToothNum(t)) return false;
                    list.Add(t);
                }
                teeth = list.ToArray();
                return true;
            }
            int single;
            if (int.TryParse(tok, out single) && IsValidToothNum(single))
            {
                teeth = new int[] { single };
                return true;
            }
            return false;
        }

        private static bool IsDigitsOrSep(string s)
        {
            foreach (char c in s)
                if ((c < '0' || c > '9') && c != ',' && c != '-') return false;
            return true;
        }

        // Teintes : Vita Classical, 3D-Master, Bleach.
        public static bool IsShade(string tok)
        {
            string s = (tok ?? "").ToUpperInvariant();
            if (s == "A1" || s == "A2" || s == "A3" || s == "A3.5" || s == "A4" ||
                s == "B1" || s == "B2" || s == "B3" || s == "B4" ||
                s == "C1" || s == "C2" || s == "C3" || s == "C4" ||
                s == "D2" || s == "D3" || s == "D4") return true;
            if (s == "BL1" || s == "BL2" || s == "BL3" || s == "BL4") return true;
            if (s.Length == 3 && s[1] == 'M' && s[0] >= '0' && s[0] <= '5' && s[2] >= '1' && s[2] <= '3')
                return true;
            return false;
        }

        // Dates : +7j (calendaires) / +7jo (ouvrables), 24/12 (prochaine
        // occurrence), 2026-12-24, lun (prochain jour). yyyy-MM-dd ou null.
        public static string ParseDateExpr(string expr, bool todayIfEmpty)
        {
            string e = (expr ?? "").Trim().ToLowerInvariant();
            if (e.Length == 0) return todayIfEmpty ? Clock.Today() : null;
            DateTime iso;
            if (DateTime.TryParseExact(e, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out iso))
                return iso.ToString("yyyy-MM-dd");
            if (e.StartsWith("+", StringComparison.Ordinal))
            {
                string body = e.Substring(1);
                bool ouvrable = body.EndsWith("jo", StringComparison.Ordinal);
                if (ouvrable) body = body.Substring(0, body.Length - 2);
                else if (body.EndsWith("j", StringComparison.Ordinal)) body = body.Substring(0, body.Length - 1);
                if (!IsInt(body)) return null;
                int n = int.Parse(body, CultureInfo.InvariantCulture);
                DateTime now = Clock.Now();
                DateTime d = ouvrable ? Holidays.AddWorkingDays(now, n) : now.AddDays(n);
                return d.ToString("yyyy-MM-dd");
            }
            DateTime dm;
            if (DateTime.TryParseExact(e, "dd/MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out dm))
            {
                DateTime now = Clock.Now();
                DateTime cand = new DateTime(now.Year, dm.Month, dm.Day);
                if (cand < now) cand = cand.AddYears(1);
                return cand.ToString("yyyy-MM-dd");
            }
            string[] days = new string[] { "dim", "lun", "mar", "mer", "jeu", "ven", "sam" };
            int idx = Array.IndexOf(days, e);
            if (idx >= 0)
            {
                DateTime d = Holidays.NextWeekday(Clock.Now(), (DayOfWeek)idx);
                return d.ToString("yyyy-MM-dd");
            }
            return null;
        }
    }
}
