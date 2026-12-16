// Établi — AGPL-3.0
// Tests de non-régression v1.0.1 — Domaine C (Facturation, FEC, avoirs, m1-m4).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Etabli.Tests
{
    public partial class Tests
    {
        private static Facture MakeAndIssueWorkInvoice(Client c, Produit prod, string dents, string periode)
        {
            Travail t = MkWork(c, prod, dents);
            Store.SetWorkStatus(t.Id, "planifie", "");
            Store.SetWorkStatus(t.Id, "en_cours", "");
            Store.SetWorkStatus(t.Id, "controle", "");
            Store.SetWorkStatus(t.Id, "pret", "");
            BonLivraison bl = Store.CreateBonLivraison(c.Id, new List<string> { t.Id });
            Store.DeliverBon(bl, "");
            Facture draft = Store.DraftMonthlyInvoice(c.Id, periode);
            return Store.IssueInvoice(draft);
        }

        // --------------------------------------------------------------
        // T60 (M1) : Export FEC (avoirs inverses, CompAuxNum, equilibre,
        // bornes inclusives) et ExportSalesCsv (avoirs en negatif).
        // --------------------------------------------------------------
        private static void T60ExportFecAndSalesM1()
        {
            Client c = StdSetup();
            // Facture 1 : 120 EUR exoneree (12000 cts)
            Produit pExo = AddProduit("EXO-60", "Couronne exo 60", 12000, false, false, 48, "dent");
            pExo.RegimeTva = "exonere_261_4_1";
            pExo.TvaBp = 0;
            Store.SaveProduit(pExo);
            // Facture 2 : 100 EUR HT + 20% TVA (10000 HT, 2000 TVA, 12000 TTC)
            Produit pTva = AddProduit("TVA-60", "Gouttiere 20% 60", 10000, false, false, 48, "ensemble");
            pTva.RegimeTva = "normal";
            pTva.TvaBp = 2000;
            Store.SaveProduit(pTva);

            Facture f1 = MakeAndIssueWorkInvoice(c, pExo, "11", "2026-03");
            Facture av1 = Store.CreateCreditNote(f1.Id, new List<FactureLigne>(f1.Lignes), "Annulation couronne");
            Facture f2 = MakeAndIssueWorkInvoice(c, pTva, "21", "2026-03");

            // Intervalle inclusif sur le jour exact (2026-03-10 a 2026-03-10)
            string fec = Store.ExportFec(new DateTime(2026, 3, 10), new DateTime(2026, 3, 10));
            string[] lines = fec.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            Check(lines.Length >= 8, "T60 FEC contient en-tete + 2 lignes f1 + 2 lignes av1 + 3 lignes f2 (eu " + lines.Length + ")");

            long totalDebit = 0, totalCredit = 0;
            long credit701 = 0, debit701 = 0;
            long credit445 = 0, debit445 = 0;
            bool all18Cols = true;
            bool allCompAuxFilled = true;
            bool foundAv411Credit = false;
            bool foundAv701Debit = false;
            bool foundAvLibelle = false;
            bool foundF2445Credit = false;
            Dictionary<string, long> dByEcr = new Dictionary<string, long>();
            Dictionary<string, long> cByEcr = new Dictionary<string, long>();
            CultureInfo fr = CultureInfo.GetCultureInfo("fr-FR");

            for (int i = 1; i < lines.Length; i++)
            {
                string[] cols = lines[i].Split('\t');
                if (cols.Length != 18) { all18Cols = false; continue; }
                string ecr = cols[2];
                string compte = cols[4];
                string auxNum = cols[6];
                string auxLib = cols[7];
                string pieceRef = cols[8];
                string ecrLib = cols[10];
                long deb = (long)Math.Round(decimal.Parse(cols[11], fr) * 100m);
                long cre = (long)Math.Round(decimal.Parse(cols[12], fr) * 100m);
                if (!string.IsNullOrEmpty(auxLib) && string.IsNullOrEmpty(auxNum))
                    allCompAuxFilled = false;
                totalDebit += deb;
                totalCredit += cre;
                long prev;
                dByEcr.TryGetValue(ecr, out prev); dByEcr[ecr] = prev + deb;
                cByEcr.TryGetValue(ecr, out prev); cByEcr[ecr] = prev + cre;
                if (compte == "701000") { debit701 += deb; credit701 += cre; }
                if (compte == "445710") { debit445 += deb; credit445 += cre; }
                if (pieceRef == av1.Numero)
                {
                    if (ecrLib.StartsWith("Avoir " + av1.Numero)) foundAvLibelle = true;
                    if (compte == "411000" && deb == 0 && cre == 12000) foundAv411Credit = true;
                    if (compte == "701000" && deb == 12000 && cre == 0) foundAv701Debit = true;
                }
                if (pieceRef == f2.Numero && compte == "445710" && deb == 0 && cre == 2000)
                    foundF2445Credit = true;
            }
            Check(all18Cols, "T60 FEC 18 colonnes partout");
            Check(allCompAuxFilled, "T60 FEC CompAuxNum renseigne pour chaque ligne avec CompAuxLib");
            Check(foundAv411Credit, "T60 FEC avoir au CREDIT 411000 (120,00)");
            Check(foundAv701Debit, "T60 FEC avoir au DEBIT 701000 (120,00)");
            Check(foundAvLibelle, "T60 FEC libelle commence par 'Avoir AV-...'");
            Check(foundF2445Credit, "T60 FEC facture 20% au CREDIT 445710 (20,00)");
            CheckEq(totalDebit, totalCredit, "T60 FEC total debit == total credit");
            bool balanced = true;
            foreach (string k in dByEcr.Keys)
            {
                long cv;
                cByEcr.TryGetValue(k, out cv);
                if (dByEcr[k] != cv) balanced = false;
            }
            Check(balanced, "T60 FEC equilibre par EcritureNum");
            // Solde du compte 701 = CA net = 120 - 120 + 100 = 100 EUR (10000 cts)
            CheckEq(10000L, credit701 - debit701, "T60 solde 701000 == CA net (100,00 EUR)");
            CheckEq(2000L, credit445 - debit445, "T60 solde 445710 == TVA nette (20,00 EUR)");

            // ExportSalesCsv : avoir en negatif
            string csv = Store.ExportSalesCsv(new DateTime(2026, 3, 10), new DateTime(2026, 3, 10));
            Check(csv.Contains(av1.Numero) && csv.Contains("-120,00"),
                "T60 ExportSalesCsv affiche l'avoir en negatif (-120,00)");

            // Client.Code attribue et stable, y compris backfill au chargement (compat 1.0.0)
            Check(!string.IsNullOrEmpty(c.Code) && c.Code.StartsWith("C"),
                "T60 Client.Code attribue a la creation (" + c.Code + ")");
            c.Code = "";
            Store.Save();
            Store.Data = new AppData();
            Store.Load();
            Client reloaded = Store.GetClient(c.Id);
            Check(reloaded != null && !string.IsNullOrEmpty(reloaded.Code) && reloaded.Code.StartsWith("C"),
                "T60 Client.Code rempli automatiquement au chargement si absent (v1.0.0)");
        }

        // --------------------------------------------------------------
        // T61 (M2, m4) : Avoirs plafonnes par taux de TVA, deduits du du,
        // statut avoiree, PDF AVOIR + ref facture, arrondi remise half-up,
        // rollback de numerotation sur echec de Save().
        // --------------------------------------------------------------
        private static void T61CreditNotesAndRoundingM2M4()
        {
            Client c = StdSetup();
            // Produit 1 : 100 EUR exonere ; Produit 2 : 100 EUR HT + 20% TVA (120 EUR TTC)
            Produit pExo = AddProduit("EXO-61", "Prothese exo 61", 10000, false, false, 48, "dent");
            pExo.RegimeTva = "exonere_261_4_1";
            pExo.TvaBp = 0;
            Store.SaveProduit(pExo);
            Produit pTva = AddProduit("TVA-61", "Gouttiere 20% 61", 10000, false, false, 48, "ensemble");
            pTva.RegimeTva = "normal";
            pTva.TvaBp = 2000;
            Store.SaveProduit(pTva);

            Travail t1 = MkWork(c, pExo, "16");
            Travail t2 = MkWork(c, pTva, "26");
            foreach (Travail tx in new Travail[] { t1, t2 })
            {
                Store.SetWorkStatus(tx.Id, "planifie", "");
                Store.SetWorkStatus(tx.Id, "en_cours", "");
                Store.SetWorkStatus(tx.Id, "controle", "");
                Store.SetWorkStatus(tx.Id, "pret", "");
            }
            BonLivraison bl = Store.CreateBonLivraison(c.Id, new List<string> { t1.Id, t2.Id });
            Store.DeliverBon(bl, "");
            Facture inv = Store.IssueInvoice(Store.DraftMonthlyInvoice(c.Id, "2026-03"));
            // inv : 100 EUR exo + 100 EUR HT (+20 EUR TVA) = 200 HT, 20 TVA, 220 TTC (22000 cts)
            CheckEq(22000L, inv.TotalTtc, "T61 facture 2 taux = 220,00 EUR TTC");

            // Avoir partiel 60 EUR sur taux 0% OK
            FactureLigne l60 = new FactureLigne
            {
                Designation = "Avoir partiel exo",
                Quantite = 1,
                PrixHtCents = 6000,
                TvaBp = 0,
                RegimeTva = "exonere_261_4_1"
            };
            Facture av1 = Store.CreateCreditNote(inv.Id, new List<FactureLigne> { l60 }, "Geste commercial");
            CheckEq(6000L, av1.TotalTtc, "T61 avoir 60 EUR exo OK");
            CheckEq(16000L, Store.InvoiceBalanceCents(inv), "T61 reste du apres avoir 60 EUR = 160 EUR");
            CheckEq("partiel", Store.InvoicePayStatus(inv), "T61 statut 'partiel' apres avoir partiel");

            // Avoir sur un avoir REFUSE
            CheckThrowsMsg(delegate
            {
                Store.CreateCreditNote(av1.Id, new List<FactureLigne> { l60 }, "Double avoir interdit");
            }, "avoir", "T61 avoir sur un avoir refuse");

            // Avoir de 150 EUR sur taux 0% REFUSE (reste 40 EUR sur taux 0%)
            FactureLigne l150 = new FactureLigne
            {
                Designation = "Avoir excessif",
                Quantite = 1,
                PrixHtCents = 15000,
                TvaBp = 0,
                RegimeTva = "exonere_261_4_1"
            };
            CheckThrowsMsg(delegate
            {
                Store.CreateCreditNote(inv.Id, new List<FactureLigne> { l150 }, "Trop eleve");
            }, "supérieur au reste créditable", "T61 avoir 150 EUR refuse (> reste creditable)");

            // Avoir de 41 EUR sur taux 0% REFUSE (60 + 41 > 100)
            FactureLigne l41 = new FactureLigne
            {
                Designation = "Avoir depassement cumule",
                Quantite = 1,
                PrixHtCents = 4100,
                TvaBp = 0,
                RegimeTva = "exonere_261_4_1"
            };
            CheckThrowsMsg(delegate
            {
                Store.CreateCreditNote(inv.Id, new List<FactureLigne> { l41 }, "Depassement 1 EUR");
            }, "supérieur au reste créditable", "T61 avoir cumule 60 + 41 EUR refuse sur taux 0%");

            // Avoir complet du reste (40 EUR exo + 100 EUR HT a 20% = 160 EUR TTC) -> facture avoiree
            FactureLigne l40 = new FactureLigne
            {
                Designation = "Solde exo",
                Quantite = 1,
                PrixHtCents = 4000,
                TvaBp = 0,
                RegimeTva = "exonere_261_4_1"
            };
            FactureLigne l100Tva = new FactureLigne
            {
                Designation = "Solde 20%",
                Quantite = 1,
                PrixHtCents = 10000,
                TvaBp = 2000,
                RegimeTva = "normal"
            };
            Facture av2 = Store.CreateCreditNote(inv.Id, new List<FactureLigne> { l40, l100Tva }, "Annulation totale");
            CheckEq(2000L, av2.TotalTva, "T61 TVA ventilee sur avoir (20,00 EUR)");
            CheckEq(16000L, av2.TotalTtc, "T61 TTC avoir 2 = 160,00 EUR");
            CheckEq("avoirée", Store.InvoicePayStatus(inv), "T61 statut 'avoirée' quand avoirs >= TTC");
            CheckEq(0L, Store.InvoiceBalanceCents(inv), "T61 InvoiceBalanceCents = 0 apres avoir total");
            CheckEq(0L, Store.ClientBalance(c.Id), "T61 ClientBalance = 0 apres avoir total");

            // Facture avoiree absente des relances meme apres echeance
            Clock.Now = delegate { return FixedNow.AddMonths(2); };
            List<Facture> overdue = Store.OverdueInvoices();
            Check(!overdue.Contains(inv), "T61 facture avoiree absente de OverdueInvoices");
            CheckEq(0L, Store.ClientOverdue(c.Id), "T61 ClientOverdue = 0 apres avoir total");
            Clock.Now = delegate { return FixedNow; };

            // Reglement + avoir partiel sur une deuxieme facture (100 EUR : 40 EUR avoir + 60 EUR reglement -> payee)
            Facture invMix = MakeAndIssueWorkInvoice(c, pExo, "15", "2026-03");
            Store.CreateCreditNote(invMix.Id, new List<FactureLigne>
            {
                new FactureLigne { Designation = "Remise", Quantite = 1, PrixHtCents = 4000, TvaBp = 0, RegimeTva = "exonere_261_4_1" }
            }, "Remise partielle");
            CheckEq(6000L, Store.InvoiceBalanceCents(invMix), "T61 reste du apres avoir 40 EUR sur 100 EUR = 60 EUR");
            Reglement reg = new Reglement { ClientId = c.Id, MontantCents = 6000, Mode = "virement" };
            reg.Imputations.Add(new Imputation { FactureId = invMix.Id, MontantCents = 6000 });
            Store.SaveReglement(reg);
            CheckEq(0L, Store.InvoiceBalanceCents(invMix), "T61 reste du = 0 apres avoir 40 + reglement 60");
            CheckEq("payee", Store.InvoicePayStatus(invMix), "T61 statut 'payee' apres avoir 40 + reglement 60");
            CheckEq(0L, Store.ClientBalance(c.Id), "T61 ClientBalance = 0 apres avoir + reglement");

            // PDF d'avoir : mention AVOIR + reference de la facture d'origine
            string avPdfText = DecodePdfOctalWinAnsi(BillingDocs.InvoicePdf(av2));
            Check(avPdfText.Contains("AVOIR") && avPdfText.Contains("Avoir de la facture n° " + inv.Numero),
                "T61 PDF avoir porte AVOIR et 'Avoir de la facture n° ...'");

            // m4 : remise arrondie half-up (ex. 110 cts * 5% = 5,5 -> 6, donc 110 - 6 = 104, pas 105)
            FactureLigne flRem = new FactureLigne { PrixHtCents = 110, Quantite = 1, RemiseBp = 500 };
            CheckEq(104L, Store.LineTotalHt(flRem), "T61 (m4) remise 5% sur 110 cts = 6 cts half-up -> 104 cts");

            // Rollback numerotation sur echec de Save() (m4/M2g)
            Travail t3 = MkWork(c, pExo, "17");
            Store.SetWorkStatus(t3.Id, "planifie", "");
            Store.SetWorkStatus(t3.Id, "en_cours", "");
            Store.SetWorkStatus(t3.Id, "controle", "");
            Store.SetWorkStatus(t3.Id, "pret", "");
            BonLivraison bl3 = Store.CreateBonLivraison(c.Id, new List<string> { t3.Id });
            Store.DeliverBon(bl3, "");
            Facture invDraft = Store.DraftMonthlyInvoice(c.Id, "2026-03");
            int peekBefore = Store.PeekNumber("FA");
            bool prevBlocked = Store.WritesBlocked;
            string prevReason = Store.WritesBlockedReason;
            string savedDataDir = Store.DataDir;
            // Chemin sous un fichier regulier existant : AtomicWrite leve IOException
            string blocker = Path.Combine(savedDataDir, "save-blocker.bin");
            File.WriteAllBytes(blocker, new byte[] { 1 });
            string badDir = Path.Combine(blocker, "cannot-create");
            try
            {
                Store.DataDir = badDir;
                bool threw = false;
                try { Store.IssueInvoice(invDraft); }
                catch { threw = true; }
                Check(threw, "T61 IssueInvoice leve quand Save() echoue");
            }
            finally
            {
                Store.DataDir = savedDataDir;
                Store.WritesBlocked = prevBlocked;
                Store.WritesBlockedReason = prevReason;
                try { if (File.Exists(blocker)) File.Delete(blocker); } catch { }
            }
            CheckEq(peekBefore, Store.PeekNumber("FA"), "T61 aucun trou de numerotation FA apres echec de Save()");
            CheckEq("brouillon", invDraft.Statut, "T61 facture restee brouillon apres echec de Save()");
        }

        // --------------------------------------------------------------
        // T71 (m1) : Quantite par dent (FDI 11..48, 51..85, plages 36-38),
        // pas de double-comptage sur lignes eclatees par QuickEntry.
        // --------------------------------------------------------------
        private static void T71PerToothQuantityM1()
        {
            Client c = StdSetup();
            Patient p = Store.SavePatient(new Patient { ClientId = c.Id, Nom = "Dent", Prenom = "Paul" });
            Produit pDent = AddProduit("DENT-71", "Couronne zircone 71", 12000, true, false, 48, "dent");
            Produit pEns = AddProduit("ENS-71", "Bridge zircone 71", 30000, true, false, 72, "ensemble");

            // 1) "36,37" sur produit a la dent -> Quantite = 2 (240 EUR au lieu de 120 EUR)
            LigneTravail l1 = new LigneTravail { ProduitId = pDent.Id, Dents = "36,37", Quantite = 1 };
            Travail t1 = Store.CreateWork(c.Id, p.Id, "", new List<LigneTravail> { l1 }, FixedNow, "", "manuel");
            CheckEq(2, Store.LinesFor(t1.Id)[0].Quantite, "T71 '36,37' sur UnitePar=dent -> Quantite = 2");

            // 2) Plage "36-38" + separateurs espace/point-virgule -> 36,37,38 = 3 dents
            LigneTravail l2 = new LigneTravail { ProduitId = pDent.Id, Dents = "36-38 ; 11", Quantite = 1 };
            Travail t2 = Store.CreateWork(c.Id, p.Id, "", new List<LigneTravail> { l2 }, FixedNow, "", "manuel");
            CheckEq(4, Store.LinesFor(t2.Id)[0].Quantite, "T71 '36-38 ; 11' sur UnitePar=dent -> Quantite = 4");

            // 3) Dents temporaires "51 52" -> 2 dents
            LigneTravail l3 = new LigneTravail { ProduitId = pDent.Id, Dents = "51 52", Quantite = 1 };
            Travail t3 = Store.CreateWork(c.Id, p.Id, "", new List<LigneTravail> { l3 }, FixedNow, "", "manuel");
            CheckEq(2, Store.LinesFor(t3.Id)[0].Quantite, "T71 '51 52' (temporaires) -> Quantite = 2");

            // 4) Produit "ensemble" sur "36,37" -> reste 1
            LigneTravail l4 = new LigneTravail { ProduitId = pEns.Id, Dents = "36,37", Quantite = 1 };
            Travail t4 = Store.CreateWork(c.Id, p.Id, "", new List<LigneTravail> { l4 }, FixedNow, "", "manuel");
            CheckEq(1, Store.LinesFor(t4.Id)[0].Quantite, "T71 '36,37' sur UnitePar=ensemble -> Quantite = 1");

            // 5) Lignes deja eclatees par QuickEntry (une dent par ligne) -> pas de double-comptage
            QuickResult qr = QuickEntry.Parse("DENT-71 36 37");
            Check(!qr.HasError && qr.Lines.Count == 2, "T71 QuickEntry eclate '36 37' en 2 lignes");
            List<LigneTravail> qLines = new List<LigneTravail>();
            foreach (QuickLine ql in qr.Lines)
                qLines.Add(new LigneTravail { ProduitId = ql.ProduitId, Dents = ql.Dents, Quantite = ql.Quantite });
            Travail t5 = Store.CreateWork(c.Id, p.Id, "", qLines, FixedNow, "", "rapide");
            int sumQ = Store.LinesFor(t5.Id).Sum(x => x.Quantite);
            CheckEq(2, sumQ, "T71 pas de double-comptage sur lignes eclatees QuickEntry (total = 2)");
        }

        // --------------------------------------------------------------
        // T72 (m2, m3) : Travail facture (boutons Ajouter/Retirer desactives
        // + Store refuse) et generation de taches sur catalogue d'exemple.
        // --------------------------------------------------------------
        private static void T72InvoicedWorkAndSampleTasksM2M3()
        {
            Client c = StdSetup();
            Store.InstallSampleCatalog();
            Produit sampleProd = Store.FindProduitByCode("COUR-ZIR");
            Check(sampleProd != null, "T72 produit COUR-ZIR du catalogue d'exemple present");

            // m3 : GenerateTasks doit produire > 0 taches sur un produit du catalogue d'exemple
            Travail tSample = MkWork(c, sampleProd, "11");
            List<Tache> tasks = Store.GenerateTasks(tSample.Id);
            Check(tasks.Count > 0, "T72 (m3) GenerateTasks produit > 0 taches sur le catalogue d'exemple (eu " + tasks.Count + ")");

            // m2 : travail facture -> Store.AddLine / RemoveLine refusent + boutons WorkForm desactives
            Produit pExo = AddProduit("EXO-72", "Couronne 72", 12000, false, false, 48, "dent");
            Travail tf = MkWork(c, pExo, "21");
            Store.SetWorkStatus(tf.Id, "planifie", "");
            Store.SetWorkStatus(tf.Id, "en_cours", "");
            Store.SetWorkStatus(tf.Id, "controle", "");
            Store.SetWorkStatus(tf.Id, "pret", "");
            BonLivraison bl = Store.CreateBonLivraison(c.Id, new List<string> { tf.Id });
            Store.DeliverBon(bl, "");
            Store.IssueInvoice(Store.DraftMonthlyInvoice(c.Id, "2026-03"));
            CheckEq("facture", Store.GetTravail(tf.Id).Statut, "T72 travail passe au statut facture");

            CheckThrows(delegate { Store.AddLine(tf.Id, new LigneTravail { ProduitId = pExo.Id, Dents = "22", Quantite = 1 }); },
                "T72 (m2) Store.AddLine refuse sur travail facture");
            CheckThrows(delegate { Store.RemoveLine(Store.LinesFor(tf.Id)[0]); },
                "T72 (m2) Store.RemoveLine refuse sur travail facture");

            using (WorkForm wf = new WorkForm(tf.Id))
            {
                wf.CreateControl();
                List<FlatButton> btns = new List<FlatButton>();
                CollectButtons(wf, btns);
                FlatButton addBtn = btns.FirstOrDefault(b => b.Text == "Ajouter une ligne");
                FlatButton delBtn = btns.FirstOrDefault(b => b.Text == "Retirer");
                Check(addBtn != null && !addBtn.Enabled, "T72 (m2) bouton 'Ajouter une ligne' desactive sur travail facture");
                Check(delBtn != null && !delBtn.Enabled, "T72 (m2) bouton 'Retirer' desactive sur travail facture");
            }
        }

        private static void CollectButtons(Control root, List<FlatButton> acc)
        {
            foreach (Control child in root.Controls)
            {
                FlatButton fb = child as FlatButton;
                if (fb != null) acc.Add(fb);
                CollectButtons(child, acc);
            }
        }
    }
}
