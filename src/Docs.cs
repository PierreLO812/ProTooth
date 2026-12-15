// Établi — AGPL-3.0
// Mises en page des documents (M8, M9, M10, M11, M16) : chaque document
// est UNE fonction jouee sur un DocCanvas (PDF ou impression GDI).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Etabli
{
    // ---------------- bon de travail, etiquette, fiche production (M8) ----------------
    public static class WorkDocs
    {
        // A4 portrait, Code 128 du numero, cabinet, patient, schema, lignes.
        public static void WorkOrder(Etabli.Travail t, DocCanvas c)
        {
            LabSettings s = Store.Data.Settings;
            Client cl = Store.GetClient(t.ClientId);
            Patient p = Store.GetPatient(t.PatientId);
            float y = 12;
            c.Text(15, y, 180, "Arial", 16, true, DocCanvas.Left, s.RaisonSociale);
            c.Text(15, y + 7, 180, "Arial", 8, false, DocCanvas.Left,
                s.Adresse + " — " + s.CodePostal + " " + s.Ville);
            c.Text(120, y, 75, "Arial", 14, true, DocCanvas.Right, "BON DE TRAVAIL");
            y += 16;
            c.Rect(15, y, 180, 0.4f, false);
            y += 6;
            // code 128 du numero
            DrawBarcode(c, t.Numero, 15, y, 60, 12);
            c.Text(78, y + 4, 40, "Arial", 11, true, DocCanvas.Left, t.Numero);
            y += 20;
            c.Text(15, y, 180, "Arial", 9, true, DocCanvas.Left,
                "Cabinet : " + (cl != null ? cl.Nom + " — " + cl.Ville : "?"));
            y += 6;
            string patientLabel = Store.Data.Settings.ConfidentialitePatient == "nom" && p != null
                ? p.Nom + " " + p.Prenom + " (" + p.Code + ")"
                : (p != null ? p.Code + " " + p.Initiales : "?");
            c.Text(15, y, 180, "Arial", 9, false, DocCanvas.Left, "Patient : " + patientLabel);
            y += 6;
            c.Text(15, y, 90, "Arial", 9, false, DocCanvas.Left,
                "Reçu le : " + FmtDate(t.DateReception));
            c.Text(105, y, 90, "Arial", 9, false, DocCanvas.Left,
                "Livraison promise : " + FmtDate(t.DateLivraisonPromise));
            y += 6;
            if (t.EnEssayage)
            {
                c.Text(15, y, 180, "Arial", 9, false, DocCanvas.Left,
                    "Essayage prévu le : " + FmtDate(t.DateEssayage));
                y += 6;
            }
            if (t.Urgent)
            {
                c.Text(15, y, 180, "Arial", 10, true, DocCanvas.Left, "URGENT");
                y += 6;
            }
            y += 4;
            // lignes
            c.Text(15, y, 180, "Arial", 10, true, DocCanvas.Left, "Travaux demandés");
            y += 6;
            c.Text(15, y, 12, "Arial", 8, true, DocCanvas.Left, "Dents");
            c.Text(30, y, 70, "Arial", 8, true, DocCanvas.Left, "Désignation");
            c.Text(100, y, 25, "Arial", 8, true, DocCanvas.Left, "Teinte");
            c.Text(125, y, 35, "Arial", 8, true, DocCanvas.Left, "Matériau");
            c.Text(160, y, 15, "Arial", 8, true, DocCanvas.Left, "Qté");
            c.Text(175, y, 20, "Arial", 8, true, DocCanvas.Right, "Prix HT");
            y += 5;
            c.Rect(15, y, 180, 0.3f, false);
            y += 5;
            foreach (LigneTravail l in Store.LinesFor(t.Id))
            {
                c.Text(15, y, 14, "Arial", 9, false, DocCanvas.Left, l.Dents);
                c.Text(30, y, 68, "Arial", 9, false, DocCanvas.Left, l.Designation);
                c.Text(100, y, 24, "Arial", 9, false, DocCanvas.Left, l.Teinte);
                c.Text(125, y, 34, "Arial", 9, false, DocCanvas.Left, l.Materiau);
                c.Text(160, y, 14, "Arial", 9, false, DocCanvas.Left, l.Quantite.ToString());
                c.Text(175, y, 20, "Arial", 9, false, DocCanvas.Right,
                    (l.PrixHtCents / 100m).ToString("0.00") + " EUR");
                y += 5.5f;
            }
            y += 6;
            if (t.Instructions.Length > 0)
            {
                c.Text(15, y, 180, "Arial", 9, true, DocCanvas.Left, "Instructions du praticien :");
                y += 5.5f;
                c.Text(15, y, 180, "Arial", 9, false, DocCanvas.Left, t.Instructions);
                y += 6;
            }
            // schema dentaire simplifie (FDT) : 4 quadrants
            DrawTeeth(c, 15, y + 30);
            y += 62;
            c.Text(15, y, 180, "Arial", 8, false, DocCanvas.Left,
                "Établi — document d'atelier. Établi est un logiciel libre (AGPL-3.0) ; " +
                "il ne remplace pas la prescription du praticien.");
        }

        // Etiquette colis 10x5 cm : numero en Code 128, cabinet, patient.
        public static void Label(Etabli.Travail t, DocCanvas c)
        {
            Client cl = Store.GetClient(t.ClientId);
            Patient p = Store.GetPatient(t.PatientId);
            DrawBarcode(c, t.Numero, 5, 4, 60, 9);
            c.Text(5, 15, 90, "Arial", 10, true, DocCanvas.Left, t.Numero);
            c.Text(5, 21, 90, "Arial", 9, false, DocCanvas.Left,
                (cl != null ? cl.Nom : "?") + " — " + (cl != null ? cl.Ville : ""));
            c.Text(5, 27, 90, "Arial", 9, false, DocCanvas.Left,
                "Patient : " + (p != null ? p.Code : "?"));
            c.Text(5, 33, 90, "Arial", 8, false, DocCanvas.Left,
                "Livrer avant : " + FmtDate(t.DateLivraisonPromise));
        }

        // Fiche de production atelier : etapes et cases a cocher.
        public static void ProductionSheet(Etabli.Travail t, DocCanvas c)
        {
            c.Text(15, 12, 180, "Arial", 14, true, DocCanvas.Left, "Fiche de production");
            c.Text(15, 20, 180, "Arial", 10, false, DocCanvas.Left,
                "Travail " + t.Numero + " — livraison " + FmtDate(t.DateLivraisonPromise));
            float y = 30;
            foreach (Tache tache in Store.TasksFor(t.Id))
            {
                c.Rect(15, y, 5, 5, false);
                c.Text(23, y, 60, "Arial", 10, false, DocCanvas.Left, tache.Libelle);
                c.Text(85, y, 40, "Arial", 9, false, DocCanvas.Left, tache.Poste);
                c.Text(125, y, 70, "Arial", 9, false, DocCanvas.Left,
                    tache.SousTraitant.Length > 0 ? "SOUS-TRAITANT : " + tache.SousTraitant : "");
                y += 8;
            }
        }

        internal static void DrawTeeth(DocCanvas c, float x, float y)
        {
            // quadrants FDI : 18-11 | 21-28 sur 2 lignes x 2 colonnes
            string[] up = { "18", "17", "16", "15", "14", "13", "12", "11", "21", "22", "23", "24", "25", "26", "27", "28" };
            string[] down = { "48", "47", "46", "45", "44", "43", "42", "41", "31", "32", "33", "34", "35", "36", "37", "38" };
            float cx = 0;
            foreach (string d in up)
            {
                c.Text(x + cx, y, 6, "Arial", 7, false, DocCanvas.Left, d);
                cx += 5.4f;
            }
            cx = 0;
            foreach (string d in down)
            {
                c.Text(x + cx, y + 6, 6, "Arial", 7, false, DocCanvas.Left, d);
                cx += 5.4f;
            }
        }

        // Rendu Code 128 en rectangles noirs sur le canvas.
        public static void DrawBarcode(DocCanvas c, string text, float xMm, float yMm,
            float totalWidthMm, float heightMm)
        {
            bool[] modules = Barcode128.ToModules(text);
            float modW = totalWidthMm / modules.Length;
            int i = 0;
            while (i < modules.Length)
            {
                if (modules[i])
                {
                    int w = 1;
                    while (i + w < modules.Length && modules[i + w]) w++;
                    c.Rect(xMm + i * modW, yMm, w * modW, heightMm, true);
                    i += w;
                }
                else i++;
            }
        }

        internal static string FmtDate(string iso)
        {
            DateTime d;
            if (DateTime.TryParse(iso, out d)) return d.ToString("dd/MM/yyyy");
            return iso ?? "";
        }
    }

    // ---------------- BL et tournees (M10) ----------------
    public static class DeliveryDocs
    {
        public static void BonLivraison(BonLivraison bl, DocCanvas c)
        {
            LabSettings s = Store.Data.Settings;
            Client cl = Store.GetClient(bl.ClientId);
            c.Text(15, 12, 120, "Arial", 14, true, DocCanvas.Left, s.RaisonSociale);
            c.Text(120, 12, 75, "Arial", 12, true, DocCanvas.Right, "BON DE LIVRAISON");
            c.Text(15, 20, 180, "Arial", 9, false, DocCanvas.Left,
                (cl != null ? cl.Nom + " — " + cl.AdresseFacturation + " — " + cl.Ville : "?"));
            c.Text(15, 27, 90, "Arial", 9, false, DocCanvas.Left, "BL " + bl.Numero);
            c.Text(105, 27, 90, "Arial", 9, false, DocCanvas.Left, "Date : " + WorkDocs.FmtDate(bl.Date));
            float y = 36;
            c.Rect(15, y, 180, 0.4f, false);
            y += 6;
            c.Text(15, y, 100, "Arial", 9, true, DocCanvas.Left, "Travail");
            c.Text(115, y, 80, "Arial", 9, true, DocCanvas.Left, "Désignation");
            c.Text(175, y, 20, "Arial", 9, true, DocCanvas.Right, "Prix HT");
            y += 6;
            foreach (BonLigne l in bl.Lignes)
            {
                c.Text(15, y, 98, "Arial", 9, false, DocCanvas.Left, l.TravailNumero);
                c.Text(115, y, 58, "Arial", 8, false, DocCanvas.Left, l.Libelle);
                c.Text(175, y, 20, "Arial", 9, false, DocCanvas.Right,
                    (l.PrixHtCents / 100m).ToString("0.00") + " EUR");
                y += 6;
            }
            y += 4;
            if (bl.Mode == "transporteur")
                c.Text(15, y, 180, "Arial", 9, false, DocCanvas.Left,
                    "Transporteur : " + bl.Transporteur + " — suivi : " + bl.NumeroSuivi);
            else if (bl.Mode == "tournee")
                c.Text(15, y, 180, "Arial", 9, false, DocCanvas.Left, "Tournée : " + bl.TourneeId);
            else
                c.Text(15, y, 180, "Arial", 9, false, DocCanvas.Left, "Remis à : " + bl.RemisA);
        }

        // Feuille de route : arrets ordonnes, colis par arret.
        public static void RouteSheet(Tournee tr, DateTime day, List<BonLivraison> bons, DocCanvas c)
        {
            c.Text(15, 12, 180, "Arial", 14, true, DocCanvas.Left,
                "Feuille de route — " + tr.Nom + " — " + day.ToString("dd/MM/yyyy"));
            float y = 24;
            foreach (Arret a in tr.Arrets)
            {
                Client cl = Store.GetClient(a.ClientId);
                c.Text(15, y, 100, "Arial", 11, true, DocCanvas.Left,
                    (cl != null ? cl.Nom : "?") + " — " + a.Creneau);
                y += 6;
                foreach (BonLivraison bl in bons.Where(b => b.ClientId == a.ClientId))
                {
                    foreach (BonLigne l in bl.Lignes)
                    {
                        c.Text(23, y, 100, "Arial", 9, false, DocCanvas.Left,
                            "[ ] " + l.TravailNumero + " — " + l.Libelle);
                        y += 5;
                    }
                }
                y += 6;
            }
        }
    }

    // ---------------- MDR : declaration et fiche de tracabilite (M9) ----------------
    public static class MdrDocs
    {
        // Declaration de conformite Annexe XIII (contenu de la spec M9.1).
        public static byte[] DeclarationPdf(Declaration d, Etabli.Travail t)
        {
            PdfCanvas c = new PdfCanvas(210, 297, "Declaration " + d.Numero,
                Store.Data.Settings.RaisonSociale);
            WriteDeclaration(d, t, c);
            return c.ToBytes();
        }

        public static void WriteDeclaration(Declaration d, Etabli.Travail t, DocCanvas c)
        {
            DeclarationSnap s = d.Instantane;
            LabSettings lab = Store.Data.Settings;
            float y = 12;
            c.Text(15, y, 180, "Arial", 15, true, DocCanvas.Left, "DÉCLARATION DE CONFORMITÉ");
            c.Text(15, y + 7, 180, "Arial", 8, false, DocCanvas.Left,
                "Dispositif médical sur mesure — Règlement (UE) 2017/745, Annexe XIII");
            y += 16;
            c.Rect(15, y, 180, 0.4f, false);
            y += 6;
            y = Kv(c, y, "Fabricant", s.FabricantNom);
            y = Kv(c, y, "Adresse du fabricant", s.FabricantAdresse);
            c.Text(15, y, 180, "Arial", 9, true, DocCanvas.Left, "Sites de fabrication :");
            y += 5;
            foreach (SiteFab site in s.Sites)
            {
                y = Kv(c, y, "  — " + site.Nom, site.Adresse + ", " + site.Pays);
            }
            if (s.SousTraitants.Length > 0) y = Kv(c, y, "Sous-traitant(s)", s.SousTraitants);
            y = Kv(c, y, "Identification du dispositif", s.TravailNumero + " — " + s.Designation);
            y = Kv(c, y, "Dents", s.Dents);
            y = Kv(c, y, "Quantité", s.Quantite);
            c.Text(15, y, 180, "Arial", 9, true, DocCanvas.Left, "Matériaux :");
            y += 5;
            foreach (SnapMateriau m in s.Materiaux)
            {
                y = Kv(c, y, "  — " + m.Nom,
                    (m.Fabricant.Length > 0 ? "fab. " + m.Fabricant + " " : "") +
                    (m.Reference.Length > 0 ? "réf. " + m.Reference + " " : "") +
                    "lot " + m.Lot + (m.MarquageCe ? " — marquage CE" : "") +
                    (m.UdiDi.Length > 0 ? " — UDI-DI " + m.UdiDi : ""));
            }
            y = Kv(c, y, "Patient", s.PatientCode + (s.PatientNom.Length > 0 ? " (" + s.PatientNom + ")" : ""));
            y = Kv(c, y, "Praticien", s.PraticienNom + (s.PraticienRpps.Length > 0 ? " — RPPS " + s.PraticienRpps : ""));
            y = Kv(c, y, "Établissement", s.Etablissement);
            y = Kv(c, y, "Caractéristiques prescrites", s.Caracteristiques);
            y += 3;
            c.Rect(15, y, 180, 0.3f, false);
            y += 5;
            c.Text(15, y, 180, "Arial", 9, false, DocCanvas.Left,
                "Le dispositif est destiné à l'usage exclusif du patient identifié ci-dessus.");
            y += 6;
            c.Text(15, y, 180, "Arial", 9, false, DocCanvas.Left, s.TexteDeclaration);
            y += 12;
            if (s.ExigencesNonSatisfaites.Length > 0)
            {
                y = Kv(c, y, "Exigences non satisfaites en totalité (motifs)", s.ExigencesNonSatisfaites);
                y += 4;
            }
            if (s.ExigencesNotifie.Length > 0)
            {
                y = Kv(c, y, "Conformité vérifiée par organisme notifié", s.ExigencesNotifie);
                y += 4;
            }
            if (s.NumeroAnsm.Length > 0)
                y = Kv(c, y, "Déclaration d'activité ANSM", s.NumeroAnsm +
                    (s.DateAnsm.Length > 0 ? " (déclarée le " + s.DateAnsm + ")" : ""));
            y = Kv(c, y, "Lieu et date de fabrication", s.LieuFabrication);
            y += 6;
            c.Text(15, y, 180, "Arial", 9, true, DocCanvas.Left,
                "Signé par : " + d.SignataireNom + " — le " + WorkDocs.FmtDate(d.SigneUtc));
            y += 6;
            WorkDocs.DrawBarcode(c, d.Numero, 15, y, 70, 12);
            y += 18;
            c.Text(15, y, 180, "Arial", 7, false, DocCanvas.Left,
                "Texte fourni à titre d'aide ; il appartient au fabricant de le valider (voir la documentation du logiciel).");
        }

        private static float Kv(DocCanvas c, float y, string key, string val)
        {
            c.Text(15, y, 55, "Arial", 9, true, DocCanvas.Left, key);
            c.Text(72, y, 123, "Arial", 9, false, DocCanvas.Left, val ?? "");
            return y + 5.5f;
        }

        // Fiche de tracabilite patient : document d'information remis avec
        // le dispositif. Multi-travaux possible depuis un BL.
        public static byte[] TraceabilityPdf(List<Etabli.Travail> travaux, Declaration d)
        {
            PdfCanvas c = new PdfCanvas(210, 297, "Fiche de tracabilite", Store.Data.Settings.RaisonSociale);
            WriteTraceability(travaux, d, c);
            return c.ToBytes();
        }

        public static void WriteTraceability(List<Etabli.Travail> travaux, Declaration d, DocCanvas c)
        {
            DeclarationSnap s = d.Instantane;
            float y = 12;
            c.Text(15, y, 180, "Arial", 14, true, DocCanvas.Left, "FICHE DE TRAÇABILITÉ PATIENT");
            y += 9;
            c.Text(15, y, 180, "Arial", 8, false, DocCanvas.Left,
                "Document d'information remis avec le dispositif — Règlement (UE) 2017/745");
            y += 9;
            foreach (Etabli.Travail t in travaux)
            {
                Client cl = Store.GetClient(t.ClientId);
                Patient p = Store.GetPatient(t.PatientId);
                y = Kv(c, y, "Cabinet", cl != null ? cl.Nom : "?");
                y = Kv(c, y, "Patient", p != null ? p.Code : "?");
                y = Kv(c, y, "Travail", t.Numero);
                y = Kv(c, y, "Désignation", s.Designation);
                y = Kv(c, y, "Dents", s.Dents);
                StringBuilder mats = new StringBuilder();
                foreach (SnapMateriau m in s.Materiaux)
                    mats.Append(m.Nom).Append(" (lot ").Append(m.Lot).Append("), ");
                y = Kv(c, y, "Matériaux et lots", mats.ToString().TrimEnd(' ', ','));
                y = Kv(c, y, "Site de fabrication", s.LieuFabrication);
                y = Kv(c, y, "Date", WorkDocs.FmtDate(t.DateLivraisonReelle != "" ? t.DateLivraisonReelle : t.DateLivraisonPromise));
                y = Kv(c, y, "Déclaration", d.Numero);
                y += 2;
            }
            y += 4;
            c.Text(15, y, 180, "Arial", 8, false, DocCanvas.Left,
                "Conformité : " + s.TexteDeclaration);
            y += 8;
            c.Text(15, y, 180, "Arial", 8, false, DocCanvas.Left,
                "Conservation du dossier : 10 ans (15 ans pour dispositif implantable). " +
                "Ce document doit être conservé dans le dossier du patient.");
            y += 8;
            WorkDocs.DrawBarcode(c, travaux.Count > 0 ? travaux[0].Numero : d.Numero, 15, y, 70, 12);
        }
    }

    // ---------------- facturation (M11) + relances + rapports ----------------
    public static class BillingDocs
    {
        public static byte[] InvoicePdf(Facture f)
        {
            PdfCanvas c = new PdfCanvas(210, 297, f.Numero, Store.Data.Settings.RaisonSociale);
            WriteInvoice(f, c);
            return c.ToBytes();
        }

        public static void WriteInvoice(Facture f, DocCanvas c)
        {
            LabSettings s = Store.Data.Settings;
            Client cl = Store.GetClient(f.ClientId);
            float y = 12;
            c.Text(15, y, 120, "Arial", 14, true, DocCanvas.Left, s.RaisonSociale);
            c.Text(140, y, 55, "Arial", 16, true, DocCanvas.Right,
                f.TypeFacture == "avoir" ? "AVOIR" : "FACTURE");
            y += 7;
            c.Text(15, y, 120, "Arial", 8, false, DocCanvas.Left,
                (s.FormeJuridique.Length > 0 ? s.FormeJuridique + " — " : "") +
                (s.Capital.Length > 0 ? "capital " + s.Capital + " — " : "") +
                "SIRET " + s.Siret);
            y += 5;
            c.Text(15, y, 120, "Arial", 8, false, DocCanvas.Left,
                s.Adresse + " — " + s.CodePostal + " " + s.Ville);
            y += 12;
            c.Text(15, y, 90, "Arial", 9, true, DocCanvas.Left, "Client :");
            c.Text(15, y + 5, 90, "Arial", 9, false, DocCanvas.Left, cl != null ? cl.Nom : "?");
            c.Text(15, y + 10, 90, "Arial", 9, false, DocCanvas.Left, cl != null ? cl.AdresseFacturation : "");
            c.Text(105, y, 90, "Arial", 9, false, DocCanvas.Left, "N° : " + f.Numero);
            c.Text(105, y + 5, 90, "Arial", 9, false, DocCanvas.Left,
                "Émission : " + WorkDocs.FmtDate(f.DateEmission));
            c.Text(105, y + 10, 90, "Arial", 9, false, DocCanvas.Left,
                "Échéance : " + WorkDocs.FmtDate(f.DateEcheance));
            if (f.AdresseLivraison.Length > 0)
            {
                c.Text(15, y + 16, 180, "Arial", 8, false, DocCanvas.Left,
                    "Adresse de livraison : " + f.AdresseLivraison);
            }
            y += 22;
            c.Rect(15, y, 180, 0.4f, false);
            y += 6;
            c.Text(15, y, 70, "Arial", 8, true, DocCanvas.Left, "Désignation");
            c.Text(90, y, 15, "Arial", 8, true, DocCanvas.Left, "Qté");
            c.Text(105, y, 20, "Arial", 8, true, DocCanvas.Right, "PU HT");
            c.Text(125, y, 15, "Arial", 8, true, DocCanvas.Right, "Rem.");
            c.Text(140, y, 20, "Arial", 8, true, DocCanvas.Right, "Total HT");
            c.Text(160, y, 20, "Arial", 8, true, DocCanvas.Right, "TVA");
            c.Text(178, y, 17, "Arial", 8, true, DocCanvas.Right, "Régime");
            y += 5.5f;
            foreach (FactureLigne l in f.Lignes)
            {
                c.Text(15, y, 73, "Arial", 8, false, DocCanvas.Left, l.Designation);
                c.Text(90, y, 14, "Arial", 8, false, DocCanvas.Left, l.Quantite.ToString());
                c.Text(105, y, 20, "Arial", 8, false, DocCanvas.Right,
                    (l.PrixHtCents / 100m).ToString("0.00"));
                c.Text(125, y, 15, "Arial", 8, false, DocCanvas.Right,
                    l.RemiseBp > 0 ? (l.RemiseBp / 100m).ToString("0.0") + "%" : "");
                c.Text(140, y, 20, "Arial", 8, false, DocCanvas.Right,
                    (l.TotalHtCents / 100m).ToString("0.00"));
                c.Text(160, y, 20, "Arial", 8, false, DocCanvas.Right,
                    (l.RegimeTva != "exonere_261_4_1" && l.RegimeTva != "franchise_293b")
                        ? Store.TvaLabel(l.TvaBp) : "exo.");
                c.Text(178, y, 17, "Arial", 7, false, DocCanvas.Right,
                    l.RegimeTva == "exonere_261_4_1" ? "261-4-1" :
                    l.RegimeTva == "franchise_293b" ? "293 B" :
                    l.RegimeTva == "normal" ? "normal" : l.RegimeTva);
                y += 5f;
                if (l.MentionTva.Length > 0)
                {
                    c.Text(15, y, 170, "Arial", 7, false, DocCanvas.Left, "   " + l.MentionTva);
                    y += 4f;
                }
            }
            y += 4;
            c.Rect(15, y, 180, 0.3f, false);
            y += 5;
            c.Text(120, y, 45, "Arial", 10, true, DocCanvas.Left, "Total HT");
            c.Text(165, y, 30, "Arial", 10, false, DocCanvas.Right, (f.TotalHt / 100m).ToString("0.00") + " EUR");
            y += 6;
            c.Text(120, y, 45, "Arial", 10, true, DocCanvas.Left, "Total TVA");
            c.Text(165, y, 30, "Arial", 10, false, DocCanvas.Right, (f.TotalTva / 100m).ToString("0.00") + " EUR");
            y += 6;
            c.Text(120, y, 45, "Arial", 11, true, DocCanvas.Left, "TOTAL TTC");
            c.Text(165, y, 30, "Arial", 11, true, DocCanvas.Right, (f.TotalTtc / 100m).ToString("0.00") + " EUR");
            y += 12;
            c.Text(15, y, 180, "Arial", 7, false, DocCanvas.Left, f.MentionsLegales.Replace("\n", "  —  "));
        }

        // Courrier de relance (a envoyer par l'utilisateur).
        public static byte[] ReminderPdf(Facture f)
        {
            PdfCanvas c = new PdfCanvas(210, 297, "Relance " + f.Numero, Store.Data.Settings.RaisonSociale);
            WriteReminder(f, c);
            return c.ToBytes();
        }

        public static void WriteReminder(Facture f, DocCanvas c)
        {
            LabSettings s = Store.Data.Settings;
            Client cl = Store.GetClient(f.ClientId);
            c.Text(15, 12, 180, "Arial", 12, true, DocCanvas.Left, s.RaisonSociale);
            c.Text(15, 20, 180, "Arial", 9, false, DocCanvas.Left, s.Adresse + " — " + s.CodePostal + " " + s.Ville);
            c.Text(15, 32, 180, "Arial", 11, true, DocCanvas.Left, "RELANCE — FACTURE " + f.Numero);
            c.Text(15, 40, 180, "Arial", 9, false, DocCanvas.Left, cl != null ? cl.Nom : "?");
            c.Text(15, 50, 180, "Arial", 9, false, DocCanvas.Left,
                "Madame, Monsieur,");
            c.Text(15, 58, 180, "Arial", 9, false, DocCanvas.Left,
                "Sauf erreur de notre part, la facture " + f.Numero + " du " +
                WorkDocs.FmtDate(f.DateEmission) + " d'un montant de " +
                (f.TotalTtc / 100m).ToString("0.00") + " EUR, échue le " +
                WorkDocs.FmtDate(f.DateEcheance) + ", demeure impayée.");
            c.Text(15, 70, 180, "Arial", 9, false, DocCanvas.Left,
                "Nous vous prions de bien vouloir procéder à son règlement. En cas de règlement déjà effectué, " +
                "veuillez nous en excuser et nous le signaler.");
            c.Text(15, 82, 180, "Arial", 9, false, DocCanvas.Left,
                "Pénalités de retard : " + s.TextePenalitesRetard + ". Indemnité forfaitaire de recouvrement : " +
                (s.IndemniteRecouvrementCents / 100m).ToString("0.00") + " EUR.");
            c.Text(15, 96, 180, "Arial", 9, false, DocCanvas.Left,
                "Nous vous remercions de votre confiance.");
            c.Text(15, 108, 180, "Arial", 9, false, DocCanvas.Left, s.RaisonSociale);
        }

        // Rapport trimestriel des incidents (M16).
        public static byte[] QuarterlyReport(int year, int quarter, List<Incident> incidents)
        {
            PdfCanvas c = new PdfCanvas(210, 297, "Rapport qualite T" + quarter + " " + year,
                Store.Data.Settings.RaisonSociale);
            c.Text(15, 12, 180, "Arial", 14, true, DocCanvas.Left,
                "Rapport qualité — T" + quarter + " " + year);
            float y = 22;
            c.Text(15, y, 180, "Arial", 9, false, DocCanvas.Left,
                "Incidents enregistrés sur la période : " + incidents.Count);
            y += 8;
            foreach (Incident i in incidents)
            {
                c.Text(15, y, 90, "Arial", 9, true, DocCanvas.Left, i.DateOuverture + " — " + i.Type);
                y += 5;
                c.Text(20, y, 170, "Arial", 8, false, DocCanvas.Left, i.Description);
                y += 5;
                if (i.Mesures.Length > 0)
                {
                    c.Text(20, y, 170, "Arial", 8, false, DocCanvas.Left, "Mesures : " + i.Mesures);
                    y += 5;
                }
                c.Text(20, y, 170, "Arial", 8, false, DocCanvas.Left,
                    "Clôturé : " + (i.DateCloture.Length > 0 ? i.DateCloture : "non"));
                y += 8;
            }
            y += 4;
            c.Text(15, y, 180, "Arial", 7, false, DocCanvas.Left,
                "Les incidents graves sont à déclarer par vos soins sur le portail de l'ANSM. " +
                "Ce rapport est une aide à la conformité.");
            return c.ToBytes();
        }
    }

    // ---------------- Etiquettes de lot (M7) ----------------
    public static class LotDocs
    {
        // Etiquette 100 x 50 mm : code 128 du numero de lot, materiau,
        // peremption, marquage CE.
        public static byte[] LabelPdf(Lot l, Materiau m)
        {
            PdfCanvas c = new PdfCanvas(100f, 50f, "Étiquette lot " + l.Numero,
                Store.Data.Settings.RaisonSociale);
            WorkDocs.DrawBarcode(c, l.Numero, 5, 4, 60, 9);
            c.Text(5, 15, 90, "Arial", 10, true, DocCanvas.Left, l.Numero);
            c.Text(5, 21, 90, "Arial", 9, false, DocCanvas.Left,
                "Lot : " + (m != null ? m.Libelle : "?") +
                (m != null && m.MarquageCe ? " - marquage CE" : ""));
            c.Text(5, 27, 90, "Arial", 8, false, DocCanvas.Left,
                "Fabricant : " + (m != null ? m.Fabricant : "?") + " - réf. " + (m != null ? m.Reference : "?"));
            c.Text(5, 33, 90, "Arial", 8, false, DocCanvas.Left,
                (l.PeremptionDate.Length > 0 ? "Péremption : " + WorkDocs.FmtDate(l.PeremptionDate) : "Pas de date de péremption") +
                (l.Statut == "rappele" ? " - LOT RAPPELÉ" : (l.Statut == "quarantaine" ? " - QUARANTAINE" : "")));
            return c.ToBytes();
        }
    }
}
