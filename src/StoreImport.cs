// Établi — AGPL-3.0
// Store (partiel) : import CSV de reprise (clients, prescripteurs,
// catalogue, materiaux, lots). Separateur ; ou , detecte, decimales a
// virgule acceptees, aperçu a blanc (aucune ecriture) puis application
// atomique : toutes les lignes valides ou rien.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Etabli
{
    public class ImportRow
    {
        public int LineNo;
        public bool Ok;
        public List<string> Cells = new List<string>();
        public string Error = "";
    }

    public class ImportPreview
    {
        public string Kind = "";
        public string[] Columns = new string[0];
        public List<ImportRow> Rows = new List<ImportRow>();
        public int Valid;
        public int Invalid;
        public string Separator = ";";

        public string ErrorReport()
        {
            StringBuilder sb = new StringBuilder();
            foreach (ImportRow r in Rows)
            {
                if (!r.Ok)
                {
                    sb.Append("Ligne " + r.LineNo + " : " + r.Error + "\r\n");
                }
            }
            return sb.ToString();
        }
    }

    public static partial class Store
    {
        // Lecture de fichier texte avec detection BOM UTF-8 / UTF-8 sans
        // BOM / ANSI (Windows-1252).
        public static string ReadTextSmart(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF)
                return new UTF8Encoding(false).GetString(data, 3, data.Length - 3);
            string utf8 = null;
            try
            {
                utf8 = new UTF8Encoding(false, true).GetString(data);
            }
            catch
            {
                utf8 = null;
            }
            if (utf8 != null) return utf8;
            return Encoding.GetEncoding(1252).GetString(data);
        }

        // Decoupe une ligne CSV en gerant les guillemets.
        private static List<string> SplitCsvLine(string line, char sep)
        {
            List<string> cells = new List<string>();
            StringBuilder cur = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"') { cur.Append('"'); i++; }
                        else inQuotes = false;
                    }
                    else cur.Append(c);
                }
                else
                {
                    if (c == '"') inQuotes = true;
                    else if (c == sep) { cells.Add(cur.ToString()); cur.Length = 0; }
                    else cur.Append(c);
                }
            }
            cells.Add(cur.ToString());
            return cells;
        }

        private static char DetectSeparator(string line)
        {
            int semi = Count(line, ';');
            int comma = Count(line, ',');
            if (semi >= comma) return ';';
            return ',';
        }

        private static int Count(string s, char c)
        {
            int n = 0;
            foreach (char x in s) if (x == c) n++;
            return n;
        }

        // Quantite en milliemes : "1,5" -> 1500.
        public static long ParseMilli(string s)
        {
            if (s == null) return 0;
            s = s.Trim().Replace(" ", "");
            if (s.Length == 0) return 0;
            s = s.Replace(',', '.');
            decimal d;
            if (!decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out d)) return 0;
            return (long)Math.Round(d * 1000m);
        }

        public static ImportPreview ParseImportCsv(string kind, string text)
        {
            ImportPreview p = new ImportPreview();
            p.Kind = kind;
            if (kind == "clients") p.Columns = new string[] { "Nom", "Adresse", "CodePostal", "Ville", "Contact", "Email", "Telephone" };
            else if (kind == "prescripteurs") p.Columns = new string[] { "Client", "Nom", "Rpps" };
            else if (kind == "catalogue") p.Columns = new string[] { "Code", "Libelle", "Famille", "PrixHt", "Tva", "Regime", "SurMesure", "Implantable", "UnitePar", "DureeHeures" };
            else if (kind == "materiaux") p.Columns = new string[] { "Fabricant", "Reference", "Libelle", "Seuil", "Unite", "Gtin" };
            else if (kind == "lots") p.Columns = new string[] { "Materiau", "NumeroLot", "Peremption", "Quantite" };
            else throw new Exception("Type d'import inconnu : " + kind);

            string[] lines = (text ?? "").Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
            int start = 0;
            char sep = ';';
            if (lines.Length > 0)
            {
                string first = lines[0].Trim();
                if (first.Length > 0 && (first.ToLowerInvariant().StartsWith("nom;") || first.ToLowerInvariant().StartsWith("code;") ||
                    first.ToLowerInvariant().StartsWith("nom,") || first.ToLowerInvariant().StartsWith("code,") ||
                    first.ToLowerInvariant().StartsWith("fabricant")))
                {
                    sep = DetectSeparator(lines[0]);
                    start = 1;
                    p.Separator = sep.ToString();
                }
                else if (first.Length > 0)
                {
                    sep = DetectSeparator(lines[0]);
                    p.Separator = sep.ToString();
                }
            }

            for (int i = start; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                ImportRow r = new ImportRow();
                r.LineNo = i + 1;
                r.Cells = SplitCsvLine(line, sep);
                ValidateRow(kind, r);
                p.Rows.Add(r);
                if (r.Ok) p.Valid++; else p.Invalid++;
            }
            return p;
        }

        private static void ValidateRow(string kind, ImportRow r)
        {
            try
            {
                int need = 0;
                if (kind == "clients") need = 7;
                else if (kind == "prescripteurs") need = 3;
                else if (kind == "catalogue") need = 10;
                else if (kind == "materiaux") need = 6;
                else if (kind == "lots") need = 4;
                if (r.Cells.Count < need)
                    throw new Exception("colonnes insuffisantes (" + r.Cells.Count + " sur " + need + ").");

                if (kind == "clients")
                {
                    if (Cell(r, 0).Length == 0) throw new Exception("nom obligatoire.");
                }
                else if (kind == "prescripteurs")
                {
                    if (Cell(r, 0).Length == 0) throw new Exception("client (nom du cabinet) obligatoire.");
                    if (Cell(r, 1).Length == 0) throw new Exception("nom du praticien obligatoire.");
                }
                else if (kind == "catalogue")
                {
                    if (Cell(r, 0).Length == 0) throw new Exception("code produit obligatoire.");
                    if (Cell(r, 1).Length == 0) throw new Exception("libellé obligatoire.");
                    if (FindProduitByCode(Cell(r, 0)) != null) throw new Exception("le code \"" + Cell(r, 0) + "\" existe déjà.");
                    long prix = ParseDecimalCents(Cell(r, 3));
                    if (prix < 0) throw new Exception("prix invalide.");
                    string famille = Cell(r, 2).ToLowerInvariant();
                    if (famille.Length > 0 && famille != "fixe" && famille != "amovible" && famille != "implant" &&
                        famille != "ortho" && famille != "gouttiere" && famille != "gouttières" && famille != "reparation" && famille != "autre")
                        throw new Exception("famille inconnue : " + Cell(r, 2));
                }
                else if (kind == "materiaux")
                {
                    if (Cell(r, 0).Length == 0) throw new Exception("fabricant obligatoire.");
                    if (Cell(r, 1).Length == 0) throw new Exception("référence obligatoire.");
                }
                else if (kind == "lots")
                {
                    if (Cell(r, 0).Length == 0) throw new Exception("matériau (référence ou libellé) obligatoire.");
                    if (ResolveMateriau(Cell(r, 0)) == null) throw new Exception("matériau inconnu : \"" + Cell(r, 0) + "\".");
                    if (Cell(r, 1).Length == 0) throw new Exception("numéro de lot obligatoire.");
                    string perm = Cell(r, 2);
                    if (perm.Length > 0)
                    {
                        DateTime d;
                        if (!DateTime.TryParseExact(perm, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) &&
                            !DateTime.TryParseExact(perm, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                            throw new Exception("péremption illisible (yyyy-MM-dd ou dd/MM/yyyy) : " + perm);
                    }
                    if (ParseMilli(Cell(r, 3)) <= 0) throw new Exception("quantité invalide.");
                }
                r.Ok = true;
            }
            catch (Exception ex)
            {
                r.Ok = false;
                r.Error = ex.Message;
            }
        }

        private static string Cell(ImportRow r, int i)
        {
            return i < r.Cells.Count ? r.Cells[i].Trim() : "";
        }

        // Application atomique : la validation a deja eu lieu, les entites
        // sont preparees puis ajoutees en une seule passe + un seul Save.
        // Retourne le nombre d'entites creees.
        public static int ApplyImport(string kind, ImportPreview p)
        {
            EnsureCan(kind == "catalogue" || kind == "materiaux" || kind == "lots" ? "settings.write" : "clients.write");
            EnsureWritable("import " + kind);
            if (p == null || p.Invalid > 0)
                throw new Exception("L'import contient " + p.Invalid + " ligne(s) en erreur : corrigez-les d'abord (rien n'a été écrit).");

            List<object> created = new List<object>();
            foreach (ImportRow r in p.Rows)
            {
                if (kind == "clients")
                {
                    Client c = new Client();
                    c.Id = NewId();
                    c.Nom = Cell(r, 0);
                    c.AdresseFacturation = Cell(r, 1);
                    c.CodePostal = Cell(r, 2);
                    c.Ville = Cell(r, 3);
                    c.Contact = Cell(r, 4);
                    c.Email = Cell(r, 5);
                    c.Telephone = Cell(r, 6);
                    c.Actif = true;
                    c.CreatedAt = NowISO();
                    created.Add(c);
                }
                else if (kind == "prescripteurs")
                {
                    Client cl = SearchClients(Cell(r, 0)).Count > 0 ? SearchClients(Cell(r, 0))[0] : null;
                    if (cl == null) throw new Exception("Ligne " + r.LineNo + " : cabinet inconnu \"" + Cell(r, 0) + "\".");
                    Prescripteur pr = new Prescripteur();
                    pr.Id = NewId();
                    pr.ClientId = cl.Id;
                    pr.Nom = Cell(r, 1);
                    pr.Rpps = Cell(r, 2);
                    pr.Actif = true;
                    created.Add(pr);
                }
                else if (kind == "catalogue")
                {
                    Produit pr = new Produit();
                    pr.Id = NewId();
                    pr.Code = Cell(r, 0);
                    pr.Libelle = Cell(r, 1);
                    string fam = Cell(r, 2).ToLowerInvariant();
                    if (fam == "gouttières" || fam == "gouttiere") fam = "gouttiere";
                    pr.Famille = fam.Length > 0 ? fam : "autre";
                    pr.PrixHtCents = ParseDecimalCents(Cell(r, 3));
                    int tva;
                    int.TryParse(Cell(r, 4), out tva);
                    pr.TvaBp = tva > 0 ? tva : 2000;
                    string regime = Cell(r, 5);
                    pr.RegimeTva = regime.Length > 0 ? regime : Data.Settings.RegimeTvaDefaut;
                    pr.DispositifSurMesure = !IsFalse(Cell(r, 6));
                    pr.Implantable = IsTrue(Cell(r, 7));
                    pr.UnitePar = Cell(r, 8).ToLowerInvariant() == "ensemble" ? "ensemble" : "dent";
                    int duree;
                    int.TryParse(Cell(r, 9), out duree);
                    pr.DureeStdHeures = duree > 0 ? duree : 48;
                    pr.Actif = true;
                    created.Add(pr);
                }
                else if (kind == "materiaux")
                {
                    Materiau m = new Materiau();
                    m.Id = NewId();
                    m.Fabricant = Cell(r, 0);
                    m.Reference = Cell(r, 1);
                    m.Libelle = Cell(r, 2).Length > 0 ? Cell(r, 2) : Cell(r, 1);
                    m.SeuilMilli = ParseMilli(Cell(r, 3));
                    m.Unite = Cell(r, 4).Length > 0 ? Cell(r, 4) : "g";
                    m.Gtin = Cell(r, 5);
                    m.Actif = true;
                    created.Add(m);
                }
            }

            // validation croisee terminee : application en une passe
            int n = 0;
            foreach (object o in created)
            {
                if (o is Client) { Data.Clients.Add((Client)o); n++; }
                else if (o is Prescripteur) { Data.Prescripteurs.Add((Prescripteur)o); n++; }
                else if (o is Produit) { Data.Produits.Add((Produit)o); n++; }
                else if (o is Materiau) { Data.Materiaux.Add((Materiau)o); n++; }
            }

            // lots : reception de stock lot par lot (mouvements crees)
            if (kind == "lots")
            {
                foreach (ImportRow r in p.Rows)
                {
                    Materiau m = ResolveMateriau(Cell(r, 0));
                    if (m == null) throw new Exception("Ligne " + r.LineNo + " : matériau inconnu \"" + Cell(r, 0) + "\".");
                    string perm = Cell(r, 2);
                    if (perm.Length > 0)
                    {
                        DateTime d;
                        if (DateTime.TryParseExact(perm, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                            perm = d.ToString("yyyy-MM-dd");
                    }
                    ReceiveStock(m.Id, Cell(r, 1), perm, ParseMilli(Cell(r, 3)), "");
                    n++;
                }
            }

            Audit("data.import", kind, "", "Import " + kind + " : " + n + " ligne(s) importée(s).");
            Save();
            return n;
        }

        private static bool IsTrue(string s)
        {
            string v = (s ?? "").Trim().ToLowerInvariant();
            return v == "1" || v == "vrai" || v == "true" || v == "oui" || v == "x";
        }

        private static bool IsFalse(string s)
        {
            string v = (s ?? "").Trim().ToLowerInvariant();
            return v == "0" || v == "faux" || v == "false" || v == "non" || v.Length == 0;
        }
    }
}
