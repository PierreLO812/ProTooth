// Établi — AGPL-3.0
// Production et planning (M5) : taches generees depuis les modeles d'etapes,
// chronometrage, file de l'operateur, sous-traitance, controle qualite,
// charge par poste/operateur, alertes de surcharge et de retard previsionnel.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Etabli
{
    public static partial class Store
    {
        public static readonly string[] Postes =
            new string[] { "cao", "usinage", "impression", "ceramique", "finition", "controle", "expedition" };

        // Genere les taches d'un travail a partir des modeles d'etapes des
        // produits de ses lignes (un jeu par ligne, sans doublon de libelle).
        public static List<Tache> GenerateTasks(string travailId)
        {
            EnsureCan("prod.plan");
            Travail t = GetTravail(travailId);
            if (t == null) throw new Exception("Travail introuvable.");
            List<Tache> created = new List<Tache>();
            int ordre = TasksFor(travailId).Count;
            foreach (LigneTravail l in LinesFor(travailId))
            {
                if (string.IsNullOrEmpty(l.ProduitId)) continue;
                foreach (ModeleEtape m in EtapesFor(l.ProduitId))
                {
                    bool exists = Data.Taches.Any(x => x.TravailId == travailId && x.Libelle == m.Libelle);
                    if (exists) continue;
                    Tache tache = new Tache();
                    tache.Id = NewId();
                    tache.TravailId = travailId;
                    tache.LigneId = l.Id;
                    tache.ModeleEtapeId = m.Id;
                    tache.Libelle = m.Libelle;
                    tache.Poste = m.Poste;
                    tache.Statut = "a_faire";
                    tache.Ordre = ++ordre;
                    Data.Taches.Add(tache);
                    created.Add(tache);
                }
            }
            if (created.Count > 0)
            {
                Audit("prod.tasks", "travail", travailId, "Tâches générées pour " + t.Numero + " (" +
                    created.Count + " étape(s)).");
                Save();
            }
            return created;
        }

        // Prefill materiaux suggere par le kit (jamais applique sans
        // validation de l'operateur : renvoie la proposition).
        public static List<KitMateriau> SuggestedMaterials(string produitId)
        {
            Produit p = GetProduit(produitId);
            if (p == null || string.IsNullOrEmpty(p.KitId)) return new List<KitMateriau>();
            Kit k = Data.Kits.FirstOrDefault(x => x.Id == p.KitId);
            if (k == null) return new List<KitMateriau>();
            return k.Materiaux;
        }

        public static List<string> SuggestedEtapes(string produitId)
        {
            Produit p = GetProduit(produitId);
            if (p == null || string.IsNullOrEmpty(p.KitId)) return new List<string>();
            Kit k = Data.Kits.FirstOrDefault(x => x.Id == p.KitId);
            return k != null ? k.Etapes : new List<string>();
        }

        // Affecte une tache a un operateur (utilisateur technicien).
        public static void AssignTask(Tache tache, string operateurId)
        {
            EnsureCan("prod.plan");
            if (tache == null) throw new Exception("Aucune tâche désignée.");
            if (!string.IsNullOrEmpty(operateurId))
            {
                User u = Data.Users.FirstOrDefault(x => x.Id == operateurId && x.Actif);
                if (u == null) throw new Exception("Opérateur inconnu.");
                if (u.Role != "technicien" && u.Role != "gerant")
                    throw new Exception("Seuls les techniciens (ou le gérant) sont opérateurs.");
            }
            string old = tache.OperateurId;
            tache.OperateurId = operateurId ?? "";
            Audit("prod.assign", "tache", tache.Id, "Tâche \"" + tache.Libelle + "\" affectée" +
                (operateurId != null && operateurId.Length > 0 ?
                    " à " + Data.Users.First(x => x.Id == operateurId).DisplayName : " à personne") + ".");
            Save();
        }

        // Demarrage chronometre.
        public static void StartTask(Tache tache)
        {
            EnsureCan("prod.run");
            if (tache == null) throw new Exception("Aucune tâche désignée.");
            if (tache.Statut == "en_cours") return;
            if (tache.Statut == "fait") throw new Exception("Tâche déjà terminée.");
            tache.Statut = "en_cours";
            tache.DebutUtc = NowISO();
            tache.OperateurId = CurrentUser != null ? CurrentUser.Id : tache.OperateurId;
            Audit("prod.start", "tache", tache.Id, "Tâche \"" + tache.Libelle + "\" démarrée.");
            Save();
        }

        public static void FinishTask(Tache tache)
        {
            EnsureCan("prod.run");
            if (tache == null) throw new Exception("Aucune tâche désignée.");
            if (tache.Statut != "en_cours") throw new Exception("La tâche n'est pas démarrée.");
            tache.Statut = "fait";
            tache.FinUtc = NowISO();
            DateTime d;
            if (DateTime.TryParse(tache.DebutUtc, out d))
                tache.DureeSec = (long)(Clock.Now().ToUniversalTime() - d.ToUniversalTime()).TotalSeconds;
            Audit("prod.finish", "tache", tache.Id, "Tâche \"" + tache.Libelle + "\" terminée (" +
                (tache.DureeSec / 60) + " min).");
            PushUndo(new UndoEntry { Kind = "tache", TacheId = tache.Id, FromStatus = "en_cours", ToStatus = "fait" });
            Save();
        }

        // Confie une tache sous-traitable a un sous-traitant (nom, pays) :
        // alimente la declaration MDR.
        public static void SubcontractTask(Tache tache, string sousTraitant, string pays)
        {
            EnsureCan("prod.plan");
            if (tache == null) throw new Exception("Aucune tâche désignée.");
            ModeleEtape m = Data.ModelesEtape.FirstOrDefault(x => x.Id == tache.ModeleEtapeId);
            if ((m != null && !m.SousTraitable) &&
                !Data.Taches.Any(x => x.Id == tache.Id && x.SousTraitant.Length > 0))
            {
                // modele non sous-traitable : avertissement mais action
                // possible si le modele l'autorise explicitement
                throw new Exception("Cette étape n'est pas marquée sous-traitable dans le modèle.");
            }
            if (string.IsNullOrEmpty(sousTraitant) || sousTraitant.Trim().Length < 2)
                throw new Exception("Nom du sous-traitant requis.");
            tache.SousTraitant = sousTraitant.Trim();
            tache.SousTraitantPays = (pays ?? "").Trim();
            Audit("prod.subcontract", "tache", tache.Id, "Tâche \"" + tache.Libelle + "\" confiée à " +
                sousTraitant.Trim() + (pays != null && pays.Length > 0 ? " (" + pays.Trim() + ")" : "") + ".");
            Save();
        }

        // Controle qualite : resultat conforme/non_conforme/retouche.
        // Non conforme => retour en cours + incident propose.
        public static Incident QualityCheck(Tache tache, string resultat, string points, bool createIncident)
        {
            EnsureCan("prod.run");
            if (tache == null) throw new Exception("Aucune tâche de contrôle désignée.");
            if (tache.Poste != "controle") throw new Exception("Le contrôle qualité se fait sur une tâche de poste contrôle.");
            if (resultat != "conforme" && resultat != "non_conforme" && resultat != "retouche")
                throw new Exception("Résultat de contrôle inconnu : " + resultat);
            tache.ResultatControle = resultat;
            tache.Statut = "fait";
            tache.FinUtc = NowISO();
            Audit("prod.controle", "tache", tache.Id, "Contrôle de \"" + tache.Libelle + "\" : " + resultat +
                (points != null && points.Length > 0 ? " (" + points + ")" : "") + ".");
            Incident incident = null;
            if (resultat == "non_conforme")
            {
                Travail t = GetTravail(tache.TravailId);
                if (t != null && (t.Statut == "controle"))
                {
                    SetWorkStatus(t.Id, "en_cours", "");   // retouche
                }
                if (createIncident)
                {
                    incident = new Incident();
                    incident.Type = "non_conformite";
                    incident.TravailId = tache.TravailId;
                    incident.Description = "Non-conformité au contrôle de \"" + tache.Libelle + "\" du travail " +
                        (t != null ? t.Numero : "?") + (points != null && points.Length > 0 ? " : " + points : "");
                    SaveIncident(incident);
                }
            }
            Save();
            return incident;
        }

        // File de l'operateur connecte, triee par echeance.
        public static List<Tache> MyQueue()
        {
            if (CurrentUser == null) return new List<Tache>();
            List<Tache> list = Data.Taches.Where(x => x.OperateurId == CurrentUser.Id && x.Statut != "fait").ToList();
            list.Sort(delegate(Tache a, Tache b)
            {
                Travail ta = GetTravail(a.TravailId);
                Travail tb = GetTravail(b.TravailId);
                string da = ta != null ? ta.DateLivraisonPromise : "9999";
                string db = tb != null ? tb.DateLivraisonPromise : "9999";
                return string.Compare(da, db);
            });
            return list;
        }

        // Charge d'un operateur en minutes (taches non faites).
        public static long OperatorLoadMinutes(string operateurId)
        {
            long min = 0;
            foreach (Tache t in Data.Taches)
            {
                if (t.OperateurId != operateurId || t.Statut == "fait") continue;
                ModeleEtape m = Data.ModelesEtape.FirstOrDefault(x => x.Id == t.ModeleEtapeId);
                min += m != null ? m.DureeMin : 30;
            }
            return min;
        }

        // Surcharge : charge > capacite (8 h/j par defaut, modifiable).
        public static bool IsOverloaded(string operateurId, int capacityHoursPerDay)
        {
            return OperatorLoadMinutes(operateurId) > capacityHoursPerDay * 60L * 5;   // semaine de 5 jours
        }

        // Retard previsionnel : somme des durees restantes des taches d'un
        // travail > temps ouvrable avant la date promise.
        public static List<Travail> PredictedLateWorks()
        {
            List<Travail> res = new List<Travail>();
            foreach (Travail t in Data.Travaux)
            {
                if (t.ArchiveAnnee != 0) continue;
                if (t.Statut == "livre" || t.Statut == "facture" || t.Statut == "annule") continue;
                DateTime due;
                if (!DateTime.TryParse(t.DateLivraisonPromise, out due)) continue;
                if (due <= Clock.Now()) continue;
                long remainingMin = 0;
                foreach (Tache tache in TasksFor(t.Id))
                {
                    if (tache.Statut == "fait") continue;
                    ModeleEtape m = Data.ModelesEtape.FirstOrDefault(x => x.Id == tache.ModeleEtapeId);
                    remainingMin += m != null ? m.DureeMin : 30;
                }
                if (remainingMin == 0) continue;
                int workingHours = 8;
                double hoursLeft = (due - Clock.Now()).TotalHours;
                double capacity = hoursLeft * workingHours / 24.0;
                if (remainingMin > capacity * 60) res.Add(t);
            }
            return res;
        }

        // Kanban : travaux par statut avec filtres.
        public static List<Travail> KanbanWorks(string statut)
        {
            return Data.Travaux.Where(t => t.ArchiveAnnee == 0 && t.Statut == statut)
                .OrderBy(t => t.DateLivraisonPromise).ToList();
        }
    }
}
