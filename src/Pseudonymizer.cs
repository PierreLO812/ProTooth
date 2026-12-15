// Établi — AGPL-3.0
// RGPD : export d'un patient (CSV de ses travaux + ZIP des pieces
// dechiffrees) et anonymisation refusée tant que la conservation MDR
// court (le motif legal prime ; voir docs/rgpd.md).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Etabli
{
    public static class Pseudonymizer
    {
        // Export complet d'un patient : dossier choisi par l'utilisateur,
        // pieces dechiffrees sur demande explicite (sortie volontaire).
        // Retourne le chemin du fichier ZIP cree.
        public static string ExportPatient(string patientId, string targetFolder)
        {
            Store.EnsureCan("data.purge");
            Patient p = Store.GetPatient(patientId);
            if (p == null) throw new Exception("Patient introuvable.");
            List<Travail> works = new List<Travail>();
            foreach (Travail t in Store.Data.Travaux)
            {
                if (t.PatientId == patientId) works.Add(t);
            }

            StringBuilder csv = new StringBuilder();
            csv.Append("Numero;Cabinet;Statut;Reception;Livraison;Lignes;TotalHT\r\n");
            long total = 0;
            foreach (Travail t in works)
            {
                int lines = 0;
                long ht = 0;
                foreach (LigneTravail l in Store.LinesFor(t.Id))
                {
                    lines++;
                    ht += l.PrixHtCents * l.Quantite;
                }
                total += ht;
                csv.Append(Store.CsvQuote(t.Numero) + ";" +
                    Store.CsvQuote(Store.ClientName(t.ClientId)) + ";" +
                    t.Statut + ";" + t.DateReception + ";" + t.DateLivraisonReelle + ";" +
                    lines + ";" + (ht / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "\r\n");
            }
            csv.Append("\r\nTotal HT:;" + (total / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "\r\n");

            string dir = targetFolder;
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string baseName = "export-patient-" + p.Code;
            string zipPath = Path.Combine(dir, baseName + ".zip");
            int ver = 1;
            while (File.Exists(zipPath))
            {
                zipPath = Path.Combine(dir, baseName + "-" + ver + ".zip");
                ver++;
            }

            Dictionary<string, byte[]> entries = new Dictionary<string, byte[]>();
            entries["travaux.csv"] = Encoding.UTF8.GetBytes(csv.ToString());
            foreach (Travail t in works)
            {
                foreach (FichierRef f in Store.FilesFor(t.Id))
                {
                    try
                    {
                        byte[] plain = Store.ReadFileBytes(f);
                        entries["pieces/" + t.Numero + "/" + f.Nom] = plain;
                    }
                    catch
                    {
                        // piece illisible : signalee, l'export continue
                        entries["pieces/" + t.Numero + "/" + f.Nom + ".ERREUR.txt"] =
                            Encoding.UTF8.GetBytes("Pièce illisible lors de l'export.");
                    }
                }
            }
            string tmp = zipPath + ".tmp";
            using (ZipWriter zw = new ZipWriter(tmp))
            {
                foreach (KeyValuePair<string, byte[]> kv in entries)
                {
                    zw.Add(kv.Key, kv.Value);
                }
            }
            File.Move(tmp, zipPath);
            Store.Audit("rgpd.export", "patient", patientId,
                "Export RGPD du patient " + p.Code + " (" + works.Count + " travaux) vers " + Path.GetFileName(zipPath) + ".");
            Store.Save();
            return zipPath;
        }

        // Anonymisation : refusee tant qu'un travail du patient est sous
        // conservation MDR. Le code patient reste (il n'est pas nominatif).
        public static void PseudonymizePatient(string patientId)
        {
            Store.EnsureCan("data.purge");
            Patient p = Store.GetPatient(patientId);
            if (p == null) throw new Exception("Patient introuvable.");
            List<Travail> works = new List<Travail>();
            foreach (Travail t in Store.Data.Travaux)
            {
                if (t.PatientId == patientId) works.Add(t);
            }
            DateTime now = Clock.Now();
            foreach (Travail t in works)
            {
                if (!Store.WorkRetentionExpired(t))
                {
                    throw new Exception("Anonymisation refusée : le travail " + t.Numero +
                        " est encore sous conservation MDR (jusqu'au " +
                        Store.RetentionUntil(t).ToString("dd/MM/yyyy") +
                        "). Le dossier MDR prime sur l'effacement pendant la durée légale.");
                }
            }
            p.Nom = "";
            p.Prenom = "";
            p.Initiales = "";
            p.AnneeNaissance = 0;
            Store.Audit("rgpd.pseudonymize", "patient", patientId,
                "Anonymisation du patient " + p.Code + " (" + works.Count + " travaux, conservation écoulée).");
            Store.Save();
        }
    }
}
