// Zyg00 · Fallout: London Türkçe Yama · Tek Dosya Windows x64 Evrensel Kurucu (WinForms + CLI)
// Saf .NET Framework 4.x · Sıfır harici DLL · Sıfır geçici EXE · Sıfır ağ çağrısı.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Fallout: London Türkçe Yama")]
[assembly: AssemblyDescription("Zyg00 · Fallout: London Türkçe Yama · Windows x64")]
[assembly: AssemblyCompany("Zyg00")]
[assembly: AssemblyProduct("Fallout: London Türkçe Yama")]
[assembly: AssemblyCopyright("© 2026 Zyg00")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace FolonTRKurucu
{
    internal static class AppEntry
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args != null && args.Length > 0)
            {
                string first = args[0].ToLowerInvariant();
                if (first == "detect" || first == "check" || first == "install" || first == "remove")
                    return RunSubcommand(args);

                bool silent = false;
                bool remove = false;
                string dir = "";
                string logPath = "";
                string consent = "";

                foreach (string raw in args)
                {
                    string a = raw.Trim();
                    if (a.Equals("/VERYSILENT", StringComparison.OrdinalIgnoreCase) ||
                        a.Equals("/SILENT", StringComparison.OrdinalIgnoreCase))
                        silent = true;
                    else if (a.Equals("/ISLEM=KALDIR", StringComparison.OrdinalIgnoreCase))
                        remove = true;
                    else if (a.StartsWith("/DIR=", StringComparison.OrdinalIgnoreCase))
                        dir = a.Substring(5).Trim('"');
                    else if (a.StartsWith("/LOG=", StringComparison.OrdinalIgnoreCase))
                        logPath = a.Substring(5).Trim('"');
                    else if (a.StartsWith("/ONAY=", StringComparison.OrdinalIgnoreCase))
                        consent = a.Substring(6).Trim('"');
                }

                if (silent)
                    return RunSilent(dir, remove, logPath, consent);
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Local\\FolonTRUniversalInstaller", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show(
                        "Fallout: London Türkçe Yama kurucusu zaten açık.",
                        "Fallout: London Türkçe Yama",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return 1;
                }

                try
                {
                    PatchEngine.EnsurePakVerified();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        ex.Message,
                        "Fallout: London Türkçe Yama",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                    return 2;
                }

                string initialDir = "";
                bool initialRemove = false;
                if (args != null)
                {
                    foreach (string raw in args)
                    {
                        if (raw.StartsWith("/DIR=", StringComparison.OrdinalIgnoreCase))
                            initialDir = raw.Substring(5).Trim('"');
                        else if (raw.Equals("/ISLEM=KALDIR", StringComparison.OrdinalIgnoreCase))
                            initialRemove = true;
                    }
                }

                Application.Run(new WizardForm(initialDir, initialRemove));
            }
            return 0;
        }

        private static int RunSilent(string dir, bool remove, string logPath, string consent)
        {
            List<string> logs = new List<string>();
            Action<string> log = (s) => logs.Add(s);
            try
            {
                if (string.IsNullOrWhiteSpace(dir))
                {
                    log("Hata: /DIR parametresi belirtilmedi.");
                    WriteLog(logPath, logs);
                    return 2;
                }
                OpResult res = remove
                    ? PatchEngine.Remove(dir, log)
                    : PatchEngine.Install(dir, consent, log);
                log(res.Message ?? "");
                WriteLog(logPath, logs);
                return res.ExitCode;
            }
            catch (Exception ex)
            {
                log("Beklenmeyen hata: " + ex.Message);
                WriteLog(logPath, logs);
                return 2;
            }
        }

        private static int RunSubcommand(string[] args)
        {
            string cmd = args[0].ToLowerInvariant();
            try
            {
                if (cmd == "detect" && args.Length >= 2)
                {
                    string found = PatchEngine.DetectBestDirectory();
                    File.WriteAllText(args[1], found, PatchEngine.Utf8NoBom);
                    return string.IsNullOrEmpty(found) ? 1 : 0;
                }
                if (cmd == "check" && args.Length >= 3)
                {
                    string dir = args[1];
                    string outPath = args[2];
                    CheckReport rep = PatchEngine.EvaluateDirectory(dir, PatchEngine.GetManifest());
                    string line = string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}|{1}|{2}|{3}|{4}|{5}",
                        rep.Status,
                        rep.Detail.Replace("|", "/").Replace("\r", " ").Replace("\n", " "),
                        rep.ReviewHash ?? "",
                        rep.IniStatus ?? "UNKNOWN",
                        rep.AlreadyInstalled ? "1" : "0",
                        rep.PendingTx ? "1" : "0");
                    File.WriteAllText(outPath, line, PatchEngine.Utf8NoBom);
                    if (rep.Status == "GREEN") return 0;
                    if (rep.Status == "YELLOW") return 3;
                    return 2;
                }
                if (cmd == "install" && args.Length >= 3)
                {
                    string dir = args[1];
                    string outPath = args[2];
                    string consent = args.Length >= 4 ? args[3] : "";
                    List<string> logs = new List<string>();
                    OpResult res = PatchEngine.Install(dir, consent, (s) => logs.Add(s));
                    File.WriteAllText(outPath, string.Join("\n", logs.ToArray()) + "\n" + (res.Message ?? ""), PatchEngine.Utf8NoBom);
                    return res.ExitCode;
                }
                if (cmd == "remove" && args.Length >= 3)
                {
                    string dir = args[1];
                    string outPath = args[2];
                    List<string> logs = new List<string>();
                    OpResult res = PatchEngine.Remove(dir, (s) => logs.Add(s));
                    File.WriteAllText(outPath, string.Join("\n", logs.ToArray()) + "\n" + (res.Message ?? ""), PatchEngine.Utf8NoBom);
                    return res.ExitCode;
                }
                return 1;
            }
            catch (Exception ex)
            {
                string outFile = args.Length >= 3 ? args[2] : (args.Length >= 2 ? args[1] : null);
                if (!string.IsNullOrEmpty(outFile))
                {
                    try { File.WriteAllText(outFile, "Beklenmeyen hata: " + ex.Message, PatchEngine.Utf8NoBom); } catch { }
                }
                return 2;
            }
        }

        private static void WriteLog(string logPath, List<string> lines)
        {
            if (string.IsNullOrWhiteSpace(logPath)) return;
            try
            {
                string d = Path.GetDirectoryName(logPath);
                if (!string.IsNullOrEmpty(d) && !Directory.Exists(d)) Directory.CreateDirectory(d);
                File.WriteAllText(logPath, string.Join(Environment.NewLine, lines.ToArray()), PatchEngine.Utf8NoBom);
            }
            catch { }
        }
    }

    internal sealed class WizardForm : Form
    {
        private static readonly Color ColHeader = Color.FromArgb(24, 52, 34);
        private static readonly Color ColSub = Color.FromArgb(60, 84, 48);
        private static readonly Color ColGreen = Color.FromArgb(23, 101, 57);
        private static readonly Color ColAmber = Color.FromArgb(148, 92, 0);
        private static readonly Color ColRed = Color.FromArgb(164, 32, 32);

        private int _pageIndex;
        private bool _busy;
        private CheckReport _lastReport;
        private string _verifiedDir = "";
        private OpResult _lastOpResult;
        private bool _initialRemove;

        private Panel _contentPanel;
        private Button _btnBack, _btnNext, _btnCancel, _btnLicense;
        private Panel[] _pages;

        // Page 1 (Folder)
        private TextBox _txtDir;
        private Button _btnBrowse, _btnVerify;
        private Label _lblFolderFound, _lblFolderStatus, _lblIniStatus;

        // Page 2 (Action)
        private RadioButton _radInstall, _radRemove;
        private Label _lblActionNote, _lblActionIni;
        private CheckBox _chkConsent;

        // Page 3 (Progress)
        private Label _lblProgTitle, _lblProgSub, _lblProgDetail;
        private ProgressBar _progBar;
        private Label[] _progRows;

        // Page 4 (Finish)
        private Label _lblFinTitle, _lblFinText, _lblFinIni, _lblFinGreeting;

        public WizardForm(string initialDir, bool initialRemove)
        {
            _initialRemove = initialRemove;
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Fallout: London Türkçe Yama — Kurulum";
            ClientSize = new Size(640, 490);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = SystemColors.Window;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }

            BuildLayout();
            ResumeLayout(false);
            PerformLayout();
            ShowPage(0);

            if (!string.IsNullOrWhiteSpace(initialDir))
            {
                _txtDir.Text = initialDir;
                UpdateFolderHint();
            }
            else
            {
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    string detected = PatchEngine.DetectBestDirectory();
                    if (!string.IsNullOrEmpty(detected) && !IsDisposed)
                    {
                        BeginInvoke((Action)(() =>
                        {
                            if (string.IsNullOrWhiteSpace(_txtDir.Text))
                            {
                                _txtDir.Text = detected;
                                UpdateFolderHint();
                            }
                        }));
                    }
                });
            }
        }

        private Image LoadResImage(string name)
        {
            using (Stream s = PatchEngine.OpenEmbedded(name))
                return Image.FromStream(s);
        }

        private void BuildLayout()
        {
            PictureBox banner = new PictureBox
            {
                Dock = DockStyle.Top,
                Height = 90,
                SizeMode = PictureBoxSizeMode.StretchImage,
                Image = LoadResImage("Banner.png")
            };
            Controls.Add(banner);

            Panel footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 54,
                BackColor = SystemColors.Control
            };
            Panel sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = SystemColors.ControlDark };
            footer.Controls.Add(sep);

            _btnLicense = new Button { Text = "&Lisans", Location = new Point(18, 13), Size = new Size(88, 28) };
            _btnLicense.Click += (s, e) => ShowLicenseDialog();
            footer.Controls.Add(_btnLicense);

            _btnCancel = new Button { Text = "İptal", Location = new Point(534, 13), Size = new Size(88, 28) };
            _btnCancel.Click += (s, e) => { if (!_busy) Close(); };
            footer.Controls.Add(_btnCancel);

            _btnNext = new Button { Text = "Sonraki >", Location = new Point(436, 13), Size = new Size(90, 28) };
            _btnNext.Click += OnNextClick;
            footer.Controls.Add(_btnNext);

            _btnBack = new Button { Text = "< Geri", Location = new Point(340, 13), Size = new Size(88, 28) };
            _btnBack.Click += OnBackClick;
            footer.Controls.Add(_btnBack);

            Controls.Add(footer);

            _contentPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(26, 18, 26, 12),
                BackColor = SystemColors.Window
            };
            Controls.Add(_contentPanel);
            _contentPanel.BringToFront();

            _pages = new Panel[5];
            _pages[0] = BuildWelcomePage();
            _pages[1] = BuildFolderPage();
            _pages[2] = BuildActionPage();
            _pages[3] = BuildProgressPage();
            _pages[4] = BuildFinishPage();

            foreach (Panel p in _pages)
            {
                p.Dock = DockStyle.Fill;
                p.Visible = false;
                _contentPanel.Controls.Add(p);
            }
        }

        private Panel BuildWelcomePage()
        {
            Panel p = new Panel();
            p.Controls.Add(MakeLabel("Fallout: London Türkçe Yama'ya Hoş Geldiniz", 0, 0, 584, 30, 13f, FontStyle.Bold, ColHeader));
            p.Controls.Add(MakeLabel("Zyg00 · Windows x64", 0, 32, 584, 22, 9.5f, FontStyle.Regular, ColSub));
            p.Controls.Add(MakeLabel("Bu araç, Fallout: London Türkçe yamasını bilgisayarınıza kurar ve istediğinizde güvenle kaldırır.", 0, 66, 584, 44, 9.5f, FontStyle.Regular, SystemColors.WindowText));

            p.Controls.Add(MakeLabel("•  Steam, GOG ve MO2 / Vortex desteği", 0, 122, 286, 28, 9.5f, FontStyle.Regular, SystemColors.WindowText));
            p.Controls.Add(MakeLabel("•  Windows 10 ve Windows 11 (x64)", 296, 122, 288, 28, 9.5f, FontStyle.Regular, SystemColors.WindowText));
            p.Controls.Add(MakeLabel("•  Otomatik oyun klasörü tespiti", 0, 154, 286, 28, 9.5f, FontStyle.Regular, SystemColors.WindowText));
            p.Controls.Add(MakeLabel("•  Orijinal dosyaların otomatik yedeği", 296, 154, 288, 28, 9.5f, FontStyle.Regular, SystemColors.WindowText));
            p.Controls.Add(MakeLabel("•  Tek tıkla temiz kaldırma", 0, 186, 286, 28, 9.5f, FontStyle.Regular, SystemColors.WindowText));
            p.Controls.Add(MakeLabel("•  İnternetsiz çevrimdışı kurulum", 296, 186, 288, 28, 9.5f, FontStyle.Regular, SystemColors.WindowText));

            p.Controls.Add(MakeLabel("© 2026 Zyg00 — Fallout: London Türkçe Yama\r\nÜcretsiz ve resmî olmayan topluluk projesidir.", 0, 248, 584, 48, 8.8f, FontStyle.Regular, SystemColors.GrayText));
            return p;
        }

        private Panel BuildFolderPage()
        {
            Panel p = new Panel();
            p.Controls.Add(MakeLabel("Oyun Klasörünü Seçin", 0, 0, 584, 28, 12.5f, FontStyle.Bold, ColHeader));
            p.Controls.Add(MakeLabel("Otomatik bulunan Data klasörünü onaylayın veya Gözat ile LondonWorldSpace.esm içeren klasörü seçin.", 0, 30, 584, 40, 9f, FontStyle.Regular, ColSub));

            _txtDir = new TextBox { Location = new Point(0, 76), Size = new Size(486, 26) };
            _txtDir.TextChanged += (s, e) =>
            {
                _verifiedDir = "";
                _lastReport = null;
                _lblFolderStatus.Text = "";
                _lblIniStatus.Text = "";
                UpdateFolderHint();
            };
            p.Controls.Add(_txtDir);

            _btnBrowse = new Button { Text = "&Gözat...", Location = new Point(494, 74), Size = new Size(90, 28) };
            _btnBrowse.Click += (s, e) =>
            {
                using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                {
                    fbd.Description = "LondonWorldSpace.esm dosyasını içeren Fallout 4\\Data veya MO2/Vortex mod klasörünü seçin.";
                    fbd.ShowNewFolderButton = false;
                    if (Directory.Exists(_txtDir.Text)) fbd.SelectedPath = _txtDir.Text;
                    if (fbd.ShowDialog(this) == DialogResult.OK)
                        _txtDir.Text = fbd.SelectedPath;
                }
            };
            p.Controls.Add(_btnBrowse);

            PictureBox iconBox = new PictureBox
            {
                Location = new Point(0, 116),
                Size = new Size(28, 28),
                SizeMode = PictureBoxSizeMode.StretchImage,
                Image = LoadResImage("Klasor.png")
            };
            p.Controls.Add(iconBox);

            _lblFolderFound = MakeLabel("", 38, 118, 546, 26, 9.5f, FontStyle.Regular, SystemColors.WindowText);
            p.Controls.Add(_lblFolderFound);

            _lblFolderStatus = MakeLabel("", 38, 146, 546, 68, 9f, FontStyle.Regular, SystemColors.WindowText);
            p.Controls.Add(_lblFolderStatus);

            _btnVerify = new Button { Text = "&Sürümü doğrula", Location = new Point(38, 218), Size = new Size(134, 28) };
            _btnVerify.Click += (s, e) => RunVerifyAsync(false);
            p.Controls.Add(_btnVerify);

            _lblIniStatus = MakeLabel("", 0, 254, 584, 52, 8.5f, FontStyle.Regular, SystemColors.GrayText);
            p.Controls.Add(_lblIniStatus);

            return p;
        }

        private Panel BuildActionPage()
        {
            Panel p = new Panel();
            p.Controls.Add(MakeLabel("İşlemi Seçin", 0, 0, 584, 28, 12.5f, FontStyle.Bold, ColHeader));
            p.Controls.Add(MakeLabel("Devam etmeden önce oyunu kapatın.", 0, 30, 584, 24, 9f, FontStyle.Regular, ColSub));

            _radInstall = new RadioButton
            {
                Text = "Türkçe yamayı kur veya güncelle",
                Location = new Point(4, 68),
                Size = new Size(560, 28),
                Checked = !_initialRemove
            };
            _radRemove = new RadioButton
            {
                Text = "Türkçe yamayı kaldır (orijinal dosyalara dön)",
                Location = new Point(4, 100),
                Size = new Size(560, 28),
                Checked = _initialRemove
            };
            _radInstall.CheckedChanged += (s, e) => RefreshActionPage();
            _radRemove.CheckedChanged += (s, e) => RefreshActionPage();
            p.Controls.Add(_radInstall);
            p.Controls.Add(_radRemove);

            _lblActionNote = MakeLabel("", 0, 142, 584, 78, 9.2f, FontStyle.Regular, SystemColors.WindowText);
            p.Controls.Add(_lblActionNote);

            _lblActionIni = MakeLabel("", 0, 222, 584, 38, 8.5f, FontStyle.Regular, ColAmber);
            p.Controls.Add(_lblActionIni);

            _chkConsent = new CheckBox
            {
                Text = "Riskleri anladım ve bu klasöre Türkçe yamanın kurulmasını onaylıyorum.",
                Location = new Point(0, 264),
                Size = new Size(584, 36),
                Visible = false
            };
            _chkConsent.CheckedChanged += (s, e) => UpdateActionNextButton();
            p.Controls.Add(_chkConsent);

            return p;
        }

        private Panel BuildProgressPage()
        {
            Panel p = new Panel();
            _lblProgTitle = MakeLabel("Türkçe Yama Kuruluyor", 0, 0, 580, 26, 12.5f, FontStyle.Bold, ColHeader);
            p.Controls.Add(_lblProgTitle);
            _lblProgSub = MakeLabel("Hazırlanıyor...", 0, 30, 580, 22, 9.5f, FontStyle.Regular, SystemColors.WindowText);
            p.Controls.Add(_lblProgSub);
            _lblProgDetail = MakeLabel("", 0, 54, 580, 20, 8.8f, FontStyle.Regular, ColSub);
            p.Controls.Add(_lblProgDetail);

            _progBar = new ProgressBar
            {
                Location = new Point(0, 80),
                Size = new Size(584, 22),
                Minimum = 0,
                Maximum = 8
            };
            p.Controls.Add(_progBar);

            _progRows = new Label[5];
            for (int i = 0; i < 5; i++)
            {
                _progRows[i] = MakeLabel("", 0, 122 + i * 28, 584, 24, 9.5f, FontStyle.Regular, ColSub);
                p.Controls.Add(_progRows[i]);
            }
            return p;
        }

        private Panel BuildFinishPage()
        {
            Panel p = new Panel();
            _lblFinTitle = MakeLabel("", 0, 8, 580, 30, 14f, FontStyle.Bold, ColHeader);
            p.Controls.Add(_lblFinTitle);
            p.Controls.Add(MakeLabel("Zyg00 · Fallout: London Türkçe Yama · Windows x64", 0, 42, 580, 22, 9.5f, FontStyle.Regular, ColSub));
            _lblFinText = MakeLabel("", 0, 80, 580, 110, 9.5f, FontStyle.Regular, SystemColors.WindowText);
            p.Controls.Add(_lblFinText);
            _lblFinIni = MakeLabel("", 0, 196, 580, 56, 8.8f, FontStyle.Regular, ColAmber);
            p.Controls.Add(_lblFinIni);
            _lblFinGreeting = MakeLabel("İyi oyunlar!", 0, 260, 580, 26, 11f, FontStyle.Bold, ColHeader);
            p.Controls.Add(_lblFinGreeting);
            return p;
        }

        private static Label MakeLabel(string text, int x, int y, int w, int h, float size, FontStyle style, Color color)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                Font = new Font("Segoe UI", size, style),
                ForeColor = color,
                AutoSize = false
            };
        }

        private void ShowLicenseDialog()
        {
            using (Form dlg = new Form())
            {
                dlg.SuspendLayout();
                dlg.AutoScaleDimensions = new SizeF(96F, 96F);
                dlg.AutoScaleMode = AutoScaleMode.Dpi;
                dlg.Text = "Lisans — Fallout: London Türkçe Yama";
                dlg.ClientSize = new Size(560, 420);
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.Font = new Font("Segoe UI", 9.5f);

                TextBox tb = new TextBox
                {
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Vertical,
                    Location = new Point(14, 14),
                    Size = new Size(532, 352),
                    BackColor = SystemColors.Window,
                    Text = PatchEngine.ReadEmbeddedText("LICENSE.txt").Replace("\r\n", "\n").Replace("\n", "\r\n")
                };
                tb.SelectionStart = 0;
                tb.SelectionLength = 0;
                dlg.Controls.Add(tb);

                Button ok = new Button { Text = "Kapat", DialogResult = DialogResult.OK, Location = new Point(458, 378), Size = new Size(88, 28) };
                dlg.Controls.Add(ok);
                dlg.AcceptButton = ok;
                dlg.ResumeLayout(false);
                dlg.PerformLayout();
                dlg.ShowDialog(this);
            }
        }

        private void ShowPage(int idx)
        {
            _pageIndex = idx;
            for (int i = 0; i < _pages.Length; i++)
                _pages[i].Visible = (i == idx);

            _btnLicense.Visible = (idx == 0);
            _btnBack.Visible = (idx == 1 || idx == 2);
            _btnCancel.Visible = (idx != 4);
            _btnCancel.Enabled = (idx != 3);
            _btnNext.Enabled = true;

            if (idx == 0)
            {
                Text = "Fallout: London Türkçe Yama — Kurulum";
                _btnNext.Text = "Sonraki >";
            }
            else if (idx == 1)
            {
                Text = "Fallout: London Türkçe Yama — Klasör Seçimi";
                _btnNext.Text = "Sonraki >";
                UpdateFolderHint();
                if (!string.IsNullOrWhiteSpace(_txtDir.Text) && _verifiedDir != _txtDir.Text.Trim())
                    RunVerifyAsync(false);
            }
            else if (idx == 2)
            {
                RefreshActionPage();
            }
            else if (idx == 3)
            {
                _btnBack.Enabled = false;
                _btnNext.Enabled = false;
                _btnCancel.Enabled = false;
            }
            else if (idx == 4)
            {
                _btnNext.Text = "Bitir";
                _btnNext.Enabled = true;
            }
        }

        private void UpdateFolderHint()
        {
            string dir = _txtDir.Text.Trim().TrimEnd('\\');
            bool hasEsm = !string.IsNullOrEmpty(dir) &&
                          (File.Exists(Path.Combine(dir, "LondonWorldSpace.esm")) ||
                           File.Exists(Path.Combine(dir, PatchEngine.StateDirName, PatchEngine.TxStateName)));
            _lblFolderFound.Text = hasEsm
                ? "✓ LondonWorldSpace.esm bulundu."
                : "LondonWorldSpace.esm dosyasını içeren Fallout 4\\Data veya MO2/Vortex mod klasörünü seçin.";
        }

        private void RunVerifyAsync(bool advanceOnSuccess)
        {
            if (_busy) return;
            string dir = _txtDir.Text.Trim().TrimEnd('\\');
            if (string.IsNullOrEmpty(dir) ||
                (!File.Exists(Path.Combine(dir, "LondonWorldSpace.esm")) &&
                 !File.Exists(Path.Combine(dir, PatchEngine.StateDirName, PatchEngine.TxStateName))))
            {
                _lastReport = null;
                _verifiedDir = "";
                _lblFolderStatus.ForeColor = ColRed;
                _lblFolderStatus.Text = "KIRMIZI · Uyumsuz: LondonWorldSpace.esm bu klasörde bulunamadı.";
                return;
            }

            _busy = true;
            _btnVerify.Enabled = false;
            _btnNext.Enabled = false;
            _btnBrowse.Enabled = false;
            _lblFolderStatus.ForeColor = SystemColors.WindowText;
            _lblFolderStatus.Text = "LondonWorldSpace.esm, Interface BA2 arşivleri ve yama kaynakları doğrulanıyor...";

            ThreadPool.QueueUserWorkItem(_ =>
            {
                CheckReport rep;
                try
                {
                    rep = PatchEngine.EvaluateDirectory(dir, PatchEngine.GetManifest());
                }
                catch (Exception ex)
                {
                    rep = new CheckReport { Status = "RED", Detail = "Doğrulama hatası: " + ex.Message, IniStatus = "UNKNOWN" };
                }

                if (!IsDisposed)
                {
                    BeginInvoke((Action)(() =>
                    {
                        _busy = false;
                        _btnVerify.Enabled = true;
                        _btnNext.Enabled = true;
                        _btnBrowse.Enabled = true;
                        _lastReport = rep;

                        if (rep.IniStatus == "OK")
                        {
                            _lblIniStatus.ForeColor = ColGreen;
                            _lblIniStatus.Text = "INI kontrolü (salt okunur): bInvalidateOlderFiles=1 etkin.";
                        }
                        else if (rep.IniStatus == "MISSING")
                        {
                            _lblIniStatus.ForeColor = ColAmber;
                            _lblIniStatus.Text = "INI uyarısı (salt okunur): Fallout4Custom.ini / Fallout4.ini içinde [Archive] bInvalidateOlderFiles=1 bulunamadı. Kurucu INI dosyalarına yazmaz; gerekirse elle veya MO2 içinden etkinleştirin.";
                        }
                        else
                        {
                            _lblIniStatus.Text = "";
                        }

                        if (rep.Status == "GREEN")
                        {
                            _verifiedDir = dir;
                            _lblFolderStatus.ForeColor = ColGreen;
                            _lblFolderStatus.Text = "YEŞİL · " + rep.Detail + (rep.PendingTx ? " (Önceki yarım kalan işlem otomatik kurtarılacak.)" : "");
                            if (advanceOnSuccess) ShowPage(2);
                        }
                        else if (rep.Status == "YELLOW")
                        {
                            _verifiedDir = dir;
                            _lblFolderStatus.ForeColor = ColAmber;
                            _lblFolderStatus.Text = "SARI · Onay gerekli. 8 İngilizce kaynak doğrulandı, ancak dikkat gereken öğeler var:\r\n" + rep.Detail;
                            if (advanceOnSuccess) ShowPage(2);
                        }
                        else
                        {
                            _verifiedDir = "";
                            _lblFolderStatus.ForeColor = ColRed;
                            _lblFolderStatus.Text = "KIRMIZI · Uyumsuz: " + rep.Detail;
                        }
                    }));
                }
            });
        }

        private bool IsYellowInstall()
        {
            return _lastReport != null && _lastReport.Status == "YELLOW" && _radInstall.Checked;
        }

        private void RefreshActionPage()
        {
            _chkConsent.Checked = false;
            _chkConsent.Visible = IsYellowInstall();
            _lblActionNote.ForeColor = SystemColors.WindowText;

            if (_radRemove.Checked)
            {
                Text = "Fallout: London Türkçe Yama — Kaldırma";
                _btnNext.Text = "Kaldır";
                _lblActionNote.Text = "Yedeklenen orijinal dosyalar geri yüklenir, yama dosyaları temizlenir.\r\nOyun kayıtlarınıza ve ayarlarınıza dokunulmaz.";
                _lblActionIni.Text = "";
            }
            else
            {
                Text = "Fallout: London Türkçe Yama — Kurulum";
                _btnNext.Text = "Kur";
                if (IsYellowInstall())
                {
                    _lblActionNote.ForeColor = ColAmber;
                    _lblActionNote.Text = "SARI UYARI · Farklı/özel öğeler: " + _lastReport.Detail +
                        "\r\nYama kaynakları doğrulandı ancak standart dışı dosya/arşiv tespit edildi. Yalnızca güvendiğiniz kurulumu onaylayın.";
                }
                else if (_lastReport != null && _lastReport.AlreadyInstalled)
                {
                    _lblActionNote.Text = "Türkçe yama bu klasörde zaten kurulu ve doğrulandı.\r\nKur'a basarsanız dosyalar yeniden doğrulanır.";
                }
                else
                {
                    _lblActionNote.Text = "Orijinal dosyalarınız yedeklenir ve Türkçe yama uygulanır.\r\nOyun kayıtlarınıza ve ayarlarınıza dokunulmaz.";
                }

                _lblActionIni.Text = (_lastReport != null && _lastReport.IniStatus == "MISSING")
                    ? "Bilgi: Documents\\My Games\\Fallout4\\Fallout4Custom.ini içinde [Archive] bInvalidateOlderFiles=1 eksik görünüyor (MO2 kullanıyorsanız profil INI ayarlarını kontrol edin)."
                    : "";
            }
            UpdateActionNextButton();
        }

        private void UpdateActionNextButton()
        {
            if (_pageIndex == 2)
                _btnNext.Enabled = !IsYellowInstall() || _chkConsent.Checked;
        }

        private void SetProgressStep(int active, bool removing, bool filesApplied)
        {
            string[] names = new[]
            {
                "Oyun dosyalarını ve kaynakları doğrulama",
                removing ? "Yedekleri doğrulama ve geri yüklemeyi hazırlama" : "Özgün dosyaları yedekleme",
                removing ? "Özgün dosyaları geri yükleme ve temizleme" : "8 hedef dosyayı yerinde (in-place) üretme",
                "Dosya erişim izinlerini kontrol etme",
                "SHA-256 bütünlük doğrulaması"
            };
            for (int i = 0; i < 5; i++)
            {
                string pref = "○  ";
                if (i < active) pref = "✓  ";
                else if (i == active) pref = "●  ";
                if (active == 4 && !filesApplied && (i == 2 || i == 3)) pref = "—  ";
                _progRows[i].Text = pref + names[i];
                _progRows[i].Font = new Font("Segoe UI", 9.5f, i == active ? FontStyle.Bold : FontStyle.Regular);
                _progRows[i].ForeColor = i == active ? ColHeader : ColSub;
            }
        }

        private void StartOperation()
        {
            bool removing = _radRemove.Checked;
            string dir = _txtDir.Text.Trim().TrimEnd('\\');
            string consent = IsYellowInstall() ? ("accepted-" + _lastReport.ReviewHash) : "";

            ShowPage(3);
            _busy = true;
            _lblProgTitle.Text = removing ? "Türkçe Yama Kaldırılıyor" : "Türkçe Yama Kuruluyor";
            _lblProgSub.Text = "İşlem başlatılıyor...";
            _lblProgDetail.Text = "";
            _progBar.Style = ProgressBarStyle.Marquee;
            SetProgressStep(-1, removing, false);

            bool appliedAny = false;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                Action<string> onLog = (line) =>
                {
                    if (IsDisposed) return;
                    BeginInvoke((Action)(() =>
                    {
                        if (line == "VERIFY")
                        {
                            SetProgressStep(0, removing, appliedAny);
                            _progBar.Style = ProgressBarStyle.Marquee;
                            _lblProgSub.Text = "Oyun dosyaları doğrulanıyor...";
                            _lblProgDetail.Text = "SHA-256 ve kaynak bütünlüğü kontrolü";
                        }
                        else if (line == "BACKUP")
                        {
                            SetProgressStep(1, removing, appliedAny);
                            _lblProgSub.Text = "Özgün dosyalar yedekleniyor...";
                            _lblProgDetail.Text = ".FalloutLondon-TR yedek dizini hazırlanıyor.";
                        }
                        else if (line == "PREPARE")
                        {
                            SetProgressStep(1, removing, appliedAny);
                            _lblProgSub.Text = "Geri yükleme hazırlanıyor...";
                            _lblProgDetail.Text = "Yedeklerin SHA-256 bütünlüğü doğrulanıyor.";
                        }
                        else if (line.StartsWith("APPLY ", StringComparison.Ordinal))
                        {
                            appliedAny = true;
                            SetProgressStep(2, removing, appliedAny);
                            string[] pts = line.Split(' ');
                            int cur = pts.Length > 1 ? int.Parse(pts[1], CultureInfo.InvariantCulture) : 0;
                            int tot = pts.Length > 2 ? int.Parse(pts[2], CultureInfo.InvariantCulture) : 8;
                            _progBar.Style = ProgressBarStyle.Blocks;
                            _progBar.Maximum = Math.Max(1, tot);
                            _progBar.Value = Math.Min(tot, cur);
                            _lblProgSub.Text = removing ? "Özgün dosyalar geri yükleniyor..." : "Türkçe yama yerinde (in-place) uygulanıyor...";
                            _lblProgDetail.Text = cur + " / " + tot + " dosya";
                        }
                        else if (line == "ACL")
                        {
                            SetProgressStep(3, removing, appliedAny);
                            _lblProgSub.Text = "Dosya erişim izinleri kontrol ediliyor...";
                            _lblProgDetail.Text = "";
                        }
                        else if (line == "FINAL")
                        {
                            SetProgressStep(4, removing, appliedAny);
                            _progBar.Style = ProgressBarStyle.Blocks;
                            _progBar.Value = _progBar.Maximum;
                            _lblProgSub.Text = removing ? "Geri yükleme doğrulanıyor..." : "Kurulum doğrulanıyor...";
                            _lblProgDetail.Text = "SHA-256 bütünlük kontrolü";
                        }
                        else if (line == "RECOVER")
                        {
                            SetProgressStep(-1, removing, appliedAny);
                            _progBar.Style = ProgressBarStyle.Marquee;
                            _lblProgSub.Text = "Önceki kesinti geri alınıyor...";
                            _lblProgDetail.Text = "Yedeklerden güvenli kurtarma";
                        }
                    }));
                };

                OpResult res;
                try
                {
                    res = removing ? PatchEngine.Remove(dir, onLog) : PatchEngine.Install(dir, consent, onLog);
                }
                catch (Exception ex)
                {
                    res = new OpResult { ExitCode = 2, Message = "Beklenmeyen hata: " + ex.Message };
                }

                if (!IsDisposed)
                {
                    BeginInvoke((Action)(() =>
                    {
                        _busy = false;
                        _lastOpResult = res;
                        PopulateFinishPage(removing, res);
                        ShowPage(4);
                    }));
                }
            });
        }

        private void PopulateFinishPage(bool removing, OpResult res)
        {
            _lblFinIni.Text = "";
            if (res.ExitCode != 0)
            {
                _lblFinTitle.ForeColor = ColRed;
                _lblFinTitle.Text = removing ? "Kaldırma Tamamlanamadı" : "Kurulum Tamamlanamadı";
                _lblFinText.Text = res.Message;
                _lblFinGreeting.Visible = false;
                return;
            }

            _lblFinTitle.ForeColor = ColHeader;
            if (removing)
            {
                _lblFinTitle.Text = "Türkçe Yama Kaldırıldı";
                _lblFinText.Text = "✓  Yedeklenen özgün dosyalar geri yüklendi ve SHA-256 ile doğrulandı.\r\n" +
                                   "✓  BA2 arşivlerinden yeni üretilen gevşek dosyalar temizlendi.\r\n\r\n" +
                                   "Oyun kayıtlarınıza ve INI ayarlarınıza müdahale edilmedi.";
                _lblFinGreeting.Visible = false;
            }
            else if (IsYellowInstall())
            {
                _lblFinTitle.Text = "Türkçe Yama Kuruldu (Sarı Onaylı)";
                _lblFinText.Text = "✓  8 hedef dosya yerinde üretildi ve SHA-256 ile doğrulandı.\r\n" +
                                   "✓  Özgün dosyalar .FalloutLondon-TR altında yedeklendi.\r\n\r\n" +
                                   "Not: " + _lastReport.Detail;
                _lblFinGreeting.Visible = true;
            }
            else
            {
                _lblFinTitle.Text = "Türkçe Yama Başarıyla Kuruldu";
                _lblFinText.Text = "✓  8 hedef dosya yerinde üretildi ve SHA-256 ile doğrulandı.\r\n" +
                                   "✓  Özgün dosyalar .FalloutLondon-TR altında yedeklendi.\r\n\r\n" +
                                   "Artık Fallout: London'ı Türkçe olarak oynayabilirsiniz.";
                _lblFinGreeting.Visible = true;
            }

            if (!removing && res.IniStatus == "MISSING")
            {
                _lblFinIni.Text = "INI Hatırlatması (salt okunur): Gevşek yama dosyalarının yüklenmesi için Documents\\My Games\\Fallout4\\Fallout4Custom.ini dosyasındaki [Archive] altına bInvalidateOlderFiles=1 ve sResourceDataDirsFinal= satırlarının ekli olduğundan emin olun.";
            }
        }

        private void OnBackClick(object sender, EventArgs e)
        {
            if (_busy) return;
            if (_pageIndex == 1) ShowPage(0);
            else if (_pageIndex == 2) ShowPage(1);
        }

        private void OnNextClick(object sender, EventArgs e)
        {
            if (_busy) return;
            if (_pageIndex == 0) ShowPage(1);
            else if (_pageIndex == 1)
            {
                string dir = _txtDir.Text.Trim().TrimEnd('\\');
                if (_verifiedDir == dir && _lastReport != null && _lastReport.Status != "RED")
                    ShowPage(2);
                else
                    RunVerifyAsync(true);
            }
            else if (_pageIndex == 2) StartOperation();
            else if (_pageIndex == 4) Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_busy) e.Cancel = true;
            base.OnFormClosing(e);
        }
    }
}
