// Établi — AGPL-3.0
// Catalogue, tarifs par client, paliers de remise, kits et modeles d'etapes
// (M4). Import/export CSV (separateur ;, UTF-8 BOM, decimales a virgule).
// Les prix sont des listes locales saisies par le laboratoire.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Etabli
{
    public static partial class Store
    {
        public static Produit SaveProduit(Produit p)
        {
            EnsureCan("settings.write");
            if (p == null) throw new Exception("Aucun produit désigné.");
            p.Code = (p.Code ?? "").Trim();
            p.Libelle = (p.Libelle ?? "").Trim();
            if (p.Code.Length < 1 || p.Libelle.Length < 2)
                throw new Exception("Code et libellé du produit requis.");
            foreach (string fam in new string[] { "fixe", "amovible", "implant", "ortho", "gouttiere", "reparation", "autre" })
            {
                if (p.Famille == fam) goto familleOk;
            }
            throw new Exception("Famille inconnue : " + p.Famille);
        familleOk:
            if (p.RegimeTva != "exonere_261_4_1" && p.RegimeTva != "normal" &&
                p.RegimeTva != "franchise_293b" && p.RegimeTva != "autre")
                throw new Exception("Régime de TVA inconnu : " + p.RegimeTva);
            // defaut par famille : protheses exonerees (261-4-1 CGI),
            // orthodontie / gouttieres d'alignement au taux normal.
            if (string.IsNullOrEmpty(p.RegimeTva))
            {
                p.RegimeTva = (p.Famille == "ortho" || p.Famille == "gouttiere") ? "normal" : "exonere_261_4_1";
            }
            if (string.IsNullOrEmpty(p.Id))
            {
                if (Data.Produits.Any(x => x.Code == p.Code))
                    throw new Exception("Code produit déjà utilisé : " + p.Code);
                p.Id = NewId();
                Data.Produits.Add(p);
                Audit("produit.create", "produit", p.Id, "Produit \"" + p.Code + " " + p.Libelle + "\" créé.");
            }
            else
            {
                if (Data.Produits.Any(x => x.Id != p.Id && x.Code == p.Code))
                    throw new Exception("Code produit déjà utilisé : " + p.Code);
                Audit("produit.edit", "produit", p.Id, "Produit \"" + p.Code + " " + p.Libelle + "\" modifié.");
            }
            Save();
            return p;
        }

        public static List<Produit> ActiveProduits()
        {
            return Data.Produits.Where(p => p.Actif).OrderBy(p => p.Famille).ThenBy(p => p.Libelle).ToList();
        }

        public static Produit FindProduitByCode(string code)
        {
            string q = (code ?? "").Trim();
            return Data.Produits.FirstOrDefault(p => p.Actif && p.Code == q);
        }

        // Resolution par code OU alias (saisie rapide : "zir", "cc"...).
        public static Produit ResolveProduit(string term)
        {
            string q = Normalize(term);
            if (q.Length == 0) return null;
            Produit byCode = Data.Produits.FirstOrDefault(p => p.Actif && Normalize(p.Code) == q);
            if (byCode != null) return byCode;
            foreach (Produit p in Data.Produits)
            {
                if (!p.Actif) continue;
                foreach (string a in p.Aliases)
                {
                    if (Normalize(a) == q) return p;
                }
            }
            return null;
        }

        public static void SaveTarifClient(string clientId, string produitId, long prixCents)
        {
            EnsureCan("settings.write");
            if (GetClient(clientId) == null) throw new Exception("Client inconnu.");
            if (GetProduit(produitId) == null) throw new Exception("Produit inconnu.");
            TarifClient t = Data.TarifsClient.FirstOrDefault(x => x.ClientId == clientId && x.ProduitId == produitId);
            if (t == null)
            {
                t = new TarifClient();
                t.ClientId = clientId;
                t.ProduitId = produitId;
                Data.TarifsClient.Add(t);
            }
            t.PrixHtCents = prixCents;
            Audit("tarif.save", "tarif", clientId + "/" + produitId,
                "Tarif client enregistré : " + (prixCents / 100.0).ToString("0.00") + " EUR HT.");
            Save();
        }

        public static void SavePalier(PalierRemise p)
        {
            EnsureCan("settings.write");
            if (p.SeuilCents < 0 || p.RemiseBp < 0 || p.RemiseBp > 10000)
                throw new Exception("Palier de remise invalide.");
            if (string.IsNullOrEmpty(p.Id)) p.Id = NewId();
            if (!Data.Paliers.Contains(p)) Data.Paliers.Add(p);
            Audit("palier.save", "palier", p.Id,
                "Palier : seuil " + (p.SeuilCents / 100.0).ToString("0.00") + " EUR, remise " +
                (p.RemiseBp / 100.0).ToString("0.0") + " %.");
            Save();
        }

        public static Kit SaveKit(Kit k)
        {
            EnsureCan("settings.write");
            if (k == null || string.IsNullOrEmpty(k.Libelle)) throw new Exception("Libellé du kit requis.");
            if (string.IsNullOrEmpty(k.Id)) k.Id = NewId();
            if (!Data.Kits.Contains(k)) Data.Kits.Add(k);
            Audit("kit.save", "kit", k.Id, "Kit \"" + k.Libelle + "\" enregistré.");
            Save();
            return k;
        }

        public static ModeleEtape SaveModeleEtape(ModeleEtape m)
        {
            EnsureCan("settings.write");
            if (m == null || string.IsNullOrEmpty(m.Libelle)) throw new Exception("Libellé de l'étape requis.");
            if (string.IsNullOrEmpty(m.Id)) m.Id = NewId();
            if (!Data.ModelesEtape.Contains(m)) Data.ModelesEtape.Add(m);
            Audit("etape.save", "etape", m.Id, "Étape \"" + m.Libelle + "\" enregistrée (poste " + m.Poste + ").");
            Save();
            return m;
        }

        public static List<ModeleEtape> EtapesFor(string produitId)
        {
            return Data.ModelesEtape.Where(m => m.ProduitId == produitId).OrderBy(m => m.Ordre).ToList();
        }

        // ---------------- import / export CSV ----------------

        // Parse un decimal a virgule OU a point en centimes (long).
        public static long ParseDecimalCents(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            s = s.Trim().Replace(" EUR", "").Replace("\u00A0", "");
            if (s.IndexOf(',') >= 0) s = s.Replace(',', '.');   // virgule acceptee
            // dernier point = decimal, les autres = separateurs de milliers
            int last = s.LastIndexOf('.');
            if (last >= 0)
            {
                string dec = s.Substring(last);
                string intPart = s.Substring(0, last).Replace(".", "");
                s = intPart + dec;
            }
            decimal v;
            if (!decimal.TryParse(s, System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out v))
                throw new Exception("Nombre illisible : " + s);
            return (long)Math.Round(v * 100m);
        }

        // Export catalogue CSV (separateur ;, UTF-8 BOM, decimales a virgule).
        public static string ExportCatalogCsv()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Code;Libelle;Famille;PrixHtEuros;Tva;Regime;UnitePar;DureeStdHeures;SurMesure;Implantable;Actif");
            foreach (Produit p in Data.Produits.OrderBy(x => x.Code))
            {
                sb.AppendLine(p.Code + ";" + p.Libelle + ";" + p.Famille + ";" +
                    (p.PrixHtCents / 100m).ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) + ";" +
                    (p.TvaBp / 100m).ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) + ";" +
                    p.RegimeTva + ";" + p.UnitePar + ";" + p.DureeStdHeures + ";" +
                    (p.DispositifSurMesure ? "1" : "0") + ";" + (p.Implantable ? "1" : "0") + ";" +
                    (p.Actif ? "1" : "0"));
            }
            return sb.ToString();
        }

        public static string CsvQuote(string v)
        {
            v = v ?? "";
            if (v.IndexOf(';') >= 0 || v.IndexOf('"') >= 0 || v.IndexOf('\n') >= 0)
                return "\"" + v.Replace("\"", "\"\"") + "\"";
            return v;
        }

        // Catalogue d'exemple propose par l'assistant : produits courants,
        // prix a 0 EUR (aucun prix "officiel" presente), aliases pour la
        // saisie rapide.
        public static List<Produit> SampleCatalog()
        {
            List<Produit> list = new List<Produit>();
            SampleProduct(list, "COUR-ZIR", "Couronne zircone", "fixe", new string[] { "zir", "zircone", "couronne" }, "dent", 48);
            SampleProduct(list, "COUR-CM", "Couronne céramo-métallique", "fixe", new string[] { "cc", "cm", "ceramo" }, "dent", 72);
            SampleProduct(list, "INLAY-CORE", "Inlay-core", "fixe", new string[] { "inlay", "core" }, "dent", 48);
            SampleProduct(list, "BRIDGE", "Bridge", "fixe", new string[] { "pont", "bridge" }, "ensemble", 96);
            SampleProduct(list, "FACETTE", "Facette céramique", "fixe", new string[] { "facette", "veneer" }, "dent", 48);
            SampleProduct(list, "ONLAY", "Onlay / overlay", "fixe", new string[] { "onlay", "overlay" }, "dent", 48);
            SampleProduct(list, "PROT-RES", "Prothèse amovible résine", "amovible", new string[] { "amovible", "resine", "pap" }, "ensemble", 120);
            SampleProduct(list, "CHASSIS", "Châssis métallique", "amovible", new string[] { "chassis", "stellite" }, "ensemble", 120);
            SampleProduct(list, "IMPL-COUR", "Couronne sur implant", "implant", new string[] { "implant", "impl" }, "dent", 96);
            SampleProduct(list, "IMPL-PONT", "Bridge sur implants", "implant", new string[] { "implantpont" }, "ensemble", 120);
            SampleProduct(list, "GOUTT-NUIT", "Gouttière de bruxisme", "gouttiere", new string[] { "gouttiere", "bruxisme" }, "ensemble", 48);
            SampleProduct(list, "GOUTT-ALIGN", "Gouttière d'alignement", "gouttiere", new string[] { "aligneur", "alignement" }, "ensemble", 48);
            SampleProduct(list, "APPL-ORTHO", "Appareil orthodontique", "ortho", new string[] { "ortho", "appareil" }, "ensemble", 120);
            SampleProduct(list, "RETR-ADD", "Réparation / ajout de dent", "reparation", new string[] { "reparation", "ajout" }, "ensemble", 48);
            SampleProduct(list, "RETR-FIS", "Réparation fissure", "reparation", new string[] { "fissure" }, "ensemble", 48);
            SampleProduct(list, "PLAQUE-BASE", "Plaque base résine", "reparation", new string[] { "plaque", "base" }, "ensemble", 48);
            SampleProduct(list, "COUR-TEMP", "Couronne provisoire PMMA", "fixe", new string[] { "prov", "temp", "pmma" }, "dent", 24);
            SampleProduct(list, "COUR-EMA", "Couronne E-max (disilicate)", "fixe", new string[] { "emax", "ema" }, "dent", 48);
            SampleProduct(list, "PONT-TRANS", "Pont transitoire", "fixe", new string[] { "transitoire" }, "ensemble", 72);
            SampleProduct(list, "BARRE-ATT", "Barre d'attente", "amovible", new string[] { "barre" }, "ensemble", 96);
            SampleProduct(list, "SCEAU-EMA", "Scellement ( logement implant)", "implant", new string[] { "scellement" }, "dent", 48);
            SampleProduct(list, "GOUTT-BLANC", "Gouttière blanchiment", "gouttiere", new string[] { "blanchiment" }, "ensemble", 24);
            SampleProduct(list, "PLAQUE-CONT", "Plaque de contention", "ortho", new string[] { "contention" }, "ensemble", 48);
            SampleProduct(list, "MAINT-ANNU", "Maintenance annuelle prothèse", "reparation", new string[] { "maintenance" }, "ensemble", 48);
            SampleProduct(list, "ETU-CAO", "Étude CAO", "autre", new string[] { "etude", "cao" }, "ensemble", 24);
            return list;
        }

        private static void SampleProduct(List<Produit> list, string code, string libelle,
            string famille, string[] aliases, string unite, int heures)
        {
            Produit p = new Produit();
            p.Code = code;
            p.Libelle = libelle;
            p.Famille = famille;
            p.PrixHtCents = 0;                       // prix a renseigner par le laboratoire
            p.UnitePar = unite;
            p.DureeStdHeures = heures;
            p.Implantable = famille == "implant";
            p.Aliases.AddRange(aliases);
            if (famille == "ortho" || famille == "gouttiere")
            {
                p.RegimeTva = "normal";
                p.TvaBp = 2000;
            }
            list.Add(p);
        }

        public static void InstallSampleCatalog()
        {
            EnsureCan("settings.write");
            InstallSampleCatalog(true);
        }

        internal static void InstallSampleCatalog(bool saveNow)
        {
            EnsureCan("settings.write");
            foreach (Produit p in SampleCatalog())
            {
                Produit target = FindProduitByCode(p.Code);
                if (target == null)
                {
                    if (string.IsNullOrEmpty(p.Id)) p.Id = NewId();
                    Data.Produits.Add(p);
                    target = p;
                }
                EnsureDefaultSampleEtapes(target);
            }
            Audit("catalog.sample", "labo", "", "Catalogue d'exemple installé (prix à 0 EUR, à renseigner).");
            if (saveNow) Save();
        }

        private static void EnsureDefaultSampleEtapes(Produit p)
        {
            if (p == null || EtapesFor(p.Id).Count > 0) return;
            if (p.Famille == "fixe" || p.Famille == "implant")
            {
                AddSampleEtape(p.Id, 1, "Conception CAO", "cao", 20);
                AddSampleEtape(p.Id, 2, "Usinage / frittage", "usinage", 45);
                AddSampleEtape(p.Id, 3, "Stratification / finition", "ceramique", 30);
                AddSampleEtape(p.Id, 4, "Contrôle qualité", "controle", 15);
            }
            else if (p.Famille == "amovible")
            {
                AddSampleEtape(p.Id, 1, "Montage / résine", "finition", 60);
                AddSampleEtape(p.Id, 2, "Finition / polissage", "finition", 30);
                AddSampleEtape(p.Id, 3, "Contrôle qualité", "controle", 15);
            }
            else if (p.Famille == "gouttiere" || p.Famille == "ortho")
            {
                AddSampleEtape(p.Id, 1, "Conception / impression", "impression", 30);
                AddSampleEtape(p.Id, 2, "Découpe / finition", "finition", 20);
                AddSampleEtape(p.Id, 3, "Contrôle qualité", "controle", 10);
            }
            else
            {
                AddSampleEtape(p.Id, 1, "Intervention atelier", "finition", 30);
                AddSampleEtape(p.Id, 2, "Contrôle qualité", "controle", 10);
            }
        }

        private static void AddSampleEtape(string produitId, int ordre, string libelle, string poste, int dureeMin)
        {
            ModeleEtape m = new ModeleEtape();
            m.Id = NewId();
            m.ProduitId = produitId;
            m.Ordre = ordre;
            m.Libelle = libelle;
            m.Poste = poste;
            m.DureeMin = dureeMin;
            Data.ModelesEtape.Add(m);
        }
    }
}
