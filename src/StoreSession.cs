// Établi — AGPL-3.0
// Store (partiel) : operations de session — connexion (compteur d'echecs,
// delai progressif), espace de travail par utilisateur, drapeau urgent,
// quarantaine de lot. La connexion ne passe pas par EnsureCan (exception
// listee : demarrage/connexion, comme autorise par la spec §6).
using System;
using System.Collections.Generic;
using System.IO;

namespace Etabli
{
    public static partial class Store
    {
        // Connexion : verrouillage progressif apres 5 echecs, remise a zero
        // en cas de succes. Retourne l'utilisateur connecte ou lève une
        // exception claire en francais.
        public static User Login(string login, string password)
        {
            User u = FindUser(login);
            if (u == null) throw new Exception("Utilisateur inconnu.");
            if (!u.Actif) throw new Exception("Compte désactivé.");
            if (u.FailedCount >= 5)
            {
                int wait = Auth.ThrottleSeconds(u.FailedCount);
                DateTime last = DateTime.MinValue;
                if (u.LastFailAt.Length > 0)
                {
                    DateTime parsed;
                    if (DateTime.TryParseExact(u.LastFailAt, "yyyy-MM-ddTHH:mm:ssZ",
                        System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.AssumeUniversal, out parsed))
                        last = parsed.ToLocalTime();
                }
                if (last != DateTime.MinValue && DateTime.Now < last.AddSeconds(wait))
                {
                    int left = (int)(last.AddSeconds(wait) - DateTime.Now).TotalSeconds + 1;
                    throw new Exception("Compte temporairement verrouillé : réessayez dans " +
                        (left >= 60 ? (left / 60) + " min" : left + " s") + ".");
                }
            }
            bool canPersistAuth = !LicenseState.ClockAhead && !WritesBlocked && !UnreadableContainer && !NasLock.HasActiveOtherWriter();
            if (!CheckPassword(password, u.PasswordHash))
            {
                int fails = u.FailedCount + 1;
                if (canPersistAuth)
                {
                    u.FailedCount = Math.Min(fails, 20);
                    u.LastFailAt = NowISO();
                    Audit("auth.fail", "user", u.Id, "Échec de connexion (" + u.FailedCount + ").");
                    using (SystemWrite("auth.fail")) Save();
                }
                if (fails >= 5)
                {
                    int wait = Auth.ThrottleSeconds(fails);
                    throw new Exception("Mot de passe incorrect. Compte verrouillé : réessayez dans " +
                        (wait >= 60 ? (wait / 60) + " min" : wait + " s") + ".");
                }
                throw new Exception("Mot de passe incorrect.");
            }
            CurrentUser = u;
            if (canPersistAuth)
            {
                if (u.FailedCount > 0)
                {
                    u.FailedCount = 0;
                    u.LastFailAt = "";
                }
                Audit("auth.login", "user", u.Id, "Connexion de " + u.DisplayName + ".");
                using (SystemWrite("auth.login")) Save();
            }
            return u;
        }

        public static void Logout()
        {
            if (CurrentUser != null && !LicenseState.ClockAhead && !WritesBlocked && !UnreadableContainer && !NasLock.HasActiveOtherWriter())
            {
                Audit("auth.logout", "user", CurrentUser.Id, "Déconnexion de " + CurrentUser.DisplayName + ".");
            }
            CurrentUser = null;
        }

        // Espace de travail (onglets ouverts, onglet detache) par
        // utilisateur : etat d'interface, pas de donnee metier.
        // Autorise en lecture seule de licence (M6 : fermeture sans erreur).
        public static void SetWorkspace(string userId, List<string> openTabs, string detached)
        {
            if (LicenseState.ClockAhead)
                throw new ReadOnlyException(!string.IsNullOrEmpty(LicenseState.ClockAheadMessage)
                    ? LicenseState.ClockAheadMessage
                    : "Horloge système en avance : écriture refusée.");
            if (WritesBlocked || UnreadableContainer)
                EnsureWritable("enregistrement de l'espace de travail");
            WorkspaceState ws = null;
            foreach (WorkspaceState w in Data.Workspaces)
            {
                if (w.UserId == userId) { ws = w; break; }
            }
            if (ws == null)
            {
                ws = new WorkspaceState();
                ws.UserId = userId;
                Data.Workspaces.Add(ws);
            }
            ws.OpenTabs = openTabs != null ? new List<string>(openTabs) : new List<string>();
            ws.Detached = detached ?? "";
            using (SystemWrite("workspace.save")) Save();
        }

        public static WorkspaceState GetWorkspace(string userId)
        {
            foreach (WorkspaceState w in Data.Workspaces)
            {
                if (w.UserId == userId) return w;
            }
            return null;
        }

        // Drapeau urgent (saisie rapide "!").
        public static void SetWorkUrgent(string travailId, bool urgent)
        {
            EnsureCan("work.edit");
            Travail t = GetTravail(travailId);
            if (t == null) throw new Exception("Travail introuvable.");
            if (t.Urgent == urgent) return;
            t.Urgent = urgent;
            Audit(urgent ? "work.urgent.on" : "work.urgent.off", "travail", t.Id,
                "Travail " + t.Numero + (urgent ? " marqué urgent." : " n'est plus marqué urgent."));
            Save();
        }

        // Mise en quarantaine d'un lot (gerant) : refuse a l'utilisation
        // comme un lot rappele, sans enregistrer de rappel.
        public static void QuarantineLot(string lotId, bool quarantaine, string motif)
        {
            EnsureCan("lots.recall");
            Lot l = GetLot(lotId);
            if (l == null) throw new Exception("Lot introuvable.");
            if (quarantaine && string.IsNullOrEmpty(motif)) throw new Exception("Motif obligatoire.");
            l.Statut = quarantaine ? "quarantaine" : "ok";
            l.MotifRappel = quarantaine ? motif : "";
            l.DateRappel = quarantaine ? Clock.Today() : "";
            Audit(quarantaine ? "stock.lot.quarantine" : "stock.lot.release", "lot", l.Id,
                "Lot " + l.Numero + (quarantaine ? " mis en quarantaine : " + motif : " remis en service.") );
            Save();
        }
    }
}
