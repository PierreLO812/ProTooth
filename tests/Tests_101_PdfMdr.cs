// Établi — AGPL-3.0
// Tests de non-régression v1.0.1 — Domaine D (PDF, encodage octal, MDR).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Etabli.Tests
{
    public partial class Tests
    {
        // Decodeur PDF octal + WinAnsi (cp1252) independant de ExtractPdfText.
        private static string DecodePdfOctalWinAnsi(byte[] pdf)
        {
            Encoding cp1252 = Encoding.GetEncoding(1252);
            string raw = Encoding.ASCII.GetString(pdf);
            StringBuilder outText = new StringBuilder();
            int i = 0;
            while (i < raw.Length)
            {
                int open = raw.IndexOf('(', i);
                if (open < 0) break;
                int j = open + 1;
                List<byte> bytes = new List<byte>();
                bool closed = false;
                while (j < raw.Length)
                {
                    char ch = raw[j];
                    if (ch == '\\')
                    {
                        if (j + 1 >= raw.Length) break;
                        char n = raw[j + 1];
                        if (n >= '0' && n <= '7')
                        {
                            int val = 0;
                            int digits = 0;
                            while (j + 1 < raw.Length && digits < 3 && raw[j + 1] >= '0' && raw[j + 1] <= '7')
                            {
                                val = val * 8 + (raw[j + 1] - '0');
                                j++;
                                digits++;
                            }
                            j++;
                            bytes.Add((byte)(val & 0xFF));
                            continue;
                        }
                        bytes.Add((byte)n);
                        j += 2;
                        continue;
                    }
                    if (ch == ')') { closed = true; j++; break; }
                    bytes.Add((byte)(ch & 0xFF));
                    j++;
                }
                if (!closed) break;
                if (j + 3 <= raw.Length && raw[j] == ' ' && raw[j + 1] == 'T' && raw[j + 2] == 'j')
                {
                    outText.Append(cp1252.GetString(bytes.ToArray())).Append('\n');
                }
                i = j;
            }
            return outText.ToString();
        }

        // Ancien decodeur decimal (pour test negatif : ne doit PAS retrouver "É" dans un PDF octal valide).
        private static string DecodePdfDecimalWrong(byte[] pdf)
        {
            Encoding cp1252 = Encoding.GetEncoding(1252);
            string raw = Encoding.ASCII.GetString(pdf);
            StringBuilder outText = new StringBuilder();
            int i = 0;
            while (i < raw.Length)
            {
                int open = raw.IndexOf('(', i);
                if (open < 0) break;
                int j = open + 1;
                List<byte> bytes = new List<byte>();
                bool closed = false;
                while (j < raw.Length)
                {
                    char ch = raw[j];
                    if (ch == '\\')
                    {
                        if (j + 1 >= raw.Length) break;
                        char n = raw[j + 1];
                        if (n >= '0' && n <= '9')
                        {
                            int val = 0;
                            int digits = 0;
                            while (j + 1 < raw.Length && digits < 3 && raw[j + 1] >= '0' && raw[j + 1] <= '9')
                            {
                                val = val * 10 + (raw[j + 1] - '0');
                                j++;
                                digits++;
                            }
                            j++;
                            bytes.Add((byte)(val & 0xFF));
                            continue;
                        }
                        bytes.Add((byte)n);
                        j += 2;
                        continue;
                    }
                    if (ch == ')') { closed = true; j++; break; }
                    bytes.Add((byte)(ch & 0xFF));
                    j++;
                }
                if (!closed) break;
                if (j + 3 <= raw.Length && raw[j] == ' ' && raw[j + 1] == 'T' && raw[j + 2] == 'j')
                {
                    outText.Append(cp1252.GetString(bytes.ToArray())).Append('\n');
                }
                i = j;
            }
            return outText.ToString();
        }

        // --------------------------------------------------------------
        // T58 (B4) : Echappements PDF octaux WinAnsi (cp1252) sur tous les PDF.
        // --------------------------------------------------------------
        private static void T58PdfOctalEncodingB4()
        {
            // (a) Test direct sur octets bruts pour "é" et table WinAnsi cp1252 codee en dur
            PdfCanvas cSingle = new PdfCanvas(210, 297, "Déclaration Établi", "Laboratoire Étoile");
            cSingle.Text(15, 20, 100, "Arial", 10, false, DocCanvas.Left, "é");
            string rawSingle = Encoding.ASCII.GetString(cSingle.ToBytes());
            Check(rawSingle.Contains("(\\351) Tj"), "T58 (a) octets bruts contiennent (\\351) Tj pour 'é'");
            Check(!rawSingle.Contains("(\\233) Tj"), "T58 (a) octets bruts ne contiennent pas (\\233) Tj");
            Check(rawSingle.Contains("/Title (D\\351claration \\311tabli)"),
                "T58 (a) /Info /Title encode en octal");
            Check(rawSingle.Contains("/Author (Laboratoire \\311toile)"),
                "T58 (a) /Info /Author encode en octal");

            // Table WinAnsi cp1252 ecrite en dur (sans appeler WinAnsiByte)
            char[] chars = new char[]
            {
                'à','â','ä','ç','é','è','ê','ë','î','ï','ô','ö','ù','û','ü','ÿ',
                'Ÿ','œ','Œ','€','«','»','—','–','’','À','É','È','Ê','Ç','°','²'
            };
            int[] cp1252Bytes = new int[]
            {
                224,226,228,231,233,232,234,235,238,239,244,246,249,251,252,255,
                159,156,140,128,171,187,151,150,146,192,201,200,202,199,176,178
            };
            for (int idx = 0; idx < chars.Length; idx++)
            {
                PdfCanvas cc = new PdfCanvas(100, 50, "T58", "Test");
                cc.Text(5, 10, 80, "Arial", 10, false, DocCanvas.Left, chars[idx].ToString());
                byte[] pdfBytes = cc.ToBytes();
                string raw = Encoding.ASCII.GetString(pdfBytes);
                string oct = "\\" + Convert.ToString(cp1252Bytes[idx], 8).PadLeft(3, '0');
                Check(raw.Contains("(" + oct + ") Tj"),
                    "T58 table cp1252 '" + chars[idx] + "' -> " + oct);
                string dec = DecodePdfOctalWinAnsi(pdfBytes);
                Check(dec.Contains(chars[idx].ToString()),
                    "T58 aller-retour decodeur octal independant pour '" + chars[idx] + "'");
            }

            // (b) Tous les PDF metier : Declaration, Facture, Avoir, Tracabilite, BL, Relance, Etiquette lot
            Client cl = StdSetup();
            cl.Nom = "Cabinet d'Orthopédie Côté-Étoile";
            Store.SaveClient(cl);
            Patient pat = Store.SavePatient(new Patient
            {
                ClientId = cl.Id,
                Nom = "Élodie",
                Prenom = "Béranger",
                Initiales = "ÉB"
            });
            Prescripteur pr = Store.SavePrescripteur(new Prescripteur
            {
                ClientId = cl.Id,
                Nom = "Dr Hélène Château",
                Rpps = "10009998887"
            });
            Materiau mat = AddMateriau("Zircone Éclatée", "Z58", true);
            Lot lot = AddLot(mat, "LOT-E58", "2027-06-30", 10000);
            Produit prod = AddProduit("P58", "Couronne céramo-métallique", 12000, true, false, 48, "dent");
            List<LigneTravail> lignes = new List<LigneTravail>();
            lignes.Add(new LigneTravail
            {
                ProduitId = prod.Id,
                Designation = prod.Libelle,
                Dents = "21",
                Teinte = "A2",
                Materiau = mat.Libelle,
                Quantite = 1,
                PrixHtCents = prod.PrixHtCents,
                TvaBp = prod.TvaBp,
                RegimeTva = prod.RegimeTva
            });
            Travail tr = Store.CreateWork(cl.Id, pat.Id, pr.Id, lignes, FixedNow, "Teinte A2, polissage miroir à l'émeri", "manuel");
            Store.UseLot(tr.Id, Store.LinesFor(tr.Id)[0].Id, lot.Id, 1000, "");

            // 1. DeclarationPdf
            Declaration prep = Store.GenerateDeclaration(tr.Id, "");
            Declaration decl = Store.SignDeclaration(prep, _uGerant);
            byte[] declPdf = MdrDocs.DeclarationPdf(decl, tr);
            string declText = DecodePdfOctalWinAnsi(declPdf);
            Check(declText.Contains("DÉCLARATION DE CONFORMITÉ"), "T58 (b) DeclarationPdf contient DÉCLARATION DE CONFORMITÉ");
            Check(declText.Contains("Règlement (UE) 2017/745"), "T58 (b) DeclarationPdf contient Règlement (UE) 2017/745");
            Check(declText.Contains("Élodie Béranger"), "T58 (b) DeclarationPdf contient patient accentué");

            // 2. TraceabilityPdf
            byte[] tracePdf = Store.TraceabilitySheet(tr.Id);
            string traceText = DecodePdfOctalWinAnsi(tracePdf);
            Check(traceText.Contains("FICHE DE TRAÇABILITÉ PATIENT"), "T58 (b) TraceabilityPdf contient TRAÇABILITÉ");
            Check(traceText.Contains("Règlement (UE) 2017/745"), "T58 (b) TraceabilityPdf contient Règlement");
            Check(traceText.Contains("Cabinet d'Orthopédie Côté-Étoile"), "T58 (b) TraceabilityPdf contient cabinet accentué");

            // 3. Bon de livraison
            Store.SetWorkStatus(tr.Id, "planifie", "");
            Store.SetWorkStatus(tr.Id, "en_cours", "");
            Store.SetWorkStatus(tr.Id, "controle", "");
            Store.SetWorkStatus(tr.Id, "pret", "");
            BonLivraison bl = Store.CreateBonLivraison(cl.Id, new List<string> { tr.Id });
            Store.SetBonMode(bl, "remise", "", "", "Secrétariat Étoile", "");
            PdfCanvas blCanvas = new PdfCanvas(210, 297, "BL " + bl.Numero, Store.Data.Settings.RaisonSociale);
            DeliveryDocs.BonLivraison(bl, blCanvas);
            string blText = DecodePdfOctalWinAnsi(blCanvas.ToBytes());
            Check(blText.Contains("Désignation"), "T58 (b) BonLivraison contient Désignation");
            Check(blText.Contains("Cabinet d'Orthopédie Côté-Étoile"), "T58 (b) BonLivraison contient cabinet accentué");

            // 4. Facture et Avoir
            Store.DeliverBon(bl, "");
            Facture draft = Store.DraftMonthlyInvoice(cl.Id, "2026-03");
            Facture inv = Store.IssueInvoice(draft);
            byte[] invPdf = BillingDocs.InvoicePdf(inv);
            string invText = DecodePdfOctalWinAnsi(invPdf);
            Check(invText.Contains("Émission"), "T58 (b) InvoicePdf contient Émission");
            Check(invText.Contains("Échéance"), "T58 (b) InvoicePdf contient Échéance");
            Check(invText.Contains("Couronne céramo-métallique"), "T58 (b) InvoicePdf contient désignation accentuée");

            Facture av = Store.CreateCreditNote(inv.Id, new List<FactureLigne>(inv.Lignes), "Remise commerciale été");
            byte[] avPdf = BillingDocs.InvoicePdf(av);
            string avText = DecodePdfOctalWinAnsi(avPdf);
            Check(avText.Contains("AVOIR"), "T58 (b) Avoir PDF contient AVOIR");
            Check(avText.Contains("Émission"), "T58 (b) Avoir PDF contient Émission");

            // 5. Relance
            byte[] remPdf = BillingDocs.ReminderPdf(inv);
            string remText = DecodePdfOctalWinAnsi(remPdf);
            Check(remText.Contains("échue"), "T58 (b) ReminderPdf contient échue");
            Check(remText.Contains("Pénalités de retard"), "T58 (b) ReminderPdf contient Pénalités");

            // 6. Etiquette de lot
            byte[] lotPdf = LotDocs.LabelPdf(lot, mat);
            string lotText = DecodePdfOctalWinAnsi(lotPdf);
            Check(lotText.Contains("Péremption"), "T58 (b) LotDocs.LabelPdf contient Péremption");
            Check(lotText.Contains("Zircone Éclatée"), "T58 (b) LotDocs.LabelPdf contient matériau accentué");

            // (c) Test negatif : l'ancien decodeur decimal ne doit PAS retrouver "É" dans declPdf
            string wrongDecoded = DecodePdfDecimalWrong(declPdf);
            Check(!wrongDecoded.Contains("DÉCLARATION"),
                "T58 (c) test negatif : le decodeur decimal ne retrouve pas DÉCLARATION dans un PDF octal");
            Check(!wrongDecoded.Contains("Élodie"),
                "T58 (c) test negatif : le decodeur decimal ne retrouve pas Élodie");
        }

        // Enregistreur d'appels DocCanvas pour verifier retour a la ligne,
        // non-depassement, pagination et absence de chevauchement vertical.
        private class RecordedText
        {
            public int Page;
            public float X, Y, W, SizePt;
            public bool Bold;
            public string Text;
        }

        private class RecordingDocCanvas : DocCanvas
        {
            public List<RecordedText> Calls = new List<RecordedText>();
            public RecordingDocCanvas(float w, float h)
            {
                WidthMm = w;
                HeightMm = h;
                _page = 1;
                PageCount = 1;
            }
            public override void Text(float xMm, float yMm, float wMm, string font,
                float sizePt, bool bold, int align, string text)
            {
                Calls.Add(new RecordedText
                {
                    Page = _page,
                    X = xMm,
                    Y = yMm,
                    W = wMm,
                    SizePt = sizePt,
                    Bold = bold,
                    Text = text ?? ""
                });
            }
            public override void Line(float x1, float y1, float x2, float y2, float widthPt) { }
            public override void Rect(float xMm, float yMm, float wMm, float hMm, bool fill) { }
            public override void Image(byte[] jpeg, float xMm, float yMm, float wMm, float hMm) { }
            public override void NewPage()
            {
                _page++;
                PageCount++;
            }
            public override byte[] ToBytes() { return new byte[0]; }
        }

        // --------------------------------------------------------------
        // T69 (M10) : Declaration MDR — retour a la ligne, pagination,
        // lieu et date de fabrication, caracteristiques obligatoires.
        // --------------------------------------------------------------
        private static void T69MdrDeclarationWrapM10()
        {
            Client cl = StdSetup();
            Patient pat = Store.SavePatient(new Patient { ClientId = cl.Id, Nom = "Durand", Prenom = "Élise", Initiales = "ÉD" });
            Prescripteur pr = Store.SavePrescripteur(new Prescripteur { ClientId = cl.Id, Nom = "Dr Martin", Rpps = "10001234567" });
            Produit prod = AddProduit("P69", "Couronne zircone multicouche haute translucidité", 12000, true, false, 48, "dent");

            // 12 materiaux pour declencher la pagination (2 pages)
            List<Materiau> mats = new List<Materiau>();
            List<Lot> lots = new List<Lot>();
            for (int i = 1; i <= 12; i++)
            {
                Materiau m = AddMateriau("Matériau biocompatible zircone céramique n°" + i + " translucide", "REF-M69-" + i, true);
                m.Fabricant = "Fabricant Européen Médical SA";
                m.UdiDi = "03760000000" + i.ToString("00", CultureInfo.InvariantCulture);
                Store.SaveMateriau(m);
                mats.Add(m);
                lots.Add(AddLot(m, "LOT69-" + i.ToString("00", CultureInfo.InvariantCulture), "2028-01-01", 5000));
            }

            // Travail SANS instructions saisies : Caracteristiques doit etre pre-rempli depuis les lignes
            List<LigneTravail> lignes = new List<LigneTravail>();
            lignes.Add(new LigneTravail
            {
                ProduitId = prod.Id,
                Designation = prod.Libelle,
                Dents = "11, 21",
                Teinte = "A2",
                Materiau = mats[0].Libelle,
                Quantite = 2,
                PrixHtCents = prod.PrixHtCents,
                TvaBp = prod.TvaBp,
                RegimeTva = prod.RegimeTva
            });
            Travail tr = Store.CreateWork(cl.Id, pat.Id, pr.Id, lignes, FixedNow, "", "manuel");
            string lineId = Store.LinesFor(tr.Id)[0].Id;
            for (int i = 0; i < lots.Count; i++)
                Store.UseLot(tr.Id, lineId, lots[i].Id, 100, "");

            // Texte de conformite de > 400 caracteres
            string longText =
                "Le fabricant soussigné déclare solennellement que le dispositif médical sur mesure mentionné ci-dessus " +
                "est destiné à l'usage exclusif d'un patient identifié par sa prescription nominative, et qu'il satisfait " +
                "aux exigences générales de sécurité et de performance énoncées à l'Annexe I du règlement (UE) 2017/745. " +
                "Les éventuelles exigences non satisfaites en totalité ainsi que leurs motifs cliniques sont détaillés ci-après. " +
                "La présente déclaration est établie conformément à l'Annexe XIII dudit règlement et conservée dix ans.";
            Check(longText.Length > 400, "T69 texte de test > 400 caracteres (" + longText.Length + ")");
            Store.Data.Settings.DeclarationTexte = longText;

            Declaration prep = Store.GenerateDeclaration(tr.Id, "Aucune réserve clinique particulière à signaler sur la teinte et l'occlusion.");
            Check(!string.IsNullOrEmpty(prep.Instantane.Caracteristiques) &&
                  prep.Instantane.Caracteristiques.Contains("Couronne zircone") &&
                  prep.Instantane.Caracteristiques.Contains("A2"),
                "T69 Caracteristiques pre-remplies depuis les lignes meme sans instructions");
            CheckEq("2", prep.Instantane.Quantite, "T69 Quantite = 2 unites");

            // SignDeclaration refuse si Caracteristiques vide
            Declaration emptyCarac = Store.GenerateDeclaration(tr.Id, "");
            emptyCarac.Instantane.Caracteristiques = "   ";
            CheckThrowsMsg(delegate { Store.SignDeclaration(emptyCarac, _uGerant); },
                "Renseignez les caractéristiques prescrites",
                "T69 SignDeclaration refuse si Caracteristiques vide");

            // Signature valide
            Declaration decl = Store.SignDeclaration(prep, _uGerant);

            // Rendu sur RecordingDocCanvas
            RecordingDocCanvas rec = new RecordingDocCanvas(210, 297);
            MdrDocs.WriteDeclaration(decl, tr, rec);

            // 1) Aucune ligne emise ne depasse sa zone de largeur wMm
            int overflowCount = 0;
            string firstOverflow = "";
            foreach (RecordedText rt in rec.Calls)
            {
                if (string.IsNullOrEmpty(rt.Text)) continue;
                float actualMm = PdfCanvas.TextWidthPt(rt.Text, rt.SizePt, rt.Bold) / DocCanvas.MmPerPoint;
                if (actualMm > rt.W + 1.0f)
                {
                    overflowCount++;
                    if (firstOverflow.Length == 0)
                        firstOverflow = actualMm.ToString("0.0", CultureInfo.InvariantCulture) + "mm > " +
                            rt.W.ToString("0.0", CultureInfo.InvariantCulture) + "mm : \"" +
                            (rt.Text.Length > 50 ? rt.Text.Substring(0, 50) + "..." : rt.Text) + "\"";
                }
            }
            Check(overflowCount == 0, "T69 aucune ligne ne depasse sa largeur (" + overflowCount + " debordements, ex: " + firstOverflow + ")");

            // 2) Contenu integral du texte de 400+ caracteres retrouve en concatenant les lignes
            StringBuilder allText = new StringBuilder();
            foreach (RecordedText rt in rec.Calls)
            {
                if (!string.IsNullOrEmpty(rt.Text)) allText.Append(rt.Text).Append(' ');
            }
            string joined = allText.ToString();
            while (joined.Contains("  ")) joined = joined.Replace("  ", " ");
            Check(joined.Contains("solennellement") && joined.Contains("Annexe I") &&
                  joined.Contains("Annexe XIII") && joined.Contains("conservée dix ans."),
                "T69 contenu integral du texte de 400 caracteres retrouve sans troncature");
            Check(joined.Contains("Texte fourni à titre d'aide"), "T69 mention aide conservee");

            // 3) Lieu ET date de fabrication (", le 10/03/2026")
            Check(joined.Contains(", le 10/03/2026"),
                "T69 lieu et date de fabrication presents (', le 10/03/2026')");

            // 4) Pagination : 12 materiaux -> >= 2 pages, aucune coordonnee Y > 289, aucun chevauchement vertical
            Check(rec.PageCount >= 2, "T69 declaration avec 12 materiaux paginee sur >= 2 pages (eu " + rec.PageCount + ")");
            bool anyOutOfPage = false;
            int overlapCount = 0;
            string firstOverlap = "";
            for (int a = 0; a < rec.Calls.Count; a++)
            {
                RecordedText ra = rec.Calls[a];
                if (string.IsNullOrEmpty(ra.Text)) continue;
                if (ra.Y > 290f || ra.Y < 5f) anyOutOfPage = true;
                for (int b = a + 1; b < rec.Calls.Count; b++)
                {
                    RecordedText rb = rec.Calls[b];
                    if (rb.Page != ra.Page || string.IsNullOrEmpty(rb.Text)) continue;
                    // Intervalles X qui se recouvrent ?
                    bool xOverlap = ra.X < rb.X + rb.W - 0.5f && rb.X < ra.X + ra.W - 0.5f;
                    if (!xOverlap) continue;
                    float minGap = Math.Min(ra.SizePt, rb.SizePt) / DocCanvas.MmPerPoint * 0.85f;
                    if (Math.Abs(ra.Y - rb.Y) < minGap)
                    {
                        overlapCount++;
                        if (firstOverlap.Length == 0)
                            firstOverlap = "p" + ra.Page + " y=" + ra.Y.ToString("0.0", CultureInfo.InvariantCulture) +
                                " vs " + rb.Y.ToString("0.0", CultureInfo.InvariantCulture) + " (\"" + ra.Text + "\" / \"" + rb.Text + "\")";
                    }
                }
            }
            Check(!anyOutOfPage, "T69 aucune ligne hors page (Y dans [5, 290])");
            Check(overlapCount == 0, "T69 aucun chevauchement vertical (" + overlapCount + ", ex: " + firstOverlap + ")");

            // 5) Octets PDF reels : accents corrects (B4) et >= 2 pages dans le PDF
            byte[] realPdf = MdrDocs.DeclarationPdf(decl, tr);
            string pdfDecoded = DecodePdfOctalWinAnsi(realPdf);
            Check(pdfDecoded.Contains("DÉCLARATION DE CONFORMITÉ"), "T69 PDF reel contient accents valides");
            Check(pdfDecoded.Contains("conservée dix ans."), "T69 PDF reel contient la fin du texte long");
            Check(Encoding.ASCII.GetString(realPdf).Contains("/Count " + rec.PageCount),
                "T69 PDF reel contient /Count " + rec.PageCount);
        }
    }
}

