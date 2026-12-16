// Établi — AGPL-3.0
// Clients (cabinets), prescripteurs et patients (M2/M4). Jamais de NIR ;
// patient identifie par un code unique. Desactivation plutot que
// suppression des qu'un travail existe.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Etabli
{
    public static partial class Store
    {
        // ---------------- clients ----------------

        // Prochain code comptable auxiliaire client C00001... (stable, FEC CompAuxNum).
        public static string NextClientCode()
        {
            int max = 0;
            foreach (Client cl in Data.Clients)
            {
                if (cl.Code != null && cl.Code.Length > 1 && cl.Code[0] == 'C')
                {
                    int n;
                    if (int.TryParse(cl.Code.Substring(1), System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture, out n) && n > max)
                        max = n;
                }
            }
            return "C" + (max + 1).ToString("00000", System.Globalization.CultureInfo.InvariantCulture);
        }

        // Attribue un code C00001... aux clients charges depuis v1.0.0 qui n'en avaient pas.
        internal static void EnsureClientCodes()
        {
            if (Data == null || Data.Clients == null) return;
            foreach (Client cl in Data.Clients)
            {
                if (string.IsNullOrEmpty(cl.Code)) cl.Code = NextClientCode();
            }
        }

        public static Client SaveClient(Client c)
        {
            EnsureCan("clients.write");
            if (c == null) throw new Exception("Aucun client désigné.");
            c.Nom = (c.Nom ?? "").Trim();
            if (c.Nom.Length < 2) throw new Exception("Nom du cabinet requis (2 caractères minimum).");
            if (string.IsNullOrEmpty(c.Id))
            {
                if (DuplicateClient(c) != null)
                    throw new Exception("Un cabinet au nom proche existe déjà (voir doublons).");
                c.Id = NewId();
                if (string.IsNullOrEmpty(c.Code)) c.Code = NextClientCode();
                c.CreatedAt = NowISO();
                Data.Clients.Add(c);
                Audit("client.create", "client", c.Id, "Cabinet \"" + c.Nom + "\" créé.");
            }
            else
            {
                Client old = GetClient(c.Id);
                if (old == null) throw new Exception("Client inconnu.");
                if (string.IsNullOrEmpty(c.Code)) c.Code = !string.IsNullOrEmpty(old.Code) ? old.Code : NextClientCode();
                Audit("client.edit", "client", c.Id, "Cabinet \"" + c.Nom + "\" modifié.");
            }
            Save();
            return c;
        }

        // Doublons : meme nom normalise + meme code postal.
        public static Client DuplicateClient(Client c)
        {
            string norm = Normalize(c.Nom);
            foreach (Client x in Data.Clients)
            {
                if (c.Id != null && x.Id == c.Id) continue;
                if (Normalize(x.Nom) == norm && (c.CodePostal == "" || x.CodePostal == c.CodePostal)) return x;
            }
            return null;
        }

        public static List<Client> SearchClients(string term)
        {
            string q = Normalize(term);
            if (q.Length == 0) return Data.Clients.Where(c => c.Actif).OrderBy(c => c.Nom).ToList();
            return Data.Clients.Where(c => c.Actif &&
                (Normalize(c.Nom).Contains(q) || Normalize(c.Ville).Contains(q) ||
                 Normalize(c.Contact).Contains(q) || Normalize(c.Email).Contains(q) ||
                 Normalize(c.Telephone).Contains(q))).OrderBy(c => c.Nom).ToList();
        }

        // Désactivation (jamais suppression) si des travaux existent.
        public static void DeactivateClient(Client c, string motif)
        {
            EnsureCan("clients.write");
            if (c == null) throw new Exception("Aucun client désigné.");
            bool hasWorks = Data.Travaux.Any(t => t.ClientId == c.Id);
            bool hasInvoices = Data.Factures.Any(f => f.ClientId == c.Id);
            if (hasWorks || hasInvoices)
            {
                c.Actif = false;
                Audit("client.deactivate", "client", c.Id, "Cabinet \"" + c.Nom +
                    "\" désactivé (historique conservé). Motif : " + (motif ?? ""));
            }
            else
            {
                Data.Clients.Remove(c);
                Audit("client.delete", "client", c.Id, "Cabinet \"" + c.Nom + "\" supprimé (aucun historique).");
            }
            Save();
        }

        public static void SaveClientKeyFingerprint(Client c, string fingerprint)
        {
            EnsureCan("exchange.import");
            if (c == null) throw new Exception("Aucun client désigné.");
            string old = c.KeyFingerprint;
            c.KeyFingerprint = fingerprint ?? "";
            Audit("client.key", "client", c.Id, "Clé de confiance du cabinet \"" + c.Nom +
                "\" enregistrée (" + fingerprint + "). Ancienne : " + (old.Length > 0 ? old : "aucune"));
            Save();
        }

        // ---------------- prescripteurs ----------------

        public static Prescripteur SavePrescripteur(Prescripteur p)
        {
            EnsureCan("clients.write");
            if (p == null) throw new Exception("Aucun prescripteur désigné.");
            p.Nom = (p.Nom ?? "").Trim();
            if (p.Nom.Length < 2) throw new Exception("Nom du praticien requis.");
            if (GetClient(p.ClientId) == null) throw new Exception("Rattachez le praticien à un cabinet.");
            if (string.IsNullOrEmpty(p.Id))
            {
                p.Id = NewId();
                Data.Prescripteurs.Add(p);
                Audit("prescripteur.create", "prescripteur", p.Id, "Praticien \"" + p.Nom + "\" créé.");
            }
            else
            {
                Audit("prescripteur.edit", "prescripteur", p.Id, "Praticien \"" + p.Nom + "\" modifié.");
            }
            Save();
            return p;
        }

        public static List<Prescripteur> PrescripteursFor(string clientId)
        {
            return Data.Prescripteurs.Where(p => p.ClientId == clientId && p.Actif).OrderBy(p => p.Nom).ToList();
        }

        // ---------------- patients ----------------

        // Prochain code patient P-NNNNN (sans trou, base sur le max).
        public static string NextPatientCode()
        {
            int max = 0;
            foreach (Patient p in Data.Patients)
            {
                if (p.Code != null && p.Code.StartsWith("P-"))
                {
                    int n;
                    if (int.TryParse(p.Code.Substring(2), out n) && n > max) max = n;
                }
            }
            return "P-" + (max + 1).ToString("00000");
        }

        public static Patient SavePatient(Patient p)
        {
            EnsureCan("clients.write");
            if (p == null) throw new Exception("Aucun patient désigné.");
            if (string.IsNullOrEmpty(p.Id))
            {
                if (string.IsNullOrEmpty(p.Code)) p.Code = NextPatientCode();
                if (Data.Patients.Any(x => x.Code == p.Code))
                    throw new Exception("Code patient déjà utilisé : " + p.Code);
                p.Id = NewId();
                p.CreatedAt = NowISO();
                if (string.IsNullOrEmpty(p.Initiales) && !string.IsNullOrEmpty(p.Nom))
                {
                    string ini = "";
                    if (p.Prenom != null && p.Prenom.Length > 0) ini += char.ToUpperInvariant(p.Prenom[0]);
                    if (p.Nom.Length > 0) ini += char.ToUpperInvariant(p.Nom[0]);
                    p.Initiales = ini;
                }
                Data.Patients.Add(p);
                Audit("patient.create", "patient", p.Id, "Patient " + p.Code + " créé.");
            }
            else
            {
                Patient old = GetPatient(p.Id);
                if (old == null) throw new Exception("Patient inconnu.");
                Audit("patient.edit", "patient", p.Id, "Patient " + p.Code + " modifié.");
            }
            Save();
            return p;
        }

        // Rapprochement par code, sinon par nom pour un client.
        public static Patient MatchPatient(string clientId, string code, string nom)
        {
            if (!string.IsNullOrEmpty(code))
            {
                Patient byCode = Data.Patients.FirstOrDefault(p => p.Code == code);
                if (byCode != null) return byCode;
            }
            if (!string.IsNullOrEmpty(nom))
            {
                string q = Normalize(nom);
                return Data.Patients.FirstOrDefault(p => p.ClientId == clientId && Normalize(p.Nom) == q);
            }
            return null;
        }

        public static List<Patient> SearchPatients(string term)
        {
            string q = Normalize(term);
            if (q.Length == 0) return new List<Patient>();
            return Data.Patients.Where(p =>
                Normalize(p.Code).Contains(q) || Normalize(p.Nom).Contains(q) ||
                Normalize(p.Prenom).Contains(q)).Take(100).ToList();
        }

        // ---------------- historique / solde client ----------------

        public static List<Travail> WorksFor(string clientId)
        {
            return Data.Travaux.Where(t => t.ClientId == clientId)
                .OrderByDescending(t => t.CreatedAt).ToList();
        }

        public static List<BonLivraison> BonsFor(string clientId)
        {
            return Data.Bons.Where(b => b.ClientId == clientId)
                .OrderByDescending(b => b.Date).ToList();
        }

        // Solde client : factures emises - reglements non contrepasses.
        public static long ClientBalance(string clientId)
        {
            long due = 0;
            foreach (Facture f in Data.Factures)
            {
                if (f.ClientId != clientId || f.Statut != "emise") continue;
                if (f.TypeFacture == "avoir") due -= f.TotalTtc;
                else due += f.TotalTtc;
            }
            foreach (Reglement r in Data.Reglements)
            {
                if (r.ClientId != clientId || r.Contrepasse) continue;
                due -= r.MontantCents;
            }
            return due;
        }
    }
}
