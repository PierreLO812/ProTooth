// Établi — AGPL-3.0
// Travaux (M3) : creation, lignes, prix figes, transitions de statut
// verifiees, refait lie, annulation motivee, retention MDR, saisie rapide.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Etabli
{
    public static partial class Store
    {
        // Ordre legal des statuts d'avancement.
        public static readonly string[] WorkFlowOrder =
            new string[] { "recu", "planifie", "en_cours", "controle", "pret", "livre", "facture" };

        // Transitions autorisees. livre -> en_cours est interdit (refait),
        // controle -> en_cours permis (retouche apres controle).
        public static bool WorkCanTransition(string from, string to)
        {
            if (from == "annule" || from == "facture") return false;
            if (to == "annule")
                return from == "recu" || from == "planifie" || from == "en_cours" || from == "controle";
            if (to == "en_cours" && from == "livre") return false;
            int cur = Array.IndexOf(WorkFlowOrder, from);
            int next = Array.IndexOf(WorkFlowOrder, to);
            if (cur < 0 || next < 0) return false;
            // en avant d'un cran, ou retour controle -> en_cours uniquement
            if (next == cur + 1) return true;
            if (from == "controle" && to == "en_cours") return true;
            return false;
        }

        // Prix HT d'un produit pour un client : tarif client > catalogue.
        public static long PriceFor(string clientId, string produitId)
        {
            TarifClient t = Data.TarifsClient.FirstOrDefault(x =>
                x.ClientId == clientId && x.ProduitId == produitId);
            if (t != null) return t.PrixHtCents;
            Produit p = GetProduit(produitId);
            return p != null ? p.PrixHtCents : 0;
        }

        // Date de livraison promise par defaut : reception + duree du produit
        // le plus long de la commande, hors dimanches et jours feries.
        public static string DefaultDueDate(List<string> produitIds, DateTime reception)
        {
            int hours = 48;
            foreach (string pid in produitIds)
            {
                Produit p = GetProduit(pid);
                if (p != null && p.DureeStdHeures > hours) hours = p.DureeStdHeures;
            }
            int days = Math.Max(1, (int)Math.Ceiling(hours / 24.0));
            DateTime due = Holidays.AddWorkingDays(reception, days);
            return due.ToString("yyyy-MM-dd");
        }

        // Compte le nombre de dents FDI distinctes (11..48, 51..85, separateurs , ; espace, plages 36-38).
        public static int ParseToothCount(string dents)
        {
            if (string.IsNullOrEmpty(dents)) return 0;
            HashSet<int> teeth = new HashSet<int>();
            string[] tokens = dents.Split(new char[] { ',', ';', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in tokens)
            {
                string tok = raw.Trim();
                if (tok.Length == 0) continue;
                int dash = tok.IndexOf('-');
                if (dash > 0 && dash < tok.Length - 1)
                {
                    int a, b;
                    if (int.TryParse(tok.Substring(0, dash), System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture, out a) &&
                        int.TryParse(tok.Substring(dash + 1), System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture, out b) &&
                        QuickEntry.IsValidToothNum(a) && QuickEntry.IsValidToothNum(b) &&
                        a / 10 == b / 10)
                    {
                        int lo = Math.Min(a, b);
                        int hi = Math.Max(a, b);
                        for (int n = lo; n <= hi; n++)
                        {
                            if (QuickEntry.IsValidToothNum(n)) teeth.Add(n);
                        }
                    }
                    continue;
                }
                int single;
                if (int.TryParse(tok, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out single) &&
                    QuickEntry.IsValidToothNum(single))
                {
                    teeth.Add(single);
                }
            }
            return teeth.Count;
        }

        private static void ApplyPerToothQuantity(LigneTravail l, Produit prod)
        {
            if (l == null) return;
            if (prod != null && prod.UnitePar == "dent")
            {
                int tc = ParseToothCount(l.Dents);
                if (l.Quantite <= 1 && tc > 1) l.Quantite = tc;
                else if (l.Quantite < 1) l.Quantite = tc > 0 ? tc : 1;
            }
            else if (l.Quantite < 1)
            {
                l.Quantite = 1;
            }
        }

        // Creation d'un travail. Les lignes figent le prix a cet instant.
        public static Travail CreateWork(string clientId, string patientId, string prescripteurId,
            List<LigneTravail> lignes, DateTime reception, string instructions, string origine)
        {
            EnsureCan("work.create");
            Client c = GetClient(clientId);
            if (c == null) throw new Exception("Client inconnu : sélectionnez un cabinet.");
            if (lignes == null || lignes.Count == 0) throw new Exception("Un travail doit contenir au moins une ligne.");
            Patient p = GetPatient(patientId);
            if (p == null) throw new Exception("Patient inconnu.");

            Travail t = new Travail();
            t.Id = NewId();
            t.Numero = NextNumber("TR");
            t.ClientId = clientId;
            t.PatientId = patientId;
            t.PrescripteurId = prescripteurId ?? "";
            t.Statut = "recu";
            t.DateReception = reception.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            t.Instructions = instructions ?? "";
            t.Origine = string.IsNullOrEmpty(origine) ? "manuel" : origine;
            t.CreatedBy = CurrentUser != null ? CurrentUser.Id : "";
            t.CreatedAt = NowISO();

            List<string> pids = new List<string>();
            foreach (LigneTravail l in lignes)
            {
                if (string.IsNullOrEmpty(l.ProduitId) && string.IsNullOrEmpty(l.Designation))
                    throw new Exception("Ligne sans produit ni désignation.");
                l.Id = NewId();
                l.TravailId = t.Id;
                if (!string.IsNullOrEmpty(l.ProduitId))
                {
                    Produit prod = GetProduit(l.ProduitId);
                    if (prod == null) throw new Exception("Produit inconnu dans une ligne.");
                    // prix fige : tarif client > catalogue
                    l.PrixHtCents = l.PrixHtCents > 0 ? l.PrixHtCents : PriceFor(clientId, l.ProduitId);
                    l.TvaBp = prod.TvaBp;
                    l.RegimeTva = prod.RegimeTva;
                    l.MentionTva = prod.MentionTva;
                    if (string.IsNullOrEmpty(l.Designation)) l.Designation = prod.Libelle;
                    ApplyPerToothQuantity(l, prod);
                    pids.Add(l.ProduitId);
                }
                else
                {
                    // ligne libre "a qualifier" : aucun prix repris du paquet
                    if (l.PrixHtCents != 0)
                        throw new Exception("Une ligne libre doit être qualifiée avant d'être payante (aucun prix repris).");
                    ApplyPerToothQuantity(l, null);
                }
                Data.Lignes.Add(l);
            }
            t.DateLivraisonPromise = DefaultDueDate(pids, reception);
            Data.Travaux.Add(t);
            Audit("work.create", "travail", t.Id, "Travail " + t.Numero + " créé pour " + c.Nom +
                " (" + lignes.Count + " ligne(s), livraison promise le " + t.DateLivraisonPromise + ").");
            Save();
            return t;
        }

        // Refait : nouveau travail lie au precedent, cause obligatoire,
        // lignes copiees, nouveau numero.
        public static Travail CreateRefait(string sourceId, string cause)
        {
            EnsureCan("work.create");
            Travail src = GetTravail(sourceId);
            if (src == null) throw new Exception("Travail source introuvable.");
            if (string.IsNullOrEmpty(cause) || cause.Trim().Length < 3)
                throw new Exception("La cause du refait est obligatoire (3 caractères minimum).");
            List<LigneTravail> lignes = new List<LigneTravail>();
            foreach (LigneTravail l in LinesFor(sourceId))
            {
                LigneTravail copy = new LigneTravail();
                copy.ProduitId = l.ProduitId;
                copy.Designation = l.Designation;
                copy.Dents = l.Dents;
                copy.Teinte = l.Teinte;
                copy.Materiau = l.Materiau;
                copy.Quantite = l.Quantite;
                copy.PrixHtCents = 0;                 // prix fige a la creation du refait
                copy.RegimeTva = l.RegimeTva;
                copy.Notes = l.Notes;
                lignes.Add(copy);
            }
            Travail t = new Travail();
            t.Id = NewId();
            t.Numero = NextNumber("TR");
            t.ClientId = src.ClientId;
            t.PatientId = src.PatientId;
            t.PrescripteurId = src.PrescripteurId;
            t.Statut = "recu";
            t.DateReception = Clock.Today();
            t.RefaitDe = src.Id;
            t.CauseRefait = cause.Trim();
            t.Instructions = src.Instructions;
            t.Origine = "manuel";
            t.CreatedBy = CurrentUser != null ? CurrentUser.Id : "";
            t.CreatedAt = NowISO();
            List<string> pids = new List<string>();
            foreach (LigneTravail l in lignes)
            {
                l.Id = NewId();
                l.TravailId = t.Id;
                if (!string.IsNullOrEmpty(l.ProduitId))
                {
                    Produit prod = GetProduit(l.ProduitId);
                    l.PrixHtCents = PriceFor(t.ClientId, l.ProduitId);
                    if (prod != null)
                    {
                        l.TvaBp = prod.TvaBp;
                        l.RegimeTva = prod.RegimeTva;
                        l.MentionTva = prod.MentionTva;
                    }
                    pids.Add(l.ProduitId);
                }
                Data.Lignes.Add(l);
            }
            t.DateLivraisonPromise = DefaultDueDate(pids, Clock.Now());
            Data.Travaux.Add(t);
            Audit("work.refait", "travail", t.Id, "Refait " + t.Numero + " de " + src.Numero +
                ". Cause : " + cause.Trim());
            Save();
            return t;
        }

        // Transition de statut avec controle du dossier MDR a la livraison.
        // 'forceMotif' : le gerant peut forcer une livraison sans dossier
        // complet (audite, signale en rouge sur Aujourd'hui).
        public static void SetWorkStatus(string travailId, string to, string forceMotif)
        {
            EnsureCan("work.status");
            Travail t = GetTravail(travailId);
            if (t == null) throw new Exception("Travail introuvable.");
            // le technicien fait avancer le travail jusqu'au controle ; les
            // etapes au-dela (pret, livre, facture) relevent du secretaire
            // ou du gerant (spec §6 : work.status "(jusqu'a controle)").
            if (CurrentUser.Role == "technicien" &&
                (to == "pret" || to == "livre" || to == "facture"))
            {
                throw new Exception("Votre rôle (technicien) ne permet pas d'avancer le travail au-delà du contrôle ; " +
                    "la finalisation et la livraison relèvent du secrétariat ou du gérant.");
            }
            if (t.ArchiveAnnee != 0) throw new Exception("Travail archivé : lecture seule.");
            string from = t.Statut;
            if (from == "facture") throw new Exception("Travail facturé : il n'est plus modifiable.");
            if (from == to) return;
            if (!WorkCanTransition(from, to))
                throw new Exception("Transition interdite : " + from + " vers " + to + "." +
                    (from == "livre" ? " Créez un refait (RefaitDe + cause)." : ""));

            if (to == "livre")
            {
                string mdr = MdrCompletion(t);
                if (mdr != null)
                {
                    if (string.IsNullOrEmpty(forceMotif))
                        throw new Exception("Dossier MDR incomplet : " + mdr +
                            ". La livraison exige la déclaration de conformité (ou forçage gérant motivé).");
                    EnsureCan("settings.write");     // forçage : gérant seul
                }
                t.DateLivraisonReelle = Clock.Today();
            }
            if (to == "annule")
            {
                if (string.IsNullOrEmpty(forceMotif) || forceMotif.Trim().Length < 3)
                    throw new Exception("Motif d'annulation obligatoire (3 caractères minimum).");
            }
            t.Statut = to;
            string detail = "Travail " + t.Numero + " : " + from + " -> " + to + ".";
            if (to == "livre" && !string.IsNullOrEmpty(forceMotif)) detail += " Forçage gérant : " + forceMotif;
            if (to == "annule") detail += " Motif : " + forceMotif;
            Audit("work.status", "travail", t.Id, detail);
            PushUndo(new UndoEntry
            {
                Kind = "work.status",
                TravailId = t.Id,
                FromStatus = from,
                ToStatus = to
            });
            Save();
        }

        // Annulation d'un travail recu/planifie/en_cours/controle.
        public static void CancelWork(string travailId, string motif)
        {
            EnsureCan("work.cancel");
            SetWorkStatus(travailId, "annule", motif);
        }

        // Indicateur essayage independant (aller-retour cabinet).
        public static void SetEssayage(string travailId, bool enEssayage, string dateEssayage)
        {
            EnsureCan("work.edit");
            Travail t = GetTravail(travailId);
            if (t == null) throw new Exception("Travail introuvable.");
            if (t.Statut == "facture" || t.ArchiveAnnee != 0)
                throw new Exception("Travail verrouillé : essayage non modifiable.");
            bool was = t.EnEssayage;
            t.EnEssayage = enEssayage;
            t.DateEssayage = enEssayage ? (dateEssayage ?? Clock.Today()) : "";
            Audit("work.essayage", "travail", t.Id, "Travail " + t.Numero + " : essayage " +
                (enEssayage ? "prévu le " + t.DateEssayage : "terminé") + ".");
            PushUndo(new UndoEntry { Kind = "work.essayage", TravailId = t.Id, FromBool = was, ToBool = enEssayage });
            Save();
        }

        // Ajout d'une ligne a un travail non livre.
        public static LigneTravail AddLine(string travailId, LigneTravail ligne)
        {
            EnsureCan("work.edit");
            Travail t = GetTravail(travailId);
            if (t == null) throw new Exception("Travail introuvable.");
            if (t.Statut == "livre" || t.Statut == "facture" || t.ArchiveAnnee != 0)
                throw new Exception("Lignes modifiables uniquement avant la livraison.");
            if (string.IsNullOrEmpty(ligne.ProduitId) && string.IsNullOrEmpty(ligne.Designation))
                throw new Exception("Produit ou désignation requis.");
            ligne.Id = NewId();
            ligne.TravailId = travailId;
            if (!string.IsNullOrEmpty(ligne.ProduitId))
            {
                Produit prod = GetProduit(ligne.ProduitId);
                if (prod == null) throw new Exception("Produit inconnu.");
                ligne.PrixHtCents = PriceFor(t.ClientId, ligne.ProduitId);
                ligne.TvaBp = prod.TvaBp;
                ligne.RegimeTva = prod.RegimeTva;
                ligne.MentionTva = prod.MentionTva;
                if (string.IsNullOrEmpty(ligne.Designation)) ligne.Designation = prod.Libelle;
                ApplyPerToothQuantity(ligne, prod);
            }
            else
            {
                ApplyPerToothQuantity(ligne, null);
            }
            Data.Lignes.Add(ligne);
            Audit("work.line.add", "ligne", ligne.Id, "Ligne ajoutée au travail " + t.Numero + " : " +
                (ligne.Designation != null && ligne.Designation.Length > 0 ? ligne.Designation : ligne.ProduitId) +
                (ligne.Dents.Length > 0 ? " (" + ligne.Dents + ")" : "") + ".");
            Save();
            return ligne;
        }

        public static void RemoveLine(LigneTravail ligne)
        {
            EnsureCan("work.edit");
            Travail t = GetTravail(ligne.TravailId);
            if (t == null) throw new Exception("Travail introuvable.");
            if (t.Statut == "livre" || t.Statut == "facture" || t.ArchiveAnnee != 0)
                throw new Exception("Lignes modifiables uniquement avant la livraison.");
            Data.Lignes.Remove(ligne);
            foreach (Tache tache in Data.Taches.Where(x => x.LigneId == ligne.Id).ToList()) Data.Taches.Remove(tache);
            Audit("work.line.remove", "ligne", ligne.Id, "Ligne retirée du travail " + t.Numero + ".");
            Save();
        }

        // Prix d'une ligne figes a la creation ; modification interdite apres
        // facturation (invariant). Editable tant que non livre.
        public static void EditLine(LigneTravail ligne, string dents, string teinte, string materiau,
            int quantite, string notes)
        {
            EnsureCan("work.edit");
            Travail t = GetTravail(ligne.TravailId);
            if (t == null) throw new Exception("Travail introuvable.");
            if (t.Statut == "livre" || t.Statut == "facture" || t.ArchiveAnnee != 0)
                throw new Exception("Ligne modifiable uniquement avant la livraison.");
            ligne.Dents = dents ?? "";
            ligne.Teinte = teinte ?? "";
            ligne.Materiau = materiau ?? "";
            if (quantite < 1) throw new Exception("Quantité invalide (1 minimum).");
            ligne.Quantite = quantite;
            ligne.Notes = notes ?? "";
            Audit("work.line.edit", "ligne", ligne.Id, "Ligne modifiée sur le travail " + t.Numero + ".");
            Save();
        }

        public static void SaveWorkNotes(string travailId, string notes)
        {
            EnsureCan("work.edit");
            Travail t = GetTravail(travailId);
            if (t == null) throw new Exception("Travail introuvable.");
            t.Notes = notes ?? "";
            Audit("work.notes", "travail", t.Id, "Notes du travail " + t.Numero + " mises à jour.");
            Save();
        }

        public static void SaveWorkInstructions(string travailId, string instructions)
        {
            EnsureCan("work.edit");
            Travail t = GetTravail(travailId);
            if (t == null) throw new Exception("Travail introuvable.");
            t.Instructions = instructions ?? "";
            Audit("work.instructions", "travail", t.Id, "Instructions du travail " + t.Numero + " mises à jour.");
            Save();
        }

        public static void SetDueDate(string travailId, string date)
        {
            EnsureCan("work.edit");
            Travail t = GetTravail(travailId);
            if (t == null) throw new Exception("Travail introuvable.");
            DateTime d;
            if (!DateTime.TryParse(date, out d)) throw new Exception("Date illisible : " + date);
            if (!Holidays.IsWorkingDay(d))
                Alert("Attention : la date promise (" + d.ToString("dd/MM/yyyy") + ") tombe un jour non ouvré.");
            t.DateLivraisonPromise = d.ToString("yyyy-MM-dd");
            Audit("work.duedate", "travail", t.Id, "Livraison promise du travail " + t.Numero +
                " fixée au " + d.ToString("dd/MM/yyyy") + ".");
            Save();
        }

        // ---------------- retention MDR (invariant 8) ----------------

        // Le dossier MDR d'un travail livre est conservé 10 ans (15 ans si
        // produit implantable) a partir de la date de livraison.
        public static int RetentionYears(Travail t)
        {
            foreach (LigneTravail l in LinesFor(t.Id))
            {
                Produit p = GetProduit(l.ProduitId);
                if (p != null && p.DispositifSurMesure)
                {
                    if (p.Implantable) return Math.Max(15, Data.Settings.ConservationAnsDefaut);
                }
            }
            return Math.Max(10, Data.Settings.ConservationAnsDefaut);
        }

        public static DateTime RetentionUntil(Travail t)
        {
            DateTime delivered;
            if (!DateTime.TryParse(t.DateLivraisonReelle, out delivered))
            {
                if (!DateTime.TryParse(t.DateLivraisonPromise, out delivered)) delivered = Clock.Now();
            }
            return delivered.AddYears(RetentionYears(t));
        }

        public static bool WorkRetentionExpired(Travail t)
        {
            // jamais livré / annulé : pas de conservation MDR
            if (string.IsNullOrEmpty(t.DateLivraisonReelle) && t.Statut != "livre" && t.Statut != "facture")
                return true;
            return Clock.Now() >= RetentionUntil(t);
        }

        // ---------------- annulation (1 niveau, auditee) ----------------

        public class UndoEntry
        {
            public string Kind;             // work.status | work.essayage | tache
            public string TravailId;
            public string TacheId;
            public string FromStatus;
            public string ToStatus;
            public bool FromBool;
            public bool ToBool;
        }

        private static UndoEntry _lastUndo;

        public static void PushUndo(UndoEntry e)
        {
            _lastUndo = e;
        }

        public static bool CanUndo() { return _lastUndo != null; }

        public static string UndoDescription()
        {
            if (_lastUndo == null) return null;
            if (_lastUndo.Kind == "work.status")
                return "annuler le changement de statut du travail " +
                    (GetTravail(_lastUndo.TravailId) != null ? GetTravail(_lastUndo.TravailId).Numero : "?") +
                    " (" + _lastUndo.ToStatus + " -> " + _lastUndo.FromStatus + ")";
            if (_lastUndo.Kind == "work.essayage")
                return "annuler le changement d'essayage du travail " +
                    (GetTravail(_lastUndo.TravailId) != null ? GetTravail(_lastUndo.TravailId).Numero : "?");
            if (_lastUndo.Kind == "tache")
                return "annuler le changement de statut de la tâche";
            return "annuler la dernière action";
        }

        // Ctrl+Z : annule le dernier changement de statut ou de tâche
        // (1 niveau, jamais au-dela, toujours audité).
        public static void Undo()
        {
            EnsureCan("work.status");
            if (_lastUndo == null) throw new Exception("Rien à annuler.");
            UndoEntry e = _lastUndo;
            if (e.Kind == "work.status")
            {
                Travail t = GetTravail(e.TravailId);
                if (t == null) throw new Exception("Travail introuvable.");
                if (t.Statut != e.ToStatus) throw new Exception("Le travail a changé depuis : annulation refusée.");
                // le retour arriere est exactement le statut precedent ; le
                // graphe des transitions ne regit que les changements directs,
                // l'annulation est auditee comme toute action
                t.Statut = e.FromStatus;
                if (e.FromStatus != "livre") t.DateLivraisonReelle = "";
                Audit("work.status.undo", "travail", t.Id,
                    "Annulation (Ctrl+Z) : travail " + t.Numero + " : " + e.ToStatus + " -> " + e.FromStatus + ".");
            }
            else if (e.Kind == "work.essayage")
            {
                Travail t = GetTravail(e.TravailId);
                if (t == null) throw new Exception("Travail introuvable.");
                t.EnEssayage = e.FromBool;
                Audit("work.essayage.undo", "travail", t.Id, "Annulation (Ctrl+Z) : essayage du travail " + t.Numero + ".");
            }
            else if (e.Kind == "tache")
            {
                Tache tache = Data.Taches.FirstOrDefault(x => x.Id == e.TacheId);
                if (tache == null) throw new Exception("Tâche introuvable.");
                tache.Statut = e.FromStatus;
                Audit("tache.status.undo", "tache", tache.Id, "Annulation (Ctrl+Z) : tâche \"" +
                    tache.Libelle + "\" : " + e.ToStatus + " -> " + e.FromStatus + ".");
            }
            _lastUndo = null;
            Save();
        }

        // ---------------- ecarts / alertes calculees ----------------

        public static List<Travail> LateWorks()
        {
            string today = Clock.Today();
            return Data.Travaux.Where(t => t.ArchiveAnnee == 0 &&
                t.Statut != "livre" && t.Statut != "facture" && t.Statut != "annule" &&
                string.Compare(t.DateLivraisonPromise, today) < 0).ToList();
        }

        public static List<Travail> DueWorks(DateTime day)
        {
            string d = day.ToString("yyyy-MM-dd");
            return Data.Travaux.Where(t => t.ArchiveAnnee == 0 && t.Statut != "livre" &&
                t.Statut != "facture" && t.Statut != "annule" && t.DateLivraisonPromise == d).ToList();
        }

        // Travaux sans aucune tache planifiee.
        public static List<Travail> UnplannedWorks()
        {
            HashSet<string> planned = new HashSet<string>();
            foreach (Tache t in Data.Taches) planned.Add(t.TravailId);
            return Data.Travaux.Where(t => t.ArchiveAnnee == 0 &&
                (t.Statut == "recu" || t.Statut == "planifie" || t.Statut == "en_cours") &&
                !planned.Contains(t.Id)).ToList();
        }

        // Travaux livres sans dossier MDR complet (forçage gérant) : signalés.
        public static List<Travail> IncompleteMdrWorks()
        {
            List<Travail> res = new List<Travail>();
            foreach (Travail t in Data.Travaux)
            {
                if (t.ArchiveAnnee != 0) continue;
                if (t.Statut == "livre" || t.Statut == "facture")
                {
                    if (HasSurMesure(t) && LatestDeclaration(t.Id) == null) res.Add(t);
                }
            }
            return res;
        }

        public static bool HasSurMesure(Travail t)
        {
            foreach (LigneTravail l in LinesFor(t.Id))
            {
                Produit p = GetProduit(l.ProduitId);
                if (p != null && p.DispositifSurMesure) return true;
            }
            return false;
        }
    }
}
