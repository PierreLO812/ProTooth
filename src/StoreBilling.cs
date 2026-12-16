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
            if (l.RemiseBp > 0)
            {
                // m4 : arrondi half-up au centime comme la TVA
                decimal rem = total * (l.RemiseBp / 10000m);
                long remCents = (long)Math.Floor(rem + 0.5m);
                total = total - remCents;
            }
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

        private static string LineRateKey(FactureLigne l)
        {
            if (l.RegimeTva == "exonere_261_4_1" || l.RegimeTva == "franchise_293b" || l.TvaBp <= 0)
                return "0";
            return l.TvaBp.ToString(System.Globalization.CultureInfo.InvariantCulture);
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
                string key = (lineTva > 0) ? l.TvaBp.ToString(System.Globalization.CultureInfo.InvariantCulture) : "0";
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
        // En cas d'echec de Save(), l'etat et le compteur Seq sont restaures (aucun trou de numerotation).
        public static Facture IssueInvoice(Facture f)
        {
            EnsureCan("billing.invoice");
            if (f == null) throw new Exception("Aucune facture désignée.");
            if (f.Statut == "emise") throw new Exception("Facture déjà émise : immuable.");
            if (f.Lignes.Count == 0) throw new Exception("Facture vide.");

            string prevNumero = f.Numero;
            string prevStatut = f.Statut;
            string prevDateEm = f.DateEmission;
            string prevEmiseUtc = f.EmiseUtc;
            string prevDateEch = f.DateEcheance;
            string prevMentions = f.MentionsLegales;
            bool wasInList = Data.Factures.Contains(f);
            Dictionary<string, int> prevSeq = new Dictionary<string, int>(Data.Seq);
            List<BonLivraison> attachedBons = new List<BonLivraison>();
            List<Travail> updatedWorks = new List<Travail>();
            int prevAuditCount = Data.Audit.Count;

            try
            {
                ComputeInvoiceTotals(f);
                f.Numero = NextNumber(f.TypeFacture == "avoir" ? "AV" : "FA");
                f.Statut = "emise";
                DateTime emNow = Clock.Now();
                f.DateEmission = emNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                f.EmiseUtc = emNow.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture);
                Client c = GetClient(f.ClientId);
                int jours = c != null && c.JoursPaiement > 0 ? c.JoursPaiement : Data.Settings.JoursPaiementDefaut;
                f.DateEcheance = emNow.AddDays(jours).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                f.MentionsLegales = InvoiceLegalMentions(f);
                if (!wasInList) Data.Factures.Add(f);
                // rattache les BL (uniquement pour une facture, pas pour un avoir)
                if (f.TypeFacture != "avoir")
                {
                    foreach (BonLivraison bl in Data.Bons)
                    {
                        if (bl.ClientId == f.ClientId && string.IsNullOrEmpty(bl.FactureId) &&
                            f.Lignes.Any(l => l.BlNumero == bl.Numero))
                        {
                            bl.FactureId = f.Id;
                            attachedBons.Add(bl);
                        }
                    }
                    // passe les travaux concernes a facture
                    foreach (FactureLigne l in f.Lignes)
                    {
                        Travail t = Data.Travaux.FirstOrDefault(x => x.Numero == l.TravailNumero);
                        if (t != null && t.Statut == "livre")
                        {
                            t.Statut = "facture";
                            updatedWorks.Add(t);
                        }
                    }
                }
                Audit(f.TypeFacture == "avoir" ? "facture.avoir" : "facture.issue", "facture", f.Id,
                    (f.TypeFacture == "avoir" ? "Avoir " : "Facture ") + f.Numero + " émis(e) pour " +
                    (c != null ? c.Nom : "?") + " — total " + (f.TotalTtc / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " EUR TTC.");
                Save();
                if (!LastSaveSucceeded)
                    throw new IOException("Enregistrement impossible sur le dossier de données : émission annulée.");
                return f;
            }
            catch
            {
                Data.Seq = prevSeq;
                f.Numero = prevNumero;
                f.Statut = prevStatut;
                f.DateEmission = prevDateEm;
                f.EmiseUtc = prevEmiseUtc;
                f.DateEcheance = prevDateEch;
                f.MentionsLegales = prevMentions;
                if (!wasInList) Data.Factures.Remove(f);
                foreach (BonLivraison bl in attachedBons) bl.FactureId = "";
                foreach (Travail t in updatedWorks) t.Statut = "livre";
                if (Data.Audit.Count > prevAuditCount)
                    Data.Audit.RemoveRange(prevAuditCount, Data.Audit.Count - prevAuditCount);
                throw;
            }
        }

        private static void AccumulateRates(Facture f, Dictionary<string, long> htByRate, Dictionary<string, long> tvaByRate)
        {
            foreach (FactureLigne l in f.Lignes)
            {
                long lineHt = LineTotalHt(l);
                long lineTva = 0;
                if (l.RegimeTva != "exonere_261_4_1" && l.RegimeTva != "franchise_293b")
                    lineTva = TvaOfLine(lineHt, l.TvaBp);
                string key = LineRateKey(l);
                long cur;
                htByRate.TryGetValue(key, out cur); htByRate[key] = cur + lineHt;
                tvaByRate.TryGetValue(key, out cur); tvaByRate[key] = cur + lineTva;
            }
        }

        // Reste creditable HT par taux de TVA pour une facture emise (utilise par M2 et BillingUi).
        internal static Dictionary<string, long> CreditableHtByRate(Facture src, out Dictionary<string, string> regimeByRate)
        {
            regimeByRate = new Dictionary<string, string>();
            Dictionary<string, long> srcHt = new Dictionary<string, long>();
            Dictionary<string, long> srcTva = new Dictionary<string, long>();
            AccumulateRates(src, srcHt, srcTva);
            foreach (FactureLigne l in src.Lignes)
            {
                string key = LineRateKey(l);
                if (!regimeByRate.ContainsKey(key)) regimeByRate[key] = l.RegimeTva;
            }
            Dictionary<string, long> usedHt = new Dictionary<string, long>();
            Dictionary<string, long> usedTva = new Dictionary<string, long>();
            foreach (Facture existing in Data.Factures)
            {
                if (existing.Statut == "emise" && existing.TypeFacture == "avoir" && existing.AvoirDe == src.Id)
                    AccumulateRates(existing, usedHt, usedTva);
            }
            Dictionary<string, long> rem = new Dictionary<string, long>();
            foreach (KeyValuePair<string, long> kv in srcHt)
            {
                long u;
                usedHt.TryGetValue(kv.Key, out u);
                long left = kv.Value - u;
                if (left > 0) rem[kv.Key] = left;
            }
            return rem;
        }

        // Avoir lie a une facture emise (seule correction possible).
        public static Facture CreateCreditNote(string factureId, List<FactureLigne> lignes, string motif)
        {
            EnsureCan("billing.credit");
            Facture src = Data.Factures.FirstOrDefault(f => f.Id == factureId);
            if (src == null) throw new Exception("Facture source introuvable.");
            if (src.Statut != "emise") throw new Exception("Seule une facture émise peut être corrigée par avoir.");
            if (src.TypeFacture == "avoir") throw new Exception("Impossible de créer un avoir sur un avoir.");
            if (lignes == null || lignes.Count == 0) throw new Exception("L'avoir doit contenir au moins une ligne.");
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
            if (av.TotalTtc <= 0) throw new Exception("Le montant de l'avoir doit être positif.");

            // Plafond par taux de TVA (HT et TVA) + plafond global TTC (M2).
            Dictionary<string, long> srcHt = new Dictionary<string, long>();
            Dictionary<string, long> srcTva = new Dictionary<string, long>();
            AccumulateRates(src, srcHt, srcTva);

            Dictionary<string, long> usedHt = new Dictionary<string, long>();
            Dictionary<string, long> usedTva = new Dictionary<string, long>();
            long usedTtc = 0;
            foreach (Facture existing in Data.Factures)
            {
                if (existing.Statut == "emise" && existing.TypeFacture == "avoir" && existing.AvoirDe == src.Id)
                {
                    AccumulateRates(existing, usedHt, usedTva);
                    usedTtc += existing.TotalTtc;
                }
            }

            Dictionary<string, long> avHt = new Dictionary<string, long>();
            Dictionary<string, long> avTva = new Dictionary<string, long>();
            AccumulateRates(av, avHt, avTva);

            System.Globalization.CultureInfo fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
            foreach (string key in avHt.Keys)
            {
                long sh, uh, st, ut;
                srcHt.TryGetValue(key, out sh);
                usedHt.TryGetValue(key, out uh);
                srcTva.TryGetValue(key, out st);
                usedTva.TryGetValue(key, out ut);
                long remHt = Math.Max(0, sh - uh);
                long remTva = Math.Max(0, st - ut);
                if (avHt[key] > remHt || avTva[key] > remTva)
                {
                    throw new Exception("Montant supérieur au reste créditable (" +
                        (remHt / 100m).ToString("0.00", fr) + " € HT sur ce taux).");
                }
            }
            long remTtc = Math.Max(0, src.TotalTtc - usedTtc);
            if (av.TotalTtc > remTtc)
            {
                throw new Exception("Montant supérieur au reste créditable (" +
                    (remTtc / 100m).ToString("0.00", fr) + " € TTC).");
            }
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
                    (r.MontantCents / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " EUR enregistré pour " + c.Nom +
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

        // Statut de paiement et avoirs d'une facture.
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

        public static long InvoiceCreditedCents(Facture f)
        {
            if (f == null || f.TypeFacture == "avoir") return 0;
            long credited = 0;
            foreach (Facture av in Data.Factures)
            {
                if (av.Statut == "emise" && av.TypeFacture == "avoir" && av.AvoirDe == f.Id)
                    credited += av.TotalTtc;
            }
            return credited;
        }

        public static long InvoiceBalanceCents(Facture f)
        {
            if (f == null || f.Statut != "emise" || f.TypeFacture == "avoir") return 0;
            long bal = f.TotalTtc - InvoiceCreditedCents(f) - InvoicePaidCents(f);
            return bal > 0 ? bal : 0;
        }

        public static string InvoicePayStatus(Facture f)
        {
            if (f.Statut != "emise") return f.Statut;
            if (f.TypeFacture == "avoir") return "avoir";
            long credited = InvoiceCreditedCents(f);
            if (credited >= f.TotalTtc) return "avoirée";
            long paid = InvoicePaidCents(f);
            if (credited + paid >= f.TotalTtc) return "payee";
            if (credited + paid > 0) return "partiel";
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
                if (InvoiceBalanceCents(f) <= 0) continue;
                if (string.Compare(f.DateEcheance, today, StringComparison.Ordinal) < 0) res.Add(f);
            }
            return res.OrderByDescending(f => f.DateEcheance).ToList();
        }

        // Part echue due par un client (factures echues - avoirs - reglements).
        public static long ClientOverdue(string clientId)
        {
            long due = 0;
            foreach (Facture f in OverdueInvoices())
            {
                if (f.ClientId == clientId) due += InvoiceBalanceCents(f);
            }
            return due;
        }

        public static long ClientTotalDue(string clientId)
        {
            return ClientOverdue(clientId);
        }

        // ---------------- exports comptables ----------------

        // Journal des ventes CSV (separateur ;, decimales a virgule).
        // Intervalle inclusif sur les deux bornes ; avoirs affiches en negatif.
        public static string ExportSalesCsv(DateTime from, DateTime to)
        {
            System.Globalization.CultureInfo fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Date;Piece;Client;TotalHT;TotalTVA;TotalTTC");
            foreach (Facture f in Data.Factures.Where(x => x.Statut == "emise")
                .OrderBy(x => x.DateEmission)
                .ThenBy(x => x.EmiseUtc ?? "")
                .ThenBy(x => x.TypeFacture == "avoir" ? 1 : 0)
                .ThenBy(x => x.Numero))
            {
                DateTime d;
                if (!DateTime.TryParseExact(f.DateEmission, "yyyy-MM-dd",
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out d)) continue;
                if (d.Date < from.Date || d.Date > to.Date) continue;
                long sign = (f.TypeFacture == "avoir") ? -1L : 1L;
                sb.AppendLine(f.DateEmission + ";" + f.Numero + ";" + CsvQuote(ClientName(f.ClientId)) + ";" +
                    ((sign * f.TotalHt) / 100m).ToString("0.00", fr) + ";" +
                    ((sign * f.TotalTva) / 100m).ToString("0.00", fr) + ";" +
                    ((sign * f.TotalTtc) / 100m).ToString("0.00", fr));
            }
            return sb.ToString();
        }

        // Export FEC : format regulatoire a 18 colonnes, JournalCode=VT,
        // separateur tabulation, UTF-8 (avec BOM a l'enregistrement).
        // Equilibre debit/credit par ecriture. Avoirs inverses (C 411 / D 701 / D 445710).
        // Intervalle inclusif sur les deux bornes (from.Date <= d <= to.Date).
        // "Genere a partir des factures du logiciel, a controler avec votre comptable."
        public static string ExportFec(DateTime from, DateTime to)
        {
            EnsureClientCodes();
            System.Globalization.CultureInfo fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("JournalCode\tJournalLib\tEcritureNum\tEcritureDate\tCompteNum\tCompteLib\tCompAuxNum\tCompAuxLib\tPieceRef\tPieceDate\tEcritureLib\tDebit\tCredit\tEcritureLet\tDateLet\tValidDate\tMontantdevise\tIdevise");
            int ecriture = 0;
            foreach (Facture f in Data.Factures.Where(x => x.Statut == "emise")
                .OrderBy(x => x.DateEmission)
                .ThenBy(x => x.EmiseUtc ?? "")
                .ThenBy(x => x.TypeFacture == "avoir" ? 1 : 0)
                .ThenBy(x => x.Numero))
            {
                DateTime d;
                if (!DateTime.TryParseExact(f.DateEmission, "yyyy-MM-dd",
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out d)) continue;
                if (d.Date < from.Date || d.Date > to.Date) continue;
                if (f.TotalTtc == 0) continue;
                ecriture++;
                bool isAvoir = (f.TypeFacture == "avoir");
                string num = ecriture.ToString("00000", System.Globalization.CultureInfo.InvariantCulture);
                string cname = ClientName(f.ClientId);
                string ccode = ClientCode(f.ClientId);
                if (string.IsNullOrEmpty(ccode)) ccode = "C00000";
                string lib = (isAvoir ? "Avoir " : "Facture ") + f.Numero + " " + cname;
                string dd = f.DateEmission.Replace("-", "");
                string ttcS = (f.TotalTtc / 100m).ToString("0.00", fr);
                string htS = (f.TotalHt / 100m).ToString("0.00", fr);
                string tvaS = (f.TotalTva / 100m).ToString("0.00", fr);

                if (!isAvoir)
                {
                    // facture : D 411000 TTC / C 701000 HT / C 445710 TVA
                    sb.AppendLine("VT\tVentes\t" + num + "\t" + dd + "\t411000\tClients\t" + ccode + "\t" +
                        cname + "\t" + f.Numero + "\t" + dd + "\t" + lib + "\t" + ttcS + "\t0,00\t\t\t" + dd + "\t\t");
                    sb.AppendLine("VT\tVentes\t" + num + "\t" + dd + "\t701000\tVentes de produits\t" + ccode + "\t" +
                        cname + "\t" + f.Numero + "\t" + dd + "\t" + lib + "\t0,00\t" + htS + "\t\t\t" + dd + "\t\t");
                    if (f.TotalTva != 0)
                    {
                        sb.AppendLine("VT\tVentes\t" + num + "\t" + dd + "\t445710\tTVA collectée\t" + ccode + "\t" +
                            cname + "\t" + f.Numero + "\t" + dd + "\t" + lib + "\t0,00\t" + tvaS + "\t\t\t" + dd + "\t\t");
                    }
                }
                else
                {
                    // avoir : C 411000 TTC / D 701000 HT / D 445710 TVA
                    sb.AppendLine("VT\tVentes\t" + num + "\t" + dd + "\t411000\tClients\t" + ccode + "\t" +
                        cname + "\t" + f.Numero + "\t" + dd + "\t" + lib + "\t0,00\t" + ttcS + "\t\t\t" + dd + "\t\t");
                    sb.AppendLine("VT\tVentes\t" + num + "\t" + dd + "\t701000\tVentes de produits\t" + ccode + "\t" +
                        cname + "\t" + f.Numero + "\t" + dd + "\t" + lib + "\t" + htS + "\t0,00\t\t\t" + dd + "\t\t");
                    if (f.TotalTva != 0)
                    {
                        sb.AppendLine("VT\tVentes\t" + num + "\t" + dd + "\t445710\tTVA collectée\t" + ccode + "\t" +
                            cname + "\t" + f.Numero + "\t" + dd + "\t" + lib + "\t" + tvaS + "\t0,00\t\t\t" + dd + "\t\t");
                    }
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
            DateTime to = from.AddMonths(1).AddDays(-1);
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
