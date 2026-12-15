// Établi — AGPL-3.0
// Livraisons et tournees (M10) : bons de livraison regroupant les travaux
// prets d'un meme client, modes tournee/transporteur/remise, passage a
// livre, feuille de route. Aucun appel a un transporteur.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Etabli
{
    public static partial class Store
    {
        // Cree un BL regroupant les travaux "pret" d'un meme client.
        public static BonLivraison CreateBonLivraison(string clientId, List<string> travailIds)
        {
            EnsureCan("delivery.write");
            Client c = GetClient(clientId);
            if (c == null) throw new Exception("Client inconnu.");
            if (travailIds == null || travailIds.Count == 0)
                throw new Exception("Sélectionnez au moins un travail prêt.");
            List<Travail> works = new List<Travail>();
            foreach (string id in travailIds)
            {
                Travail t = GetTravail(id);
                if (t == null) throw new Exception("Travail introuvable.");
                if (t.ClientId != clientId) throw new Exception("Le travail " + t.Numero + " appartient à un autre cabinet.");
                if (t.Statut != "pret") throw new Exception("Le travail " + t.Numero + " n'est pas prêt (statut " + t.Statut + ").");
                works.Add(t);
            }
            BonLivraison bl = new BonLivraison();
            bl.Id = NewId();
            bl.Numero = NextNumber("BL");
            bl.ClientId = clientId;
            bl.Date = Clock.Today();
            bl.Mode = "remise";
            foreach (Travail t in works)
            {
                BonLigne l = new BonLigne();
                l.TravailId = t.Id;
                l.TravailNumero = t.Numero;
                List<LigneTravail> lignes = LinesFor(t.Id);
                l.Libelle = lignes.Count > 0
                    ? string.Join(", ", lignes.Select(x => x.Designation + (x.Dents.Length > 0 ? " (" + x.Dents + ")" : "")).ToArray())
                    : t.Numero;
                // prix figes : total HT du travail a la date d emission
                l.PrixHtCents = lignes.Sum(x => x.PrixHtCents * x.Quantite);
                l.TvaBp = lignes.Count > 0 ? lignes[0].TvaBp : 2000;
                l.RegimeTva = lignes.Count > 0 ? lignes[0].RegimeTva : "";
                bl.Lignes.Add(l);
            }
            Data.Bons.Add(bl);
            Audit("bl.create", "bl", bl.Id, "Bon de livraison " + bl.Numero + " créé pour " + c.Nom +
                " (" + bl.Lignes.Count + " travail(s)).");
            Save();
            return bl;
        }

        // Affecte le BL a un mode de livraison.
        public static void SetBonMode(BonLivraison bl, string mode, string transporteur,
            string numeroSuivi, string remisA, string tourneeId)
        {
            EnsureCan("delivery.write");
            if (bl == null) throw new Exception("Aucun bon de livraison désigné.");
            if (mode != "tournee" && mode != "transporteur" && mode != "remise")
                throw new Exception("Mode de livraison inconnu : " + mode);
            if (mode == "transporteur" && (transporteur == null || transporteur.Trim().Length < 2))
                throw new Exception("Nom du transporteur requis.");
            if (mode == "remise" && (remisA == null || remisA.Trim().Length < 2))
                throw new Exception("Nom de la personne receveuse requis.");
            if (mode == "tournee")
            {
                Tournee tr = Data.Tournees.FirstOrDefault(x => x.Id == tourneeId);
                if (tr == null) throw new Exception("Tournée inconnue.");
                bl.TourneeId = tourneeId;
            }
            bl.Mode = mode;
            bl.Transporteur = (transporteur ?? "").Trim();
            bl.NumeroSuivi = (numeroSuivi ?? "").Trim();
            bl.RemisA = (remisA ?? "").Trim();
            Audit("bl.mode", "bl", bl.Id, "Bon " + bl.Numero + " : livraison " + mode +
                (mode == "transporteur" ? " par " + bl.Transporteur + " (suivi " + bl.NumeroSuivi + ")" : "") +
                (mode == "remise" ? " à " + bl.RemisA : "") + ".");
            Save();
        }

        // Livre le BL : passe les travaux a "livre" (dossier MDR verifie au
        // moment de la transition).
        public static void DeliverBon(BonLivraison bl, string forceMotif)
        {
            EnsureCan("delivery.write");
            if (bl == null) throw new Exception("Aucun bon de livraison désigné.");
            if (bl.Livre) throw new Exception("Bon déjà livré.");
            foreach (BonLigne l in bl.Lignes)
            {
                Travail t = GetTravail(l.TravailId);
                if (t == null) throw new Exception("Travail " + l.TravailNumero + " introuvable.");
                if (t.Statut == "livre") continue;
                SetWorkStatus(t.Id, "livre", forceMotif);
            }
            bl.Livre = true;
            bl.RemisUtc = NowISO();
            Audit("bl.deliver", "bl", bl.Id, "Bon " + bl.Numero + " livré (" + bl.Lignes.Count + " travail(s)).");
            Save();
        }

        // Signature manuscrite (PNG chiffre, ecran tactile facultatif).
        public static void AttachBonSignature(BonLivraison bl, byte[] pngBytes)
        {
            EnsureCan("delivery.write");
            if (bl == null) throw new Exception("Aucun bon de livraison désigné.");
            if (pngBytes == null || pngBytes.Length == 0) throw new Exception("Signature vide.");
            FichierRef f = ImportFileBytes("signature-" + bl.Numero + ".png", pngBytes, "", "photo");
            bl.SignatureFileId = f.Id;
            Audit("bl.signature", "bl", bl.Id, "Signature de remise enregistrée sur " + bl.Numero + ".");
            Save();
        }

        // ---------------- tournees ----------------

        public static Tournee SaveTournee(Tournee tr)
        {
            EnsureCan("delivery.write");
            if (tr == null || string.IsNullOrEmpty(tr.Nom)) throw new Exception("Nom de la tournée requis.");
            if (string.IsNullOrEmpty(tr.Id)) tr.Id = NewId();
            if (!Data.Tournees.Contains(tr)) Data.Tournees.Add(tr);
            tr.Arrets.Sort(delegate(Arret a, Arret b) { return a.Ordre.CompareTo(b.Ordre); });
            Audit("tournee.save", "tournee", tr.Id, "Tournée \"" + tr.Nom + "\" enregistrée (" +
                tr.Arrets.Count + " arrêt(s)).");
            Save();
            return tr;
        }

        // Bons a livrer aujourd'hui par tournée (feuille de route).
        public static List<BonLivraison> BonsForTournee(string tourneeId, DateTime day)
        {
            string d = day.ToString("yyyy-MM-dd");
            return Data.Bons.Where(b => b.TourneeId == tourneeId && !b.Livre && b.Date == d).ToList();
        }

        public static List<BonLivraison> UndeliveredBons()
        {
            return Data.Bons.Where(b => !b.Livre).OrderBy(b => b.Date).ToList();
        }

        // BL non factures d'un client.
        public static List<BonLivraison> UnbilledBons(string clientId)
        {
            return Data.Bons.Where(b => b.ClientId == clientId && string.IsNullOrEmpty(b.FactureId) &&
                b.Livre).OrderBy(b => b.Date).ToList();
        }
    }
}
