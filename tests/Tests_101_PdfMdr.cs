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
    }
}
