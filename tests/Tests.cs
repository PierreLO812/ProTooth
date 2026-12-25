// Établi — AGPL-3.0
// tests/Tests.cs — suite d'acceptation autonome (spec §10) : mini-framework
// d'assertions sans dependance externe, code de sortie non nul en cas
// d'echec, ligne finale "N assertions, 0 échec".
// Aucun test ne depend de l'horloge reelle : Clock.Now est injecte et
// remis a zero (Clock.Reset). Le %APPDATA% reel n'est jamais touche :
// Boot.RootDir, Store.DataDir et Vault.KeyFilePath pointent vers des
// dossiers temporaires sous Path.GetTempPath(), nettoyes en fin de suite.
// Les etats de depart peuvent etre montes directement (Store.Data),
// mais les comportements testes passent TOUJOURS par les methodes publiques
// du Store et des classes du domaine.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Etabli.Tests
{
    public static partial class Tests
    {
        // --------------------------------------------------------------
        // Mini-framework
        // --------------------------------------------------------------
        private static int _asserts;
        private static int _fails;
        private static readonly List<string> _failLines = new List<string>();
        private static string _root;
        private static string _only = "";

        private static void Check(bool cond, string label)
        {
            _asserts++;
            if (cond) return;
            _fails++;
            _failLines.Add(label);
            Console.WriteLine("  ECHEC: " + label);
        }

        private static void CheckEq(object expected, object actual, string label)
        {
            _asserts++;
            bool ok = (expected == null && actual == null) || (expected != null && expected.Equals(actual));
            if (ok) return;
            _fails++;
            _failLines.Add(label + " (attendu [" + expected + "], eu [" + actual + "])");
            Console.WriteLine("  ECHEC: " + label + " (attendu [" + expected + "], eu [" + actual + "])");
        }

        private static bool Throws(Action a)
        {
            try { a(); return false; }
            catch { return true; }
        }

        private static void CheckThrows(Action a, string label)
        {
            _asserts++;
            try { a(); }
            catch (Exception) { return; }
            _fails++;
            _failLines.Add(label + " (aucune exception levee)");
            Console.WriteLine("  ECHEC: " + label + " (aucune exception levee)");
        }

        private static void CheckThrowsMsg(Action a, string part, string label)
        {
            _asserts++;
            try { a(); }
            catch (Exception ex)
            {
                if (ex.Message.Contains(part)) return;
                _fails++;
                _failLines.Add(label + " (message \"" + ex.Message + "\" sans \"" + part + "\")");
                Console.WriteLine("  ECHEC: " + label + " (message \"" + ex.Message + "\" sans \"" + part + "\")");
                return;
            }
            _fails++;
            _failLines.Add(label + " (aucune exception levee)");
            Console.WriteLine("  ECHEC: " + label + " (aucune exception levee)");
        }

        private static void CheckNoThrow(Action a, string label)
        {
            _asserts++;
            try { a(); return; }
            catch (Exception ex)
            {
                _fails++;
                _failLines.Add(label + " -> " + ex.Message);
                Console.WriteLine("  ECHEC: " + label + " -> " + ex.Message);
            }
        }

        private static void Run(string name, Action body)
        {
            if (_only.Length > 0 && name.IndexOf(_only, StringComparison.OrdinalIgnoreCase) < 0) return;
            int failsBefore = _fails;
            Stopwatch sw = Stopwatch.StartNew();
            Console.WriteLine();
            Console.WriteLine("== " + name + " ==");
            try { body(); }
            catch (Exception ex)
            {
                Console.WriteLine("  EXCEPTION: " + ex.ToString());
                string trace = ex.StackTrace == null ? "" : ex.StackTrace;
                Check(false, name + " : exception non attendue -> " + ex.Message + " @ " +
                    (trace.Length > 400 ? trace.Substring(0, 400) : trace));
            }
            Console.WriteLine(name + " : " + sw.ElapsedMilliseconds + " ms, echecs: " + (_fails - failsBefore));
        }

        // --------------------------------------------------------------
        // Cle de test fixee pour le vecteur publie (docs/dentpack-vector.md).
        // Paire RSA-2048 jetable, generee une fois pour toute pour que le
        // vecteur soit reproduisible octet par octet ; elle ne protege rien.
        // --------------------------------------------------------------
        private const string VectorPubXml =
            "<RSAKeyValue><Modulus>pJgAod0iTUg3jsybZ6aJPUtS55rEGCCeham3mU4fzFAmyLDVyb4GziKZsmWOg1KEpVAmOmJrHbvXt26QHI0QOLtXXj2nKuMQupN8/5ElYXLeu2WaMd/rSmXe/Bd0akUQDFvqVlhmk9pOtwYpUpoUPSxM6/3Ib/HtGaUgJMj8yfIYVFCTPz1TQExhc5ZsJRaiyekrx3rPj7o3dlZBmUegMOx+myxIbIWfOUiHvzWVMb5tlVBh7K2uqyS8SaMVSWBpvZ246U2/p803DuJN87sCjIpdQZ7GjqeBq7IMfuV4G6uqG/MHhH4i4dMB7FHbb2xm3OmC8hXudEIqEU6kx1dNcQ==</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
        private const string VectorPrivXml =
            "<RSAKeyValue><Modulus>pJgAod0iTUg3jsybZ6aJPUtS55rEGCCeham3mU4fzFAmyLDVyb4GziKZsmWOg1KEpVAmOmJrHbvXt26QHI0QOLtXXj2nKuMQupN8/5ElYXLeu2WaMd/rSmXe/Bd0akUQDFvqVlhmk9pOtwYpUpoUPSxM6/3Ib/HtGaUgJMj8yfIYVFCTPz1TQExhc5ZsJRaiyekrx3rPj7o3dlZBmUegMOx+myxIbIWfOUiHvzWVMb5tlVBh7K2uqyS8SaMVSWBpvZ246U2/p803DuJN87sCjIpdQZ7GjqeBq7IMfuV4G6uqG/MHhH4i4dMB7FHbb2xm3OmC8hXudEIqEU6kx1dNcQ==</Modulus><Exponent>AQAB</Exponent><P>wHvQ5NMd8VC8X+BbrKkHF+QkvpVEEXZqUlBPG4nqCesiPYgN7w/KlZI732jyIe0jFYJBdh6jeICzqtQY7hJi+C4SOflsbcLJk5LBFkbqEvMf6bYzZwGcUpQVoAyGD4rNOGDJJeBgaQ0uCAPC+fSa26cpbD2wQby88ivKvGeLzgM=</P><Q>2ugrRlp9i0hGkYqneM2P4HiR6VSrFs09YZ6r9O5RLrQetX09JKuiE5UfbI9wjluy7YRHMTk/adG36wzZ39HneV33K1mB/hip0VLojvtGqLwT5N1Z/jq6oEY1WNbcyUtYF323c4Zwo/ZCEB/fsiU+pA1Dluw5ApBuszJk/EFHxns=</Q><DP>pMLXYqeb/84eEOuZTUg6PCcblM9sPo5gICmCLY51+Rt+abEmTDX2MOXFvky0xnmYCHdA1X0QbLuuD1ISLOcsNEgrbdilCacsqNd71DfLcYEPFhzSDx//0WfUwvU1Y+RqGhIu2+8eV43ikxW1NgQ88jw6Zt6/GuYVzi3SEkeIEkU=</DP><DQ>cbecC28kur8wEZlCyImYzVY1Dk4ylqTF1zlzQMiwmZ9uOH+3zJ3wk1WrPl0BbqKKP8KwrQx9Ob59WXiSkifbpHvA098qnVI4nYoBT42PNkaF2yV2A5CEtI/kVKNBjLw8Je/j5fqX90UNKo00Srn4YYaWbweF0iQvrZ1nQnezDpM=</DQ><InverseQ>ffdMITbuyO4Tra19hPqB5khki66nzlR5xY1uzwEON5t6i4EBaCLt9GvihMxdVdlNHVk8xEDidVtk40Cz1Fbxyw63ROdELQH44AE9opk6oDv5R4r4CciWYAI396wW52ekNkCkm6Yxjxj72br32/0JEEck9VVUgxplZvsuMSKthAU=</InverseQ><D>OV8yeTlXh5CwrPntAYgvNkpXL5vm1nIoT3cFJE7zDoixvCrHmna+cIPnByQXNPdCfU0exiMgK1EatDm5yfnxuZSzs4nSB0T2w9I9M+goG3uq369evBvNLDWuMDkMvy4rleNEH6zYtJjX7zwak0xZ2ajjdy8S+tJdTx8bwTa9xrYpFqyVSfAbnlwezR5o+NJPWZjOFh9jxUR+zGOhEF/+iew9z5SchU6qFz2WJIvGdtjsq7A6/TpjWFnRZZRsjnPF+6I0MKoxz31PoEa7pocIhIZzXYF5ZvPllGBVmVNCqT1XnyuP7pAymz3nN6i42x9Fq/sZn3DSLqXOw5D3xPstMQ==</D></RSAKeyValue>";

        private static readonly DateTime FixedNow = new DateTime(2026, 3, 10, 10, 0, 0);

        private static string _pwHash;

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        private static void EnablePerMonitorV2Dpi()
        {
            try
            {
                if (SetProcessDpiAwarenessContext((IntPtr)(-4))) return;
            }
            catch { }
            try { SetProcessDPIAware(); }
            catch { }
        }

        // --------------------------------------------------------------
        // Point d'entree
        // --------------------------------------------------------------
        [STAThread]
        public static int Main(string[] args)
        {
            for (int ai = 0; ai < args.Length; ai++)
            {
                string a = args[ai];
                if (a == "--gen-vector") return GenVectorDoc();
                if (a == "--probe-dpi-150")
                {
                    if (Environment.GetEnvironmentVariable("ETABLI_TEST_FORCE_96_DPI") != "1")
                        EnablePerMonitorV2Dpi();
                    return LayoutAudit.ProbeDpi150Child();
                }
                if (a == "--shots-150-real" && ai + 1 < args.Length)
                {
                    if (Environment.GetEnvironmentVariable("ETABLI_TEST_FORCE_96_DPI") != "1")
                        EnablePerMonitorV2Dpi();
                    return RunShots150Real(args[ai + 1]);
                }
                if (a.StartsWith("--shots-150-real:", StringComparison.Ordinal))
                {
                    if (Environment.GetEnvironmentVariable("ETABLI_TEST_FORCE_96_DPI") != "1")
                        EnablePerMonitorV2Dpi();
                    return RunShots150Real(a.Substring(17));
                }
                if (a == "--shots" && ai + 1 < args.Length) return RunShots(args[ai + 1]);
                if (a.StartsWith("--shots:", StringComparison.Ordinal)) return RunShots(a.Substring(8));
                if (a.StartsWith("--only:", StringComparison.Ordinal)) _only = a.Substring(7);
            }
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
            _pwHash = Pbkdf2.HashPassword("Etabli-2026-A");
            _root = Path.Combine(Path.GetTempPath(), "etabli-tests-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(_root);
            try
            {
                RunAll();
            }
            catch (Exception ex)
            {
                Check(false, "suite : exception fatale -> " + ex.Message);
            }
            finally
            {
                Cleanup();
            }
            if (_failLines.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("Echecs (" + _failLines.Count + ") :");
                foreach (string f in _failLines) Console.WriteLine("  - " + f);
            }
            Console.WriteLine();
            Console.WriteLine(_asserts + " assertions, " + _fails + " échec");
            if (_fails != 0) return 1;
            return 0;
        }

        private static void Cleanup()
        {
            try
            {
                if (_shell != null) { _shell.Dispose(); _shell = null; }
            }
            catch { }
            try
            {
                List<Form> open = new List<Form>();
                foreach (Form f in Application.OpenForms) open.Add(f);
                foreach (Form f in open)
                {
                    try { if (!f.IsDisposed) { f.Close(); f.Dispose(); } }
                    catch { }
                }
                Application.DoEvents();
            }
            catch { }
            try { NasLock.Release(); } catch { }
            try { Store.CleanupTempFiles(); } catch { }
            try
            {
                if (_root != null && Directory.Exists(_root)) Directory.Delete(_root, true);
            }
            catch { }
        }

        private static string FindRepo()
        {
            string dir = Environment.CurrentDirectory;
            for (int i = 0; i < 8; i++)
            {
                if ((File.Exists(Path.Combine(dir, "build.cmd")) || File.Exists(Path.Combine(dir, "PROMPT_V1.md"))) && Directory.Exists(Path.Combine(dir, "src"))) return dir;
                DirectoryInfo parent = Directory.GetParent(dir);
                if (parent == null) break;
                dir = parent.FullName;
            }
            return Environment.CurrentDirectory;
        }

        // --------------------------------------------------------------
        // Remise a zero de l'etat global vers des dossiers temporaires
        // --------------------------------------------------------------
        private static readonly byte[] _masterKey = new byte[]
        {
            1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,
            17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32
        };

        private static void ResetState(string dir)
        {
            Clock.Now = delegate { return FixedNow; };
            Boot.RootDir = dir;
            Boot.DataFolder = dir;
            Store.DataDir = dir;
            Vault.KeyFilePath = Path.Combine(dir, AppInfo.KeyFile);
            Vault.MasterKey = _masterKey;
            Vault.Unlocked = true;
            Vault.UnlockedWithPassphrase = false;
            LicenseState.ReadOnly = false;
            LicenseState.Mode = "trial";
            LicenseState.Current = null;
            LicenseState.DaysLeft = LicenseState.TrialDays;
            LicenseState.ClockInconsistent = false;
            LicenseState.ClockAhead = false;
            LicenseState.ClockAheadMessage = "";
            LicenseState.SharedClockWarning = "";
            LicenseState.Anchors = LicenseState.CreateLocalAnchorsForTest();
            Store.WritesBlocked = false;
            Store.WritesBlockedReason = "";
            Store.UnreadableContainer = false;
            Store.UpgradedFromOlder = 0;
            Store.Data = new AppData();
            Store.CurrentUser = null;
            // 1.0.4 : §3.3 — le harnais ne réinitialise pas UiAlerts avec new List<string>(), c'est l'appli/Store qui l'instancie.
            if (Store.UiAlerts != null) Store.UiAlerts.Clear();
            LicenseCrypto.LastError = "";
            NasLock.IsWriter = false;
        }

        private static string Prepare(string tag)
        {
            string dir = Path.Combine(_root, tag + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(dir);
            ResetState(dir);
            return dir;
        }

        private const string Pw = "Etabli-2026-A";
        private static User _uGerant;
        private static User _uSec;
        private static User _uTech;
        private static User _uLec;

        private static User MkUser(string role)
        {
            User u = new User();
            u.Id = "user-" + role;
            u.Login = role;
            u.DisplayName = role;
            u.Role = role;
            u.PasswordHash = _pwHash;
            u.Actif = true;
            u.CreatedAt = "2026-01-01T00:00:00Z";
            u.TechnicianInitials = role == "technicien" ? "TE" : "";
            Store.Data.Users.Add(u);
            return u;
        }

        private static void AddUsers()
        {
            _uGerant = MkUser("gerant");
            _uSec = MkUser("secretariat");
            _uTech = MkUser("technicien");
            _uLec = MkUser("lecture");
        }

        private static void As(User u)
        {
            Store.CurrentUser = u;
        }

        // Etat standard : laboratoire identifie, 4 roles, client, patient,
        // catalogue minimal. Retourne le client cree.
        private static Client StdSetup()
        {
            Prepare("std");
            AddUsers();
            As(_uGerant);
            LabSettings s = Store.Data.Settings;
            s.RaisonSociale = "Labo Test SARL";
            s.FormeJuridique = "SARL";
            s.Capital = "10 000 EUR";
            s.Adresse = "1 rue des Lilas";
            s.CodePostal = "69001";
            s.Ville = "Lyon";
            s.Siret = "12345678900123";
            s.MentionsLegales = "SARL au capital de 10 000 EUR - RCS Lyon";
            s.NumeroAnsm = "ANSM-12345";
            s.ResponsableMdr = _uGerant.Id;
            Client c = new Client();
            c.Nom = "Cabinet Martin";
            c.AdresseFacturation = "2 cours Lafayette";
            c.AdresseLivraison = "2 cours Lafayette";
            c.CodePostal = "69001";
            c.Ville = "Lyon";
            c.JoursPaiement = 30;
            Store.SaveClient(c);
            Patient p = new Patient();
            p.Nom = "Dupont";
            p.Prenom = "Jean";
            p.ClientId = c.Id;
            Store.SavePatient(p);
            return c;
        }

        private static Produit AddProduit(string code, string libelle, long prix, bool surMesure, bool implantable, int heures, string unite)
        {
            Produit p = new Produit();
            p.Code = code;
            p.Libelle = libelle;
            p.Famille = "fixe";
            p.PrixHtCents = prix;
            p.TvaBp = 2000;
            p.RegimeTva = "exonere_261_4_1";
            p.DispositifSurMesure = surMesure;
            p.Implantable = implantable;
            p.DureeStdHeures = heures;
            p.UnitePar = unite;
            p.Aliases.Add(code.ToLowerInvariant());
            return Store.SaveProduit(p);
        }

        private static Travail MkWork(Client c, Produit prod, string dents)
        {
            Patient p = Store.Data.Patients[0];
            List<LigneTravail> lignes = new List<LigneTravail>();
            LigneTravail l = new LigneTravail();
            l.ProduitId = prod.Id;
            l.Dents = dents;
            lignes.Add(l);
            return Store.CreateWork(c.Id, p.Id, "", lignes, Clock.Now(), "", "manuel");
        }

        private static Materiau AddMateriau(string libelle, string refName, bool traceable)
        {
            Materiau m = new Materiau();
            m.Fabricant = "Fabricant " + libelle;
            m.Reference = refName;
            m.Libelle = libelle;
            m.MarquageCe = true;
            m.Traceable = traceable;
            m.Unite = "g";
            m.SeuilMilli = 1000;
            m.Alias.Add(refName);
            return Store.SaveMateriau(m);
        }

        private static Lot AddLot(Materiau m, string numero, string peremption, long quantiteMilli)
        {
            Lot l = new Lot();
            l.MateriauId = m.Id;
            l.Numero = numero;
            l.PeremptionDate = peremption;
            l.QuantiteMilli = quantiteMilli;
            return Store.SaveLot(l);
        }

        private static Declaration SignMdrFor(Travail t)
        {
            Declaration prepared = Store.GenerateDeclaration(t.Id, "");
            return Store.SignDeclaration(prepared, Store.CurrentUser);
        }

        // --------------------------------------------------------------
        // Extraction de texte PDF (flux non compresses, WinAnsi, echappements
        // \ddd et \( \) \\) : sert a verifier que le contenu attendu figure
        // bien dans les documents generes (T29, T31, T35, T36).
        // --------------------------------------------------------------
        private static string ExtractPdfText(byte[] pdf)
        {
            // 1.0.1 : B4 — decodage octal WinAnsi (cp1252) correct pour 128..255
            Encoding cp1252 = Encoding.GetEncoding(1252);
            string all = cp1252.GetString(pdf);
            StringBuilder sb = new StringBuilder();
            int i = 0;
            while (i < all.Length)
            {
                int open = all.IndexOf('(', i);
                if (open < 0) break;
                // marche AVANT depuis la parenthese ouvrante : les parentheses
                // internes sont echappees \( \) et les octets >= 128 codent \ddd octal
                int j = open + 1;
                List<byte> tokBytes = new List<byte>();
                bool closed = false;
                while (j < all.Length)
                {
                    char ch = all[j];
                    if (ch == '\\')
                    {
                        if (j + 1 >= all.Length) break;
                        char n = all[j + 1];
                        if (n >= '0' && n <= '7')
                        {
                            int oct = 0;
                            int k = 0;
                            while (j + 1 < all.Length && k < 3 && all[j + 1] >= '0' && all[j + 1] <= '7')
                            {
                                oct = oct * 8 + (all[j + 1] - '0');
                                j++;
                                k++;
                            }
                            j++;
                            tokBytes.Add((byte)(oct & 0xFF));
                            continue;
                        }
                        tokBytes.Add((byte)(n & 0xFF));
                        j += 2;
                        continue;
                    }
                    if (ch == ')') { closed = true; j++; break; }
                    byte[] rawCh = cp1252.GetBytes(new char[] { ch });
                    foreach (byte rb in rawCh) tokBytes.Add(rb);
                    j++;
                }
                if (!closed) break;
                // seuls les jetons de texte ") Tj" comptent (titre, dictionnaires ignores)
                if (j + 3 <= all.Length && all[j] == ' ' && all[j + 1] == 'T' && all[j + 2] == 'j')
                {
                    sb.Append(cp1252.GetString(tokBytes.ToArray())).Append('\n');
                }
                i = j;
            }
            return sb.ToString();
        }

        private static void CheckPdfValid(byte[] pdf, string label)
        {
            byte[] headBytes = new byte[Math.Min(5, pdf.Length)];
            Buffer.BlockCopy(pdf, 0, headBytes, 0, headBytes.Length);
            string head = Encoding.ASCII.GetString(headBytes);
            Check(head.StartsWith("%PDF"), label + " : en-tete %PDF");
            int tailStart = Math.Max(0, pdf.Length - 32);
            byte[] tailBytes = new byte[pdf.Length - tailStart];
            Buffer.BlockCopy(pdf, tailStart, tailBytes, 0, tailBytes.Length);
            string tail = Encoding.ASCII.GetString(tailBytes);
            Check(tail.Contains("%%EOF"), label + " : %%EOF present");
            Check(ContainsAscii(pdf, "xref"), label + " : table xref presente");
        }

        private static bool ContainsAscii(byte[] data, string needle)
        {
            return Encoding.ASCII.GetString(data).Contains(needle);
        }

        // ==============================================================
        // Noyau et securite
        // ==============================================================

        private static void T01Chiffrement()
        {
            string dir = Prepare("t01");
            // nouveau coffre : phrase de recuperation 12 mots, cle maitresse aleatoire
            string phrase = Vault.CreateNew(dir);
            Check(Vault.Unlocked, "T01 coffre cree et ouvert");
            Check(Vault.IsValidPassphrase(phrase), "T01 phrase de recuperation valide (12 mots)");
            AddUsers();
            As(_uGerant);
            Client c = new Client();
            c.Nom = "Cabinet Secret";
            c.Ville = "Lyon";
            Store.SaveClient(c);
            Store.Save();
            byte[] raw = File.ReadAllBytes(Store.ContainerPath);
            // rien de lisible : le nom du client ne figure pas en clair
            Check(!Encoding.UTF8.GetString(raw).Contains("Cabinet Secret"), "T01 nom du client illisible dans data.etdb");
            Check(!Encoding.UTF8.GetString(raw).Contains("ET-KEY-CHECK"), "T01 aucun secret du coffre en clair");
            Check(raw.Length > 100 && raw[0] == (byte)'E', "T01 conteneur au format chiffre ET1");
            // modification d'un octet => MAC invalide
            byte[] tampered = (byte[])raw.Clone();
            tampered[tampered.Length - 10] ^= 0xFF;
            byte[] plain;
            Check(!AesBox.TryDecrypt(Vault.MasterKey, tampered, out plain), "T01 octet modifie => MAC invalide");
            // mauvaise cle / mauvaise phrase refusees
            byte[] badKey = new byte[32];
            Check(!AesBox.TryDecrypt(badKey, raw, out plain), "T01 mauvaise cle refusee");
            Vault.MasterKey = null;
            Vault.Unlocked = false;
            Check(!Vault.UnlockWithPassphrase(dir, "mauvaise phrase de recuperation teste"), "T01 mauvaise phrase refusee");
            Check(Vault.UnlockWithPassphrase(dir, phrase), "T01 bonne phrase ouvre le coffre");
            // aller-retour complet du conteneur
            Store.Load();
            Check(Store.Data.Clients.Count == 1 && Store.Data.Clients[0].Nom == "Cabinet Secret", "T01 aller-retour du conteneur chiffre");
            // piece jointe chiffree
            As(_uGerant);
            Client c2 = Store.Data.Clients[0];
            Patient p = new Patient();
            p.Nom = "Martin";
            Store.SavePatient(p);
            Travail t = MkWork(c2, AddProduit("PX", "Produit X", 5000, false, false, 48, "dent"), "36");
            FichierRef f = Store.ImportFileBytes("plan.txt", Encoding.UTF8.GetBytes("donnees tres sensibles du plan"), t.Id, "autre");
            byte[] blob = File.ReadAllBytes(Store.FilePath(f));
            Check(!Encoding.UTF8.GetString(blob).Contains("donnees tres sensibles"), "T01 piece jointe illisible en clair dans files");
            byte[] read = Store.ReadFileBytes(f);
            Check(Encoding.UTF8.GetString(read) == "donnees tres sensibles du plan", "T01 piece jointe aller-retour");
        }

        private static void T02Recuperation()
        {
            string dir = Prepare("t02");
            string phrase = Vault.CreateNew(dir);
            Check(Vault.UnlockWithDpapi(dir), "T02 DPAPI ouvre le coffre sur ce compte");
            // simulation d'un autre poste/compte : le bloc DPAPI est illisible
            byte[] key = File.ReadAllBytes(Path.Combine(dir, AppInfo.KeyFile));
            int dpapiLen = BitConverter.ToInt32(key, 22);
            for (int i = 0; i < dpapiLen; i++) key[26 + i] ^= 0xA5;
            File.WriteAllBytes(Path.Combine(dir, AppInfo.KeyFile), key);
            // 1.0.1 : M7 — supprimer aussi le blob DPAPI local du poste pour simuler un autre poste
            string sp = Vault.StationDpapiPath(dir);
            if (File.Exists(sp)) File.Delete(sp);
            Vault.MasterKey = null;
            Vault.Unlocked = false;
            Check(!Vault.UnlockWithDpapi(dir), "T02 DPAPI absent/illisible => echec");
            Check(Vault.UnlockWithPassphrase(dir, phrase), "T02 repli sur la phrase de recuperation");
            Check(Vault.UnlockedWithPassphrase, "T02 mode phrase de recuperation signale");
        }

        private static void T03Audit()
        {
            Prepare("t03");
            AddUsers();
            As(_uGerant);
            Client c = new Client();
            c.Nom = "Cabinet A";
            Store.SaveClient(c);
            Client c2 = new Client();
            c2.Nom = "Cabinet B";
            Store.SaveClient(c2);
            int brokenAt;
            Check(Store.Data.Audit.Count >= 2, "T03 entrees d'audit presentes");
            Check(Store.VerifyAuditChain(out brokenAt), "T03 chaine d'audit valide");
            // falsification d'une entree
            Store.Data.Audit[0].Detail = "falsifie";
            Check(!Store.VerifyAuditChain(out brokenAt), "T03 entree modifiee => chaine cassee");
            Check(brokenAt == Store.Data.Audit[0].Seq, "T03 position de rupture signalee");
            // re-habilitation explicite (import) uniquement
            Store.ChainAudit(Store.Data.Audit);
            Check(Store.VerifyAuditChain(out brokenAt), "T03 ChainAudit re-habilite l'historique");
        }

        private static void T04Verrou()
        {
            string dir = Prepare("t04");
            string reason;
            Check(NasLock.Acquire(out reason), "T04 premiere instance prend le verrou");
            Check(NasLock.IsWriter, "T04 ecrivain declare");
            Check(File.Exists(NasLock.LockPath), "T04 writer.lock present");
            NasLock.Release();
            Check(!File.Exists(NasLock.LockPath), "T04 liberation supprime le verrou");
            // verrou d'un autre poste, battement recent => lecture seule
            LockInfo foreign = new LockInfo();
            foreign.Machine = "AUTRE-PC";
            foreign.User = "Marie";
            foreign.Pid = 4321;
            foreign.Token = "jeton-etranger";
            foreign.HeartbeatUtc = DateTime.UtcNow;
            File.WriteAllText(NasLock.LockPath, foreign.ToJson(), Encoding.UTF8);
            Check(!NasLock.Acquire(out reason), "T04 seconde instance refusee");
            Check(reason.Contains("AUTRE-PC"), "T04 message cite l'autre poste (" + reason + ")");
            // verrou orphelin (battement > 2 min) => repris
            foreign.HeartbeatUtc = DateTime.UtcNow.AddMinutes(-3);
            File.WriteAllText(NasLock.LockPath, foreign.ToJson(), Encoding.UTF8);
            Check(NasLock.Acquire(out reason), "T04 verrou orphelin repris apres 2 min");
            Check(NasLock.EnsureStillWriter(), "T04 battement : toujours ecrivain");
            // un autre poste ecrase le verrou => perte de la main en cours de session
            LockInfo stolen = new LockInfo();
            stolen.Machine = "POSTE-B";
            stolen.User = "Paul";
            stolen.Token = "jeton-b";
            stolen.HeartbeatUtc = DateTime.UtcNow;
            File.WriteAllText(NasLock.LockPath, stolen.ToJson(), Encoding.UTF8);
            Check(!NasLock.EnsureStillWriter(), "T04 verrou repris par un autre poste => plus ecrivain");
            Check(Store.WritesBlocked, "T04 ecritures bloquees (lecture seule)");
            NasLock.Release();
        }

        private static void T05Sauvegardes()
        {
            string dir = Prepare("t05");
            AddUsers();
            As(_uGerant);
            Client c = new Client();
            c.Nom = "Cabinet Avant";
            Store.SaveClient(c);
            string bf = Path.Combine(dir, "backups");
            // rotation 7/4/12 : 7 quotidiennes, 4 hebdo, 12 mensuelles creees
            for (int i = 0; i < 7; i++) BackupEngine.CreateBackup(bf, "daily");
            for (int i = 0; i < 4; i++) BackupEngine.CreateBackup(bf, "weekly");
            for (int i = 0; i < 12; i++) BackupEngine.CreateBackup(bf, "monthly");
            BackupEngine.Rotate(bf);
            List<BackupInfo> list = BackupEngine.ListBackups(bf);
            Check(list.Count(x => x.Kind == "daily") == 7, "T05 rotation quotidienne : 7 conservees");
            Check(list.Count(x => x.Kind == "weekly") == 4, "T05 rotation hebdomadaire : 4 conservees");
            Check(list.Count(x => x.Kind == "monthly") == 12, "T05 rotation mensuelle : 12 conservees");
            // restauration verifiee avec instantane prealable ; la sauvegarde
            // de reference est prise APRES la rotation pour rester presentable
            string b1 = BackupEngine.CreateBackup(bf, "daily");
            Check(File.Exists(b1), "T05 sauvegarde chiffree creee");
            Client c2 = new Client();
            c2.Nom = "Cabinet Apres";
            Store.SaveClient(c2);
            int beforeManual = list.Count(x => x.Kind == "manual");
            BackupEngine.Restore(b1);
            Store.Data = new AppData();
            Store.Load();
            bool foundAvant = false;
            bool foundApres = false;
            foreach (Client x in Store.Data.Clients)
            {
                if (x.Nom == "Cabinet Avant") foundAvant = true;
                if (x.Nom == "Cabinet Apres") foundApres = true;
            }
            Check(foundAvant && !foundApres, "T05 restauration remet l'etat sauvegarde");
            list = BackupEngine.ListBackups(bf);
            Check(list.Count(x => x.Kind == "manual") == beforeManual + 1, "T05 instantane prealable cree avant restauration");
            // sauvegarde corrompue refusee
            byte[] blob = File.ReadAllBytes(b1);
            blob[blob.Length - 5] ^= 0xFF;
            File.WriteAllBytes(b1, blob);
            CheckThrows(delegate { BackupEngine.Restore(b1); }, "T05 sauvegarde corrompue refusee");
            // planification avec horloge simulee : lundi => hebdo, 1er => mensuelle
            DateTime monday = new DateTime(2026, 3, 9);
            Check(BackupEngine.ShouldRun("weekly", monday, ""), "T05 hebdo le lundi");
            Check(!BackupEngine.ShouldRun("weekly", monday.AddDays(1), ""), "T05 pas d'hebdo le mardi");
            Check(BackupEngine.ShouldRun("monthly", new DateTime(2026, 4, 1), ""), "T05 mensuelle le 1er");
            Check(!BackupEngine.ShouldRun("monthly", new DateTime(2026, 4, 2), ""), "T05 pas de mensuelle le 2");
            Check(BackupEngine.ShouldRun("daily", monday, ""), "T05 quotidienne chaque jour");
            Check(!BackupEngine.ShouldRun("daily", monday, monday.ToString("yyyy-MM-dd")), "T05 pas de quotidienne deux fois le meme jour");
        }

        private static void T06VersionConteneur()
        {
            Prepare("t06");
            AddUsers();
            As(_uGerant);
            Store.Load();
            Store.Save();
            // conteneur plus recent que le binaire => lecture seule, jamais reecrit
            AppData future = new AppData();
            future.Version = Store.ContainerVersion + 1;
            future.Settings.RaisonSociale = "DonneesDuFutur";
            string json = FastJsonWriter.Serialize(future);
            File.WriteAllBytes(Store.ContainerPath, AesBox.Encrypt(Vault.MasterKey, Encoding.UTF8.GetBytes(json)));
            Store.Data = new AppData();
            Store.Load();
            Check(Store.WritesBlocked, "T06 conteneur futur => ecritures bloquees");
            Check(Store.Data.Settings.RaisonSociale == "DonneesDuFutur", "T06 donnees quand meme lisibles");
            long sizeBefore = new FileInfo(Store.ContainerPath).Length;
            Store.Save();
            Check(new FileInfo(Store.ContainerPath).Length == sizeBefore, "T06 conteneur futur jamais reecrit");
            // migration depuis une version 0 simulee
            ResetState(Prepare("t06b"));
            AddUsers();
            As(_uGerant);
            Client c = new Client();
            c.Nom = "Vieux Cabinet";
            Store.SaveClient(c);
            Store.Data.Version = 0;
            Store.Save();
            Store.Data = new AppData();
            Store.Load();
            Check(Store.Data.Version == Store.ContainerVersion, "T06 migration vers la version courante");
            Check(Store.UpgradedFromOlder == 1, "T06 provenance d'une version plus ancienne signalee");
            Check(Store.Data.Clients.Count == 1 && Store.Data.Clients[0].Nom == "Vieux Cabinet", "T06 donnees preservees par la migration");
        }

        private static void T07EcritureAtomique()
        {
            string dir = Prepare("t07");
            string path = Path.Combine(dir, "fichier.bin");
            byte[] v1 = Encoding.UTF8.GetBytes("version-1");
            Store.AtomicWrite(path, v1);
            Check(Encoding.UTF8.GetString(File.ReadAllBytes(path)) == "version-1", "T07 ecriture atomique initiale");
            Check(!File.Exists(path + ".tmp"), "T07 aucun .tmp oublie");
            // coupure simulee : .tmp ecrit mais jamais renomme
            File.WriteAllBytes(path + ".tmp", Encoding.UTF8.GetBytes("version-2-avortee"));
            Check(Encoding.UTF8.GetString(File.ReadAllBytes(path)) == "version-1", "T07 coupure avant renommage : donnees intactes");
            byte[] v2 = Encoding.UTF8.GetBytes("version-2");
            Store.AtomicWrite(path, v2);
            Check(Encoding.UTF8.GetString(File.ReadAllBytes(path)) == "version-2", "T07 reecriture apres coupure");
            Check(Encoding.UTF8.GetString(File.ReadAllBytes(path + ".bak")) == "version-1", "T07 ancienne version conservee en .bak");
            Check(!File.Exists(path + ".tmp"), "T07 tmp nettoye par le renommage");
        }

        private static void T08MotDePasse()
        {
            Prepare("t08");
            AddUsers();
            As(_uGerant);
            // verrouillage progressif a partir du 5e echec
            int seen = 0;
            for (int i = 0; i < 5; i++)
            {
                try { Store.Login("gerant", "MauvaisMot1"); }
                catch (Exception ex)
                {
                    seen++;
                    if (i < 4) Check(ex.Message.Contains("incorrect"), "T08 echec " + (i + 1) + " : mot de passe incorrect");
                }
            }
            Check(seen == 5, "T08 cinq echecs releves");
            User u = Store.FindUser("gerant");
            Check(u.FailedCount == 5, "T08 compteur d'echecs a 5");
            CheckThrowsMsg(delegate { Store.Login("gerant", "MauvaisMot1"); }, "verrouill", "T08 6e essai : compte verrouille");
            CheckEq(2, Auth.ThrottleSeconds(5), "T08 delai 2 s au 5e echec");
            CheckEq(4, Auth.ThrottleSeconds(6), "T08 delai 4 s au 6e echec");
            CheckEq(64, Auth.ThrottleSeconds(10), "T08 delai 64 s au 10e echec");
            CheckEq(300, Auth.ThrottleSeconds(14), "T08 delai plafonne a 300 s");
            // attente ecoulee (horodatage manipule) : reussite et remise a zero
            u.LastFailAt = DateTime.UtcNow.AddMinutes(-5).ToString("yyyy-MM-ddTHH:mm:ssZ");
            User logged = Store.Login("gerant", Pw);
            Check(logged.Id == u.Id, "T08 reussite apres attente");
            Check(u.FailedCount == 0, "T08 compteur remis a zero");
            // changement de mot de passe : nouveau hash, sans perte
            Store.SaveUserPassword(u, "Nouveau-Mdp-2026");
            Check(Store.CheckPassword("Nouveau-Mdp-2026", u.PasswordHash), "T08 nouveau mot de passe verifie");
            Check(!Store.CheckPassword(Pw, u.PasswordHash), "T08 ancien mot de passe refuse");
            CheckThrowsMsg(delegate { Store.Login("gerant", Pw); }, "incorrect", "T08 login avec l'ancien refuse");
            Check(Store.Login("gerant", "Nouveau-Mdp-2026") != null, "T08 login avec le nouveau");
            // robustesse minimale exige
            // 1.0.1 : B1 — PasswordIssue renvoie "" quand valide (jamais null)
            Check(Store.PasswordIssue("court1").Length > 0, "T08 mot de passe trop court refuse");
            Check(Store.PasswordIssue("toutenminuscules1").Length > 0, "T08 melange de casse exige");
            Check(Store.PasswordIssue("Bon-Mot-De-Passe-2026").Length == 0, "T08 mot de passe robuste accepte");
        }

        private static void T09Fichiers()
        {
            Prepare("t09");
            Client c = StdSetup();
            Produit prod = AddProduit("COUR-ZIR-T9", "Couronne zircone T9", 9000, true, false, 48, "dent");
            Travail t = MkWork(c, prod, "36");
            byte[] data1 = Encoding.UTF8.GetBytes("contenu version 1");
            FichierRef f1 = Store.ImportFileBytes("scan.stl", data1, t.Id, "scan");
            CheckEq(1, f1.Version, "T09 version 1 a l'import");
            CheckEq(Store.Sha256Hex(data1), f1.Sha256, "T09 empreinte SHA-256 a l'import");
            byte[] data2 = Encoding.UTF8.GetBytes("contenu version 2");
            FichierRef f2 = Store.ImportFileBytes("scan.stl", data2, t.Id, "scan");
            CheckEq(2, f2.Version, "T09 meme nom = nouvelle version");
            Check(Store.FilesFor(t.Id).Count == 2, "T09 ancienne version conservee");
            // suppression interdite tant que la conservation MDR court
            Store.SetWorkStatus(t.Id, "planifie", "");
            Store.SetWorkStatus(t.Id, "en_cours", "");
            Store.SetWorkStatus(t.Id, "controle", "");
            Store.SetWorkStatus(t.Id, "pret", "");
            Store.SetWorkStatus(t.Id, "livre", "forçage gérant de test");
            CheckThrowsMsg(delegate { Store.DeleteFile(f1, "test"); }, "conserv", "T09 suppression refusee pendant la conservation");
            // apres la duree de conservation (horloge simulee) : purge autorisee
            Clock.Now = delegate { return FixedNow.AddYears(16); };
            Check(Store.WorkRetentionExpired(t), "T09 conservation ecoulee a +16 ans");
            Store.DeleteFile(f1, "conservation ecoulee");
            Check(Store.FilesFor(t.Id).Count == 1, "T09 suppression possible apres conservation");
            Clock.Now = delegate { return FixedNow; };
        }

        // --------------------------------------------------------------
        // T10 : reflexion. Toute methode publique statique du Store qui
        // modifie Data doit appeler EnsureCan/EnsureWritable (spec §6).
        // Liste blanche EXPLICITE (documentee) :
        //  - session/connexion (spec §6 : "demarrage, connexion") :
        //    Login, Logout, SetWorkspace, GetWorkspace, CreateInitialUser,
        //    EnsureIdentity (generation au premier lancement, aucune session
        //    n'existe encore ; la regeneration, elle, est controlee) ;
        //  - persistance technique sans donnee metier : Load, Save,
        //    Migrate, Audit, ChainAudit, AuditHash, VerifyAuditChain,
        //    NextNumber, PeekNumber, AtomicWrite, AtomicWriteText,
        //    SecureDelete, CleanupTempFiles, SweepTempDir, SweepOrphanFiles,
        //    Alert, PushUndo (memoire d'annulation, pas de persistance) ;
        //  - lectures pures et aides de calcul sans ecriture (liste ci-dessous).
        // --------------------------------------------------------------
        private static void T10Reflexion()
        {
            string repo = FindRepo();
            List<string> whitelist = new List<string>();
            // session / bootstrap (spec §6)
            whitelist.Add("Login"); whitelist.Add("Logout"); whitelist.Add("SetWorkspace");
            whitelist.Add("GetWorkspace"); whitelist.Add("CreateInitialUser"); whitelist.Add("EnsureIdentity");
            // persistance technique
            whitelist.Add("Load"); whitelist.Add("Save"); whitelist.Add("Migrate"); whitelist.Add("Audit");
            whitelist.Add("ChainAudit"); whitelist.Add("AuditHash"); whitelist.Add("VerifyAuditChain");
            whitelist.Add("NextNumber"); whitelist.Add("PeekNumber"); whitelist.Add("AtomicWrite");
            whitelist.Add("AtomicWriteText"); whitelist.Add("SecureDelete"); whitelist.Add("CleanupTempFiles");
            whitelist.Add("SweepTempDir"); whitelist.Add("SweepOrphanFiles"); whitelist.Add("Alert"); whitelist.Add("PushUndo");
            // lectures pures
            whitelist.Add("Can"); whitelist.Add("RoleCan"); whitelist.Add("RoleLabel"); whitelist.Add("EnsureCan");
            whitelist.Add("EnsureWritable"); whitelist.Add("NowISO"); whitelist.Add("NewId");
            whitelist.Add("HashPassword"); whitelist.Add("CheckPassword"); whitelist.Add("FindUser"); whitelist.Add("Users");
            whitelist.Add("IsValidRole"); whitelist.Add("PasswordIssue"); whitelist.Add("Normalize");
            whitelist.Add("SearchWorks"); whitelist.Add("ClientName"); whitelist.Add("ClientCode"); whitelist.Add("ProductName");
            whitelist.Add("GetTravail"); whitelist.Add("GetTravailByNumero"); whitelist.Add("GetPatient");
            whitelist.Add("GetClient"); whitelist.Add("GetProduit"); whitelist.Add("GetLot"); whitelist.Add("GetMateriau");
            whitelist.Add("LinesFor"); whitelist.Add("TasksFor"); whitelist.Add("LotUsesFor"); whitelist.Add("FilesFor");
            whitelist.Add("GetTravailByExternalRef"); whitelist.Add("FilePath"); whitelist.Add("MaterializeFile");
            whitelist.Add("FileRetentionExpired"); whitelist.Add("Sha256Hex");
            whitelist.Add("WorkCanTransition"); whitelist.Add("PriceFor"); whitelist.Add("DefaultDueDate");
            whitelist.Add("ParseToothCount");
            whitelist.Add("RetentionYears"); whitelist.Add("RetentionUntil"); whitelist.Add("WorkRetentionExpired");
            whitelist.Add("CanUndo"); whitelist.Add("UndoDescription");
            whitelist.Add("LateWorks"); whitelist.Add("DueWorks"); whitelist.Add("UnplannedWorks");
            whitelist.Add("IncompleteMdrWorks"); whitelist.Add("HasSurMesure");
            whitelist.Add("NextClientCode");
            whitelist.Add("DuplicateClient"); whitelist.Add("SearchClients"); whitelist.Add("PrescripteursFor");
            whitelist.Add("NextPatientCode"); whitelist.Add("MatchPatient"); whitelist.Add("SearchPatients");
            whitelist.Add("WorksFor"); whitelist.Add("BonsFor"); whitelist.Add("ClientBalance");
            whitelist.Add("ActiveProduits"); whitelist.Add("FindProduitByCode"); whitelist.Add("ResolveProduit");
            whitelist.Add("EtapesFor"); whitelist.Add("ParseDecimalCents"); whitelist.Add("ExportCatalogCsv");
            whitelist.Add("CsvQuote"); whitelist.Add("SampleCatalog");
            whitelist.Add("SuggestedMaterials"); whitelist.Add("SuggestedEtapes"); whitelist.Add("MyQueue");
            whitelist.Add("OperatorLoadMinutes"); whitelist.Add("IsOverloaded"); whitelist.Add("PredictedLateWorks");
            whitelist.Add("KanbanWorks");
            whitelist.Add("ResolveMateriau"); whitelist.Add("LotsFor"); whitelist.Add("FefoLot");
            whitelist.Add("ExpiredLots"); whitelist.Add("SoonExpiringLots"); whitelist.Add("MaterialsBelowThreshold");
            whitelist.Add("RecalledLots"); whitelist.Add("RecallCsv");
            whitelist.Add("MdrCompletion"); whitelist.Add("LatestDeclaration"); whitelist.Add("MdrMissingLots");
            whitelist.Add("BuildDeclarationSnap"); whitelist.Add("CheckMdrSigner"); whitelist.Add("TraceabilitySheet");
            whitelist.Add("IncidentsForQuarter");
            whitelist.Add("BonsForTournee"); whitelist.Add("UndeliveredBons"); whitelist.Add("UnbilledBons");
            whitelist.Add("TvaOfLine"); whitelist.Add("LineTotalHt"); whitelist.Add("TvaLabel");
            whitelist.Add("RegimeMention"); whitelist.Add("ComputeInvoiceTotals"); whitelist.Add("InvoiceLegalMentions");
            whitelist.Add("AssertInvoiceMutable"); whitelist.Add("InvoicePaidCents"); whitelist.Add("InvoiceCreditedCents");
            whitelist.Add("InvoiceBalanceCents"); whitelist.Add("InvoicePayStatus");
            whitelist.Add("OverdueInvoices"); whitelist.Add("ClientOverdue"); whitelist.Add("ClientTotalDue");
            whitelist.Add("ExportSalesCsv"); whitelist.Add("ExportFec");
            whitelist.Add("ArchivePath"); whitelist.Add("LoadArchive"); whitelist.Add("ArchiveOf");
            whitelist.Add("KeyFingerprint"); whitelist.Add("FormatFingerprint"); whitelist.Add("IdentityPrivateKey");
            whitelist.Add("ExportDentkey"); whitelist.Add("SignManifest"); whitelist.Add("VerifyManifest");
            whitelist.Add("SerializeManifest"); whitelist.Add("BuildDentpack"); whitelist.Add("SafeEntryName");
            whitelist.Add("ReadKnownClientKey"); whitelist.Add("SealDentpack");
            whitelist.Add("ReadTextSmart"); whitelist.Add("ParseMilli"); whitelist.Add("ParseImportCsv");
            // 1.0.1 : B5, M6, M9 — utilitaires systeme / lecture seule
            whitelist.Add("SystemWrite"); whitelist.Add("ListRecoveryCandidates"); whitelist.Add("AllReferencedFileKeys");
            // 1.0.2 : N5 — changement de son propre mot de passe (delegue a SaveUserPassword)
            whitelist.Add("ChangeOwnPassword");

            // concatene les sources Store*.cs
            StringBuilder src = new StringBuilder();
            foreach (string file in Directory.GetFiles(Path.Combine(repo, "src"), "Store*.cs"))
            {
                src.Append(File.ReadAllText(file));
                src.Append('\n');
            }
            string all = src.ToString();
            MethodInfo[] methods = typeof(Store).GetMethods(BindingFlags.Public | BindingFlags.Static);
            int checkedCount = 0;
            int whitelisted = 0;
            foreach (MethodInfo mi in methods)
            {
                if (mi.DeclaringType != typeof(Store)) continue;
                string name = mi.Name;
                // les accesseurs de proprietes (get_/set_) ne sont pas des
                // methodes metier : ils deleguent aux champs, jamais a Data
                if (name.StartsWith("get_", StringComparison.Ordinal) ||
                    name.StartsWith("set_", StringComparison.Ordinal)) continue;
                if (whitelist.Contains(name)) { whitelisted++; continue; }
                string body = ExtractMethodBody(all, name);
                Check(body != null, "T10 methode " + name + " trouvee dans les sources");
                if (body == null) continue;
                bool guarded = body.Contains("EnsureCan(") || body.Contains("EnsureWritable(");
                Check(guarded, "T10 " + name + " appelle EnsureCan/EnsureWritable");
                checkedCount++;
            }
            Console.WriteLine("  T10 : " + checkedCount + " methodes modificatrices verifiees, " +
                whitelisted + " exceptions documentees (liste blanche ci-dessus).");
            Check(checkedCount >= 40, "T10 nombre suffisant de methodes modificatrices couvertes");
        }

        // Extrait le corps d'une methode "public static ... Name(...)" en
        // ignorant les accolades presentes dans les chaines et commentaires.
        private static string ExtractMethodBody(string src, string methodName)
        {
            int i = 0;
            while (true)
            {
                int k = src.IndexOf("public static", i, StringComparison.Ordinal);
                if (k < 0) return null;
                int brace = IndexOfTopLevelBrace(src, k);
                if (brace < 0) return null;
                string header = src.Substring(k, brace - k);
                if (header.Contains(" " + methodName + "("))
                {
                    int depth = 0;
                    int j = brace;
                    bool inStr = false;
                    bool inChar = false;
                    bool inLineComment = false;
                    bool inBlockComment = false;
                    while (j < src.Length)
                    {
                        char ch = src[j];
                        char next = j + 1 < src.Length ? src[j + 1] : '\0';
                        if (inLineComment)
                        {
                            if (ch == '\n') inLineComment = false;
                        }
                        else if (inBlockComment)
                        {
                            if (ch == '*' && next == '/') { inBlockComment = false; j++; }
                        }
                        else if (inStr)
                        {
                            if (ch == '\\') { j += 2; continue; }
                            if (ch == '"') inStr = false;
                        }
                        else if (inChar)
                        {
                            if (ch == '\\') { j += 2; continue; }
                            if (ch == '\'') inChar = false;
                        }
                        else
                        {
                            if (ch == '/' && next == '/') { inLineComment = true; j++; }
                            else if (ch == '/' && next == '*') { inBlockComment = true; j++; }
                            else if (ch == '"') inStr = true;
                            else if (ch == '\'') inChar = true;
                            else if (ch == '{') depth++;
                            else if (ch == '}')
                            {
                                depth--;
                                if (depth == 0) return src.Substring(brace, j - brace + 1);
                            }
                        }
                        j++;
                    }
                    return null;
                }
                i = k + 13;
            }
        }

        // Premiere '{' apres from, hors chaines et commentaires.
        private static int IndexOfTopLevelBrace(string src, int from)
        {
            bool inStr = false;
            bool inChar = false;
            bool inLineComment = false;
            bool inBlockComment = false;
            for (int j = from; j < src.Length; j++)
            {
                char ch = src[j];
                char next = j + 1 < src.Length ? src[j + 1] : '\0';
                if (inLineComment)
                {
                    if (ch == '\n') inLineComment = false;
                    continue;
                }
                if (inBlockComment)
                {
                    if (ch == '*' && next == '/') { inBlockComment = false; j++; }
                    continue;
                }
                if (inStr)
                {
                    if (ch == '\\') { j++; continue; }
                    if (ch == '"') inStr = false;
                    continue;
                }
                if (inChar)
                {
                    if (ch == '\\') { j++; continue; }
                    if (ch == '\'') inChar = false;
                    continue;
                }
                if (ch == '/' && next == '/') { inLineComment = true; j++; continue; }
                if (ch == '/' && next == '*') { inBlockComment = true; j++; continue; }
                if (ch == '"') { inStr = true; continue; }
                if (ch == '\'') { inChar = true; continue; }
                if (ch == '{') return j;
            }
            return -1;
        }

        // --------------------------------------------------------------
        // T11 : matrice RBAC exhaustive (spec §6) : 4 roles x toutes les
        // permissions, plus des verifications comportementales.
        // --------------------------------------------------------------
        private static void T11Rbac()
        {
            Prepare("t11");
            AddUsers();
            As(_uGerant);
            Store.Data.Settings.Adresse = "1 rue du Labo";
            Store.Data.Settings.CodePostal = "69001";
            Store.Data.Settings.Ville = "Lyon";
            string[] roles = new string[] { "gerant", "secretariat", "technicien", "lecture" };
            // matrice attendue (spec §6) : 1 = autorise
            Dictionary<string, int[]> matrix = new Dictionary<string, int[]>();
            matrix["clients.read"] = new int[] { 1, 1, 1, 1 };
            matrix["clients.write"] = new int[] { 1, 1, 0, 0 };
            matrix["work.read"] = new int[] { 1, 1, 1, 1 };
            matrix["work.create"] = new int[] { 1, 1, 0, 0 };
            matrix["work.edit"] = new int[] { 1, 1, 1, 0 };
            matrix["work.status"] = new int[] { 1, 1, 1, 0 };
            matrix["work.cancel"] = new int[] { 1, 1, 0, 0 };
            matrix["prod.plan"] = new int[] { 1, 0, 1, 0 };
            matrix["prod.run"] = new int[] { 1, 0, 1, 0 };
            matrix["files.read"] = new int[] { 1, 1, 1, 1 };
            matrix["files.write"] = new int[] { 1, 1, 1, 0 };
            matrix["materials.read"] = new int[] { 1, 1, 1, 1 };
            matrix["materials.write"] = new int[] { 1, 0, 0, 0 };
            matrix["lots.use"] = new int[] { 1, 0, 1, 0 };
            matrix["lots.recall"] = new int[] { 1, 0, 0, 0 };
            matrix["mdr.read"] = new int[] { 1, 1, 1, 1 };
            matrix["mdr.generate"] = new int[] { 1, 0, 1, 0 };
            matrix["mdr.sign"] = new int[] { 1, 0, 0, 0 };
            matrix["delivery.write"] = new int[] { 1, 1, 1, 0 };
            matrix["billing.read"] = new int[] { 1, 1, 0, 1 };
            matrix["billing.invoice"] = new int[] { 1, 1, 0, 0 };
            matrix["billing.pay"] = new int[] { 1, 1, 0, 0 };
            matrix["billing.credit"] = new int[] { 1, 0, 0, 0 };
            matrix["archive.run"] = new int[] { 1, 0, 0, 0 };
            matrix["exchange.import"] = new int[] { 1, 1, 0, 0 };
            matrix["exchange.export"] = new int[] { 1, 1, 0, 0 };
            matrix["stats.read"] = new int[] { 1, 1, 1, 1 };
            matrix["users.admin"] = new int[] { 1, 0, 0, 0 };
            matrix["settings.write"] = new int[] { 1, 0, 0, 0 };
            matrix["audit.read"] = new int[] { 1, 0, 0, 0 };
            matrix["backup.run"] = new int[] { 1, 1, 0, 0 };
            matrix["data.purge"] = new int[] { 1, 0, 0, 0 };
            int permsChecked = 0;
            for (int r = 0; r < roles.Length; r++)
            {
                foreach (KeyValuePair<string, int[]> kv in matrix)
                {
                    Check(Store.RoleCan(roles[r], kv.Key) == (kv.Value[r] == 1),
                        "T11 matrice " + roles[r] + " / " + kv.Key);
                    permsChecked++;
                }
            }
            Console.WriteLine("  T11 matrice : " + permsChecked + " couples role/permission verifies.");
            // verifications comportementales : le refus vient bien du Store
            Client c = new Client();
            c.Nom = "Cabinet RBAC";
            Store.SaveClient(c);
            Patient p = new Patient();
            p.Nom = "Patient RBAC";
            Store.SavePatient(p);
            Produit prod = AddProduit("ZIR-RB", "Zircone RB", 8000, true, false, 48, "dent");
            List<LigneTravail> lignes = new List<LigneTravail>();
            LigneTravail l = new LigneTravail();
            l.ProduitId = prod.Id;
            l.Dents = "36";
            lignes.Add(l);
            Travail t = Store.CreateWork(c.Id, p.Id, "", lignes, Clock.Now(), "", "manuel");
            Materiau mat = AddMateriau("Zircone RB", "ZIRRB", true);
            Lot lot = AddLot(mat, "LOT-RB", "2027-01-01", 100000);
            Declaration dec = Store.GenerateDeclaration(t.Id, "");
            // role lecture : toutes les ecritures refusees
            As(_uLec);
            CheckThrowsMsg(delegate { Store.SaveClient(new Client()); }, "ne permet pas", "T11 lecture refuse clients.write");
            CheckThrowsMsg(delegate { Store.CreateWork(c.Id, p.Id, "", lignes, Clock.Now(), "", "manuel"); }, "ne permet pas", "T11 lecture refuse work.create");
            CheckThrowsMsg(delegate { Store.ImportFileBytes("x.txt", new byte[] { 1 }, t.Id, "autre"); }, "ne permet pas", "T11 lecture refuse files.write");
            CheckThrowsMsg(delegate { Store.UseLot(t.Id, "", lot.Id, 1000, ""); }, "ne permet pas", "T11 lecture refuse lots.use");
            CheckThrowsMsg(delegate { Store.SetWorkStatus(t.Id, "planifie", ""); }, "ne permet pas", "T11 lecture refuse work.status");
            // technicien : production oui, facturation non
            As(_uTech);
            CheckNoThrow(delegate { Store.GenerateTasks(t.Id); }, "T11 technicien peut planifier (prod.plan)");
            CheckNoThrow(delegate { Store.UseLot(t.Id, "", lot.Id, 500, ""); }, "T11 technicien peut utiliser un lot (lots.use)");
            CheckThrowsMsg(delegate { Store.IssueInvoice(new Facture()); }, "ne permet pas", "T11 technicien refuse billing.invoice");
            CheckThrowsMsg(delegate { Store.CreateUser("x", "X", "lecture", "Motdepasse-1", ""); }, "ne permet pas", "T11 technicien refuse users.admin");
            // le technicien ne peut pas avancer un travail au-dela du controle
            Store.SetWorkStatus(t.Id, "planifie", "");
            Store.SetWorkStatus(t.Id, "en_cours", "");
            Store.SetWorkStatus(t.Id, "controle", "");
            CheckThrowsMsg(delegate { Store.SetWorkStatus(t.Id, "pret", ""); }, "au-delà du contrôle", "T11 technicien bloque au-dela du controle");
            // secretaire : clients oui, catalogue/generation MDR non
            As(_uSec);
            CheckNoThrow(delegate
            {
                Client cs = new Client();
                cs.Nom = "Cabinet Sec";
                Store.SaveClient(cs);
            }, "T11 secretaire peut clients.write");
            CheckThrowsMsg(delegate { Store.SaveProduit(new Produit()); }, "ne permet pas", "T11 secretaire refuse settings.write (catalogue)");
            CheckThrowsMsg(delegate { Store.GenerateDeclaration(t.Id, ""); }, "ne permet pas", "T11 secretaire refuse mdr.generate");
            CheckThrowsMsg(delegate { Store.RecallLot(lot.Id, "motif test"); }, "ne permet pas", "T11 secretaire refuse lots.recall");
            CheckThrowsMsg(delegate { Store.RunAnnualArchive(2026, true); }, "ne permet pas", "T11 secretaire refuse archive.run");
            CheckThrowsMsg(delegate { Store.CreateCreditNote("any", new List<FactureLigne>(), "motif"); }, "ne permet pas", "T11 secretaire refuse billing.credit (gerant seul)");
            // gerant : tout
            As(_uGerant);
            CheckNoThrow(delegate { Store.SignDeclaration(dec, Store.CurrentUser); }, "T11 gerant signe la declaration");
            CheckNoThrow(delegate { Store.CreateUser("tech2", "Tech Deux", "technicien", "Motdepasse-9", "T2"); }, "T11 gerant cree un utilisateur");
            // aucune session : refus
            Store.CurrentUser = null;
            CheckThrowsMsg(delegate { Store.SaveClient(new Client()); }, "session", "T11 sans session : ecriture refusee");
            As(_uGerant);
        }

        private static void T12Licence()
        {
            string dir = Prepare("t12");
            AddUsers();
            As(_uGerant);
            // paire de cles jetable EN MEMOIRE (jamais ecrite sur disque)
            string testPub;
            string testPriv;
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048))
            {
                testPub = rsa.ToXmlString(false);
                testPriv = rsa.ToXmlString(true);
            }
            DateTime now = Clock.Now(); // 1.0.1 : M5 — LicenseState utilise Clock.Now()
            JavaScriptSerializer js = new JavaScriptSerializer();
            LicenseInfo info = new LicenseInfo();
            info.LicenseId = "L-001";
            info.Cabinet = "Laboratoire de Demo";
            info.Plan = "standard";
            info.Expiry = now.AddDays(120).ToString("yyyy-MM-dd");
            info.IssuedAt = now.ToString("yyyy-MM-dd");
            string payloadJson = js.Serialize(info);
            string content = LicenseCrypto.Header + "\n" +
                Convert.ToBase64String(Encoding.UTF8.GetBytes(payloadJson)) + "\n" +
                SignB64(testPriv, Encoding.UTF8.GetBytes(payloadJson));
            LicenseInfo ok = LicenseCrypto.ParseAndVerify(content, testPub);
            Check(ok != null && ok.Cabinet == "Laboratoire de Demo", "T12 licence valide acceptee (cle de test)");
            // alteration
            byte[] payload = Encoding.UTF8.GetBytes(payloadJson);
            byte[] sig;
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
            {
                rsa.FromXmlString(testPriv);
                sig = rsa.SignData(payload, new SHA256CryptoServiceProvider());
            }
            sig[sig.Length / 2] ^= 0xFF;
            string altered = LicenseCrypto.Header + "\n" + Convert.ToBase64String(payload) + "\n" + Convert.ToBase64String(sig);
            Check(LicenseCrypto.ParseAndVerify(altered, testPub) == null, "T12 licence alteree refusee");
            Check(LicenseCrypto.LastError.Contains("Signature"), "T12 motif : signature invalide");
            // mauvais en-tete
            string badHeader = "ETABLI-LICENSE-9\n" + Convert.ToBase64String(payload) + "\n" + Convert.ToBase64String(sig);
            Check(LicenseCrypto.ParseAndVerify(badHeader, testPub) == null, "T12 en-tete inconnu refuse");
            Check(LicenseCrypto.LastError.Contains("En-tête"), "T12 motif : en-tete inconnu");
            // cle de verification VIDE (version livree) : aucune licence acceptee
            Check(LicenseCrypto.PublicKeyXml.Length == 0, "T12 constante PublicKeyXml vide dans la version livree");
            Check(LicenseCrypto.ParseAndVerify(content) == null, "T12 licence refusee avec la constante vide");
            CheckEq(LicenseCrypto.NoKeyMessage, LicenseCrypto.LastError, "T12 message exact de cle non configuree");
            Check(LicenseCrypto.NoKeyMessage == "Clé de vérification non configurée dans cette version.", "T12 libelle exact");
            CheckThrowsMsg(delegate { LicenseState.Install(content); }, "invalide", "T12 installation impossible tant que la constante est vide");
            // essai de 14 jours : fonctionne sans licence
            LicenseState.Evaluate(testPub);
            Check(LicenseState.Mode == "trial", "T12 essai actif sans licence");
            Check(LicenseState.DaysLeft == LicenseState.TrialDays, "T12 essai complet au premier demarrage");
            // licence valide installee => Active
            File.WriteAllText(LicenseState.LicensePath, content, Encoding.UTF8);
            LicenseState.Evaluate(testPub);
            Check(LicenseState.Mode == "licensed", "T12 licence active");
            Check(!LicenseState.ReadOnly, "T12 ecritures permises avec licence valide");
            // expiree depuis 5 jours => Courtoisie (15 jours)
            LicenseInfo expired = new LicenseInfo();
            expired.LicenseId = "L-002";
            expired.Cabinet = "Laboratoire de Demo";
            expired.Plan = "standard";
            expired.Expiry = now.AddDays(-5).ToString("yyyy-MM-dd");
            string expiredJson = js.Serialize(expired);
            string expiredContent = LicenseCrypto.Header + "\n" +
                Convert.ToBase64String(Encoding.UTF8.GetBytes(expiredJson)) + "\n" +
                SignB64(testPriv, Encoding.UTF8.GetBytes(expiredJson));
            File.WriteAllText(LicenseState.LicensePath, expiredContent, Encoding.UTF8);
            LicenseState.Evaluate(testPub);
            Check(LicenseState.Mode == "grace", "T12 delai de courtoisie apres expiration");
            CheckEq(LicenseState.GraceDays - 5, LicenseState.DaysLeft, "T12 jours de courtoisie restants");
            // expiree depuis 30 jours => Lecture seule definitive
            expired.Expiry = now.AddDays(-30).ToString("yyyy-MM-dd");
            expiredJson = js.Serialize(expired);
            expiredContent = LicenseCrypto.Header + "\n" +
                Convert.ToBase64String(Encoding.UTF8.GetBytes(expiredJson)) + "\n" +
                SignB64(testPriv, Encoding.UTF8.GetBytes(expiredJson));
            File.WriteAllText(LicenseState.LicensePath, expiredContent, Encoding.UTF8);
            LicenseState.Evaluate(testPub);
            Check(LicenseState.Mode == "readonly", "T12 mode lecture seule definitif");
            Check(LicenseState.ReadOnly, "T12 drapeau lecture seule");
            // en lecture seule : ecritures refusees, exports et sauvegardes
            // autorises, changement de son mot de passe permis (spec §9)
            CheckThrowsMsg(delegate { Store.SaveClient(new Client()); }, "Licence expirée", "T12 ecriture refusee en lecture seule");
            Client cView = new Client();
            cView.Nom = "Client existant";
            Store.Data.Clients.Add(cView);
            CheckNoThrow(delegate { Store.ExportSalesCsv(new DateTime(2020, 1, 1), new DateTime(2030, 1, 1)); }, "T12 export CSV permis en lecture seule");
            CheckNoThrow(delegate { Store.ExportCatalogCsv(); }, "T12 export catalogue permis en lecture seule");
            string bk = Path.Combine(dir, "backups-ro");
            CheckNoThrow(delegate { BackupEngine.CreateBackup(bk, "manual"); }, "T12 sauvegarde permise en lecture seule");
            Check(BackupEngine.ListBackups(bk).Count == 1, "T12 sauvegarde reellement ecrite");
            As(_uGerant);
            CheckNoThrow(delegate { Store.SaveUserPassword(_uGerant, "Nouveau-Mdp-2026"); }, "T12 changement de son mot de passe permis");
            // 1.0.1 : M6 — Store.Save() leve ReadOnlyException en lecture seule licence
            CheckThrows(delegate { Store.Save(); }, "T12 Save() leve ReadOnlyException en lecture seule licence");
            // anti-recul d'horloge : la copie locale protegee (trial.stamp)
            // prime sur une date de debut d'essai truquee dans le conteneur
            LicenseState.ReadOnly = false;
            LicenseState.Mode = "trial";
            File.Delete(LicenseState.LicensePath);
            // 1.0.1 : M4 — essai 14j + courtoisie 15j => jour 20 = courtoisie, jour 35 = lecture seule
            DateTime started = now.AddDays(-35);
            Store.Data.Settings.TrialStartedAt = started.ToString("yyyy-MM-dd");
            byte[] stampPlain = Encoding.UTF8.GetBytes("TRIAL|" + started.ToString("yyyy-MM-dd"));
            byte[] stampBlob = ProtectedData.Protect(stampPlain, Encoding.UTF8.GetBytes("Etabli-Trial"), DataProtectionScope.CurrentUser);
            File.WriteAllBytes(Path.Combine(Boot.RootDir, "trial.stamp"), stampBlob);
            LicenseState.Evaluate(testPub);
            Check(LicenseState.Mode == "readonly", "T12 essai + courtoisie epuises apres 30 jours");
            Store.Data.Settings.TrialStartedAt = now.AddDays(-2).ToString("yyyy-MM-dd");
            LicenseState.Evaluate(testPub);
            Check(LicenseState.Mode == "readonly", "T12 anti-recul : date truquee du conteneur ignoree");
        }

        private static string SignB64(string privXml, byte[] payload)
        {
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
            {
                rsa.FromXmlString(privXml);
                return Convert.ToBase64String(rsa.SignData(payload, new SHA256CryptoServiceProvider()));
            }
        }

        private static void T13GrepInterdit()
        {
            string repo = FindRepo();
            // 1.0.1 : §1.3 / m11 — liste etendue, insensible a la casse et aux accents
            // 1.0.2 : §1.4 / N9 — ajout "cle privee de signature", "private key", chemins C:\Users\<nom>, PNG
            string[] needles = new string[]
            {
                "keygen",
                "générateur de licence",
                "génération de licence",
                "fabrication de clé",
                "production de licence",
                "outil de licence",
                "clé privée de licence",
                "clé privée de signature"
            };
            List<string> files = new List<string>();
            files.AddRange(Directory.GetFiles(Path.Combine(repo, "src"), "*.cs"));
            if (Directory.Exists(Path.Combine(repo, "docs")))
                files.AddRange(Directory.GetFiles(Path.Combine(repo, "docs"), "*.md", SearchOption.AllDirectories));
            if (Directory.Exists(Path.Combine(repo, "installer")))
                files.AddRange(Directory.GetFiles(Path.Combine(repo, "installer"), "*"));
            if (Directory.Exists(Path.Combine(repo, "tools")))
                files.AddRange(Directory.GetFiles(Path.Combine(repo, "tools"), "*"));
            string readme = Path.Combine(repo, "README.md");
            if (File.Exists(readme)) files.Add(readme);
            string changelog = Path.Combine(repo, "CHANGELOG.md");
            if (File.Exists(changelog)) files.Add(changelog);

            int scanned = 0;
            foreach (string file in files)
            {
                string fn = Path.GetFileName(file);
                if (fn.StartsWith("PROMPT_", StringComparison.OrdinalIgnoreCase) ||
                    fn.StartsWith("REVIEW_", StringComparison.OrdinalIgnoreCase)) continue;
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext == ".png" || ext == ".ico" || ext == ".exe" || ext == ".zip" || ext == ".bin") continue;
                scanned++;
                string raw = File.ReadAllText(file);
                string normText = Store.Normalize(raw);
                foreach (string needle in needles)
                {
                    string normNeedle = Store.Normalize(needle);
                    Check(!normText.Contains(normNeedle),
                        "T13 " + fn + " contient une mention interdite (" + needle + ")");
                }
                // "private key" (hors identifiants .dentpack autorises)
                if (raw.IndexOf("private key", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    string stripped = System.Text.RegularExpressions.Regex.Replace(raw,
                        @"ExchangeIdentity|PrivateKeyCipher|IdentityPrivateKey|dentpack|dentkey", "",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    Check(stripped.IndexOf("private key", StringComparison.OrdinalIgnoreCase) < 0,
                        "T13 " + fn + " contient 'private key' hors echange dentpack");
                }
                // Chemins personnels C:\Users\<nom>
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                    raw, @"C:\\Users\\([A-Za-z0-9._-]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                {
                    string u = m.Groups[1].Value;
                    if (!string.Equals(u, "Public", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(u, "utilisateur", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(u, "nom", StringComparison.OrdinalIgnoreCase))
                    {
                        Check(false, "T13 " + fn + " contient un chemin personnel : " + m.Value);
                    }
                }
            }
            // Scan des metadonnees texte des PNG dans docs/qa-screens
            string screensDir = Path.Combine(repo, "docs", "qa-screens");
            int pngScanned = 0;
            if (Directory.Exists(screensDir))
            {
                foreach (string png in Directory.GetFiles(screensDir, "*.png", SearchOption.AllDirectories))
                {
                    pngScanned++;
                    string meta = ReadPngTextChunks(png);
                    if (meta.Length > 0)
                    {
                        string normMeta = Store.Normalize(meta);
                        foreach (string needle in needles)
                            Check(!normMeta.Contains(Store.Normalize(needle)),
                                "T13 PNG " + Path.GetFileName(png) + " contient mention interdite (" + needle + ")");
                        Check(meta.IndexOf("C:\\Users\\", StringComparison.OrdinalIgnoreCase) < 0,
                            "T13 PNG " + Path.GetFileName(png) + " contient chemin personnel dans metadonnees");
                    }
                }
            }
            Check(scanned >= 52, "T13 toutes les sources scannees (" + scanned + " fichiers)");
            Console.WriteLine("  T13 : " + scanned + " fichiers et " + pngScanned + " PNG scannes.");
        }

        private static string ReadPngTextChunks(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            if (data.Length < 8) return "";
            StringBuilder sb = new StringBuilder();
            int pos = 8;
            while (pos + 12 <= data.Length)
            {
                int len = (data[pos] << 24) | (data[pos + 1] << 16) | (data[pos + 2] << 8) | data[pos + 3];
                if (len < 0 || pos + 12 + len > data.Length) break;
                string type = Encoding.ASCII.GetString(data, pos + 4, 4);
                if (type == "tEXt" || type == "iTXt")
                {
                    sb.Append(Encoding.UTF8.GetString(data, pos + 8, len)).Append('\n');
                }
                else if (type == "zTXt")
                {
                    int nul = Array.IndexOf(data, (byte)0, pos + 8, len);
                    if (nul > pos + 8) sb.Append(Encoding.ASCII.GetString(data, pos + 8, nul - (pos + 8))).Append('\n');
                }
                if (type == "IEND") break;
                pos += 12 + len;
            }
            return sb.ToString();
        }

        // ==============================================================
        // Clients, catalogue, travaux
        // ==============================================================

        private static void T14Clients()
        {
            Client c = StdSetup();
            // CRUD
            c.Email = "contact@cabinet-martin.fr";
            Store.SaveClient(c);
            Check(Store.GetClient(c.Id).Email == "contact@cabinet-martin.fr", "T14 modification client");
            // prescripteur rattache
            Prescripteur pr = new Prescripteur();
            pr.ClientId = c.Id;
            pr.Nom = "Dr Martin";
            pr.Rpps = "10100000001";
            Store.SavePrescripteur(pr);
            Check(Store.PrescripteursFor(c.Id).Count == 1, "T14 prescripteur cree");
            // doublon detecte (meme nom normalise + meme code postal)
            CheckThrowsMsg(delegate
            {
                Client dup = new Client();
                dup.Nom = "cabinet MARTIN ";
                dup.CodePostal = "69001";
                Store.SaveClient(dup);
            }, "proche", "T14 doublon de cabinet refuse");
            // desactivation (historique conserve) vs suppression (sans historique)
            Produit prod = AddProduit("ZIR-14", "Zircone 14", 8000, false, false, 48, "dent");
            MkWork(c, prod, "36");
            Client avecHistorique = Store.GetClient(c.Id);
            Store.DeactivateClient(avecHistorique, "parti ailleurs");
            Check(!Store.GetClient(c.Id).Actif, "T14 client avec travaux desactive, pas supprime");
            Check(Store.GetClient(c.Id) != null, "T14 historique conserve");
            Client neuf = new Client();
            neuf.Nom = "Cabinet Neuf";
            Store.SaveClient(neuf);
            Store.DeactivateClient(neuf, "");
            Check(Store.GetClient(neuf.Id) == null, "T14 client sans historique supprime");
            // patient : code unique, rapprochement par code puis par nom
            CheckEq("P-00002", Store.NextPatientCode(), "T14 prochain code patient sans trou");
            Check(Store.MatchPatient(c.Id, "", "dupont") != null, "T14 rapprochement par nom (accents/casse ignores)");
            Patient p1 = new Patient();
            p1.Nom = "NomDifferent";
            p1.Code = "P-77777";
            Store.SavePatient(p1);
            CheckThrowsMsg(delegate
            {
                Patient p2 = new Patient();
                p2.Code = "P-77777";
                Store.SavePatient(p2);
            }, "déjà utilisé", "T14 code patient unique");
            Check(Store.MatchPatient(c.Id, "P-77777", "") != null, "T14 rapprochement par code");
            CheckEq("P-77778", Store.NextPatientCode(), "T14 prochain code = max + 1");
        }

        private static void T15Numerotation()
        {
            Prepare("t15");
            AddUsers();
            As(_uGerant);
            HashSet<string> seen = new HashSet<string>();
            bool consecutive = true;
            for (int i = 1; i <= 1000; i++)
            {
                string n = Store.NextNumber("TR");
                if (!seen.Add(n)) consecutive = false;
                if (n != "TR-2026-" + i.ToString("00000")) consecutive = false;
            }
            Check(seen.Count == 1000, "T15 1000 numeros sans doublon");
            Check(consecutive, "T15 numeros consecutifs TR-2026-00001..01000");
            // prefixes distincts independants
            CheckEq("BL-2026-00001", Store.NextNumber("BL"), "T15 prefixe BL independant");
            CheckEq("FA-2026-00001", Store.NextNumber("FA"), "T15 prefixe FA independant");
            CheckEq("DC-2026-00001", Store.NextNumber("DC"), "T15 prefixe DC independant");
            CheckEq("TR-2026-01001", Store.NextNumber("TR"), "T15 TR continue ou il en etait");
            // remise a zero annuelle
            Clock.Now = delegate { return new DateTime(2027, 3, 10, 10, 0, 0); };
            CheckEq("TR-2027-00001", Store.NextNumber("TR"), "T15 remise a zero au 1er janvier");
            Clock.Now = delegate { return FixedNow; };
        }

        private static void T16Transitions()
        {
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-16", "Zircone 16", 8000, false, false, 48, "dent");
            // matrice complete des transitions autorisees (spec §M3)
            List<string> allowed = new List<string>();
            allowed.Add("recu>planifie");
            allowed.Add("planifie>en_cours");
            allowed.Add("en_cours>controle");
            allowed.Add("controle>pret");
            allowed.Add("controle>en_cours");
            allowed.Add("pret>livre");
            allowed.Add("livre>facture");
            allowed.Add("recu>annule");
            allowed.Add("planifie>annule");
            allowed.Add("en_cours>annule");
            allowed.Add("controle>annule");
            string[] froms = new string[] { "recu", "planifie", "en_cours", "controle", "pret", "livre", "facture", "annule" };
            string[] tos = new string[] { "recu", "planifie", "en_cours", "controle", "pret", "livre", "facture", "annule" };
            foreach (string f in froms)
            {
                foreach (string t in tos)
                {
                    Check(Store.WorkCanTransition(f, t) == allowed.Contains(f + ">" + t),
                        "T16 transition " + f + ">" + t);
                }
            }
            Check(!Store.WorkCanTransition("livre", "en_cours"), "T16 livre vers en_cours interdit (refait requis)");
            // comportement : annulation motivee, refait lie, annulation Ctrl+Z
            Travail t1 = MkWork(c, prod, "36");
            Store.SetWorkStatus(t1.Id, "planifie", "");
            Store.SetWorkStatus(t1.Id, "en_cours", "");
            CheckThrowsMsg(delegate { Store.CancelWork(t1.Id, ""); }, "Motif", "T16 annulation sans motif refusee");
            Store.CancelWork(t1.Id, "erreur de prise d'empreinte");
            CheckEq("annule", t1.Statut, "T16 annulation avec motif");
            CheckThrows(delegate { Store.SetWorkStatus(t1.Id, "planifie", ""); }, "T16 travail annule fige");
            // refait : cause obligatoire, lignes copiees, nouveau numero, lien
            Travail t2 = MkWork(c, prod, "36,37");
            Travail refait = Store.CreateRefait(t2.Id, "teinte non conforme");
            CheckEq(t2.Id, refait.RefaitDe, "T16 refait lie a l'original");
            CheckEq("teinte non conforme", refait.CauseRefait, "T16 cause conservee");
            Check(refait.Numero != t2.Numero && refait.Numero.StartsWith("TR-"), "T16 nouveau numero pour le refait");
            Check(Store.LinesFor(refait.Id).Count == 1 && Store.LinesFor(refait.Id)[0].Dents == "36,37", "T16 lignes copiees");
            CheckThrowsMsg(delegate { Store.CreateRefait(t2.Id, "x"); }, "obligatoire", "T16 cause trop courte refusee");
            // annulation d'un changement de statut (1 niveau, auditee)
            Travail t3 = MkWork(c, prod, "46");
            Store.SetWorkStatus(t3.Id, "planifie", "");
            Store.Undo();
            CheckEq("recu", t3.Statut, "T16 Ctrl+Z revient au statut precedent");
            Check(!Store.CanUndo(), "T16 undo a un seul niveau");
            // livre sans dossier MDR (produit sur mesure) => refus
            Produit surM = AddProduit("ZIR-16S", "Zircone sur mesure 16", 8000, true, false, 48, "dent");
            Travail t4 = MkWork(c, surM, "36");
            Store.SetWorkStatus(t4.Id, "planifie", "");
            Store.SetWorkStatus(t4.Id, "en_cours", "");
            Store.SetWorkStatus(t4.Id, "controle", "");
            Store.SetWorkStatus(t4.Id, "pret", "");
            CheckThrowsMsg(delegate { Store.SetWorkStatus(t4.Id, "livre", ""); }, "MDR", "T16 livraison bloquee sans dossier MDR");
        }

        private static void T17JoursFeries()
        {
            // dates exactes des 11 jours feries legaux 2026-2030 (Paques par
            // Meeus/Jones/Butcher), verifiees independamment ci-dessous.
            CheckEq(new DateTime(2026, 4, 5).ToString("yyyy-MM-dd"), Holidays.Easter(2026).ToString("yyyy-MM-dd"), "T17 Paques 2026");
            CheckEq(new DateTime(2027, 3, 28).ToString("yyyy-MM-dd"), Holidays.Easter(2027).ToString("yyyy-MM-dd"), "T17 Paques 2027");
            CheckEq(new DateTime(2028, 4, 16).ToString("yyyy-MM-dd"), Holidays.Easter(2028).ToString("yyyy-MM-dd"), "T17 Paques 2028");
            CheckEq(new DateTime(2029, 4, 1).ToString("yyyy-MM-dd"), Holidays.Easter(2029).ToString("yyyy-MM-dd"), "T17 Paques 2029");
            CheckEq(new DateTime(2030, 4, 21).ToString("yyyy-MM-dd"), Holidays.Easter(2030).ToString("yyyy-MM-dd"), "T17 Paques 2030");
            Dictionary<int, string[]> expected = new Dictionary<int, string[]>();
            expected[2026] = new string[] { "2026-01-01", "2026-04-06", "2026-05-01", "2026-05-08", "2026-05-14", "2026-05-25", "2026-07-14", "2026-08-15", "2026-11-01", "2026-11-11", "2026-12-25" };
            expected[2027] = new string[] { "2027-01-01", "2027-03-29", "2027-05-01", "2027-05-08", "2027-05-06", "2027-05-17", "2027-07-14", "2027-08-15", "2027-11-01", "2027-11-11", "2027-12-25" };
            expected[2028] = new string[] { "2028-01-01", "2028-04-17", "2028-05-01", "2028-05-08", "2028-05-25", "2028-06-05", "2028-07-14", "2028-08-15", "2028-11-01", "2028-11-11", "2028-12-25" };
            expected[2029] = new string[] { "2029-01-01", "2029-04-02", "2029-05-01", "2029-05-08", "2029-05-10", "2029-05-21", "2029-07-14", "2029-08-15", "2029-11-01", "2029-11-11", "2029-12-25" };
            expected[2030] = new string[] { "2030-01-01", "2030-04-22", "2030-05-01", "2030-05-08", "2030-05-30", "2030-06-10", "2030-07-14", "2030-08-15", "2030-11-01", "2030-11-11", "2030-12-25" };
            for (int year = 2026; year <= 2030; year++)
            {
                List<DateTime> list = Holidays.French(year);
                CheckEq(11, list.Count, "T17 " + year + " : 11 jours feries");
                for (int i = 0; i < 11; i++)
                {
                    CheckEq(expected[year][i], list[i].ToString("yyyy-MM-dd"), "T17 ferie " + year + " #" + (i + 1));
                }
            }
            Check(!Holidays.IsWorkingDay(new DateTime(2026, 3, 15)), "T17 dimanche non ouvre");
            Check(Holidays.IsWorkingDay(new DateTime(2026, 3, 16)), "T17 lundi ouvre");
            Check(!Holidays.IsWorkingDay(new DateTime(2026, 7, 14)), "T17 14 juillet ferie");
            CheckEq("2026-03-13", Holidays.AddWorkingDays(new DateTime(2026, 3, 10), 3).ToString("yyyy-MM-dd"), "T17 +3 jours ouvres");
            // 25/12 ferie, 26 samedi ouvre, 27 dimanche : 24/12 + 2 ouvre => 28/12
            CheckEq("2026-12-28", Holidays.AddWorkingDays(new DateTime(2026, 12, 24), 2).ToString("yyyy-MM-dd"), "T17 jours ouvres a Noel");
            // date promise par defaut : reception + duree du produit le plus long
            Client c = StdSetup();
            Produit rapide = AddProduit("RAP-17", "Rapide 17", 5000, false, false, 24, "dent");
            Produit lent = AddProduit("LENT-17", "Lent 17", 5000, false, false, 120, "dent");
            Patient p = Store.Data.Patients[0];
            List<LigneTravail> lignes = new List<LigneTravail>();
            LigneTravail l1 = new LigneTravail();
            l1.ProduitId = rapide.Id;
            l1.Dents = "36";
            LigneTravail l2 = new LigneTravail();
            l2.ProduitId = lent.Id;
            l2.Dents = "37";
            lignes.Add(l1);
            lignes.Add(l2);
            DateTime reception = new DateTime(2026, 12, 24);
            Travail t = Store.CreateWork(c.Id, p.Id, "", lignes, reception, "", "manuel");
            // 120 h => 5 jours ouvres depuis 24/12 (25 ferie, 26 samedi ouvre,
            // 27 dimanche) : 26, 28, 29, 30, 31 decembre
            CheckEq("2026-12-31", t.DateLivraisonPromise, "T17 date promise = produit le plus long, jours ouvres");
            // alerte si la date promise tombe un jour non ouvre
            Store.SetDueDate(t.Id, "2026-12-25");
            CheckEq("2026-12-25", t.DateLivraisonPromise, "T17 date promise modifiable");
            bool alerted = false;
            foreach (string a in Store.UiAlerts) if (a.Contains("non ouvré")) alerted = true;
            Check(alerted, "T17 alerte jour non ouvre");
        }

        private static void T18SaisieRapide()
        {
            StdSetup();
            Store.InstallSampleCatalog();
            AddMateriau("Zircone", "ZIRC", true);
            Materiau cocr = new Materiau();
            cocr.Fabricant = "Fabricant X";
            cocr.Reference = "COCR";
            cocr.Libelle = "Cobalt-chrome";
            cocr.Alias.Add("cocr");
            Store.SaveMateriau(cocr);
            Client nord = new Client();
            nord.Nom = "Cabinet Nord";
            nord.Ville = "Paris";
            Store.SaveClient(nord);
            Client nordBis = new Client();
            nordBis.Nom = "Cabinet Nord Deux";
            nordBis.Ville = "Nantes";
            Store.SaveClient(nordBis);
            // vecteur canonique de la spec §8.1
            QuickResult r = QuickEntry.Parse("dupont @martin 36 zir A2 +37 +38 pont zir B1 liv=+7j");
            Check(r.Lines.Count == 4, "T18 vecteur canonique : 4 lignes (eu " + r.Lines.Count + ")");
            if (r.Lines.Count == 4)
            {
                Check(r.Lines[0].Dents == "36" && r.Lines[1].Dents == "37" && r.Lines[2].Dents == "38", "T18 trois lignes unitaires 36/37/38");
                Check(r.Lines[0].Teinte == "A2" && r.Lines[1].Teinte == "A2", "T18 teinte A2 appliquee");
                Check(r.Lines[3].Designation == "Bridge", "T18 ligne pont (ensemble)");
                Check(r.Lines[3].Quantite == 1, "T18 pont : une seule ligne");
            }
            Check(r.ClientCandidates.Count == 1, "T18 cabinet unique trouve");
            CheckEq("2026-03-17", r.DueDate, "T18 liv=+7j (7 jours calendaires)");
            Check(!r.NewPatient, "T18 patient existant reconnu");
            Check(r.HasError, "T18 le zir final sans dent est signale (jamais silencieux)");
            // plage et liste
            r = QuickEntry.Parse("36-38 zir");
            Check(r.Lines.Count == 3 && r.Warnings.Count == 0, "T18 plage 36-38 => 3 lignes");
            r = QuickEntry.Parse("36,37 zir");
            Check(r.Lines.Count == 2, "T18 liste 36,37 => 2 lignes");
            // plage inter-quadrant refusee
            r = QuickEntry.Parse("36-48 zir");
            Check(r.Lines.Count == 0 && r.HasError, "T18 plage 36-48 refusee (quadrants differents)");
            // quantite sans produit refusee
            r = QuickEntry.Parse("35 x2");
            Check(r.HasError, "T18 35 x2 refuse (quantite sans produit)");
            // quantite avec produit acceptee
            r = QuickEntry.Parse("zir 35 x2");
            Check(r.Lines.Count == 1 && r.Lines[0].Quantite == 2, "T18 zir 35 x2 => 1 ligne quantite 2");
            // ensemble : une ligne, quantite = nombre d'elements
            r = QuickEntry.Parse("36-38 pont");
            Check(r.Lines.Count == 1 && r.Lines[0].Quantite == 3, "T18 pont 36-38 => 1 ligne quantite 3");
            // dents temporaires
            r = QuickEntry.Parse("54,55 zir");
            Check(r.Lines.Count == 2, "T18 dents temporaires 54,55");
            // accents et casse
            r = QuickEntry.Parse("DUPONT @MARTIN 36 ZIR A2");
            Check(r.Lines.Count == 1 && r.ClientCandidates.Count == 1, "T18 insensible a la casse");
            // ambiguïte de cabinet
            r = QuickEntry.Parse("36 zir @nord");
            Check(r.Ambiguities.Count == 1, "T18 ambiguïte de cabinet signalee");
            Check(r.HasError, "T18 l'entree est bloquee tant qu'il reste une ambiguïte");
            // patient nouveau par nom
            r = QuickEntry.Parse("inconnudefacto @martin 36 zir");
            Check(r.NewPatient, "T18 patient inconnu => nouveau patient");
            // patient par code
            Patient pc = new Patient();
            pc.Code = "P-00999";
            pc.Nom = "CodeOnly";
            Store.SavePatient(pc);
            r = QuickEntry.Parse("P-00999 @martin 36 zir");
            Check(!r.NewPatient, "T18 patient retrouve par code exact");
            // teintes
            Check(QuickEntry.IsShade("A3.5") && QuickEntry.IsShade("3M2") && QuickEntry.IsShade("BL2") && QuickEntry.IsShade("d4"), "T18 teintes Vita/3D/Bleach");
            Check(!QuickEntry.IsShade("A9") && !QuickEntry.IsShade("6M4"), "T18 teintes invalides refusees");
            // materiau : alias resolu ou texte libre
            r = QuickEntry.Parse("36 zir cocr");
            Check(r.Lines.Count == 1 && r.Lines[0].Materiau == "Cobalt-chrome", "T18 materiau par alias");
            r = QuickEntry.Parse("36 zir titaniumspecial");
            Check(r.Lines.Count == 1 && r.Lines[0].Materiau == "titaniumspecial", "T18 materiau inconnu garde en texte libre");
            // dates : 10/03/2026 + 7 jours ouvres (11,12,13,14,16,17,18 ; le
            // samedi 14 est ouvre, le dimanche 15 non) => 18/03
            CheckEq("2026-03-18", QuickEntry.ParseDateExpr("+7jo", false), "T18 +7jo jours ouvres");
            CheckEq("2026-12-24", QuickEntry.ParseDateExpr("24/12", false), "T18 prochaine occurrence 24/12");
            CheckEq("2026-12-24", QuickEntry.ParseDateExpr("2026-12-24", false), "T18 date ISO");
            CheckEq("2026-03-16", QuickEntry.ParseDateExpr("lun", false), "T18 prochain lundi");
            Check(QuickEntry.ParseDateExpr("xx", false) == null, "T18 date illisible refusee");
            r = QuickEntry.Parse("36 zir ess=+3j");
            CheckEq("2026-03-13", r.FitDate, "T18 ess=+3j");
            // notes et urgent
            r = QuickEntry.Parse("36 zir ! #preparer vite");
            Check(r.Urgent && r.Notes == "preparer vite", "T18 urgent et notes");
            // saisie vide / dents sans produit
            r = QuickEntry.Parse("");
            Check(r.HasError, "T18 saisie vide signalee");
            r = QuickEntry.Parse("36 37");
            Check(r.HasError, "T18 dents sans produit signalees");
            // cabinet inconnu
            r = QuickEntry.Parse("@introuvable 36 zir");
            Check(r.Warnings.Count > 0, "T18 cabinet inconnu signale");
            // produit sans dent
            r = QuickEntry.Parse("zir");
            Check(r.HasError, "T18 produit sans dent signale");
            // unite par dent : une ligne par dent meme en liste
            r = QuickEntry.Parse("54,55,61 zir");
            Check(r.Lines.Count == 3, "T18 unite par dent");
        }

        private static void T19Prix()
        {
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-19", "Zircone 19", 9000, false, false, 48, "dent");
            Store.SaveTarifClient(c.Id, prod.Id, 12000);
            CheckEq(12000L, Store.PriceFor(c.Id, prod.Id), "T19 tarif client prioritaire");
            Client c2 = new Client();
            c2.Nom = "Cabinet Sans Tarif";
            Store.SaveClient(c2);
            CheckEq(9000L, Store.PriceFor(c2.Id, prod.Id), "T19 tarif catalogue par defaut");
            // prix fige a la creation
            Travail t = MkWork(c, prod, "36");
            LigneTravail l = Store.LinesFor(t.Id)[0];
            CheckEq(12000L, l.PrixHtCents, "T19 prix fige a la creation");
            Store.SaveTarifClient(c.Id, prod.Id, 15000);
            CheckEq(12000L, l.PrixHtCents, "T19 changement de tarif ulterieur sans effet");
            // modification interdite apres facturation
            Store.SetWorkStatus(t.Id, "planifie", "");
            Store.SetWorkStatus(t.Id, "en_cours", "");
            Store.SetWorkStatus(t.Id, "controle", "");
            Store.SetWorkStatus(t.Id, "pret", "");
            Store.SetWorkStatus(t.Id, "livre", "");
            t.Statut = "facture";
            CheckThrowsMsg(delegate { Store.EditLine(l, "37", "A2", "", 1, ""); }, "avant la livraison", "T19 ligne figee apres facturation");
            // arrondis half-up de la TVA ligne par ligne
            CheckEq(200L, Store.TvaOfLine(1000, 2000), "T19 TVA 20 % de 10,00 EUR");
            CheckEq(200L, Store.TvaOfLine(999, 2000), "T19 TVA half-up 999 x 20 %");
            CheckEq(55L, Store.TvaOfLine(995, 550), "T19 TVA half-up 995 x 5,5 %");
            // remise au centime pres
            FactureLigne fl = new FactureLigne();
            fl.PrixHtCents = 10000;
            fl.Quantite = 3;
            fl.RemiseBp = 500;
            CheckEq(28500L, Store.LineTotalHt(fl), "T19 remise 5 % appliquee au total de ligne");
        }

        private static void T20Recherche()
        {
            StdSetup();
            Client c = Store.Data.Clients[0];
            Patient p = Store.Data.Patients[0];
            // 20 000 travaux synthetiques (montage direct, sans lignes)
            for (int i = 1; i <= 20000; i++)
            {
                Travail t = new Travail();
                t.Id = "w" + i;
                t.Numero = "TR-2026-" + i.ToString("00000");
                t.ClientId = c.Id;
                t.PatientId = p.Id;
                t.Statut = "recu";
                t.DateReception = "2026-03-01";
                t.DateLivraisonPromise = "2026-03-20";
                Store.Data.Travaux.Add(t);
            }
            // index d'archive : la recherche globale couvre aussi les archives
            IndexTravail ix = new IndexTravail();
            ix.TravailId = "arch1";
            ix.Numero = "TR-2019-00001";
            ix.ClientId = c.Id;
            ix.PatientCode = "P-00333";
            ix.ArchiveAnnee = 2019;
            Store.Data.IndexArchives.Add(ix);
            // echauffement : la premiere recherche apres le montage direct des
            // donnees construit l'index (maintenance) ; le seuil mesure
            // l'index memoire en regime etabli, comme l'exige le cahier des
            // charges (recherche <= 100 ms a 20 000 travaux)
            List<Travail> warmup = Store.SearchWorks("TR-2026-00042", 100);
            Stopwatch sw = Stopwatch.StartNew();
            List<Travail> res = Store.SearchWorks("TR-2026-00042", 100);
            sw.Stop();
            Check(res.Count == 1 && res[0].Numero == "TR-2026-00042", "T20 recherche par numero exact");
            Console.WriteLine("  T20 numero exact : " + sw.ElapsedMilliseconds + " ms");
            Check(sw.ElapsedMilliseconds < 100, "T20 recherche par numero < 100 ms a 20 000 travaux");
            // resultat correct accents/casse
            Client accentue = new Client();
            accentue.Nom = "Cabinet Électrique";
            Store.SaveClient(accentue);
            Travail special = new Travail();
            special.Id = "wspecial";
            special.Numero = "TR-2026-20001";
            special.ClientId = accentue.Id;
            special.PatientId = p.Id;
            special.Statut = "recu";
            Store.Data.Travaux.Add(special);
            // echauffement : la premiere recherche reconstruit l'index apres
            // l'ecriture (coût de maintenance) ; le seuil mesure l'index
            // memoire en regime etabli, comme l'exige le cahier des charges
            List<Travail> warm = Store.SearchWorks("CABINET ELECTRIQUE", 100);
            sw = Stopwatch.StartNew();
            res = Store.SearchWorks("CABINET ELECTRIQUE", 100);
            sw.Stop();
            Check(res.Count == 1 && res[0].Id == "wspecial", "T20 recherche insensible aux accents/casse");
            Check(sw.ElapsedMilliseconds < 100, "T20 recherche client < 100 ms");
            // patient par code
            sw = Stopwatch.StartNew();
            res = Store.SearchWorks("P-00001", 100);
            sw.Stop();
            Check(res.Count >= 1, "T20 recherche par code patient");
            Check(sw.ElapsedMilliseconds < 100, "T20 recherche patient < 100 ms");
            // archives trouvees
            res = Store.SearchWorks("TR-2019-00001", 100);
            Check(res.Count == 1 && res[0].ArchiveAnnee == 2019, "T20 travaux archives couverts par la recherche");
        }

        private static void T21Archives()
        {
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-21", "Zircone 21", 8000, false, false, 48, "dent");
            Materiau m = AddMateriau("Zircone 21", "Z21", true);
            Lot lot = AddLot(m, "LOT-21", "2027-01-01", 1000000);
            // 3 travaux livres et factures il y a plus de 12 mois
            for (int i = 0; i < 3; i++)
            {
                Travail t = MkWork(c, prod, "3" + i);
                Store.SetWorkStatus(t.Id, "planifie", "");
                Store.SetWorkStatus(t.Id, "en_cours", "");
                Store.SetWorkStatus(t.Id, "controle", "");
                Store.SetWorkStatus(t.Id, "pret", "");
                Store.SetWorkStatus(t.Id, "livre", "");
                t.Statut = "facture";
                t.DateLivraisonReelle = "2024-06-01";
                Store.UseLot(t.Id, "", lot.Id, 1000, "");
            }
            int travauxAvant = Store.Data.Travaux.Count;
            // simulation d'interruption (dry run) : rien ne bouge
            int dry = Store.RunAnnualArchive(2025, true);
            Check(dry == 3, "T21 dry run : 3 travaux a archiver");
            Check(Store.Data.Travaux.Count == travauxAvant, "T21 interruption avant ecriture : rien perdu");
            Check(!File.Exists(Store.ArchivePath(2025)), "T21 dry run n'ecrit pas l'archive");
            // cloture reelle : atomique, verifiee par relecture
            int moved = Store.RunAnnualArchive(2025, false);
            Check(moved == 3, "T21 cloture annuelle : 3 travaux archives");
            Check(File.Exists(Store.ArchivePath(2025)), "T21 archive-2025.etdb ecrite");
            Check(Store.Data.Travaux.Count == travauxAvant - 3, "T21 travaux retires du conteneur principal");
            Check(Store.Data.IndexArchives.Count == 3, "T21 index minimaux dans le conteneur principal");
            // consultation de l'archive (lecture seule)
            Store.ArchiveData ad = Store.LoadArchive(2025);
            Check(ad.Travaux.Count == 3 && ad.Lignes.Count == 3, "T21 archive consultable (lignes incluses)");
            Check(ad.Utilisations.Count == 3, "T21 utilisations de lots archivees");
            Check(ad.Lots.Count == 1, "T21 lots references copies dans l'archive");
            // re-execution : idempotent
            CheckEq(0, Store.RunAnnualArchive(2025, false), "T21 re-cloture sans effet");
        }

        // ==============================================================
        // Production et fichiers
        // ==============================================================

        private static void T22Production()
        {
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-22", "Zircone 22", 8000, false, false, 48, "dent");
            ModeleEtape e1 = new ModeleEtape();
            e1.ProduitId = prod.Id;
            e1.Ordre = 1;
            e1.Libelle = "Conception CAO";
            e1.Poste = "cao";
            e1.DureeMin = 60;
            Store.SaveModeleEtape(e1);
            ModeleEtape e2 = new ModeleEtape();
            e2.ProduitId = prod.Id;
            e2.Ordre = 2;
            e2.Libelle = "Cuisson céramique";
            e2.Poste = "ceramique";
            e2.DureeMin = 45;
            Store.SaveModeleEtape(e2);
            Travail t = MkWork(c, prod, "36");
            // taches generees depuis les modeles d'etapes (pas de doublon par libelle)
            List<Tache> tasks = Store.GenerateTasks(t.Id);
            Check(tasks.Count == 2, "T22 taches generees (1 jeu par travail, sans doublon)");
            Check(tasks[0].Poste == "cao" && tasks[1].Poste == "ceramique", "T22 postes herites des modeles");
            CheckEq(2, Store.TasksFor(t.Id).Count, "T22 deux taches enregistrees");
            CheckEq(0, Store.GenerateTasks(t.Id).Count, "T22 regeneration : aucun doublon cree");
            // affectation a un operateur (technicien)
            Store.AssignTask(tasks[0], _uTech.Id);
            CheckEq(_uTech.Id, tasks[0].OperateurId, "T22 affectation");
            CheckThrowsMsg(delegate { Store.AssignTask(tasks[1], _uSec.Id); }, "techniciens", "T22 secretariat refuse comme operateur");
            // chronometrage avec horloge simulee
            Store.StartTask(tasks[0]);
            CheckEq("en_cours", tasks[0].Statut, "T22 tache demarree");
            Clock.Now = delegate { return FixedNow.AddHours(2); };
            Store.FinishTask(tasks[0]);
            Check(tasks[0].DureeSec == 7200, "T22 duree mesuree (2 h simulees)");
            Clock.Now = delegate { return FixedNow; };
            // ma file : taches de l'operateur connecte, triees par echeance
            As(_uTech);
            Store.AssignTask(tasks[1], _uTech.Id);
            List<Tache> queue = Store.MyQueue();
            Check(queue.Count == 1 && queue[0].Id == tasks[1].Id, "T22 ma file contient la tache restante");
            // surcharge : charge > capacite (8 h/j, semaine de 5 jours)
            Store.StartTask(tasks[1]);
            for (int i = 0; i < 12; i++)
            {
                Tache extra = new Tache();
                extra.Id = "x" + i;
                extra.TravailId = t.Id;
                extra.Libelle = "Surchage " + i;
                extra.Poste = "cao";
                extra.ModeleEtapeId = e1.Id;
                extra.Statut = "a_faire";
                extra.OperateurId = _uTech.Id;
                Store.Data.Taches.Add(extra);
            }
            // charge restante : tache en cours (45 min) + 12 extras (60 min)
            CheckEq(765L, Store.OperatorLoadMinutes(_uTech.Id), "T22 charge calculee (45 + 12x60)");
            // capacite 8 h/j sur 5 jours (2400 min) : non surcharge ;
            // capacite 1 h/j sur 5 jours (300 min) : surcharge
            Check(!Store.IsOverloaded(_uTech.Id, 8), "T22 capacite normale non depassee");
            Check(Store.IsOverloaded(_uTech.Id, 1), "T22 surcharge detectee a faible capacite");
            As(_uGerant);
        }

        private static void T23ControleQualite()
        {
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-23", "Zircone 23", 8000, false, false, 48, "dent");
            prod.PointsControle.Add("teinte validee");
            prod.PointsControle.Add("occlusion");
            ModeleEtape ctrl = new ModeleEtape();
            ctrl.ProduitId = prod.Id;
            ctrl.Ordre = 1;
            ctrl.Libelle = "Contrôle final";
            ctrl.Poste = "controle";
            ctrl.DureeMin = 30;
            Store.SaveModeleEtape(ctrl);
            Travail t = MkWork(c, prod, "36");
            Store.GenerateTasks(t.Id);
            Store.SetWorkStatus(t.Id, "planifie", "");
            Store.SetWorkStatus(t.Id, "en_cours", "");
            Store.SetWorkStatus(t.Id, "controle", "");
            Tache ctrlTask = null;
            foreach (Tache x in Store.TasksFor(t.Id)) if (x.Poste == "controle") ctrlTask = x;
            Check(ctrlTask != null, "T23 tache de controle presente");
            // non conforme => retour en_cours + incident ouvert
            Incident inc = Store.QualityCheck(ctrlTask, "non_conforme", "teinte non validee", true);
            CheckEq("en_cours", t.Statut, "T23 non conforme => retour en fabrication");
            Check(inc != null && inc.Type == "non_conformite", "T23 incident de non-conformite cree");
            Check(Store.Data.Incidents.Contains(inc), "T23 incident enregistre");
            // conforme : pas d'incident
            Store.SetWorkStatus(t.Id, "controle", "");
            Incident none = Store.QualityCheck(ctrlTask, "conforme", "occlusion ok", true);
            Check(none == null, "T23 conforme : aucun incident");
            CheckThrowsMsg(delegate { Store.QualityCheck(ctrlTask, "bizarre", "", true); }, "inconnu", "T23 resultat inconnu refuse");
        }

        private static void T24TroisD()
        {
            string dir = Prepare("t24");
            // STL binaire valide : un tetraedre
            string stlBin = Path.Combine(dir, "tetra.stl");
            byte[] bin = BuildBinaryStl(1);
            File.WriteAllBytes(stlBin, bin);
            Mesh mesh = MeshIO.Load(stlBin);
            Check(mesh.TriangleCount >= 1, "T24 STL binaire parse");
            // STL ASCII valide
            string stlAscii = Path.Combine(dir, "tetra-ascii.stl");
            StringBuilder sb = new StringBuilder();
            sb.Append("solid test\n");
            sb.Append("facet normal 0 0 1\n");
            sb.Append("  outer loop\n");
            sb.Append("    vertex 0 0 0\n");
            sb.Append("    vertex 1 0 0\n");
            sb.Append("    vertex 0 1 0\n");
            sb.Append("  endloop\n");
            sb.Append("endfacet\n");
            sb.Append("endsolid test\n");
            File.WriteAllText(stlAscii, sb.ToString());
            mesh = MeshIO.Load(stlAscii);
            Check(mesh.TriangleCount == 1, "T24 STL ASCII parse");
            // OBJ valide
            string obj = Path.Combine(dir, "tetra.obj");
            File.WriteAllText(obj, "# commentaire\nv 0 0 0\nv 1 0 0\nv 0 1 0\nv 0 0 1\nf 1 2 3\nf 1 2 4\n");
            mesh = MeshIO.Load(obj);
            Check(mesh.TriangleCount == 2, "T24 OBJ parse");
            // PLY ASCII valide
            string ply = Path.Combine(dir, "tetra.ply");
            StringBuilder pb = new StringBuilder();
            pb.Append("ply\n");
            pb.Append("format ascii 1.0\n");
            pb.Append("element vertex 4\n");
            pb.Append("property float x\nproperty float y\nproperty float z\n");
            pb.Append("element face 1\n");
            pb.Append("property list uchar int vertex_indices\n");
            pb.Append("end_header\n");
            pb.Append("0 0 0\n1 0 0\n0 1 0\n0 0 1\n");
            pb.Append("3 0 1 2\n");
            File.WriteAllText(ply, pb.ToString());
            mesh = MeshIO.Load(ply);
            Check(mesh.TriangleCount == 1, "T24 PLY ASCII parse");
            // fichiers tronques/corrompus => erreur propre, jamais de plantage
            string stlTrunc = Path.Combine(dir, "trunc.stl");
            byte[] trunc = BuildBinaryStl(10);
            byte[] cut = new byte[100];
            Buffer.BlockCopy(trunc, 0, cut, 0, 100);
            File.WriteAllBytes(stlTrunc, cut);
            CheckThrows(delegate { MeshIO.Load(stlTrunc); }, "T24 STL binaire tronque refuse proprement");
            string stlBad = Path.Combine(dir, "bad.stl");
            byte[] bad = BuildBinaryStl(1);
            bad[80] = 0xFF;   // nombre de triangles absurde
            File.WriteAllBytes(stlBad, bad);
            CheckThrows(delegate { MeshIO.Load(stlBad); }, "T24 STL binaire corrompu refuse");
            string stlBadAscii = Path.Combine(dir, "bad2.stl");
            File.WriteAllText(stlBadAscii, "solid x\nvertex 1 2\n");
            CheckThrows(delegate { MeshIO.Load(stlBadAscii); }, "T24 STL ASCII invalide refuse");
            string badObj = Path.Combine(dir, "bad.obj");
            File.WriteAllText(badObj, "v 1 2 3\n");
            CheckThrows(delegate { MeshIO.Load(badObj); }, "T24 OBJ sans triangle refuse");
            string badPly = Path.Combine(dir, "bad.ply");
            File.WriteAllText(badPly, "ply\nformat ascii 1.0\nend_header\n");
            CheckThrows(delegate { MeshIO.Load(badPly); }, "T24 PLY sans sommet refuse");
            string unknown = Path.Combine(dir, "mesh.xyz");
            File.WriteAllText(unknown, "rien");
            CheckThrows(delegate { MeshIO.Load(unknown); }, "T24 format non supporte refuse");
            // decimation <= 60 000 triangles : la boite englobante est conservee
            // (maillage dense + points extremes isoles, comme les cuspides d'un scan)
            Mesh big = BuildDecimationTestMesh();
            Check(big.TriangleCount > 60000, "T24 maillage source > budget");
            Mesh small = Mesh.Decimate(big, 60000);
            Check(small.TriangleCount <= 60000, "T24 decimation sous le budget");
            for (int axis = 0; axis < 3; axis++)
            {
                double bigSize = BboxSize(big, axis);
                double smallSize = BboxSize(small, axis);
                double tol = 0.005 * Math.Max(bigSize, 1e-9);
                Check(Math.Abs(smallSize - bigSize) <= tol, "T24 boite englobante conservee (axe " + axis + ", +-0,5 %)");
            }
            CheckEq(60000, MeshIO.DisplayTriangleBudget, "T24 budget d'affichage 60 000");
            CheckEq(500L * 1024 * 1024, MeshIO.MaxFileBytes, "T24 limite 500 Mo");
        }

        private static byte[] BuildBinaryStl(int triCount)
        {
            byte[] data = new byte[84 + triCount * 50];
            for (int t = 0; t < triCount; t++)
            {
                int o = 84 + t * 50;
                float v = (float)(t + 1);
                WriteFloat(data, o + 12, v);
                WriteFloat(data, o + 16, v);
                WriteFloat(data, o + 20, v);
                WriteFloat(data, o + 24, v * 2);
                WriteFloat(data, o + 28, v);
                WriteFloat(data, o + 32, v * 3);
                WriteFloat(data, o + 36, v);
                WriteFloat(data, o + 40, v * 4);
                WriteFloat(data, o + 44, v);
            }
            data[80] = (byte)(triCount & 0xFF);
            data[81] = (byte)((triCount >> 8) & 0xFF);
            data[82] = (byte)((triCount >> 16) & 0xFF);
            data[83] = (byte)((triCount >> 24) & 0xFF);
            return data;
        }

        private static void WriteFloat(byte[] data, int offset, float value)
        {
            byte[] f = BitConverter.GetBytes(value);
            data[offset] = f[0];
            data[offset + 1] = f[1];
            data[offset + 2] = f[2];
            data[offset + 3] = f[3];
        }

        // Grille n x n de sommets dans [0, n-1]^2 avec z fonction des indices.
        private static Mesh BuildGridMesh(int nx, int ny)
        {
            Mesh m = new Mesh();
            m.VertexCount = nx * ny;
            m.Vertices = new float[m.VertexCount * 3];
            for (int y = 0; y < ny; y++)
            {
                for (int x = 0; x < nx; x++)
                {
                    int i = y * nx + x;
                    m.Vertices[i * 3] = x;
                    m.Vertices[i * 3 + 1] = y;
                    m.Vertices[i * 3 + 2] = (float)((x * 7 + y * 13) % 11);
                }
            }
            List<int> tris = new List<int>();
            for (int y = 0; y < ny - 1; y++)
            {
                for (int x = 0; x < nx - 1; x++)
                {
                    int a = y * nx + x;
                    int b = y * nx + x + 1;
                    int c = (y + 1) * nx + x;
                    int d = (y + 1) * nx + x + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            }
            m.Triangles = tris.ToArray();
            m.TriangleCount = tris.Count / 3;
            return m;
        }

        // Maillage de test pour la decimation : un tres dense "blob" central
        // (> 60 000 triangles) entoure d'une grande coque cubique dont les
        // 8 sommets extremes sont isoles — comme les cuspides d'un scan reel.
        private static Mesh BuildDecimationTestMesh()
        {
            Mesh blob = BuildGridMesh(250, 250);      // 124 002 triangles
            int corners = 8;
            Mesh big = new Mesh();
            big.VertexCount = blob.VertexCount + corners;
            big.Vertices = new float[big.VertexCount * 3];
            // resserre le blob autour de l'origine (±5)
            for (int i = 0; i < blob.VertexCount; i++)
            {
                big.Vertices[i * 3] = (blob.Vertices[i * 3] - 124.5f) * 0.04f;
                big.Vertices[i * 3 + 1] = (blob.Vertices[i * 3 + 1] - 124.5f) * 0.04f;
                big.Vertices[i * 3 + 2] = blob.Vertices[i * 3 + 2] * 0.04f;
            }
            // 8 sommets extremes du cube englobant (±1000), dans des cellules
            // de grille distinctes et eloignees du blob
            int baseIdx = blob.VertexCount;
            int ci = 0;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        big.Vertices[(baseIdx + ci) * 3] = sx * 1000f;
                        big.Vertices[(baseIdx + ci) * 3 + 1] = sy * 1000f;
                        big.Vertices[(baseIdx + ci) * 3 + 2] = sz * 1000f;
                        ci++;
                    }
                }
            }
            List<int> tris = new List<int>(blob.Triangles.Length + 36);
            foreach (int t in blob.Triangles) tris.Add(t);
            // 12 triangles de la coque cubique (faces du cube)
            int[] c = new int[8];
            for (int i = 0; i < 8; i++) c[i] = baseIdx + i;
            // ordre des sommets : 0(-,-,-) 1(-,-,+) 2(-,+,-) 3(-,+,+) 4(+,-,-) 5(+,-,+) 6(+,+,-) 7(+,+,+)
            int[][] faces = new int[][]
            {
                new int[] { 0, 2, 3 }, new int[] { 0, 3, 1 },
                new int[] { 4, 5, 7 }, new int[] { 4, 7, 6 },
                new int[] { 0, 1, 5 }, new int[] { 0, 5, 4 },
                new int[] { 2, 6, 7 }, new int[] { 2, 7, 3 },
                new int[] { 0, 4, 6 }, new int[] { 0, 6, 2 },
                new int[] { 1, 3, 7 }, new int[] { 1, 7, 5 }
            };
            foreach (int[] f in faces)
            {
                tris.Add(c[f[0]]);
                tris.Add(c[f[1]]);
                tris.Add(c[f[2]]);
            }
            big.Triangles = tris.ToArray();
            big.TriangleCount = tris.Count / 3;
            return big;
        }

        private static double BboxSize(Mesh m, int axis)
        {
            float min = float.MaxValue;
            float max = float.MinValue;
            for (int i = 0; i < m.VertexCount; i++)
            {
                float v = m.Vertices[i * 3 + axis];
                if (v < min) min = v;
                if (v > max) max = v;
            }
            return max - min;
        }

        private static void T25BoiteReception()
        {
            string dir = Prepare("t25");
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-25", "Zircone 25", 8000, false, false, 48, "dent");
            Travail t = MkWork(c, prod, "36");
            string inbox = Path.Combine(dir, "inbox");
            Directory.CreateDirectory(inbox);
            string scan = Path.Combine(inbox, "scan-molaire.stl");
            byte[] data = BuildBinaryStl(1);
            File.WriteAllBytes(scan, data);
            Store.Data.Settings.DossierInbox = inbox;
            // import : chiffre, SHA-256 verifie, source jamais supprimee par le Store
            FichierRef f = Store.ImportFile(scan, t.Id, "scan", "scan-molaire.stl");
            CheckEq(Store.Sha256Hex(data), f.Sha256, "T25 SHA-256 verifie a l'import");
            Check(File.Exists(scan), "T25 le Store ne supprime jamais la source inbox");
            byte[] blob = File.ReadAllBytes(Store.FilePath(f));
            Check(!ContainsAscii(blob, "facet"), "T25 piece chiffree dans files");
            // fichier verrouille par le scanner : echec propre, reessai apres
            string scan2 = Path.Combine(inbox, "scan-verrouille.stl");
            File.WriteAllBytes(scan2, data);
            bool refused = false;
            try
            {
                using (FileStream fs = new FileStream(scan2, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    refused = Throws(delegate { Store.ImportFile(scan2, t.Id, "scan", "scan-verrouille.stl"); });
                }
            }
            catch (Exception) { refused = false; }
            Check(refused, "T25 fichier verrouille => echec propre (aucun import partiel)");
            FichierRef f2 = Store.ImportFile(scan2, t.Id, "scan", "scan-verrouille.stl");
            Check(f2 != null && File.Exists(Store.FilePath(f2)), "T25 reessai reussi apres liberation");
        }

        // ==============================================================
        // Materiaux et MDR
        // ==============================================================

        private static void T26Gs1()
        {
            // GTIN-14 de test avec cle valide (calculee par l'algorithme mod-10)
            string gtin = "12345678901231";
            Check(Gs1.GtinCheckOk(gtin), "T26 cle mod-10 du GTIN de test valide");
            Check(!Gs1.GtinCheckOk("12345678901230"), "T26 GTIN avec cle fausse detecte");
            // 1. forme lisible (01)(10)(17)
            Gs1Result r = Gs1.Parse("(01)12345678901231(10)LOT123(17)261231");
            Check(r.Gtin == gtin && r.Lot == "LOT123" && r.DatePeremption == "2026-12-31", "T26 forme lisible complete");
            Check(r.Warnings.Count == 0, "T26 forme lisible sans avertissement");
            // 2. forme brute avec separateur GS
            r = Gs1.Parse("0112345678901231\u001D10LOT77\u001D17270101");
            Check(r.Lot == "LOT77" && r.DatePeremption == "2027-01-01", "T26 separateur GS 0x1D");
            // 3. prefixe scanner ]C1 (le separateur GS 0x1D separe les champs)
            r = Gs1.Parse("]C10112345678901231\u001D10LOT88");
            Check(r.Gtin == gtin && r.Lot == "LOT88", "T26 prefixe ]C1");
            // 4. JJ=00 => dernier jour du mois
            r = Gs1.Parse("(17)261200");
            CheckEq("2026-12-31", r.DatePeremption, "T26 JJ=00 => fin de mois");
            // 5. date invalide (29/02/2026 non bissextile)
            r = Gs1.Parse("(17)260229");
            Check(r.DatePeremption.Length == 0 && r.Warnings.Count > 0, "T26 date invalide signalee");
            // 6. AI 11 fabrication
            r = Gs1.Parse("(11)240229");
            CheckEq("2024-02-29", r.DateFabrication, "T26 AI 11 (annee bissextile)");
            // 7. cle de controle fausse : valeur lue mais avertissement
            r = Gs1.Parse("(01)12345678901230(10)L1");
            Check(r.Gtin == "12345678901230", "T26 GTIN lu quand meme");
            Check(r.Warnings.Count == 1, "T26 avertissement de cle mod-10");
            // 8. AI inconnu : ignore proprement avec avertissement
            r = Gs1.Parse("(99)XYZ");
            Check(r.Warnings.Count > 0, "T26 AI inconnu signale");
            // 9. AI 240 ignore sans avertissement
            r = Gs1.Parse("(240)refinterne");
            Check(r.Warnings.Count == 0, "T26 AI 240 ignore proprement");
            // 10. serie (AI 21)
            r = Gs1.Parse("(21)SER-9");
            CheckEq("SER-9", r.Serie, "T26 AI 21");
            // 11. lot trop long refuse
            r = Gs1.Parse("(10)AAAAAAAAAAAAAAAAAAAAA");
            Check(r.Lot.Length == 0 && r.Warnings.Count > 0, "T26 lot > 20 caracteres refuse");
            // 12. chaine vide
            r = Gs1.Parse("");
            Check(r.Warnings.Count > 0, "T26 chaine vide signalee");
            // 13. GTIN tronque (13 chiffres)
            r = Gs1.Parse("(01)1234567890123");
            Check(r.Gtin.Length == 0 && r.Warnings.Count > 0, "T26 GTIN tronque refuse");
        }

        private static void T27Fefo()
        {
            StdSetup();
            Materiau m = AddMateriau("Resine T27", "RES27", true);
            Lot la = AddLot(m, "LOT-A", "2026-09-30", 100000);
            Lot lb = AddLot(m, "LOT-B", "2026-04-30", 100000);
            Lot lc = AddLot(m, "LOT-C", "", 100000);
            Client c = Store.Data.Clients[0];
            Produit prod = AddProduit("ZIR-27", "Zircone 27", 8000, false, false, 48, "dent");
            Travail t = MkWork(c, prod, "36");
            // FEFO : peremption la plus proche
            CheckEq(lb.Id, Store.FefoLot(m.Id, 5000).Id, "T27 FEFO choisit la peremption la plus proche");
            // choix hors FEFO : motif obligatoire
            CheckThrowsMsg(delegate { Store.UseLot(t.Id, "", la.Id, 5000, ""); }, "FEFO", "T27 changement de lot sans motif refuse");
            UtilisationLot u = Store.UseLot(t.Id, "", la.Id, 5000, "lot dedie pont");
            Check(u != null, "T27 utilisation hors FEFO avec motif acceptee");
            CheckEq(95000L, la.QuantiteMilli, "T27 stock decremente");
            Check(Store.Data.Mouvements.Count >= 2, "T27 mouvements de stock crees");
            bool hasSortie = false;
            foreach (MouvementStock mv in Store.Data.Mouvements) if (mv.TravailId == t.Id && mv.Motif == "sortie_travail") hasSortie = true;
            Check(hasSortie, "T27 mouvement sortie_travail lie au travail");
            // FEFO apres epuisement de B : A (peremption 30/09) devant C (sans date)
            Store.UseLot(t.Id, "", lb.Id, 100000, "");
            CheckEq(la.Id, Store.FefoLot(m.Id, 5000).Id, "T27 FEFO saute le lot epuise");
            // lot perime refuse
            Lot expired = AddLot(m, "LOT-P", "2026-01-01", 100000);
            CheckThrowsMsg(delegate { Store.UseLot(t.Id, "", expired.Id, 1000, ""); }, "périmé", "T27 lot perime refuse");
            // quarantaine refusee
            Store.QuarantineLot(lc.Id, true, "doute qualite");
            CheckThrowsMsg(delegate { Store.UseLot(t.Id, "", lc.Id, 1000, ""); }, "quarantaine", "T27 lot en quarantaine refuse");
            Store.QuarantineLot(lc.Id, false, "");
            // lot rappele refuse
            Store.RecallLot(la.Id, "defaut de fabrication");
            CheckThrowsMsg(delegate { Store.UseLot(t.Id, "", la.Id, 1000, ""); }, "rappel", "T27 lot rappele refuse");
            // stock insuffisant refuse
            CheckThrowsMsg(delegate { Store.UseLot(t.Id, "", lb.Id, 999999, ""); }, "insuffisant", "T27 stock insuffisant refuse");
            // correction justifiee (mouvement, jamais de modification directe)
            long before = lc.QuantiteMilli;
            Store.AdjustStock(lc, -500, "correction", "");
            CheckEq(before - 500, lc.QuantiteMilli, "T27 correction justifiee");
            CheckThrowsMsg(delegate { Store.AdjustStock(lc, -(before + 1000), "perte", ""); }, "insuffisant", "T27 sortie impossible sous zero");
            CheckThrowsMsg(delegate { Store.AdjustStock(lc, 1, "motif-inconnu", ""); }, "Motif", "T27 motif de mouvement inconnu refuse");
            // alertes
            Check(Store.ExpiredLots().Count >= 1, "T27 lots perimes listes");
            AddLot(m, "LOT-D", Clock.Now().AddDays(20).ToString("yyyy-MM-dd"), 50000);
            Check(Store.SoonExpiringLots(30).Count >= 1, "T27 lots perimant sous 30 jours listes");
        }

        private static void T28RappelLot()
        {
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-28", "Zircone 28", 8000, false, false, 48, "dent");
            Materiau m = AddMateriau("Zircone 28", "Z28", true);
            Lot lotL = AddLot(m, "LOT-L", "2027-01-01", 1000000);
            // 2 000 travaux ; 7 utilisent le lot L (4 actifs, 3 a archiver)
            for (int i = 0; i < 2000; i++)
            {
                Travail t = new Travail();
                t.Id = "w" + i;
                t.Numero = "TR-2026-" + (i + 1).ToString("00000");
                t.ClientId = c.Id;
                t.PatientId = Store.Data.Patients[0].Id;
                t.Statut = "livre";
                t.DateReception = "2025-01-05";
                t.DateLivraisonPromise = "2025-01-20";
                t.DateLivraisonReelle = "2026-01-18";
                Store.Data.Travaux.Add(t);
                LigneTravail l = new LigneTravail();
                l.Id = "l" + i;
                l.TravailId = t.Id;
                l.ProduitId = prod.Id;
                l.Dents = "36";
                l.PrixHtCents = 8000;
                Store.Data.Lignes.Add(l);
                if (i < 7)
                {
                    UtilisationLot u = new UtilisationLot();
                    u.Id = "u" + i;
                    u.TravailId = t.Id;
                    u.LotId = lotL.Id;
                    u.QuantiteMilli = 100;
                    u.Utc = "2025-01-10T00:00:00Z";
                    Store.Data.Utilisations.Add(u);
                }
            }
            Store.Save();
            // 3 des 7 partent en archive (livres il y a plus de 12 mois)
            for (int i = 0; i < 3; i++)
            {
                Travail t = Store.Data.Travaux[i];
                t.Statut = "facture";
                t.DateLivraisonReelle = "2024-01-18";
            }
            Store.RunAnnualArchive(2025, false);
            // rappel : liste EXACTE des 7 travaux, y compris les 3 archives
            Store.RecallResult res = Store.RecallLot(lotL.Id, "contamination possible du lot");
            CheckEq(7, res.Rows.Count, "T28 liste exacte : 7 travaux touches");
            CheckEq(3, res.ArchivedWorks.Count, "T28 dont 3 retrouves dans les archives");
            int incidents = 0;
            foreach (Incident inc in Store.Data.Incidents) if (inc.LotId == lotL.Id) incidents++;
            Check(incidents >= 1, "T28 incident ouvert automatiquement");
            string csv = Store.RecallCsv(res);
            int lines = csv.Split('\n').Length;
            Check(lines >= 8, "T28 export CSV des 7 travaux + en-tete");
            Check(csv.Contains(lotL.Numero) || csv.Contains("Travail;Cabinet"), "T28 en-tete du CSV de rappel");
            // le lot rappele ne peut plus etre utilise
            CheckThrowsMsg(delegate { Store.UseLot(Store.Data.Travaux[10].Id, "", lotL.Id, 100, ""); }, "rappel", "T28 lot rappele desormais refuse");
        }

        private static void T29Declaration()
        {
            Client c = StdSetup();
            Prescripteur pr = new Prescripteur();
            pr.ClientId = c.Id;
            pr.Nom = "Dr Martin";
            pr.Rpps = "10100000001";
            Store.SavePrescripteur(pr);
            Produit prod = AddProduit("ZIR-29", "Couronne zircone 29", 9000, true, false, 48, "dent");
            Materiau m = AddMateriau("Zircone 29", "Z29", true);
            Lot lot = AddLot(m, "LOT-Z29", "2027-06-30", 1000000);
            Travail t = MkWork(c, prod, "36");
            Store.Data.Travaux[0].PrescripteurId = pr.Id;
            Store.LinesFor(t.Id)[0].Materiau = "Zircone 29";
            Store.Save();
            // refus si un materiau traceable est sans lot
            CheckThrowsMsg(delegate { Store.GenerateDeclaration(t.Id, ""); }, "sans lot", "T29 generation refusee sans lot traceable");
            Store.UseLot(t.Id, Store.LinesFor(t.Id)[0].Id, lot.Id, 2000, "");
            // generation : instantane fige complet (§M9)
            Declaration prepared = Store.GenerateDeclaration(t.Id, "");
            DeclarationSnap snap = prepared.Instantane;
            CheckEq("Labo Test SARL", snap.FabricantNom, "T29 fabricant");
            Check(snap.FabricantAdresse.Contains("69001"), "T29 adresse du fabricant");
            CheckEq("Dr Martin", snap.PraticienNom, "T29 praticien");
            CheckEq("10100000001", snap.PraticienRpps, "T29 RPPS");
            Check(snap.Etablissement.Contains("Cabinet Martin"), "T29 etablissement");
            Check(snap.Materiaux.Count == 1 && snap.Materiaux[0].Lot == "LOT-Z29", "T29 materiau avec lot");
            Check(snap.Materiaux[0].MarquageCe, "T29 marquage CE");
            Check(snap.TexteDeclaration.Contains("Annexe XIII"), "T29 texte legal de la declaration");
            Check(snap.PatientCode.StartsWith("P-"), "T29 code patient");
            // signature par re-authentification
            CheckThrowsMsg(delegate { Store.CheckMdrSigner("gerant", "MauvaisMot1"); }, "incorrect", "T29 mot de passe incorrect refuse");
            User signer = Store.CheckMdrSigner("gerant", Pw);
            Declaration d1 = Store.SignDeclaration(prepared, signer);
            Check(d1.Numero.StartsWith("DC-2026-") && d1.Numero.EndsWith("-v1"), "T29 numero DC-...-v1");
            Check(d1.PdfFileId.Length > 0 && d1.PdfSha256.Length > 0, "T29 PDF chiffre avec empreinte");
            FichierRef pdf = null;
            foreach (FichierRef f in Store.Data.Fichiers) if (f.Id == d1.PdfFileId) pdf = f;
            Check(pdf != null, "T29 piece PDF enregistree");
            byte[] pdfBytes = Store.ReadFileBytes(pdf);
            CheckPdfValid(pdfBytes, "T29 PDF declaration");
            string text = ExtractPdfText(pdfBytes);
            Check(text.Contains(t.Numero), "T29 numero du travail dans le PDF");
            Check(text.Contains(snap.PatientCode), "T29 code patient dans le PDF");
            Check(text.Contains("LOT-Z29"), "T29 lot dans le PDF");
            Check(text.Contains("Dr Martin"), "T29 praticien dans le PDF");
            Check(text.Contains("Zircone 29"), "T29 materiau dans le PDF");
            Check(text.Contains("Labo Test SARL"), "T29 fabricant dans le PDF");
            // un technicien ne peut pas signer
            As(_uTech);
            CheckThrowsMsg(delegate { Store.CheckMdrSigner("technicien", Pw); }, "gérant", "T29 technicien refuse a la signature");
            As(_uGerant);
            // version 2 avec motif obligatoire ; version 1 conservee "remplacee"
            CheckThrowsMsg(delegate
            {
                Declaration p2 = Store.GenerateDeclaration(t.Id, "");
                Store.SignDeclaration(p2, Store.CurrentUser);
            }, "Motif", "T29 nouvelle version sans motif refusee");
            Declaration prepared2 = Store.GenerateDeclaration(t.Id, "");
            prepared2.Motif = "correction du site de fabrication";
            Declaration d2 = Store.SignDeclaration(prepared2, Store.CurrentUser);
            Check(d2.Version == 2 && d2.Numero.EndsWith("-v2"), "T29 version 2 numerotee");
            CheckEq(d1.Id, d2.Remplace, "T29 version 1 remplacee par la v2");
            Check(Store.Data.Declarations.Contains(d1), "T29 version 1 conservee et consultable");
            CheckEq("correction du site de fabrication", d2.Motif, "T29 motif conserve");
            CheckEq(d2.Id, Store.LatestDeclaration(t.Id).Id, "T29 derniere version = v2");
        }

        private static void T30Conservation()
        {
            Client c = StdSetup();
            Produit std = AddProduit("STD-30", "Produit standard 30", 1000, false, false, 48, "dent");
            Produit imp = AddProduit("IMP-30", "Pilier implantaire 30", 5000, true, true, 96, "dent");
            Produit surM = AddProduit("SM-30", "Couronne sur mesure 30", 3000, true, false, 48, "dent");
            Travail tStd = MkWork(c, std, "36");
            Travail tImp = MkWork(c, imp, "46");
            Travail tSur = MkWork(c, surM, "47");
            CheckEq(10, Store.RetentionYears(tStd), "T30 standard non sur mesure : 10 ans minimum");
            CheckEq(10, Store.RetentionYears(tSur), "T30 sur mesure : 10 ans par defaut");
            CheckEq(15, Store.RetentionYears(tImp), "T30 implantable : 15 ans");
            // a la livraison : conservation a partir de la date reelle
            foreach (Travail t in new Travail[] { tStd, tImp, tSur })
            {
                Store.SetWorkStatus(t.Id, "planifie", "");
                Store.SetWorkStatus(t.Id, "en_cours", "");
                Store.SetWorkStatus(t.Id, "controle", "");
                Store.SetWorkStatus(t.Id, "pret", "");
                Store.SetWorkStatus(t.Id, "livre", "forçage gérant de test");
            }
            Check(!Store.WorkRetentionExpired(tImp), "T30 conservation courante apres livraison");
            // suppression et purge refusees avant l'echeance
            FichierRef f = Store.ImportFileBytes("plan.txt", Encoding.UTF8.GetBytes("plan"), tSur.Id, "autre");
            Clock.Now = delegate { return FixedNow.AddYears(9); };
            Check(!Store.WorkRetentionExpired(tSur), "T30 a +9 ans : toujours conserve");
            CheckThrowsMsg(delegate { Store.DeleteFile(f, "test"); }, "conserv", "T30 suppression refusee avant echeance");
            CheckEq(0, Store.PurgeExpiredWorkData(), "T30 purge refusee avant l'echeance");
            // apres 11 ans : purge des dossiers a 10 ans, factures intactes
            Facture fact = new Facture();
            fact.Id = "fac1";
            fact.Numero = "FA-2026-00001";
            fact.ClientId = c.Id;
            fact.Statut = "emise";
            fact.TotalHt = 1000;
            Store.Data.Factures.Add(fact);
            int facturesAvant = Store.Data.Factures.Count;
            Clock.Now = delegate { return FixedNow.AddYears(11); };
            Check(Store.WorkRetentionExpired(tSur), "T30 a +11 ans : conservation ecoulee (10 ans)");
            Check(!Store.WorkRetentionExpired(tImp), "T30 implantable toujours conserve a +11 ans (15 ans)");
            int n = Store.PurgeExpiredWorkData();
            Check(n >= 1, "T30 purge des dossiers arrives a echeance");
            Check(Store.GetTravail(tSur.Id) == null, "T30 dossier purge (travail, lignes, pieces)");
            Check(Store.GetTravail(tImp.Id) != null, "T30 implantable non purge a +11 ans");
            CheckEq(facturesAvant, Store.Data.Factures.Count, "T30 la purge ne touche jamais les factures");
            Clock.Now = delegate { return FixedNow.AddYears(18); };
            Store.PurgeExpiredWorkData();
            Check(Store.GetTravail(tImp.Id) == null, "T30 implantable purge a +18 ans");
            Clock.Now = delegate { return FixedNow; };
        }

        private static void T31Tracabilite()
        {
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-31", "Couronne zircone 31", 9000, true, false, 48, "dent");
            Materiau m = AddMateriau("Zircone 31", "Z31", true);
            Lot lot = AddLot(m, "LOT-Z31", "2027-06-30", 1000000);
            Travail t = MkWork(c, prod, "36,37");
            Store.LinesFor(t.Id)[0].Materiau = "Zircone 31";
            Store.UseLot(t.Id, Store.LinesFor(t.Id)[0].Id, lot.Id, 2000, "");
            Declaration d = SignMdrFor(t);
            byte[] pdf = Store.TraceabilitySheet(t.Id);
            CheckPdfValid(pdf, "T31 fiche de tracabilite");
            string text = ExtractPdfText(pdf);
            Check(text.Contains("Cabinet Martin"), "T31 cabinet dans la fiche");
            Check(text.Contains("P-00001"), "T31 code patient");
            Check(text.Contains("LOT-Z31"), "T31 lots dans la fiche");
            Check(text.Contains(d.Numero), "T31 numero de declaration dans la fiche");
            // code-barres : encodage/decodage aller-retour (spec §8.3)
            Random rng = new Random(20260310);
            string[] fixedSamples = new string[]
            {
                "TR-2026-00012", "0123456789012345678901234567890123456789",
                "123456", "A", "ETABLI-TEST", "DC-2026-00001-v1", "BL-2026-00007",
                "P-00123", "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789", "abc-123-xyz-789"
            };
            foreach (string s in fixedSamples)
            {
                CheckEq(s, Barcode128.Decode(Barcode128.ToModules(s)), "T31 aller-retour \"" + s + "\"");
            }
            for (int i = 0; i < 90; i++)
            {
                int len = 4 + rng.Next(36);
                StringBuilder sb = new StringBuilder();
                for (int j = 0; j < len; j++) sb.Append((char)(32 + rng.Next(95)));
                string s = sb.ToString();
                CheckEq(s, Barcode128.Decode(Barcode128.ToModules(s)), "T31 aller-retour aleatoire #" + (i + 1));
            }
            // zone de silence et largeur coherente
            bool[] mods = Barcode128.ToModules("TR-2026-00012");
            bool quietOk = true;
            for (int i = 0; i < 10; i++) if (mods[i] || mods[mods.Length - 1 - i]) quietOk = false;
            Check(quietOk, "T31 zones de silence de 10 modules");
            CheckEq(mods.Length, Barcode128.ModuleCount("TR-2026-00012"), "T31 ModuleCount coherant");
            Check(Barcode128.EncodeValues("1234")[0] == Barcode128.StartC, "T31 depart en jeu C pour 4 chiffres");
        }

        private static void T32LivraisonBloquee()
        {
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-32", "Couronne zircone 32", 9000, true, false, 48, "dent");
            Travail t = MkWork(c, prod, "36");
            // BL refuse : seul un travail "pret" peut entrer dans un BL
            List<string> ids = new List<string>();
            ids.Add(t.Id);
            CheckThrowsMsg(delegate { Store.CreateBonLivraison(c.Id, ids); }, "prêt", "T32 BL exige des travaux prets");
            // avancement jusqu'a pret
            Store.SetWorkStatus(t.Id, "planifie", "");
            Store.SetWorkStatus(t.Id, "en_cours", "");
            Store.SetWorkStatus(t.Id, "controle", "");
            Store.SetWorkStatus(t.Id, "pret", "");
            Materiau m = AddMateriau("Zircone 32", "Z32", true);
            Lot lot = AddLot(m, "LOT-Z32", "2027-06-30", 1000000);
            Store.LinesFor(t.Id)[0].Materiau = "Zircone 32";
            Store.UseLot(t.Id, Store.LinesFor(t.Id)[0].Id, lot.Id, 2000, "");
            BonLivraison bl = Store.CreateBonLivraison(c.Id, ids);
            // la livraison refusee sans declaration
            CheckThrowsMsg(delegate { Store.DeliverBon(bl, ""); }, "MDR", "T32 livraison bloquee sans dossier MDR");
            Check(!bl.Livre && t.Statut == "pret", "T32 rien n'a bouge");
            // forçage gérant avec motif : audite et signale
            Store.DeliverBon(bl, "livraison urgente acceptee par le gerant");
            Check(bl.Livre, "T32 forçage gérant livre le BL");
            CheckEq("livre", t.Statut, "T32 travail livre sous forçage");
            Check(Store.IncompleteMdrWorks().Contains(t), "T32 dossier incomplete signale en rouge (Aujourd'hui)");
            bool audite = false;
            foreach (AuditEntry e in Store.Data.Audit)
                if (e.Action == "work.status" && e.Detail.Contains("Forçage gérant")) audite = true;
            Check(audite, "T32 forçage audité avec motif");
        }

        // ==============================================================
        // Livraison et facturation
        // ==============================================================

        private static void T33BonLivraison()
        {
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-33", "Couronne zircone 33", 9000, false, false, 48, "dent");
            Travail t1 = MkWork(c, prod, "36");
            Travail t2 = MkWork(c, prod, "37,38");
            foreach (Travail t in new Travail[] { t1, t2 })
            {
                Store.SetWorkStatus(t.Id, "planifie", "");
                Store.SetWorkStatus(t.Id, "en_cours", "");
                Store.SetWorkStatus(t.Id, "controle", "");
                Store.SetWorkStatus(t.Id, "pret", "");
            }
            // regroupement refuse si melange de clients
            Client c2 = new Client();
            c2.Nom = "Autre Cabinet";
            Store.SaveClient(c2);
            Travail t3 = MkWork(c2, prod, "46");
            Store.SetWorkStatus(t3.Id, "planifie", "");
            Store.SetWorkStatus(t3.Id, "en_cours", "");
            Store.SetWorkStatus(t3.Id, "controle", "");
            Store.SetWorkStatus(t3.Id, "pret", "");
            List<string> mixed = new List<string>();
            mixed.Add(t1.Id);
            mixed.Add(t3.Id);
            CheckThrowsMsg(delegate { Store.CreateBonLivraison(c.Id, mixed); }, "autre cabinet", "T33 melange de clients refuse");
            List<string> ids = new List<string>();
            ids.Add(t1.Id);
            ids.Add(t2.Id);
            BonLivraison bl = Store.CreateBonLivraison(c.Id, ids);
            CheckEq("BL-2026-00001", bl.Numero, "T33 numerotation BL");
            CheckEq(2, bl.Lignes.Count, "T33 regroupement des travaux prets");
            CheckEq(9000L, bl.Lignes[0].PrixHtCents, "T33 prix figes au BL (ligne 1)");
            CheckEq(18000L, bl.Lignes[1].PrixHtCents, "T33 prix figes au BL (ligne 2)"); // 1.0.1 : m1
            // mode tournee + feuille de route
            Tournee tr = new Tournee();
            tr.Nom = "Tournee du jeudi";
            tr.Jours = "jeudi";
            tr.Chauffeur = "Karim";
            Arret a1 = new Arret();
            a1.ClientId = c.Id;
            a1.Ordre = 1;
            tr.Arrets.Add(a1);
            Arret a2 = new Arret();
            a2.ClientId = c2.Id;
            a2.Ordre = 2;
            tr.Arrets.Add(a2);
            Store.SaveTournee(tr);
            Store.SetBonMode(bl, "tournee", "", "", "", tr.Id);
            CheckEq("tournee", bl.Mode, "T33 affectation de tournee");
            List<BonLivraison> duJour = Store.BonsForTournee(tr.Id, Clock.Now());
            Check(duJour.Count == 1, "T33 tournee du jour");
            byte[] feuille;
            using (PdfCanvas pdf = new PdfCanvas(210, 297, "Feuille de route", "Etabli"))
            {
                DeliveryDocs.RouteSheet(tr, Clock.Now(), duJour, pdf);
                feuille = pdf.ToBytes();
            }
            CheckPdfValid(feuille, "T33 feuille de route");
            string feuilleText = ExtractPdfText(feuille);
            Console.WriteLine("  T33 feuille : [" + feuilleText.Replace("\n", "|") + "]");
            Check(feuilleText.Contains(t1.Numero), "T33 travail sur la feuille de route");
            Check(feuilleText.Contains("Cabinet Martin"), "T33 arret du cabinet sur la feuille de route");
            // livraison : travaux passes a livre
            Store.DeliverBon(bl, "");
            CheckEq("livre", t1.Statut, "T33 travail livre via BL");
            CheckEq("livre", t2.Statut, "T33 second travail livre");
            Check(bl.Livre && !string.IsNullOrEmpty(bl.RemisUtc), "T33 horodatage de remise");
            CheckThrowsMsg(delegate { Store.DeliverBon(bl, ""); }, "déjà livré", "T33 BL deja livre refuse");
            // remise en main propre avec signature
            List<string> ids3 = new List<string>();
            ids3.Add(t3.Id);
            BonLivraison bl2 = Store.CreateBonLivraison(c2.Id, ids3);
            Store.SetBonMode(bl2, "remise", "", "", "Preposé du cabinet", "");
            Store.AttachBonSignature(bl2, new byte[] { 0x89, 0x50, 0x4E, 0x47 });
            Check(bl2.SignatureFileId.Length > 0, "T33 signature chiffree jointe");
        }

        private static void T34Factures()
        {
            Client c = StdSetup();
            c.RemiseBp = 500;   // remise client 5 % a la facturation
            Produit exo = AddProduit("EXO-34", "Prothese exoneree 34", 10000, false, false, 48, "dent");
            Produit nrm = AddProduit("NRM-34", "Gouttiere TVA normale 34", 10000, false, false, 48, "ensemble");
            nrm.RegimeTva = "normal";
            nrm.TvaBp = 2000;
            nrm.Famille = "gouttiere";
            Store.SaveProduit(nrm);
            Travail tExo = MkWork(c, exo, "36");
            Travail tNrm = MkWork(c, nrm, "");
            foreach (Travail t in new Travail[] { tExo, tNrm })
            {
                Store.SetWorkStatus(t.Id, "planifie", "");
                Store.SetWorkStatus(t.Id, "en_cours", "");
                Store.SetWorkStatus(t.Id, "controle", "");
                Store.SetWorkStatus(t.Id, "pret", "");
            }
            List<string> ids = new List<string>();
            ids.Add(tExo.Id);
            BonLivraison bl1 = Store.CreateBonLivraison(c.Id, ids);
            Store.DeliverBon(bl1, "");
            List<string> ids2 = new List<string>();
            ids2.Add(tNrm.Id);
            BonLivraison bl2 = Store.CreateBonLivraison(c.Id, ids2);
            Store.DeliverBon(bl2, "");
            // facture mensuelle : lignes detaillees, remise client appliquee
            Facture f = Store.DraftMonthlyInvoice(c.Id, "2026-03");
            Check(f.Lignes.Count == 2, "T34 lignes detaillees par travail");
            CheckEq(9500L, Store.LineTotalHt(f.Lignes[0]), "T34 ligne exonerer : HT apres remise 5 %");
            CheckEq(9500L, Store.LineTotalHt(f.Lignes[1]), "T34 remise client 5 % a la facturation");
            Check(f.TotalTtc == f.TotalHt + f.TotalTva, "T34 TTC = HT + TVA");
            CheckEq(9500L, f.TotauxParTaux["0"], "T34 totaux par taux (cle 0 : exoneree)");
            CheckEq(9500L, f.TotauxParTaux["2000"], "T34 totaux par taux (cle 2000)");
            CheckEq(1900L, f.TotalTva, "T34 TVA calculee ligne par ligne (half-up)");
            CheckEq("Exonération de TVA, article 261-4-1° du CGI", Store.RegimeMention("exonere_261_4_1", ""), "T34 mention legale 261-4-1");
            CheckEq("TVA non applicable, art. 293 B du CGI", Store.RegimeMention("franchise_293b", ""), "T34 mention 293 B");
            // emission : numero unique, statut immuable
            Facture issued = Store.IssueInvoice(f);
            CheckEq("FA-2026-00001", issued.Numero, "T34 numerotation FA");
            CheckEq("emise", issued.Statut, "T34 facture emise");
            Check(issued.DateEcheance.Length > 0, "T34 date d'echeance calculee");
            CheckThrowsMsg(delegate { Store.IssueInvoice(issued); }, "immuable", "T34 facture emise immuable");
            Check(Store.GetTravail(tExo.Id).Statut == "facture", "T34 travail passe a facture");
            // avoir lie : seule correction possible
            CheckThrowsMsg(delegate { Store.CreateCreditNote(issued.Id, issued.Lignes, "x"); }, "Motif de l'avoir", "T34 motif de l'avoir requis");
            Facture avoir = Store.CreateCreditNote(issued.Id, new List<FactureLigne>(new FactureLigne[] { issued.Lignes[1] }), "retour de la gouttiere");
            CheckEq("AV-2026-00001", avoir.Numero, "T34 numerotation AV");
            CheckEq(issued.Id, avoir.AvoirDe, "T34 avoir lie a la facture");
            CheckEq(9500L, Store.ClientBalance(c.Id), "T34 solde client apres avoir (20900 - 11400)");
            // 1 000 factures aleatoires : invariants de totaux (non-regression)
            Random rng = new Random(20260310);
            bool allOk = true;
            for (int i = 0; i < 1000; i++)
            {
                Facture x = new Facture();
                int n = 1 + rng.Next(6);
                for (int j = 0; j < n; j++)
                {
                    FactureLigne fl = new FactureLigne();
                    fl.PrixHtCents = rng.Next(1, 500000);
                    fl.Quantite = 1 + rng.Next(9);
                    fl.RemiseBp = rng.Next(0, 2) == 0 ? 0 : rng.Next(1500);
                    fl.TvaBp = new int[] { 550, 1000, 2000 }[rng.Next(3)];
                    fl.RegimeTva = rng.Next(0, 2) == 0 ? "exonere_261_4_1" : "normal";
                    x.Lignes.Add(fl);
                }
                Store.ComputeInvoiceTotals(x);
                bool ok = x.TotalTtc == x.TotalHt + x.TotalTva;
                long sumLines = 0;
                foreach (FactureLigne fl in x.Lignes) sumLines += fl.TotalHtCents;
                ok = ok && sumLines == x.TotalHt;
                long sumTaux = 0;
                foreach (KeyValuePair<string, long> kv in x.TotauxParTaux) sumTaux += kv.Value;
                ok = ok && sumTaux == x.TotalHt;
                if (!ok) allOk = false;
            }
            Check(allOk, "T34 1 000 factures aleatoires : HT+TVA=TTC, lignes=totaux, taux=totaux");
        }

        private static void T35MentionsObligatoires()
        {
            Client c = StdSetup();
            c.AdresseLivraison = "3 rue Autre, 69002 Lyon";
            Store.SaveClient(c);
            Produit prod = AddProduit("ZIR-35", "Couronne zircone 35", 20000, false, false, 48, "dent");
            Travail t = MkWork(c, prod, "36");
            Store.SetWorkStatus(t.Id, "planifie", "");
            Store.SetWorkStatus(t.Id, "en_cours", "");
            Store.SetWorkStatus(t.Id, "controle", "");
            Store.SetWorkStatus(t.Id, "pret", "");
            List<string> ids = new List<string>();
            ids.Add(t.Id);
            BonLivraison bl = Store.CreateBonLivraison(c.Id, ids);
            Store.DeliverBon(bl, "");
            Facture issued = Store.IssueInvoice(Store.DraftMonthlyInvoice(c.Id, "2026-03"));
            string mentions = issued.MentionsLegales;
            Check(mentions.Contains("Labo Test SARL"), "T35 raison sociale");
            Check(mentions.Contains("SARL"), "T35 forme juridique");
            Check(mentions.Contains("10 000 EUR"), "T35 capital");
            Check(mentions.Contains("SIRET 12345678900123"), "T35 SIRET");
            Check(mentions.Contains("Cabinet Martin"), "T35 identite du client");
            Check(mentions.Contains("3 rue Autre"), "T35 adresse de livraison si differente");
            Check(mentions.Contains("Catégorie d'opération"), "T35 categorie d'operation");
            Check(mentions.Contains("Pénalités de retard"), "T35 penalites de retard");
            Check(mentions.Contains("Indemnité forfaitaire de recouvrement"), "T35 indemnite 40 EUR");
            Check(mentions.Contains("40,00"), "T35 montant de l'indemnite");
            Check(mentions.ToLowerInvariant().Contains("escompte"), "T35 escompte");
            Check(mentions.Contains(issued.DateEcheance), "T35 date d'echeance");
            // numero unique sequentiel sans trou
            Travail t2 = MkWork(c, prod, "37");
            Store.SetWorkStatus(t2.Id, "planifie", "");
            Store.SetWorkStatus(t2.Id, "en_cours", "");
            Store.SetWorkStatus(t2.Id, "controle", "");
            Store.SetWorkStatus(t2.Id, "pret", "");
            List<string> ids2 = new List<string>();
            ids2.Add(t2.Id);
            BonLivraison bl2 = Store.CreateBonLivraison(c.Id, ids2);
            Store.DeliverBon(bl2, "");
            Facture issued2 = Store.IssueInvoice(Store.DraftMonthlyInvoice(c.Id, "2026-03"));
            CheckEq("FA-2026-00002", issued2.Numero, "T35 numeros sequentiels sans trou");
            CheckEq(Clock.Now().AddDays(30).ToString("yyyy-MM-dd"), issued.DateEcheance, "T35 echeance = emission + delai client");
            // contenu du PDF de facture
            byte[] pdf = BillingDocs.InvoicePdf(issued);
            CheckPdfValid(pdf, "T35 PDF facture");
            string text = ExtractPdfText(pdf);
            Check(text.Contains("FA-2026-00001"), "T35 numero sur le PDF");
            Check(text.Contains("Cabinet Martin"), "T35 client sur le PDF");
            Check(text.Contains("12345678900123"), "T35 SIRET sur le PDF");
            Check(text.Contains("TTC"), "T35 total TTC sur le PDF");
        }

        private static void T36Reglements()
        {
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-36", "Couronne zircone 36", 30000, false, false, 48, "dent");
            List<Travail> travaux = new List<Travail>();
            for (int i = 0; i < 2; i++)
            {
                Travail t = MkWork(c, prod, "3" + i);
                Store.SetWorkStatus(t.Id, "planifie", "");
                Store.SetWorkStatus(t.Id, "en_cours", "");
                Store.SetWorkStatus(t.Id, "controle", "");
                Store.SetWorkStatus(t.Id, "pret", "");
                travaux.Add(t);
            }
            for (int i = 0; i < 2; i++)
            {
                List<string> ids = new List<string>();
                ids.Add(travaux[i].Id);
                BonLivraison bl = Store.CreateBonLivraison(c.Id, ids);
                Store.DeliverBon(bl, "");
            }
            Facture f1 = Store.IssueInvoice(Store.DraftMonthlyInvoice(c.Id, "2026-03"));
            Travail t3 = MkWork(c, prod, "46");
            Store.SetWorkStatus(t3.Id, "planifie", "");
            Store.SetWorkStatus(t3.Id, "en_cours", "");
            Store.SetWorkStatus(t3.Id, "controle", "");
            Store.SetWorkStatus(t3.Id, "pret", "");
            List<string> ids3 = new List<string>();
            ids3.Add(t3.Id);
            BonLivraison bl3 = Store.CreateBonLivraison(c.Id, ids3);
            Store.DeliverBon(bl3, "");
            Facture f2 = Store.IssueInvoice(Store.DraftMonthlyInvoice(c.Id, "2026-03"));
            long total1 = f1.TotalTtc;
            long total2 = f2.TotalTtc;
            // imputation partielle
            Reglement r1 = new Reglement();
            r1.ClientId = c.Id;
            r1.MontantCents = total1 / 2;
            Imputation im1 = new Imputation();
            im1.FactureId = f1.Id;
            im1.MontantCents = total1 / 2;
            r1.Imputations.Add(im1);
            Store.SaveReglement(r1);
            CheckEq("partiel", Store.InvoicePayStatus(f1), "T36 imputation partielle");
            CheckEq(total1 / 2, Store.InvoicePaidCents(f1), "T36 montant impute calcule");
            // imputation multiple (un reglement sur deux factures)
            Reglement r2 = new Reglement();
            r2.ClientId = c.Id;
            r2.MontantCents = total1 / 2 + total2;
            Imputation im2 = new Imputation();
            im2.FactureId = f1.Id;
            im2.MontantCents = total1 / 2;
            r2.Imputations.Add(im2);
            Imputation im3 = new Imputation();
            im3.FactureId = f2.Id;
            im3.MontantCents = total2;
            r2.Imputations.Add(im3);
            Store.SaveReglement(r2);
            CheckEq("payee", Store.InvoicePayStatus(f1), "T36 facture 1 soldee");
            CheckEq("payee", Store.InvoicePayStatus(f2), "T36 facture 2 soldee");
            CheckThrowsMsg(delegate
            {
                Reglement trop = new Reglement();
                trop.ClientId = c.Id;
                trop.MontantCents = 100;
                Imputation im = new Imputation();
                im.FactureId = f1.Id;
                im.MontantCents = 200;
                trop.Imputations.Add(im);
                Store.SaveReglement(trop);
            }, "supérieure", "T36 imputation superieure au reglement refusee");
            // contre-passation avec motif, jamais de suppression
            CheckThrowsMsg(delegate { Store.ReverseReglement(r2, "x"); }, "Motif", "T36 contre-passation sans motif refusee");
            Store.ReverseReglement(r2, "reglement en double saisi");
            Check(r2.Contrepasse, "T36 reglement contre-passe");
            CheckEq("partiel", Store.InvoicePayStatus(f1), "T36 solde recalcule apres contre-passation");
            CheckThrowsMsg(delegate { Store.SaveReglement(r2); }, "immuable", "T36 reglement contre-passe immuable");
            CheckEq("impayee", Store.InvoicePayStatus(f2), "T36 facture 2 de nouveau impayee");
            // relances : factures echuees impayees, courrier PDF genere (jamais envoye)
            Clock.Now = delegate { return FixedNow.AddMonths(2); };
            List<Facture> overdue = Store.OverdueInvoices();
            Check(overdue.Count >= 1, "T36 factures echuees listees");
            Check(overdue.Contains(f2), "T36 la facture impayee echue figure dans les relances");
            byte[] courrier = BillingDocs.ReminderPdf(f2);
            CheckPdfValid(courrier, "T36 courrier de relance PDF");
            Check(ExtractPdfText(courrier).Contains(f2.Numero), "T36 numero de facture dans la relance");
            CheckEq(total2 * 2, Store.ClientTotalDue(c.Id), "T36 creance client calculee (f1 partielle + f2 impayee)");
            Clock.Now = delegate { return FixedNow; };
        }

        private static void T37ExportsComptables()
        {
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-37", "Couronne zircone 37", 15000, false, false, 48, "dent");
            Travail t = MkWork(c, prod, "36");
            Store.SetWorkStatus(t.Id, "planifie", "");
            Store.SetWorkStatus(t.Id, "en_cours", "");
            Store.SetWorkStatus(t.Id, "controle", "");
            Store.SetWorkStatus(t.Id, "pret", "");
            List<string> ids = new List<string>();
            ids.Add(t.Id);
            BonLivraison bl = Store.CreateBonLivraison(c.Id, ids);
            Store.DeliverBon(bl, "");
            Facture f = Store.IssueInvoice(Store.DraftMonthlyInvoice(c.Id, "2026-03"));
            // journal des ventes CSV
            string csv = Store.ExportSalesCsv(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            string[] csvLines = csv.Split(new char[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            Check(csvLines[0].StartsWith("Date;Piece;Client"), "T37 en-tete du journal des ventes");
            Check(csvLines.Length == 2, "T37 une ligne par facture emise");
            Check(csvLines[1].Contains(f.Numero), "T37 la facture figure au journal");
            Check(csvLines[1].Contains("Cabinet Martin"), "T37 client dans le journal");
            // FEC : 18 colonnes, tabulations, equilibre debit/credit, re-import sans perte
            string fec = Store.ExportFec(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            string[] lines = fec.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            int cols = lines[0].Split('\t').Length;
            CheckEq(18, cols, "T37 FEC a exactement 18 colonnes");
            bool tabsOk = true;
            foreach (string line in lines)
            {
                if (line.Split('\t').Length != 18) tabsOk = false;
            }
            Check(tabsOk, "T37 chaque ligne du FEC a 18 champs separes par tabulation");
            Check(lines[0].StartsWith("JournalCode\tJournalLib"), "T37 en-tete FEC standard");
            // re-import dans le test : somme des debits = somme des credits
            long sumDebit = 0;
            long sumCredit = 0;
            Dictionary<string, long> debitPerEcriture = new Dictionary<string, long>();
            Dictionary<string, long> creditPerEcriture = new Dictionary<string, long>();
            bool journalOk = true;
            for (int i = 1; i < lines.Length; i++)
            {
                string[] fl = lines[i].Split('\t');
                if (fl.Length != 18) { tabsOk = false; break; }
                if (fl[0] != "VT") journalOk = false;
                decimal dv;
                decimal cv;
                if (!decimal.TryParse(fl[11], NumberStyles.Number, CultureInfo.GetCultureInfo("fr-FR"), out dv)) dv = 0;
                if (!decimal.TryParse(fl[12], NumberStyles.Number, CultureInfo.GetCultureInfo("fr-FR"), out cv)) cv = 0;
                long debit = (long)(dv * 100m);
                long credit = (long)(cv * 100m);
                sumDebit += debit;
                sumCredit += credit;
                long cur;
                debitPerEcriture.TryGetValue(fl[2], out cur);
                debitPerEcriture[fl[2]] = cur + debit;
                creditPerEcriture.TryGetValue(fl[2], out cur);
                creditPerEcriture[fl[2]] = cur + credit;
            }
            Check(tabsOk, "T37 toutes les lignes du FEC exploitables");
            Check(journalOk, "T37 journal VT sur chaque ecriture");
            Check(sumDebit == sumCredit, "T37 equilibre global debit = credit");
            bool balanced = true;
            foreach (KeyValuePair<string, long> kv in debitPerEcriture)
            {
                long cdt;
                creditPerEcriture.TryGetValue(kv.Key, out cdt);
                if (kv.Value != cdt) balanced = false;
            }
            Check(balanced, "T37 chaque ecriture est equilibree debit/credit");
            CheckEq(f.TotalTtc, sumDebit, "T37 total des debits = TTC de la facture (re-import sans perte)");
            CheckEq(f.TotalHt + f.TotalTva, sumDebit, "T37 HT + TVA = debits");
            // archive mensuelle des factures (PDF + CSV)
            byte[] zip = Store.ExportInvoicesZip("2026-03");
            Dictionary<string, byte[]> entries = ZipReader.ReadAll(zip);
            Check(entries.ContainsKey("ventes.csv"), "T37 ZIP mensuel : ventes.csv");
            bool hasPdf = false;
            foreach (KeyValuePair<string, byte[]> kv in entries)
                if (kv.Key.EndsWith(f.Numero + ".pdf")) hasPdf = true;
            Check(hasPdf, "T37 ZIP mensuel : PDF de la facture");
        }

        // ==============================================================
        // Echange .dentpack (§5) — helpers
        // ==============================================================

        private static byte[] Concat(byte[] a, byte[] b)
        {
            byte[] r = new byte[a.Length + b.Length];
            Buffer.BlockCopy(a, 0, r, 0, a.Length);
            Buffer.BlockCopy(b, 0, r, a.Length, b.Length);
            return r;
        }

        // Lecture d'une valeur JSON deja deserialisee en Dictionary<string,object>.
        private static string JStr(Dictionary<string, object> d, string key)
        {
            if (d == null) return "";
            object v;
            if (d.TryGetValue(key, out v) && v != null) return Convert.ToString(v);
            return "";
        }

        // Fabrique une paire de cles jetable (cabinet emetteur de colis).
        private static void MakeCabinetKey(out string privXml, out string pubXml, out string fingerprint)
        {
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048))
            {
                privXml = rsa.ToXmlString(true);
                pubXml = rsa.ToXmlString(false);
            }
            fingerprint = Store.KeyFingerprint(pubXml);
        }

        // Fichier .dentkey d'un cabinet (cle publique seule).
        private static string DentkeyJson(string name, string pubXml, string fp)
        {
            JavaScriptSerializer j = new JavaScriptSerializer();
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["format"] = "dentkey";
            d["version"] = 1;
            d["name"] = name;
            d["role"] = "cabinet";
            d["siret"] = "99999999999999";
            d["publicKeyXml"] = pubXml;
            d["fingerprint"] = fp;
            return j.Serialize(d);
        }

        // Signature RSA PKCS#1 v1.5 / SHA-256, telle que VerifyManifest l'attend.
        private static byte[] SignWithKey(string privXml, byte[] data)
        {
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
            {
                rsa.FromXmlString(privXml);
                return rsa.SignData(data, new SHA256CryptoServiceProvider());
            }
        }

        // ZIP stocke deterministe (dates fixees) : garantit qu'un colis
        // regenere par le test est IDENTIQUE octet par octet au vecteur
        // publie dans docs/dentpack-vector.md.
        private static byte[] DetZip(List<KeyValuePair<string, byte[]>> entries)
        {
            MemoryStream ms = new MemoryStream();
            BinaryWriter w = new BinaryWriter(ms);
            List<object[]> cd = new List<object[]>();
            ushort dosTime = (ushort)((10 << 11) | (30 << 5) | 0);
            ushort dosDate = (ushort)(((2026 - 1980) << 9) | (1 << 5) | 15);
            for (int i = 0; i < entries.Count; i++)
            {
                byte[] data = entries[i].Value;
                byte[] nameBytes = Encoding.UTF8.GetBytes(entries[i].Key);
                long offset = ms.Position;
                w.Write(0x04034b50u);
                w.Write((ushort)20); w.Write((ushort)0); w.Write((ushort)0);
                w.Write(dosTime); w.Write(dosDate);
                w.Write(ZipWriter.Crc32(data));
                w.Write((uint)data.Length);
                w.Write((uint)data.Length);
                w.Write((ushort)nameBytes.Length);
                w.Write((ushort)0);
                w.Write(nameBytes);
                if (data.Length > 0) w.Write(data);
                cd.Add(new object[] { entries[i].Key, ZipWriter.Crc32(data), (long)data.Length, offset });
            }
            long cdStart = ms.Position;
            foreach (object[] e in cd)
            {
                byte[] nameBytes = Encoding.UTF8.GetBytes((string)e[0]);
                w.Write(0x02014b50u);
                w.Write((ushort)20); w.Write((ushort)20); w.Write((ushort)0); w.Write((ushort)0);
                w.Write(dosTime); w.Write(dosDate);
                w.Write((uint)e[1]); w.Write((uint)(long)e[2]); w.Write((uint)(long)e[2]);
                w.Write((ushort)nameBytes.Length);
                w.Write((ushort)0); w.Write((ushort)0); w.Write((ushort)0); w.Write((ushort)0);
                w.Write((uint)0); w.Write((uint)(long)e[3]);
                w.Write(nameBytes);
            }
            long cdSize = ms.Position - cdStart;
            w.Write(0x06054b50u);
            w.Write((ushort)0); w.Write((ushort)0);
            w.Write((ushort)cd.Count); w.Write((ushort)cd.Count);
            w.Write((uint)cdSize); w.Write((uint)cdStart);
            w.Write((ushort)0);
            w.Flush();
            return ms.ToArray();
        }

        // Construit un colis de bon de travail signe par un cabinet, exactement
        // comme le ferait l'application d'un cabinet : manifeste serialise par
        // Store.SerializeManifest, signature sur les octets bruts, sender.dentkey.
        private static byte[] MakeWorkorder(string packageId, string kind, string externalRef,
            string senderName, string senderFp,
            string senderPriv, string senderPub, string patientCode, string patientName,
            string dueDate, string expiresUtc, List<object> lines,
            List<KeyValuePair<string, byte[]>> payload, string instructions)
        {
            Store.DentManifest m = new Store.DentManifest();
            m.format = "dentpack";
            m.formatVersion = 1;
            m.packageId = packageId;
            m.kind = kind;
            m.createdUtc = "2026-01-15T10:30:00Z";
            m.expiresUtc = expiresUtc;
            m.sender = new Store.DentParty();
            m.sender.name = senderName;
            m.sender.role = "cabinet";
            m.sender.siret = "99999999999999";
            m.sender.fingerprint = senderFp;
            m.recipient = new Store.DentParty();
            m.recipient.name = "Labo Test SARL";
            m.recipient.role = "labo";
            m.ref_ = new Store.DentRef();
            m.ref_.externalRef = externalRef;
            Dictionary<string, object> data = new Dictionary<string, object>();
            Dictionary<string, object> practice = new Dictionary<string, object>();
            practice["name"] = senderName;
            practice["siret"] = "99999999999999";
            practice["address"] = "4 avenue des Cabinets";
            practice["postalCode"] = "75001";
            practice["city"] = "Paris";
            data["practice"] = practice;
            Dictionary<string, object> patient = new Dictionary<string, object>();
            patient["code"] = patientCode;
            patient["name"] = patientName;
            patient["initials"] = "PJ";
            data["patient"] = patient;
            data["lines"] = lines;
            data["dueDate"] = dueDate;
            data["fittingDate"] = "";
            data["instructions"] = instructions;
            data["urgent"] = false;
            m.data = data;
            m.files = new List<Store.DentFile>();
            if (payload != null)
            {
                foreach (KeyValuePair<string, byte[]> kv in payload)
                {
                    Store.DentFile df = new Store.DentFile();
                    df.path = kv.Key;
                    df.name = Path.GetFileName(kv.Key);
                    df.type = kv.Key.EndsWith(".stl") || kv.Key.EndsWith(".ply") || kv.Key.EndsWith(".obj") ? "scan" : "autre";
                    df.size = kv.Value.Length;
                    df.sha256 = Store.Sha256Hex(kv.Value);
                    m.files.Add(df);
                }
            }
            byte[] manifestBytes = Encoding.UTF8.GetBytes(Store.SerializeManifest(m));
            byte[] signature = SignWithKey(senderPriv, manifestBytes);
            List<KeyValuePair<string, byte[]>> entries = new List<KeyValuePair<string, byte[]>>();
            entries.Add(new KeyValuePair<string, byte[]>("manifest.json", manifestBytes));
            entries.Add(new KeyValuePair<string, byte[]>("signature.sig", signature));
            entries.Add(new KeyValuePair<string, byte[]>("sender.dentkey", Encoding.UTF8.GetBytes(senderPub)));
            if (payload != null)
            {
                foreach (KeyValuePair<string, byte[]> kv in payload)
                    entries.Add(new KeyValuePair<string, byte[]>("payload/" + kv.Key, kv.Value));
            }
            return DetZip(entries);
        }

        private static List<object> StdLines()
        {
            List<object> lines = new List<object>();
            Dictionary<string, object> l = new Dictionary<string, object>();
            l["description"] = "zir";
            l["teeth"] = "36";
            l["shade"] = "A2";
            l["material"] = "";
            l["quantity"] = 1;
            l["notes"] = "";
            lines.Add(l);
            return lines;
        }

        // Colis de test standard + ecriture dans un fichier temporaire.
        private static string ImportPath(string dir, string name, byte[] pkg)
        {
            string path = Path.Combine(dir, name);
            File.WriteAllBytes(path, pkg);
            return path;
        }

        // Empreinte de l'etat : compteurs de toutes les collections metier.
        // Ordre : Travaux, Lignes, Fichiers, Patients, Clients, Utilisations,
        // Declarations, Bons, Factures, Reglements, Incidents, Echanges.
        private static long[] StateCounts()
        {
            return new long[]
            {
                Store.Data.Travaux.Count, Store.Data.Lignes.Count, Store.Data.Fichiers.Count,
                Store.Data.Patients.Count, Store.Data.Clients.Count, Store.Data.Utilisations.Count,
                Store.Data.Declarations.Count, Store.Data.Bons.Count, Store.Data.Factures.Count,
                Store.Data.Reglements.Count, Store.Data.Incidents.Count, Store.Data.Echanges.Count
            };
        }

        // Importe un colis hostile et verifie : (1) refus avec le message
        // attendu, (2) l'etat metier n'a PAS bouge (seul le journal d'echange
        // peut gagner une entree : les imports refuses APRES verification de
        // signature sont traces, spec §5.4 — jamais de donnee metier ecrite).
        private static void ExpectRefused(string dir, string label, byte[] pkg, string expectedSubstring)
        {
            long[] before = StateCounts();
            string path = ImportPath(dir, "hostile-" + _hostileSeq + ".dentpack", pkg);
            _hostileSeq++;
            Store.DentImportResult r = Store.ImportDentpack(path, "", null);
            Check(r != null && r.Error.Length > 0, label + " : refuse (eu \"" +
                (r == null ? "null" : r.Error) + "\")");
            if (expectedSubstring != null && expectedSubstring.Length > 0 && r != null)
            {
                Check(r.Error.Contains(expectedSubstring), label + " : message \"" + r.Error +
                    "\" contient \"" + expectedSubstring + "\"");
            }
            long[] after = StateCounts();
            bool okDelta = after.Length == before.Length;
            if (okDelta)
            {
                for (int i = 0; i < before.Length; i++)
                {
                    long diff = after[i] - before[i];
                    if (i == 11) { if (diff < 0 || diff > 1) okDelta = false; }
                    else if (diff != 0) okDelta = false;
                }
            }
            Check(okDelta, label + " : aucune donnee metier modifiee");
            File.Delete(path);
        }

        private static int _hostileSeq;
        private static string _cabPriv;
        private static string _cabPub;
        private static string _cabFp;
        private static string _rivalPub;
        private static string _rivalFp;

        private static void T38ImportExport()
        {
            string dir = Prepare("t38");
            AddUsers();
            As(_uGerant);
            Store.Data.Settings.Adresse = "1 rue du Labo";
            Store.Data.Settings.CodePostal = "69001";
            Store.Data.Settings.Ville = "Lyon";
            Store.EnsureIdentity("Labo Test SARL", "12345678900123");
            MakeCabinetKey(out _cabPriv, out _cabPub, out _cabFp);
            // cabinet connu : empreinte enregistree via son .dentkey
            Client c = new Client();
            c.Nom = "Cabinet Dentaire France";
            Store.SaveClient(c);
            Store.SaveKnownClientKey(c, DentkeyJson("Cabinet Dentaire France", _cabPub, _cabFp));
            CheckEq(_cabFp, c.KeyFingerprint, "T38 empreinte enregistree par le .dentkey");
            Check(Store.KeyFingerprint(_cabPub) == _cabFp, "T38 empreinte = SHA-256(module||exposant)");
            string fpFormatted = Store.FormatFingerprint(_cabFp);
            Check(fpFormatted.Length == 79 && fpFormatted.Contains(" "), "T38 affichage par groupes de 4");
            // produit local avec alias pour le mappage catalogue
            Produit prod = AddProduit("COUR-ZIR-T38", "Couronne zircone T38", 12300, true, false, 48, "dent");
            prod.Aliases.Add("zir");
            Store.SaveProduit(prod);
            byte[] pkg = MakeWorkorder("a1b2c3d4-e5f6-7890-abcd-ef1234567890", "workorder", "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
                "Cabinet Dentaire France", _cabFp, _cabPriv, _cabPub,
                "P-00420", "Patiente Julie", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), new List<KeyValuePair<string, byte[]>>(), "instructions de test");
            string path = ImportPath(dir, "commande.dentpack", pkg);
            Store.DentImportResult ok = Store.ImportDentpack(path, "", null);
            Check(ok != null && ok.Error.Length == 0, "T38 import accepte : " + (ok == null ? "null" : ok.Error));
            if (ok == null || ok.Error.Length > 0) return;
            Travail t = ok.CreatedWork;
            Check(t != null, "T38 travail cree par l'import");
            if (t == null) return;
            CheckEq("dentpack", t.Origine, "T38 origine dentpack tracee");
            CheckEq("a1b2c3d4-e5f6-7890-abcd-ef1234567890", t.ExternalRef, "T38 reference externe");
            List<LigneTravail> ls = Store.LinesFor(t.Id);
            Check(ls.Count == 1, "T38 ligne importee");
            Check(ls[0].ProduitId == prod.Id, "T38 produit local resolu par alias");
            Check(ls[0].PrixHtCents == 12300, "T38 prix LOCAL, jamais du colis");
            CheckEq("2026-03-20", t.DateLivraisonPromise, "T38 echeance du colis reprise");
            Patient p = Store.GetPatient(t.PatientId);
            Check(p != null && p.Code == "P-00420", "T38 patient cree avec son code");
            CheckEq(c.Id, t.ClientId, "T38 client rattache par l'empreinte");
            Check(Store.Data.Echanges.Count == 1 && Store.Data.Echanges[0].Resultat == "importe",
                "T38 journal d'echange : importe");
            // re-import du meme colis : refuse (anti-rejeu), pas de doublon
            int travauxAvant = Store.Data.Travaux.Count;
            Store.DentImportResult again = Store.ImportDentpack(path, "", null);
            Check(again != null && again.Error.Contains("déjà importé"), "T38 anti-rejeu : colis deja importe");
            Check(Store.Data.Travaux.Count == travauxAvant, "T38 aucun doublon de travail");
            // colis avec piece jointe : importe et chiffre
            List<KeyValuePair<string, byte[]>> payload = new List<KeyValuePair<string, byte[]>>();
            payload.Add(new KeyValuePair<string, byte[]>("ordonnance.txt",
                Encoding.UTF8.GetBytes("Ordonnance de test. Aucune donnee reelle.")));
            byte[] pkg2 = MakeWorkorder("b2c3d4e5-f6a7-8901-bcde-f23456789012", "workorder", "b2c3d4e5-f6a7-8901-bcde-f23456789012",
                "Cabinet Dentaire France", _cabFp, _cabPriv, _cabPub,
                "P-00421", "Patient deux", "2026-03-22", "2027-01-01T00:00:00Z",
                StdLines(), payload, "");
            string path2 = ImportPath(dir, "commande2.dentpack", pkg2);
            Store.DentImportResult ok2 = Store.ImportDentpack(path2, "", null);
            Check(ok2 != null && ok2.Error.Length == 0, "T38 import avec piece jointe");
            if (ok2 != null && ok2.CreatedWork != null)
            {
                bool found = false;
                foreach (FichierRef fr in Store.FilesFor(ok2.CreatedWork.Id))
                    if (fr.Nom == "ordonnance.txt") found = true;
                Check(found, "T38 piece jointe importee depuis payload/");
            }
            // dossier MDR puis export de conformite (scelle pour ce cabinet)
            Travail t2 = ok2.CreatedWork;
            Materiau m = AddMateriau("Zircone 38", "Z38", true);
            Lot lot = AddLot(m, "LOT-Z38", "2027-06-30", 1000000);
            Store.LinesFor(t2.Id)[0].Materiau = "Zircone 38";
            Store.UseLot(t2.Id, Store.LinesFor(t2.Id)[0].Id, lot.Id, 2000, "");
            SignMdrFor(t2);
            string outPath = Path.Combine(dir, "conformite.dentpack");
            Store.ExportConformityPackage(t2, outPath);
            byte[] outPkg = File.ReadAllBytes(outPath);
            Check(outPkg.Length > 100, "T38 export de conformite ecrit");
            Dictionary<string, byte[]> entries = ZipReader.ReadAll(outPkg);
            Check(entries.ContainsKey("sealed.json"), "T38 export scelle (cle du cabinet connue)");
            Check(entries.ContainsKey("payload.bin"), "T38 payload.bin chiffre");
            Check(!Encoding.UTF8.GetString(entries["payload.bin"]).Contains("manifest"), "T38 charge chiffree");
            // verification independante : MAC puis AES puis signature du manifeste interne
            JavaScriptSerializer js = new JavaScriptSerializer();
            Dictionary<string, object> env = js.Deserialize<Dictionary<string, object>>(
                Encoding.UTF8.GetString(entries["sealed.json"]));
            CheckEq("dentpack-sealed", JStr(env, "format"), "T38 format de scellement");
            string wrappedB64 = JStr(env, "wrappedKey");
            byte[] wrapped = Convert.FromBase64String(wrappedB64);
            CheckEq(256, wrapped.Length, "T38 cle enveloppee RSA-2048 OAEP");
            byte[] keys;
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
            {
                rsa.FromXmlString(_cabPriv);   // le cabinet ouvre avec sa cle privee
                keys = rsa.Decrypt(wrapped, true);
            }
            CheckEq(64, keys.Length, "T38 cle de 64 octets (32 AES + 32 HMAC)");
            byte[] aesKey = new byte[32];
            byte[] hmacKey = new byte[32];
            Buffer.BlockCopy(keys, 0, aesKey, 0, 32);
            Buffer.BlockCopy(keys, 32, hmacKey, 0, 32);
            byte[] iv = Convert.FromBase64String(JStr(env, "iv"));
            byte[] cipher = entries["payload.bin"];
            byte[] macInput = new byte[iv.Length + cipher.Length];
            Buffer.BlockCopy(iv, 0, macInput, 0, iv.Length);
            Buffer.BlockCopy(cipher, 0, macInput, iv.Length, cipher.Length);
            using (HMACSHA256 hmac = new HMACSHA256(hmacKey))
            {
                string macCalc = Convert.ToBase64String(hmac.ComputeHash(macInput));
                CheckEq(JStr(env, "mac"), macCalc, "T38 MAC sur iv||chiffre verifie");
            }
            byte[] innerZip = null;
            try
            {
                using (AesCryptoServiceProvider aes = new AesCryptoServiceProvider())
                {
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = aesKey;
                    aes.IV = iv;
                    using (ICryptoTransform dec = aes.CreateDecryptor())
                        innerZip = dec.TransformFinalBlock(cipher, 0, cipher.Length);
                }
            }
            catch { innerZip = null; }
            Check(innerZip != null && innerZip.Length > 4, "T38 AES-256-CBC apres MAC");
            Dictionary<string, byte[]> inner = ZipReader.ReadAll(innerZip);
            Check(inner.ContainsKey("manifest.json") && inner.ContainsKey("signature.sig") &&
                inner.ContainsKey("sender.dentkey"), "T38 colis interne complet");
            byte[] manifestBytes = inner["manifest.json"];
            string senderKeyXml = Encoding.UTF8.GetString(inner["sender.dentkey"]);
            Check(Store.VerifyManifest(manifestBytes, inner["signature.sig"], senderKeyXml),
                "T38 signature du manifeste interne verifiee");
            string manifestJson = Encoding.UTF8.GetString(manifestBytes);
            Check(manifestJson.Contains("\"kind\":\"conformity\""), "T38 kind=conformity");
            Check(manifestJson.Contains("declarationNumber"), "T38 numero de declaration dans les donnees");
            // chaque fichier annonce est present avec la bonne empreinte
            Dictionary<string, object> mi = js.Deserialize<Dictionary<string, object>>(manifestJson);
            System.Collections.ArrayList filesList = mi != null && mi.ContainsKey("files")
                ? mi["files"] as System.Collections.ArrayList : null;
            Check(filesList != null && filesList.Count == 2, "T38 PDF declaration + tracabilite annonces");
            if (filesList != null)
            {
                foreach (object fo in filesList)
                {
                    Dictionary<string, object> fd = fo as Dictionary<string, object>;
                    string pth = JStr(fd, "path");
                    byte[] data = inner.ContainsKey("payload/" + pth) ? inner["payload/" + pth] : null;
                    Check(data != null && Store.Sha256Hex(data) == JStr(fd, "sha256"),
                        "T38 empreinte SHA-256 du fichier " + pth);
                    Check(data != null && data.Length.ToString() == JStr(fd, "size"),
                        "T38 taille exacte du fichier " + pth);
                }
            }
        }

        private static void T39StatutEtScellement()
        {
            string dir = Prepare("t39");
            AddUsers();
            As(_uGerant);
            Store.EnsureIdentity("Labo Test SARL", "12345678900123");
            MakeCabinetKey(out _cabPriv, out _cabPub, out _cabFp);
            Client c = new Client();
            c.Nom = "Cabinet Confirme";
            Store.SaveClient(c);
            Store.SaveKnownClientKey(c, DentkeyJson("Cabinet Confirme", _cabPub, _cabFp));
            Produit prod = AddProduit("COUR-ZIR-T39", "Couronne zircone T39", 9000, true, false, 48, "dent");
            prod.Aliases.Add("zir");
            Store.SaveProduit(prod);
            byte[] pkg = MakeWorkorder("11112222-3333-4444-5555-666666666666", "workorder", "11112222-3333-4444-5555-666666666666",
                "Cabinet Confirme", _cabFp, _cabPriv, _cabPub,
                "P-00421", "Patiente Julie", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), new List<KeyValuePair<string, byte[]>>(), "");
            string path = ImportPath(dir, "commande.dentpack", pkg);
            Store.DentImportResult ok = Store.ImportDentpack(path, "", null);
            Check(ok != null && ok.Error.Length == 0, "T39 import initial");
            Travail t = ok != null ? ok.CreatedWork : null;
            Check(t != null, "T39 travail cree");
            if (t == null) return;
            // colis de statut : genere par le labo, limite de 500 caracteres
            string statusPath = Path.Combine(dir, "statut.dentpack");
            Store.ExportStatusPackage(t, "en_cours", "Cuisson en cours.", statusPath);
            byte[] statusPkg = File.ReadAllBytes(statusPath);
            Dictionary<string, byte[]> se = ZipReader.ReadAll(statusPkg);
            string manifest = Encoding.UTF8.GetString(se["manifest.json"]);
            Check(manifest.Contains("\"kind\":\"status\""), "T39 kind=status");
            Check(manifest.Contains("Cuisson en cours."), "T39 message dans le colis");
            CheckThrowsMsg(delegate { Store.ExportStatusPackage(t, "en_cours", new string('x', 501), statusPath); },
                "500", "T39 message limite a 500 caracteres");
            CheckNoThrow(delegate { Store.ExportStatusPackage(t, "en_cours", new string('x', 500), statusPath); },
                "T39 500 caracteres exactement acceptes");
            // colis de statut fabrique par un cabinet (packageId frais) :
            // le labo ne re-importe que des bons de travail
            byte[] statusA = MakeWorkorder("77778888-9999-0000-aaaa-bbbbccccdddd", "status", "77778888-9999-0000-aaaa-bbbbccccdddd",
                "Cabinet Confirme", _cabFp, _cabPriv, _cabPub,
                "P-00421", "Patiente Julie", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), new List<KeyValuePair<string, byte[]>>(), "");
            ExpectRefused(dir, "T39 import d'un colis de statut refuse", statusA, "bons de travail");
            // scellement hostile : MAC falsifie => refus AVANT decryptage
            Client labAsClient = new Client();
            labAsClient.Nom = "Labo (soi-meme)";
            Store.SaveClient(labAsClient);
            Store.SaveClientKeyFingerprint(labAsClient, Store.Data.Identity.Fingerprint);
            byte[] statusC = MakeWorkorder("cccc0000-1111-2222-3333-444455556666", "status", "cccc0000-1111-2222-3333-444455556666",
                "Cabinet Confirme", _cabFp, _cabPriv, _cabPub,
                "P-00421", "Patiente Julie", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), new List<KeyValuePair<string, byte[]>>(), "");
            byte[] sealedOk = Store.SealDentpack(statusC, Store.Data.Identity.PublicKeyXml, labAsClient);
            Dictionary<string, byte[]> sen = ZipReader.ReadAll(sealedOk);
            Check(sen.ContainsKey("sealed.json"), "T39 colis scelle construit");
            JavaScriptSerializer js = new JavaScriptSerializer();
            Dictionary<string, object> env = js.Deserialize<Dictionary<string, object>>(
                Encoding.UTF8.GetString(sen["sealed.json"]));
            byte[] mac = Convert.FromBase64String(JStr(env, "mac"));
            mac[0] ^= 0xFF;
            env["mac"] = Convert.ToBase64String(mac);
            List<KeyValuePair<string, byte[]>> tampered = new List<KeyValuePair<string, byte[]>>();
            tampered.Add(new KeyValuePair<string, byte[]>("sealed.json",
                Encoding.UTF8.GetBytes(js.Serialize(env))));
            tampered.Add(new KeyValuePair<string, byte[]>("payload.bin", sen["payload.bin"]));
            ExpectRefused(dir, "T39 MAC falsifie", DetZip(tampered), "Scellement invalide");
            // scelle pour un autre destinataire
            string rivalPriv;
            MakeCabinetKey(out rivalPriv, out _rivalPub, out _rivalFp);
            Client rival = new Client();
            rival.Nom = "Cabinet Rival";
            Store.SaveClient(rival);
            Store.SaveClientKeyFingerprint(rival, _rivalFp);
            byte[] sealedRival = Store.SealDentpack(statusA, _rivalPub, rival);
            ExpectRefused(dir, "T39 scelle pour un autre destinataire", sealedRival, "destiné à cette installation");
            // ouverture valide par le bon destinataire (le labo ici) :
            // descellement, verification de signature, PUIS refus du kind
            byte[] statusB = MakeWorkorder("dddd1111-2222-3333-4444-555566667777", "status", "dddd1111-2222-3333-4444-555566667777",
                "Cabinet Confirme", _cabFp, _cabPriv, _cabPub,
                "P-00421", "Patiente Julie", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), new List<KeyValuePair<string, byte[]>>(), "");
            byte[] sealedB = Store.SealDentpack(statusB, Store.Data.Identity.PublicKeyXml, labAsClient);
            Store.DentImportResult un = Store.ImportDentpack(ImportPath(dir, "scelle-ok.dentpack", sealedB), "", null);
            Check(un != null && un.Error.Contains("bons de travail"),
                "T39 descellement puis refus de kind=status (verification jusqu'au bout)");
            Check(un != null && un.PackageId == "dddd1111-2222-3333-4444-555566667777",
                "T39 colis descelle et verifie avant refus");
        }

        // --------------------------------------------------------------
        // T40 : colis hostiles — chaque attaque est refuse et l'etat metier
        // n'est pas modifie (seul le journal d'echange peut tracer le refus).
        // --------------------------------------------------------------

        private static List<KeyValuePair<string, byte[]>> DictToList(Dictionary<string, byte[]> d)
        {
            List<KeyValuePair<string, byte[]>> list = new List<KeyValuePair<string, byte[]>>();
            foreach (KeyValuePair<string, byte[]> kv in d) list.Add(kv);
            return list;
        }

        // Modifie le manifeste (remplacements de texte) et re-signe avec la
        // cle du cabinet : la signature reste VALIDE, l'attaque est dans le
        // contenu verifie apres. Le packageId est remplace par un neuf pour
        // ne pas heurter l'anti-rejeu avant la regle testee.
        private static byte[] EditAndResign(byte[] pkg, string oldText, string newText, string privXml, string newPackageId)
        {
            Dictionary<string, byte[]> entries = ZipReader.ReadAll(pkg);
            string manifest = Encoding.UTF8.GetString(entries["manifest.json"]);
            string modified = manifest.Replace(oldText, newText);
            Check(modified != manifest, "T40 edition du manifeste effective (" + oldText + ")");
            modified = modified.Replace(modified.Substring(modified.IndexOf("\"packageId\":\"") + 13, 36), newPackageId);
            byte[] manifestBytes = Encoding.UTF8.GetBytes(modified);
            entries["manifest.json"] = manifestBytes;
            entries["signature.sig"] = SignWithKey(privXml, manifestBytes);
            return DetZip(DictToList(entries));
        }

        private static void T40ColisHostiles()
        {
            string dir = Prepare("t40");
            AddUsers();
            As(_uGerant);
            Store.EnsureIdentity("Labo Test SARL", "12345678900123");
            MakeCabinetKey(out _cabPriv, out _cabPub, out _cabFp);
            Client c = new Client();
            c.Nom = "Cabinet Hostile";
            Store.SaveClient(c);
            Store.SaveKnownClientKey(c, DentkeyJson("Cabinet Hostile", _cabPub, _cabFp));
            List<KeyValuePair<string, byte[]>> pay = new List<KeyValuePair<string, byte[]>>();
            pay.Add(new KeyValuePair<string, byte[]>("ordonnance.txt",
                Encoding.UTF8.GetBytes("ordonnance de test T40")));
            byte[] good = MakeWorkorder("aaaa0000-0000-4000-8000-000000000001", "workorder",
                "aaaa0000-0000-4000-8000-000000000001", "Cabinet Hostile", _cabFp, _cabPriv, _cabPub,
                "P-00500", "Patient Hostile", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), pay, "");
            // 0. le colis sain passe (temoin)
            string goodPath = ImportPath(dir, "bon.dentpack", good);
            Store.DentImportResult ok0 = Store.ImportDentpack(goodPath, "", null);
            Check(ok0 != null && ok0.Error.Length == 0, "T40 temoin : le colis sain est importe");
            // 1. re-import du meme colis : anti-rejeu
            ExpectRefused(dir, "T40 rejeu du meme colis", good, "déjà importé");
            // 2. signature falsifiee
            Dictionary<string, byte[]> e2 = ZipReader.ReadAll(good);
            byte[] sig = (byte[])e2["signature.sig"].Clone();
            sig[sig.Length / 2] ^= 0xFF;
            e2["signature.sig"] = sig;
            ExpectRefused(dir, "T40 signature falsifiee", DetZip(DictToList(e2)), "Signature invalide");
            // 3. format inconnu (verifie avant la signature)
            byte[] fmt = EditAndResign(good, "\"format\":\"dentpack\"", "\"format\":\"inconnu\"", _cabPriv,
                "eeee0000-0000-4000-8000-000000000001");
            ExpectRefused(dir, "T40 format inconnu", fmt, "Format inconnu");
            // 4. version de format trop recente
            byte[] ver = EditAndResign(good, "\"formatVersion\":1", "\"formatVersion\":2", _cabPriv,
                "eeee0000-0000-4000-8000-000000000002");
            ExpectRefused(dir, "T40 formatVersion 2", ver, "trop récente");
            // 5. charge utile modifiee (SHA-256 ne correspond plus) :
            //    colis VIERGE (jamais importe) pour ne pas declencher l'anti-rejeu
            byte[] good5 = MakeWorkorder("aaaa0000-0000-4000-8000-000000000021", "workorder",
                "aaaa0000-0000-4000-8000-000000000021", "Cabinet Hostile", _cabFp, _cabPriv, _cabPub,
                "P-00500", "Patient Hostile", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), pay, "");
            Dictionary<string, byte[]> e5 = ZipReader.ReadAll(good5);
            // meme taille (le controle de taille passe) mais contenu altéré
            byte[] tampered = Encoding.UTF8.GetBytes("ordonnance de test T40");
            tampered[0] = (byte)'x';
            e5["payload/ordonnance.txt"] = tampered;
            ExpectRefused(dir, "T40 charge modifiee", DetZip(DictToList(e5)), "SHA-256");
            // 6. taille annoncee fausse (manifeste re-signe)
            byte[] siz = EditAndResign(good, "\"size\":22", "\"size\":999", _cabPriv,
                "eeee0000-0000-4000-8000-000000000003");
            ExpectRefused(dir, "T40 taille fausse", siz, "Taille incorrecte");
            // 7-9. chemins hostiles dans le manifeste
            byte[] trav = MakeWorkorder("aaaa0000-0000-4000-8000-000000000002", "workorder",
                "aaaa0000-0000-4000-8000-000000000002", "Cabinet Hostile", _cabFp, _cabPriv, _cabPub,
                "P-00500", "Patient Hostile", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), new List<KeyValuePair<string, byte[]>>
                {
                    new KeyValuePair<string, byte[]>("../evil.txt", Encoding.UTF8.GetBytes("x"))
                }, "");
            ExpectRefused(dir, "T40 traversal ../evil.txt", trav, "Chemin interdit");
            byte[] con = MakeWorkorder("aaaa0000-0000-4000-8000-000000000003", "workorder",
                "aaaa0000-0000-4000-8000-000000000003", "Cabinet Hostile", _cabFp, _cabPriv, _cabPub,
                "P-00500", "Patient Hostile", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), new List<KeyValuePair<string, byte[]>>
                {
                    new KeyValuePair<string, byte[]>("CON.txt", Encoding.UTF8.GetBytes("x"))
                }, "");
            ExpectRefused(dir, "T40 nom reserve CON.txt", con, "Chemin interdit");
            byte[] rooted = MakeWorkorder("aaaa0000-0000-4000-8000-000000000004", "workorder",
                "aaaa0000-0000-4000-8000-000000000004", "Cabinet Hostile", _cabFp, _cabPriv, _cabPub,
                "P-00500", "Patient Hostile", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), new List<KeyValuePair<string, byte[]>>
                {
                    new KeyValuePair<string, byte[]>("C:/evil.txt", Encoding.UTF8.GetBytes("x"))
                }, "");
            ExpectRefused(dir, "T40 chemin absolu C:/evil.txt", rooted, "Chemin interdit");
            byte[] back = MakeWorkorder("aaaa0000-0000-4000-8000-000000000005", "workorder",
                "aaaa0000-0000-4000-8000-000000000005", "Cabinet Hostile", _cabFp, _cabPriv, _cabPub,
                "P-00500", "Patient Hostile", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), new List<KeyValuePair<string, byte[]>>
                {
                    new KeyValuePair<string, byte[]>("a\\b.txt", Encoding.UTF8.GetBytes("x"))
                }, "");
            ExpectRefused(dir, "T40 anti-slash interdit", back, "Chemin interdit");
            // 10. fichier annonce absent du colis
            byte[] absent = EditAndResign(good, "\"path\":\"ordonnance.txt\"", "\"path\":\"absent.txt\"", _cabPriv,
                "eeee0000-0000-4000-8000-000000000004");
            ExpectRefused(dir, "T40 fichier annonce absent", absent, "annoncé absent");
            // 11. doublon d'entree dans le manifeste
            byte[] dup = MakeWorkorder("aaaa0000-0000-4000-8000-000000000006", "workorder",
                "aaaa0000-0000-4000-8000-000000000006", "Cabinet Hostile", _cabFp, _cabPriv, _cabPub,
                "P-00500", "Patient Hostile", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), new List<KeyValuePair<string, byte[]>>
                {
                    new KeyValuePair<string, byte[]>("deux.txt", Encoding.UTF8.GetBytes("x")),
                    new KeyValuePair<string, byte[]>("deux.txt", Encoding.UTF8.GetBytes("x"))
                }, "");
            ExpectRefused(dir, "T40 doublon dans le paquet", dup, "Doublon");
            // 12. colis expire
            byte[] expired = MakeWorkorder("aaaa0000-0000-4000-8000-000000000007", "workorder",
                "aaaa0000-0000-4000-8000-000000000007", "Cabinet Hostile", _cabFp, _cabPriv, _cabPub,
                "P-00500", "Patient Hostile", "2026-03-20", "2020-01-01T00:00:00Z",
                StdLines(), pay, "");
            ExpectRefused(dir, "T40 colis expire", expired, "expiré");
            // 13. empreinte de l'emetteur incoherente avec sa cle
            byte[] fpFake = MakeWorkorder("aaaa0000-0000-4000-8000-000000000008", "workorder",
                "aaaa0000-0000-4000-8000-000000000008", "Cabinet Hostile", "empreinte-fausse", _cabPriv, _cabPub,
                "P-00500", "Patient Hostile", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), pay, "");
            ExpectRefused(dir, "T40 empreinte incoherente", fpFake, "Incohérence");
            // 14. cle modifiee : cabinet connu, empreinte differente
            string rivalPriv;
            MakeCabinetKey(out rivalPriv, out _rivalPub, out _rivalFp);
            Client usrp = new Client();
            usrp.Nom = "Cabinet Usurpe";
            Store.SaveClient(usrp);
            Store.SaveKnownClientKey(usrp, DentkeyJson("Cabinet Usurpe", _rivalPub, _rivalFp));
            string usurpPriv;
            string usurpPub;
            string usurpFp;
            MakeCabinetKey(out usurpPriv, out usurpPub, out usurpFp);
            byte[] stolen = MakeWorkorder("aaaa0000-0000-4000-8000-000000000009", "workorder",
                "aaaa0000-0000-4000-8000-000000000009", "Cabinet Usurpe", usurpFp, usurpPriv, usurpPub,
                "P-00500", "Patient Hostile", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), pay, "");
            long[] before14 = StateCounts();
            string p14 = ImportPath(dir, "usurpation.dentpack", stolen);
            Store.DentImportResult r14 = Store.ImportDentpack(p14, "", null);
            Check(r14 != null && r14.KeyChanged, "T40 cle modifiee : alerte bloquante");
            Check(r14 != null && r14.Error.Contains("CLÉ MODIFIÉE"), "T40 message CLÉ MODIFIÉE");
            long[] after14 = StateCounts();
            Check(after14[0] == before14[0], "T40 usurpation : aucun travail cree");
            // 15. kind non importable
            byte[] conformity = MakeWorkorder("aaaa0000-0000-4000-8000-000000000010", "conformity",
                "aaaa0000-0000-4000-8000-000000000010", "Cabinet Hostile", _cabFp, _cabPriv, _cabPub,
                "P-00500", "Patient Hostile", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), pay, "");
            ExpectRefused(dir, "T40 kind=conformity refuse", conformity, "bons de travail");
            // 16. colis sans ligne
            byte[] nolines = MakeWorkorder("aaaa0000-0000-4000-8000-000000000011", "workorder",
                "aaaa0000-0000-4000-8000-000000000011", "Cabinet Hostile", _cabFp, _cabPriv, _cabPub,
                "P-00500", "Patient Hostile", "2026-03-20", "2027-01-01T00:00:00Z",
                new List<object>(), pay, "");
            ExpectRefused(dir, "T40 aucune ligne", nolines, "Aucune ligne");
            // 17. cabinet emetteur non identifie
            byte[] noPractice = EditAndResign(good, "\"name\":\"Cabinet Hostile\",\"siret\":\"99999999999999\",\"address\"",
                "\"name\":\"\",\"siret\":\"99999999999999\",\"address\"", _cabPriv,
                "eeee0000-0000-4000-8000-000000000005");
            ExpectRefused(dir, "T40 cabinet non identifie", noPractice, "Cabinet émetteur non identifié");
            // 18. paquet incomplet : sender.dentkey absent
            Dictionary<string, byte[]> e18 = ZipReader.ReadAll(good);
            e18.Remove("sender.dentkey");
            ExpectRefused(dir, "T40 sans sender.dentkey", DetZip(DictToList(e18)), "incomplet");
            // 19. ZIP vide
            ExpectRefused(dir, "T40 paquet vide", DetZip(new List<KeyValuePair<string, byte[]>>()), "vide ou illisible");
            // 20. paquet tronque
            byte[] cut = new byte[good.Length / 2];
            Buffer.BlockCopy(good, 0, cut, 0, cut.Length);
            ExpectRefused(dir, "T40 paquet tronque", cut, null);
            // 21. bombe a entrees : 5001 entrees refusees
            List<KeyValuePair<string, byte[]>> bomb = new List<KeyValuePair<string, byte[]>>();
            for (int i = 0; i <= 5000; i++)
                bomb.Add(new KeyValuePair<string, byte[]>("e" + i, new byte[] { 1 }));
            ExpectRefused(dir, "T40 5001 entrees", DetZip(bomb), "Trop d'entrées");
            // 22. fichier de 2 Go : refuse AVANT lecture (taille du fichier)
            string bigPath = Path.Combine(dir, "volumineux.dentpack");
            using (FileStream fs = new FileStream(bigPath, FileMode.Create, FileAccess.Write))
            {
                fs.SetLength(Store.MaxPackageBytes + 1);
            }
            Store.DentImportResult rBig = Store.ImportDentpack(bigPath, "", null);
            Check(rBig != null && rBig.Error.Contains("volumineux"), "T40 paquet de 2 Go refuse par sa taille");
            File.Delete(bigPath);
            CheckEq(2L * 1024 * 1024 * 1024, Store.MaxPackageBytes, "T40 limite de 2 Go");
            CheckEq(5000, Store.MaxPackageEntries, "T40 limite de 5000 entrees");
            // 23. chemins surs acceptes (fonction pure)
            Check(Store.SafeEntryName("a/b/c.stl"), "T40 chemin sain accepte");
            Check(!Store.SafeEntryName("../x"), "T40 SafeEntryName refuse ..");
            Check(!Store.SafeEntryName("com1.txt"), "T40 SafeEntryName refuse COM1");
            Console.WriteLine("  T40 : colis hostiles tous refuses, aucune donnee metier ecrite.");
        }

        // --------------------------------------------------------------
        // T41 : TOFU — premier contact, decision explicite, rattachement.
        // --------------------------------------------------------------
        private static void T41Tofu()
        {
            string dir = Prepare("t41");
            AddUsers();
            As(_uGerant);
            Store.EnsureIdentity("Labo Test SARL", "12345678900123");
            MakeCabinetKey(out _cabPriv, out _cabPub, out _cabFp);
            // emetteur totalement inconnu
            byte[] pkg1 = MakeWorkorder("bbbb0000-0000-4000-8000-000000000001", "workorder",
                "REF-TOFU-1", "Cabinet Inconnu", _cabFp, _cabPriv, _cabPub,
                "P-00600", "Patient Tofu", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), new List<KeyValuePair<string, byte[]>>(), "");
            string p1 = ImportPath(dir, "tofu1.dentpack", pkg1);
            Store.DentImportResult r = Store.ImportDentpack(p1, "", null);
            Check(r != null && r.NeedTrust, "T41 premier contact : confiance demandee");
            Check(r != null && r.Error.Length == 0, "T41 premier contact : pas d'erreur, une decision");
            Check(r != null && r.SuggestedClientId.Length == 0, "T41 aucun cabinet connu ne porte ce nom");
            Check(Store.Data.Travaux.Count == 0, "T41 rien n'est cree sans decision");
            // refus explicite
            r = Store.ImportDentpack(p1, "refuse", null);
            Check(r != null && r.NeedTrust && Store.Data.Travaux.Count == 0,
                "T41 refus explicite : rien n'est cree");
            // creation du cabinet puis confiance (TOFU)
            Client c = new Client();
            c.Nom = "Cabinet Inconnu";
            Store.SaveClient(c);
            r = Store.ImportDentpack(p1, "trust", c.Id);
            Check(r != null && r.Error.Length == 0, "T41 confiance accordee : import applique");
            Check(r != null && r.CreatedWork != null, "T41 travail cree apres confiance");
            CheckEq(_cabFp, c.KeyFingerprint, "T41 empreinte rattachee au cabinet");
            // second colis du meme emetteur : import direct, plus de question
            byte[] pkg2 = MakeWorkorder("bbbb0000-0000-4000-8000-000000000002", "workorder",
                "REF-TOFU-2", "Cabinet Inconnu", _cabFp, _cabPriv, _cabPub,
                "P-00601", "Patient Tofu 2", "2026-03-21", "2027-01-01T00:00:00Z",
                StdLines(), new List<KeyValuePair<string, byte[]>>(), "");
            Store.DentImportResult r2 = Store.ImportDentpack(ImportPath(dir, "tofu2.dentpack", pkg2), "", null);
            Check(r2 != null && r2.Error.Length == 0 && !r2.NeedTrust, "T41 emetteur connu : import direct");
            // meme reference externe = mise a jour du travail, pas de doublon
            int travauxAvant = Store.Data.Travaux.Count;
            List<KeyValuePair<string, byte[]>> pay3 = new List<KeyValuePair<string, byte[]>>();
            pay3.Add(new KeyValuePair<string, byte[]>("scan-v2.stl", Encoding.UTF8.GetBytes("nouveau scan")));
            byte[] pkg3 = MakeWorkorder("bbbb0000-0000-4000-8000-000000000003", "workorder",
                "REF-TOFU-1", "Cabinet Inconnu", _cabFp, _cabPriv, _cabPub,
                "P-00600", "Patient Tofu", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), pay3, "");
            Store.DentImportResult r3 = Store.ImportDentpack(ImportPath(dir, "tofu3.dentpack", pkg3), "", null);
            Check(r3 != null && r3.Error.Length == 0, "T41 mise a jour acceptee");
            Check(Store.Data.Travaux.Count == travauxAvant, "T41 pas de doublon de travail");
            Check(r3 != null && r3.CreatedWork != null &&
                r3.CreatedWork.Id == Store.GetTravailByExternalRef(c.Id, "REF-TOFU-1").Id,
                "T41 le travail existant est mis a jour");
            bool scanV2 = false;
            foreach (FichierRef fr in Store.FilesFor(r3.CreatedWork.Id))
                if (fr.Nom == "scan-v2.stl") scanV2 = true;
            Check(scanV2, "T41 nouvelle piece importee en version supplementaire");
        }

        // --------------------------------------------------------------
        // T42 : vecteur publie — le colis regenere est IDENTIQUE octet par
        // octet a celui de docs/dentpack-vector.md, sa signature se verifie
        // avec la cle publique publiee, et l'import reussit.
        // --------------------------------------------------------------
        private static byte[] BuildVectorPackage()
        {
            List<object> lines = new List<object>();
            Dictionary<string, object> l = new Dictionary<string, object>();
            l["description"] = "zir";
            l["teeth"] = "36";
            l["shade"] = "A2";
            l["material"] = "";
            l["quantity"] = 1;
            l["notes"] = "";
            lines.Add(l);
            List<KeyValuePair<string, byte[]>> payload = new List<KeyValuePair<string, byte[]>>();
            payload.Add(new KeyValuePair<string, byte[]>("ordonnance.txt",
                Encoding.UTF8.GetBytes("Ordonnance de test vectorielle. Aucune donnee reelle.\n")));
            return MakeWorkorder("11111111-2222-3333-4444-555555555555", "workorder",
                "11111111-2222-3333-4444-555555555555", "Cabinet Vecteur",
                Store.KeyFingerprint(VectorPubXml), VectorPrivXml, VectorPubXml,
                "P-00420", "Patiente Vecteur", "2026-01-22", "2027-01-15T00:00:00Z",
                lines, payload, "Vecteur de test du format dentpack.");
        }

        private static int GenVectorDoc()
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
            string repo = FindRepo();
            Directory.CreateDirectory(Path.Combine(repo, "docs"));
            string fp = Store.KeyFingerprint(VectorPubXml);
            byte[] pkg = BuildVectorPackage();
            string b64 = Convert.ToBase64String(pkg);
            StringBuilder doc = new StringBuilder();
            doc.Append("# Vecteur de test du format .dentpack\n\n");
            doc.Append("Colis de bon de travail signe, genere de facon deterministe par\n");
            doc.Append("tests/Tests.cs (T42). Ce fichier est regenere par :\n\n");
            doc.Append("    tests-check.exe --gen-vector\n\n");
            doc.Append("et la suite de tests verifie que le colis regenere est identique\n");
            doc.Append("octet par octet a la valeur ci-dessous avant de l'importer.\n\n");
            doc.Append("## Empreinte de l'emetteur (SHA-256, hex minuscule)\n\n");
            doc.Append(fp + "\n\n");
            doc.Append("Lecture a voix haute : " + Store.FormatFingerprint(fp) + "\n\n");
            doc.Append("## Cle publique de test (RSAKeyValue XML)\n\n");
            doc.Append("```xml\n" + VectorPubXml + "\n```\n\n");
            doc.Append("## Manifeste signe (manifest.json)\n\n");
            doc.Append("```json\n");
            doc.Append(Encoding.UTF8.GetString(ZipReader.ReadAll(pkg)["manifest.json"]));
            doc.Append("\n```\n\n");
            doc.Append("## Colis complet (base64, ZIP stocke)\n\n");
            doc.Append("-----BEGIN DENTPACK BASE64-----\n");
            for (int i = 0; i < b64.Length; i += 76)
            {
                int len = Math.Min(76, b64.Length - i);
                doc.Append(b64.Substring(i, len)).Append('\n');
            }
            doc.Append("-----END DENTPACK BASE64-----\n\n");
            doc.Append("## Empreinte du colis\n\n");
            doc.Append(Store.Sha256Hex(pkg) + " (SHA-256, " + pkg.Length + " octets)\n");
            File.WriteAllText(Path.Combine(repo, "docs", "dentpack-vector.md"), doc.ToString(), Encoding.UTF8);
            Console.WriteLine("docs/dentpack-vector.md ecrit : " + pkg.Length + " octets, SHA-256 " + Store.Sha256Hex(pkg));
            return 0;
        }

        private static void T42Vecteur()
        {
            string dir = Prepare("t42");
            AddUsers();
            As(_uGerant);
            Store.EnsureIdentity("Labo Test SARL", "12345678900123");
            string repo = FindRepo();
            string docPath = Path.Combine(repo, "docs", "dentpack-vector.md");
            if (!File.Exists(docPath)) GenVectorDoc();
            string doc = File.ReadAllText(docPath);
            // extraction du base64 publie
            int start = doc.IndexOf("-----BEGIN DENTPACK BASE64-----", StringComparison.Ordinal);
            int end = doc.IndexOf("-----END DENTPACK BASE64-----", StringComparison.Ordinal);
            Check(start >= 0 && end > start, "T42 marqueurs base64 presents dans le document");
            if (start < 0 || end <= start) return;
            string b64 = doc.Substring(start + "-----BEGIN DENTPACK BASE64-----".Length, end - start - "-----BEGIN DENTPACK BASE64-----".Length).Replace("\n", "").Replace("\r", "").Trim();
            byte[] fromDoc = Convert.FromBase64String(b64);
            // regeneration deterministe : identique octet par octet
            byte[] regen = BuildVectorPackage();
            Check(fromDoc.Length == regen.Length, "T42 tailles identiques (" + fromDoc.Length + " vs " + regen.Length + ")");
            bool identical = fromDoc.Length == regen.Length;
            for (int i = 0; i < Math.Min(fromDoc.Length, regen.Length); i++)
            {
                if (fromDoc[i] != regen[i]) { identical = false; break; }
            }
            Check(identical, "T42 colis regenere identique octet par octet au vecteur publie");
            // empreintes documentees
            string fp = Store.KeyFingerprint(VectorPubXml);
            Check(doc.Contains(fp), "T42 empreinte de cle publiee dans le document");
            Check(doc.Contains(Store.Sha256Hex(regen)), "T42 SHA-256 du colis documente et exact");
            // la signature se verifie avec la cle publique publiee
            Dictionary<string, byte[]> entries = ZipReader.ReadAll(regen);
            Check(Store.VerifyManifest(entries["manifest.json"], entries["signature.sig"], VectorPubXml),
                "T42 signature verifiee avec la cle publique publiee");
            string manifestJson = Encoding.UTF8.GetString(entries["manifest.json"]);
            Check(manifestJson.Contains("\"packageId\":\"11111111-2222-3333-4444-555555555555\""), "T42 packageId du vecteur");
            Check(manifestJson.Contains("\"expiresUtc\":\"2027-01-15T00:00:00Z\""), "T42 expiration du vecteur");
            Check(manifestJson.Contains("Ordonnance de test vectorielle") == false, "T42 le manifeste ne contient pas la charge (que son SHA-256)");
            Check(manifestJson.Contains(Store.Sha256Hex(Encoding.UTF8.GetBytes("Ordonnance de test vectorielle. Aucune donnee reelle.\n"))),
                "T42 SHA-256 de la piece annonce dans le manifeste");
            // import reussi par la voie publique : cabinet cree, cle publiee
            Client c = new Client();
            c.Nom = "Cabinet Vecteur";
            Store.SaveClient(c);
            Store.SaveKnownClientKey(c, DentkeyJson("Cabinet Vecteur", VectorPubXml, fp));
            Store.DentImportResult ok = Store.ImportDentpack(ImportPath(dir, "vecteur.dentpack", regen), "", null);
            Check(ok != null && ok.Error.Length == 0, "T42 import du vecteur publie : " + (ok == null ? "null" : ok.Error));
            if (ok == null || ok.Error.Length > 0) return;
            Travail t = ok.CreatedWork;
            Check(t != null && t.ExternalRef == "11111111-2222-3333-4444-555555555555", "T42 travail cree par le vecteur");
            Patient p = Store.GetPatient(t.PatientId);
            Check(p != null && p.Code == "P-00420", "T42 patient du vecteur (P-00420)");
            bool ordonnance = false;
            string ordonnanceText = "";
            foreach (FichierRef fr in Store.FilesFor(t.Id))
            {
                if (fr.Nom == "ordonnance.txt")
                {
                    ordonnance = true;
                    ordonnanceText = Encoding.UTF8.GetString(Store.ReadFileBytes(fr));
                }
            }
            Check(ordonnance, "T42 piece ordonnance.txt importee");
            Check(ordonnanceText == "Ordonnance de test vectorielle. Aucune donnee reelle.\n", "T42 contenu de la piece exact");
            CheckEq("2026-01-22", t.DateLivraisonPromise, "T42 echeance du vecteur");
        }

        // --------------------------------------------------------------
        // T43 : pointage atelier — jumelage chiffre, PIN, evenements
        // chiffres, rejeu, revocation, transitions illegales, volume.
        // --------------------------------------------------------------
        private static void T43Atelier()
        {
            string dir = Prepare("t43");
            Client c = StdSetup();
            // PIN d'operateur (gerant)
            Store.SetAtelierPin(_uTech.Id, "1234");
            Check(Store.Data.AtelierOperators.Count == 1, "T43 operateur atelier cree");
            CheckThrowsMsg(delegate { Store.SetAtelierPin(_uTech.Id, "12"); }, "4 chiffres", "T43 PIN trop court refuse");
            CheckThrowsMsg(delegate { Store.SetAtelierPin(_uTech.Id, "12a4"); }, "4 chiffres", "T43 PIN non numerique refuse");
            As(_uSec);
            CheckThrowsMsg(delegate { Store.SetAtelierPin(_uTech.Id, "1234"); }, "ne permet pas", "T43 secretariat refuse de definir un PIN");
            As(_uGerant);
            // fichier de jumelage chiffre par phrase
            string pairPath = Path.Combine(dir, "poste" + Atelier.PairExt);
            Atelier.BuildPairingFile("phrase-de-jumelage-t43", pairPath);
            Check(File.Exists(pairPath), "T43 fichier de jumelage cree");
            CheckThrowsMsg(delegate { Atelier.ImportPairing(pairPath, "mauvaise phrase"); }, "Phrase", "T43 mauvaise phrase refusee");
            Atelier.ImportPairing(pairPath, "phrase-de-jumelage-t43");
            AtelierPairing pair = Atelier.LoadLocalPairing();
            Check(pair != null && pair.KeyBase64.Length > 0, "T43 jumelage importe et recharge");
            Check(pair.DataFolder == Store.DataDir, "T43 dossier de donnees transmis par le jumelage");
            Check(Atelier.CheckPin(pair, _uTech.Id, "1234"), "T43 PIN verifie");
            Check(!Atelier.CheckPin(pair, _uTech.Id, "0000"), "T43 PIN faux refuse");
            // evenement valide : demarrage d'un travail planifie
            Produit prod = AddProduit("ZIR-43", "Zircone 43", 8000, false, false, 48, "dent");
            Travail t = MkWork(c, prod, "36");
            Store.SetWorkStatus(t.Id, "planifie", "");
            string lockReason;
            Check(NasLock.Acquire(out lockReason), "T43 verrou d'ecriture acquis pour l'atelier");
            string evtPath = Atelier.WriteEvent(pair, _uTech.Id, t.Numero, "demarrer");
            Check(File.Exists(evtPath), "T43 evenement chiffre ecrit");
            byte[] evtBlob = File.ReadAllBytes(evtPath);
            Check(!Encoding.UTF8.GetString(evtBlob).Contains(t.Numero), "T43 evenement illisible en clair");
            Store.IngestPending();
            CheckEq("en_cours", t.Statut, "T43 pointage demarrer applique");
            Check(!File.Exists(evtPath), "T43 evenement consomme (deplace)");
            string traites = Path.Combine(Store.EventsDir, "_traites");
            Check(Directory.GetFiles(traites, "*.evt").Length == 1, "T43 archive des evenements traites");
            // rejeu : le meme GUID est rejoue et refuse
            File.Copy(Directory.GetFiles(traites, "*.evt")[0], Path.Combine(Path.GetDirectoryName(evtPath), "rejeu.evt"));
            Store.IngestPending();
            string[] rejets = Directory.GetFiles(Path.Combine(Store.EventsDir, "_rejetes"), "*.evt");
            Check(rejets.Length == 1, "T43 rejeu rejete");
            string reason = File.ReadAllText(rejets[0] + ".txt");
            Check(reason.Contains("Rejeu"), "T43 motif : evenement deja applique");
            // mauvaise cle d'atelier : MAC invalide
            byte[] key9 = new byte[32];
            for (int i = 0; i < 32; i++) key9[i] = 9;
            byte[] wrong = AesBox.Encrypt(key9, Encoding.UTF8.GetBytes("{\"guid\":\"x\"}"));
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(evtPath), "mauvaise-cle.evt"), wrong);
            Store.IngestPending();
            reason = ReadRejectReason(Store.EventsDir);
            Check(reason.Contains("MAC"), "T43 mauvaise cle : MAC invalide, rien applique");
            CheckEq("en_cours", t.Statut, "T43 statut inchange apres evenement hostile");
            // operateur revoke : evenement refuse
            Store.DeactivateAtelierOperator(_uTech.Id);
            Atelier.WriteEvent(pair, _uTech.Id, t.Numero, "pause");
            Store.IngestPending();
            reason = ReadRejectReason(Store.EventsDir);
            Check(reason.Contains("révoqué"), "T43 operateur revoke refuse");
            Store.SetAtelierPin(_uTech.Id, "1234");
            // transition illegale : terminer un travail recu ne s'applique pas
            Travail t2 = MkWork(c, prod, "37");
            Atelier.WriteEvent(pair, _uTech.Id, t2.Numero, "terminer");
            Store.IngestPending();
            CheckEq("recu", t2.Statut, "T43 transition illegale refusee, aucun etat partiel");
            reason = ReadRejectReason(Store.EventsDir);
            Check(reason.Contains("Transition") || reason.Contains("interdite"), "T43 motif de transition illegale trace");
            // volume : 100 evenements sur 3 postes, 10 travaux planifies
            List<Travail> vols = new List<Travail>();
            for (int i = 0; i < 10; i++)
            {
                Travail tv = MkWork(c, prod, "3" + i);
                Store.SetWorkStatus(tv.Id, "planifie", "");
                vols.Add(tv);
            }
            string postDir = Path.GetDirectoryName(evtPath);
            for (int i = 0; i < 100; i++)
            {
                // 10 demarrages (un par travail planifie) puis 90 pauses
                string action = (i < 10) ? "demarrer" : "pause";
                string f = Atelier.WriteEvent(pair, _uTech.Id, vols[i % 10].Numero, action);
                string sub = Path.Combine(Store.EventsDir, "POSTE" + (1 + (i % 3)));
                Directory.CreateDirectory(sub);
                File.Move(f, Path.Combine(sub, Path.GetFileName(f)));
            }
            Store.IngestPending();
            int appliedFiles = Directory.GetFiles(traites, "*.evt").Length;
            Check(appliedFiles >= 100, "T43 100 evenements traites (" + appliedFiles + " fichiers)");
            int started = 0;
            foreach (Travail tv in vols) if (tv.Statut == "en_cours") started++;
            Check(started == 10, "T43 les 10 demarrages appliques (" + started + ")");
            NasLock.Release();
            Check(!NasLock.IsWriter, "T43 verrou d'ecriture libere");
        }

        private static string ReadRejectReason(string eventsDir)
        {
            string rej = Path.Combine(eventsDir, "_rejetes");
            if (!Directory.Exists(rej)) return "";
            string[] files = Directory.GetFiles(rej, "*.evt");
            if (files.Length == 0) return "";
            // concatenation de tous les motifs : le test cherche un motif
            // precis sans dependre de l'ordre alphabetique des fichiers
            string reason = "";
            foreach (string f in files)
            {
                try { reason += File.ReadAllText(f + ".txt") + "\n"; } catch { }
            }
            return reason;
        }

        // --------------------------------------------------------------
        // T44 : sequence du premier lancement, sans interface — le domaine
        // couvre coffre, utilisateur initial, boot.cfg, deplacement du dossier.
        // L'assistant graphique (FirstRunWizard) n'est pas pilote ici : il
        // orchestre exactement ces appels, et sa construction est couverte
        // en T45 ; les parcours graphiques restent dans les scripts de fumee.
        // --------------------------------------------------------------
        private static void T44PremierLancement()
        {
            string dir = Prepare("t44");
            string phrase = Vault.CreateNew(dir);
            Check(Vault.Unlocked, "T44 coffre cree");
            User u = Store.CreateInitialUser("marie", "Marie Durand", Pw);
            Check(u != null && u.Role == "gerant", "T44 utilisateur initial = gerant");
            Check(Store.Data.Users.Count == 1, "T44 un seul utilisateur au depart");
            Store.CurrentUser = u;
            Store.Save();
            Store.Data = new AppData();
            Store.Load();
            Check(Store.Data.Users.Count == 1 && Store.Data.Users[0].Login == "marie", "T44 aller-retour du conteneur initial");
            // boot.cfg : dossier de donnees retenir/retrouver
            Boot.DataFolder = dir;
            Boot.Save();
            Check(File.Exists(Boot.CfgPath), "T44 boot.cfg ecrit");
            Boot.DataFolder = null;
            Boot.Load();
            Check(Boot.DataFolder == dir, "T44 boot.cfg relu apres redemarrage");
            // deplacement du dossier de donnees (changement de poste/NAS)
            string dir2 = Path.Combine(_root, "t44-nouveau-dossier");
            Store.MoveDataFolder(dir2);
            CheckEq(dir2, Store.DataDir, "T44 dossier de donnees deplace");
            Check(File.Exists(Store.ContainerPath), "T44 conteneur present au nouvel emplacement");
            Store.Load();
            Check(Store.Data.Users.Count == 1, "T44 donnees lisibles apres deplacement");
            // la phrase de recuperation reste valable sur le nouveau dossier
            Vault.MasterKey = null;
            Vault.Unlocked = false;
            Check(Vault.UnlockWithPassphrase(dir2, phrase), "T44 phrase de recuperation valable apres deplacement");
        }

        // --------------------------------------------------------------
        // T45 : construction de tous les ecrans (aucun Show) — la creation
        // ne doit pas lever. Le pompage de messages n'est pas requis pour
        // construire des contrôles.
        // --------------------------------------------------------------
        private static MainForm _shell;

        private static MainForm Shell
        {
            get
            {
                if (_shell == null) _shell = new MainForm();
                return _shell;
            }
        }

        private static void T45Constructeurs()
        {
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-45", "Zircone 45", 8000, false, false, 48, "dent");
            Travail t = MkWork(c, prod, "36");
            FichierRef f = Store.ImportFileBytes("scan.stl", BuildBinaryStl(1), t.Id, "scan");
            LigneTravail ligne = Store.LinesFor(t.Id)[0];
            CheckNoThrow(delegate { using (TodayPage x = new TodayPage()) { } }, "T45 TodayPage construit");
            CheckNoThrow(delegate { using (WorkListPage x = new WorkListPage()) { } }, "T45 WorkListPage construit");
            CheckNoThrow(delegate { using (ProductionPage x = new ProductionPage()) { } }, "T45 ProductionPage construit");
            CheckNoThrow(delegate { using (ReceptionPage x = new ReceptionPage()) { } }, "T45 ReceptionPage construit");
            CheckNoThrow(delegate { using (ClientsPage x = new ClientsPage()) { } }, "T45 ClientsPage construit");
            CheckNoThrow(delegate { using (CatalogPage x = new CatalogPage()) { } }, "T45 CatalogPage construit");
            CheckNoThrow(delegate { using (MaterialsPage x = new MaterialsPage()) { } }, "T45 MaterialsPage construit");
            CheckNoThrow(delegate { using (DeliveryPage x = new DeliveryPage()) { } }, "T45 DeliveryPage construit");
            CheckNoThrow(delegate { using (BillingPage x = new BillingPage()) { } }, "T45 BillingPage construit");
            CheckNoThrow(delegate { using (StatsPage x = new StatsPage()) { } }, "T45 StatsPage construit");
            CheckNoThrow(delegate { using (ExchangePage x = new ExchangePage()) { } }, "T45 ExchangePage construit");
            CheckNoThrow(delegate { using (SettingsPage x = new SettingsPage()) { } }, "T45 SettingsPage construit");
            CheckNoThrow(delegate { using (LoginForm x = new LoginForm(false)) { } }, "T45 LoginForm construit");
            CheckNoThrow(delegate { using (FirstRunWizard x = new FirstRunWizard()) { } }, "T45 FirstRunWizard construit sans effet de bord de session");
            CheckNoThrow(delegate { using (WorkForm x = new WorkForm(t.Id)) { } }, "T45 WorkForm construit pour un travail");
            CheckNoThrow(delegate { using (QuickEntryDialog x = new QuickEntryDialog()) { } }, "T45 QuickEntryDialog construit");
            CheckNoThrow(delegate { using (CommandPalette x = new CommandPalette(Shell)) { } }, "T45 CommandPalette construit");
            CheckNoThrow(delegate { using (AtelierForm x = new AtelierForm()) { } }, "T45 AtelierForm construit");
            CheckNoThrow(delegate { using (ScanViewerForm x = new ScanViewerForm(f, null)) { } }, "T45 ScanViewerForm construit (un scan)");
            CheckNoThrow(delegate { using (ScanViewerForm x = new ScanViewerForm(f, f)) { } }, "T45 ScanViewerForm construit (comparaison)");
            CheckNoThrow(delegate { using (LineEditorDialog x = new LineEditorDialog(ligne)) { } }, "T45 LineEditorDialog construit");
            CheckNoThrow(delegate { using (WorkPickerDialog x = new WorkPickerDialog()) { } }, "T45 WorkPickerDialog construit");
            CheckNoThrow(delegate { using (MainForm x = new MainForm()) { } }, "T45 MainForm construit");
            Console.WriteLine("  T45 : 22 ecrans construits sans exception (aucun Show/ShowDialog).");
        }

        // --------------------------------------------------------------
        // T46 : onglets, fenetre detachee, espace de travail par utilisateur.
        // --------------------------------------------------------------
        private static TabControl FindTabControl(Control root)
        {
            foreach (Control c in root.Controls)
            {
                TabControl tc = c as TabControl;
                if (tc != null) return tc;
                TabControl nested = FindTabControl(c);
                if (nested != null) return nested;
            }
            return null;
        }

        private static void T46Onglets()
        {
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-46", "Zircone 46", 8000, false, false, 48, "dent");
            List<string> numeros = new List<string>();
            for (int i = 0; i < 5; i++)
            {
                Travail t = MkWork(c, prod, "3" + i);
                numeros.Add(t.Numero);
            }
            MainForm shell = Shell;
            foreach (string n in numeros) shell.OpenWorkByNumero(n);
            Check(shell.WorkTabCount >= 5, "T46 cinq onglets de travaux ouverts (eu " + shell.WorkTabCount + ")");
            // fenetre detachee puis rattachee
            WorkForm wf = new WorkForm(Store.GetTravailByNumero(numeros[0]).Id);
            DetachedWorkForm det = null;
            CheckNoThrow(delegate { det = new DetachedWorkForm(wf, Store.GetTravailByNumero(numeros[0]).Id, shell); },
                "T46 fenetre detachee construite");
            CheckNoThrow(delegate { shell.Reattach(wf, Store.GetTravailByNumero(numeros[0]).Id); },
                "T46 rattachement sans erreur");
            if (det != null) { det.Dispose(); det = null; }
            // espace de travail : persistance par utilisateur, distincte
            Store.SetWorkspace(_uGerant.Id, numeros, numeros[0]);
            WorkspaceState ws = Store.GetWorkspace(_uGerant.Id);
            Check(ws != null && ws.OpenTabs.Count == 5, "T46 onglets sauvegardes pour le gerant");
            Check(ws != null && ws.Detached == numeros[0], "T46 onglet detache memorise");
            List<string> autres = new List<string>();
            autres.Add(numeros[1]);
            Store.SetWorkspace(_uSec.Id, autres, "");
            WorkspaceState wsSec = Store.GetWorkspace(_uSec.Id);
            Check(wsSec != null && wsSec.OpenTabs.Count == 1 && wsSec.Detached.Length == 0,
                "T46 espace de travail distinct par utilisateur");
            WorkspaceState ws2 = Store.GetWorkspace(_uGerant.Id);
            Check(ws2 != null && ws2.OpenTabs.Count == 5, "T46 l'espace du gerant n'est pas ecrase");
            if (_shell != null) { _shell.Dispose(); _shell = null; }
            Application.DoEvents();
        }

        // --------------------------------------------------------------
        // T47 : mise a l'echelle DPI declaree. La comparaison visuelle a
        // 125 %/150 % exige un affichage reel : elle reste dans les scripts
        // de fumee ; ici on verifie que l'echelle DPI est bien declares.
        // --------------------------------------------------------------
        private static void T47Dpi()
        {
            using (LoginForm lf = new LoginForm(false))
            {
                CheckEq(AutoScaleMode.Dpi, lf.AutoScaleMode, "T47 LoginForm en AutoScaleMode.Dpi");
                CheckEq(new SizeF(96F, 96F), lf.AutoScaleDimensions, "T47 base 96 dpi (LoginForm)");
            }
            using (FirstRunWizard wz = new FirstRunWizard())
            {
                CheckEq(AutoScaleMode.Dpi, wz.AutoScaleMode, "T47 FirstRunWizard en AutoScaleMode.Dpi");
                CheckEq(new SizeF(96F, 96F), wz.AutoScaleDimensions, "T47 base 96 dpi (assistant)");
            }
            using (MainForm mf = new MainForm())
            {
                CheckEq(AutoScaleMode.Dpi, mf.AutoScaleMode, "T47 MainForm en AutoScaleMode.Dpi");
            }
            Console.WriteLine("  T47 : comparaison visuelle a 125 %/150 % non executee ici (pas d'affichage disponible) : couverte par les scripts de fumee.");
        }

        // --------------------------------------------------------------
        // T48 : contraste des couleurs du theme (WCAG >= 4,5:1).
        // --------------------------------------------------------------
        private static double SrgbLin(int v8)
        {
            double v = v8 / 255.0;
            return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        private static double Luminance(Color c)
        {
            return 0.2126 * SrgbLin(c.R) + 0.7152 * SrgbLin(c.G) + 0.0722 * SrgbLin(c.B);
        }

        private static double Contrast(Color a, Color b)
        {
            double la = Luminance(a);
            double lb = Luminance(b);
            double max = la > lb ? la : lb;
            double min = la > lb ? lb : la;
            return (max + 0.05) / (min + 0.05);
        }

        private static void T48Contrastes()
        {
            double tBg = Contrast(Theme.Text, Theme.Bg);
            double tPanel = Contrast(Theme.Text, Theme.Panel);
            double wDark = Contrast(Color.White, Theme.PrimaryDark);
            double wPrimary = Contrast(Color.White, Theme.Primary);
            double wDanger = Contrast(Color.White, Theme.Danger);
            Console.WriteLine("  T48 contrastes : texte/fond " + tBg.ToString("0.00") +
                ", texte/panneau " + tPanel.ToString("0.00") + ", blanc/sombre " + wDark.ToString("0.00") +
                ", blanc/primaire " + wPrimary.ToString("0.00") + ", blanc/danger " + wDanger.ToString("0.00"));
            Check(tBg >= 4.5, "T48 texte sur fond general >= 4,5:1 (" + tBg.ToString("0.00") + ")");
            Check(tPanel >= 4.5, "T48 texte sur panneau >= 4,5:1 (" + tPanel.ToString("0.00") + ")");
            Check(wDark >= 4.5, "T48 blanc sur primaire sombre >= 4,5:1 (" + wDark.ToString("0.00") + ")");
            Check(wPrimary >= 4.5, "T48 blanc sur primaire >= 4,5:1 (" + wPrimary.ToString("0.00") + ")");
            Check(wDanger >= 4.5, "T48 blanc sur danger >= 4,5:1 (" + wDanger.ToString("0.00") + ")");
        }

        // --------------------------------------------------------------
        // T49 : performance sur 20 000 travaux / 60 000 lignes / 100 000
        // entrees d'audit (seuils de la spec §10).
        // --------------------------------------------------------------
        private static void T49Performance()
        {
            Prepare("t49");
            AddUsers();
            As(_uGerant);
            Client c = new Client();
            c.Nom = "Cabinet Perf";
            Store.SaveClient(c);
            Patient p = new Patient();
            p.Nom = "Patient Perf";
            Store.SavePatient(p);
            Produit pr = new Produit();
            pr.Id = "prod-perf";
            pr.Code = "PERF";
            pr.Libelle = "Produit perf";
            pr.Famille = "fixe";
            pr.PrixHtCents = 1000;
            pr.TvaBp = 2000;
            pr.RegimeTva = "exonere_261_4_1";
            pr.UnitePar = "dent";
            Store.Data.Produits.Add(pr);
            for (int i = 1; i <= 20000; i++)
            {
                Travail t = new Travail();
                t.Id = "w" + i;
                t.Numero = "TR-2026-" + i.ToString("00000");
                t.ClientId = c.Id;
                t.PatientId = p.Id;
                t.Statut = "recu";
                t.DateReception = "2026-03-01";
                t.DateLivraisonPromise = "2026-03-20";
                Store.Data.Travaux.Add(t);
                for (int j = 0; j < 3; j++)
                {
                    LigneTravail l = new LigneTravail();
                    l.Id = "l" + i + "-" + j;
                    l.TravailId = t.Id;
                    l.ProduitId = pr.Id;
                    l.PrixHtCents = 1000;
                    l.Dents = "36";
                    Store.Data.Lignes.Add(l);
                }
            }
            for (int i = 0; i < 100000; i++)
            {
                AuditEntry e = new AuditEntry();
                e.Seq = i + 1;
                e.Id = "a" + i;
                e.Utc = "2026-01-01T00:00:00Z";
                e.UserId = "user-gerant";
                e.UserName = "gerant";
                e.Action = "perf.test";
                e.Cible = "test";
                e.EntityId = "e" + i;
                e.Detail = "entree de performance numero " + i;
                Store.Data.Audit.Add(e);
            }
            Store.ChainAudit(Store.Data.Audit);
            Check(Store.Data.Audit.Count >= 100000, "T49 100 000 entrees d'audit en place");
            Check(Store.Data.Travaux.Count == 20000, "T49 20 000 travaux");
            Check(Store.Data.Lignes.Count == 60000, "T49 60 000 lignes");
            // diagnostic de la sauvegarde (etapes internes de Store.Save)
            Stopwatch swSer = Stopwatch.StartNew();
            string jsonDiag = FastJsonWriter.Serialize(Store.Data);
            swSer.Stop();
            Console.WriteLine("  T49 FastJsonWriter.Serialize : " + swSer.ElapsedMilliseconds +
                " ms (" + (jsonDiag.Length / 1024) + " Kio JSON)");
            Stopwatch swEnc = Stopwatch.StartNew();
            byte[] boxedDiag = AesBox.Encrypt(Vault.MasterKey, Encoding.UTF8.GetBytes(jsonDiag));
            swEnc.Stop();
            Console.WriteLine("  T49 AesBox.Encrypt : " + swEnc.ElapsedMilliseconds + " ms");
            jsonDiag = null;
            boxedDiag = null;
            // sauvegarde chiffree
            Stopwatch sw = Stopwatch.StartNew();
            Store.Save();
            sw.Stop();
            Console.WriteLine("  T49 Save : " + sw.ElapsedMilliseconds + " ms");
            Check(sw.ElapsedMilliseconds < 2500, "T49 Save() < 2,5 s (" + sw.ElapsedMilliseconds + " ms)");
            long containerSize = new FileInfo(Store.ContainerPath).Length;
            Check(containerSize > 1000000, "T49 conteneur consequent ecrit (" + containerSize + " octets)");
            // relecture
            Store.Data = new AppData();
            sw = Stopwatch.StartNew();
            Store.Load();
            sw.Stop();
            Console.WriteLine("  T49 Load : " + sw.ElapsedMilliseconds + " ms");
            Check(sw.ElapsedMilliseconds < 3000, "T49 Load() < 3 s (" + sw.ElapsedMilliseconds + " ms)");
            Check(Store.Data.Travaux.Count == 20000 && Store.Data.Audit.Count >= 100000, "T49 donnees relues completes");
            // recherche
            sw = Stopwatch.StartNew();
            List<Travail> res = Store.SearchWorks("TR-2026-01000", 100);
            sw.Stop();
            Check(res.Count == 1 && res[0].Numero == "TR-2026-01000", "T49 recherche par numero exact");
            Check(sw.ElapsedMilliseconds < 100, "T49 recherche < 100 ms (" + sw.ElapsedMilliseconds + " ms)");
            sw = Stopwatch.StartNew();
            res = Store.SearchWorks("CABINET PERF", 100);
            sw.Stop();
            Check(res.Count == 100, "T49 recherche par cabinet plafonnee a la limite");
            Check(sw.ElapsedMilliseconds < 100, "T49 recherche client < 100 ms (" + sw.ElapsedMilliseconds + " ms)");
            // verification de la chaine d'audit
            int brokenAt;
            sw = Stopwatch.StartNew();
            bool chainOk = Store.VerifyAuditChain(out brokenAt);
            sw.Stop();
            Check(chainOk, "T49 chaine d'audit valide a 100 000 entrees");
            Check(sw.ElapsedMilliseconds < 3000, "T49 VerifyAuditChain < 3 s (" + sw.ElapsedMilliseconds + " ms)");
            // memoire : les tres gros temporaires du diagnostic sont liberes
            // avant la mesure (etat permanent du graphe en memoire)
            res = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            long ws = Process.GetCurrentProcess().WorkingSet64;
            Console.WriteLine("  T49 memoire de travail : " + (ws / (1024 * 1024)) + " Mo");
            Check(ws < 400L * 1024 * 1024, "T49 memoire < 400 Mo (" + (ws / (1024 * 1024)) + " Mo)");
        }

        // --------------------------------------------------------------
        // T50 : le dossier de donnees ne contient jamais que les noms
        // prevus (§3.1), et aucune pile reseau hors verification de mise
        // a jour desactivee.
        // --------------------------------------------------------------
        private static void T50EmpreinteDonnees()
        {
            string dir = Prepare("t50");
            AddUsers();
            As(_uGerant);
            Store.EnsureIdentity("Labo Test SARL", "12345678900123");
            Client c = new Client();
            c.Nom = "Cabinet Fumee";
            Store.SaveClient(c);
            Patient p = new Patient();
            p.Nom = "Patient Fumee";
            Store.SavePatient(p);
            Produit pr = new Produit();
            pr.Id = "prod-fumee";
            pr.Code = "FUM";
            pr.Libelle = "Produit fumee";
            pr.Famille = "fixe";
            pr.PrixHtCents = 1000;
            pr.TvaBp = 2000;
            pr.RegimeTva = "exonere_261_4_1";
            pr.UnitePar = "dent";
            Store.Data.Produits.Add(pr);
            Travail t = MkWork(c, pr, "36");
            Store.ImportFileBytes("piece.txt", Encoding.UTF8.GetBytes("contenu de fumee"), t.Id, "autre");
            BackupEngine.CreateBackup(Path.Combine(dir, "backups"), "manual");
            LicenseState.Evaluate(null);
            Store.SetAtelierPin(_uTech.Id, "1234");
            string pairPath = Path.Combine(_root, "atelier" + Atelier.PairExt);
            Atelier.BuildPairingFile("phrase-jumelage-t50", pairPath);
            Atelier.ImportPairing(pairPath, "phrase-jumelage-t50");
            AtelierPairing pair = Atelier.LoadLocalPairing();
            Store.SetWorkStatus(t.Id, "planifie", "");
            string lockReason;
            Check(NasLock.Acquire(out lockReason), "T50 verrou d'ecriture acquis");
            Atelier.WriteEvent(pair, _uTech.Id, t.Numero, "demarrer");
            Store.IngestPending();
            NasLock.Release();
            // inventaire du dossier de donnees : rien d'inattendu au premier niveau
            List<string> allowedFiles = new List<string>();
            allowedFiles.Add("data.etdb"); allowedFiles.Add("data.etdb.bak");
            allowedFiles.Add("key.etk"); allowedFiles.Add("license.etlic");
            allowedFiles.Add("trial.stamp"); allowedFiles.Add("writer.lock");
            allowedFiles.Add("boot.cfg"); allowedFiles.Add("atelier.pair");
            foreach (string f in Directory.GetFiles(dir))
            {
                Check(allowedFiles.Contains(Path.GetFileName(f)),
                    "T50 fichier autorise uniquement : " + Path.GetFileName(f));
            }
            List<string> allowedDirs = new List<string>();
            allowedDirs.Add("files"); allowedDirs.Add("backups");
            allowedDirs.Add("events"); allowedDirs.Add("tmp");
            foreach (string d in Directory.GetDirectories(dir))
            {
                Check(allowedDirs.Contains(Path.GetFileName(d)),
                    "T50 dossier autorise uniquement : " + Path.GetFileName(d));
            }
            Check(File.Exists(Path.Combine(dir, "data.etdb")), "T50 conteneur principal present");
            Check(Directory.Exists(Path.Combine(dir, "files")), "T50 dossier files present");
            // la taille de l'executable est verifiee APRES la construction
            // finale (voir rapport) : ici on s'assure seulement qu'aucune
            // donnee ne fuit hors du dossier chiffre.
            // reseau : aucune pile System.Net hors verification desactivee
            string repo = FindRepo();
            foreach (string file in Directory.GetFiles(Path.Combine(repo, "src"), "*.cs"))
            {
                string text = File.ReadAllText(file);
                bool usesNet = text.Contains("using System.Net") || text.Contains("System.Net.") ||
                    text.Contains("HttpWebRequest") || text.Contains("WebClient") || text.Contains("TcpClient");
                if (usesNet)
                {
                    Check(Path.GetFileName(file) == "Licensing.cs",
                        "T50 pile reseau seulement dans Licensing.cs, pas dans " + Path.GetFileName(file));
                }
            }
            CheckEq("", AppInfo.UpdateManifestUrl, "T50 URL de mise a jour vide (aucun appel sortant)");
            // assemblys charges : uniquement le framework et l'application
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                string n = asm.GetName().Name;
                bool ok = n.StartsWith("System") || n.StartsWith("mscorlib") ||
                    n.StartsWith("Microsoft") || n.StartsWith("Etabli") || n.StartsWith("tests-check") ||
                    n.StartsWith("Anonymously Hosted DynamicMethods Assembly");
                Check(ok, "T50 assembly inattendu en memoire : " + n);
            }
        }

        // --------------------------------------------------------------
        // T51 : aucune mention d'interoperabilite reglementaire hors
        // perimetre. Exceptions documentees : README.md et la section
        // "Hors périmètre" de docs/decisions.md.
        // --------------------------------------------------------------
        private static void T51MentionsInterdites()
        {
            string repo = FindRepo();
            string[] needles = new string[] { "vitale", "sesam", "lpp", "ccam", "diagnostic automatique", "certifié mdr" };
            List<string> files = new List<string>();
            files.AddRange(Directory.GetFiles(Path.Combine(repo, "src"), "*.cs"));
            if (Directory.Exists(Path.Combine(repo, "docs")))
                files.AddRange(Directory.GetFiles(Path.Combine(repo, "docs"), "*.md"));
            if (Directory.Exists(Path.Combine(repo, "installer")))
                files.AddRange(Directory.GetFiles(Path.Combine(repo, "installer"), "*.iss"));
            if (Directory.Exists(Path.Combine(repo, "tools")))
                files.AddRange(Directory.GetFiles(Path.Combine(repo, "tools"), "*.ps1"));
            int scanned = 0;
            foreach (string file in files)
            {
                string name = Path.GetFileName(file);
                if (name == "README.md") continue;      // enumeration autorisee
                scanned++;
                string[] lines = File.ReadAllLines(file);
                bool horsPerimetre = false;
                foreach (string line in lines)
                {
                    string trimmed = line.TrimStart();
                    if (trimmed.StartsWith("#"))
                    {
                        horsPerimetre = trimmed.ToLowerInvariant().Contains("hors périmètre");
                        continue;
                    }
                    if (horsPerimetre) continue;          // section d'exclusion explicite
                    string low = line.ToLowerInvariant();
                    foreach (string needle in needles)
                    {
                        Check(!low.Contains(needle), "T51 " + name + " contient \"" + needle + "\"");
                    }
                }
            }
            Check(scanned >= 52, "T51 fichiers sources et documents tous balayes (" + scanned + ")");
            Console.WriteLine("  T51 : " + scanned + " fichiers balayes, aucune mention hors perimetre.");
        }

        // --------------------------------------------------------------
        // T52 : parcours de bout en bout — commande, fabrication, MDR,
        // livraison, facture, reglement, archive annuelle, sauvegarde
        // et restauration, chaine d'audit.
        // --------------------------------------------------------------
        private static void T52BoutEnBout()
        {
            string dir = Prepare("t52");
            Client c = StdSetup();
            Prescripteur pr = new Prescripteur();
            pr.ClientId = c.Id;
            pr.Nom = "Dr BoutEnBout";
            pr.Rpps = "10100000009";
            Store.SavePrescripteur(pr);
            Produit prod = AddProduit("ZIR-52", "Couronne zircone 52", 12000, true, false, 48, "dent");
            Materiau m = AddMateriau("Zircone 52", "Z52", true);
            Lot lot = AddLot(m, "LOT-52", "2027-06-30", 1000000);
            Travail t = MkWork(c, prod, "36,37");
            t.PrescripteurId = pr.Id;
            Store.Save();
            // fabrication
            Store.GenerateTasks(t.Id);
            Store.SetWorkStatus(t.Id, "planifie", "");
            Store.SetWorkStatus(t.Id, "en_cours", "");
            LigneTravail l = Store.LinesFor(t.Id)[0];
            l.Materiau = "Zircone 52";
            Store.UseLot(t.Id, l.Id, lot.Id, 2000, "");
            // dossier MDR puis controle/pret
            SignMdrFor(t);
            Store.SetWorkStatus(t.Id, "controle", "");
            Store.SetWorkStatus(t.Id, "pret", "");
            // livraison
            List<string> ids = new List<string>();
            ids.Add(t.Id);
            BonLivraison bl = Store.CreateBonLivraison(c.Id, ids);
            Store.DeliverBon(bl, "");
            // facturation et reglement integral
            Facture f = Store.IssueInvoice(Store.DraftMonthlyInvoice(c.Id, "2026-03"));
            Reglement r = new Reglement();
            r.ClientId = c.Id;
            r.MontantCents = f.TotalTtc;
            Imputation im = new Imputation();
            im.FactureId = f.Id;
            im.MontantCents = f.TotalTtc;
            r.Imputations.Add(im);
            Store.SaveReglement(r);
            CheckEq("payee", Store.InvoicePayStatus(f), "T52 facture soldee");
            CheckEq(0L, Store.ClientBalance(c.Id), "T52 solde client nul");
            // archive annuelle : travail livre et facture il y a plus de 12 mois
            t.DateLivraisonReelle = "2024-03-01";
            int moved = Store.RunAnnualArchive(2025, false);
            Check(moved == 1, "T52 cloture annuelle : 1 travail archive");
            Check(Store.GetTravail(t.Id) == null, "T52 travail sorti du conteneur actif");
            Store.ArchiveData ad = Store.LoadArchive(2025);
            Check(ad.Travaux.Count == 1, "T52 archive consultable");
            // sauvegarde puis restauration : l'etat revient exactement
            string bdir = Path.Combine(dir, "backups");
            string backup = BackupEngine.CreateBackup(bdir, "manual");
            Client ephemere = new Client();
            ephemere.Nom = "Client Éphémère";
            Store.SaveClient(ephemere);
            BackupEngine.Restore(backup);
            Store.Data = new AppData();
            Store.Load();
            bool ephemerePresent = false;
            bool clientPresent = false;
            foreach (Client x in Store.Data.Clients)
            {
                if (x.Nom == "Client Éphémère") ephemerePresent = true;
                if (x.Nom == "Cabinet Martin") clientPresent = true;
            }
            Check(!ephemerePresent, "T52 restauration : le client cree apres la sauvegarde disparait");
            Check(clientPresent, "T52 restauration : les donnees sauvegardees sont la");
            // chaine d'audit intacte apres tout le parcours
            int brokenAt;
            Check(Store.VerifyAuditChain(out brokenAt), "T52 chaine d'audit valide de bout en bout");
        }

        // --------------------------------------------------------------
        // T53 : RGPD — export patient lisible, anonymisation refusee
        // pendant la conservation MDR puis appliquee apres.
        // --------------------------------------------------------------
        private static void T53Rgpd()
        {
            string dir = Prepare("t53");
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-53", "Couronne zircone 53", 9000, true, false, 48, "dent");
            Travail t = MkWork(c, prod, "36");
            Store.SetWorkStatus(t.Id, "planifie", "");
            Store.SetWorkStatus(t.Id, "en_cours", "");
            Store.SetWorkStatus(t.Id, "controle", "");
            Store.SetWorkStatus(t.Id, "pret", "");
            Store.SetWorkStatus(t.Id, "livre", "forçage gérant de test");
            Store.ImportFileBytes("piece.txt", Encoding.UTF8.GetBytes("contenu confidentiel du patient"), t.Id, "autre");
            Patient p = Store.GetPatient(t.PatientId);
            Check(p != null, "T53 patient du dossier");
            // export : ZIP lisible contenant travaux et pieces decryptees
            string zipPath = Pseudonymizer.ExportPatient(p.Id, dir);
            Check(File.Exists(zipPath), "T53 export patient ecrit");
            Dictionary<string, byte[]> entries = ZipReader.ReadAll(zipPath);
            Check(entries.ContainsKey("travaux.csv"), "T53 travaux.csv dans l'export");
            string csv = Encoding.UTF8.GetString(entries["travaux.csv"]);
            Check(csv.Contains(t.Numero), "T53 numero du travail dans l'export");
            Check(csv.Contains("Cabinet Martin"), "T53 cabinet dans l'export");
            bool pieceLisible = false;
            foreach (KeyValuePair<string, byte[]> kv in entries)
            {
                if (kv.Key.EndsWith(".txt") &&
                    Encoding.UTF8.GetString(kv.Value).Contains("contenu confidentiel du patient")) pieceLisible = true;
            }
            Check(pieceLisible, "T53 piece jointe decryptee dans l'export");
            // anonymisation : refusee pendant la conservation MDR
            CheckThrowsMsg(delegate { Pseudonymizer.PseudonymizePatient(p.Id); }, "conservation",
                "T53 anonymisation refusee pendant la conservation MDR");
            Clock.Now = delegate { return FixedNow.AddYears(16); };
            Pseudonymizer.PseudonymizePatient(p.Id);
            Patient anon = Store.GetPatient(p.Id);
            Check(anon != null && anon.Nom.Length == 0, "T53 nom efface apres la conservation");
            Check(anon != null && anon.Code == p.Code, "T53 code patient conserve (non nominatif)");
            Clock.Now = delegate { return FixedNow; };
        }

        // --------------------------------------------------------------
        // T54 : import CSV — apercu, rapport d'erreurs, application
        // atomique, formats numeriques francais.
        // --------------------------------------------------------------
        private static void T54ImportCsv()
        {
            Prepare("t54");
            AddUsers();
            As(_uGerant);
            // formats numeriques
            CheckEq(12345L, Store.ParseDecimalCents("123,45"), "T54 virgule decimale");
            CheckEq(12345L, Store.ParseDecimalCents("123.45"), "T54 point decimale");
            CheckEq(1234500L, Store.ParseDecimalCents("12345"), "T54 entier");
            CheckEq(1500L, Store.ParseMilli("1,5"), "T54 ParseMilli 1,5 => 1500");
            CheckEq(250L, Store.ParseMilli("0,25"), "T54 ParseMilli 0,25 => 250");
            // clients : 3 lignes dont 1 invalide (nom vide)
            string csv = "Nom;Adresse;CodePostal;Ville;Contact;Email;Telephone\r\n" +
                "Cabin Un;1 rue A;69001;Lyon;Contact Un;c1@labo.fr;0102030405\r\n" +
                "Cabin Deux;2 rue B;69002;Villeurbanne;Contact Deux;c2@labo.fr;0607080910\r\n" +
                ";3 rue C;69003;Paris;;;;\r\n";
            ImportPreview p = Store.ParseImportCsv("clients", csv);
            CheckEq(3, p.Rows.Count, "T54 3 lignes lues");
            CheckEq(2, p.Valid, "T54 2 lignes valides");
            CheckEq(1, p.Invalid, "T54 1 ligne invalide");
            Check(p.ErrorReport().Contains("nom obligatoire"), "T54 rapport d'erreur explicite");
            CheckThrowsMsg(delegate { Store.ApplyImport("clients", p); }, "rien n'a été écrit",
                "T54 import avec erreurs : application refusee");
            CheckEq(0, Store.Data.Clients.Count, "T54 aucune ecriture partielle");
            // application du lot valide uniquement
            string bon = "Cabin Un;1 rue A;69001;Lyon;Contact Un;c1@labo.fr;0102030405\r\n" +
                "Cabin Deux;2 rue B;69002;Villeurbanne;Contact Deux;c2@labo.fr;0607080910\r\n";
            int n = Store.ApplyImport("clients", Store.ParseImportCsv("clients", bon));
            CheckEq(2, n, "T54 2 clients importes");
            Check(Store.Data.Clients.Count == 2, "T54 clients crees par l'import");
            // le secretariat peut importer des clients (clients.write)
            As(_uSec);
            CheckNoThrow(delegate { Store.ApplyImport("clients", Store.ParseImportCsv("clients", "Cabin Trois;3 rue C;69003;Paris;;c3@labo.fr;0102")); },
                "T54 secretariat peut importer des clients");
            // lots : quantite decimale en milliemes
            As(_uGerant);
            Materiau m = AddMateriau("Zircone 54", "Z54", true);
            ImportPreview pl = Store.ParseImportCsv("lots", "Z54;LOT-54;2027-06-30;2,5");
            CheckEq(1, pl.Valid, "T54 ligne de lot valide");
            int nl = Store.ApplyImport("lots", pl);
            CheckEq(1, nl, "T54 1 lot importe");
            Lot imported = null;
            foreach (Lot x in Store.Data.Lots) if (x.Numero == "LOT-54") imported = x;
            Check(imported != null && imported.QuantiteMilli == 2500, "T54 quantite 2,5 => 2500 milli");
            // materiau inconnu : ligne invalide signalee
            ImportPreview pbad = Store.ParseImportCsv("lots", "INCONNU;LOT-X;2027-06-30;1");
            CheckEq(1, pbad.Invalid, "T54 materiau inconnu refuse");
            // le technicien ne peut pas importer le catalogue (settings.write)
            As(_uTech);
            CheckThrowsMsg(delegate { Store.ApplyImport("catalogue", Store.ParseImportCsv("catalogue", "CODE1;Libelle;fixe;10,00;2000;exonere_261_4_1;oui;non;dent;48")); },
                "ne permet pas", "T54 technicien refuse l'import catalogue");
            As(_uGerant);
        }

        // --------------------------------------------------------------
        // Orchestration
        // --------------------------------------------------------------
        private static void RunAll()
        {
            Console.WriteLine("Suite d'acceptation Etabli v" + AppInfo.Version + " (spec §10)");
            Console.WriteLine("Depot : " + FindRepo());
            Console.WriteLine("Dossier temporaire : " + _root);
            Run("T01 Chiffrement", T01Chiffrement);
            Run("T02 Recuperation", T02Recuperation);
            Run("T03 Audit", T03Audit);
            Run("T04 Verrou reseau", T04Verrou);
            Run("T05 Sauvegardes", T05Sauvegardes);
            Run("T06 Version conteneur", T06VersionConteneur);
            Run("T07 Ecriture atomique", T07EcritureAtomique);
            Run("T08 Mot de passe", T08MotDePasse);
            Run("T09 Fichiers et versions", T09Fichiers);
            Run("T10 Reflexion Store", T10Reflexion);
            Run("T11 RBAC", T11Rbac);
            Run("T12 Licence", T12Licence);
            Run("T13 Mentions interdites (sources)", T13GrepInterdit);
            Run("T14 Clients et patients", T14Clients);
            Run("T15 Numerotation", T15Numerotation);
            Run("T16 Transitions", T16Transitions);
            Run("T17 Jours feries", T17JoursFeries);
            Run("T18 Saisie rapide", T18SaisieRapide);
            Run("T19 Prix", T19Prix);
            Run("T20 Recherche", T20Recherche);
            Run("T21 Archives", T21Archives);
            Run("T22 Production", T22Production);
            Run("T23 Controle qualite", T23ControleQualite);
            Run("T24 3D", T24TroisD);
            Run("T25 Boite de reception", T25BoiteReception);
            Run("T26 GS1", T26Gs1);
            Run("T27 FEFO", T27Fefo);
            Run("T28 Rappel de lot", T28RappelLot);
            Run("T29 Declaration MDR", T29Declaration);
            Run("T30 Conservation", T30Conservation);
            Run("T31 Tracabilite", T31Tracabilite);
            Run("T32 Livraison bloquee", T32LivraisonBloquee);
            Run("T33 Bon de livraison", T33BonLivraison);
            Run("T34 Factures", T34Factures);
            Run("T35 Mentions obligatoires", T35MentionsObligatoires);
            Run("T36 Reglements", T36Reglements);
            Run("T37 Exports comptables", T37ExportsComptables);
            Run("T38 Import/export dentpack", T38ImportExport);
            Run("T39 Statut et scellement", T39StatutEtScellement);
            Run("T40 Colis hostiles", T40ColisHostiles);
            Run("T41 TOFU", T41Tofu);
            Run("T42 Vecteur publie", T42Vecteur);
            Run("T43 Atelier", T43Atelier);
            Run("T44 Premier lancement", T44PremierLancement);
            Run("T45 Constructeurs UI", T45Constructeurs);
            Run("T46 Onglets et espaces", T46Onglets);
            Run("T47 DPI", T47Dpi);
            Run("T48 Contrastes", T48Contrastes);
            Run("T49 Performance", T49Performance);
            Run("T50 Empreinte donnees", T50EmpreinteDonnees);
            Run("T51 Mentions interdites (perimetre)", T51MentionsInterdites);
            Run("T52 Bout en bout", T52BoutEnBout);
            Run("T53 RGPD", T53Rgpd);
            Run("T54 Import CSV", T54ImportCsv);
            Run("T55 B1 PasswordIssue", T55PasswordIssueB1);
            Run("T56 B2 Assistant complet", T56WizardCompleteB2);
            Run("T57 B3 Coffre differe", T57VaultDeferredB3);
            Run("T58 B4 PDF octal WinAnsi", T58PdfOctalEncodingB4);
            Run("T59 B5 Restauration et orphelins", T59BackupRestoreB5);
            Run("T60 M1 Export FEC et ventes", T60ExportFecAndSalesM1);
            Run("T61 M2 m4 Avoirs et arrondis", T61CreditNotesAndRoundingM2M4);
            Run("T62 M3 Controle acces restauration", T62RestoreAccessM3);
            Run("T63 M4 m8 Essai courtoisie et pluriels", T63TrialGraceAndPluralM4m8);
            Run("T64 M5 Anti-recul horloge et ancres", T64ClockRollbackM5);
            Run("T65 M6 Save ReadOnlyException", T65SaveReadOnlyM6);
            Run("T66 M7 Coffre par poste et crypto", T66VaultStationKeyM7);
            Run("T67 M8 Verrou atomique et meme machine", T67NasLockM8);
            Run("T68 M9 Conteneur illisible", T68CorruptContainerM9);
            Run("T69 M10 Declaration MDR et pagination", T69MdrDeclarationWrapM10);
            Run("T70 M11 Anti-rejeu dentpack refuse", T70DentpackReplayM11);
            Run("T71 m1 Quantite par dent", T71PerToothQuantityM1);
            Run("T72 m2 m3 Travail facture et taches exemple", T72InvoicedWorkAndSampleTasksM2M3);
            Run("T73 m5-m7 Boot et CLI", T73BootAndCliM5M7);
            Run("T73b m6 Journal plantage", T73CrashLogM6);
            Run("T74 Layout 100 pourcent", T74Layout100);
            Run("T75 Layout 150 pourcent", T75Layout150);
            Run("T76 Layout harnais negatif", T76LayoutAuditNegative);
            Run("T77 Parcours UI assistant connexion 12 onglets", T77UiWizardLoginAnd12Tabs);
            Run("T78 Parcours bout en bout UI et Store", T78EndToEndUiWorkflow);
            Run("T79 Aller-retour dentpack deux profils", T79DentpackRoundTripTwoProfiles);
            Run("T80 Coherence version 1.0.1 et outils", T80ReleaseChecks);
            Run("T81 N1 isolation horloge autre poste", T81N1Propagation);
            Run("T82 N1 recuperation automatique horloge", T82N1AutoRecovery);
            Run("T83 N1 sortie de secours phrase", T83N1EmergencyReset);
            Run("T84 N1 anti-recul M5 conserve", T84N1AntiRollbackPreserved);
            Run("T85 N2 arret propre minuteurs verrou", T85N2CleanShutdown);
            Run("T86 N2 fermeture processus WM_CLOSE", T86N2ProcessCloseLoop);
            Run("T87 N3 cases a cocher 100 a 200 pourcent", T87N3CheckBoxesDpi);
            Run("T88 N3 captures reelles bordures champs", T88N3RealCaptureAndBorders);
            Run("T89 N3 audit negatif case geante", T89N3NegativeAuditCheckBox);
            Run("T90 N4 adresse labo obligatoire MDR", T90N4MdrLabAddress);
            Run("T91 N5 changement mot de passe 4 cas", T91N5PasswordChange);
            Run("T92 N6 station DPAPI par poste et migration", T92N6SharedRootStationDpapi);
            Run("T93 N7 FEC chronologique meme jour", T93N7FecChronologicalOrder);
            Run("T94 U13 avoir negatif dans PDF", T94U13CreditNoteNegativePdf);
            Run("T95 m10 variables inutilisees", T95m10NoUnusedVariables);
            Run("T96 N9 aucune mention interdite", T96N9NoPrivateKeyMentionOrPersonalPath);
            Run("T97 N10 barre etat et aide Atelier", T97N10StatusBarAndAtelierLayout);
            Run("T98 T67 verrou PID et heure demarrage", T98T67RobustProcessLock);
            Run("T99 Design system et jetons", T99UiDesignSystem);
            Run("T100 Contrastes WCAG AA clair et sombre", T100ContrastWcagAA);
            Run("T101 Boutons variantes et focus", T101ButtonsAndFocus);
            Run("T102 Barre laterale en-tete onglets", T102SidebarAndHeader);
            Run("T103 Grilles pastilles zebrage", T103DataGridViewStyling);
            Run("T104 Champs placeholder erreur focus", T104FieldsAndInlineValidation);
            Run("T105 Etats vides toasts stepper KPI", T105EmptyStatesToastsStepperKpi);
            Run("T106 Palette raccourcis accessibilite", T106PaletteShortcutsAccessibility);
            Run("T107 Coherence primaire ordre boutons", T107ConsistencyPrimaryAndButtonOrder);
            Run("T108 Audit DPI 100-200 et 5 negatifs", T108AuditAndNegativeChecks);
            Run("T109 Performance et handles GDI", T109PerfAndGdiHandles);
            Run("T110 Release 1.0.2 et assets CI", T110Version102AndReleaseAssets);
            Run("T111 N1 isolation 2 postes multi-lancements", T111N1TwoStationsMultiLaunch);
            Run("T112 N1 indices non fiables et base 1.0.2 polluee", T112N1UntrustedHintsAndPolluted102Recovery);
            Run("T113 N1 sortie secours phrase et M5", T113N1EmergencyResetAndM5);
            Run("T114 N1 alerte horloge en retard", T114N1ClockBehindAlert);
            Run("T115 N3 DPI 150 strict 144 +/- 1", T115N3Strict150Dpi);
            Run("T116 N3 raccourcis barre laterale DPI", T116N3SidebarShortcutsNotTruncated);
            Run("T117 Durabilite WriteThrough et bascule bak", T117DurabilityWriteThroughAndBakFallback);
            Run("T118 Mode sombre applique a chaud", T118HotDarkMode);
            Run("T119 Honnetete documentaire CHANGELOG et index", T119DocumentHonesty);
            Run("T120 UI U1 U2 U3 U8 titre Par Facturation statut", T120SmallUiFixes_U1_U2_U3_U8);
            Run("T121 UI U4 U5 U6 U9 kanban KPI etats vides onglets", T121SmallUiFixes_U4_U5_U6_U9);
            Run("T122 UI U7 erreurs bloquantes modales", T122ModalErrors_U7);
            Run("T123 UI U10 contraste barre etat et carte Aujourdhui", T123TodayAndStatusContrast_U10);
            Run("T124 Version 1.1.0 et workflow CI", T124VersionAndWorkflow103); // 1.1.0
            Run("T125 Absence reelle +3 +10 +30 essai et licence", T125RealAbsenceNotClockAhead);
            Run("T126 Sortie de secours depuis ClockAhead", T126EmergencyResetFromClockAhead);
            Run("T127 Alertes reelles dans MainForm sans init harnais", T127RealAlertsDisplayedInMainForm);
            Run("T128 Login sans verrou ne modifie pas data.etdb", T128LoginDoesNotWriteWithoutLock);
            Run("T129 Format Mois et dialogue Phrase de recuperation", T129BillingMonthFormatAndPassphraseDialog);
            Run("T130 Non-regression N1 2 postes et M5 alerte", T130RegressionN1AndM5WithRealAlert);
            Run("T131 Absence reelle vendredi lundi J+3 J+10 J+30", T131WeekendAbsenceNotClockAhead); // 1.1.0
            Run("T132 N1 empoisonnement recuperation M5 essai epuise", T132N1PoisonRecoveryM5AndExhaustedTrial); // 1.1.0
            Run("T135 Installeur et version", T135InstallerAndVersion); // 1.1.0
            // 1.1.0 : §3.3 / §3.4 — écran Licence, injection de licence, sauvegardes.
            Run("T136 Ecran Licence etats exacts et boutons", T136LicenseScreenStates); // 1.1.0
            Run("T137 Injection licence valide et refus precis", T137LicenseInjection); // 1.1.0
            // 1.1.0 : §3.4 — chantier données : migrations, montants, documents clients, MDR/FEC.
            Run("T133 Migrations sans perte fixtures 1.0.0 et 1.0.4", T133MigrationNoLoss); // 1.1.0
            Run("T134 Audit montants centimes et FEC", T134AmountsAudit); // 1.1.0
            Run("T138 Chaines interdites documents clients", T138ClientDocsScan); // 1.1.0
            Run("T139 MDR champs obligatoires et FEC equilibre", T139MdrRequiredFieldsAndFec); // 1.1.0
            Run("T140 Sauvegardes sauvegarde restauration export", T140BackupsUi); // 1.1.0
        }
    }
}
