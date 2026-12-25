// Établi — AGPL-3.0
// FEC (M11, 1.1.0) : fichier des écritures comptables de l'article A47 A-1
// du LPF — 18 colonnes dans l'ordre légal, séparateur tabulation, montants
// en euro à 2 décimales. Tous les montants sont calculés en centimes
// entiers (long), jamais en nombre à virgule flottante ; arrondi
// comptable unique demi-supérieur au centime (voir StoreBilling.TvaOfLine).
// Chaque écriture est équilibrée au centime (débit == crédit, vérifié
// avant export) et la numérotation des écritures est continue sans trou.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Etabli
{
    public static partial class Store
    {
        // 18 colonnes FEC dans l'ordre légal de l'article A47 A-1 du LPF.
        internal static readonly string[] FecColumns = new string[]
        {
            "JournalCode", "JournalLib", "EcritureNum", "EcritureDate",
            "CompteNum", "CompteLib", "CompAuxNum", "CompAuxLib",
            "PieceRef", "PieceDate", "EcritureLib",
            "Debit", "Credit", "EcritureLet", "DateLet",
            "ValidDate", "Montantdevise", "Idevise"
        };

        // Export FEC : JournalCode=VT, équilibre débit/credit par écriture,
        // avoirs inversés (C 411 / D 701 / D 445710). Intervalle inclusif
        // sur les deux bornes (from.Date <= d <= to.Date).
        // « Généré à partir des factures du logiciel, à contrôler avec votre comptable. »
        public static string ExportFec(DateTime from, DateTime to)
        {
            EnsureClientCodes();
            CultureInfo fr = CultureInfo.GetCultureInfo("fr-FR");
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(string.Join("\t", FecColumns));
            int ecriture = 0;
            foreach (Facture f in Data.Factures.Where(x => x.Statut == "emise")
                .OrderBy(x => x.DateEmission)
                .ThenBy(x => x.EmiseUtc ?? "")
                .ThenBy(x => x.TypeFacture == "avoir" ? 1 : 0)
                .ThenBy(x => x.Numero))
            {
                DateTime d;
                if (!DateTime.TryParseExact(f.DateEmission, "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out d)) continue;
                if (d.Date < from.Date || d.Date > to.Date) continue;
                if (f.TotalTtc == 0) continue;
                ecriture++;
                bool isAvoir = (f.TypeFacture == "avoir");
                string num = ecriture.ToString("00000", CultureInfo.InvariantCulture);
                string cname = ClientName(f.ClientId);
                string ccode = ClientCode(f.ClientId);
                if (string.IsNullOrEmpty(ccode)) ccode = "C00000";
                string lib = (isAvoir ? "Avoir " : "Facture ") + f.Numero + " " + cname;
                string dd = f.DateEmission.Replace("-", "");
                string ttcS = (f.TotalTtc / 100m).ToString("0.00", fr);
                string htS = (f.TotalHt / 100m).ToString("0.00", fr);
                string tvaS = (f.TotalTva / 100m).ToString("0.00", fr);

                // une écriture = 2 ou 3 lignes, construite puis vérifiée
                // équilibrée au centime avant d'être ajoutée au fichier.
                List<string> rows = new List<string>();
                long debitCents = 0;
                long creditCents = 0;
                if (!isAvoir)
                {
                    // facture : D 411000 TTC / C 701000 HT / C 445710 TVA
                    rows.Add("VT\tVentes\t" + num + "\t" + dd + "\t411000\tClients\t" + ccode + "\t" +
                        cname + "\t" + f.Numero + "\t" + dd + "\t" + lib + "\t" + ttcS + "\t0,00\t\t\t" + dd + "\t\t");
                    debitCents += f.TotalTtc;
                    rows.Add("VT\tVentes\t" + num + "\t" + dd + "\t701000\tVentes de produits\t" + ccode + "\t" +
                        cname + "\t" + f.Numero + "\t" + dd + "\t" + lib + "\t0,00\t" + htS + "\t\t\t" + dd + "\t\t");
                    creditCents += f.TotalHt;
                    if (f.TotalTva != 0)
                    {
                        rows.Add("VT\tVentes\t" + num + "\t" + dd + "\t445710\tTVA collectée\t" + ccode + "\t" +
                            cname + "\t" + f.Numero + "\t" + dd + "\t" + lib + "\t0,00\t" + tvaS + "\t\t\t" + dd + "\t\t");
                        creditCents += f.TotalTva;
                    }
                }
                else
                {
                    // avoir : C 411000 TTC / D 701000 HT / D 445710 TVA
                    rows.Add("VT\tVentes\t" + num + "\t" + dd + "\t411000\tClients\t" + ccode + "\t" +
                        cname + "\t" + f.Numero + "\t" + dd + "\t" + lib + "\t0,00\t" + ttcS + "\t\t\t" + dd + "\t\t");
                    creditCents += f.TotalTtc;
                    rows.Add("VT\tVentes\t" + num + "\t" + dd + "\t701000\tVentes de produits\t" + ccode + "\t" +
                        cname + "\t" + f.Numero + "\t" + dd + "\t" + lib + "\t" + htS + "\t0,00\t\t\t" + dd + "\t\t");
                    debitCents += f.TotalHt;
                    if (f.TotalTva != 0)
                    {
                        rows.Add("VT\tVentes\t" + num + "\t" + dd + "\t445710\tTVA collectée\t" + ccode + "\t" +
                            cname + "\t" + f.Numero + "\t" + dd + "\t" + lib + "\t" + tvaS + "\t0,00\t\t\t" + dd + "\t\t");
                        debitCents += f.TotalTva;
                    }
                }
                // garde d'équilibre au centime : ne doit jamais échouer
                // (les trois montants viennent des mêmes long du conteneur).
                if (debitCents != creditCents)
                    throw new Exception("Écriture comptable déséquilibrée pour " + f.Numero +
                        " : export refusé. Envoyez le journal au support.");
                foreach (string row in rows) sb.AppendLine(row);
            }
            return sb.ToString();
        }
    }
}
