// Crypto : chiffrement au repos, gestion de cle, mots de passe.
// AES-256-CBC + HMAC-SHA256 (encrypt-then-MAC), PBKDF2-HMAC-SHA256 (310 000 iterations),
// DPAPI (CurrentUser) pour la cle maitresse + phrase de recuperation admin.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Etabli
{
    // ------------------------------------------------------------------
    // PBKDF2-HMAC-SHA256 accelere via CNG (bcrypt.dll) avec repli gere
    // (Rfc2898DeriveBytes de .NET 4 ne propose que SHA-1).
    // Format de stockage : pbkdf2s$310000$salt$hash.
    // Les anciens hashs "pbkdf2$..." (SHA-1) restent verifies et sont
    // re-haches au login suivant.
    // ------------------------------------------------------------------
    public static class Pbkdf2
    {
        public const int Iterations = 310000;
        public const int SaltLen = 16;
        public const int HashLen = 32;

        private const uint BcryptAlgHandleHmacFlag = 0x00000008u;
        private static volatile bool _bcryptUnavailable;

        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
        private static extern int BCryptOpenAlgorithmProvider(
            out IntPtr phAlgorithm, string pszAlgId, string pszImplementation, uint dwFlags);

        [DllImport("bcrypt.dll")]
        private static extern int BCryptCloseAlgorithmProvider(IntPtr hAlgorithm, uint dwFlags);

        [DllImport("bcrypt.dll")]
        private static extern int BCryptDeriveKeyPBKDF2(
            IntPtr hPrf,
            byte[] pbPassword, int cbPassword,
            byte[] pbSalt, int cbSalt,
            ulong cIterations,
            byte[] pbDerivedKey, int cbDerivedKey,
            uint dwFlags);

        public static byte[] Derive(string password, byte[] salt, int iterations, int dkLen)
        {
            if (string.IsNullOrEmpty(password)) throw new ArgumentException("Mot de passe vide.");
            if (salt == null || salt.Length == 0) throw new ArgumentException("Sel vide.");
            if (iterations < 1) throw new ArgumentException("Iterations invalides.");
            if (dkLen < 0) throw new ArgumentException("Longueur invalide.");
            if (dkLen == 0) return new byte[0];
            byte[] pwd = Encoding.UTF8.GetBytes(password);
            try
            {
                byte[] native = TryDeriveBcrypt(pwd, salt, iterations, dkLen);
                if (native != null) return native;
                return DeriveManaged(pwd, salt, iterations, dkLen);
            }
            finally
            {
                Array.Clear(pwd, 0, pwd.Length);
            }
        }

        private static byte[] TryDeriveBcrypt(byte[] pwd, byte[] salt, int iterations, int dkLen)
        {
            if (_bcryptUnavailable) return null;
            IntPtr hAlg = IntPtr.Zero;
            try
            {
                int status = BCryptOpenAlgorithmProvider(out hAlg, "SHA256", null, BcryptAlgHandleHmacFlag);
                if (status != 0 || hAlg == IntPtr.Zero)
                {
                    _bcryptUnavailable = true;
                    return null;
                }
                byte[] output = new byte[dkLen];
                status = BCryptDeriveKeyPBKDF2(
                    hAlg,
                    pwd, pwd.Length,
                    salt, salt.Length,
                    (ulong)iterations,
                    output, output.Length,
                    0u);
                if (status != 0)
                {
                    Array.Clear(output, 0, output.Length);
                    return null;
                }
                return output;
            }
            catch
            {
                _bcryptUnavailable = true;
                return null;
            }
            finally
            {
                if (hAlg != IntPtr.Zero)
                {
                    try { BCryptCloseAlgorithmProvider(hAlg, 0u); } catch { }
                }
            }
        }

        private static byte[] DeriveManaged(byte[] pwd, byte[] salt, int iterations, int dkLen)
        {
            using (HMACSHA256 hmac = new HMACSHA256(pwd))
            {
                int hLen = hmac.HashSize / 8;
                int blocks = (dkLen + hLen - 1) / hLen;
                byte[] outBuf = new byte[blocks * hLen];
                byte[] u = new byte[hLen];
                byte[] blockBase = new byte[salt.Length + 4];
                Buffer.BlockCopy(salt, 0, blockBase, 0, salt.Length);
                for (int block = 1; block <= blocks; block++)
                {
                    blockBase[salt.Length] = (byte)(block >> 24);
                    blockBase[salt.Length + 1] = (byte)(block >> 16);
                    blockBase[salt.Length + 2] = (byte)(block >> 8);
                    blockBase[salt.Length + 3] = (byte)block;
                    byte[] t = hmac.ComputeHash(blockBase);
                    Buffer.BlockCopy(t, 0, u, 0, hLen);
                    for (int i = 1; i < iterations; i++)
                    {
                        t = hmac.ComputeHash(t);
                        for (int j = 0; j < hLen; j++) u[j] ^= t[j];
                    }
                    Buffer.BlockCopy(u, 0, outBuf, (block - 1) * hLen, hLen);
                }
                byte[] result = new byte[dkLen];
                Buffer.BlockCopy(outBuf, 0, result, 0, dkLen);
                Array.Clear(outBuf, 0, outBuf.Length);
                return result;
            }
        }

        public static string HashPassword(string password)
        {
            byte[] salt = new byte[SaltLen];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(salt);
            byte[] hash = Derive(password, salt, Iterations, HashLen);
            return "pbkdf2s$" + Iterations + "$" + Hex(salt) + "$" + Hex(hash);
        }

        // Vérifié un mot de passe. Si le stockage est un ancien format SHA-1
        // et que le mot de passe est bon, upgraded recoit le nouveau hash.
        public static bool CheckPassword(string password, string stored, out string upgraded)
        {
            upgraded = null;
            if (string.IsNullOrEmpty(stored)) return false;
            try
            {
                string[] parts = stored.Split('$');
                if (parts.Length != 4) return false;
                int iterations = int.Parse(parts[1]);
                byte[] salt = UnHex(parts[2]);
                byte[] expected = UnHex(parts[3]);
                byte[] got;
                if (parts[0] == "pbkdf2s")
                {
                    if (iterations < 1) return false;
                    got = Derive(password, salt, iterations, expected.Length);
                }
                else if (parts[0] == "pbkdf2")
                {
                    // ancien format SHA-1 (Rfc2898DeriveBytes)
                    using (var rfc = new Rfc2898DeriveBytes(password, salt, iterations))
                    {
                        got = rfc.GetBytes(expected.Length);
                    }
                }
                else return false;
                bool ok = FixedTimeEquals(got, expected);
                if (ok && parts[0] == "pbkdf2s" && iterations != Iterations)
                {
                    upgraded = HashPassword(password);
                }
                else if (ok && parts[0] == "pbkdf2")
                {
                    upgraded = HashPassword(password);
                }
                return ok;
            }
            catch { return false; }
        }

        public static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        private static readonly char[] HexChars = "0123456789abcdef".ToCharArray();

        public static string Hex(byte[] b)
        {
            if (b == null || b.Length == 0) return "";
            char[] c = new char[b.Length * 2];
            for (int i = 0; i < b.Length; i++)
            {
                byte x = b[i];
                c[i * 2] = HexChars[x >> 4];
                c[i * 2 + 1] = HexChars[x & 0xF];
            }
            return new string(c);
        }

        public static byte[] UnHex(string s)
        {
            if (s == null || s.Length % 2 != 0) throw new FormatException("Hex invalide.");
            byte[] r = new byte[s.Length / 2];
            for (int i = 0; i < r.Length; i++) r[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
            return r;
        }
    }

    // ------------------------------------------------------------------
    // Boite chiffrée AES-256-CBC + HMAC-SHA256 (encrypt-then-MAC).
    // Format : "ET1" (3) + version (1) + IV (16) + chiffre + HMAC (32).
    // Version 2 (1.0.1+) : sous-cles AES et HMAC separees derivees par HMAC-SHA256.
    // Version 1 (1.0.0)  : relue pour compatibilite descendante.
    // Le HMAC couvre l'en-tete, l'IV et le chiffre : toute alteration
    // est detectee avant tout decryptage.
    // ------------------------------------------------------------------
    public static class AesBox
    {
        private const int Overhead = 3 + 1 + 16 + 32;
        private static readonly byte[] Magic = new byte[] { (byte)'E', (byte)'T', (byte)'1' };
        private static readonly byte[] EncLabel = Encoding.ASCII.GetBytes("ETABLI-ENC-V2");
        private static readonly byte[] MacLabel = Encoding.ASCII.GetBytes("ETABLI-MAC-V2");

        internal static void DeriveSubkeys(byte[] key, out byte[] encKey, out byte[] macKey)
        {
            using (HMACSHA256 kdf = new HMACSHA256(key))
            {
                encKey = kdf.ComputeHash(EncLabel);
                macKey = kdf.ComputeHash(MacLabel);
            }
        }

        public static byte[] Encrypt(byte[] key, byte[] plaintext)
        {
            if (key == null || key.Length != 32) throw new ArgumentException("Cle 32 octets requise.");
            if (plaintext == null) plaintext = new byte[0];
            byte[] encKey, macKey;
            DeriveSubkeys(key, out encKey, out macKey);
            byte[] iv = new byte[16];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(iv);
            int ctLen = ((plaintext.Length >> 4) + 1) << 4;
            byte[] boxed = new byte[Overhead + ctLen];
            Buffer.BlockCopy(Magic, 0, boxed, 0, 3);
            boxed[3] = 2;
            Buffer.BlockCopy(iv, 0, boxed, 4, 16);
            try
            {
                using (var aes = new AesCryptoServiceProvider())
                {
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = encKey;
                    aes.IV = iv;
                    using (ICryptoTransform enc = aes.CreateEncryptor())
                    {
                        const int Chunk = 65536;
                        int srcOff = 0;
                        int dstOff = 20;
                        while (plaintext.Length - srcOff > Chunk)
                        {
                            dstOff += enc.TransformBlock(plaintext, srcOff, Chunk, boxed, dstOff);
                            srcOff += Chunk;
                        }
                        byte[] tail = enc.TransformFinalBlock(plaintext, srcOff, plaintext.Length - srcOff);
                        Buffer.BlockCopy(tail, 0, boxed, dstOff, tail.Length);
                        Array.Clear(tail, 0, tail.Length);
                    }
                }
                using (HMACSHA256 mac = new HMACSHA256(macKey))
                {
                    byte[] h = mac.ComputeHash(boxed, 0, 20 + ctLen);
                    Buffer.BlockCopy(h, 0, boxed, 20 + ctLen, 32);
                }
                return boxed;
            }
            finally
            {
                Array.Clear(encKey, 0, encKey.Length);
                Array.Clear(macKey, 0, macKey.Length);
            }
        }

        public static bool TryDecrypt(byte[] key, byte[] boxed, out byte[] plaintext)
        {
            plaintext = null;
            if (key == null || key.Length != 32) return false;
            if (boxed == null || boxed.Length < Overhead) return false;
            if (boxed[0] != Magic[0] || boxed[1] != Magic[1] || boxed[2] != Magic[2]) return false;
            byte ver = boxed[3];
            if (ver != 1 && ver != 2) return false;

            byte[] encKey = key;
            byte[] macKey = key;
            bool derived = (ver == 2);
            if (derived) DeriveSubkeys(key, out encKey, out macKey);
            try
            {
                int ctLen = boxed.Length - Overhead;
                using (HMACSHA256 mac = new HMACSHA256(macKey))
                {
                    byte[] expected = mac.ComputeHash(boxed, 0, 20 + ctLen);
                    if (expected.Length != 32) return false;
                    int macOff = 20 + ctLen;
                    int diff = 0;
                    for (int i = 0; i < 32; i++) diff |= expected[i] ^ boxed[macOff + i];
                    if (diff != 0) return false;
                }
                byte[] iv = Sub(boxed, 4, 16);
                try
                {
                    using (var aes = new AesCryptoServiceProvider())
                    {
                        aes.Mode = CipherMode.CBC;
                        aes.Padding = PaddingMode.PKCS7;
                        aes.Key = encKey;
                        aes.IV = iv;
                        using (ICryptoTransform dec = aes.CreateDecryptor())
                            plaintext = dec.TransformFinalBlock(boxed, 20, ctLen);
                    }
                    return true;
                }
                catch { return false; }
            }
            finally
            {
                if (derived)
                {
                    Array.Clear(encKey, 0, encKey.Length);
                    Array.Clear(macKey, 0, macKey.Length);
                }
            }
        }

        public static byte[] Decrypt(byte[] key, byte[] boxed)
        {
            byte[] plain;
            if (!TryDecrypt(key, boxed, out plain))
                throw new CryptographicException("Données chiffrées invalides ou alterees.");
            return plain;
        }

        private static byte[] Sub(byte[] src, int start, int len)
        {
            byte[] r = new byte[len];
            Buffer.BlockCopy(src, start, r, 0, len);
            return r;
        }
    }

    // ------------------------------------------------------------------
    // Coffre de cle : cle maitresse aléatoire protégée par DPAPI local
    // par poste (%APPDATA%\Etabli\station-<sha256>.dpapi) ET par une
    // phrase de recuperation admin (PBKDF2-SHA256). Le fichier key.etk
    // vit dans le dossier de données (local ou NAS) et n'est jamais
    // reecrit par un simple deverrouillage (M7).
    // ------------------------------------------------------------------
    public static class Vault
    {
        public const string KeyFileName = AppInfo.KeyFile;
        private const int FileMinLen = 5 + 1 + 16 + 4 + 16 + 4 + 4 + 4 + 4 + 4;

        public static byte[] MasterKey;      // 32 octets, en memoire seulement
        public static bool Unlocked;         // une cle est disponible
        public static bool UnlockedWithPassphrase; // true = deverrouille par phrase
        public static string KeyFilePath;

        private static byte[] _entropy;     // entropy DPAPI du cabinet
        private static byte[] _pendingMaster;
        private static string _pendingPassphrase;

        public static bool HasPending { get { return _pendingMaster != null; } }

        public static string KeyPathFor(string dataDir)
        {
            return Path.Combine(dataDir, KeyFileName);
        }

        // Emplacement local du blob DPAPI propre a ce dossier ET a ce poste/compte Windows (N6).
        internal static string StationDpapiPathFor(string dataDir, string stationIdentity)
        {
            string normDir = Path.GetFullPath(dataDir ?? "").TrimEnd('\\', '/').ToLowerInvariant();
            string normStation = (stationIdentity ?? "").Trim().ToLowerInvariant();
            byte[] dirHash;
            byte[] stHash;
            using (SHA256 sha = SHA256.Create())
            {
                dirHash = sha.ComputeHash(Encoding.UTF8.GetBytes(normDir));
                stHash = sha.ComputeHash(Encoding.UTF8.GetBytes(normStation));
            }
            string dirHex = Pbkdf2.Hex(dirHash).Substring(0, 16);
            string stHex = Pbkdf2.Hex(stHash).Substring(0, 12);
            string root = !string.IsNullOrEmpty(Boot.RootDir) ? Boot.RootDir : AppInfo.DefaultRootDir();
            return Path.Combine(root, "station-" + dirHex + "-" + stHex + ".dpapi");
        }

        internal static string LegacyStationDpapiPath(string dataDir)
        {
            string normDir = Path.GetFullPath(dataDir ?? "").TrimEnd('\\', '/').ToLowerInvariant();
            byte[] hash;
            using (SHA256 sha = SHA256.Create())
                hash = sha.ComputeHash(Encoding.UTF8.GetBytes(normDir));
            string root = !string.IsNullOrEmpty(Boot.RootDir) ? Boot.RootDir : AppInfo.DefaultRootDir();
            return Path.Combine(root, "station-" + Pbkdf2.Hex(hash) + ".dpapi");
        }

        internal static string StationDpapiPath(string dataDir)
        {
            string id = (Environment.MachineName ?? "") + "\\" + (Environment.UserName ?? "");
            return StationDpapiPathFor(dataDir, id);
        }

        private static void WriteStationDpapi(string dataDir, byte[] master, byte[] entropy)
        {
            try
            {
                string sp = StationDpapiPath(dataDir);
                string parent = Path.GetDirectoryName(sp);
                if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
                    Directory.CreateDirectory(parent);
                byte[] localDpapi = ProtectedData.Protect(master, entropy, DataProtectionScope.CurrentUser);
                string tmp = sp + ".tmp";
                File.WriteAllBytes(tmp, localDpapi);
                if (File.Exists(sp))
                {
                    try { File.Replace(tmp, sp, null); }
                    catch { File.Copy(tmp, sp, true); try { File.Delete(tmp); } catch { } }
                }
                else
                {
                    File.Move(tmp, sp);
                }
            }
            catch { }
        }

        private static byte[] TryUnprotectStationDpapi(string dataDir, byte[] entropy, byte[] checkBlob)
        {
            try
            {
                string sp = StationDpapiPath(dataDir);
                if (File.Exists(sp))
                {
                    byte[] blob = File.ReadAllBytes(sp);
                    byte[] master = ProtectedData.Unprotect(blob, entropy, DataProtectionScope.CurrentUser);
                    if (MasterCheckOk(master, checkBlob)) return master;
                    Array.Clear(master, 0, master.Length);
                }
            }
            catch { }
            // Migration silencieuse depuis l'ancien nom 1.0.1 station-<hashDossier>.dpapi
            try
            {
                string legacy = LegacyStationDpapiPath(dataDir);
                if (File.Exists(legacy))
                {
                    byte[] blob = File.ReadAllBytes(legacy);
                    byte[] master = ProtectedData.Unprotect(blob, entropy, DataProtectionScope.CurrentUser);
                    if (MasterCheckOk(master, checkBlob))
                    {
                        WriteStationDpapi(dataDir, master, entropy);
                        return master;
                    }
                    Array.Clear(master, 0, master.Length);
                }
            }
            catch { }
            return null;
        }

        // Prepare un nouveau coffre EN MEMOIRE sans rien ecrire sur disque (B3).
        // Retourne la phrase de recuperation a afficher a l'utilisateur.
        public static string Prepare()
        {
            byte[] master = new byte[32];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(master);
            string passphrase = GeneratePassphrase();
            _pendingMaster = master;
            _pendingPassphrase = passphrase;
            return passphrase;
        }

        // Ecrit key.etk a partir du coffre prepare en memoire, juste avant le premier Save().
        public static void Commit(string dataDir)
        {
            if (_pendingMaster == null || string.IsNullOrEmpty(_pendingPassphrase))
                throw new InvalidOperationException("Aucun coffre préparé en mémoire.");
            if (!Directory.Exists(dataDir)) Directory.CreateDirectory(dataDir);
            WriteKeyFile(dataDir, _pendingMaster, _pendingPassphrase);
            MasterKey = _pendingMaster;
            Unlocked = true;
            UnlockedWithPassphrase = false;
            _pendingMaster = null;
            _pendingPassphrase = null;
        }

        public static void DiscardPending()
        {
            if (_pendingMaster != null) Array.Clear(_pendingMaster, 0, _pendingMaster.Length);
            _pendingMaster = null;
            _pendingPassphrase = null;
        }

        // Tente de lire la cle maitresse sans muter l'etat global du coffre (diagnostic de demarrage).
        internal static byte[] TryPeekMasterKey(string dataDir)
        {
            string kp = KeyPathFor(dataDir);
            if (!File.Exists(kp)) return null;
            if (Unlocked && MasterKey != null && MasterKey.Length == 32 &&
                !string.IsNullOrEmpty(KeyFilePath) &&
                string.Equals(Path.GetFullPath(KeyFilePath), Path.GetFullPath(kp), StringComparison.OrdinalIgnoreCase))
            {
                return (byte[])MasterKey.Clone();
            }
            try
            {
                using (FileStream fs = new FileStream(kp, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (BinaryReader r = new BinaryReader(fs))
                {
                    byte[] magic = r.ReadBytes(5);
                    if (magic.Length != 5 || magic[0] != 'E' || magic[1] != 'T' || magic[2] != 'K' || magic[3] != 'E' || magic[4] != 'Y') return null;
                    byte ver = r.ReadByte();
                    if (ver != 1) return null;
                    byte[] entropy = r.ReadBytes(16);
                    int dpapiLen = r.ReadInt32();
                    if (dpapiLen < 0 || dpapiLen > 65536) return null;
                    byte[] dpapi = r.ReadBytes(dpapiLen);
                    r.ReadBytes(16);
                    r.ReadInt32();
                    int passBlobLen = r.ReadInt32();
                    if (passBlobLen < 0 || passBlobLen > 65536) return null;
                    r.ReadBytes(passBlobLen);
                    int checkBlobLen = r.ReadInt32();
                    if (checkBlobLen < 0 || checkBlobLen > 65536) return null;
                    byte[] checkBlob = r.ReadBytes(checkBlobLen);
                    if (checkBlob.Length != checkBlobLen) return null;
                    byte[] master = TryUnprotectStationDpapi(dataDir, entropy, checkBlob);
                    if (master != null) return master;
                    master = ProtectedData.Unprotect(dpapi, entropy, DataProtectionScope.CurrentUser);
                    if (!MasterCheckOk(master, checkBlob)) { Array.Clear(master, 0, master.Length); return null; }
                    return master;
                }
            }
            catch { return null; }
        }

        // Nouveau coffre (première utilisation) : retourne la phrase de
        // recuperation généré, a montrer une seule fois.
        public static string CreateNew(string dataDir)
        {
            string passphrase = Prepare();
            Commit(dataDir);
            return passphrase;
        }

        private static void WriteKeyFile(string dataDir, byte[] master, string passphrase)
        {
            _entropy = new byte[16];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(_entropy);
            byte[] dpapi = ProtectedData.Protect(master, _entropy, DataProtectionScope.CurrentUser);
            byte[] passSalt = new byte[16];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(passSalt);
            string normPhrase = NormalizePassphrase(passphrase);
            byte[] passKey = Pbkdf2.Derive(normPhrase, passSalt, Pbkdf2.Iterations, 32);
            byte[] passBlob = AesBox.Encrypt(passKey, master);
            byte[] checkBlob = AesBox.Encrypt(master, Encoding.UTF8.GetBytes("ET-KEY-CHECK"));
            KeyFilePath = KeyPathFor(dataDir);

            using (FileStream fs = new FileStream(KeyFilePath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (BinaryWriter w = new BinaryWriter(fs))
            {
                w.Write(new byte[] { (byte)'E', (byte)'T', (byte)'K', (byte)'E', (byte)'Y' });
                w.Write((byte)1);
                w.Write(_entropy);
                w.Write(dpapi.Length); w.Write(dpapi);
                w.Write(passSalt);
                w.Write(Pbkdf2.Iterations);
                w.Write(passBlob.Length); w.Write(passBlob);
                w.Write(checkBlob.Length); w.Write(checkBlob);
            }
            Array.Clear(passKey, 0, passKey.Length);
            WriteStationDpapi(dataDir, master, _entropy);
        }

        // Essai DPAPI : blob local par poste d'abord, puis repli lecture seule
        // sur le blob historique de key.etk (compat 1.0.0). Ne reecrit jamais key.etk.
        public static bool UnlockWithDpapi(string dataDir)
        {
            KeyFilePath = KeyPathFor(dataDir);
            if (!File.Exists(KeyFilePath)) return false;
            try
            {
                using (FileStream fs = new FileStream(KeyFilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (BinaryReader r = new BinaryReader(fs))
                {
                    byte[] magic = r.ReadBytes(5);
                    if (magic.Length != 5 || magic[0] != 'E' || magic[1] != 'T' || magic[2] != 'K' || magic[3] != 'E' || magic[4] != 'Y') return false;
                    byte ver = r.ReadByte();
                    if (ver != 1) return false;
                    byte[] entropy = r.ReadBytes(16);
                    int dpapiLen = r.ReadInt32();
                    byte[] dpapi = r.ReadBytes(dpapiLen);
                    r.ReadBytes(16); // passSalt (ignore ici)
                    r.ReadInt32();   // passIter (ignore ici)
                    int passBlobLen = r.ReadInt32();
                    byte[] passBlob = r.ReadBytes(passBlobLen);
                    int checkBlobLen = r.ReadInt32();
                    byte[] checkBlob = r.ReadBytes(checkBlobLen);
                    if (passBlob.Length != passBlobLen || checkBlob.Length != checkBlobLen) return false;

                    // 1. Blob local du poste (M7)
                    byte[] master = TryUnprotectStationDpapi(dataDir, entropy, checkBlob);
                    if (master == null)
                    {
                        // 2. Repli lecture seule sur le blob historique de key.etk (compat 1.0.0)
                        master = ProtectedData.Unprotect(dpapi, entropy, DataProtectionScope.CurrentUser);
                        if (!MasterCheckOk(master, checkBlob)) { Array.Clear(master, 0, master.Length); return false; }
                        WriteStationDpapi(dataDir, master, entropy);
                    }
                    _entropy = entropy;
                    MasterKey = master;
                    Unlocked = true;
                    UnlockedWithPassphrase = false;
                    return true;
                }
            }
            catch { return false; }
        }

        // Phrase de recuperation (autre poste, ou DPAPI local absent).
        // Normalise la phrase avant PBKDF2 et enregistre un blob DPAPI local
        // dans Boot.RootDir sans jamais reecrire key.etk (M7).
        public static bool UnlockWithPassphrase(string dataDir, string passphrase)
        {
            KeyFilePath = KeyPathFor(dataDir);
            string norm = NormalizePassphrase(passphrase);
            if (!File.Exists(KeyFilePath) || string.IsNullOrEmpty(norm)) return false;
            try
            {
                byte[] entropy;
                byte[] passSalt;
                int passIter;
                byte[] passBlob;
                byte[] checkBlob;
                using (FileStream fs = new FileStream(KeyFilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (BinaryReader r = new BinaryReader(fs))
                {
                    byte[] magic = r.ReadBytes(5);
                    if (magic.Length != 5 || magic[0] != 'E' || magic[1] != 'T' || magic[2] != 'K' || magic[3] != 'E' || magic[4] != 'Y') return false;
                    byte ver = r.ReadByte();
                    if (ver != 1) return false;
                    entropy = r.ReadBytes(16);
                    int dpapiLen = r.ReadInt32();
                    r.ReadBytes(dpapiLen);
                    passSalt = r.ReadBytes(16);
                    passIter = r.ReadInt32();
                    int passBlobLen = r.ReadInt32();
                    passBlob = r.ReadBytes(passBlobLen);
                    int checkBlobLen = r.ReadInt32();
                    checkBlob = r.ReadBytes(checkBlobLen);
                    if (passBlob.Length != passBlobLen || checkBlob.Length != checkBlobLen) return false;
                }
                byte[] passKey = Pbkdf2.Derive(norm, passSalt, passIter, 32);
                byte[] master;
                try
                {
                    if (!AesBox.TryDecrypt(passKey, passBlob, out master) || !MasterCheckOk(master, checkBlob))
                        return false;
                }
                finally
                {
                    Array.Clear(passKey, 0, passKey.Length);
                }
                _entropy = entropy;
                MasterKey = master;
                Unlocked = true;
                UnlockedWithPassphrase = true;
                // Enregistre la cle uniquement sur le disque local de ce poste (jamais key.etk).
                WriteStationDpapi(dataDir, master, entropy);
                return true;
            }
            catch { return false; }
        }

        // Verifie la phrase de recuperation contre key.etk sans modifier l'etat du coffre ni ecrire de fichier.
        public static bool VerifyPassphrase(string dataDir, string passphrase)
        {
            string kp = KeyPathFor(dataDir);
            string norm = NormalizePassphrase(passphrase);
            if (!File.Exists(kp) || string.IsNullOrEmpty(norm)) return false;
            try
            {
                byte[] passSalt;
                int passIter;
                byte[] passBlob;
                byte[] checkBlob;
                using (FileStream fs = new FileStream(kp, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (BinaryReader r = new BinaryReader(fs))
                {
                    byte[] magic = r.ReadBytes(5);
                    if (magic.Length != 5 || magic[0] != 'E' || magic[1] != 'T' || magic[2] != 'K' || magic[3] != 'E' || magic[4] != 'Y') return false;
                    byte ver = r.ReadByte();
                    if (ver != 1) return false;
                    r.ReadBytes(16); // entropy
                    int dpapiLen = r.ReadInt32();
                    if (dpapiLen < 0 || dpapiLen > 65536) return false;
                    r.ReadBytes(dpapiLen);
                    passSalt = r.ReadBytes(16);
                    passIter = r.ReadInt32();
                    int passBlobLen = r.ReadInt32();
                    if (passBlobLen < 0 || passBlobLen > 65536) return false;
                    passBlob = r.ReadBytes(passBlobLen);
                    int checkBlobLen = r.ReadInt32();
                    if (checkBlobLen < 0 || checkBlobLen > 65536) return false;
                    checkBlob = r.ReadBytes(checkBlobLen);
                    if (passBlob.Length != passBlobLen || checkBlob.Length != checkBlobLen) return false;
                }
                byte[] passKey = Pbkdf2.Derive(norm, passSalt, passIter, 32);
                byte[] master = null;
                try
                {
                    return AesBox.TryDecrypt(passKey, passBlob, out master) && MasterCheckOk(master, checkBlob);
                }
                finally
                {
                    Array.Clear(passKey, 0, passKey.Length);
                    if (master != null) Array.Clear(master, 0, master.Length);
                }
            }
            catch { return false; }
        }

        private static bool MasterCheckOk(byte[] master, byte[] checkBlob)
        {
            byte[] check;
            return AesBox.TryDecrypt(master, checkBlob, out check)
                && check != null && check.Length == 12 && Encoding.UTF8.GetString(check) == "ET-KEY-CHECK";
        }

        // Changement de phrase de recuperation (parametres, role gerant).
        // Meme regle qu'a la creation : 12 mots de la liste interne.
        public static void ChangeRecoveryPassphrase(string dataDir, string newPassphrase)
        {
            if (!Unlocked || MasterKey == null) throw new InvalidOperationException("Coffre ferme.");
            if (!IsValidPassphrase(newPassphrase))
                throw new Exception("La phrase de recuperation doit etre composee des 12 mots generes par le logiciel (separes par des espaces).");
            WriteKeyFile(dataDir, (byte[])MasterKey.Clone(), NormalizePassphrase(newPassphrase));
            UnlockedWithPassphrase = false;
        }

        // Phrase de recuperation de 12 mots tires par rejet uniforme (m1)
        // d'une liste de 232 mots francais sans accent (> 94 bits d'entropie).
        public static string GeneratePassphrase()
        {
            int count = PassWords.Length;
            int limit = (65536 / count) * count;
            byte[] buf = new byte[32];
            StringBuilder sb = new StringBuilder();
            using (var rng = new RNGCryptoServiceProvider())
            {
                int pos = buf.Length;
                for (int i = 0; i < 12; i++)
                {
                    int val;
                    do
                    {
                        if (pos + 2 > buf.Length)
                        {
                            rng.GetBytes(buf);
                            pos = 0;
                        }
                        val = (buf[pos] << 8) | buf[pos + 1];
                        pos += 2;
                    } while (val >= limit);
                    if (i > 0) sb.Append(' ');
                    sb.Append(PassWords[val % count]);
                }
            }
            return sb.ToString();
        }

        // Normalise une phrase tapee (casse, accents et espaces multiples ignores).
        public static string NormalizePassphrase(string phrase)
        {
            if (phrase == null) return "";
            string lowered = phrase.Trim().ToLowerInvariant()
                .Replace("œ", "oe").Replace("æ", "ae");
            string formD = lowered.Normalize(NormalizationForm.FormD);
            StringBuilder clean = new StringBuilder(formD.Length);
            for (int i = 0; i < formD.Length; i++)
            {
                System.Globalization.UnicodeCategory cat = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(formD[i]);
                if (cat != System.Globalization.UnicodeCategory.NonSpacingMark)
                    clean.Append(formD[i]);
            }
            string[] parts = clean.ToString().Split(new char[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            StringBuilder sb = new StringBuilder();
            foreach (string p in parts)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(p);
            }
            return sb.ToString();
        }

        // Une phrase tapee est valide si elle fait 12 mots, tous dans la liste.
        public static bool IsValidPassphrase(string phrase)
        {
            string norm = NormalizePassphrase(phrase);
            if (norm.Length == 0) return false;
            string[] parts = norm.Split(' ');
            if (parts.Length != 12) return false;
            foreach (string p in parts)
                if (Array.IndexOf(PassWords, p) < 0) return false;
            return true;
        }

        // Petit coffre pour secrets applicatifs (cle IA, accès fournisseurs) :
        // chiffre avec la cle maitresse, stockable en base64 dans les données.
        public static string EncryptString(string plain)
        {
            if (!Unlocked || MasterKey == null) throw new InvalidOperationException("Coffre ferme.");
            return Convert.ToBase64String(AesBox.Encrypt(MasterKey, Encoding.UTF8.GetBytes(plain ?? "")));
        }

        public static string DecryptString(string blob)
        {
            if (string.IsNullOrEmpty(blob)) return "";
            if (!Unlocked || MasterKey == null) throw new InvalidOperationException("Coffre ferme.");
            byte[] plain;
            if (!AesBox.TryDecrypt(MasterKey, Convert.FromBase64String(blob), out plain)) return "";
            return Encoding.UTF8.GetString(plain);
        }
        // Liste de 256 mots francais courts, distincts, sans accent, ASCII :
        // evite les problemes de clavier/casse a la saisie de recuperation.
        private static readonly string[] PassWords = new string[]
        {
            "abricot", "acajou", "acore", "agrume", "aigle", "aimant", "amande", "ambre",
            "ancre", "anemone", "antilope", "arbre", "argile", "armure", "aster", "atelier",
            "aubaine", "audace", "automne", "aval", "avenir", "azur", "bague", "balcon",
            "bambou", "barque", "bateau", "baudrier", "berceau", "belette", "bienfait", "billet",
            "biscuit", "blason", "ble", "bloc", "bois", "bonbon", "bosquet", "bottine",
            "boucle", "boussole", "bracelet", "branche", "brevet", "brise", "brosse", "bulle",
            "cabane", "cabine", "cadeau", "caillou", "calme", "canal", "caravane", "carbone",
            "carte", "cascade", "ceinture", "ceramique", "chaise", "chanson", "chapeau", "charbon",
            "chardon", "chemin", "cheveu", "chene", "cigale", "cintre", "cirque", "citadelle",
            "citron", "clairiere", "cloche", "cocon", "coffre", "colibri", "colline", "compas",
            "concert", "corail", "corbeille", "corniche", "coussin", "couture", "crayon", "creme",
            "cuillere", "cuivre", "cygne", "dahlia", "dauphin", "decor", "delice", "dentelle",
            "diamant", "digue", "dolmen", "domino", "drapeau", "dune", "echarpe", "ecluse",
            "effort", "elan", "elastique", "emeraude", "encens", "encre", "envol", "epee",
            "equilibre", "escargot", "espace", "essaim", "estuaire", "etoile", "eucalyptus", "facteur",
            "faisan", "farine", "faucon", "fenetre", "ferme", "fetu", "fichier", "figurine",
            "flamant", "flocon", "fontaine", "foret", "fourmi", "fraisier", "frelon", "fusee",
            "galerie", "galet", "garance", "gargouille", "gateau", "gaufre", "gazelle", "geranium",
            "geyser", "girafe", "glacon", "goeland", "gondole", "goutte", "goyave", "graine",
            "grappe", "grece", "grille", "grive", "guimauve", "guitare", "harpe", "hameau",
            "helice", "herbage", "hermine", "heros", "hibou", "houblon", "houx", "hublot",
            "humour", "hutte", "ibis", "iceberg", "iguane", "impair", "indice", "indigo",
            "insecte", "ivoire", "jasmin", "joug", "joyau", "kaki", "kayak", "kimono",
            "koala", "lagon", "lanterne", "laurier", "lavande", "lilas", "livre", "loutre",
            "lucide", "luciole", "luge", "luth", "lyre", "macaron", "maison", "mandarine",
            "mangue", "manoir", "marin", "martinet", "mauve", "meduse", "melodie", "menthe",
            "mercure", "mesange", "metro", "miel", "mimosa", "mineral", "miroir", "mistral",
            "moineau", "moisson", "molaire", "monarque", "montagne", "moraine", "mouette", "moulin",
            "mousse", "muguet", "muraille", "musique", "nacre", "narcisse", "navire", "nectar",
        };
    }
}
