// Établi — AGPL-3.0
// Materiaux et lots (M7) : stock en milliemes, FEFO (peremption la plus
// proche), mouvements justifies, rappel de lot avec liste exacte des
// travaux touches (y compris archives), etiquettes.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Etabli
{
    public static partial class Store
    {
        // ---------------- materiaux ----------------

        public static Materiau SaveMateriau(Materiau m)
        {
            EnsureCan("materials.write");
            if (m == null) throw new Exception("Aucun matériau désigné.");
            m.Libelle = (m.Libelle ?? "").Trim();
            if (m.Libelle.Length < 2) throw new Exception("Libellé du matériau requis.");
            if (string.IsNullOrEmpty(m.Id))
            {
                m.Id = NewId();
                Data.Materiaux.Add(m);
                Audit("materiau.create", "materiau", m.Id, "Matériau \"" + m.Libelle + "\" créé" +
                    (m.MarquageCe ? " (marquage CE)" : "") + ".");
            }
            else
            {
                Audit("materiau.edit", "materiau", m.Id, "Matériau \"" + m.Libelle + "\" modifié.");
            }
            Save();
            return m;
        }

        public static Materiau ResolveMateriau(string term)
        {
            string q = Normalize(term);
            if (q.Length == 0) return null;
            foreach (Materiau m in Data.Materiaux)
            {
                if (!m.Actif) continue;
                if (Normalize(m.Libelle) == q || Normalize(m.Reference) == q) return m;
                foreach (string a in m.Alias)
                {
                    if (Normalize(a) == q) return m;
                }
            }
            return null;
        }

        // ---------------- lots ----------------

        public static Lot SaveLot(Lot l)
        {
            EnsureCan("materials.write");
            if (l == null) throw new Exception("Aucun lot désigné.");
            if (string.IsNullOrEmpty(l.Numero)) throw new Exception("Numéro de lot requis.");
            if (GetMateriau(l.MateriauId) == null) throw new Exception("Matériau inconnu.");
            if (string.IsNullOrEmpty(l.Id))
            {
                if (Data.Lots.Any(x => x.MateriauId == l.MateriauId && x.Numero == l.Numero))
                    throw new Exception("Ce numéro de lot existe déjà pour ce matériau.");
                l.Id = NewId();
                l.ReceptionDate = Clock.Today();
                Data.Lots.Add(l);
                if (l.QuantiteMilli != 0)
                {
                    MouvementStock mv = new MouvementStock();
                    mv.Id = NewId();
                    mv.LotId = l.Id;
                    mv.DeltaMilli = l.QuantiteMilli;
                    mv.Motif = "entree";
                    mv.UserId = CurrentUser != null ? CurrentUser.Id : "";
                    mv.Utc = NowISO();
                    Data.Mouvements.Add(mv);
                }
                Audit("lot.create", "lot", l.Id, "Lot \"" + l.Numero + "\" reçu (" +
                    (l.QuantiteMilli / 1000.0).ToString("0.###") + " " +
                    (GetMateriau(l.MateriauId) != null ? GetMateriau(l.MateriauId).Unite : "u") +
                    (l.PeremptionDate.Length > 0 ? ", péremption " + l.PeremptionDate : "") + ").");
            }
            else
            {
                Audit("lot.edit", "lot", l.Id, "Lot \"" + l.Numero + "\" modifié.");
            }
            Save();
            return l;
        }

        public static Materiau GetMateriau(string id)
        {
            return Data.Materiaux.FirstOrDefault(m => m.Id == id);
        }

        public static List<Lot> LotsFor(string materiauId)
        {
            return Data.Lots.Where(l => l.MateriauId == materiauId).ToList();
        }

        // FEFO : lot propose = peremption la plus proche parmi les lots
        // "ok", non perimes, quantite suffisante.
        public static Lot FefoLot(string materiauId, long quantiteMilli)
        {
            string today = Clock.Today();
            List<Lot> candidates = new List<Lot>();
            foreach (Lot l in LotsFor(materiauId))
            {
                if (l.Statut != "ok") continue;                        // quarantaine/rappel refuses
                if (l.PeremptionDate.Length > 0 && string.Compare(l.PeremptionDate, today) < 0) continue;
                if (l.QuantiteMilli < quantiteMilli) continue;
                candidates.Add(l);
            }
            if (candidates.Count == 0) return null;
            candidates.Sort(delegate(Lot a, Lot b)
            {
                // sans peremption = apres ceux qui ont une date
                if (a.PeremptionDate.Length == 0 && b.PeremptionDate.Length == 0) return 0;
                if (a.PeremptionDate.Length == 0) return 1;
                if (b.PeremptionDate.Length == 0) return -1;
                return string.Compare(a.PeremptionDate, b.PeremptionDate);
            });
            return candidates[0];
        }

        // Reception de stock (saisie ou scan GS1).
        public static Lot ReceiveStock(string materiauId, string numeroLot, string peremption,
            long quantiteMilli, string gtin)
        {
            EnsureCan("materials.write");
            Materiau m = GetMateriau(materiauId);
            if (m == null) throw new Exception("Matériau inconnu.");
            Lot existing = Data.Lots.FirstOrDefault(x => x.MateriauId == materiauId && x.Numero == numeroLot);
            if (existing != null)
            {
                AdjustStock(existing, quantiteMilli, "entree", "");
                if (peremption.Length > 0) existing.PeremptionDate = peremption;
                Save();
                return existing;
            }
            Lot l = new Lot();
            l.MateriauId = materiauId;
            l.Numero = numeroLot;
            l.PeremptionDate = peremption ?? "";
            l.QuantiteMilli = quantiteMilli;
            return SaveLot(l);
        }

        // Mouvement de stock justifie (jamais de modification directe).
        public static MouvementStock AdjustStock(Lot l, long deltaMilli, string motif, string travailId)
        {
            EnsureCan("materials.write");
            return AdjustStockCore(l, deltaMilli, motif, travailId);
        }

        // Variante interne : le controle de permission est deja fait par
        // l'appelant (ex. UseLot verifie lots.use, pas materials.write).
        private static MouvementStock AdjustStockCore(Lot l, long deltaMilli, string motif, string travailId)
        {
            if (l == null) throw new Exception("Aucun lot désigné.");
            if (motif != "entree" && motif != "sortie_travail" && motif != "correction" && motif != "perte")
                throw new Exception("Motif de mouvement inconnu : " + motif);
            if (motif != "entree" && l.QuantiteMilli + deltaMilli < 0)
                throw new Exception("Stock insuffisant sur le lot " + l.Numero + ".");
            l.QuantiteMilli += deltaMilli;
            MouvementStock mv = new MouvementStock();
            mv.Id = NewId();
            mv.LotId = l.Id;
            mv.DeltaMilli = deltaMilli;
            mv.Motif = motif;
            mv.TravailId = travailId ?? "";
            mv.UserId = CurrentUser != null ? CurrentUser.Id : "";
            mv.Utc = NowISO();
            Data.Mouvements.Add(mv);
            Audit("stock.move", "lot", l.Id, "Mouvement de stock lot \"" + l.Numero + "\" : " +
                (deltaMilli / 1000.0).ToString("0.###") + " (" + motif + "), reste " +
                (l.QuantiteMilli / 1000.0).ToString("0.###") + ".");
            Save();
            return mv;
        }

        // Utilisation d'un lot sur un travail : decremente, mouvement, audit.
        public static UtilisationLot UseLot(string travailId, string ligneId, string lotId,
            long quantiteMilli, string motifChangement)
        {
            EnsureCan("lots.use");
            Travail t = GetTravail(travailId);
            if (t == null) throw new Exception("Travail introuvable.");
            Lot l = GetLot(lotId);
            if (l == null) throw new Exception("Lot introuvable.");
            if (quantiteMilli <= 0) throw new Exception("Quantité invalide.");
            if (l.Statut != "ok")
                throw new Exception("Lot " + l.Numero + " " +
                    (l.Statut == "quarantaine" ? "en quarantaine" : "rappelé") + " : utilisation refusée.");
            string today = Clock.Today();
            if (l.PeremptionDate.Length > 0 && string.Compare(l.PeremptionDate, today) < 0)
                throw new Exception("Lot " + l.Numero + " périmé (le " + l.PeremptionDate + ") : utilisation refusée.");
            if (l.QuantiteMilli < quantiteMilli)
                throw new Exception("Stock insuffisant sur le lot " + l.Numero + " (" +
                    (l.QuantiteMilli / 1000.0).ToString("0.###") + " disponibles).");
            Lot fefo = FefoLot(l.MateriauId, quantiteMilli);
            if (fefo != null && fefo.Id != l.Id && string.IsNullOrEmpty(motifChangement))
                throw new Exception("Le lot FEFO serait \"" + fefo.Numero + "\" (péremption " +
                    fefo.PeremptionDate + "). Pour choisir \"" + l.Numero +
                    "\", indiquez un motif de changement de lot.");
            AdjustStockCore(l, -quantiteMilli, "sortie_travail", travailId);
            UtilisationLot u = new UtilisationLot();
            u.Id = NewId();
            u.TravailId = travailId;
            u.LigneId = ligneId ?? "";
            u.LotId = lotId;
            u.QuantiteMilli = quantiteMilli;
            u.OperateurId = CurrentUser != null ? CurrentUser.Id : "";
            u.Utc = NowISO();
            Data.Utilisations.Add(u);
            Audit("lot.use", "lot", l.Id, "Lot \"" + l.Numero + "\" utilisé sur " + t.Numero +
                " (" + (quantiteMilli / 1000.0).ToString("0.###") + ")" +
                (string.IsNullOrEmpty(motifChangement) ? "" : ". Motif hors FEFO : " + motifChangement));
            Save();
            return u;
        }

        // ---------------- alertes stock ----------------

        public static List<Lot> ExpiredLots()
        {
            string today = Clock.Today();
            return Data.Lots.Where(l => l.PeremptionDate.Length > 0 &&
                string.Compare(l.PeremptionDate, today) < 0 && l.QuantiteMilli != 0).ToList();
        }

        public static List<Lot> SoonExpiringLots(int days)
        {
            string until = Clock.Now().AddDays(days).ToString("yyyy-MM-dd");
            string today = Clock.Today();
            return Data.Lots.Where(l => l.PeremptionDate.Length > 0 &&
                string.Compare(l.PeremptionDate, today) >= 0 &&
                string.Compare(l.PeremptionDate, until) <= 0 && l.QuantiteMilli != 0).ToList();
        }

        public static List<Materiau> MaterialsBelowThreshold()
        {
            List<Materiau> res = new List<Materiau>();
            foreach (Materiau m in Data.Materiaux)
            {
                if (!m.Actif) continue;
                long total = Data.Lots.Where(l => l.MateriauId == m.Id && l.Statut == "ok")
                    .Sum(l => l.QuantiteMilli);
                if (m.SeuilMilli > 0 && total < m.SeuilMilli) res.Add(m);
            }
            return res;
        }

        public static List<Lot> RecalledLots()
        {
            return Data.Lots.Where(l => l.Statut == "rappele").ToList();
        }

        // ---------------- rappel de lot ----------------

        public class RecallResult
        {
            public List<RecallRow> Rows = new List<RecallRow>();
            public List<Travail> ActiveWorks = new List<Travail>();
            public List<IndexTravail> ArchivedWorks = new List<IndexTravail>();
        }

        public class RecallRow
        {
            public string TravailNumero;
            public string TravailId;
            public string ClientNom;
            public string PatientCode;
            public string DateLivraison;
            public bool Archive;
        }

        // Rappelle un lot (gerant) : marque le lot, liste EXACTE des travaux
        // touches (actifs + archives via IndexTravail.LotIds), ouvre un
        // incident, export CSV/PDF possible.
        public static RecallResult RecallLot(string lotId, string motif)
        {
            EnsureCan("lots.recall");
            Lot l = GetLot(lotId);
            if (l == null) throw new Exception("Lot introuvable.");
            if (string.IsNullOrEmpty(motif) || motif.Trim().Length < 3)
                throw new Exception("Motif de rappel obligatoire.");
            l.Statut = "rappele";
            l.MotifRappel = motif.Trim();
            l.DateRappel = Clock.Today();
            Audit("lot.recall", "lot", l.Id, "Lot \"" + l.Numero + "\" RAPPELÉ. Motif : " + motif.Trim() + ".");

            RecallResult res = new RecallResult();
            foreach (UtilisationLot u in Data.Utilisations)
            {
                if (u.LotId != lotId) continue;
                Travail t = GetTravail(u.TravailId);
                if (t != null)
                {
                    res.ActiveWorks.Add(t);
                    RecallRow r = new RecallRow();
                    r.TravailNumero = t.Numero;
                    r.TravailId = t.Id;
                    Client c = GetClient(t.ClientId);
                    r.ClientNom = c != null ? c.Nom : "";
                    Patient p = GetPatient(t.PatientId);
                    r.PatientCode = p != null ? p.Code : "";
                    r.DateLivraison = t.DateLivraisonReelle;
                    r.Archive = false;
                    res.Rows.Add(r);
                }
            }
            // archives annuelles : via IndexTravail.LotIds
            foreach (IndexTravail ix in Data.IndexArchives)
            {
                if (!ix.LotIds.Contains(lotId)) continue;
                res.ArchivedWorks.Add(ix);
                RecallRow r = new RecallRow();
                r.TravailNumero = ix.Numero;
                r.TravailId = ix.TravailId;
                r.ClientNom = ClientName(ix.ClientId);
                r.PatientCode = ix.PatientCode;
                r.DateLivraison = ix.DateLivraison;
                r.Archive = true;
                res.Rows.Add(r);
            }

            Incident i = new Incident();
            i.Type = "non_conformite";
            i.LotId = lotId;
            i.Description = "Rappel du lot \"" + l.Numero + "\" (matériau " +
                (GetMateriau(l.MateriauId) != null ? GetMateriau(l.MateriauId).Libelle : "?") +
                "). Motif : " + motif.Trim() + ". Travaux concernés : " + res.Rows.Count + ".";
            i.Gravite = "a_evaluer";
            SaveIncident(i);
            Save();
            return res;
        }

        public static string RecallCsv(RecallResult r)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("Travail;Cabinet;Patient;Livraison;Archive");
            foreach (RecallRow row in r.Rows)
            {
                sb.AppendLine(row.TravailNumero + ";" + CsvQuote(row.ClientNom) + ";" +
                    row.PatientCode + ";" + row.DateLivraison + ";" + (row.Archive ? "oui" : "non"));
            }
            return sb.ToString();
        }
    }
}
