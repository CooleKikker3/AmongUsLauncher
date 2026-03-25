using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AmongUsLauncher
{
    public partial class AmongUsLauncher : Form
    {
        Dictionary<string, string> versionDownloads = new Dictionary<string, string>();
        string configFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TOU-MiraLauncher");
        string configFile;
        private ComboBox comboBox1;
        private Button buttonInstall;
        private Button buttonDeleteAll;
        private Button buttonExit;

        public AmongUsLauncher()
        {
            InitializeComponent();
            comboBox1.DropDownStyle = ComboBoxStyle.DropDownList;
            configFile = Path.Combine(configFolder, "config.json");

            byte[] iconBytes = Properties.Resources.AppIcon;
            using (MemoryStream ms = new MemoryStream(iconBytes))
            {
                this.Icon = new Icon(ms);
            }

            // Check auto-update
            _ = CheckForLauncherUpdate();

            LoadVersions();
        }

        private async Task CheckForLauncherUpdate()
        {
            try
            {
                using HttpClient client = new HttpClient();
                client.DefaultRequestHeaders.UserAgent.ParseAdd("request");

                string url = "https://api.github.com/repos/CooleKikker3/AmongUsLauncher/releases/latest";
                string json = await client.GetStringAsync(url);
                var release = JsonDocument.Parse(json).RootElement;

                string tag = release.GetProperty("tag_name").GetString();
                string latestVersion = tag.Replace("v", "");
                string currentVersion = "0.0.3"; // pas hier je eigen versie aan

                if (string.Compare(latestVersion, currentVersion) <= 0) return;

                // Zoek ZIP in assets
                string downloadUrl = null;
                foreach (var asset in release.GetProperty("assets").EnumerateArray())
                {
                    string name = asset.GetProperty("name").GetString();
                    if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        downloadUrl = asset.GetProperty("browser_download_url").GetString();
                        break;
                    }
                }
                if (downloadUrl == null) return;

                var result = MessageBox.Show(
                    $"Er is een nieuwe launcher-versie beschikbaar ({latestVersion}).\nWil je deze updaten?",
                    "Update beschikbaar",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information
                );
                if (result != DialogResult.Yes) return;

                // Download ZIP
                string tempZip = Path.Combine(configFolder, "tempLauncher.zip");
                var data = await client.GetByteArrayAsync(downloadUrl);
                File.WriteAllBytes(tempZip, data);

                // Pak uit naar tijdelijke map
                string tempExtract = Path.Combine(configFolder, "tempLauncher");
                if (Directory.Exists(tempExtract)) Directory.Delete(tempExtract, true);
                ZipFile.ExtractToDirectory(tempZip, tempExtract);

                // Schrijf batchbestand dat de update uitvoert
                string batchFile = Path.Combine(configFolder, "update.bat");
                File.WriteAllText(batchFile,
        $@"@echo off
timeout /t 1 /nobreak > nul
xcopy ""{tempExtract}\\*"" ""{AppDomain.CurrentDomain.BaseDirectory}"" /E /Y /I
start """" ""{AppDomain.CurrentDomain.BaseDirectory}AmongUsLauncher.exe""
rd /s /q ""{tempExtract}""
del ""{tempZip}""
del ""%~f0""");

                // Start batch en sluit huidige launcher
                Process.Start(new ProcessStartInfo()
                {
                    FileName = batchFile,
                    UseShellExecute = true,
                    CreateNoWindow = true
                });
                Application.Exit();
            }
            catch
            {
                // fouten negeren
            }
        }

        private async void LoadVersions()
        {
            using HttpClient client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("request");
            string url = "https://api.github.com/repos/AU-Avengers/TOU-Mira/releases";
            string json = await client.GetStringAsync(url);

            var releases = JsonDocument.Parse(json).RootElement;
            comboBox1.Items.Clear();
            versionDownloads.Clear();

            string newestVersion = null;

            foreach (var release in releases.EnumerateArray())
            {
                string tag = release.GetProperty("tag_name").GetString();
                string versionNumber = tag.Replace("v", "");
                if (newestVersion == null) newestVersion = versionNumber; // eerste = nieuwste
                var assets = release.GetProperty("assets");

                if (assets.GetArrayLength() > 0)
                {
                    string downloadUrl = null;
                    foreach (var asset in assets.EnumerateArray())
                    {
                        string name = asset.GetProperty("name").GetString();
                        if (name.Contains("Steam", StringComparison.OrdinalIgnoreCase))
                        {
                            downloadUrl = asset.GetProperty("browser_download_url").GetString();
                            break;
                        }
                    }

                    if (!string.IsNullOrEmpty(downloadUrl))
                    {
                        versionDownloads[versionNumber] = downloadUrl;
                        comboBox1.Items.Add("Versie " + versionNumber);
                    }
                }
            }

            // Voeg bovenaan "Nieuwste Versie" toe
            if (newestVersion != null)
            {
                comboBox1.Items.Insert(0, "Nieuwste Versie (" + newestVersion + ")");
                comboBox1.SelectedIndex = 0;
            }
            else if (comboBox1.Items.Count > 0)
            {
                comboBox1.SelectedIndex = 0;
            }
        }

        private void buttonInstall_Click(object sender, EventArgs e)
        {
            if (comboBox1.SelectedItem == null) return;

            string selectedText = comboBox1.SelectedItem.ToString();
            string version = selectedText.Contains("Nieuwste Versie")
                ? selectedText.Split('(', ')')[1]
                : selectedText.Replace("Versie ", "");

            _ = StartGame(version);
        }

        private async Task StartGame(string version)
        {
            string versionFolder = Path.Combine(configFolder, "versions", version);
            string exePath = Path.Combine(versionFolder, "Among Us.exe");

            buttonInstall.Text = "LADEN…";
            buttonInstall.Enabled = false;

            if (!Directory.Exists(versionFolder) || !File.Exists(exePath))
            {
                if (!versionDownloads.ContainsKey(version))
                {
                    MessageBox.Show("Downloadlink voor deze versie niet gevonden.");
                    buttonInstall.Text = "SPELEN";
                    buttonInstall.Enabled = true;
                    return;
                }

                string downloadUrl = versionDownloads[version];
                await InstallAsync(downloadUrl, versionFolder);
            }

            if (File.Exists(exePath))
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(exePath)
                    {
                        WorkingDirectory = versionFolder,
                        UseShellExecute = true
                    };
                    Process.Start(psi);
                    Application.Exit();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Kan Among Us niet starten: " + ex.Message);
                    buttonInstall.Text = "SPELEN";
                    buttonInstall.Enabled = true;
                }
            }
            else
            {
                MessageBox.Show("Among Us.exe niet gevonden in de versie-map.");
                buttonInstall.Text = "SPELEN";
                buttonInstall.Enabled = true;
            }
        }

        private async Task InstallAsync(string downloadUrl, string versionFolder)
        {
            string amongUsPath = GetAmongUsInstallPath();
            if (amongUsPath == null)
            {
                MessageBox.Show("Geen geldige Among Us installatie gevonden.");
                buttonInstall.Text = "SPELEN";
                buttonInstall.Enabled = true;
                return;
            }

            try { CopyDirectory(amongUsPath, versionFolder); }
            catch (Exception ex) { MessageBox.Show("Fout bij kopiëren: " + ex.Message); buttonInstall.Text = "SPELEN"; buttonInstall.Enabled = true; return; }

            string tempZip = Path.Combine(versionFolder, "release.zip");

            try
            {
                using (HttpClient client = new HttpClient())
                {
                    var data = await client.GetByteArrayAsync(downloadUrl);
                    File.WriteAllBytes(tempZip, data);
                }

                string tempExtract = Path.Combine(versionFolder, "temp_extract");
                if (Directory.Exists(tempExtract)) Directory.Delete(tempExtract, true);
                ZipFile.ExtractToDirectory(tempZip, tempExtract);

                string bepInExFolder = null;
                foreach (var dir in Directory.GetDirectories(tempExtract, "*", SearchOption.AllDirectories))
                {
                    if (Path.GetFileName(dir).Equals("BepInEx", StringComparison.OrdinalIgnoreCase))
                    {
                        bepInExFolder = Path.GetDirectoryName(dir);
                        break;
                    }
                }

                if (bepInExFolder == null)
                {
                    MessageBox.Show("Geen BepInEx-map gevonden!");
                    Directory.Delete(tempExtract, true);
                    File.Delete(tempZip);
                    buttonInstall.Text = "SPELEN";
                    buttonInstall.Enabled = true;
                    return;
                }

                CopyDirectory(bepInExFolder, versionFolder);

                Directory.Delete(tempExtract, true);
                File.Delete(tempZip);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Fout tijdens installatie: " + ex.Message);
            }
            finally
            {
                buttonInstall.Text = "SPELEN";
                buttonInstall.Enabled = true;
            }
        }

        private string GetAmongUsInstallPath()
        {
            Directory.CreateDirectory(configFolder);
            if (File.Exists(configFile))
            {
                string savedPath = File.ReadAllText(configFile);
                if (ValidateAmongUsPath(savedPath)) return savedPath;
            }

            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string defaultPath = Path.Combine(programFiles, "Steam", "steamapps", "common", "Among Us");
            if (ValidateAmongUsPath(defaultPath)) { SaveInstallPath(defaultPath); return defaultPath; }

            using FolderBrowserDialog dialog = new FolderBrowserDialog { Description = "Selecteer de Among Us installatiemap" };
            if (dialog.ShowDialog() == DialogResult.OK && ValidateAmongUsPath(dialog.SelectedPath)) { SaveInstallPath(dialog.SelectedPath); return dialog.SelectedPath; }

            MessageBox.Show("Ongeldige Among Us map geselecteerd.");
            return null;
        }

        private bool ValidateAmongUsPath(string path)
        {
            if (!Directory.Exists(path)) return false;
            if (!File.Exists(Path.Combine(path, "Among Us.exe"))) return false;

            string bepInExPath = Path.Combine(path, "BepInEx");
            if (Directory.Exists(bepInExPath))
            {
                MessageBox.Show("Er is al een BepInEx installatie aanwezig. Verwijder deze eerst.");
                return false;
            }

            return true;
        }

        private void SaveInstallPath(string path) => File.WriteAllText(configFile, path);

        private void CopyDirectory(string sourceDir, string targetDir)
        {
            Directory.CreateDirectory(targetDir);

            foreach (var file in Directory.GetFiles(sourceDir))
            {
                string destFile = Path.Combine(targetDir, Path.GetFileName(file));
                File.Copy(file, destFile, true);
            }

            foreach (var dir in Directory.GetDirectories(sourceDir))
            {
                string destDir = Path.Combine(targetDir, Path.GetFileName(dir));
                CopyDirectory(dir, destDir);
            }
        }

        private void comboBox1_SelectedIndexChanged(object sender, EventArgs e) { }
        private void buttonExit_Click(object sender, EventArgs e) => Application.Exit();
        private void buttonDeleteAll_Click(object sender, EventArgs e) => DeleteAllVersions();

        private void DeleteAllVersions()
        {
            string versionsFolder = Path.Combine(configFolder, "versions");
            if (!Directory.Exists(versionsFolder)) { MessageBox.Show("Geen geïnstalleerde versies."); return; }

            var result = MessageBox.Show(
                "Weet je zeker dat je alle versies wilt verwijderen?",
                "Bevestig verwijderen",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning
            );

            if (result != DialogResult.Yes) return;

            try { Directory.Delete(versionsFolder, true); MessageBox.Show("Alle versies zijn verwijderd."); }
            catch (Exception ex) { MessageBox.Show("Fout bij verwijderen: " + ex.Message); }
        }

        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(AmongUsLauncher));
            comboBox1 = new ComboBox();
            buttonInstall = new Button();
            buttonDeleteAll = new Button();
            buttonExit = new Button();
            SuspendLayout();
            // 
            // comboBox1
            // 
            comboBox1.Font = new Font("Segoe UI", 14F);
            comboBox1.Location = new Point(12, 618);
            comboBox1.Name = "comboBox1";
            comboBox1.Size = new Size(473, 33);
            comboBox1.TabIndex = 0;
            comboBox1.SelectedIndexChanged += comboBox1_SelectedIndexChanged;
            // 
            // buttonInstall
            // 
            buttonInstall.BackColor = Color.FromArgb(0, 192, 192);
            buttonInstall.Font = new Font("Unispace", 24.75F, FontStyle.Bold);
            buttonInstall.Location = new Point(12, 657);
            buttonInstall.Name = "buttonInstall";
            buttonInstall.Size = new Size(473, 88);
            buttonInstall.TabIndex = 1;
            buttonInstall.Text = "SPELEN";
            buttonInstall.UseVisualStyleBackColor = false;
            buttonInstall.Click += buttonInstall_Click;
            // 
            // buttonDeleteAll
            // 
            buttonDeleteAll.BackColor = Color.Transparent;
            buttonDeleteAll.BackgroundImage = (Image)resources.GetObject("buttonDeleteAll.BackgroundImage");
            buttonDeleteAll.BackgroundImageLayout = ImageLayout.Zoom;
            buttonDeleteAll.FlatAppearance.BorderSize = 0;
            buttonDeleteAll.FlatStyle = FlatStyle.Flat;
            buttonDeleteAll.Location = new Point(12, 12);
            buttonDeleteAll.Name = "buttonDeleteAll";
            buttonDeleteAll.Size = new Size(75, 75);
            buttonDeleteAll.TabIndex = 2;
            buttonDeleteAll.UseVisualStyleBackColor = false;
            buttonDeleteAll.Click += buttonDeleteAll_Click;
            // 
            // buttonExit
            // 
            buttonExit.BackColor = Color.Transparent;
            buttonExit.BackgroundImage = (Image)resources.GetObject("buttonExit.BackgroundImage");
            buttonExit.BackgroundImageLayout = ImageLayout.Zoom;
            buttonExit.FlatAppearance.BorderSize = 0;
            buttonExit.FlatStyle = FlatStyle.Flat;
            buttonExit.Location = new Point(416, 12);
            buttonExit.Name = "buttonExit";
            buttonExit.Size = new Size(75, 75);
            buttonExit.TabIndex = 3;
            buttonExit.UseVisualStyleBackColor = false;
            buttonExit.Click += buttonExit_Click;
            // 
            // AmongUsLauncher
            // 
            BackgroundImage = (Image)resources.GetObject("$this.BackgroundImage");
            BackgroundImageLayout = ImageLayout.Stretch;
            ClientSize = new Size(503, 757);
            Controls.Add(comboBox1);
            Controls.Add(buttonInstall);
            Controls.Add(buttonDeleteAll);
            Controls.Add(buttonExit);
            FormBorderStyle = FormBorderStyle.None;
            Name = "AmongUsLauncher";
            Text = "Among Us Launcher";
            ResumeLayout(false);
        }
    }
}