// Établi — AGPL-3.0
// Mises en page des documents (M8, M9, M10, M11, M16) : chaque document
// est UNE fonction jouee sur un DocCanvas (PDF ou impression GDI).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Etabli
{
    // ---------------- bon de travail, etiquette, fiche production (M8) ----------------
    public static class WorkDocs
    {
        internal static string FormatLabLine(LabSettings s)
        {
            if (s == null) return "";
            string adr = s.Adresse != null ? s.Adresse.Trim() : "";
            string cpVille = ((s.CodePostal != null ? s.CodePostal.Trim() : "") + " " +
                (s.Ville != null ? s.Ville.Trim() : "")).Trim();
            if (adr.Length > 0 && cpVille.Length > 0) return adr + " — " + cpVille;
            return adr.Length > 0 ? adr : cpVille;
        }

        // A4 portrait, Code 128 du numero, cabinet, patient, schema, lignes.
        public static void WorkOrder(Etabli.Travail t, DocCanvas c)
        {
            LabSettings s = Store.Data.Settings;
            Client cl = Store.GetClient(t.ClientId);
            Patient p = Store.GetPatient(t.PatientId);
            float y = 12;
            c.Text(15, y, 180, "Arial", 16, true, DocCanvas.Left, s.RaisonSociale);
            c.Text(15, y + 7, 180, "Arial", 8, false, DocCanvas.Left, FormatLabLine(s));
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
            if (string.IsNullOrEmpty(iso)) return "";
            DateTime d;
            string s = iso.Trim();
            if (DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out d))
                return d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            if (DateTime.TryParseExact(s,
                new string[] { "yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.fff'Z'", "o" },
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out d))
                return d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                return d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            return iso;
        }

        internal static void EnsureSpace(DocCanvas c, ref float y, float neededMm, string footerRef)
        {
            if (y + neededMm <= 277f) return;
            DrawPageFooter(c, footerRef);
            c.NewPage();
            y = 14f;
            if (!string.IsNullOrEmpty(footerRef))
            {
                c.Text(15, y, 180, "Arial", 8, false, DocCanvas.Right, footerRef + " (suite)");
                y += 6f;
            }
        }

        internal static void DrawPageFooter(DocCanvas c, string footerRef)
        {
            string txt = (string.IsNullOrEmpty(footerRef) ? "" : footerRef + " — ") +
                "Page " + c.PageCount.ToString(CultureInfo.InvariantCulture);
            c.Text(15, 286f, 180, "Arial", 7, false, DocCanvas.Right, txt);
        }

        internal static void TextWrappedPaged(DocCanvas c, float x, ref float y, float w,
            string font, float sizePt, bool bold, string text, string footerRef)
        {
            List<string> lines = c.WrapLines(text, w, font, sizePt, bold);
            float lh = DocCanvas.LineHeightMm(sizePt);
            foreach (string line in lines)
            {
                EnsureSpace(c, ref y, lh, footerRef);
                if (line.Length > 0) c.Text(x, y, w, font, sizePt, bold, DocCanvas.Left, line);
                y += lh;
            }
        }
    }

    // ---------------- BL et tournees (M10) ----------------
    public static class DeliveryDocs
    {
        public static void BonLivraison(BonLivraison bl, DocCanvas c)
        {
            LabSettings s = Store.Data.Settings;
            Client cl = Store.GetClient(bl.ClientId);
            string footerRef = "BL " + bl.Numero;
            c.Text(15, 12, 120, "Arial", 14, true, DocCanvas.Left, s.RaisonSociale);
            c.Text(120, 12, 75, "Arial", 12, true, DocCanvas.Right, "BON DE LIVRAISON");
            float y = 20f;
            WorkDocs.TextWrappedPaged(c, 15, ref y, 180, "Arial", 9, false,
                (cl != null ? cl.Nom + " — " + cl.AdresseFacturation + " — " + cl.Ville : "?"), footerRef);
            y += 1.5f;
            c.Text(15, y, 90, "Arial", 9, false, DocCanvas.Left, "BL " + bl.Numero);
            c.Text(105, y, 90, "Arial", 9, false, DocCanvas.Left, "Date : " + WorkDocs.FmtDate(bl.Date));
            y += 7f;
            c.Rect(15, y, 180, 0.4f, false);
            y += 6f;
            c.Text(15, y, 95, "Arial", 9, true, DocCanvas.Left, "Travail");
            c.Text(112, y, 60, "Arial", 9, true, DocCanvas.Left, "Désignation");
            c.Text(175, y, 20, "Arial", 9, true, DocCanvas.Right, "Prix HT");
            y += 6f;
            foreach (BonLigne l in bl.Lignes)
            {
                List<string> dLines = c.WrapLines(l.Libelle ?? "", 60, "Arial", 8, false);
                float rowH = Math.Max(DocCanvas.LineHeightMm(9), dLines.Count * DocCanvas.LineHeightMm(8)) + 1f;
                WorkDocs.EnsureSpace(c, ref y, rowH, footerRef);
                c.Text(15, y, 95, "Arial", 9, false, DocCanvas.Left, l.TravailNumero);
                c.TextWrapped(112, y, 60, "Arial", 8, false, l.Libelle ?? "");
                c.Text(175, y, 20, "Arial", 9, false, DocCanvas.Right,
                    (l.PrixHtCents / 100m).ToString("0.00", CultureInfo.InvariantCulture) + " EUR");
                y += rowH;
            }
            y += 4f;
            string modeTxt;
            if (bl.Mode == "transporteur")
                modeTxt = "Transporteur : " + bl.Transporteur + " — suivi : " + bl.NumeroSuivi;
            else if (bl.Mode == "tournee")
                modeTxt = "Tournée : " + bl.TourneeId;
            else
                modeTxt = "Remis à : " + bl.RemisA;
            WorkDocs.TextWrappedPaged(c, 15, ref y, 180, "Arial", 9, false, modeTxt, footerRef);
            if (c.PageCount > 1) WorkDocs.DrawPageFooter(c, footerRef);
        }

        // Feuille de route : arrets ordonnes, colis par arret.
        public static void RouteSheet(Tournee tr, DateTime day, List<BonLivraison> bons, DocCanvas c)
        {
            string footerRef = "Feuille de route — " + tr.Nom;
            c.Text(15, 12, 180, "Arial", 14, true, DocCanvas.Left,
                "Feuille de route — " + tr.Nom + " — " + day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
            float y = 24;
            foreach (Arret a in tr.Arrets)
            {
                Client cl = Store.GetClient(a.ClientId);
                WorkDocs.EnsureSpace(c, ref y, 12f, footerRef);
                c.Text(15, y, 180, "Arial", 11, true, DocCanvas.Left,
                    (cl != null ? cl.Nom : "?") + " — " + a.Creneau);
                y += 6;
                foreach (BonLivraison bl in bons.Where(b => b.ClientId == a.ClientId))
                {
                    foreach (BonLigne l in bl.Lignes)
                    {
                        WorkDocs.TextWrappedPaged(c, 23, ref y, 170, "Arial", 9, false,
                            "[ ] " + l.TravailNumero + " — " + l.Libelle, footerRef);
                    }
                }
                y += 4;
            }
            if (c.PageCount > 1) WorkDocs.DrawPageFooter(c, footerRef);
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
            string footerRef = !string.IsNullOrEmpty(d.Numero) ? "Déclaration " + d.Numero : "Déclaration " + s.TravailNumero;
            float y = 12;
            c.Text(15, y, 180, "Arial", 15, true, DocCanvas.Left, "DÉCLARATION DE CONFORMITÉ");
            c.Text(15, y + 7, 180, "Arial", 8, false, DocCanvas.Left,
                "Dispositif médical sur mesure — Règlement (UE) 2017/745, Annexe XIII");
            y += 16;
            c.Rect(15, y, 180, 0.4f, false);
            y += 6;
            y = Kv(c, y, "Fabricant", s.FabricantNom, footerRef);
            y = Kv(c, y, "Adresse du fabricant", s.FabricantAdresse, footerRef);
            WorkDocs.EnsureSpace(c, ref y, 6f, footerRef);
            c.Text(15, y, 180, "Arial", 9, true, DocCanvas.Left, "Sites de fabrication :");
            y += DocCanvas.LineHeightMm(9);
            foreach (SiteFab site in s.Sites)
            {
                string sAdr = site.Adresse != null ? site.Adresse.Trim() : "";
                string sPays = site.Pays != null ? site.Pays.Trim() : "";
                string sVal = sAdr.Length > 0 && sPays.Length > 0 ? (sAdr + ", " + sPays) : (sAdr.Length > 0 ? sAdr : sPays);
                y = Kv(c, y, "  — " + site.Nom, sVal, footerRef);
            }
            if (s.SousTraitants.Length > 0) y = Kv(c, y, "Sous-traitant(s)", s.SousTraitants, footerRef);
            y = Kv(c, y, "Identification du dispositif", s.TravailNumero + " — " + s.Designation, footerRef);
            y = Kv(c, y, "Dents", s.Dents, footerRef);
            y = Kv(c, y, "Quantité", s.Quantite, footerRef);
            WorkDocs.EnsureSpace(c, ref y, 6f, footerRef);
            c.Text(15, y, 180, "Arial", 9, true, DocCanvas.Left, "Matériaux :");
            y += DocCanvas.LineHeightMm(9);
            foreach (SnapMateriau m in s.Materiaux)
            {
                y = Kv(c, y, "  — " + m.Nom,
                    (m.Fabricant.Length > 0 ? "fab. " + m.Fabricant + " " : "") +
                    (m.Reference.Length > 0 ? "réf. " + m.Reference + " " : "") +
                    "lot " + m.Lot + (m.MarquageCe ? " — marquage CE" : "") +
                    (m.UdiDi.Length > 0 ? " — UDI-DI " + m.UdiDi : ""), footerRef);
            }
            y = Kv(c, y, "Patient", s.PatientCode + (s.PatientNom.Length > 0 ? " (" + s.PatientNom + ")" : ""), footerRef);
            y = Kv(c, y, "Praticien", s.PraticienNom + (s.PraticienRpps.Length > 0 ? " — RPPS " + s.PraticienRpps : ""), footerRef);
            y = Kv(c, y, "Établissement", s.Etablissement, footerRef);
            y = Kv(c, y, "Caractéristiques prescrites", s.Caracteristiques, footerRef);
            y += 2;
            WorkDocs.EnsureSpace(c, ref y, 10f, footerRef);
            c.Rect(15, y, 180, 0.3f, false);
            y += 4;
            WorkDocs.TextWrappedPaged(c, 15, ref y, 180, "Arial", 9, false,
                "Le dispositif est destiné à l'usage exclusif du patient identifié ci-dessus.", footerRef);
            y += 1.5f;
            WorkDocs.TextWrappedPaged(c, 15, ref y, 180, "Arial", 9, false, s.TexteDeclaration, footerRef);
            y += 2.5f;
            if (s.ExigencesNonSatisfaites.Length > 0)
            {
                y = Kv(c, y, "Exigences non satisfaites (motifs)", s.ExigencesNonSatisfaites, footerRef);
                y += 1.5f;
            }
            if (s.ExigencesNotifie.Length > 0)
            {
                y = Kv(c, y, "Organisme notifié", s.ExigencesNotifie, footerRef);
                y += 1.5f;
            }
            if (s.NumeroAnsm.Length > 0)
                y = Kv(c, y, "Déclaration d'activité ANSM", s.NumeroAnsm +
                    (s.DateAnsm.Length > 0 ? " (déclarée le " + s.DateAnsm + ")" : ""), footerRef);
            string dateFab = !string.IsNullOrEmpty(d.SigneUtc)
                ? WorkDocs.FmtDate(d.SigneUtc)
                : WorkDocs.FmtDate(Clock.Today());
            string lieuDate = s.LieuFabrication ?? "";
            if (!string.IsNullOrEmpty(dateFab) && !lieuDate.Contains(", le "))
                lieuDate = (lieuDate.Length > 0 ? lieuDate + ", le " : "Le ") + dateFab;
            y = Kv(c, y, "Lieu et date de fabrication", lieuDate, footerRef);
            y += 3;
            WorkDocs.EnsureSpace(c, ref y, 28f, footerRef);
            WorkDocs.TextWrappedPaged(c, 15, ref y, 180, "Arial", 9, true,
                "Signé par : " + d.SignataireNom + " — le " + WorkDocs.FmtDate(d.SigneUtc), footerRef);
            y += 2;
            WorkDocs.EnsureSpace(c, ref y, 22f, footerRef);
            if (!string.IsNullOrEmpty(d.Numero))
            {
                WorkDocs.DrawBarcode(c, d.Numero, 15, y, 70, 12);
                y += 16;
            }
            WorkDocs.TextWrappedPaged(c, 15, ref y, 180, "Arial", 7, false,
                "Texte fourni à titre d'aide ; il appartient au fabricant de le valider (voir la documentation du logiciel).",
                footerRef);
            if (c.PageCount > 1) WorkDocs.DrawPageFooter(c, footerRef);
        }

        private static float Kv(DocCanvas c, float y, string key, string val, string footerRef)
        {
            List<string> kLines = c.WrapLines(key ?? "", 54f, "Arial", 9, true);
            List<string> vLines = c.WrapLines(val ?? "", 123f, "Arial", 9, false);
            float lh = DocCanvas.LineHeightMm(9);
            int maxLines = Math.Max(kLines.Count, vLines.Count);
            float totalH = maxLines * lh;
            if (y + totalH <= 277f || totalH > 240f)
            {
                for (int i = 0; i < maxLines; i++)
                {
                    WorkDocs.EnsureSpace(c, ref y, lh, footerRef);
                    if (i < kLines.Count && kLines[i].Length > 0)
                        c.Text(15, y, 54, "Arial", 9, true, DocCanvas.Left, kLines[i]);
                    if (i < vLines.Count && vLines[i].Length > 0)
                        c.Text(72, y, 123, "Arial", 9, false, DocCanvas.Left, vLines[i]);
                    y += lh;
                }
            }
            else
            {
                WorkDocs.EnsureSpace(c, ref y, totalH, footerRef);
                for (int i = 0; i < maxLines; i++)
                {
                    if (i < kLines.Count && kLines[i].Length > 0)
                        c.Text(15, y, 54, "Arial", 9, true, DocCanvas.Left, kLines[i]);
                    if (i < vLines.Count && vLines[i].Length > 0)
                        c.Text(72, y, 123, "Arial", 9, false, DocCanvas.Left, vLines[i]);
                    y += lh;
                }
            }
            return y + 1.2f;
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
            string footerRef = "Traçabilité " + d.Numero;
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
                y = Kv(c, y, "Cabinet", cl != null ? cl.Nom : "?", footerRef);
                y = Kv(c, y, "Patient", p != null ? p.Code : "?", footerRef);
                y = Kv(c, y, "Travail", t.Numero, footerRef);
                y = Kv(c, y, "Désignation", s.Designation, footerRef);
                y = Kv(c, y, "Dents", s.Dents, footerRef);
                StringBuilder mats = new StringBuilder();
                foreach (SnapMateriau m in s.Materiaux)
                    mats.Append(m.Nom).Append(" (lot ").Append(m.Lot).Append("), ");
                y = Kv(c, y, "Matériaux et lots", mats.ToString().TrimEnd(' ', ','), footerRef);
                y = Kv(c, y, "Site de fabrication", s.LieuFabrication, footerRef);
                y = Kv(c, y, "Date", WorkDocs.FmtDate(t.DateLivraisonReelle != "" ? t.DateLivraisonReelle : t.DateLivraisonPromise), footerRef);
                y = Kv(c, y, "Déclaration", d.Numero, footerRef);
                y += 2;
            }
            y += 3;
            WorkDocs.TextWrappedPaged(c, 15, ref y, 180, "Arial", 8, false,
                "Conformité : " + s.TexteDeclaration, footerRef);
            y += 2;
            WorkDocs.TextWrappedPaged(c, 15, ref y, 180, "Arial", 8, false,
                "Conservation du dossier : 10 ans (15 ans pour dispositif implantable). " +
                "Ce document doit être conservé dans le dossier du patient.", footerRef);
            y += 3;
            WorkDocs.EnsureSpace(c, ref y, 16f, footerRef);
            WorkDocs.DrawBarcode(c, travaux.Count > 0 ? travaux[0].Numero : d.Numero, 15, y, 70, 12);
            if (c.PageCount > 1) WorkDocs.DrawPageFooter(c, footerRef);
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
            CultureInfo fr = CultureInfo.GetCultureInfo("fr-FR");
            LabSettings s = Store.Data.Settings;
            Client cl = Store.GetClient(f.ClientId);
            bool isAvoir = f.TypeFacture == "avoir";
            long sign = isAvoir ? -1L : 1L;
            string footerRef = (isAvoir ? "Avoir " : "Facture ") + f.Numero;
            float y = 12;
            c.Text(15, y, 120, "Arial", 14, true, DocCanvas.Left, s.RaisonSociale);
            c.Text(140, y, 55, "Arial", 16, true, DocCanvas.Right,
                isAvoir ? "AVOIR" : "FACTURE");
            y += 7;
            c.Text(15, y, 120, "Arial", 8, false, DocCanvas.Left,
                (s.FormeJuridique.Length > 0 ? s.FormeJuridique + " — " : "") +
                (s.Capital.Length > 0 ? "capital " + s.Capital + " — " : "") +
                "SIRET " + s.Siret);
            y += 5;
            c.Text(15, y, 120, "Arial", 8, false, DocCanvas.Left, WorkDocs.FormatLabLine(s));
            y += 12;
            c.Text(15, y, 90, "Arial", 9, true, DocCanvas.Left, "Client :");
            c.Text(15, y + 5, 90, "Arial", 9, false, DocCanvas.Left, cl != null ? cl.Nom : "?");
            c.Text(15, y + 10, 90, "Arial", 9, false, DocCanvas.Left, cl != null ? cl.AdresseFacturation : "");
            c.Text(105, y, 90, "Arial", 9, false, DocCanvas.Left, "N° : " + f.Numero);
            c.Text(105, y + 5, 90, "Arial", 9, false, DocCanvas.Left,
                "Émission : " + WorkDocs.FmtDate(f.DateEmission));
            c.Text(105, y + 10, 90, "Arial", 9, false, DocCanvas.Left,
                "Échéance : " + WorkDocs.FmtDate(f.DateEcheance));
            float infoBottom = y + 15;
            if (isAvoir && !string.IsNullOrEmpty(f.AvoirDe))
            {
                Facture orig = Store.Data.Factures.FirstOrDefault(x => x.Id == f.AvoirDe);
                string origNum = orig != null ? orig.Numero : f.AvoirDe;
                c.Text(105, infoBottom, 90, "Arial", 9, true, DocCanvas.Left,
                    "Avoir de la facture n° " + origNum);
                infoBottom += 5;
            }
            if (f.AdresseLivraison.Length > 0)
            {
                c.Text(15, infoBottom, 180, "Arial", 8, false, DocCanvas.Left,
                    "Adresse de livraison : " + f.AdresseLivraison);
                infoBottom += 5;
            }
            y = infoBottom + 3;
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
                List<string> desigLines = c.WrapLines(l.Designation ?? "", 73, "Arial", 8, false);
                float rowH = Math.Max(5f, desigLines.Count * DocCanvas.LineHeightMm(8) + 0.8f);
                WorkDocs.EnsureSpace(c, ref y, rowH + (l.MentionTva.Length > 0 ? 4.5f : 0f), footerRef);
                c.TextWrapped(15, y, 73, "Arial", 8, false, l.Designation ?? "");
                c.Text(90, y, 14, "Arial", 8, false, DocCanvas.Left, l.Quantite.ToString(CultureInfo.InvariantCulture));
                c.Text(105, y, 20, "Arial", 8, false, DocCanvas.Right,
                    ((sign * l.PrixHtCents) / 100m).ToString("0.00", fr));
                c.Text(125, y, 15, "Arial", 8, false, DocCanvas.Right,
                    l.RemiseBp > 0 ? (l.RemiseBp / 100m).ToString("0.0", fr) + "%" : "");
                c.Text(140, y, 20, "Arial", 8, false, DocCanvas.Right,
                    ((sign * l.TotalHtCents) / 100m).ToString("0.00", fr));
                c.Text(160, y, 20, "Arial", 8, false, DocCanvas.Right,
                    (l.RegimeTva != "exonere_261_4_1" && l.RegimeTva != "franchise_293b")
                        ? Store.TvaLabel(l.TvaBp) : "exo.");
                c.Text(178, y, 17, "Arial", 7, false, DocCanvas.Right,
                    l.RegimeTva == "exonere_261_4_1" ? "261-4-1" :
                    l.RegimeTva == "franchise_293b" ? "293 B" :
                    l.RegimeTva == "normal" ? "normal" : l.RegimeTva);
                y += rowH;
                if (l.MentionTva.Length > 0)
                {
                    WorkDocs.TextWrappedPaged(c, 15, ref y, 175, "Arial", 7, false, "   " + l.MentionTva, footerRef);
                }
            }
            y += 3;
            WorkDocs.EnsureSpace(c, ref y, 24f, footerRef);
            c.Rect(15, y, 180, 0.3f, false);
            y += 5;
            c.Text(120, y, 45, "Arial", 10, true, DocCanvas.Left, "Total HT");
            c.Text(165, y, 30, "Arial", 10, false, DocCanvas.Right, ((sign * f.TotalHt) / 100m).ToString("0.00", fr) + " EUR");
            y += 6;
            c.Text(120, y, 45, "Arial", 10, true, DocCanvas.Left, "Total TVA");
            c.Text(165, y, 30, "Arial", 10, false, DocCanvas.Right, ((sign * f.TotalTva) / 100m).ToString("0.00", fr) + " EUR");
            y += 6;
            c.Text(120, y, 45, "Arial", 11, true, DocCanvas.Left, "TOTAL TTC");
            c.Text(165, y, 30, "Arial", 11, true, DocCanvas.Right, ((sign * f.TotalTtc) / 100m).ToString("0.00", fr) + " EUR");
            y += 10;
            WorkDocs.TextWrappedPaged(c, 15, ref y, 180, "Arial", 7, false,
                f.MentionsLegales.Replace("\n", " — "), footerRef);
            if (c.PageCount > 1) WorkDocs.DrawPageFooter(c, footerRef);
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
            string footerRef = "Relance " + f.Numero;
            float y = 12;
            c.Text(15, y, 180, "Arial", 12, true, DocCanvas.Left, s.RaisonSociale);
            y += 8;
            c.Text(15, y, 180, "Arial", 9, false, DocCanvas.Left, WorkDocs.FormatLabLine(s));
            y += 12;
            c.Text(15, y, 180, "Arial", 11, true, DocCanvas.Left, "RELANCE — FACTURE " + f.Numero);
            y += 8;
            c.Text(15, y, 180, "Arial", 9, false, DocCanvas.Left, cl != null ? cl.Nom : "?");
            y += 10;
            c.Text(15, y, 180, "Arial", 9, false, DocCanvas.Left, "Madame, Monsieur,");
            y += 8;
            WorkDocs.TextWrappedPaged(c, 15, ref y, 180, "Arial", 9, false,
                "Sauf erreur de notre part, la facture " + f.Numero + " du " +
                WorkDocs.FmtDate(f.DateEmission) + " d'un montant de " +
                (f.TotalTtc / 100m).ToString("0.00", CultureInfo.InvariantCulture) + " EUR, échue le " +
                WorkDocs.FmtDate(f.DateEcheance) + ", demeure impayée.", footerRef);
            y += 4;
            WorkDocs.TextWrappedPaged(c, 15, ref y, 180, "Arial", 9, false,
                "Nous vous prions de bien vouloir procéder à son règlement. En cas de règlement déjà effectué, " +
                "veuillez nous en excuser et nous le signaler.", footerRef);
            y += 4;
            WorkDocs.TextWrappedPaged(c, 15, ref y, 180, "Arial", 9, false,
                "Pénalités de retard : " + s.TextePenalitesRetard + ". Indemnité forfaitaire de recouvrement : " +
                (s.IndemniteRecouvrementCents / 100m).ToString("0.00", CultureInfo.InvariantCulture) + " EUR.", footerRef);
            y += 6;
            c.Text(15, y, 180, "Arial", 9, false, DocCanvas.Left, "Nous vous remercions de votre confiance.");
            y += 10;
            c.Text(15, y, 180, "Arial", 9, false, DocCanvas.Left, s.RaisonSociale);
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
