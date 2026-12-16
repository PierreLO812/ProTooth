// Établi — AGPL-3.0
// Archives annuelles (M12) : cloture deprecant les travaux livres depuis
// plus de 12 mois (reglage) et factures vers archive-AAAA.etdb (meme
// conteneur chiffre, LECTURE SEULE), remplaces par un IndexTravail minimal
// dans le conteneur principal. Operation atomique : l'archive est ecrite et
// VERIFIEE avant tout retrait du principal.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Etabli
{
    public static partial class Store
    {
        public static string ArchivePath(int year)
        {
            return System.IO.Path.Combine(DataDir, "archive-" + year + ".etdb");
        }

        // Conteneur d'archive : meme structure, ouverte en lecture seule.
        public class ArchiveData
        {
            public int Version = Store.ContainerVersion;
            public int Annee;
            public List<Travail> Travaux = new List<Travail>();
            public List<LigneTravail> Lignes = new List<LigneTravail>();
            public List<Tache> Taches = new List<Tache>();
            public List<UtilisationLot> Utilisations = new List<UtilisationLot>();
            public List<Declaration> Declarations = new List<Declaration>();
            public List<FichierRef> Fichiers = new List<FichierRef>();
            public List<Client> Clients = new List<Client>();
            public List<Patient> Patients = new List<Patient>();
            public List<Materiau> Materiaux = new List<Materiau>();
            public List<Lot> Lots = new List<Lot>();
            public List<Produit> Produits = new List<Produit>();
        }

        // Charge une archive a la demande (cache memoire), lecture seule.
        // Cle = chemin complet : le cache ne survit pas a un changement de
        // dossier de donnees (l'archive relue est toujours celle du dossier
        // courant, jamais une archive homonyme d'un autre dossier).
        private static Dictionary<string, ArchiveData> _archiveCache =
            new Dictionary<string, ArchiveData>();

        internal static void ClearArchiveCache()
        {
            _archiveCache.Clear();
        }

        public static ArchiveData LoadArchive(int year)
        {
            string path = ArchivePath(year);
            ArchiveData ad;
            if (_archiveCache.TryGetValue(path, out ad)) return ad;
            if (!System.IO.File.Exists(path))
                throw new Exception("Archive " + System.IO.Path.GetFileName(path) + " introuvable.");
            byte[] boxed = System.IO.File.ReadAllBytes(path);
            byte[] plain;
            if (!AesBox.TryDecrypt(Vault.MasterKey, boxed, out plain))
                throw new Exception("Archive illisible (clé invalide ou fichier altéré).");
            JavaScriptSerializer json = new JavaScriptSerializer();
            json.MaxJsonLength = int.MaxValue;
            ad = json.Deserialize<ArchiveData>(Encoding.UTF8.GetString(plain));
            if (ad == null) throw new Exception("Archive illisible.");
            _archiveCache[path] = ad;
            return ad;
        }

        // Cloture annuelle (gerant). Retourne le nombre de travaux archives.
        // Atomicite : ecriture de l'archive, verification par relecture et
        // comptes, seulement ensuite retrait du conteneur principal. En cas
        // d'echec, rien n'a change.
        public static int RunAnnualArchive(int year, bool dryRun)
        {
            EnsureCan("archive.run");
            int months = Data.Settings.ArchiveApresMois > 0 ? Data.Settings.ArchiveApresMois : 12;
            DateTime cutoff = Clock.Now().AddMonths(-months);
            List<Travail> toArchive = Data.Travaux.Where(t =>
            {
                if (t.ArchiveAnnee != 0) return false;
                if (t.Statut != "facture" && t.Statut != "livre") return false;
                DateTime delivered;
                if (!DateTime.TryParse(t.DateLivraisonReelle, out delivered)) return false;
                return delivered < cutoff;
            }).ToList();
            if (toArchive.Count == 0) return 0;

            // archive existante ? on fusionne (clotures successives)
            ArchiveData ad;
            if (System.IO.File.Exists(ArchivePath(year)))
            {
                ad = LoadArchive(year);
                _archiveCache.Remove(ArchivePath(year));   // sera re-ecrite
            }
            else
            {
                ad = new ArchiveData();
                ad.Annee = year;
            }
            if (ad.Annee == 0) ad.Annee = year;

            List<string> archivedIds = new List<string>();
            foreach (Travail t in toArchive) archivedIds.Add(t.Id);
            foreach (Travail t in toArchive)
            {
                if (!ad.Travaux.Any(x => x.Id == t.Id)) ad.Travaux.Add(CloneForArchive(t));
                CopyRelated(ad, t.Id, archivedIds);
            }
            if (dryRun) return toArchive.Count;

            // 1. ecriture de l'archive (nouveaux conteneur chiffre)
            string json = FastJsonWriter.Serialize(ad);
            byte[] boxed = AesBox.Encrypt(Vault.MasterKey, Encoding.UTF8.GetBytes(json));
            AtomicWrite(ArchivePath(year), boxed);

            // 2. verification : relecture + comptes
            ArchiveData check = LoadArchive(year);
            foreach (Travail t in toArchive)
            {
                if (!check.Travaux.Any(x => x.Id == t.Id))
                    throw new Exception("Vérification d'archive échouée : travail " + t.Numero + " absent.");
            }

            // 3. seulement maintenant : retrait du principal + index minimal
            foreach (Travail t in toArchive)
            {
                IndexTravail ix = new IndexTravail();
                ix.TravailId = t.Id;
                ix.Numero = t.Numero;
                ix.ClientId = t.ClientId;
                Patient p = GetPatient(t.PatientId);
                ix.PatientCode = p != null ? p.Code : "";
                ix.DateLivraison = t.DateLivraisonReelle;
                ix.ArchiveAnnee = year;
                foreach (UtilisationLot u in Data.Utilisations.Where(x => x.TravailId == t.Id).ToList())
                    if (!ix.LotIds.Contains(u.LotId)) ix.LotIds.Add(u.LotId);
                foreach (Declaration d in Data.Declarations.Where(x => x.TravailId == t.Id).ToList())
                    ix.DeclarationVersions.Add(d.Numero);
                Data.IndexArchives.Add(ix);

                t.ArchiveAnnee = year;
                Data.Travaux.Remove(t);
                foreach (LigneTravail l in Data.Lignes.Where(x => x.TravailId == t.Id).ToList()) Data.Lignes.Remove(l);
                foreach (Tache tache in Data.Taches.Where(x => x.TravailId == t.Id).ToList()) Data.Taches.Remove(tache);
                foreach (UtilisationLot u in Data.Utilisations.Where(x => x.TravailId == t.Id).ToList()) Data.Utilisations.Remove(u);
                foreach (Declaration d in Data.Declarations.Where(x => x.TravailId == t.Id).ToList()) Data.Declarations.Remove(d);
                foreach (FichierRef f in Data.Fichiers.Where(x => x.TravailId == t.Id).ToList()) Data.Fichiers.Remove(f);
            }
            Audit("archive.run", "labo", "", "Clôture annuelle " + year + " : " + toArchive.Count +
                " travail(x) déplacé(s) vers archive-" + year + ".etdb (vérifiée par relecture).");
            Save();
            return toArchive.Count;
        }

        private static Travail CloneForArchive(Travail t)
        {
            // copie superficielle suffisante : les champs sont des valeurs
            Travail c = new Travail();
            c.Id = t.Id; c.Numero = t.Numero; c.ClientId = t.ClientId; c.PrescripteurId = t.PrescripteurId;
            c.PatientId = t.PatientId; c.Statut = t.Statut; c.EnEssayage = t.EnEssayage;
            c.RefaitDe = t.RefaitDe; c.CauseRefait = t.CauseRefait; c.DateReception = t.DateReception;
            c.DateEssayage = t.DateEssayage; c.DateLivraisonPromise = t.DateLivraisonPromise;
            c.DateLivraisonReelle = t.DateLivraisonReelle; c.Origine = t.Origine; c.PackageId = t.PackageId;
            c.ExternalRef = t.ExternalRef; c.Urgent = t.Urgent; c.Instructions = t.Instructions;
            c.Notes = t.Notes; c.CreatedBy = t.CreatedBy; c.CreatedAt = t.CreatedAt;
            c.ArchiveAnnee = t.ArchiveAnnee != 0 ? t.ArchiveAnnee : Clock.Now().Year;
            return c;
        }

        private static void CopyRelated(ArchiveData ad, string travailId, List<string> archivedIds)
        {
            foreach (LigneTravail l in Data.Lignes.Where(x => x.TravailId == travailId))
                if (!ad.Lignes.Any(x => x.Id == l.Id)) ad.Lignes.Add(l);
            foreach (Tache t in Data.Taches.Where(x => x.TravailId == travailId))
                if (!ad.Taches.Any(x => x.Id == t.Id)) ad.Taches.Add(t);
            foreach (UtilisationLot u in Data.Utilisations.Where(x => x.TravailId == travailId))
                if (!ad.Utilisations.Any(x => x.Id == u.Id)) ad.Utilisations.Add(u);
            foreach (Declaration d in Data.Declarations.Where(x => x.TravailId == travailId))
                if (!ad.Declarations.Any(x => x.Id == d.Id)) ad.Declarations.Add(d);
            foreach (FichierRef f in Data.Fichiers.Where(x => x.TravailId == travailId))
                if (!ad.Fichiers.Any(x => x.Id == f.Id)) ad.Fichiers.Add(f);
            // references : clients, patients, materiaux, lots, produits
            Travail t0 = Data.Travaux.FirstOrDefault(x => x.Id == travailId);
            if (t0 != null)
            {
                if (!string.IsNullOrEmpty(t0.ClientId) && !ad.Clients.Any(x => x.Id == t0.ClientId))
                {
                    Client c = GetClient(t0.ClientId);
                    if (c != null) ad.Clients.Add(c);
                }
                if (!string.IsNullOrEmpty(t0.PatientId) && !ad.Patients.Any(x => x.Id == t0.PatientId))
                {
                    Patient p = GetPatient(t0.PatientId);
                    if (p != null) ad.Patients.Add(p);
                }
                foreach (LigneTravail l in Data.Lignes.Where(x => x.TravailId == travailId))
                {
                    if (!string.IsNullOrEmpty(l.ProduitId) && !ad.Produits.Any(x => x.Id == l.ProduitId))
                    {
                        Produit pr = GetProduit(l.ProduitId);
                        if (pr != null) ad.Produits.Add(pr);
                    }
                }
                foreach (UtilisationLot u in Data.Utilisations.Where(x => x.TravailId == travailId))
                {
                    if (!ad.Lots.Any(x => x.Id == u.LotId))
                    {
                        Lot lot = GetLot(u.LotId);
                        if (lot != null) ad.Lots.Add(lot);
                        if (lot != null && !ad.Materiaux.Any(x => x.Id == lot.MateriauId))
                        {
                            Materiau m = GetMateriau(lot.MateriauId);
                            if (m != null) ad.Materiaux.Add(m);
                        }
                    }
                }
            }
        }

        // Consultation d'un travail archive (lecture seule).
        public static ArchiveData ArchiveOf(Travail t)
        {
            if (t.ArchiveAnnee == 0) throw new Exception("Travail non archivé.");
            return LoadArchive(t.ArchiveAnnee);
        }

        // Rappel de lot : retrouver les index d'archives est deja couvert par
        // RecallLot (IndexTravail.LotIds).

        // Purge MDR apres conservation (gerant, confirmation tapee, aucune
        // restauration). Ne touche jamais les factures.
        public static int PurgeExpiredWorkData()
        {
            EnsureCan("data.purge");
            List<Travail> expired = Data.Travaux.Where(WorkRetentionExpired).ToList();
            int count = 0;
            foreach (Travail t in expired)
            {
                foreach (FichierRef f in Data.Fichiers.Where(x => x.TravailId == t.Id).ToList())
                {
                    System.IO.File.Delete(FilePath(f));
                    Data.Fichiers.Remove(f);
                }
                foreach (LigneTravail l in Data.Lignes.Where(x => x.TravailId == t.Id).ToList()) Data.Lignes.Remove(l);
                foreach (Tache ta in Data.Taches.Where(x => x.TravailId == t.Id).ToList()) Data.Taches.Remove(ta);
                foreach (UtilisationLot u in Data.Utilisations.Where(x => x.TravailId == t.Id).ToList()) Data.Utilisations.Remove(u);
                foreach (Declaration d in Data.Declarations.Where(x => x.TravailId == t.Id).ToList()) Data.Declarations.Remove(d);
                Data.Travaux.Remove(t);
                count++;
            }
            if (count > 0)
            {
                Audit("data.purge", "labo", "", "Purge MDR : " + count +
                    " dossier(s) au-delà de la durée de conservation supprimé(s) (factures intactes).");
                Save();
            }
            return count;
        }
    }
}
