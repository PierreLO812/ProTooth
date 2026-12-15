// Établi — AGPL-3.0
// Facturation (M11) : mensuelle par client, TVA calculee ligne par ligne en
// centimes avec arrondi half-up au centime, totaux par taux, facture emise
// immuable (corrections par avoir lie), reglements, relances, exports
// comptables (CSV et FEC 18 colonnes). Aucune comptabilite complete.
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;

namespace Etabli
{
    public static partial class Store
    {
        // Arrondi half-up au centime : TVA d'une ligne en centimes.
        public static long TvaOfLine(long htCents, int tvaBp)
        {
            // ht * bp / 10000, arrondi a 0,5 centime pres vers le haut (half-up)
            decimal tva = (htCents * (tvaBp / 10000m));
            return (long)Math.Floor(tva + 0.5m);
        }

        public static long LineTotalHt(FactureLigne l)
        {
            long total = l.PrixHtCents * l.Quantite;
            if (l.RemiseBp > 0) total = total - total * l.RemiseBp / 10000;
            return total;
        }

        public static string TvaLabel(int bp)
        {
            if (bp == 0) return "exonéré";
            return (bp / 100m).ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) + " %";
        }

        // Mention legale selon le regime de TVA.
        public static string RegimeMention(string regime, string mentionProduit)
        {
            if (!string.IsNullOrEmpty(mentionProduit)) return mentionProduit;
            if (regime == "exonere_261_4_1")
                return "Exonération de TVA, article 261-4-1° du CGI";
            if (regime == "franchise_293b")
                return "TVA non applicable, art. 293 B du CGI";
            if (regime == "normal") return "";
            return "";
        }

        // Brouillon de facture mensuelle pour un client : regroupe les BL
        // livres non factures de la periode.
        public static Facture DraftMonthlyInvoice(string clientId, string periode)
        {
            EnsureCan("billing.invoice");
            Client c = GetClient(clientId);
            if (c == null) throw new Exception("Client inconnu.");
            Facture f = new Facture();
            f.Id = NewId();
            f.ClientId = clientId;
            f.Periode = periode;
            f.Statut = "brouillon";
            f.TypeFacture = "facture";
            f.CategorieOperation = Data.Settings.CategorieOperationDefaut;
            f.AdresseLivraison = c.AdresseLivraison;
            foreach (BonLivraison bl in UnbilledBons(clientId))
            {
                if (!bl.Date.StartsWith(periode)) continue;
                foreach (BonLigne l in bl.Lignes)
                {
                    Travail t = GetTravail(l.TravailId);
                    // decompte par ligne du travail (designation, dents)
                    foreach (LigneTravail lt in LinesFor(l.TravailId))
                    {
                        FactureLigne fl = new FactureLigne();
                        fl.Designation = lt.Designation + (lt.Dents.Length > 0 ? " (" + lt.Dents + ")" : "") +
                            (lt.Teinte.Length > 0 ? " teinte " + lt.Teinte : "") +
                            " — travail " + l.TravailNumero;
                        fl.Quantite = lt.Quantite;
                        fl.PrixHtCents = lt.PrixHtCents;
                        fl.RemiseBp = c.RemiseBp;             // remise client a la facturation
                        fl.TvaBp = lt.TvaBp;
                        fl.RegimeTva = lt.RegimeTva;
                        fl.MentionTva = RegimeMention(lt.RegimeTva, lt.MentionTva);
                        fl.BlNumero = bl.Numero;
                        fl.TravailNumero = l.TravailNumero;
                        f.Lignes.Add(fl);
                    }
                    t = null;
                }
            }
            if (f.Lignes.Count == 0) throw new Exception("Aucun bon de livraison livré non facturé pour " + periode + ".");
            // un seul brouillon vivant par client et periode : le brouillon
            // est editable jusqu'a l'emission
            foreach (Facture existing in Data.Factures)
            {
                if (existing.ClientId == clientId && existing.Periode == periode && existing.Statut == "brouillon")
                    throw new Exception("Un brouillon existe déjà pour " + c.Nom + " sur " + periode + " : émettez-le ou modifiez-le.");
            }
            ComputeInvoiceTotals(f);
            Data.Factures.Add(f);
            Audit("billing.draft", "facture", f.Id, "Brouillon de facture " + periode + " créé pour " + c.Nom + " (" + f.Lignes.Count + " lignes, " + f.TotalHt / 100m + " € HT).");
            Save();
            return f;
        }

        public static void ComputeInvoiceTotals(Facture f)
        {
            f.TotauxParTaux = new Dictionary<string, long>();
            long ht = 0, tva = 0;
            foreach (FactureLigne l in f.Lignes)
            {
                long lineHt = LineTotalHt(l);
                l.TotalHtCents = lineHt;
                long lineTva = 0;
                if (l.RegimeTva != "exonere_261_4_1" && l.RegimeTva != "franchise_293b")
                    lineTva = TvaOfLine(lineHt, l.TvaBp);
                ht += lineHt;
                tva += lineTva;
                string key = (lineTva > 0) ? l.TvaBp.ToString() : "0";
                long cur;
                f.TotauxParTaux.TryGetValue(key, out cur);
                f.TotauxParTaux[key] = cur + lineHt;
            }
            f.TotalHt = ht;
            f.TotalTva = tva;
            f.TotalTtc = ht + tva;
        }

        // Mentions obligatoires assemblees (verifiees par test T35).
        public static string InvoiceLegalMentions(Facture f)
        {
            LabSettings s = Data.Settings;
            Client c = GetClient(f.ClientId);
            StringBuilder sb = new StringBuilder();
            sb.Append(s.RaisonSociale);
            if (s.FormeJuridique.Length > 0) sb.Append(" — ").Append(s.FormeJuridique);
            if (s.Capital.Length > 0) sb.Append(" — capital ").Append(s.Capital);
            sb.Append(" — ").Append(s.Adresse).Append(" ").Append(s.CodePostal).Append(" ").Append(s.Ville);
            if (s.Siret.Length > 0) sb.Append(" — SIRET ").Append(s.Siret);
            if (f.Statut == "emise" && s.MentionsLegales.Length > 0) sb.Append(" — ").Append(s.MentionsLegales);
            sb.Append("\n");
            if (c != null)
            {
                sb.Append("Client : ").Append(c.Nom).Append(" — ").Append(c.AdresseFacturation);
                if (f.AdresseLivraison.Length > 0 && f.AdresseLivraison != c.AdresseFacturation)
                    sb.Append("\nAdresse de livraison : ").Append(f.AdresseLivraison);
            }
            sb.Append("\nCatégorie d'opération : ").Append(f.CategorieOperation);
            sb.Append("\nDate de la livraison : ").Append(f.Periode);
            sb.Append("\nRèglement : ").Append(f.DateEcheance);
            sb.Append("\nPénalités de retard : ").Append(s.TextePenalitesRetard);
            sb.Append("\nIndemnité forfaitaire de recouvrement : ")
              .Append((s.IndemniteRecouvrementCents / 100m).ToString("0.00",
                  System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))).Append(" EUR");
            sb.Append("\n").Append(s.EscompteTexte);
            return sb.ToString();
        }

        // Emission : fige les montants, numero unique, statut immuable.
        public static Facture IssueInvoice(Facture f)
        {
            EnsureCan("billing.invoice");
            if (f == null) throw new Exception("Aucune facture désignée.");
            if (f.Statut == "emise") throw new Exception("Facture déjà émise : immuable.");
            if (f.Lignes.Count == 0) throw new Exception("Facture vide.");
            ComputeInvoiceTotals(f);
            f.Numero = NextNumber(f.TypeFacture == "avoir" ? "AV" : "FA");
            f.Statut = "emise";
            f.DateEmission = Clock.Today();
            Client c = GetClient(f.ClientId);
            int jours = c != null && c.JoursPaiement > 0 ? c.JoursPaiement : Data.Settings.JoursPaiementDefaut;
            f.DateEcheance = Clock.Now().AddDays(jours).ToString("yyyy-MM-dd");
            f.MentionsLegales = InvoiceLegalMentions(f);
            if (!Data.Factures.Contains(f)) Data.Factures.Add(f);
            // rattache les BL
            foreach (BonLivraison bl in Data.Bons)
            {
                if (bl.ClientId == f.ClientId && string.IsNullOrEmpty(bl.FactureId) &&
                    f.Lignes.Any(l => l.BlNumero == bl.Numero))
                {
                    bl.FactureId = f.Id;
                }
            }
            // passe les travaux concernes a facture
            foreach (FactureLigne l in f.Lignes)
            {
                Travail t = Data.Travaux.FirstOrDefault(x => x.Numero == l.TravailNumero);
                if (t != null && t.Statut == "livre") t.Statut = "facture";
            }
            Audit(f.TypeFacture == "avoir" ? "facture.avoir" : "facture.issue", "facture", f.Id,
                (f.TypeFacture == "avoir" ? "Avoir " : "Facture ") + f.Numero + " émis(e) pour " +
                (c != null ? c.Nom : "?") + " — total " + (f.TotalTtc / 100m).ToString("0.00") + " EUR TTC.");
            Save();
            return f;
        }

        // Avoir lie a une facture emise (seule correction possible).
        public static Facture CreateCreditNote(string factureId, List<FactureLigne> lignes, string motif)
        {
            EnsureCan("billing.credit");
            Facture src = Data.Factures.FirstOrDefault(f => f.Id == factureId);
            if (src == null) throw new Exception("Facture source introuvable.");
            if (src.Statut != "emise") throw new Exception("Seule une facture émise peut être corrigée par avoir.");
            if (string.IsNullOrEmpty(motif) || motif.Trim().Length < 3)
                throw new Exception("Motif de l'avoir obligatoire.");
            Facture av = new Facture();
            av.Id = NewId();
            av.TypeFacture = "avoir";
            av.AvoirDe = src.Id;
            av.ClientId = src.ClientId;
            av.Periode = src.Periode;
            av.CategorieOperation = src.CategorieOperation;
            av.AdresseLivraison = src.AdresseLivraison;
            av.Notes = "Avoir sur facture " + src.Numero + ". Motif : " + motif.Trim();
            foreach (FactureLigne l in lignes)
            {
                FactureLigne copy = new FactureLigne();
                copy.Designation = l.Designation;
                copy.Quantite = l.Quantite;
                copy.PrixHtCents = l.PrixHtCents;
                copy.RemiseBp = l.RemiseBp;
                copy.TvaBp = l.TvaBp;
                copy.RegimeTva = l.RegimeTva;
                copy.MentionTva = l.MentionTva;
                copy.BlNumero = l.BlNumero;
                copy.TravailNumero = l.TravailNumero;
                av.Lignes.Add(copy);
            }
            ComputeInvoiceTotals(av);
            return IssueInvoice(av);
        }

        // Toute modification d'une facture emise est refusee.
        public static void AssertInvoiceMutable(Facture f)
        {
            if (f != null && f.Statut == "emise")
                throw new Exception("Facture " + f.Numero + " émise : immuable. Créez un avoir lié.");
        }

        // ---------------- reglements ----------------

        public static Reglement SaveReglement(Reglement r)
        {
            EnsureCan("billing.pay");
            if (r == null) throw new Exception("Aucun règlement désigné.");
            Client c = GetClient(r.ClientId);
            if (c == null) throw new Exception("Client inconnu.");
            if (r.MontantCents <= 0) throw new Exception("Montant du règlement invalide.");
            long impute = r.Imputations.Sum(i => i.MontantCents);
            if (impute > r.MontantCents)
                throw new Exception("Imputation supérieure au montant du règlement.");
            foreach (Imputation im in r.Imputations)
            {
                Facture f = Data.Factures.FirstOrDefault(x => x.Id == im.FactureId);
                if (f == null) throw new Exception("Facture imputée inconnue.");
                if (f.Statut != "emise") throw new Exception("Imputation possible uniquement sur une facture émise.");
            }
            if (string.IsNullOrEmpty(r.Id))
            {
                r.Id = NewId();
                r.Numero = NextNumber("RG");
                if (string.IsNullOrEmpty(r.Date)) r.Date = Clock.Today();
                Data.Reglements.Add(r);
                Audit("reglement.create", "reglement", r.Id, "Règlement " + r.Numero + " de " +
                    (r.MontantCents / 100m).ToString("0.00") + " EUR enregistré pour " + c.Nom +
                    " (" + r.Imputations.Count + " imputation(s)).");
            }
            else
            {
                if (r.Contrepasse) throw new Exception("Règlement contre-passé : immuable.");
                Audit("reglement.edit", "reglement", r.Id, "Règlement " + r.Numero + " modifié.");
            }
            Save();
            return r;
        }

        // Contre-passation avec motif (jamais de suppression).
        public static void ReverseReglement(Reglement r, string motif)
        {
            EnsureCan("billing.pay");
            if (r == null) throw new Exception("Aucun règlement désigné.");
            if (string.IsNullOrEmpty(motif) || motif.Trim().Length < 3)
                throw new Exception("Motif de contre-passation obligatoire.");
            r.Contrepasse = true;
            r.ContrepasseMotif = motif.Trim();
            Audit("reglement.reverse", "reglement", r.Id, "Règlement " + r.Numero +
                " contre-passé (annulé comptablement). Motif : " + motif.Trim());
            Save();
        }

        // Statut de paiement d'une facture.
        public static long InvoicePaidCents(Facture f)
        {
            long paid = 0;
            foreach (Reglement r in Data.Reglements)
            {
                if (r.Contrepasse) continue;
                foreach (Imputation im in r.Imputations)
                {
                    if (im.FactureId == f.Id) paid += im.MontantCents;
                }
            }
            return paid;
        }

        public static string InvoicePayStatus(Facture f)
        {
            if (f.Statut != "emise") return f.Statut;
            long paid = InvoicePaidCents(f);
            if (paid >= f.TotalTtc) return "payee";
            if (paid > 0) return "partiel";
            return "impayee";
        }

        // Factures echues impayees (relances) : liste pour courrier PDF,
        // le logiciel n'envoie rien.
        public static List<Facture> OverdueInvoices()
        {
            string today = Clock.Today();
            List<Facture> res = new List<Facture>();
            foreach (Facture f in Data.Factures)
            {
                if (f.Statut != "emise" || f.TypeFacture == "avoir") continue;
                if (InvoicePayStatus(f) == "payee") continue;
                if (string.Compare(f.DateEcheance, today) < 0) res.Add(f);
            }
            return res.OrderByDescending(f => f.DateEcheance).ToList();
        }

        public static long ClientTotalDue(string clientId)
        {
            long due = 0;
            foreach (Facture f in OverdueInvoices())
            {
                if (f.ClientId == clientId) due += f.TotalTtc - InvoicePaidCents(f);
            }
            return due;
        }

        // ---------------- exports comptables ----------------

        // Journal des ventes CSV (separateur ;, decimales a virgule).
        public static string ExportSalesCsv(DateTime from, DateTime to)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Date;Piece;Client;TotalHT;TotalTVA;TotalTTC");
            foreach (Facture f in Data.Factures.Where(x => x.Statut == "emise")
                .OrderBy(x => x.DateEmission))
            {
                DateTime d;
                if (!DateTime.TryParse(f.DateEmission, out d)) continue;
                if (d < from || d > to) continue;
                sb.AppendLine(f.DateEmission + ";" + f.Numero + ";" + CsvQuote(ClientName(f.ClientId)) + ";" +
                    (f.TotalHt / 100m).ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) + ";" +
                    (f.TotalTva / 100m).ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) + ";" +
                    (f.TotalTtc / 100m).ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")));
            }
            return sb.ToString();
        }

        // Export FEC : format regulatoire a 18 colonnes, JournalCode=VT,
        // separateur tabulation, UTF-8. Equilibre debit/credit par ecriture.
        // "Genere a partir des factures du logiciel, a controler avec votre
        // comptable."
        public static string ExportFec(DateTime from, DateTime to)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("JournalCode\tJournalLib\tEcritureNum\tEcritureDate\tCompteNum\tCompteLib\tCompAuxNum\tCompAuxLib\tPieceRef\tPieceDate\tEcritureLib\tDebit\tCredit\tEcritureLet\tDateLet\tValidDate\tMontantdevise\tIdevise");
            int ecriture = 0;
            foreach (Facture f in Data.Factures.Where(x => x.Statut == "emise").OrderBy(x => x.DateEmission))
            {
                DateTime d;
                if (!DateTime.TryParse(f.DateEmission, out d)) continue;
                if (d < from || d > to) continue;
                if (f.TotalTtc == 0) continue;
                ecriture++;
                string num = ecriture.ToString("00000");
                string lib = "Facture " + f.Numero + " " + ClientName(f.ClientId);
                string dd = f.DateEmission.Replace("-", "");
                // ligne de vente (debit client)
                sb.AppendLine("VT\tVentes\t" + num + "\t" + dd + "\t411000\tClients\t\t" +
                    ClientName(f.ClientId) + "\t" + f.Numero + "\t" + dd + "\t" + lib + "\t" +
                    (f.TotalTtc / 100m).ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) +
                    "\t0,00\t\t\t" + dd + "\t\t");
                // ligne produit (credit HT)
                sb.AppendLine("VT\tVentes\t" + num + "\t" + dd + "\t701000\tVentes de produits\t\t" +
                    ClientName(f.ClientId) + "\t" + f.Numero + "\t" + dd + "\t" + lib + "\t0,00\t" +
                    (f.TotalHt / 100m).ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) +
                    "\t\t\t" + dd + "\t\t");
                // ligne TVA (credit)
                if (f.TotalTva != 0)
                {
                    sb.AppendLine("VT\tVentes\t" + num + "\t" + dd + "\t445710\tTVA collectée\t\t" +
                        ClientName(f.ClientId) + "\t" + f.Numero + "\t" + dd + "\t" + lib + "\t0,00\t" +
                        (f.TotalTva / 100m).ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) +
                        "\t\t\t" + dd + "\t\t");
                }
            }
            return sb.ToString();
        }

        // Archive mensuelle des factures (PDF + CSV) : exports\factures-AAAA-MM.zip
        public static byte[] ExportInvoicesZip(string periode)
        {
            EnsureCan("billing.read");
            int year;
            int month;
            if (periode == null || periode.Length != 7 || !int.TryParse(periode.Substring(0, 4), out year) || !int.TryParse(periode.Substring(5, 2), out month))
                throw new Exception("Période illisible (format attendu AAAA-MM) : " + periode);
            DateTime from = new DateTime(year, month, 1);
            DateTime to = from.AddMonths(1);
            string csv = ExportSalesCsv(from, to);
            using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
            {
                // ZipWriter ecrit dans un fichier : on passe par un temporaire prive
                string tmp = Path.Combine(TempDir, "export-" + Guid.NewGuid().ToString("N") + AppInfo.PackageExt);
                try
                {
                    using (ZipWriter zip = new ZipWriter(tmp))
                    {
                        zip.AddText("ventes.csv", csv);
                        int i = 1;
                        foreach (Facture f in Data.Factures.Where(x => x.Periode == periode && x.Statut == "emise"))
                        {
                            byte[] pdf = BillingDocs.InvoicePdf(f);
                            zip.Add("factures/" + f.Numero + ".pdf", pdf);
                            i++;
                        }
                        zip.Close();
                    }
                    byte[] data = File.ReadAllBytes(tmp);
                    return data;
                }
                finally
                {
                    try { File.Delete(tmp); } catch { }
                }
            }
        }
    }
}
