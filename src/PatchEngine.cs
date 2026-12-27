// Zyg00 · Fallout: London Türkçe Yama · Evrensel Kurucu Motoru (Saf .NET Framework 4.x)
// Sıfır harici DLL, sıfır geçici EXE, sıfır ağ çağrısı.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace FolonTRKurucu
{
    internal sealed class TargetSpec
    {
        public string RelPath;
        public string Kind;
        public string Ba2Name;
        public string Ba2Entry;
        public string BaseSha256;
        public string TargetSha256;
    }

    internal sealed class ManifestData
    {
        public readonly Dictionary<string, string> Ba2Hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly List<TargetSpec> Targets = new List<TargetSpec>();
        public readonly Dictionary<string, TargetSpec> TargetByRel = new Dictionary<string, TargetSpec>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, Dictionary<string, string>> KnownTr = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        public static ManifestData Parse(string text)
        {
            ManifestData m = new ManifestData();
            using (StringReader sr = new StringReader(text))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    if (line.Length == 0 || line[0] == '#') continue;
                    string[] p = line.Split('\t');
                    if (p[0] == "BA2" && p.Length >= 3)
                    {
                        m.Ba2Hashes[p[1]] = p[2].ToLowerInvariant();
                    }
                    else if (p[0] == "TARGET" && p.Length >= 7)
                    {
                        TargetSpec t = new TargetSpec
                        {
                            RelPath = p[1],
                            Kind = p[2],
                            Ba2Name = p[3],
                            Ba2Entry = p[4],
                            BaseSha256 = p[5].ToLowerInvariant(),
                            TargetSha256 = p[6].ToLowerInvariant()
                        };
                        m.Targets.Add(t);
                        m.TargetByRel[t.RelPath] = t;
                    }
                    else if (p[0] == "KNOWN_TR" && p.Length >= 4)
                    {
                        Dictionary<string, string> map;
                        if (!m.KnownTr.TryGetValue(p[1], out map))
                        {
                            map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                            m.KnownTr[p[1]] = map;
                        }
                        map[p[2].ToLowerInvariant()] = p[3];
                    }
                }
            }
            if (m.Targets.Count != 8)
                throw new InvalidDataException("Manifest hedef sayısı geçersiz: " + m.Targets.Count);
            return m;
        }
    }

    internal sealed class Ba2Reader : IDisposable
    {
        private readonly FileStream _fs;
        private readonly BinaryReader _br;
        private readonly Dictionary<string, int> _entries = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public Ba2Reader(string path)
        {
            _fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            _br = new BinaryReader(_fs, Encoding.ASCII);
            byte[] magic = _br.ReadBytes(4);
            if (magic.Length != 4 || magic[0] != 'B' || magic[1] != 'T' || magic[2] != 'D' || magic[3] != 'X')
                throw new InvalidDataException("Geçersiz BA2 başlığı: " + Path.GetFileName(path));
            uint ver = _br.ReadUInt32();
            byte[] kind = _br.ReadBytes(4);
            uint count = _br.ReadUInt32();
            long nameTableOff = (long)_br.ReadUInt64();
            if (ver != 1 || kind[0] != 'G' || kind[1] != 'N' || kind[2] != 'R' || kind[3] != 'L')
                throw new InvalidDataException("Desteklenmeyen BA2 türü: " + Path.GetFileName(path));
            if (nameTableOff <= 0 || nameTableOff >= _fs.Length)
                throw new InvalidDataException("BA2 ad tablosu eksik: " + Path.GetFileName(path));

            _fs.Seek(nameTableOff, SeekOrigin.Begin);
            byte[] namesRaw = _br.ReadBytes((int)(_fs.Length - nameTableOff));
            int pos = 0;
            for (int i = 0; i < (int)count; i++)
            {
                if (pos + 2 > namesRaw.Length)
                    throw new InvalidDataException("BA2 ad tablosu bozuk.");
                int len = namesRaw[pos] | (namesRaw[pos + 1] << 8);
                pos += 2;
                if (pos + len > namesRaw.Length)
                    throw new InvalidDataException("BA2 ad tablosu kesik.");
                string name = Encoding.GetEncoding(1252).GetString(namesRaw, pos, len).Replace('\\', '/').ToLowerInvariant();
                pos += len;
                if (!_entries.ContainsKey(name))
                    _entries[name] = i;
            }
        }

        public byte[] ReadEntry(string entryName)
        {
            int idx;
            string key = entryName.Replace('\\', '/').ToLowerInvariant();
            if (!_entries.TryGetValue(key, out idx))
                return null;
            _fs.Seek(24L + 36L * idx, SeekOrigin.Begin);
            _br.ReadUInt32();
            _br.ReadBytes(4);
            _br.ReadUInt32();
            _br.ReadUInt32();
            long offset = (long)_br.ReadUInt64();
            uint packedSize = _br.ReadUInt32();
            uint unpackedSize = _br.ReadUInt32();
            _br.ReadUInt32();

            _fs.Seek(offset, SeekOrigin.Begin);
            uint toRead = packedSize != 0 ? packedSize : unpackedSize;
            byte[] raw = _br.ReadBytes((int)toRead);
            if (raw.Length != (int)toRead)
                throw new InvalidDataException("BA2 girdi verisi eksik: " + entryName);
            if (packedSize != 0)
                return ZlibPure.Decompress(raw, (int)unpackedSize);
            return raw;
        }

        public void Dispose()
        {
            _br.Dispose();
            _fs.Dispose();
        }
    }

    internal sealed class CheckReport
    {
        public string Status; // GREEN, YELLOW, RED
        public string Detail;
        public string ReviewHash;
        public string IniStatus; // OK, MISSING, UNKNOWN
        public bool AlreadyInstalled;
        public bool PendingTx;
        public string FallbackF4DataDir;
        public readonly List<string> YellowReasons = new List<string>();
        public readonly Dictionary<string, string> SourceLocation = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, string> LiveHashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    internal sealed class OpResult
    {
        public int ExitCode; // 0=OK, 2=RED/ERR, 3=YELLOW_NEEDS_CONSENT
        public string Message;
        public string IniStatus;
        public bool AlreadyInstalled;
        public bool FilesApplied;
    }

    internal static class PatchEngine
    {
        public const string StateDirName = ".FalloutLondon-TR";
        public const string PakFileName = "FolonTR.pak";
        private const string ExpectedPakSha256 = "adcae96d7729789fc90d8e38a128b4e0eb59f9711f25bf685042c1b934f89012";
        private const string BackupManifestName = "backup_manifest.tsv";
        public const string TxStateName = "tx.state";
        private const string LockFileName = "install.lock";
        public static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        private static ManifestData _cachedManifest;
        private static bool _pakVerified;
        private static Dictionary<string, Tuple<uint, uint>> _pakIndex;

        public static string GetPakPath()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, PakFileName);
        }

        public static void EnsurePakVerified()
        {
            if (_pakVerified && _pakIndex != null) return;
            string pakPath = GetPakPath();
            if (!File.Exists(pakPath))
                throw new FileNotFoundException(
                    "FolonTR.pak veri dosyası kurucunun yanında bulunamadı. Lütfen ZIP arşivinin tamamını bir klasöre çıkarıp kurucuyu oradan çalıştırın.");
            string actual = Sha256File(pakPath);
            if (!string.Equals(actual, ExpectedPakSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("FolonTR.pak veri dosyası bozuk veya değiştirilmiş (SHA-256 doğrulaması başarısız).");

            Dictionary<string, Tuple<uint, uint>> idx = new Dictionary<string, Tuple<uint, uint>>(StringComparer.OrdinalIgnoreCase);
            using (FileStream fs = new FileStream(pakPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (BinaryReader br = new BinaryReader(fs, Encoding.UTF8))
            {
                string magic = Encoding.ASCII.GetString(br.ReadBytes(8));
                if (magic != "FLPAK001")
                    throw new InvalidDataException("Geçersiz FolonTR.pak başlığı.");
                uint count = br.ReadUInt32();
                for (uint i = 0; i < count; i++)
                {
                    int nlen = br.ReadUInt16();
                    string name = Encoding.UTF8.GetString(br.ReadBytes(nlen));
                    uint off = br.ReadUInt32();
                    uint sz = br.ReadUInt32();
                    idx[name] = Tuple.Create(off, sz);
                }
            }
            _pakIndex = idx;
            _pakVerified = true;
        }

        public static byte[] ReadPakBytes(string entryName)
        {
            EnsurePakVerified();
            Tuple<uint, uint> loc;
            if (!_pakIndex.TryGetValue(entryName, out loc))
                throw new InvalidDataException("FolonTR.pak içinde girdi bulunamadı: " + entryName);
            using (FileStream fs = new FileStream(GetPakPath(), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                fs.Seek(loc.Item1, SeekOrigin.Begin);
                byte[] buf = new byte[loc.Item2];
                ReadExact(fs, buf, 0, (int)loc.Item2);
                return buf;
            }
        }

        public static Stream OpenPakGzip(string entryName)
        {
            byte[] raw = ReadPakBytes(entryName);
            return new GZipStream(new MemoryStream(raw, false), CompressionMode.Decompress, false);
        }

        public static Stream OpenEmbedded(string resName)
        {
            Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resName);
            if (s == null)
                throw new InvalidDataException("Gömülü kaynak bulunamadı: " + resName);
            return s;
        }

        public static string ReadEmbeddedText(string resName)
        {
            using (Stream s = OpenEmbedded(resName))
            using (StreamReader sr = new StreamReader(s, Utf8NoBom))
                return sr.ReadToEnd();
        }

        public static ManifestData GetManifest()
        {
            if (_cachedManifest == null)
            {
                byte[] raw = ReadPakBytes("manifest.tsv");
                _cachedManifest = ManifestData.Parse(Utf8NoBom.GetString(raw));
            }
            return _cachedManifest;
        }

        public static string Sha256File(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024))
            using (SHA256 sha = SHA256.Create())
                return ToHex(sha.ComputeHash(fs));
        }

        public static string Sha256Bytes(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
                return ToHex(sha.ComputeHash(data));
        }

        private static byte[] Sha256Raw(byte[] data, int offset, int count)
        {
            using (SHA256 sha = SHA256.Create())
                return sha.ComputeHash(data, offset, count);
        }

        private static bool Prefix8Equal(byte[] a, byte[] b)
        {
            for (int i = 0; i < 8; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        private static string ToHex(byte[] bytes)
        {
            StringBuilder sb = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++)
                sb.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        private static string SafeJoin(string baseDir, string relPath)
        {
            string normRel = relPath.Replace('/', Path.DirectorySeparatorChar);
            if (Path.IsPathRooted(normRel) || normRel.Contains(".."))
                throw new InvalidDataException("Güvenli olmayan göreli yol: " + relPath);
            string fullBase = Path.GetFullPath(baseDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string fullTarget = Path.GetFullPath(Path.Combine(fullBase, normRel));
            if (!fullTarget.StartsWith(fullBase, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Yol sınır dışına taşıyor: " + relPath);
            return fullTarget;
        }

        public static string CheckFallout4IniReadOnly()
        {
            try
            {
                string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (string.IsNullOrEmpty(docs)) return "UNKNOWN";
                string iniDir = Path.Combine(docs, "My Games", "Fallout4");
                string f4Ini = Path.Combine(iniDir, "Fallout4.ini");
                string f4Custom = Path.Combine(iniDir, "Fallout4Custom.ini");
                if (!File.Exists(f4Ini) && !File.Exists(f4Custom))
                    return "MISSING";

                int? val = ReadIniArchiveInvalidate(f4Ini);
                int? customVal = ReadIniArchiveInvalidate(f4Custom);
                if (customVal.HasValue) val = customVal;
                return (val.HasValue && val.Value == 1) ? "OK" : "MISSING";
            }
            catch
            {
                return "UNKNOWN";
            }
        }

        private static int? ReadIniArchiveInvalidate(string path)
        {
            if (!File.Exists(path)) return null;
            bool inArchive = false;
            int? result = null;
            foreach (string rawLine in File.ReadAllLines(path))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;
                if (line[0] == '[' && line[line.Length - 1] == ']')
                {
                    inArchive = string.Equals(line, "[Archive]", StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                if (inArchive)
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0)
                    {
                        string k = line.Substring(0, eq).Trim();
                        string v = line.Substring(eq + 1).Trim();
                        if (string.Equals(k, "bInvalidateOlderFiles", StringComparison.OrdinalIgnoreCase))
                        {
                            int n;
                            if (int.TryParse(v, out n)) result = n;
                        }
                    }
                }
            }
            return result;
        }

        // -------------------- Auto-Detection (Steam + GOG, read-only) --------------------

        private static List<string> EnumerateCandidateDataDirs()
        {
            List<string> dirs = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            Action<string> addDataDir = (dir) =>
            {
                if (string.IsNullOrWhiteSpace(dir)) return;
                try
                {
                    string full = Path.GetFullPath(dir).TrimEnd('\\', '/');
                    if (Directory.Exists(full) && seen.Add(full))
                        dirs.Add(full);
                }
                catch { }
            };

            List<string> steamRoots = new List<string>();
            TryAddRegistryString(steamRoots, Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath");
            TryAddRegistryString(steamRoots, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
            TryAddRegistryString(steamRoots, Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath");
            steamRoots.Add(@"C:\Program Files (x86)\Steam");
            steamRoots.Add(@"C:\Program Files\Steam");

            HashSet<string> libRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string sr in steamRoots)
            {
                if (string.IsNullOrWhiteSpace(sr) || !Directory.Exists(sr)) continue;
                libRoots.Add(sr);
                string vdf = Path.Combine(sr, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    try
                    {
                        string content = File.ReadAllText(vdf, Encoding.UTF8);
                        foreach (Match m in Regex.Matches(content, "\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase))
                        {
                            string p = m.Groups[1].Value.Replace("\\\\", "\\");
                            if (Directory.Exists(p)) libRoots.Add(p);
                        }
                    }
                    catch { }
                }
            }

            foreach (string lib in libRoots)
            {
                addDataDir(Path.Combine(lib, "steamapps", "common", "Fallout 4", "Data"));
                addDataDir(Path.Combine(lib, "steamapps", "common", "Fallout London", "Data"));
            }

            string[] gogKeys = new[]
            {
                @"SOFTWARE\WOW6432Node\GOG.com\Games",
                @"SOFTWARE\GOG.com\Games"
            };
            foreach (string keyPath in gogKeys)
            {
                try
                {
                    using (RegistryKey rk = Registry.LocalMachine.OpenSubKey(keyPath))
                    {
                        if (rk == null) continue;
                        foreach (string subName in rk.GetSubKeyNames())
                        {
                            using (RegistryKey sub = rk.OpenSubKey(subName))
                            {
                                if (sub == null) continue;
                                string gname = (sub.GetValue("gameName") as string) ?? "";
                                string gpath = (sub.GetValue("path") as string) ?? "";
                                if (gname.IndexOf("Fallout 4", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    gname.IndexOf("Fallout London", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    gpath.IndexOf("Fallout 4", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    gpath.IndexOf("Fallout London", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    if (!string.IsNullOrWhiteSpace(gpath))
                                        addDataDir(Path.Combine(gpath, "Data"));
                                }
                            }
                        }
                    }
                }
                catch { }
            }

            addDataDir(@"C:\GOG Games\Fallout 4 GOTY\Data");
            addDataDir(@"C:\GOG Games\Fallout 4\Data");
            addDataDir(@"C:\GOG Games\Fallout London\Data");
            addDataDir(@"C:\Program Files (x86)\GOG Galaxy\Games\Fallout 4 GOTY\Data");
            addDataDir(@"C:\Program Files (x86)\GOG Galaxy\Games\Fallout 4\Data");

            return dirs;
        }

        private static void TryAddRegistryString(List<string> list, RegistryKey root, string subKey, string valueName)
        {
            try
            {
                using (RegistryKey rk = root.OpenSubKey(subKey))
                {
                    if (rk == null) return;
                    string v = rk.GetValue(valueName) as string;
                    if (!string.IsNullOrWhiteSpace(v))
                        list.Add(v.Replace('/', '\\'));
                }
            }
            catch { }
        }

        public static string DetectBestDirectory()
        {
            ManifestData manifest = GetManifest();
            List<string> candidates = EnumerateCandidateDataDirs();
            string bestGreen = null;
            string bestYellow = null;
            string bestFallback = null;

            foreach (string dir in candidates)
            {
                string esmPath = Path.Combine(dir, "LondonWorldSpace.esm");
                if (!File.Exists(esmPath)) continue;
                if (bestFallback == null) bestFallback = dir;
                try
                {
                    CheckReport rep = EvaluateDirectory(dir, manifest);
                    if (rep.Status == "GREEN" && bestGreen == null) { bestGreen = dir; break; }
                    if (rep.Status == "YELLOW" && bestYellow == null) bestYellow = dir;
                }
                catch { }
            }
            return bestGreen ?? bestYellow ?? bestFallback ?? "";
        }

        // -------------------- Verification (GREEN / YELLOW / RED) --------------------

        private static string FindFallbackF4InterfaceDir(string targetDataDir, ManifestData manifest)
        {
            List<string> searchDirs = new List<string>();
            try
            {
                DirectoryInfo di = new DirectoryInfo(targetDataDir);
                if (di.Parent != null)
                {
                    searchDirs.Add(di.Parent.FullName);
                    searchDirs.Add(Path.Combine(di.Parent.FullName, "Data"));
                    if (di.Parent.Parent != null)
                        searchDirs.Add(Path.Combine(di.Parent.Parent.FullName, "Data"));
                }
            }
            catch { }

            searchDirs.AddRange(EnumerateCandidateDataDirs());

            string expectedBa2Hash;
            manifest.Ba2Hashes.TryGetValue("Fallout4 - Interface.ba2", out expectedBa2Hash);

            string secondBest = null;
            foreach (string d in searchDirs)
            {
                try
                {
                    if (string.Equals(Path.GetFullPath(d).TrimEnd('\\'), Path.GetFullPath(targetDataDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                        continue;
                }
                catch { continue; }
                string ba2 = Path.Combine(d, "Fallout4 - Interface.ba2");
                if (!File.Exists(ba2)) continue;
                if (!string.IsNullOrEmpty(expectedBa2Hash))
                {
                    try
                    {
                        if (string.Equals(Sha256File(ba2), expectedBa2Hash, StringComparison.OrdinalIgnoreCase))
                            return d;
                    }
                    catch { }
                }
                if (secondBest == null) secondBest = d;
            }
            return secondBest;
        }

        public static CheckReport EvaluateDirectory(string targetDataDir, ManifestData manifest)
        {
            CheckReport rep = new CheckReport();
            rep.IniStatus = CheckFallout4IniReadOnly();

            if (string.IsNullOrWhiteSpace(targetDataDir) || !Directory.Exists(targetDataDir))
            {
                rep.Status = "RED";
                rep.Detail = "Seçilen klasör bulunamadı.";
                return rep;
            }

            string stateDir = Path.Combine(targetDataDir, StateDirName);
            rep.PendingTx = File.Exists(Path.Combine(stateDir, TxStateName));
            Dictionary<string, BackupEntry> pendingMap = new Dictionary<string, BackupEntry>(StringComparer.OrdinalIgnoreCase);
            if (rep.PendingTx)
            {
                string bkManPath = Path.Combine(stateDir, BackupManifestName);
                string bkRoot = Path.Combine(stateDir, "backups");
                List<BackupEntry> pEntries = ReadBackupManifest(bkManPath);
                if (pEntries.Count == 0)
                {
                    rep.Status = "RED";
                    rep.Detail = "Yarım kalan işlem tespit edildi ancak yedek listesi (backup_manifest.tsv) eksik veya bozuk.";
                    return rep;
                }
                foreach (BackupEntry pe in pEntries)
                {
                    if (pe.Action == "EXISTED")
                    {
                        string bp = SafeJoin(bkRoot, pe.RelPath);
                        if (!File.Exists(bp) || !string.Equals(Sha256File(bp), pe.OrigSha256, StringComparison.OrdinalIgnoreCase))
                        {
                            rep.Status = "RED";
                            rep.Detail = "Yarım kalan işlem kurtarma yedeği eksik veya bozuk: " + pe.RelPath;
                            return rep;
                        }
                    }
                    pendingMap[pe.RelPath] = pe;
                }
            }

            // 1. Verify LondonWorldSpace.esm
            TargetSpec esmSpec = manifest.TargetByRel["LondonWorldSpace.esm"];
            string esmPath = SafeJoin(targetDataDir, esmSpec.RelPath);
            string esmBackupPath = SafeJoin(Path.Combine(stateDir, "backups"), esmSpec.RelPath);
            bool hasValidEsmBackup = File.Exists(esmBackupPath) &&
                                     string.Equals(Sha256File(esmBackupPath), esmSpec.BaseSha256, StringComparison.OrdinalIgnoreCase);

            string esmHash;
            string esmMode;
            if (rep.PendingTx && hasValidEsmBackup)
            {
                esmHash = esmSpec.BaseSha256;
                rep.LiveHashes[esmSpec.RelPath] = File.Exists(esmPath) ? Sha256File(esmPath) : "";
                esmMode = "RECOVER_PENDING";
                rep.SourceLocation[esmSpec.RelPath] = "BACKUP";
            }
            else
            {
                if (!File.Exists(esmPath))
                {
                    rep.Status = "RED";
                    rep.Detail = "LondonWorldSpace.esm dosyası bu klasörde bulunamadı. Fallout: London kurulu Data (veya MO2/Vortex mod) klasörünü seçin.";
                    return rep;
                }
                FileInfo esmFi = new FileInfo(esmPath);
                if (esmFi.Length == 0)
                {
                    rep.Status = "RED";
                    rep.Detail = "LondonWorldSpace.esm dosyası boş veya okunamıyor.";
                    return rep;
                }

                esmHash = Sha256File(esmPath);
                rep.LiveHashes[esmSpec.RelPath] = esmHash;

                if (string.Equals(esmHash, esmSpec.BaseSha256, StringComparison.OrdinalIgnoreCase))
                {
                    esmMode = "CLEAN";
                    rep.SourceLocation[esmSpec.RelPath] = "LIVE";
                }
                else if (string.Equals(esmHash, esmSpec.TargetSha256, StringComparison.OrdinalIgnoreCase))
                {
                    esmMode = "INSTALLED";
                    rep.SourceLocation[esmSpec.RelPath] = hasValidEsmBackup ? "BACKUP" : "ALREADY_INSTALLED";
                }
                else
                {
                    Dictionary<string, string> knownEsm;
                    string knownVer = null;
                    if (manifest.KnownTr.TryGetValue(esmSpec.RelPath, out knownEsm))
                        knownEsm.TryGetValue(esmHash, out knownVer);

                    if (!string.IsNullOrEmpty(knownVer))
                    {
                        if (hasValidEsmBackup)
                        {
                            esmMode = "KNOWN_TR";
                            rep.SourceLocation[esmSpec.RelPath] = "BACKUP";
                        }
                        else
                        {
                            rep.Status = "RED";
                            rep.Detail = "Önceki bir Türkçe yama kurulumu tespit edildi ancak orijinal İngilizce LondonWorldSpace.esm yedeği bulunamadı. Güncellemek için önce eski yamayı kaldırın veya Steam/GOG dosya doğrulama ile orijinal dosyayı geri yükleyin.";
                            return rep;
                        }
                    }
                    else
                    {
                        rep.Status = "RED";
                        rep.Detail = "LondonWorldSpace.esm desteklenen Fallout: London sürümüyle eşleşmiyor (uyumsuz veya değiştirilmiş dosya).";
                        return rep;
                    }
                }
            }

            // 2. Open and inspect BA2 archives (read-only)
            Dictionary<string, Ba2Reader> ba2Readers = new Dictionary<string, Ba2Reader>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> ba2ResolvedPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                foreach (string ba2Name in new[] { "Fallout4 - Interface.ba2", "LondonWorldSpace - Interface.ba2" })
                {
                    string localBa2 = Path.Combine(targetDataDir, ba2Name);
                    string chosenBa2 = null;
                    bool usedFallback = false;

                    if (File.Exists(localBa2))
                    {
                        chosenBa2 = localBa2;
                    }
                    else if (string.Equals(ba2Name, "Fallout4 - Interface.ba2", StringComparison.OrdinalIgnoreCase))
                    {
                        string fbDir = FindFallbackF4InterfaceDir(targetDataDir, manifest);
                        if (!string.IsNullOrEmpty(fbDir))
                        {
                            chosenBa2 = Path.Combine(fbDir, ba2Name);
                            rep.FallbackF4DataDir = fbDir;
                            usedFallback = true;
                        }
                    }

                    if (!string.IsNullOrEmpty(chosenBa2) && File.Exists(chosenBa2))
                    {
                        ba2ResolvedPaths[ba2Name] = chosenBa2;
                        string actualBa2Hash = Sha256File(chosenBa2);
                        string expectedBa2Hash = manifest.Ba2Hashes[ba2Name];
                        if (!string.Equals(actualBa2Hash, expectedBa2Hash, StringComparison.OrdinalIgnoreCase))
                        {
                            rep.YellowReasons.Add(ba2Name + " (farklı arşiv özeti)");
                        }
                        if (usedFallback)
                        {
                            rep.YellowReasons.Add("Fallout4 - Interface.ba2 (harici Fallout 4 Data klasöründen salt-okunur)");
                        }
                        try
                        {
                            ba2Readers[ba2Name] = new Ba2Reader(chosenBa2);
                        }
                        catch (Exception ex)
                        {
                            rep.Status = "RED";
                            rep.Detail = ba2Name + " arşivi okunamadı veya bozuk: " + ex.Message;
                            return rep;
                        }
                    }
                }

                // 3. Verify all 7 auxiliary files
                bool all8Installed = (esmMode == "INSTALLED");
                StringBuilder reviewInput = new StringBuilder();
                reviewInput.Append(Path.GetFullPath(targetDataDir).ToLowerInvariant()).Append('|').Append(esmHash).Append('|');

                foreach (TargetSpec t in manifest.Targets)
                {
                    if (t.Kind == "ESM") continue;

                    string livePath = SafeJoin(targetDataDir, t.RelPath);
                    string liveHash = null;
                    if (File.Exists(livePath))
                    {
                        liveHash = Sha256File(livePath);
                        rep.LiveHashes[t.RelPath] = liveHash;
                        if (!string.Equals(liveHash, t.TargetSha256, StringComparison.OrdinalIgnoreCase))
                            all8Installed = false;

                        bool isClean = string.Equals(liveHash, t.BaseSha256, StringComparison.OrdinalIgnoreCase);
                        bool isCur = string.Equals(liveHash, t.TargetSha256, StringComparison.OrdinalIgnoreCase);
                        bool isKnownTr = manifest.KnownTr.ContainsKey(t.RelPath) && manifest.KnownTr[t.RelPath].ContainsKey(liveHash);
                        bool isPendingRecoverable = rep.PendingTx && pendingMap.ContainsKey(t.RelPath);

                        if (!isClean && !isCur && !isKnownTr && !isPendingRecoverable)
                        {
                            rep.YellowReasons.Add(t.RelPath + " (üçüncü taraf gevşek dosya yedeklenip değiştirilecek)");
                        }
                    }
                    else
                    {
                        all8Installed = false;
                    }

                    string srcLoc = null;
                    if (liveHash != null && string.Equals(liveHash, t.BaseSha256, StringComparison.OrdinalIgnoreCase))
                    {
                        srcLoc = "LIVE";
                    }
                    else
                    {
                        string bkPath = SafeJoin(Path.Combine(stateDir, "backups"), t.RelPath);
                        if (File.Exists(bkPath) && string.Equals(Sha256File(bkPath), t.BaseSha256, StringComparison.OrdinalIgnoreCase))
                        {
                            srcLoc = "BACKUP";
                        }
                        else
                        {
                            Ba2Reader reader;
                            if (ba2Readers.TryGetValue(t.Ba2Name, out reader))
                            {
                                byte[] extracted = reader.ReadEntry(t.Ba2Entry);
                                if (extracted != null && string.Equals(Sha256Bytes(extracted), t.BaseSha256, StringComparison.OrdinalIgnoreCase))
                                {
                                    srcLoc = "BA2:" + ba2ResolvedPaths[t.Ba2Name];
                                }
                            }
                        }
                    }

                    if (srcLoc == null)
                    {
                        rep.Status = "RED";
                        rep.Detail = t.RelPath + " için doğrulanmış İngilizce kaynak bulunamadı (" + t.Ba2Name + " eksik veya uyumsuz).";
                        return rep;
                    }

                    rep.SourceLocation[t.RelPath] = srcLoc;
                    reviewInput.Append(t.RelPath).Append('=').Append(liveHash ?? "NONE").Append(';').Append(srcLoc).Append('|');
                }

                if (!ba2ResolvedPaths.ContainsKey("Fallout4 - Interface.ba2"))
                    rep.YellowReasons.Add("Fallout4 - Interface.ba2 klasörde yok (gevşek İngilizce dosyalar kullanılacak)");
                if (!ba2ResolvedPaths.ContainsKey("LondonWorldSpace - Interface.ba2"))
                    rep.YellowReasons.Add("LondonWorldSpace - Interface.ba2 klasörde yok (gevşek İngilizce dosyalar kullanılacak)");

                rep.AlreadyInstalled = all8Installed;

                if (rep.YellowReasons.Count == 0)
                {
                    rep.Status = "GREEN";
                    rep.Detail = all8Installed
                        ? "Fallout: London Türkçe yaması zaten kurulu ve 8 dosya doğrulandı."
                        : "Tam uyum. LondonWorldSpace.esm, Interface BA2 arşivleri ve 8 yama kaynağı doğrulandı.";
                    rep.ReviewHash = "";
                }
                else
                {
                    rep.Status = "YELLOW";
                    string reasons = string.Join(", ", rep.YellowReasons.ToArray());
                    reviewInput.Append(reasons);
                    rep.ReviewHash = Sha256Bytes(Utf8NoBom.GetBytes(reviewInput.ToString()));
                    rep.Detail = reasons;
                }
                return rep;
            }
            finally
            {
                foreach (Ba2Reader r in ba2Readers.Values)
                    r.Dispose();
            }
        }

        // -------------------- Backup, Recovery & Atomic Swap --------------------

        private sealed class BackupEntry
        {
            public string Action; // EXISTED or CREATED
            public string RelPath;
            public string OrigSha256;
        }

        private static List<BackupEntry> ReadBackupManifest(string path)
        {
            List<BackupEntry> list = new List<BackupEntry>();
            if (!File.Exists(path)) return list;
            foreach (string line in File.ReadAllLines(path, Utf8NoBom))
            {
                if (string.IsNullOrWhiteSpace(line) || line[0] == '#') continue;
                string[] p = line.Split('\t');
                if (p.Length >= 2)
                {
                    list.Add(new BackupEntry
                    {
                        Action = p[0],
                        RelPath = p[1],
                        OrigSha256 = p.Length >= 3 ? p[2].Trim().ToLowerInvariant() : ""
                    });
                }
            }
            return list;
        }

        private static void WriteBackupManifest(string path, List<BackupEntry> entries)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Fallout London TR Backup Manifest");
            foreach (BackupEntry e in entries)
                sb.Append(e.Action).Append('\t').Append(e.RelPath).Append('\t').AppendLine(e.OrigSha256 ?? "");
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), Utf8NoBom);
            if (File.Exists(path))
                File.Replace(tmp, path, null);
            else
                File.Move(tmp, path);
        }

        private static void AtomicReplaceFile(string stagedPath, string targetPath)
        {
            string dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            string tempInTargetDir = targetPath + ".folontr.tmp";
            if (File.Exists(tempInTargetDir))
                File.Delete(tempInTargetDir);
            File.Copy(stagedPath, tempInTargetDir, true);
            try
            {
                if (File.Exists(targetPath))
                    File.Replace(tempInTargetDir, targetPath, null);
                else
                    File.Move(tempInTargetDir, targetPath);
            }
            catch
            {
                try { if (File.Exists(tempInTargetDir)) File.Delete(tempInTargetDir); } catch { }
                throw;
            }
        }

        private static void RollbackFromBackups(string targetDataDir, string stateDir, bool verifyAfter, Action<string> log)
        {
            if (log != null) log("RECOVER");
            string manifestPath = Path.Combine(stateDir, BackupManifestName);
            string backupsDir = Path.Combine(stateDir, "backups");
            List<BackupEntry> entries = ReadBackupManifest(manifestPath);

            foreach (BackupEntry e in entries)
            {
                string livePath = SafeJoin(targetDataDir, e.RelPath);
                if (e.Action == "EXISTED")
                {
                    string bkPath = SafeJoin(backupsDir, e.RelPath);
                    if (!File.Exists(bkPath))
                        throw new IOException("Geri yükleme yedeği bulunamadı: " + e.RelPath);
                    string bkHash = Sha256File(bkPath);
                    if (!string.Equals(bkHash, e.OrigSha256, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Geri yükleme yedeği bozuk: " + e.RelPath);
                    if (!File.Exists(livePath) || !string.Equals(Sha256File(livePath), e.OrigSha256, StringComparison.OrdinalIgnoreCase))
                        AtomicReplaceFile(bkPath, livePath);
                }
                else if (e.Action == "CREATED")
                {
                    if (File.Exists(livePath))
                        File.Delete(livePath);
                }
            }

            CleanupEmptyCreatedDirs(targetDataDir);

            string stageDir = Path.Combine(stateDir, "stage");
            if (Directory.Exists(stageDir))
            {
                try { Directory.Delete(stageDir, true); } catch { }
            }
            string txPath = Path.Combine(stateDir, TxStateName);
            if (File.Exists(txPath))
                File.Delete(txPath);

            if (verifyAfter)
            {
                foreach (BackupEntry e in entries)
                {
                    string livePath = SafeJoin(targetDataDir, e.RelPath);
                    if (e.Action == "EXISTED")
                    {
                        if (!File.Exists(livePath) || !string.Equals(Sha256File(livePath), e.OrigSha256, StringComparison.OrdinalIgnoreCase))
                            throw new IOException("Geri alma doğrulaması başarısız: " + e.RelPath);
                    }
                    else if (e.Action == "CREATED")
                    {
                        if (File.Exists(livePath))
                            throw new IOException("Oluşturulan dosya silinemedi: " + e.RelPath);
                    }
                }
            }
        }

        private static void CleanupEmptyCreatedDirs(string targetDataDir)
        {
            string[] relDirs = new[]
            {
                Path.Combine("Interface", "Translations"),
                "Interface",
                "Strings"
            };
            foreach (string rd in relDirs)
            {
                string full = Path.Combine(targetDataDir, rd);
                try
                {
                    if (Directory.Exists(full) &&
                        Directory.GetFiles(full).Length == 0 &&
                        Directory.GetDirectories(full).Length == 0)
                    {
                        Directory.Delete(full, false);
                    }
                }
                catch { }
            }
        }

        private static void TryRemoveStateDir(string stateDir)
        {
            try
            {
                if (Directory.Exists(stateDir))
                    Directory.Delete(stateDir, true);
            }
            catch { }
        }

        // -------------------- Patchers --------------------

        private static byte[] LoadCleanBaseBytes(TargetSpec spec, string targetDataDir, string stateDir, CheckReport rep, Dictionary<string, Ba2Reader> ba2Cache)
        {
            string srcLoc = rep.SourceLocation[spec.RelPath];
            byte[] data;
            if (srcLoc == "LIVE")
            {
                data = File.ReadAllBytes(SafeJoin(targetDataDir, spec.RelPath));
            }
            else if (srcLoc == "BACKUP")
            {
                data = File.ReadAllBytes(SafeJoin(Path.Combine(stateDir, "backups"), spec.RelPath));
            }
            else if (srcLoc.StartsWith("BA2:", StringComparison.Ordinal))
            {
                string ba2Path = srcLoc.Substring(4);
                Ba2Reader reader;
                if (!ba2Cache.TryGetValue(ba2Path, out reader))
                {
                    reader = new Ba2Reader(ba2Path);
                    ba2Cache[ba2Path] = reader;
                }
                data = reader.ReadEntry(spec.Ba2Entry);
            }
            else
            {
                throw new InvalidDataException("Kaynak konumu geçersiz: " + spec.RelPath);
            }

            if (data == null || !string.Equals(Sha256Bytes(data), spec.BaseSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Kaynak dosya SHA-256 doğrulaması başarısız: " + spec.RelPath);
            return data;
        }

        private sealed class EsmFieldEdit
        {
            public ushort ExpectedSrcLen;
            public byte[] ExpectedSrcHash8;
            public byte[] NewData;
        }

        private static void ApplyEsmPatch(string srcEsmPath, string dstEsmPath, Stream patchStream)
        {
            Dictionary<ulong, Dictionary<ulong, EsmFieldEdit>> recEdits = new Dictionary<ulong, Dictionary<ulong, EsmFieldEdit>>(70000);
            byte[] expectedBaseHash;
            byte[] expectedTargetHash;

            using (BinaryReader br = new BinaryReader(patchStream, Encoding.ASCII, true))
            {
                string magic = Encoding.ASCII.GetString(br.ReadBytes(8));
                if (magic != "FLESMP01") throw new InvalidDataException("Geçersiz ESM yama başlığı.");
                uint recCount = br.ReadUInt32();
                expectedBaseHash = br.ReadBytes(32);
                expectedTargetHash = br.ReadBytes(32);

                for (uint r = 0; r < recCount; r++)
                {
                    uint formId = br.ReadUInt32();
                    uint recType = br.ReadUInt32();
                    ushort editCount = br.ReadUInt16();
                    ulong recKey = ((ulong)recType << 32) | formId;
                    Dictionary<ulong, EsmFieldEdit> fMap = new Dictionary<ulong, EsmFieldEdit>(editCount);
                    for (int e = 0; e < editCount; e++)
                    {
                        uint subType = br.ReadUInt32();
                        ushort occ = br.ReadUInt16();
                        ushort srcLen = br.ReadUInt16();
                        byte[] hash8 = br.ReadBytes(8);
                        ushort newLen = br.ReadUInt16();
                        byte[] newData = br.ReadBytes(newLen);
                        ulong fKey = ((ulong)subType << 16) | occ;
                        fMap[fKey] = new EsmFieldEdit
                        {
                            ExpectedSrcLen = srcLen,
                            ExpectedSrcHash8 = hash8,
                            NewData = newData
                        };
                    }
                    recEdits[recKey] = fMap;
                }
            }

            string srcHash = Sha256File(srcEsmPath);
            if (!string.Equals(srcHash, ToHex(expectedBaseHash), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Kaynak LondonWorldSpace.esm özeti eşleşmiyor.");

            const uint GrupTag = 0x50555247;
            const uint XxxxTag = 0x58585858;

            List<long> grupOutPosStack = new List<long>();
            List<long> grupSrcEndStack = new List<long>();
            List<uint> grupOrigSizeStack = new List<uint>();
            List<long> grupDeltaStack = new List<long>();
            List<KeyValuePair<long, uint>> grupPatches = new List<KeyValuePair<long, uint>>();

            Directory.CreateDirectory(Path.GetDirectoryName(dstEsmPath));
            using (FileStream fsIn = new FileStream(srcEsmPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024))
            using (FileStream fsOut = new FileStream(dstEsmPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1024 * 1024))
            {
                byte[] hdr = new byte[24];
                long srcLen = fsIn.Length;
                long srcPos = 0;

                while (srcPos < srcLen)
                {
                    while (grupSrcEndStack.Count > 0 && srcPos == grupSrcEndStack[grupSrcEndStack.Count - 1])
                    {
                        int top = grupSrcEndStack.Count - 1;
                        long delta = grupDeltaStack[top];
                        if (delta != 0)
                        {
                            long newSize = (long)grupOrigSizeStack[top] + delta;
                            if (newSize < 24 || newSize > uint.MaxValue)
                                throw new InvalidDataException("GRUP boyutu taşma hatası.");
                            grupPatches.Add(new KeyValuePair<long, uint>(grupOutPosStack[top] + 4, (uint)newSize));
                        }
                        grupOutPosStack.RemoveAt(top);
                        grupSrcEndStack.RemoveAt(top);
                        grupOrigSizeStack.RemoveAt(top);
                        grupDeltaStack.RemoveAt(top);
                    }

                    ReadExact(fsIn, hdr, 0, 24);
                    uint tag = BitConverter.ToUInt32(hdr, 0);
                    uint size = BitConverter.ToUInt32(hdr, 4);

                    if (tag == GrupTag)
                    {
                        grupOutPosStack.Add(fsOut.Position);
                        grupSrcEndStack.Add(srcPos + size);
                        grupOrigSizeStack.Add(size);
                        grupDeltaStack.Add(0);
                        fsOut.Write(hdr, 0, 24);
                        srcPos += 24;
                    }
                    else
                    {
                        uint flags = BitConverter.ToUInt32(hdr, 8);
                        uint formId = BitConverter.ToUInt32(hdr, 12);
                        ulong recKey = ((ulong)tag << 32) | formId;
                        byte[] rawData = new byte[size];
                        if (size > 0) ReadExact(fsIn, rawData, 0, (int)size);
                        srcPos += 24L + size;

                        Dictionary<ulong, EsmFieldEdit> fMap;
                        if (!recEdits.TryGetValue(recKey, out fMap))
                        {
                            fsOut.Write(hdr, 0, 24);
                            if (size > 0) fsOut.Write(rawData, 0, (int)size);
                            continue;
                        }
                        recEdits.Remove(recKey);

                        bool compressed = (flags & 0x40000) != 0;
                        byte[] body;
                        if (compressed)
                        {
                            int decompSize = (int)BitConverter.ToUInt32(rawData, 0);
                            byte[] zbuf = new byte[rawData.Length - 4];
                            Buffer.BlockCopy(rawData, 4, zbuf, 0, zbuf.Length);
                            body = ZlibPure.Decompress(zbuf, decompSize);
                        }
                        else
                        {
                            body = rawData;
                        }

                        Dictionary<uint, ushort> occCounter = new Dictionary<uint, ushort>();
                        MemoryStream patchedBodyMs = new MemoryStream(body.Length + 256);
                        int p = 0;
                        while (p < body.Length)
                        {
                            int fieldStart = p;
                            uint sTag = BitConverter.ToUInt32(body, p);
                            int sLen = BitConverter.ToUInt16(body, p + 4);
                            p += 6;
                            bool isExt = false;
                            if (sTag == XxxxTag)
                            {
                                isExt = true;
                                sLen = (int)BitConverter.ToUInt32(body, p);
                                sTag = BitConverter.ToUInt32(body, p + 4);
                                p += 10;
                            }

                            ushort curOcc;
                            occCounter.TryGetValue(sTag, out curOcc);
                            curOcc++;
                            occCounter[sTag] = curOcc;

                            ulong fKey = ((ulong)sTag << 16) | curOcc;
                            EsmFieldEdit edit;
                            if (fMap.TryGetValue(fKey, out edit))
                            {
                                if (isExt) throw new InvalidDataException("Beklenmeyen XXXX değişikliği.");
                                if (sLen != edit.ExpectedSrcLen)
                                    throw new InvalidDataException("ESM alan uzunluğu eşleşmedi: FormID=" + formId.ToString("X8"));
                                byte[] h = Sha256Raw(body, p, sLen);
                                if (!Prefix8Equal(h, edit.ExpectedSrcHash8))
                                    throw new InvalidDataException("ESM kaynak doğrulaması başarısız: FormID=" + formId.ToString("X8"));

                                patchedBodyMs.Write(body, fieldStart, 4);
                                ushort nl = (ushort)edit.NewData.Length;
                                patchedBodyMs.WriteByte((byte)(nl & 0xFF));
                                patchedBodyMs.WriteByte((byte)(nl >> 8));
                                patchedBodyMs.Write(edit.NewData, 0, edit.NewData.Length);
                                fMap.Remove(fKey);
                            }
                            else
                            {
                                patchedBodyMs.Write(body, fieldStart, (p - fieldStart) + sLen);
                            }
                            p += sLen;
                        }

                        if (fMap.Count != 0)
                            throw new InvalidDataException("ESM kaydında uygulanmayan alan kaldı: FormID=" + formId.ToString("X8"));

                        byte[] newBody = patchedBodyMs.ToArray();
                        byte[] finalRecData;
                        if (compressed)
                        {
                            byte[] zout = ZlibPure.Compress(newBody, 6);
                            finalRecData = new byte[4 + zout.Length];
                            byte[] lenBytes = BitConverter.GetBytes((uint)newBody.Length);
                            Buffer.BlockCopy(lenBytes, 0, finalRecData, 0, 4);
                            Buffer.BlockCopy(zout, 0, finalRecData, 4, zout.Length);
                        }
                        else
                        {
                            finalRecData = newBody;
                        }

                        long diff = (long)finalRecData.Length - (long)size;
                        if (diff != 0)
                        {
                            for (int g = 0; g < grupDeltaStack.Count; g++)
                                grupDeltaStack[g] += diff;
                        }

                        byte[] newSizeBytes = BitConverter.GetBytes((uint)finalRecData.Length);
                        Buffer.BlockCopy(newSizeBytes, 0, hdr, 4, 4);
                        fsOut.Write(hdr, 0, 24);
                        fsOut.Write(finalRecData, 0, finalRecData.Length);
                    }
                }

                while (grupSrcEndStack.Count > 0)
                {
                    int top = grupSrcEndStack.Count - 1;
                    long delta = grupDeltaStack[top];
                    if (delta != 0)
                    {
                        long newSize = (long)grupOrigSizeStack[top] + delta;
                        grupPatches.Add(new KeyValuePair<long, uint>(grupOutPosStack[top] + 4, (uint)newSize));
                    }
                    grupOutPosStack.RemoveAt(top);
                    grupSrcEndStack.RemoveAt(top);
                    grupOrigSizeStack.RemoveAt(top);
                    grupDeltaStack.RemoveAt(top);
                }

                if (recEdits.Count != 0)
                    throw new InvalidDataException("ESM yamasında uygulanmayan kayıtlar kaldı: " + recEdits.Count);

                foreach (KeyValuePair<long, uint> gp in grupPatches)
                {
                    fsOut.Seek(gp.Key, SeekOrigin.Begin);
                    byte[] b = BitConverter.GetBytes(gp.Value);
                    fsOut.Write(b, 0, 4);
                }
            }

            string outHash = Sha256File(dstEsmPath);
            if (!string.Equals(outHash, ToHex(expectedTargetHash), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Üretilen LondonWorldSpace.esm SHA-256 doğrulaması başarısız.");
        }

        private static void ReadExact(Stream s, byte[] buf, int offset, int count)
        {
            int read = 0;
            while (read < count)
            {
                int n = s.Read(buf, offset + read, count - read);
                if (n <= 0) throw new EndOfStreamException("Beklenmeyen dosya sonu.");
                read += n;
            }
        }

        private static Dictionary<string, byte[]> ApplyStringsPatch(
            Stream patchStream, ManifestData manifest, string targetDataDir, string stateDir, CheckReport rep, Dictionary<string, Ba2Reader> ba2Cache)
        {
            Dictionary<string, byte[]> results = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            using (BinaryReader br = new BinaryReader(patchStream, Encoding.UTF8, true))
            {
                string magic = Encoding.ASCII.GetString(br.ReadBytes(8));
                if (magic != "FLSTRP01") throw new InvalidDataException("Geçersiz STRINGS yama başlığı.");
                uint tableCount = br.ReadUInt32();

                for (uint t = 0; t < tableCount; t++)
                {
                    string rel = Encoding.UTF8.GetString(br.ReadBytes(br.ReadUInt16()));
                    br.ReadBytes(br.ReadUInt16()); // ba2Name
                    br.ReadBytes(br.ReadUInt16()); // ba2Entry
                    bool isDl = br.ReadByte() != 0;
                    byte[] expectedBase = br.ReadBytes(32);
                    byte[] expectedTarget = br.ReadBytes(32);
                    uint editCount = br.ReadUInt32();

                    TargetSpec spec = manifest.TargetByRel[rel];
                    byte[] baseBytes = LoadCleanBaseBytes(spec, targetDataDir, stateDir, rep, ba2Cache);
                    if (!string.Equals(Sha256Bytes(baseBytes), ToHex(expectedBase), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("STRINGS taban özeti eşleşmedi: " + rel);

                    uint n = BitConverter.ToUInt32(baseBytes, 0);
                    int dataStart = 8 + 8 * (int)n;
                    Dictionary<uint, int> posMap = new Dictionary<uint, int>((int)n);
                    for (int i = 0; i < (int)n; i++)
                    {
                        uint sid = BitConverter.ToUInt32(baseBytes, 8 + 8 * i);
                        posMap[sid] = 8 + 8 * i;
                    }

                    MemoryStream ms = new MemoryStream(baseBytes.Length + 131072);
                    ms.Write(baseBytes, 0, baseBytes.Length);
                    byte[] headerCopy = new byte[dataStart];
                    Buffer.BlockCopy(baseBytes, 0, headerCopy, 0, dataStart);

                    for (uint e = 0; e < editCount; e++)
                    {
                        uint sid = br.ReadUInt32();
                        uint srcLen = br.ReadUInt32();
                        byte[] srcHash8 = br.ReadBytes(8);
                        uint newLen = br.ReadUInt32();
                        byte[] newBytes = br.ReadBytes((int)newLen);

                        int dirPos;
                        if (!posMap.TryGetValue(sid, out dirPos))
                            throw new InvalidDataException("StringID bulunamadı: " + sid);
                        int origOff = (int)BitConverter.ToUInt32(baseBytes, dirPos + 4);
                        int origStart, origLen;
                        if (isDl)
                        {
                            int storedLen = (int)BitConverter.ToUInt32(baseBytes, dataStart + origOff);
                            origStart = dataStart + origOff + 4;
                            origLen = storedLen - 1;
                        }
                        else
                        {
                            origStart = dataStart + origOff;
                            int z = origStart;
                            while (z < baseBytes.Length && baseBytes[z] != 0) z++;
                            origLen = z - origStart;
                        }

                        if ((uint)origLen != srcLen)
                            throw new InvalidDataException("STRINGS kaynak uzunluk eşleşmedi: " + rel + " sid=" + sid);
                        if (!Prefix8Equal(Sha256Raw(baseBytes, origStart, origLen), srcHash8))
                            throw new InvalidDataException("STRINGS kaynak özeti eşleşmedi: " + rel + " sid=" + sid);

                        uint newOff = (uint)(ms.Length - dataStart);
                        byte[] offBytes = BitConverter.GetBytes(newOff);
                        Buffer.BlockCopy(offBytes, 0, headerCopy, dirPos + 4, 4);

                        if (isDl)
                        {
                            byte[] lb = BitConverter.GetBytes((uint)(newBytes.Length + 1));
                            ms.Write(lb, 0, 4);
                        }
                        ms.Write(newBytes, 0, newBytes.Length);
                        ms.WriteByte(0);
                    }

                    uint finalDataSize = (uint)(ms.Length - dataStart);
                    byte[] dsBytes = BitConverter.GetBytes(finalDataSize);
                    Buffer.BlockCopy(dsBytes, 0, headerCopy, 4, 4);

                    byte[] finalBytes = ms.ToArray();
                    Buffer.BlockCopy(headerCopy, 0, finalBytes, 0, dataStart);

                    if (!string.Equals(Sha256Bytes(finalBytes), ToHex(expectedTarget), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Üretilen STRINGS özeti eşleşmedi: " + rel);

                    results[rel] = finalBytes;
                }
            }
            return results;
        }

        private static Dictionary<string, byte[]> ApplyUiPatch(
            Stream patchStream, ManifestData manifest, string targetDataDir, string stateDir, CheckReport rep, Dictionary<string, Ba2Reader> ba2Cache)
        {
            Dictionary<string, byte[]> results = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            Regex lineRx = new Regex(@"^(\$[^\t\r\n]+)(\t+)([^\t\r\n]*)(\t*\r?\n?)\z", RegexOptions.Compiled);

            using (BinaryReader br = new BinaryReader(patchStream, Encoding.UTF8, true))
            {
                string magic = Encoding.ASCII.GetString(br.ReadBytes(8));
                if (magic != "FLUIP001") throw new InvalidDataException("Geçersiz UI yama başlığı.");
                uint fileCount = br.ReadUInt32();

                for (uint f = 0; f < fileCount; f++)
                {
                    string rel = Encoding.UTF8.GetString(br.ReadBytes(br.ReadUInt16()));
                    br.ReadBytes(br.ReadUInt16());
                    br.ReadBytes(br.ReadUInt16());
                    byte[] expectedBase = br.ReadBytes(32);
                    byte[] expectedTarget = br.ReadBytes(32);
                    uint editCount = br.ReadUInt32();

                    Dictionary<string, Tuple<uint, byte[], string>> edits = new Dictionary<string, Tuple<uint, byte[], string>>(StringComparer.Ordinal);
                    for (uint e = 0; e < editCount; e++)
                    {
                        string key = Encoding.UTF8.GetString(br.ReadBytes(br.ReadUInt16()));
                        uint srcLen = br.ReadUInt32();
                        byte[] srcHash8 = br.ReadBytes(8);
                        string newVal = Encoding.UTF8.GetString(br.ReadBytes((int)br.ReadUInt32()));
                        edits[key] = Tuple.Create(srcLen, srcHash8, newVal);
                    }

                    TargetSpec spec = manifest.TargetByRel[rel];
                    byte[] baseBytes = LoadCleanBaseBytes(spec, targetDataDir, stateDir, rep, ba2Cache);
                    if (!string.Equals(Sha256Bytes(baseBytes), ToHex(expectedBase), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("UI taban özeti eşleşmedi: " + rel);
                    if (baseBytes.Length < 2 || baseBytes[0] != 0xFF || baseBytes[1] != 0xFE)
                        throw new InvalidDataException("UI dosyası UTF-16LE BOM içermiyor: " + rel);

                    string text = Encoding.Unicode.GetString(baseBytes, 2, baseBytes.Length - 2);
                    StringBuilder outText = new StringBuilder(text.Length + 4096);

                    int idx = 0;
                    while (idx < text.Length)
                    {
                        int nl = text.IndexOf('\n', idx);
                        string line = nl >= 0 ? text.Substring(idx, nl - idx + 1) : text.Substring(idx);
                        idx = nl >= 0 ? nl + 1 : text.Length;

                        if (string.IsNullOrWhiteSpace(line))
                        {
                            outText.Append(line);
                            continue;
                        }
                        Match m = lineRx.Match(line);
                        if (!m.Success)
                            throw new InvalidDataException("UI satır biçimi beklenmedik: " + rel);
                        string k = m.Groups[1].Value;
                        string tabs = m.Groups[2].Value;
                        string val = m.Groups[3].Value;
                        string end = m.Groups[4].Value;

                        Tuple<uint, byte[], string> ed;
                        if (edits.TryGetValue(k, out ed))
                        {
                            byte[] v8 = Utf8NoBom.GetBytes(val);
                            if ((uint)v8.Length != ed.Item1 || !Prefix8Equal(Sha256Raw(v8, 0, v8.Length), ed.Item2))
                                throw new InvalidDataException("UI kaynak doğrulaması başarısız: " + rel + " key=" + k);
                            outText.Append(k).Append(tabs).Append(ed.Item3).Append(end);
                            edits.Remove(k);
                        }
                        else
                        {
                            outText.Append(line);
                        }
                    }

                    if (edits.Count != 0)
                        throw new InvalidDataException("UI yamasında uygulanmayan anahtarlar kaldı: " + rel);

                    byte[] bodyUtf16 = Encoding.Unicode.GetBytes(outText.ToString());
                    byte[] finalBytes = new byte[2 + bodyUtf16.Length];
                    finalBytes[0] = 0xFF;
                    finalBytes[1] = 0xFE;
                    Buffer.BlockCopy(bodyUtf16, 0, finalBytes, 2, bodyUtf16.Length);

                    if (!string.Equals(Sha256Bytes(finalBytes), ToHex(expectedTarget), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Üretilen UI dosyası özeti eşleşmedi: " + rel);
                    results[rel] = finalBytes;
                }
            }
            return results;
        }

        private sealed class SwfGlyphPatch
        {
            public ushort CharCode;
            public short Advance;
            public byte[] Shape;
            public byte[] Bounds;
            public byte[] Zone;
        }

        private sealed class SwfBitReader
        {
            private readonly byte[] _data;
            private readonly int _baseOff;
            public int BitPos;

            public SwfBitReader(byte[] data, int baseOff)
            {
                _data = data;
                _baseOff = baseOff;
            }

            public int ReadUnsigned(int n)
            {
                int val = 0;
                for (int i = 0; i < n; i++)
                {
                    int b = _data[_baseOff + (BitPos >> 3)];
                    int bit = (b >> (7 - (BitPos & 7))) & 1;
                    val = (val << 1) | bit;
                    BitPos++;
                }
                return val;
            }

            public void SkipSigned(int n) { BitPos += n; }
        }

        private static Dictionary<string, byte[]> ApplyFontsPatch(
            Stream patchStream, ManifestData manifest, string targetDataDir, string stateDir, CheckReport rep, Dictionary<string, Ba2Reader> ba2Cache)
        {
            Dictionary<string, byte[]> results = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            using (BinaryReader br = new BinaryReader(patchStream, Encoding.UTF8, true))
            {
                string magic = Encoding.ASCII.GetString(br.ReadBytes(8));
                if (magic != "FLSWFP01") throw new InvalidDataException("Geçersiz SWF yama başlığı.");
                uint fileCount = br.ReadUInt32();

                for (uint f = 0; f < fileCount; f++)
                {
                    string rel = Encoding.UTF8.GetString(br.ReadBytes(br.ReadUInt16()));
                    br.ReadBytes(br.ReadUInt16());
                    br.ReadBytes(br.ReadUInt16());
                    int zlvl = br.ReadByte();
                    byte[] expectedBase = br.ReadBytes(32);
                    byte[] expectedTarget = br.ReadBytes(32);
                    ushort faceCount = br.ReadUInt16();

                    Dictionary<ushort, List<SwfGlyphPatch>> facePatches = new Dictionary<ushort, List<SwfGlyphPatch>>();
                    for (int fc = 0; fc < faceCount; fc++)
                    {
                        ushort fid = br.ReadUInt16();
                        ushort gc = br.ReadUInt16();
                        List<SwfGlyphPatch> list = new List<SwfGlyphPatch>(gc);
                        for (int g = 0; g < gc; g++)
                        {
                            ushort code = br.ReadUInt16();
                            short adv = br.ReadInt16();
                            int shLen = (int)br.ReadUInt32();
                            byte[] shape = br.ReadBytes(shLen);
                            int bLen = br.ReadUInt16();
                            byte[] bounds = br.ReadBytes(bLen);
                            int zLen = br.ReadUInt16();
                            byte[] zone = br.ReadBytes(zLen);
                            list.Add(new SwfGlyphPatch { CharCode = code, Advance = adv, Shape = shape, Bounds = bounds, Zone = zone });
                        }
                        facePatches[fid] = list;
                    }

                    TargetSpec spec = manifest.TargetByRel[rel];
                    byte[] baseBytes = LoadCleanBaseBytes(spec, targetDataDir, stateDir, rep, ba2Cache);
                    if (!string.Equals(Sha256Bytes(baseBytes), ToHex(expectedBase), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("SWF taban özeti eşleşmedi: " + rel);
                    if (baseBytes.Length < 8 || baseBytes[0] != 'C' || baseBytes[1] != 'W' || baseBytes[2] != 'S')
                        throw new InvalidDataException("SWF CWS başlığı geçersiz: " + rel);

                    int uncompTotal = (int)BitConverter.ToUInt32(baseBytes, 4);
                    byte[] compBody = new byte[baseBytes.Length - 8];
                    Buffer.BlockCopy(baseBytes, 8, compBody, 0, compBody.Length);
                    byte[] body = ZlibPure.Decompress(compBody, uncompTotal - 8);

                    int rectBits = body[0] >> 3;
                    int hdrLen = 5 + (4 * rectBits + 4) / 8;

                    List<Tuple<int, ushort, byte[], byte[]>> tags = new List<Tuple<int, ushort, byte[], byte[]>>();
                    Dictionary<ushort, byte[]> rawFont75 = new Dictionary<ushort, byte[]>();
                    Dictionary<ushort, byte[]> rawZone73 = new Dictionary<ushort, byte[]>();

                    int pos = hdrLen;
                    while (pos < body.Length)
                    {
                        int tagStart = pos;
                        ushort h = BitConverter.ToUInt16(body, pos);
                        pos += 2;
                        int code = h >> 6;
                        int len = h & 63;
                        if (len == 63)
                        {
                            len = (int)BitConverter.ToUInt32(body, pos);
                            pos += 4;
                        }
                        byte[] payload = new byte[len];
                        if (len > 0) Buffer.BlockCopy(body, pos, payload, 0, len);
                        pos += len;
                        byte[] rawFull = new byte[pos - tagStart];
                        Buffer.BlockCopy(body, tagStart, rawFull, 0, rawFull.Length);

                        ushort fid = (code == 75 || code == 73) ? BitConverter.ToUInt16(payload, 0) : (ushort)0;
                        tags.Add(Tuple.Create(code, fid, payload, rawFull));
                        if (code == 75) rawFont75[fid] = payload;
                        if (code == 73) rawZone73[fid] = payload;
                        if (code == 0) break;
                    }

                    Dictionary<long, byte[]> rebuiltTags = new Dictionary<long, byte[]>();
                    foreach (KeyValuePair<ushort, List<SwfGlyphPatch>> kv in facePatches)
                    {
                        ushort fid = kv.Key;
                        byte[] b75 = rawFont75[fid];
                        byte[] b73 = rawZone73[fid];

                        byte flags = b75[2];
                        int prefixLen = 5 + b75[4];
                        int j = prefixLen;
                        int n = BitConverter.ToUInt16(b75, j);
                        j += 2;
                        bool wideOff = (flags & 8) != 0;
                        int offSz = wideOff ? 4 : 2;
                        uint[] offs = new uint[n + 1];
                        for (int k = 0; k <= n; k++)
                            offs[k] = wideOff ? BitConverter.ToUInt32(b75, j + k * 4) : BitConverter.ToUInt16(b75, j + k * 2);

                        byte[][] origShapes = new byte[n][];
                        for (int k = 0; k < n; k++)
                        {
                            int sl = (int)(offs[k + 1] - offs[k]);
                            origShapes[k] = new byte[sl];
                            Buffer.BlockCopy(b75, j + (int)offs[k], origShapes[k], 0, sl);
                        }
                        j += (int)offs[n];

                        ushort[] origCodes = new ushort[n];
                        for (int k = 0; k < n; k++)
                            origCodes[k] = BitConverter.ToUInt16(b75, j + k * 2);
                        j += n * 2;

                        byte[] metrics = new byte[6];
                        Buffer.BlockCopy(b75, j, metrics, 0, 6);
                        j += 6;

                        short[] origAdvs = new short[n];
                        for (int k = 0; k < n; k++)
                            origAdvs[k] = BitConverter.ToInt16(b75, j + k * 2);
                        j += n * 2;

                        byte[][] origBounds = new byte[n][];
                        for (int k = 0; k < n; k++)
                        {
                            SwfBitReader r = new SwfBitReader(b75, j);
                            int nb = r.ReadUnsigned(5);
                            for (int q = 0; q < 4; q++) r.SkipSigned(nb);
                            int bsz = (r.BitPos + 7) / 8;
                            origBounds[k] = new byte[bsz];
                            Buffer.BlockCopy(b75, j, origBounds[k], 0, bsz);
                            j += bsz;
                        }

                        byte[] kernTable = new byte[b75.Length - j];
                        Buffer.BlockCopy(b75, j, kernTable, 0, kernTable.Length);

                        byte[] zHeader = new byte[3];
                        Buffer.BlockCopy(b73, 0, zHeader, 0, 3);
                        Dictionary<ushort, byte[]> zoneMap = new Dictionary<ushort, byte[]>(n + kv.Value.Count);
                        int zp = 3;
                        for (int k = 0; k < n; k++)
                        {
                            int zsz = b73[zp] * 4 + 2;
                            byte[] zb = new byte[zsz];
                            Buffer.BlockCopy(b73, zp, zb, 0, zsz);
                            zoneMap[origCodes[k]] = zb;
                            zp += zsz;
                        }

                        SortedDictionary<ushort, Tuple<byte[], short, byte[]>> merged =
                            new SortedDictionary<ushort, Tuple<byte[], short, byte[]>>();
                        for (int k = 0; k < n; k++)
                            merged[origCodes[k]] = Tuple.Create(origShapes[k], origAdvs[k], origBounds[k]);
                        foreach (SwfGlyphPatch gp in kv.Value)
                        {
                            merged[gp.CharCode] = Tuple.Create(gp.Shape, gp.Advance, gp.Bounds);
                            zoneMap[gp.CharCode] = gp.Zone;
                        }

                        int newN = merged.Count;
                        uint curOff = (uint)((newN + 1) * offSz);
                        List<ushort> sortedKeys = new List<ushort>(merged.Keys);

                        MemoryStream m75 = new MemoryStream(b75.Length + 8192);
                        m75.Write(b75, 0, prefixLen);
                        m75.Write(BitConverter.GetBytes((ushort)newN), 0, 2);
                        WriteOffset(m75, curOff, wideOff);
                        foreach (ushort ch in sortedKeys)
                        {
                            curOff += (uint)merged[ch].Item1.Length;
                            WriteOffset(m75, curOff, wideOff);
                        }
                        foreach (ushort ch in sortedKeys)
                        {
                            byte[] sh = merged[ch].Item1;
                            m75.Write(sh, 0, sh.Length);
                        }
                        foreach (ushort ch in sortedKeys)
                            m75.Write(BitConverter.GetBytes(ch), 0, 2);
                        m75.Write(metrics, 0, 6);
                        foreach (ushort ch in sortedKeys)
                            m75.Write(BitConverter.GetBytes(merged[ch].Item2), 0, 2);
                        foreach (ushort ch in sortedKeys)
                        {
                            byte[] bnd = merged[ch].Item3;
                            m75.Write(bnd, 0, bnd.Length);
                        }
                        m75.Write(kernTable, 0, kernTable.Length);

                        MemoryStream m73 = new MemoryStream(b73.Length + 512);
                        m73.Write(zHeader, 0, 3);
                        foreach (ushort ch in sortedKeys)
                        {
                            byte[] zb = zoneMap[ch];
                            m73.Write(zb, 0, zb.Length);
                        }

                        rebuiltTags[((long)75 << 16) | fid] = m75.ToArray();
                        rebuiltTags[((long)73 << 16) | fid] = m73.ToArray();
                    }

                    MemoryStream outBody = new MemoryStream(body.Length + 16384);
                    outBody.Write(body, 0, hdrLen);
                    foreach (Tuple<int, ushort, byte[], byte[]> tg in tags)
                    {
                        long tk = ((long)tg.Item1 << 16) | tg.Item2;
                        byte[] val;
                        if (rebuiltTags.TryGetValue(tk, out val))
                        {
                            ushort longHdr = (ushort)((tg.Item1 << 6) | 63);
                            outBody.Write(BitConverter.GetBytes(longHdr), 0, 2);
                            outBody.Write(BitConverter.GetBytes((uint)val.Length), 0, 4);
                            outBody.Write(val, 0, val.Length);
                            rebuiltTags.Remove(tk);
                        }
                        else
                        {
                            outBody.Write(tg.Item4, 0, tg.Item4.Length);
                        }
                    }

                    if (rebuiltTags.Count != 0)
                        throw new InvalidDataException("SWF etiketleri tam uygulanamadı: " + rel);

                    byte[] bodyBytes = outBody.ToArray();
                    byte[] zbody = ZlibPure.Compress(bodyBytes, zlvl);
                    byte[] finalSwf = new byte[8 + zbody.Length];
                    Buffer.BlockCopy(baseBytes, 0, finalSwf, 0, 4);
                    Buffer.BlockCopy(BitConverter.GetBytes((uint)(bodyBytes.Length + 8)), 0, finalSwf, 4, 4);
                    Buffer.BlockCopy(zbody, 0, finalSwf, 8, zbody.Length);

                    if (!string.Equals(Sha256Bytes(finalSwf), ToHex(expectedTarget), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Üretilen SWF özeti eşleşmedi: " + rel);

                    results[rel] = finalSwf;
                }
            }
            return results;
        }

        private static void WriteOffset(Stream s, uint off, bool wide)
        {
            if (wide) s.Write(BitConverter.GetBytes(off), 0, 4);
            else s.Write(BitConverter.GetBytes((ushort)off), 0, 2);
        }

        // -------------------- High-Level Install & Remove --------------------

        public static OpResult Install(string targetDataDir, string consentArg, Action<string> log)
        {
            ManifestData manifest = GetManifest();
            string stateDir = Path.Combine(targetDataDir, StateDirName);

            if (File.Exists(Path.Combine(stateDir, TxStateName)))
            {
                using (FileStream lck = AcquireLock(stateDir))
                {
                    RollbackFromBackups(targetDataDir, stateDir, true, log);
                }
            }

            if (log != null) log("VERIFY");
            CheckReport rep = EvaluateDirectory(targetDataDir, manifest);
            if (rep.Status == "RED")
                return new OpResult { ExitCode = 2, Message = rep.Detail, IniStatus = rep.IniStatus };

            if (rep.Status == "YELLOW")
            {
                string expectedConsent = "accepted-" + rep.ReviewHash;
                if (!string.Equals(consentArg, expectedConsent, StringComparison.OrdinalIgnoreCase))
                    return new OpResult { ExitCode = 3, Message = "Sarı uyarı için açık kullanıcı onayı gerekiyor. Farklı/özel öğeler: " + rep.Detail, IniStatus = rep.IniStatus };
            }

            if (rep.AlreadyInstalled)
            {
                if (log != null) log("FINAL");
                return new OpResult { ExitCode = 0, Message = "OK|ALREADY_INSTALLED|" + rep.IniStatus, IniStatus = rep.IniStatus, AlreadyInstalled = true };
            }

            bool stateDirPreExisted = File.Exists(Path.Combine(stateDir, "installed.txt"));
            bool rolledBackCleanly = false;
            string failMsg = null;

            Directory.CreateDirectory(stateDir);
            using (FileStream lck = AcquireLock(stateDir))
            {
                if (log != null) log("BACKUP");
                string backupsDir = Path.Combine(stateDir, "backups");
                string stageDir = Path.Combine(stateDir, "stage");
                string bkManifestPath = Path.Combine(stateDir, BackupManifestName);
                string txPath = Path.Combine(stateDir, TxStateName);

                Directory.CreateDirectory(backupsDir);
                if (Directory.Exists(stageDir))
                    Directory.Delete(stageDir, true);
                Directory.CreateDirectory(stageDir);

                List<BackupEntry> bkEntries = ReadBackupManifest(bkManifestPath);
                HashSet<string> recorded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (BackupEntry be in bkEntries) recorded.Add(be.RelPath);

                foreach (TargetSpec t in manifest.Targets)
                {
                    if (recorded.Contains(t.RelPath)) continue;
                    string livePath = SafeJoin(targetDataDir, t.RelPath);
                    if (File.Exists(livePath))
                    {
                        string liveHash = Sha256File(livePath);
                        string bkPath = SafeJoin(backupsDir, t.RelPath);
                        Directory.CreateDirectory(Path.GetDirectoryName(bkPath));
                        File.Copy(livePath, bkPath, true);
                        if (!string.Equals(Sha256File(bkPath), liveHash, StringComparison.OrdinalIgnoreCase))
                            throw new IOException("Yedek doğrulaması başarısız: " + t.RelPath);
                        bkEntries.Add(new BackupEntry { Action = "EXISTED", RelPath = t.RelPath, OrigSha256 = liveHash });
                    }
                    else
                    {
                        bkEntries.Add(new BackupEntry { Action = "CREATED", RelPath = t.RelPath, OrigSha256 = "" });
                    }
                    recorded.Add(t.RelPath);
                }
                WriteBackupManifest(bkManifestPath, bkEntries);

                Dictionary<string, string> stagedPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, Ba2Reader> ba2Cache = new Dictionary<string, Ba2Reader>(StringComparer.OrdinalIgnoreCase);

                try
                {
                    int step = 0;

                    step++;
                    if (log != null) log("APPLY " + step + " 8");
                    TargetSpec esmSpec = manifest.TargetByRel["LondonWorldSpace.esm"];
                    string liveEsm = SafeJoin(targetDataDir, esmSpec.RelPath);
                    if (!string.Equals(rep.LiveHashes[esmSpec.RelPath], esmSpec.TargetSha256, StringComparison.OrdinalIgnoreCase))
                    {
                        string srcEsm = rep.SourceLocation[esmSpec.RelPath] == "BACKUP"
                            ? SafeJoin(backupsDir, esmSpec.RelPath)
                            : liveEsm;
                        string stagedEsm = SafeJoin(stageDir, esmSpec.RelPath);
                        using (Stream ps = OpenPakGzip("esm.fpatch.gz"))
                            ApplyEsmPatch(srcEsm, stagedEsm, ps);
                        stagedPaths[esmSpec.RelPath] = stagedEsm;
                    }

                    Dictionary<string, byte[]> strFiles;
                    using (Stream ps = OpenPakGzip("strings.fpatch.gz"))
                        strFiles = ApplyStringsPatch(ps, manifest, targetDataDir, stateDir, rep, ba2Cache);
                    foreach (KeyValuePair<string, byte[]> kv in strFiles)
                    {
                        step++;
                        if (log != null) log("APPLY " + step + " 8");
                        string sp = SafeJoin(stageDir, kv.Key);
                        Directory.CreateDirectory(Path.GetDirectoryName(sp));
                        File.WriteAllBytes(sp, kv.Value);
                        stagedPaths[kv.Key] = sp;
                    }

                    Dictionary<string, byte[]> uiFiles;
                    using (Stream ps = OpenPakGzip("ui.fpatch.gz"))
                        uiFiles = ApplyUiPatch(ps, manifest, targetDataDir, stateDir, rep, ba2Cache);
                    foreach (KeyValuePair<string, byte[]> kv in uiFiles)
                    {
                        step++;
                        if (log != null) log("APPLY " + step + " 8");
                        string sp = SafeJoin(stageDir, kv.Key);
                        Directory.CreateDirectory(Path.GetDirectoryName(sp));
                        File.WriteAllBytes(sp, kv.Value);
                        stagedPaths[kv.Key] = sp;
                    }

                    Dictionary<string, byte[]> swfFiles;
                    using (Stream ps = OpenPakGzip("fonts.fpatch.gz"))
                        swfFiles = ApplyFontsPatch(ps, manifest, targetDataDir, stateDir, rep, ba2Cache);
                    foreach (KeyValuePair<string, byte[]> kv in swfFiles)
                    {
                        step++;
                        if (log != null) log("APPLY " + step + " 8");
                        string sp = SafeJoin(stageDir, kv.Key);
                        Directory.CreateDirectory(Path.GetDirectoryName(sp));
                        File.WriteAllBytes(sp, kv.Value);
                        stagedPaths[kv.Key] = sp;
                    }
                }
                finally
                {
                    foreach (Ba2Reader r in ba2Cache.Values) r.Dispose();
                }

                File.WriteAllText(txPath, "INSTALL", Utf8NoBom);
                try
                {
                    foreach (KeyValuePair<string, string> kv in stagedPaths)
                    {
                        string livePath = SafeJoin(targetDataDir, kv.Key);
                        AtomicReplaceFile(kv.Value, livePath);
                    }

                    if (log != null) log("ACL");
                    foreach (TargetSpec t in manifest.Targets)
                    {
                        string livePath = SafeJoin(targetDataDir, t.RelPath);
                        using (FileStream fs = new FileStream(livePath, FileMode.Open, FileAccess.Read, FileShare.Read)) { }
                    }

                    if (log != null) log("FINAL");
                    foreach (TargetSpec t in manifest.Targets)
                    {
                        string livePath = SafeJoin(targetDataDir, t.RelPath);
                        if (!string.Equals(Sha256File(livePath), t.TargetSha256, StringComparison.OrdinalIgnoreCase))
                            throw new IOException("Kurulum sonrası SHA-256 doğrulaması başarısız: " + t.RelPath);
                    }

                    if (Directory.Exists(stageDir)) Directory.Delete(stageDir, true);
                    if (File.Exists(txPath)) File.Delete(txPath);
                    File.WriteAllText(Path.Combine(stateDir, "installed.txt"), "INSTALLED", Utf8NoBom);
                }
                catch (Exception ex)
                {
                    try
                    {
                        RollbackFromBackups(targetDataDir, stateDir, true, log);
                        rolledBackCleanly = true;
                        failMsg = "Kurulum tamamlanamadı ve tüm değişiklikler güvenle geri alındı: " + ex.Message;
                    }
                    catch (Exception rex)
                    {
                        return new OpResult { ExitCode = 2, Message = "Kurulum hatası: " + ex.Message + " | Geri alma hatası: " + rex.Message, IniStatus = rep.IniStatus };
                    }
                }
            }

            if (rolledBackCleanly)
            {
                if (!stateDirPreExisted) TryRemoveStateDir(stateDir);
                return new OpResult { ExitCode = 2, Message = failMsg, IniStatus = rep.IniStatus };
            }

            return new OpResult { ExitCode = 0, Message = "OK|INSTALLED|" + rep.IniStatus, IniStatus = rep.IniStatus, FilesApplied = true };
        }

        public static OpResult Remove(string targetDataDir, Action<string> log)
        {
            if (string.IsNullOrWhiteSpace(targetDataDir) || !Directory.Exists(targetDataDir))
                return new OpResult { ExitCode = 2, Message = "Oyun klasörü bulunamadı." };

            ManifestData manifest = GetManifest();
            string stateDir = Path.Combine(targetDataDir, StateDirName);
            string bkManifestPath = Path.Combine(stateDir, BackupManifestName);

            if (log != null) log("VERIFY");
            if (!File.Exists(bkManifestPath))
            {
                TargetSpec esmSpec = manifest.TargetByRel["LondonWorldSpace.esm"];
                string esmPath = SafeJoin(targetDataDir, esmSpec.RelPath);
                if (File.Exists(esmPath) && string.Equals(Sha256File(esmPath), esmSpec.BaseSha256, StringComparison.OrdinalIgnoreCase))
                {
                    bool anyCurLoose = false;
                    foreach (TargetSpec t in manifest.Targets)
                    {
                        if (t.Kind == "ESM") continue;
                        string lp = SafeJoin(targetDataDir, t.RelPath);
                        if (File.Exists(lp) && string.Equals(Sha256File(lp), t.TargetSha256, StringComparison.OrdinalIgnoreCase))
                            anyCurLoose = true;
                    }
                    if (!anyCurLoose)
                    {
                        if (log != null) log("FINAL");
                        return new OpResult { ExitCode = 0, Message = "OK|ALREADY_CLEAN" };
                    }
                }

                return new OpResult { ExitCode = 2, Message = "Bu klasörde kurucuya ait yedek kaydı (" + StateDirName + ") bulunamadı. Yama elle kurulduysa orijinal dosyaları Steam/GOG dosya doğrulama ile geri yükleyin." };
            }

            List<BackupEntry> entries = ReadBackupManifest(bkManifestPath);
            if (entries.Count == 0)
                return new OpResult { ExitCode = 2, Message = "Yedek kayıt listesi boş veya okunamadı." };

            string backupsDir = Path.Combine(stateDir, "backups");
            string txPath = Path.Combine(stateDir, TxStateName);

            using (FileStream lck = AcquireLock(stateDir))
            {
                if (log != null) log("PREPARE");
                foreach (BackupEntry e in entries)
                {
                    if (e.Action == "EXISTED")
                    {
                        string bkPath = SafeJoin(backupsDir, e.RelPath);
                        if (!File.Exists(bkPath))
                            return new OpResult { ExitCode = 2, Message = "Yedek dosya eksik: " + e.RelPath + ". Kaldırma güvenlik nedeniyle durduruldu." };
                        if (!string.Equals(Sha256File(bkPath), e.OrigSha256, StringComparison.OrdinalIgnoreCase))
                            return new OpResult { ExitCode = 2, Message = "Yedek dosya bozuk (SHA-256 uyuşmazlığı): " + e.RelPath };
                    }
                }

                File.WriteAllText(txPath, "REMOVE", Utf8NoBom);
                int idx = 0;
                int total = entries.Count;
                foreach (BackupEntry e in entries)
                {
                    idx++;
                    if (log != null) log("APPLY " + idx + " " + total);
                    string livePath = SafeJoin(targetDataDir, e.RelPath);
                    if (e.Action == "EXISTED")
                        AtomicReplaceFile(SafeJoin(backupsDir, e.RelPath), livePath);
                    else if (e.Action == "CREATED" && File.Exists(livePath))
                        File.Delete(livePath);
                }

                CleanupEmptyCreatedDirs(targetDataDir);

                if (log != null) log("ACL");
                foreach (BackupEntry e in entries)
                {
                    if (e.Action == "EXISTED")
                    {
                        string livePath = SafeJoin(targetDataDir, e.RelPath);
                        using (FileStream fs = new FileStream(livePath, FileMode.Open, FileAccess.Read, FileShare.Read)) { }
                    }
                }

                if (log != null) log("FINAL");
                foreach (BackupEntry e in entries)
                {
                    string livePath = SafeJoin(targetDataDir, e.RelPath);
                    if (e.Action == "EXISTED")
                    {
                        if (!File.Exists(livePath) || !string.Equals(Sha256File(livePath), e.OrigSha256, StringComparison.OrdinalIgnoreCase))
                            return new OpResult { ExitCode = 2, Message = "Geri yüklenen dosya doğrulanamadı: " + e.RelPath };
                    }
                    else if (e.Action == "CREATED" && File.Exists(livePath))
                    {
                        return new OpResult { ExitCode = 2, Message = "Kaldırılan dosya hâlâ mevcut: " + e.RelPath };
                    }
                }

                if (File.Exists(txPath)) File.Delete(txPath);
            }

            TryRemoveStateDir(stateDir);
            return new OpResult { ExitCode = 0, Message = "OK|REMOVED", FilesApplied = true };
        }

        private static FileStream AcquireLock(string stateDir)
        {
            Directory.CreateDirectory(stateDir);
            string lockPath = Path.Combine(stateDir, LockFileName);
            return new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
    }
}
