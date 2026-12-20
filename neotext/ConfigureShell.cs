// SPDX-License-Identifier: GPL-3.0-or-later
//
// NeoText - Lightweight, Native Windows Markdown & Document Workspace
// Copyright (C) 2026 The NeoText Project (atukay) <https://github.com/atukay/NeoText>
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program. If not, see <https://www.gnu.org/licenses/>.

using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace NeoText
{
    class ConfigureShell
    {
        [DllImport("shell32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern void SHChangeNotify(uint wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

        private const uint SHCNE_ASSOCCHANGED = 0x08000000;
        private const uint SHCNF_IDLIST = 0x0000;

        static void Main(string[] args)
        {
            string appDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            string exePath = Path.Combine(appDir, "NeoText.exe");
            string openCommand = "\"" + exePath + "\" \"%1\"";
            string menuText = "NeoText ile Aç";

            // Local AppData permanent physical icon cache (Guarantees instant availability at early OS boot before cloud mounts)
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string localAssetsDir = Path.Combine(localAppData, "Antigravity Apps", "NeoText", "assets");
            try
            {
                if (!Directory.Exists(localAssetsDir))
                {
                    Directory.CreateDirectory(localAssetsDir);
                }
            }
            catch { }

            string srcAppIco = File.Exists(Path.Combine(appDir, @"assets\app.ico")) 
                ? Path.Combine(appDir, @"assets\app.ico") 
                : Path.Combine(appDir, @"assets\neotext_app.ico");
            string docAssetPath = Path.Combine(appDir, @"assets\doc.ico");
            string txtAssetPath = Path.Combine(appDir, @"assets\txt.ico");
            string genericAssetPath = Path.Combine(appDir, @"assets\generic_doc.ico");
            string srcDocIco = File.Exists(docAssetPath) ? docAssetPath : srcAppIco;
            string srcTxtIco = File.Exists(txtAssetPath) ? txtAssetPath : srcAppIco;
            string srcGenericIco = File.Exists(genericAssetPath) ? genericAssetPath : srcDocIco;

            string localAppIco = Path.Combine(localAssetsDir, "app.ico");
            string localDocIco = Path.Combine(localAssetsDir, "doc.ico");
            string localTxtIco = Path.Combine(localAssetsDir, "txt.ico");
            string localGenericIco = Path.Combine(localAssetsDir, "generic_doc.ico");

            try
            {
                if (File.Exists(srcAppIco)) File.Copy(srcAppIco, localAppIco, true);
                if (File.Exists(srcDocIco)) File.Copy(srcDocIco, localDocIco, true);
                if (File.Exists(srcTxtIco)) File.Copy(srcTxtIco, localTxtIco, true);
                if (File.Exists(srcGenericIco)) File.Copy(srcGenericIco, localGenericIco, true);
            }
            catch (Exception ex)
            {
                Console.WriteLine("Notice mirroring icons to LocalAppData: " + ex.Message);
            }

            // Quoted icon paths for Registry DefaultIcon standard
            string quotedAppIco = "\"" + (File.Exists(localAppIco) ? localAppIco : srcAppIco) + "\"";
            string quotedDocIco = "\"" + (File.Exists(localDocIco) ? localDocIco : srcDocIco) + "\"";
            string quotedTxtIco = "\"" + (File.Exists(localTxtIco) ? localTxtIco : srcTxtIco) + "\"";
            string quotedGenericIco = "\"" + (File.Exists(localGenericIco) ? localGenericIco : srcGenericIco) + "\"";
            string contextMenuAppIcon = File.Exists(localAppIco) ? localAppIco : srcAppIco;

            try { Console.OutputEncoding = System.Text.Encoding.UTF8; } catch { }
            Console.WriteLine("Registering NeoText Windows Shell Associations (MD, Markdown, TXT, Generic)...");

            // Create / update Windows Start Menu shortcut
            try
            {
                string programsDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                string shortcutPath = Path.Combine(programsDir, "NeoText.lnk");
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType != null)
                {
                    dynamic shell = Activator.CreateInstance(shellType);
                    dynamic shortcut = shell.CreateShortcut(shortcutPath);
                    shortcut.TargetPath = exePath;
                    shortcut.WorkingDirectory = appDir;
                    shortcut.Description = "Simple and Lightweight Text Viewer/Editor for Windows";
                    shortcut.IconLocation = (File.Exists(localAppIco) ? localAppIco : srcAppIco) + ",0";
                    shortcut.Save();
                    Console.WriteLine("Start Menu shortcut created: " + shortcutPath);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Notice creating Start Menu shortcut: " + ex.Message);
            }

            // Clean up legacy NeoMD registry entries and unsafe executable shell associations (.bat / .cmd)
            CleanLegacyNeoMDKeys();
            CleanUnsafeExecutableAssociations();

            // 1. Right-click on any file
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\*\shell\NeoText"))
            {
                if (key != null)
                {
                    key.SetValue("", menuText);
                    key.SetValue("Icon", contextMenuAppIcon);
                    using (RegistryKey cmdKey = key.CreateSubKey("command"))
                    {
                        if (cmdKey != null) cmdKey.SetValue("", openCommand);
                    }
                }
            }

            // 2. Right-click on .md files
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\SystemFileAssociations\.md\shell\NeoText"))
            {
                if (key != null)
                {
                    key.SetValue("", menuText);
                    key.SetValue("Icon", contextMenuAppIcon);
                    using (RegistryKey cmdKey = key.CreateSubKey("command"))
                    {
                        if (cmdKey != null) cmdKey.SetValue("", openCommand);
                    }
                }
            }

            // 3. Document Icon for .md files
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\SystemFileAssociations\.md\DefaultIcon"))
            {
                if (key != null) key.SetValue("", quotedDocIco);
            }

            // 4. Right-click on .markdown files
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\SystemFileAssociations\.markdown\shell\NeoText"))
            {
                if (key != null)
                {
                    key.SetValue("", menuText);
                    key.SetValue("Icon", contextMenuAppIcon);
                    using (RegistryKey cmdKey = key.CreateSubKey("command"))
                    {
                        if (cmdKey != null) cmdKey.SetValue("", openCommand);
                    }
                }
            }

            // 5. Document Icon for .markdown files
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\SystemFileAssociations\.markdown\DefaultIcon"))
            {
                if (key != null) key.SetValue("", quotedDocIco);
            }

            // 6. Right-click and DefaultIcon on .txt files
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\SystemFileAssociations\.txt\shell\NeoText"))
            {
                if (key != null)
                {
                    key.SetValue("", menuText);
                    key.SetValue("Icon", contextMenuAppIcon);
                    using (RegistryKey cmdKey = key.CreateSubKey("command"))
                    {
                        if (cmdKey != null) cmdKey.SetValue("", openCommand);
                    }
                }
            }
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\SystemFileAssociations\.txt\DefaultIcon"))
            {
                if (key != null) key.SetValue("", quotedTxtIco);
            }

            // 7. HKCU\Software\Classes\.md mapping
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.md"))
            {
                if (key != null)
                {
                    key.SetValue("", "NeoText.Document");
                    key.SetValue("Content Type", "text/markdown");
                    key.SetValue("PerceivedType", "document");
                    using (RegistryKey iconKey = key.CreateSubKey("DefaultIcon"))
                    {
                        if (iconKey != null) iconKey.SetValue("", quotedDocIco);
                    }
                    using (RegistryKey progidsKey = key.CreateSubKey("OpenWithProgids"))
                    {
                        if (progidsKey != null) progidsKey.SetValue("NeoText.Document", new byte[0], RegistryValueKind.None);
                    }
                }
            }

            // 8. HKCU\Software\Classes\.markdown mapping
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.markdown"))
            {
                if (key != null)
                {
                    key.SetValue("", "NeoText.Document");
                    key.SetValue("Content Type", "text/markdown");
                    key.SetValue("PerceivedType", "document");
                    using (RegistryKey iconKey = key.CreateSubKey("DefaultIcon"))
                    {
                        if (iconKey != null) iconKey.SetValue("", quotedDocIco);
                    }
                    using (RegistryKey progidsKey = key.CreateSubKey("OpenWithProgids"))
                    {
                        if (progidsKey != null) progidsKey.SetValue("NeoText.Document", new byte[0], RegistryValueKind.None);
                    }
                }
            }

            // 9. HKCU\Software\Classes\.txt mapping
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.txt"))
            {
                if (key != null)
                {
                    key.SetValue("", "NeoText.TextDocument");
                    key.SetValue("Content Type", "text/plain");
                    key.SetValue("PerceivedType", "document");
                    using (RegistryKey iconKey = key.CreateSubKey("DefaultIcon"))
                    {
                        if (iconKey != null) iconKey.SetValue("", quotedTxtIco);
                    }
                    using (RegistryKey progidsKey = key.CreateSubKey("OpenWithProgids"))
                    {
                        if (progidsKey != null) progidsKey.SetValue("NeoText.TextDocument", new byte[0], RegistryValueKind.None);
                    }
                }
            }

            // 9b. HKCU\Software\Classes\txtfile DefaultIcon mapping
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\txtfile\DefaultIcon"))
            {
                if (key != null) key.SetValue("", quotedTxtIco);
            }

            // 9c. OpenWithProgids for additional Markdown & Generic supported formats (uses generic_doc.ico)
            string[] extraMdExts = new string[] { ".mdown", ".mkd", ".mkdn" };
            foreach (string ext in extraMdExts)
            {
                using (RegistryKey progKey = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ext + @"\OpenWithProgids"))
                {
                    if (progKey != null) progKey.SetValue("NeoText.Document", new byte[0], RegistryValueKind.None);
                }
                using (RegistryKey iconKey = Registry.CurrentUser.CreateSubKey(@"Software\Classes\SystemFileAssociations\" + ext + @"\DefaultIcon"))
                {
                    if (iconKey != null) iconKey.SetValue("", quotedDocIco);
                }
            }

            string[] genericExts = new string[] {
                ".text", ".log",
                ".json", ".xml", ".ini", ".cfg", ".conf",
                ".yaml", ".yml", ".toml", ".csv", ".tsv",
                ".sql", ".py", ".js", ".ts", ".cs", ".sh",
                ".env", ".properties"
            };
            foreach (string ext in genericExts)
            {
                using (RegistryKey progKey = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ext + @"\OpenWithProgids"))
                {
                    if (progKey != null) progKey.SetValue("NeoText.GenericDocument", new byte[0], RegistryValueKind.None);
                }
            }

            // 10. HKCU\Software\Classes\Applications\NeoText.exe
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\NeoText.exe"))
            {
                if (key != null)
                {
                    key.SetValue("", "NeoText");
                    key.SetValue("FriendlyAppName", "NeoText");
                    using (RegistryKey iconKey = key.CreateSubKey("DefaultIcon"))
                    {
                        if (iconKey != null) iconKey.SetValue("", quotedAppIco);
                    }
                    using (RegistryKey cmdKey = key.CreateSubKey(@"shell\open\command"))
                    {
                        if (cmdKey != null) cmdKey.SetValue("", openCommand);
                    }
                    using (RegistryKey supKey = key.CreateSubKey("SupportedTypes"))
                    {
                        if (supKey != null)
                        {
                            string[] exts = new string[] {
                                ".md", ".markdown", ".mdown", ".mkd", ".mkdn",
                                ".txt", ".text", ".log",
                                ".json", ".xml", ".ini", ".cfg", ".conf",
                                ".yaml", ".yml", ".toml", ".csv", ".tsv",
                                ".sql", ".py", ".js", ".ts", ".cs", ".sh",
                                ".env", ".properties"
                            };
                            foreach (string ext in exts)
                            {
                                supKey.SetValue(ext, "");
                            }
                        }
                    }
                }
            }

            // 11. HKCU App Paths
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\NeoText.exe"))
            {
                if (key != null)
                {
                    key.SetValue("", exePath);
                    key.SetValue("Path", appDir);
                }
            }

            // 12. MuiCache Friendly Names
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\MuiCache"))
            {
                if (key != null)
                {
                    key.SetValue(exePath + ".FriendlyAppName", "NeoText");
                    key.SetValue(exePath + ".ApplicationCompany", "NeoText");
                }
            }

            // 13. ProgID: NeoText.Document (Markdown)
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\NeoText.Document"))
            {
                if (key != null)
                {
                    key.SetValue("", "Markdown Belgesi");
                    key.SetValue("FriendlyTypeName", "NeoText Markdown Document");
                    using (RegistryKey iconKey = key.CreateSubKey("DefaultIcon"))
                    {
                        if (iconKey != null) iconKey.SetValue("", quotedDocIco);
                    }
                    using (RegistryKey cmdKey = key.CreateSubKey(@"shell\open\command"))
                    {
                        if (cmdKey != null) cmdKey.SetValue("", openCommand);
                    }
                }
            }

            // 13b. ProgID: NeoText.TextDocument (Plain Text)
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\NeoText.TextDocument"))
            {
                if (key != null)
                {
                    key.SetValue("", "Metin Belgesi");
                    key.SetValue("FriendlyTypeName", "NeoText Text Document");
                    using (RegistryKey iconKey = key.CreateSubKey("DefaultIcon"))
                    {
                        if (iconKey != null) iconKey.SetValue("", quotedTxtIco);
                    }
                    using (RegistryKey cmdKey = key.CreateSubKey(@"shell\open\command"))
                    {
                        if (cmdKey != null) cmdKey.SetValue("", openCommand);
                    }
                }
            }

            // 13c. ProgID: NeoText.GenericDocument (Logs, Batch, Configs, etc.)
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\NeoText.GenericDocument"))
            {
                if (key != null)
                {
                    key.SetValue("", "NeoText Belgesi");
                    key.SetValue("FriendlyTypeName", "NeoText Generic Document");
                    using (RegistryKey iconKey = key.CreateSubKey("DefaultIcon"))
                    {
                        if (iconKey != null) iconKey.SetValue("", quotedGenericIco);
                    }
                    using (RegistryKey cmdKey = key.CreateSubKey(@"shell\open\command"))
                    {
                        if (cmdKey != null) cmdKey.SetValue("", openCommand);
                    }
                }
            }

            // 14. Purge Explorer Icon Cache if requested
            bool purge = (args.Length > 0 && args[0].ToLower().Contains("cache")) || true;
            if (purge)
            {
                PurgeExplorerIconCache();
            }

            // 15. Broadcast Shell Association and Icon Changes
            SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero);
            Console.WriteLine("Shell registration successfully completed for NeoText.");
        }

        private static void CleanUnsafeExecutableAssociations()
        {
            string[] unsafeExts = new string[] { ".bat", ".cmd" };
            foreach (string ext in unsafeExts)
            {
                try
                {
                    string progidsPath = @"Software\Classes\" + ext + @"\OpenWithProgids";
                    using (RegistryKey progKey = Registry.CurrentUser.OpenSubKey(progidsPath, true))
                    {
                        if (progKey != null)
                        {
                            progKey.DeleteValue("NeoText.GenericDocument", false);
                            progKey.DeleteValue("NeoText.Document", false);
                            progKey.DeleteValue("NeoText.TextDocument", false);
                            if (progKey.ValueCount == 0 && progKey.SubKeyCount == 0)
                            {
                                progKey.Close();
                                Registry.CurrentUser.DeleteSubKey(progidsPath, false);
                            }
                        }
                    }

                    using (RegistryKey extKey = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + ext, false))
                    {
                        if (extKey != null && extKey.ValueCount == 0 && extKey.SubKeyCount == 0)
                        {
                            extKey.Close();
                            Registry.CurrentUser.DeleteSubKey(@"Software\Classes\" + ext, false);
                        }
                    }

                    using (RegistryKey fileExtsKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext + @"\OpenWithProgids", true))
                    {
                        if (fileExtsKey != null)
                        {
                            fileExtsKey.DeleteValue("NeoText.GenericDocument", false);
                        }
                    }

                    using (RegistryKey supKey = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Applications\NeoText.exe\SupportedTypes", true))
                    {
                        if (supKey != null)
                        {
                            supKey.DeleteValue(ext, false);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Notice cleaning unsafe association (" + ext + "): " + ex.Message);
                }
            }
        }

        private static void CleanLegacyNeoMDKeys()
        {
            try
            {
                Console.WriteLine("Cleaning legacy NeoMD shell keys...");
                DeleteSubKeyTreeSafe(Registry.CurrentUser, @"Software\Classes\*\shell\NeoMD");
                DeleteSubKeyTreeSafe(Registry.CurrentUser, @"Software\Classes\SystemFileAssociations\.md\shell\NeoMD");
                DeleteSubKeyTreeSafe(Registry.CurrentUser, @"Software\Classes\SystemFileAssociations\.markdown\shell\NeoMD");
                DeleteSubKeyTreeSafe(Registry.CurrentUser, @"Software\Classes\SystemFileAssociations\.txt\shell\NeoMD");
                DeleteSubKeyTreeSafe(Registry.CurrentUser, @"Software\Classes\Applications\NeoMD.exe");
                DeleteSubKeyTreeSafe(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\App Paths\NeoMD.exe");
                DeleteSubKeyTreeSafe(Registry.CurrentUser, @"Software\Classes\NeoMD.Document");
                DeleteSubKeyTreeSafe(Registry.CurrentUser, @"Software\Classes\NeoMD.TextDocument");
                DeleteSubKeyTreeSafe(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.md\UserChoiceLatest");
                CleanLegacyExtShellIfNeoMD(".md");
                CleanLegacyExtShellIfNeoMD(".markdown");
                CleanLegacyExtShellIfNeoMD(".txt");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Notice cleaning legacy keys: " + ex.Message);
            }
        }

        private static void CleanLegacyExtShellIfNeoMD(string ext)
        {
            try
            {
                using (RegistryKey cmdKey = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + ext + @"\shell\open\command"))
                {
                    if (cmdKey != null)
                    {
                        string val = cmdKey.GetValue("") as string ?? "";
                        if (val.IndexOf("NeoMD", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            DeleteSubKeyTreeSafe(Registry.CurrentUser, @"Software\Classes\" + ext + @"\shell");
                        }
                    }
                }
            }
            catch { }
        }

        private static void DeleteSubKeyTreeSafe(RegistryKey root, string subKey)
        {
            try
            {
                root.DeleteSubKeyTree(subKey, false);
            }
            catch { }
        }

        private static void PurgeExplorerIconCache()
        {
            try
            {
                Console.WriteLine("Purging Explorer Icon Cache to refresh desktop icons...");

                Process[] procs = Process.GetProcessesByName("explorer");
                foreach (var p in procs)
                {
                    try { p.Kill(); p.WaitForExit(1500); } catch { }
                }

                Thread.Sleep(400);

                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string iconCache = Path.Combine(localAppData, "IconCache.db");
                if (File.Exists(iconCache))
                {
                    try { File.Delete(iconCache); } catch { }
                }

                string explorerCacheDir = Path.Combine(localAppData, @"Microsoft\Windows\Explorer");
                if (Directory.Exists(explorerCacheDir))
                {
                    string[] iconDbs = Directory.GetFiles(explorerCacheDir, "iconcache_*.db");
                    foreach (string f in iconDbs)
                    {
                        try { File.Delete(f); } catch { }
                    }
                }

                // Restart explorer cleanly
                Process.Start("explorer.exe");
                Console.WriteLine("Explorer restarted cleanly.");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Notice: Explorer restart: " + ex.Message);
            }
        }
    }
}
