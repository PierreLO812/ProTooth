// Établi — AGPL-3.0
// Dossier MDR (M9) : declaration de conformite (Annexe XIII du reglement
// (UE) 2017/745) - generation d'un instantane fige, signature par
// re-authentification, versions successives, fiche de tracabilite,
// conservation legale 10/15 ans. Aide a la conformite, jamais une
// declaration de conformite reglementaire par le logiciel.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Etabli
{
    public static partial class Store
    {
        // Texte legal par defaut (parametrable dans LabSettings.DeclarationTexte).
        public const string DefaultDeclarationTexte =
            "Le fabricant soussigné déclare que le dispositif mentionné ci-dessus est destiné à l'usage " +
            "exclusif d'un patient donné, identifié par sa prescription, et est conforme aux exigences " +
            "générales de sécurité et de performance énoncées à l'Annexe I du règlement (UE) 2017/745. " +
            "Les exigences non satisfaites en totalité, et leurs motifs, sont mentionnées ci-après. " +
            "Le présent document est établi conformément à l'Annexe XIII dudit règlement et est conservé " +
            "par le fabricant pendant la durée légale.";

        public const string MdrWarning =
            "Texte fourni à titre d'aide ; il appartient au fabricant de le valider (voir docs/mdr.md).";

        // Le dossier MDR est-il complet pour ce travail ? Renvoie null si
        // complet, sinon la description du manque.
        public static string MdrCompletion(Travail t)
        {
            if (!HasSurMesure(t)) return null;
            Declaration d = LatestDeclaration(t.Id);
            if (d == null) return "déclaration de conformité absente";
            return null;
        }

        // 1.1.0 : champs obligatoires avant finalisation d'une fiche MDR :
        // patient, traceur, materiaux tracables (lots) et date du travail.
        // Renvoie la liste EXACTE des manques en francais (vide = complet).
        internal static List<string> MdrMissingRequiredFields(Travail t)
        {
            List<string> missing = new List<string>();
            if (t == null)
            {
                missing.Add("le travail concerné");
                return missing;
            }
            Patient p = string.IsNullOrEmpty(t.PatientId) ? null : GetPatient(t.PatientId);
            if (p == null || string.IsNullOrEmpty(p.Code))
                missing.Add("l'identification du patient (code patient)");
            if (string.IsNullOrEmpty(t.Numero))
                missing.Add("le numéro de traceur du travail");
            missing.AddRange(MdrMissingLots(t.Id));
            if (string.IsNullOrEmpty(t.DateReception))
                missing.Add("la date de réception du travail");
            return missing;
        }

        // 1.1.0 : message de refus listant exactement les champs manquants.
        private static string MissingFieldsMessage(string action, List<string> missing)
        {
            return action + " — champs obligatoires manquants : " +
                string.Join(" ; ", missing.ToArray()) + ".";
        }

        public static Declaration LatestDeclaration(string travailId)
        {
            return Data.Declarations
                .Where(d => d.TravailId == travailId)
                .OrderByDescending(d => d.Version)
                .FirstOrDefault();
        }

        // Etat d'avancement du dossier MDR : lots tracables renseignes ?
        // Renvoie la liste des manques (vide = complet).
        public static List<string> MdrMissingLots(string travailId)
        {
            List<string> missing = new List<string>();
            foreach (LigneTravail l in LinesFor(travailId))
            {
                bool needLot = false;
                if (!string.IsNullOrEmpty(l.Materiau))
                {
                    foreach (Materiau m in Data.Materiaux)
                    {
                        if (!m.Traceable || !m.Actif) continue;
                        if (Normalize(m.Libelle) == Normalize(l.Materiau) ||
                            Normalize(m.Reference) == Normalize(l.Materiau) ||
                            m.Alias.Any(a => Normalize(a) == Normalize(l.Materiau)))
                        {
                            needLot = true;
                            break;
                        }
                    }
                }
                if (!needLot) continue;
                bool has = Data.Utilisations.Any(u => u.TravailId == travailId &&
                    (u.LigneId == l.Id || string.IsNullOrEmpty(u.LigneId)));
                if (!has)
                    missing.Add("ligne \"" + l.Designation + "\" (dent " + (l.Dents.Length > 0 ? l.Dents : "?") +
                        ", matériau " + l.Materiau + ") sans lot");
            }
            return missing;
        }

        // Construit l'instantane figé depuis le travail, ses lignes et ses
        // utilisations de lots. Refuse si un lot manque pour un materiau
        // marque tracable.
        internal static string FormatLabAddress(LabSettings s)
        {
            if (s == null) return "";
            string adr = s.Adresse != null ? s.Adresse.Trim() : "";
            string cpVille = ((s.CodePostal != null ? s.CodePostal.Trim() : "") + " " +
                (s.Ville != null ? s.Ville.Trim() : "")).Trim();
            if (adr.Length > 0 && cpVille.Length > 0) return adr + ", " + cpVille;
            return adr.Length > 0 ? adr : cpVille;
        }

        public static DeclarationSnap BuildDeclarationSnap(Travail t)
        {
            List<string> missing = MdrMissingLots(t.Id);
            if (missing.Count > 0)
                throw new Exception("Génération refusée : des matériaux tracables sont sans lot (" +
                    string.Join(" ; ", missing.ToArray()) + ").");
            LabSettings s = Data.Settings;
            DeclarationSnap snap = new DeclarationSnap();
            snap.FabricantNom = s.RaisonSociale;
            snap.FabricantAdresse = FormatLabAddress(s);
            snap.Sites.Clear();
            snap.Sites.AddRange(s.SitesFabrication);
            if (snap.Sites.Count == 0)
            {
                SiteFab main = new SiteFab();
                main.Nom = s.RaisonSociale;
                main.Adresse = snap.FabricantAdresse;
                main.Pays = "France";
                snap.Sites.Add(main);
            }
            // sous-traitants des taches confiees
            List<string> st = new List<string>();
            foreach (Tache tache in TasksFor(t.Id))
            {
                if (!string.IsNullOrEmpty(tache.SousTraitant))
                    st.Add(tache.SousTraitant + (tache.SousTraitantPays.Length > 0 ? " (" + tache.SousTraitantPays + ")" : ""));
            }
            snap.SousTraitants = string.Join(", ", st.Distinct().ToArray());
            snap.TravailNumero = t.Numero;
            // designation + dents : concatenation des lignes
            List<string> desigs = new List<string>();
            List<string> dents = new List<string>();
            int qte = 0;
            foreach (LigneTravail l in LinesFor(t.Id))
            {
                desigs.Add(l.Designation + (l.Teinte.Length > 0 ? " teinte " + l.Teinte : ""));
                if (l.Dents.Length > 0) dents.Add(l.Dents);
                qte += l.Quantite;
            }
            snap.Designation = string.Join(" ; ", desigs.ToArray());
            snap.Dents = string.Join(", ", dents.ToArray());
            snap.Quantite = qte.ToString();
            // materiaux avec fabricant/reference/lot/CE/UDI-DI
            foreach (UtilisationLot u in LotUsesFor(t.Id))
            {
                Lot lot = GetLot(u.LotId);
                if (lot == null) continue;
                Materiau m = Data.Materiaux.FirstOrDefault(x => x.Id == lot.MateriauId);
                SnapMateriau sm = new SnapMateriau();
                sm.Nom = m != null ? m.Libelle : "";
                sm.Fabricant = m != null ? m.Fabricant : "";
                sm.Reference = m != null ? m.Reference : "";
                sm.Lot = lot.Numero;
                sm.MarquageCe = m != null && m.MarquageCe;
                sm.UdiDi = m != null ? m.UdiDi : "";
                snap.Materiaux.Add(sm);
            }
            Patient p = GetPatient(t.PatientId);
            snap.PatientCode = p != null ? p.Code : "";
            snap.PatientNom = p != null ? (p.Nom + " " + p.Prenom).Trim() : "";
            Prescripteur pr = string.IsNullOrEmpty(t.PrescripteurId) ? null :
                Data.Prescripteurs.FirstOrDefault(x => x.Id == t.PrescripteurId);
            snap.PraticienNom = pr != null ? pr.Nom : "";
            snap.PraticienRpps = pr != null ? pr.Rpps : "";
            Client c = GetClient(t.ClientId);
            if (c != null)
            {
                string cVille = c.Ville != null ? c.Ville.Trim() : "";
                snap.Etablissement = cVille.Length > 0 ? (c.Nom + ", " + cVille) : (c.Nom ?? "");
            }
            else snap.Etablissement = "";
            // pre-remplissage des caracteristiques prescrites depuis les lignes et instructions (M10)
            List<string> caracs = new List<string>();
            foreach (LigneTravail l in LinesFor(t.Id))
            {
                List<string> parts = new List<string>();
                if (!string.IsNullOrEmpty(l.Designation)) parts.Add(l.Designation);
                if (!string.IsNullOrEmpty(l.Dents)) parts.Add("dents " + l.Dents);
                if (!string.IsNullOrEmpty(l.Teinte)) parts.Add("teinte " + l.Teinte);
                if (!string.IsNullOrEmpty(l.Materiau)) parts.Add(l.Materiau);
                if (parts.Count > 0) caracs.Add(string.Join(", ", parts.ToArray()));
            }
            if (!string.IsNullOrEmpty(t.Instructions) && t.Instructions.Trim().Length > 0)
                caracs.Add(t.Instructions.Trim());
            snap.Caracteristiques = string.Join(" ; ", caracs.ToArray());
            snap.TexteDeclaration = string.IsNullOrEmpty(s.DeclarationTexte) ? DefaultDeclarationTexte : s.DeclarationTexte;
            snap.ExigencesNonSatisfaites = "";
            snap.ExigencesNotifie = s.ExigencesParticulieres;
            if (snap.Sites.Count > 0)
            {
                string sa = snap.Sites[0].Adresse != null ? snap.Sites[0].Adresse.Trim() : "";
                snap.LieuFabrication = sa.Length > 0 ? (snap.Sites[0].Nom + ", " + sa) : (snap.Sites[0].Nom ?? "");
            }
            else snap.LieuFabrication = snap.FabricantAdresse;
            snap.NumeroAnsm = s.NumeroAnsm;
            snap.DateAnsm = s.DateDeclarationAnsm;
            snap.DateLivraison = t.DateLivraisonReelle;
            return snap;
        }

        // Genere la declaration (instantane fige), sans la signer.
        public static Declaration GenerateDeclaration(string travailId, string exigencesNonSatisfaites)
        {
            EnsureCan("mdr.generate");
            Travail t = GetTravail(travailId);
            if (t == null) throw new Exception("Travail introuvable.");
            if (!HasSurMesure(t))
                throw new Exception("Aucun dispositif sur mesure sur ce travail : pas de déclaration requise.");
            // 1.1.0 : refus avec la liste exacte des champs obligatoires manquants.
            List<string> missingRequired = MdrMissingRequiredFields(t);
            if (missingRequired.Count > 0)
                throw new Exception(MissingFieldsMessage("Génération refusée", missingRequired));
            DeclarationSnap snap = BuildDeclarationSnap(t);
            snap.ExigencesNonSatisfaites = exigencesNonSatisfaites ?? "";
            // la declaration preparee porte l instantane ; elle sera figee et
            // numerotee a la signature (re-authentification)
            return new Declaration
            {
                TravailId = travailId,
                Instantane = snap
            };
        }

        // Signature par re-authentification par mot de passe du
        // ResponsableMdr ou du gerant.
        public static User CheckMdrSigner(string login, string password)
        {
            User u = FindUser(login);
            if (u == null) throw new Exception("Utilisateur inconnu.");
            if (!CheckPassword(password, u.PasswordHash))
                throw new Exception("Mot de passe incorrect.");
            bool ok = u.Role == "gerant" || u.Id == Data.Settings.ResponsableMdr;
            if (!ok) throw new Exception("Seul le gérant ou le responsable MDR désigné peut signer la déclaration.");
            return u;
        }

        // Signe la declaration : cree l'entree figee, le numero DC-..., le
        // PDF chiffre et son empreinte. Re-authentification deja faite par
        // CheckMdrSigner.
        public static Declaration SignDeclaration(Declaration prepared, User signer)
        {
            EnsureCan("mdr.generate");
            if (prepared == null || prepared.Instantane == null)
                throw new Exception("Déclaration non générée.");
            if (string.IsNullOrEmpty(prepared.Instantane.Caracteristiques) ||
                prepared.Instantane.Caracteristiques.Trim().Length == 0)
                throw new Exception("Renseignez les caractéristiques prescrites.");
            LabSettings ls = Data.Settings;
            if (ls == null ||
                string.IsNullOrEmpty(ls.Adresse) || ls.Adresse.Trim().Length == 0 ||
                string.IsNullOrEmpty(ls.CodePostal) || ls.CodePostal.Trim().Length == 0 ||
                string.IsNullOrEmpty(ls.Ville) || ls.Ville.Trim().Length == 0)
                throw new Exception("Adresse du laboratoire incomplète : renseignez-la dans Paramètres › Laboratoire");
            // 1.1.0 : defense en profondeur — la signature est egalement refusee
            // avec la liste exacte si un champ obligatoire manque.
            Travail tr = GetTravail(prepared.TravailId);
            if (tr != null)
            {
                List<string> missingAtSign = MdrMissingRequiredFields(tr);
                if (missingAtSign.Count > 0)
                    throw new Exception(MissingFieldsMessage("Finalisation refusée", missingAtSign));
            }
            // defense en profondeur : le signataire doit etre l'utilisateur
            // connecte (la re-authentification a eu lieu via CheckMdrSigner)
            if (signer == null || CurrentUser == null || signer.Id != CurrentUser.Id)
                throw new Exception("Le signataire doit être l'utilisateur connecté (ré-authentification obligatoire).");
            Travail t = GetTravail(prepared.TravailId);
            if (t == null) throw new Exception("Travail introuvable.");
            if (signer.Role != "gerant" && signer.Id != Data.Settings.ResponsableMdr)
                throw new Exception("Signataire non autorisé.");
            Declaration existing = LatestDeclaration(prepared.TravailId);
            Declaration d = new Declaration();
            d.Id = NewId();
            d.TravailId = prepared.TravailId;
            d.Version = existing != null ? existing.Version + 1 : 1;
            d.Numero = NextNumber("DC") + "-v" + d.Version;
            d.Instantane = prepared.Instantane;
            d.SignataireId = signer.Id;
            d.SignataireNom = signer.DisplayName;
            d.SigneUtc = NowISO();
            if (existing != null)
            {
                if (string.IsNullOrEmpty(prepared.Motif) || prepared.Motif.Trim().Length < 3)
                    throw new Exception("Motif obligatoire pour une nouvelle version de la déclaration.");
                d.Remplace = existing.Id;
                d.Motif = prepared.Motif.Trim();
            }
            // PDF genere, chiffre, empreinte SHA-256
            byte[] pdf = MdrDocs.DeclarationPdf(d, t);
            FichierRef f = ImportFileBytes("Declaration-" + d.Numero + ".pdf", pdf, prepared.TravailId, "pdf");
            d.PdfFileId = f.Id;
            d.PdfSha256 = f.Sha256;
            Data.Declarations.Add(d);
            Audit("mdr.sign", "declaration", d.Id, "Déclaration " + d.Numero + " signée par " +
                signer.DisplayName + " (PDF SHA-256 " + f.Sha256.Substring(0, 12) + "…)" +
                (existing != null ? ", remplace " + existing.Numero + " (" + d.Motif + ")" : "") + ".");
            Save();
            return d;
        }

        // Fiche de tracabilite patient (document d'information remis avec
        // le dispositif). Fiche multi-travaux possible depuis un BL.
        public static byte[] TraceabilitySheet(string travailId)
        {
            Travail t = GetTravail(travailId);
            if (t == null) throw new Exception("Travail introuvable.");
            Declaration d = LatestDeclaration(travailId);
            if (d == null) throw new Exception("Aucune déclaration signée pour ce travail.");
            return MdrDocs.TraceabilityPdf(new List<Travail> { t }, d);
        }

        // ---------------- incidents (M16) ----------------

        public static Incident SaveIncident(Incident i)
        {
            EnsureCan("materials.write");
            if (i == null) throw new Exception("Aucun incident désigné.");
            if (string.IsNullOrEmpty(i.Description) || i.Description.Trim().Length < 5)
                throw new Exception("Description requise (5 caractères minimum).");
            if (string.IsNullOrEmpty(i.Id))
            {
                i.Id = NewId();
                i.DateOuverture = Clock.Today();
                Data.Incidents.Add(i);
                Audit("incident.create", "incident", i.Id,
                    "Incident ouvert (" + i.Type + ") : " + i.Description.Substring(0, Math.Min(60, i.Description.Length)));
            }
            else
            {
                Audit("incident.edit", "incident", i.Id, "Incident mis à jour" +
                    (i.DateCloture.Length > 0 ? " et clôturé" : "") + ".");
            }
            Save();
            return i;
        }

        // Rapport trimestriel : liste des incidents de la periode.
        public static List<Incident> IncidentsForQuarter(int year, int quarter)
        {
            string[] months = quarter == 1 ? new string[] { "01", "02", "03" }
                : quarter == 2 ? new string[] { "04", "05", "06" }
                : quarter == 3 ? new string[] { "07", "08", "09" }
                : new string[] { "10", "11", "12" };
            List<Incident> res = new List<Incident>();
            foreach (Incident i in Data.Incidents)
            {
                if (i.DateOuverture.Length >= 7)
                {
                    string ym = i.DateOuverture.Substring(0, 7);
                    if (ym.StartsWith(year.ToString())) { res.Add(i); continue; }
                }
            }
            // filtre fin sur le mois
            return res.Where(i =>
            {
                if (i.DateOuverture.Length < 7) return false;
                string mm = i.DateOuverture.Substring(5, 2);
                return months.Contains(mm);
            }).ToList();
        }
    }
}
