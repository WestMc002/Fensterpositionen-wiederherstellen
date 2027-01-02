// Fensterpositionen wiederherstellen – Update-Prüfung über die GitHub-Releases, signierte Updates und Selbst-Update
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later
// Prüfung und Selbst-Update nach den Globalen Richtlinien (Stand 22.11.2026), übernommen aus Wake on LAN 1.73
// (dort aus Dock Pilot 1.73): signiertes Manifest, Lader mit SHA-256, atomarer Austausch mit Journal (Format 2),
// Reparatur über geprüften Lader, Ergebnis je Versuch, Ablauf mit Rechteerhöhung.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Fensterpositionen
{
    /// <summary>Neueste Veröffentlichung auf GitHub.</summary>
    public sealed class ReleaseInfo
    {
        public string Version;   // z. B. 1.27.2026.1106 (ohne "v")
        public string PageUrl;   // Release-Seite auf GitHub
        public string ZipUrl;    // angehängtes ZIP (EXE und Anleitung), nur „Fensterpositionen-wiederherstellen-<Version>.zip“ und nur mit gültiger Signatur
        public long ZipSize;     // Größe des ZIP laut GitHub („size“), 0 = unbekannt
        public string Sha256;    // SHA-256 des ZIP aus dem signierten Manifest (Großbuchstaben)
        public byte[] Manifest;  // das geprüfte Manifest (Bytes wie auf GitHub); das Update-Skript prüft es selbst noch einmal
        public string Problem;   // Kurzmeldung, warum nicht installiert wird (z. B. „Nicht signiert.“), sonst null
        public string ProblemDetail; // ausführlicher Text dazu (für „Details“)
        public string Notes;     // Abschnitt "Änderungen" als Klartext (Tooltip der Hinweisleiste)
    }

    /// <summary>
    /// Fragt nur die öffentliche GitHub-Schnittstelle ab (keine Anmeldung, es werden keine Daten übertragen).
    /// Selbst-Update: ZIP laden, Hilfsskript starten, Programm beenden; das Skript ersetzt EXE und Anleitung und startet neu.
    /// </summary>
    public static class Updater
    {
        public const string Repository = "WestMc002/Fensterpositionen-wiederherstellen";
        public const string ReleasesPage = "https://github.com/" + Repository + "/releases";
        private const string Api = "https://api.github.com/repos/" + Repository + "/releases/latest";

        /// <summary>Arbeitsordner für Download und Hilfsskript.</summary>
        public static string Folder { get { return Path.Combine(Path.GetTempPath(), "Fensterpositionen wiederherstellen-Update"); } }
        public static string LogFile { get { return Path.Combine(Folder, "Update.log"); } }

        private static string UserAgent { get { return "Fensterpositionen-wiederherstellen/" + AppInfo.Version; } } // GitHub verlangt einen User-Agent

        private static void PrepareTls()
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
        }

        /// <summary>Neueste Veröffentlichung holen. Wirft bei Netz- oder Formatfehlern (mit verständlicher Meldung).</summary>
        public static ReleaseInfo GetLatest(){return Latest();}
        public static ReleaseInfo Latest()
        {
            PrepareTls();
            var req = (HttpWebRequest)WebRequest.Create(Api);
            req.Method = "GET";
            req.Timeout = 15000;
            req.ReadWriteTimeout = 15000;
            req.Accept = "application/vnd.github+json";
            req.UserAgent = UserAgent;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            string text;
            try
            {
                // Antwort auf 1 MB begrenzen (übliche Antworten haben wenige KB)
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var stream = resp.GetResponseStream())
                    text = Encoding.UTF8.GetString(ReadLimited(stream, 1024 * 1024));
            }
            catch (WebException ex)
            {
                var http = ex.Response as HttpWebResponse;
                if (http != null && http.StatusCode == HttpStatusCode.NotFound)
                {
                    // /releases/latest kennt nur fertige Versionen – kein Fehler
                    var pre = new Exception("Nur Vorabversionen");
                    pre.Data["Prerelease"] = true;
                    throw pre;
                }
                string detail = ex.Message;
                if (ex.InnerException != null && ex.InnerException.Message != ex.Message) detail += "\r\n" + ex.InnerException.Message;
                if (http != null && (int)http.StatusCode == 403) throw Fail("Zu viele Anfragen.", detail);
                if (ex.Status == WebExceptionStatus.NameResolutionFailure || ex.Status == WebExceptionStatus.ProxyNameResolutionFailure
                    || ex.Status == WebExceptionStatus.ConnectFailure) throw Fail("Keine Verbindung.", detail);
                if (ex.Status == WebExceptionStatus.Timeout) throw Fail("Keine Antwort.", detail);
                throw Fail("Nicht erreichbar.", detail);
            }
            catch (IOException ex)
            {
                throw new Exception(ex.Message); // unbekannter Fehler: nur „Details“
            }

            Dictionary<string, object> obj;
            try { obj = MiniJson.Parse(text) as Dictionary<string, object>; }
            catch { obj = null; }
            string tag = obj != null && obj.ContainsKey("tag_name") ? obj["tag_name"] as string : null;
            string version = (tag ?? "").TrimStart('v', 'V').Trim();
            if (Parse(version) == null) throw Fail("Antwort unlesbar.", null); // ohne „Details“

            var info = new ReleaseInfo { Version = version, PageUrl = ReleasesPage };
            string url = obj.ContainsKey("html_url") ? obj["html_url"] as string : null;
            // nur Seiten und Downloads des eigenen Repositorys verwenden
            if (url != null && url.StartsWith("https://github.com/" + Repository + "/", StringComparison.OrdinalIgnoreCase)) info.PageUrl = url;
            // ZIP und signiertes Manifest nur mit den erwarteten Namen und von der Download-Adresse dieses Repositorys.
            // Die Prüfsumme kommt nur aus dem signierten Manifest, nicht von GitHub: Wer das Release austauscht,
            // kann ohne den privaten Schlüssel keine passende Signatur erzeugen.
            var assets = obj.ContainsKey("assets") ? obj["assets"] as List<object> : null;
            string wanted = AssetName(version), wantedManifest = ManifestName(version);
            string prefix = "https://github.com/" + Repository + "/releases/download/";
            string zipUrl = null, manifestUrl = null;
            long zipSize = 0;
            if (assets != null)
                foreach (object o in assets)
                {
                    var a = o as Dictionary<string, object>;
                    if (a == null || !a.ContainsKey("name") || !a.ContainsKey("browser_download_url")) continue;
                    string name = a["name"] as string, dl = a["browser_download_url"] as string;
                    if (name == null || dl == null || !dl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(name, wanted, StringComparison.Ordinal))
                    {
                        zipUrl = dl;
                        object size;
                        if (a.TryGetValue("size", out size) && size is double) zipSize = (long)(double)size;
                    }
                    else if (string.Equals(name, wantedManifest, StringComparison.Ordinal)) manifestUrl = dl;
                }
            info.Notes = ExtractNotes(obj.ContainsKey("body") ? obj["body"] as string : null);
            if (zipUrl == null) return info; // kein passendes ZIP: nur die Release-Seite
            if (manifestUrl == null)
            {
                info.Problem = L.T("Nicht signiert.");
                info.ProblemDetail = "Im Release fehlt die Signatur (" + wantedManifest + "). Fensterpositionen installiert nur signierte Updates.";
                return info;
            }
            byte[] manifest;
            try { manifest = DownloadSmall(manifestUrl, 8192); }
            catch (Exception ex)
            {
                info.Problem = L.T("Signatur nicht lesbar.");
                info.ProblemDetail = "Die Signatur konnte nicht geladen werden: " + ex.Message;
                return info;
            }
            string sha, why;
            string problem = CheckManifest(manifest, version, out sha, out why);
            if (problem != null) { info.Problem = problem; info.ProblemDetail = why; return info; }
            info.ZipUrl = zipUrl;
            info.ZipSize = zipSize;
            info.Sha256 = sha;
            info.Manifest = manifest;
            return info;
        }

        /// <summary>Feste Kurzmeldung mit technischem Originaltext für „Details“ (null = ohne „Details“).</summary>
        private static Exception Fail(string id, string detail)
        {
            var ex = L.Fail(id);
            ex.Data["Detail"] = detail ?? "";
            return ex;
        }

        /// <summary>true, wenn die Version neuer als die laufende ist.</summary>
        public static bool IsNewer(string version)
        {
            Version a = Parse(version), b = Parse(AppInfo.Version);
            return a != null && b != null && a > b;
        }

        private static Version Parse(string v)
        {
            Version r;
            return System.Version.TryParse(v ?? "", out r) ? r : null;
        }

        /// <summary>Name des ZIP bzw. des signierten Manifests im Release.</summary>
        public static string AssetName(string version) { return "Fensterpositionen-wiederherstellen-" + version + ".zip"; }
        public static string ManifestName(string version) { return "Fensterpositionen-wiederherstellen-" + version + ".manifest"; }

        // Programmname im Manifest (= Name der EXE, Signieren.ps1 -Programm)
        private const string ManifestProgram = "Fensterpositionen wiederherstellen";
        // Die Windows-Oberfläche gehört einem anderen Benutzerkonto (z. B. „Als anderer Benutzer ausführen“): kein Neustart
        // in deren Konto, sondern Hinweis, Fensterpositionen im eigenen Konto normal zu starten (Befund P2 aus 2.73).
        /// <summary>Merker an der Ausnahme: Die Abfrage nach Administratorrechten wurde abgelehnt.</summary>
        internal const string AdminDeclinedKey = "AdminAbgelehnt";

        private static string OtherUserText { get { return L.T("Fensterpositionen läuft mit Administratorrechten unter einem anderen Benutzerkonto als die Windows-Oberfläche. Bitte Fensterpositionen in diesem Benutzerkonto normal starten (nicht „Als Administrator“) und dann aktualisieren."); } }
        private static string ElevatedText { get { return L.T("Fensterpositionen läuft gerade mit Administratorrechten. Bitte Fensterpositionen normal starten (nicht „Als Administrator“) und dann aktualisieren."); } }

        // ------------------------------------------------------------------ Signatur

        // Öffentliche Schlüssel (RSA 3072) des Herausgebers: Haupt- und Reserveschlüssel (für alle eigenen Programme gleich).
        // Signiert wird mit dem Hauptschlüssel; der Reserveschlüssel ersetzt ihn, falls er verloren geht.
        private const string MainKey = "<RSAKeyValue><Modulus>tLtylaHt5SgGCrTrEaM0H3Z/UqIQWSL2c3rCpuhZEYnCyJVDIYFCNuLbZ2OeapsJgCttOnwv5djvmpHTcGV6DeFM059O699xepTE0QWKYYM69sCFG4gunH2xh39bM20q9qWbui1Fyy+nN4cqzy26eR7tzXyClAJSS1zCKBuoF1uAtt2c1f1fcCHXdHsjWXZA6Z8OZeiIOizYSfiVHNIJFr8kSFQfnGRaygwp2ta27Hv0z0oKM6Zrvld/vXkgL2um7X1+GV24IzIVT7J8nxmar//yPoc6ugYhgcLjUMBgjwe/5m4REJQFWwntMF1uj5Jf+ehBFZS87kGtSvTykh7mea71JMdLpvAuhicMaP4T8Fr1uTYCPKR4cuiRI+6uogKVOZN23BuZS5iBj1zZkcmopNOXbQupsOkYp2QwejMHoEV7cEc71ZlRqqJed0vBqO8B5H21mrBGJm3kKHxa2QFzY5BZY7ZcC4EG2TZIkC8eZRNUXXmZOdAWGR+aPKeJg7DZ</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
        private const string ReserveKey = "<RSAKeyValue><Modulus>zY/NkGbkd4IZHMMuGty2WLmQ0hm6lEZBql2v84BPf3NT+rpenfLK0kk7aKfRXgFS1G8tz+tHHd58GhioFFhnXN2syFTUus7u5csblitORGoNjTf9Rlicxw6Ut3hX7tkn2u+2PRKE5xOOL+epZV1YvBgr/W67WTt5RZEyfA0Vgn8llhrXaSD32iVNEzkeY5yy1bvQAmoxAk3KjNcD8Uuia9XP9qs/orDO0giIj/xsfY2D7qp/rkhSaIOnt/+gRWHbjhC/PGPga3dmcIMC1C3X0Z/meg6XgI+zWeXOOxFe8jCVRlaeGDoRJlJJGvg6uzIJlLCQeNxnSEufZCD10e+ex2xx75Gp3bqCvBvr49VXEC+pLxQteQMj2V5tuhq23MtIeSV0huaKZ1SPm1kxFjG5vj/11bo2VCkcx9dhfEBDdsucJqdUecbLJp58Y6smM2Ah4Qh7nILSNHHcpWey100qMN3WdwXsfzPVuRtD1c16KgC3TQIov2/2fGQGUxn1Awox</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";

        private static readonly string[] ManifestKeys = { "Programm", "Version", "Datei", "SHA256", "Schluessel", "Erstellt" };

        /// <summary>
        /// Manifest prüfen (UTF-8, LF, feste Reihenfolge, letzte Zeile „Signatur=“ mit RSA-SHA256/PKCS#1 v1.5 über alle
        /// Bytes davor). Rückgabe: null = gültig (dann sha gesetzt), sonst Kurzmeldung; detail erklärt sie.
        /// </summary>
        public static string CheckManifest(byte[] data, string version, out string sha, out string detail)
        {
            sha = null;
            detail = null;
            string Invalid = L.T("Signatur ungültig.");
            byte[] marker = Encoding.ASCII.GetBytes("\nSignatur=");
            int at = IndexOf(data, marker);
            if (at < 0) { detail = "Im Manifest fehlt die Zeile „Signatur=“."; return Invalid; }
            byte[] signed = new byte[at + 1];
            Array.Copy(data, signed, signed.Length);
            byte[] signature;
            try { signature = Convert.FromBase64String(Encoding.ASCII.GetString(data, at + marker.Length, data.Length - at - marker.Length).Trim()); }
            catch { detail = "Die Signatur im Manifest ist nicht lesbar."; return Invalid; }
            string[] lines;
            try { lines = new UTF8Encoding(false, true).GetString(signed).Split('\n'); }
            catch { detail = "Das Manifest ist kein gültiger UTF-8-Text."; return Invalid; }
            if (lines.Length != ManifestKeys.Length + 1 || lines[ManifestKeys.Length].Length != 0) { detail = "Das Manifest hat nicht den erwarteten Aufbau."; return Invalid; }
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < ManifestKeys.Length; i++)
            {
                if (!lines[i].StartsWith(ManifestKeys[i] + "=", StringComparison.Ordinal)) { detail = "Im Manifest fehlt oder steht falsch: " + ManifestKeys[i] + "."; return Invalid; }
                values[ManifestKeys[i]] = lines[i].Substring(ManifestKeys[i].Length + 1);
            }
            string keyName = values["Schluessel"];
            string keyXml = keyName == "Haupt" ? MainKey : keyName == "Reserve" ? ReserveKey : null;
            if (keyXml == null) { detail = "Unbekannter Schlüssel im Manifest: " + keyName; return Invalid; }
            bool ok;
            try
            {
                // PROV_RSA_AES (24): RSA mit SHA-256 auch unter .NET 4
                using (var rsa = new RSACryptoServiceProvider(new CspParameters(24)))
                {
                    rsa.PersistKeyInCsp = false;
                    rsa.FromXmlString(keyXml);
                    ok = rsa.VerifyData(signed, "SHA256", signature);
                }
            }
            catch (Exception ex) { detail = "Die Signatur konnte nicht geprüft werden: " + ex.Message; return Invalid; }
            if (!ok)
            {
                detail = "Die Signatur passt nicht zum " + (keyName == "Haupt" ? "Haupt" : "Reserve") +
                         "schlüssel. Das Release wurde nicht vom Herausgeber signiert oder nachträglich verändert.";
                return Invalid;
            }
            if (values["Programm"] != ManifestProgram) { detail = "Das Manifest gehört zu „" + values["Programm"] + "“, nicht zu " + ManifestProgram + "."; return Invalid; }
            if (values["Version"] != version) { detail = "Das Manifest nennt Version " + values["Version"] + ", das Release " + version + "."; return Invalid; }
            if (values["Datei"] != AssetName(version)) { detail = "Das Manifest nennt die Datei „" + values["Datei"] + "“."; return Invalid; }
            if (!RxMatch(values["SHA256"], "^[0-9a-f]{64}$").Success) { detail = "Die Prüfsumme im Manifest ist ungültig."; return Invalid; }
            sha = values["SHA256"].ToUpperInvariant();
            return null;
        }

        private static int IndexOf(byte[] data, byte[] pattern)
        {
            for (int i = 0; i + pattern.Length <= data.Length; i++)
            {
                int j = 0;
                while (j < pattern.Length && data[i + j] == pattern[j]) j++;
                if (j == pattern.Length) return i;
            }
            return -1;
        }

        // ------------------------------------------------------------------ Installieren

        // ------------------------------------------------------------------ Installieren

        /// <summary>Höchstgröße des Update-ZIP (zusätzlich zur Größe laut GitHub).</summary>
        private const long MaxZip = 64L * 1024 * 1024;
        /// <summary>Läuft Fensterpositionen gerade mit Administratorrechten?</summary>
        private static bool IsElevated
        {
            get
            {
                try
                {
                    using (var id = System.Security.Principal.WindowsIdentity.GetCurrent())
                        return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                }
                catch { return false; }
            }
        }

        /// <summary>Stream lesen, höchstens max Bytes – sonst Abbruch.</summary>
        /// <summary>Steuerdatei im Temp-Ordner einmal öffnen und aus demselben Stream höchstens 257 Bytes lesen;
        /// mehr als 256 Bytes gilt als ungültig (null). Nicht erst die Größe prüfen und dann erneut öffnen.</summary>
        private static string ReadSmall(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var buffer = new byte[257];
                int n = 0, r;
                while (n < buffer.Length && (r = fs.Read(buffer, n, buffer.Length - n)) > 0) n += r;
                return n > 256 ? null : Encoding.UTF8.GetString(buffer, 0, n);
            }
        }

        private static byte[] ReadLimited(Stream stream, int max)
        {
            using (var ms = new MemoryStream())
            {
                var buffer = new byte[8192];
                int n;
                while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    ms.Write(buffer, 0, n);
                    if (ms.Length > max) throw L.Fail("Antwort zu groß.");
                }
                return ms.ToArray();
            }
        }

        /// <summary>Datei laden und beim Lesen auf max Bytes begrenzen (danach Abbruch, Datei weg). progress: Prozent.</summary>
        private static void DownloadLimited(string url, string file, long max, Action<int> progress)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = UserAgent;
            request.Timeout = 30000;
            request.ReadWriteTimeout = 30000;
            bool ok = false;
            try
            {
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    if (response.ContentLength > max) throw L.Fail("Das Update ist größer als erwartet.");
                    long expected = response.ContentLength > 0 ? response.ContentLength : max;
                    using (var stream = response.GetResponseStream())
                    using (var fs = new FileStream(file, FileMode.CreateNew, FileAccess.Write))
                    {
                        var buffer = new byte[81920];
                        long total = 0;
                        int n, last = -1;
                        while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            total += n;
                            if (total > max) throw L.Fail("Das Update ist größer als erwartet.");
                            fs.Write(buffer, 0, n);
                            int percent = (int)Math.Min(100, total * 100 / Math.Max(1, expected));
                            if (progress != null && percent != last) { last = percent; progress(percent); }
                        }
                    }
                }
                ok = true;
            }
            finally
            {
                if (!ok) try { File.Delete(file); } catch { }
            }
        }

        /// <summary>Kleine Datei laden (höchstens max Bytes).</summary>
        private static byte[] DownloadSmall(string url, int max)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = UserAgent;
            request.Timeout = 15000;
            request.ReadWriteTimeout = 15000;
            using (var response = (HttpWebResponse)request.GetResponse())
            using (var stream = response.GetResponseStream())
            using (var ms = new MemoryStream())
            {
                var buffer = new byte[4096];
                int n;
                while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    ms.Write(buffer, 0, n);
                    if (ms.Length > max) throw L.Fail("Die Datei ist zu groß.");
                }
                return ms.ToArray();
            }
        }

        /// <summary>Kann dieses Release direkt installiert werden (gültig signiert, ZIP vorhanden, nichts blockiert)?</summary>
        public static bool CanInstall(ReleaseInfo u)
        {
            return u != null && u.Problem == null && !string.IsNullOrEmpty(u.ZipUrl) && !string.IsNullOrEmpty(u.Sha256) && u.Manifest != null && InstallBlocker() == null;
        }

        /// <summary>Ein früheres Update wurde nicht abgeschlossen – „Jetzt aktualisieren“ bietet dann die Wiederherstellung an.</summary>
        public static bool RepairPending { get { return InstallBlocker() == PendingText; } }

        private static string NoZip { get { return L.T("Im Release ist keine passende ZIP-Datei."); } }

        /// <summary>
        /// Warum nicht installiert wird (null = kann installiert werden):
        /// - im Projektordner (mit Erstellen.bat): dort entsteht die EXE beim Bauen
        /// - Fensterpositionen läuft selbst mit Administratorrechten: Skript und Neustart liefen dann erhöht mit Arbeitsordner
        ///   im Temp-Ordner, sobald die Schreibprobe gelingt (normal gestartet nimmt das Update den geschützten Weg)
        /// - ein früheres Update wurde nicht abgeschlossen (PendingText): erst wiederherstellen (OfferRepair)
        /// Liest nur und löscht nichts.
        /// </summary>
        public static string InstallBlocker()
        {
            if (InProjectFolder)
                return L.T("Im Projektordner (mit Erstellen.bat) wird nicht automatisch aktualisiert – dort entsteht die EXE beim Erstellen.");
            // mit Administratorrechten nur aktualisieren, wenn es auf diesem System keine normalen Rechte gibt (dann über
            // den geschützten Arbeitsordner unter ProgramData); sonst mit normalen Rechten neu starten (RestartUnelevated)
            if (IsElevated && !AlwaysElevated)
                return ShellIsOtherUser ? OtherUserText : ElevatedText;
            if (PendingRestore() != null) return PendingText;
            return null;
        }

        /// <summary>
        /// Steht dem Update nur im Weg, dass Fensterpositionen mit Administratorrechten läuft (und es normale Rechte gibt)?
        /// Dann startet es sich mit normalen Rechten neu (RestartUnelevated, „--aktualisieren“) und installiert dort.
        /// </summary>
        public static bool OnlyElevationBlocks(ReleaseInfo u)
        {
            if (u == null || u.Problem != null || string.IsNullOrEmpty(u.ZipUrl) || string.IsNullOrEmpty(u.Sha256) || u.Manifest == null) return false;
            return InstallBlocker() == ElevatedText;
        }

        /// <summary>
        /// Fensterpositionen mit normalen Rechten neu starten („--aktualisieren &lt;Prozess-ID&gt; &lt;Kennung&gt;“): Der Explorer der
        /// Windows-Oberfläche startet das Programm, wie bei einem Doppelklick (IShellDispatch2.ShellExecute über das
        /// Desktop-Fenster). Kein Kopieren und Verwenden fremder Token mehr (bis 2.74 DuplicateTokenEx und
        /// CreateProcessWithTokenW – dieses Muster löste bei Wake on LAN 1.83 einen Virus-Fehlalarm aus; Globale
        /// Richtlinien vom 29.11.2026, Referenz: Wake on LAN ab 1.84, Dock Pilot 1.90). Gestartet wird nur, wenn die
        /// Oberfläche mit normalen Rechten im eigenen Benutzerkonto läuft.
        /// Updateauftrag ab 2.79 (zwei Befunde P3 vom 06.12.2026): Die alte Instanz legt vor dem Start einen Kanal (Named
        /// Pipe, nur eine Verbindung, nur das eigene Benutzerkonto) mit einer einmaligen Kennung an. Die neue Instanz
        /// verbindet sich, prüft, dass der Kanal von der alten Instanz (Prozess-ID und dieselbe EXE) stammt, übernimmt den
        /// Auftrag und bestätigt ihn (AcceptRestart). Die alte Instanz prüft ihrerseits, dass die Gegenseite dieselbe EXE
        /// ist, und beendet sich nur nach dieser Bestätigung (höchstens 10 s). Bis 2.78 genügte irgendeine neue Instanz
        /// derselben EXE, und eine Instanz mit „--aktualisieren“ installierte, ohne dass eine alte Instanz den Auftrag
        /// erteilt hatte. Die neue Instanz wartet danach auf das bestätigte Ende der alten (WaitForOldInstance) und
        /// installiert dann ohne weitere Rückfrage.
        /// Ab 2.81 (Befund P3 vom 07.12.2026, Vorlage Dock Pilot 1.97): Der Auftrag nennt Version und SHA-256 aus dem
        /// signierten Manifest des Release, dem zugestimmt wurde (bzw. das das automatische Update gewählt hat); die neue
        /// Instanz installiert ohne Rückfrage nur genau dieses Release, sonst fragt sie erneut.
        /// Ab 2.98 (Regel „Named Pipes“ vom 29.12.2026, Befund „Niedrig“ aus FlatOut 2 Controller; Vorlage WindowGrid 1.122):
        /// Die neue Instanz öffnet den Kanal nur mit TokenImpersonationLevel.Identification und asynchron. Ablauf
        /// Auftrag → „OK &lt;Kennung&gt;“ → „DANKE“: Die neue Instanz installiert nur, wenn die alte die Bestätigung mit „DANKE“
        /// quittiert hat (höchstens 5 s); WaitForPipeDrain entfällt (konnte ohne Frist hängen). Fristen: alte Instanz
        /// zusammen mit dem Start höchstens 10 s bis zur Bestätigung, neue Instanz je höchstens 5 s für Verbindung, Auftrag
        /// und Quittung; nach Ablauf wird der Kanal geschlossen, das bricht das Lesen ab.
        /// </summary>
        public static bool RestartUnelevated(ReleaseInfo release)
        {
            if (release == null || !IsOrderVersion(release.Version) || !IsOrderSha(release.Sha256))
            {
                TraceLog.Write("Update: kein Neustart mit normalen Rechten – Version oder Prüfsumme des Updates fehlen.");
                return false;
            }
            try
            {
                ShellState shellState = ReadShell();
                if (shellState != ShellState.Normal)
                {
                    if (shellState == ShellState.OtherUser) TraceLog.Write("Update: kein Neustart mit normalen Rechten – die Windows-Oberfläche gehört einem anderen Benutzerkonto.");
                    else TraceLog.Write("Update: kein Neustart mit normalen Rechten – die Windows-Oberfläche läuft nicht mit normalen Rechten oder ist nicht lesbar.");
                    return false;
                }
                string exe = Application.ExecutablePath;
                int self = Process.GetCurrentProcess().Id;
                string token = Guid.NewGuid().ToString("N");
                string args = "--aktualisieren " + self.ToString(CultureInfo.InvariantCulture) + " " + token;
                NamedPipeServerStream pipe;
                try { pipe = CreateRestartPipe(token); }
                catch (Exception ex)
                {
                    TraceLog.Write("Update: Neustart mit normalen Rechten nicht möglich – Kanal für den Updateauftrag nicht angelegt: " + L.De(ex));
                    return false;
                }
                using (pipe)
                {
                    Exception failure = null;
                    // ohne dynamic: IDispatch über InvokeMember, auf einem eigenen STA-Thread (Shell-Objekte verlangen STA)
                    Thread sta = new Thread(() =>
                    {
                        try { ShellExecuteAsDesktop(exe, args, Path.GetDirectoryName(exe), true); }
                        catch (Exception ex) { failure = ex; }
                    });
                    sta.SetApartmentState(ApartmentState.STA);
                    sta.IsBackground = true;
                    Stopwatch timer = Stopwatch.StartNew();
                    sta.Start();
                    if (!sta.Join(10000)) failure = L.Fail("Der Explorer hat nicht geantwortet.");
                    if (failure != null)
                    {
                        TraceLog.Write("Update: Neustart mit normalen Rechten nicht möglich: " + L.De(failure));
                        return false;
                    }
                    // Auftrag übergeben und Bestätigung abwarten (zusammen mit dem Start höchstens 10 s, mindestens 5 s)
                    string problem = HandOverRestart(pipe, token, self, release.Version, release.Sha256.ToLowerInvariant(),
                        Math.Max(5000, 10000 - (int)timer.ElapsedMilliseconds));
                    if (problem == null)
                    {
                        TraceLog.Write("Update: mit normalen Rechten neu gestartet, die neue Instanz hat den Updateauftrag übernommen.");
                        return true;
                    }
                    TraceLog.Write("Update: Neustart mit normalen Rechten nicht bestätigt – " + problem + ".");
                    return false;
                }
            }
            catch (Exception ex) { TraceLog.Write("Update: Neustart mit normalen Rechten nicht möglich: " + L.De(ex)); return false; }
        }

        // ------------------------------------------------------------------ Updateauftrag über eine Named Pipe (ab 2.79)
        // Zeile 1 (alte → neue Instanz): „<RestartOrder> <Kennung> <Prozess-ID der alten Instanz> <Version> <SHA-256>“
        //   (Version und SHA-256 aus dem signierten Manifest des zugestimmten Release; ab 2.81, vorher Format 1 ohne beides)
        // Zeile 2 (neue → alte Instanz): „OK <Kennung>“
        // Zeile 3 (alte → neue Instanz, ab 2.98): „DANKE“ – erst danach installiert die neue Instanz
        private const string RestartOrder = "FENSTERPOSITIONEN-UPDATEAUFTRAG-2";
        private const string RestartThanks = "DANKE";

        /// <summary>Version im Auftrag: 2 bis 4 Zahlen mit Punkten (je höchstens 9 Ziffern), höchstens 32 Zeichen.</summary>
        private static bool IsOrderVersion(string v)
        {
            if (string.IsNullOrEmpty(v) || v.Length > 32) return false;
            string[] parts = v.Split('.');
            if (parts.Length < 2 || parts.Length > 4) return false;
            foreach (string p in parts)
            {
                if (p.Length == 0 || p.Length > 9) return false;
                foreach (char c in p) if (c < '0' || c > '9') return false;
            }
            return true;
        }

        /// <summary>Prüfsumme im Auftrag: SHA-256 als 64 Hex-Zeichen (Groß- oder Kleinschreibung).</summary>
        private static bool IsOrderSha(string sha)
        {
            if (sha == null || sha.Length != 64) return false;
            foreach (char c in sha)
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))) return false;
            return true;
        }

        private static string RestartPipeName(string token)
        {
            return "Fensterpositionen-Updateauftrag-" + token;
        }

        /// <summary>
        /// Kanal der alten Instanz: nur eine Instanz (FILE_FLAG_FIRST_PIPE_INSTANCE – gibt es den Namen schon, schlägt das
        /// Anlegen fehl), Zugriff nur für das eigene Benutzerkonto. Ohne diese Freigabe dürfte die neue Instanz mit normalen
        /// Rechten den Kanal der erhöhten nicht öffnen (wie bei Mutex und Ereignis, Referenz: Sync Pilot, Elevation.cs, Ipc).
        /// </summary>
        private static NamedPipeServerStream CreateRestartPipe(string token)
        {
            SecurityIdentifier user = WindowsIdentity.GetCurrent().User;
            if (user == null) throw new InvalidOperationException("Benutzerkonto nicht lesbar.");
            PipeSecurity sec = new PipeSecurity();
            sec.AddAccessRule(new PipeAccessRule(user, PipeAccessRights.ReadWrite | PipeAccessRights.Synchronize, AccessControlType.Allow));
            return new NamedPipeServerStream(RestartPipeName(token), PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous, 256, 256, sec);
        }

        /// <summary>
        /// Alte Instanz: auf die neue warten, prüfen, dass sie dieselbe EXE ist, Auftrag senden, Bestätigung lesen.
        /// null = übernommen, sonst der Grund (für das Fehlerprotokoll).
        /// </summary>
        private static string HandOverRestart(NamedPipeServerStream pipe, string token, int self, string version, string sha256, int timeout)
        {
            Stopwatch timer = Stopwatch.StartNew();
            IAsyncResult wait = pipe.BeginWaitForConnection(null, null);
            if (!wait.AsyncWaitHandle.WaitOne(timeout))
                return "keine Verbindung der neuen Instanz innerhalb von " + (timeout / 1000).ToString(CultureInfo.InvariantCulture) + " Sekunden";
            pipe.EndWaitForConnection(wait);
            uint client;
            if (!GetNamedPipeClientProcessId(pipe.SafePipeHandle, out client))
                return "Prozess-ID der Gegenseite nicht lesbar (Fehler " + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture) + ")";
            if (!IsThisExe((int)client))
                return "Verbindung von einem anderen Programm (Prozess-ID " + client.ToString(CultureInfo.InvariantCulture) + ")";
            string order = RestartOrder + " " + token + " " + self.ToString(CultureInfo.InvariantCulture) + " " + version + " " + sha256;
            if (!PipeWriteLine(pipe, order, 2000)) return "Updateauftrag nicht gesendet";
            string answer = PipeReadLine(pipe, Math.Max(1000, timeout - (int)timer.ElapsedMilliseconds));
            if (answer == null) return "keine Bestätigung des Updateauftrags";
            if (answer != "OK " + token) return "unerwartete Antwort der neuen Instanz";
            // Quittung (ab 2.98): ohne „DANKE“ installiert die neue Instanz nicht, dann läuft auch diese weiter
            if (!PipeWriteLine(pipe, RestartThanks, 2000)) return "Quittung an die neue Instanz nicht gesendet";
            return null;
        }

        /// <summary>
        /// Neue Instanz nach „--aktualisieren &lt;Prozess-ID&gt; &lt;Kennung&gt;“: den Auftrag über den Kanal der alten Instanz
        /// übernehmen und bestätigen. Nur wenn das gelingt, wird ohne Rückfrage installiert. Geprüft wird, dass der Kanal
        /// von genau der übergebenen Prozess-ID stammt, dass dieser Prozess dieselbe EXE ist und dass der Auftrag Kennung
        /// und Prozess-ID enthält. version/sha256: das zugestimmte Release (ab 2.81); ohne Rückfrage wird später nur
        /// installiert, wenn das dann gefundene Release genau diese Version und Prüfsumme hat. null = übernommen, sonst der Grund.
        /// </summary>
        public static string AcceptRestart(int oldPid, string token, out string version, out string sha256)
        {
            version = null;
            sha256 = null;
            if (!IsAttemptId(token)) return "ohne gültige Kennung";
            if (oldPid <= 0 || oldPid == Process.GetCurrentProcess().Id) return "ohne gültige Prozess-ID der alten Instanz";
            // Zuerst das eigene Token (ab 2.98, Regel „Named Pipes“): Der Neustart setzt normale Rechte voraus; mit
            // Administratorrechten nur auf Systemen ganz ohne normale Rechte.
            if (IsElevated && !AlwaysElevated) return "mit Administratorrechten gestartet, der Updateauftrag setzt normale Rechte voraus";
            try
            {
                // Identification: der Server (alte Instanz) darf sich nicht als diese Instanz ausgeben; asynchron, damit das
                // Schließen nach Fristablauf ein hängendes Lesen abbricht (ab 2.98)
                using (var pipe = new NamedPipeClientStream(".", RestartPipeName(token), PipeDirection.InOut, PipeOptions.Asynchronous,
                    TokenImpersonationLevel.Identification))
                {
                    try { pipe.Connect(5000); }
                    catch (TimeoutException) { return "kein Updateauftrag der alten Instanz vorhanden"; }
                    uint server;
                    if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle, out server))
                        return "Herkunft des Updateauftrags nicht lesbar (Fehler " + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture) + ")";
                    if ((int)server != oldPid)
                        return "Updateauftrag nicht von der alten Instanz (Prozess-ID " + server.ToString(CultureInfo.InvariantCulture) + ")";
                    if (!IsThisExe(oldPid)) return "die alte Instanz ist nicht dieses Programm";
                    string head = RestartOrder + " " + token + " " + oldPid.ToString(CultureInfo.InvariantCulture) + " ";
                    Predicate<string> valid = delegate (string line)
                    {
                        if (line == null || !line.StartsWith(head, StringComparison.Ordinal)) return false;
                        string[] rest = line.Substring(head.Length).Split(' ');
                        return rest.Length == 2 && IsOrderVersion(rest[0]) && IsOrderSha(rest[1]);
                    };
                    string reply = PipeReadLine(pipe, 5000);
                    if (!valid(reply)) return "Updateauftrag nicht übernommen";
                    if (!PipeWriteLine(pipe, "OK " + token, 2000)) return "Bestätigung an die alte Instanz nicht gesendet";
                    // ab 2.98: nur mit Quittung der alten Instanz installieren, höchstens 5 s warten (statt WaitForPipeDrain)
                    if (PipeReadLine(pipe, 5000) != RestartThanks) return "keine Quittung („DANKE“) der alten Instanz innerhalb von 5 Sekunden";
                    string[] parts = reply.Substring(head.Length).Split(' ');
                    version = parts[0];
                    sha256 = parts[1];
                    return null;
                }
            }
            catch (Exception ex) { return "Updateauftrag nicht übernommen: " + L.De(ex); }
        }

        /// <summary>
        /// Eine Zeile lesen, mit Zeitlimit (danach schließt der Aufrufer den Kanal, das bricht das Lesen ab). Liefert die
        /// Zeile oder null. Ab 2.98 getrennt von PipeWriteLine (vorher PipeExchange mit WaitForPipeDrain).
        /// </summary>
        private static string PipeReadLine(PipeStream pipe, int timeout)
        {
            Task<string> t = Task.Run(() =>
            {
                try { return ReadPipeLine(pipe); }
                catch (Exception) { return null; }
            });
            try { return t.Wait(timeout) ? t.Result : null; }
            catch (Exception) { return null; }
        }

        /// <summary>Eine Zeile senden, mit Zeitlimit. true = geschrieben.</summary>
        private static bool PipeWriteLine(PipeStream pipe, string line, int timeout)
        {
            Task<bool> t = Task.Run(() =>
            {
                try
                {
                    byte[] data = Encoding.ASCII.GetBytes(line + "\n");
                    pipe.Write(data, 0, data.Length);
                    pipe.Flush();
                    return true;
                }
                catch (Exception) { return false; }
            });
            try { return t.Wait(timeout) && t.Result; }
            catch (Exception) { return false; }
        }

        /// <summary>Eine Zeile (ASCII, ohne Zeilenende, höchstens 200 Zeichen) lesen; null bei Ende oder zu lang.</summary>
        private static string ReadPipeLine(Stream s)
        {
            var line = new StringBuilder();
            while (line.Length < 200)
            {
                int b = s.ReadByte();
                if (b < 0) return null;
                if (b == '\n') return line.ToString();
                line.Append((char)b);
            }
            return null;
        }

        /// <summary>Läuft im Prozess mit dieser ID dieselbe EXE (vollständiger Pfad, auch bei Prozessen mit Adminrechten lesbar)?</summary>
        private static bool IsThisExe(int pid)
        {
            IntPtr h = OpenProcess(0x1000, false, (uint)pid); // PROCESS_QUERY_LIMITED_INFORMATION
            if (h == IntPtr.Zero) return false;
            try
            {
                var path = new StringBuilder(1024);
                int size = path.Capacity;
                return QueryFullProcessImageName(h, 0, path, ref size) &&
                    string.Equals(path.ToString(0, size), Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
            }
            finally { CloseHandle(h); }
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetNamedPipeClientProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe, out uint clientProcessId);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetNamedPipeServerProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe, out uint serverProcessId);

        /// <summary>Mit Administratorrechten gestartet? Im Zweifel ja (dann nur der Weg über die Windows-Oberfläche).</summary>
        private static bool MaybeElevated
        {
            get
            {
                try
                {
                    using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                        return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
                }
                catch { return true; }
            }
        }

        /// <summary>
        /// Warum lässt sich gerade nichts mit normalen Rechten öffnen oder starten? null = kein Hindernis. Ohne
        /// Administratorrechte immer null. Ein Explorer mit Administratorrechten zählt nur im eigenen Konto und nur auf
        /// Systemen ganz ohne normale Rechte (Benutzerkontensteuerung aus, eingebauter Administrator).
        /// </summary>
        public static Msg NormalRightsProblem()
        {
            if (!MaybeElevated) return null;
            // Nur einmal lesen; Normal und Elevated gibt es nur im nachgewiesen eigenen Konto
            ShellState shell = ReadShell();
            if (shell == ShellState.Normal || (shell == ShellState.Elevated && NoUnelevatedRights())) return null;
            if (shell == ShellState.OtherUser) return L.Both("Fensterpositionen läuft unter einem anderen Benutzerkonto als die Windows-Oberfläche.");
            return L.Both("Die Windows-Oberfläche läuft nicht nachweislich mit normalen Rechten.");
        }

        /// <summary>
        /// Datei, Ordner oder Adresse mit dem Standardprogramm öffnen. Läuft Fensterpositionen mit Administratorrechten,
        /// übernimmt das die Windows-Oberfläche: Editor, Explorer oder Browser bekommen nur deren normale Rechte (ab 2.97,
        /// Regel „Dateien, Ordner und Links als Administrator öffnen“ vom 26.12.2026, Vorlage WindowGrid 1.120). Geht dieser
        /// Weg nicht, wird nichts geöffnet und der Grund gemeldet, kein Ersatzweg über explorer.exe. Läuft nur die Wartezeit
        /// ab, kann sich das Ziel noch öffnen; das ist kein Fehler. Mit Administratorrechten keine Ausnahme.
        /// Fragt das Ziel hier nie ab (kein File.Exists/Directory.Exists): bei einem Netzwerkpfad oder einer Umleitung wäre
        /// das schon ein Zugriff mit Administratorrechten (Befund P3 vom 26.12.2026). Ordner deshalb über OpenFolderNormal.
        /// Ab 2.98 (Ergänzungen der Regel vom 28.–31.12.2026, Vorlage ShellOpen.cs, Stand 31.12.2026): Im UI-Thread aufrufen;
        /// kehrt sofort zurück, Prüfung und Start laufen auf einem eigenen Thread (kein Warten im Fenster). Ein Ziel bleibt
        /// gesperrt, bis seine Anfrage wirklich beendet ist; höchstens drei Anfragen gleichzeitig. Jeder Ausgang außer dem
        /// sofort geglückten steht einmal je Anfrage im Protokoll.
        /// </summary>
        public static void OpenNormal(IWin32Window owner, string target)
        {
            if (!MaybeElevated)
            {
                using (Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })) { }
                return;
            }
            OpenNormalAsync(owner, target);
        }

        /// <summary>Ziele mit laufender Anfrage (nur UI-Thread), Wert true = Wartezeit abgelaufen.</summary>
        private static readonly Dictionary<string, bool> OpenPending = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private const int OpenWaitMs = 15000;
        /// <summary>Höchstens so viele Anfragen gleichzeitig: Antwortet die Windows-Oberfläche nicht, hängt sonst je Ziel ein Thread.</summary>
        private const int OpenMaxPending = 3;
        private static bool openStuckLogged; // „alle Plätze hängen“ steht schon im Protokoll (nur UI-Thread)

        private static async void OpenNormalAsync(IWin32Window owner, string target)
        {
            bool late;
            if (OpenPending.TryGetValue(target, out late))
            {
                if (late) ShowOpenWaiting(owner, target); // nach der Wartezeit nicht stumm bleiben
                return;
            }
            if (OpenPending.Count >= OpenMaxPending)
            {
                // nichts Neues starten; solange eine Anfrage noch in der Wartezeit ist, das wartende Ziel nennen
                if (OpenPending.ContainsValue(false)) { foreach (string first in OpenPending.Keys) { ShowOpenWaiting(owner, first); break; } return; }
                // alle Plätze über der Wartezeit: „kurz warten“ hilft nicht mehr. Keinen eigenen Neustart anbieten, sonst wäre
                // die Sperre leer und ein hängendes Ziel könnte sich doppelt öffnen
                if (!openStuckLogged) TraceLog.Write("Öffnen: Windows antwortet auf " + OpenMaxPending.ToString(CultureInfo.InvariantCulture) + " Anfragen nicht, nicht geöffnet: " + Store.Display(target));
                openStuckLogged = true; // einmal, bis wieder ein Platz frei ist
                ShowOpen(owner, L.F("Windows antwortet seit längerer Zeit nicht. Deshalb wurde Folgendes nicht geöffnet:\n{0}\n\nBitte im Task-Manager den Windows-Explorer neu starten und es danach erneut versuchen.", target), MessageBoxIcon.Warning);
                return;
            }
            OpenPending[target] = false;
            Msg problem = null;
            bool timeout = false;
            try
            {
                Task<Msg> work = OpenOnDesktop(target);
                if (await Task.WhenAny(work, Task.Delay(OpenWaitMs)) != work)
                {
                    timeout = true;
                    OpenPending[target] = true;
                    TraceLog.Write("Öffnen: noch keine Antwort von Windows, Ausgang offen: " + Store.Display(target)); // einmal je Anfrage
                    ShowOpenWaiting(owner, target);
                }
                problem = await work;
            }
            catch (Exception ex) { problem = L.Of(ex.GetBaseException()); }
            OpenPending.Remove(target);
            openStuckLogged = false;
            if (problem == null)
            {
                if (timeout) TraceLog.Write("Öffnen: Windows hat verspätet geantwortet, geöffnet: " + Store.Display(target));
                return;
            }
            TraceLog.Write((timeout ? "Verspätet nicht geöffnet: " : "Nicht geöffnet: ") + Store.Display(target) + " – " + problem.De);
            // lange nach dem Klick kein Fenster mehr aufmachen, der Hinweis kam schon
            if (!timeout)
                ShowOpen(owner, L.F("Fensterpositionen läuft mit Administratorrechten und hat Folgendes nicht geöffnet:\n{0}\n\nGrund: {1}\n\nBitte selbst öffnen oder Fensterpositionen normal starten.", target, problem.Ui), MessageBoxIcon.Warning);
        }

        private static void ShowOpenWaiting(IWin32Window owner, string target)
        {
            ShowOpen(owner, L.F("Windows hat noch nicht geantwortet. Vielleicht öffnet sich Folgendes noch:\n{0}\n\nBitte kurz warten, bevor es erneut versucht wird.", target), MessageBoxIcon.Information);
        }

        /// <summary>Meldung zum Öffnen; ist das Fenster inzwischen zu, ohne Besitzer.</summary>
        private static void ShowOpen(IWin32Window owner, string text, MessageBoxIcon icon)
        {
            try
            {
                Control c = owner as Control;
                if (owner != null && (c == null || (!c.IsDisposed && c.IsHandleCreated)))
                    MessageBox.Show(owner, text, AppInfo.Product, MessageBoxButtons.OK, icon);
                else
                    MessageBox.Show(text, AppInfo.Product, MessageBoxButtons.OK, icon);
            }
            catch (Exception ex) { TraceLog.Write("Meldung zum Öffnen nicht angezeigt: " + ex.Message); } // z. B. beim Beenden
        }

        /// <summary>Prüfen und öffnen auf einem eigenen STA-Thread. Ergebnis: Grund, warum nicht geöffnet wurde, oder null.</summary>
        private static Task<Msg> OpenOnDesktop(string target)
        {
            var result = new TaskCompletionSource<Msg>();
            Thread t = new Thread(() =>
            {
                Msg problem;
                try
                {
                    problem = NormalRightsProblem();
                    if (problem == null) ShellExecuteAsDesktop(target, "", Environment.GetFolderPath(Environment.SpecialFolder.Windows), false);
                }
                catch (Exception ex) { problem = L.Of(ex.GetBaseException()); }
                result.TrySetResult(problem);
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
            return result.Task;
        }

        /// <summary>
        /// Ordner öffnen wie OpenNormal. Der Aufrufer weiß, dass es ein Ordner ist; der \ am Ende kommt ohne Abfrage dazu,
        /// sonst könnte Windows eine gleichnamige EXE daneben starten.
        /// </summary>
        public static void OpenFolderNormal(IWin32Window owner, string folder)
        {
            OpenNormal(owner, folder.EndsWith("\\", StringComparison.Ordinal) ? folder : folder + "\\");
        }

        /// <summary>
        /// Programm (bereits geprüfter Pfad einer .exe) mit den normalen Rechten der Windows-Oberfläche starten. Nur aufrufen,
        /// wenn StartsOverDesktop gilt. Geht der Weg nicht: Ausnahme, nichts gestartet. Rückgabe null = angenommen; sonst ein
        /// Hinweis, dass die Wartezeit abgelaufen und der Ausgang unklar ist (nicht noch einmal starten).
        /// </summary>
        public static Msg StartNormal(string exe, string args, string dir)
        {
            Msg problem = NormalRightsProblem();
            if (problem != null) throw L.Fail("Nicht gestartet: {0} Bitte Fensterpositionen normal starten.", problem);
            // Ein Programm bleibt gesperrt, bis sein voriger Start wirklich beendet ist (ab 2.98), sonst startet es doppelt
            lock (StartPending)
            {
                if (!StartPending.Add(exe))
                {
                    TraceLog.Write("Start: voriger Start über Windows noch ohne Antwort, nicht noch einmal gestartet: " + Store.Display(exe));
                    return L.Both("Windows hat den vorigen Start noch nicht beantwortet; nicht noch einmal gestartet.");
                }
            }
            try { RunOnDesktop(exe, args, dir, () => { lock (StartPending) StartPending.Remove(exe); }); return null; }
            catch (TimeoutException) { return L.Both("Windows hat den Start noch nicht bestätigt, das Programm öffnet sich vielleicht noch."); }
            catch (Exception ex) { throw L.Fail("Nicht gestartet: {0}", ex.GetBaseException()); }
        }

        /// <summary>Programme über die Windows-Oberfläche starten statt direkt (mit Administratorrechten, im Zweifel ja)?</summary>
        public static bool StartsOverDesktop { get { return MaybeElevated; } }

        /// <summary>
        /// Steht für diese EXE (Pfad aus der Programmliste) noch ein Start über die Windows-Oberfläche aus? Vor dem Beenden
        /// eines Programms fragen (MainForm.RequireRestart), sonst bliebe es danach beendet (Befund P3 vom 02.01.2027).
        /// </summary>
        public static bool StartIsPending(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return false;
            try { exe = Path.GetFullPath(exe); } catch { return false; }
            lock (StartPending) return StartPending.Contains(exe);
        }

        /// <summary>Programme, deren Start über die Windows-Oberfläche noch läuft (ab 2.98).</summary>
        private static readonly HashSet<string> StartPending = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// ShellExecuteAsDesktop auf eigenem STA-Thread, höchstens 15 s; danach TimeoutException (Ausgang unklar). Läuft nur
        /// in Hintergrund-Threads (Wiederherstellen, Ausrichten), nie im Fenster-Thread. done läuft, wenn der Start wirklich
        /// beendet ist, auch nach der Wartezeit.
        /// </summary>
        private static void RunOnDesktop(string file, string args, string dir, Action done)
        {
            Exception error = null;
            Thread sta = new Thread(() =>
            {
                try { ShellExecuteAsDesktop(file, args, dir, false); }
                catch (Exception ex) { error = ex; }
                finally { done(); }
            });
            sta.SetApartmentState(ApartmentState.STA);
            sta.IsBackground = true;
            try { sta.Start(); }
            catch { done(); throw; }
            if (!sta.Join(15000))
            {
                TraceLog.Write("Start: noch keine Antwort von Windows, Ausgang offen: " + Store.Display(file));
                throw new TimeoutException("Der Explorer hat nicht rechtzeitig geantwortet.");
            }
            if (error != null) throw new InvalidOperationException(error.GetBaseException().Message, error.GetBaseException());
        }

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int processId);

        /// <summary>
        /// Programm über den Explorer der Windows-Oberfläche starten (läuft dann mit dessen Rechten, also normal):
        /// ShellWindows.FindWindowSW → QueryService(SID_STopLevelBrowser) → QueryActiveShellView →
        /// GetItemObject(SVGIO_BACKGROUND) → Application (IShellDispatch2) → ShellExecute. Nur auf einem STA-Thread.
        /// Ab 2.98 (Ergänzung vom 28.12.2026, Vorlage ShellOpen.cs): Vor dem Start werden Konto und Rechte des Prozesses
        /// geprüft, zu dem genau diese Ansicht gehört, nicht nur die des Fensters aus GetShellWindow. normalOnly = true
        /// (Neustart für das Update): nur normale Rechte; sonst zählt ein Explorer mit Administratorrechten nur auf Systemen
        /// ganz ohne normale Rechte.
        /// </summary>
        private static void ShellExecuteAsDesktop(string file, string args, string dir, bool normalOnly)
        {
            object windows = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"))); // ShellWindows
            try
            {
                object loc = 0x0000; // CSIDL_DESKTOP
                object root = null;  // VT_EMPTY
                int hwnd;
                object desktop = ((IShellWindows)windows).FindWindowSW(ref loc, ref root, 8 /* SWC_DESKTOP */, out hwnd, 1 /* SWFO_NEEDDISPATCH */);
                if (desktop == null) throw new InvalidOperationException("Desktop der Windows-Oberfläche nicht gefunden.");
                Guid sidBrowser = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"); // SID_STopLevelBrowser
                Guid iidBrowser = typeof(IShellBrowser).GUID;
                object browserObj = ((IShellServiceProvider)desktop).QueryService(ref sidBrowser, ref iidBrowser);
                IShellView view;
                ((IShellBrowser)browserObj).QueryActiveShellView(out view);
                IntPtr viewWindow;
                view.GetWindow(out viewWindow);
                ShellState viewState = ReadShell(viewWindow);
                if (viewState == ShellState.OtherUser)
                    throw L.Fail("Fensterpositionen läuft unter einem anderen Benutzerkonto als die Windows-Oberfläche.");
                if (!(viewState == ShellState.Normal || (!normalOnly && viewState == ShellState.Elevated && NoUnelevatedRights())))
                    throw L.Fail("Die Windows-Oberfläche läuft nicht nachweislich mit normalen Rechten.");
                Guid iidDispatch = new Guid("00020400-0000-0000-C000-000000000046");
                object background;
                view.GetItemObject(0 /* SVGIO_BACKGROUND */, ref iidDispatch, out background); // IShellFolderViewDual
                object shell = background.GetType().InvokeMember("Application", System.Reflection.BindingFlags.GetProperty, null, background, null); // IShellDispatch2
                AllowSetForegroundWindow(-1); // das neue Fenster darf nach vorne
                shell.GetType().InvokeMember("ShellExecute", System.Reflection.BindingFlags.InvokeMethod, null, shell,
                    new object[] { file, args, dir, "open", 1 /* SW_SHOWNORMAL */ });
            }
            finally { Marshal.FinalReleaseComObject(windows); }
        }

        [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
        private interface IShellWindows
        {
            [DispId(0x60020008)]
            [return: MarshalAs(UnmanagedType.IDispatch)]
            object FindWindowSW(ref object pvarLoc, ref object pvarLocRoot, int swClass, out int phwnd, int swfwOptions);
        }

        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellServiceProvider
        {
            [return: MarshalAs(UnmanagedType.IUnknown)]
            object QueryService(ref Guid guidService, ref Guid riid);
        }

        [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellBrowser
        {
            void GetWindow(out IntPtr hwnd);                          // IOleWindow
            void ContextSensitiveHelp(bool enter);
            void InsertMenusSB(IntPtr a, IntPtr b);
            void SetMenuSB(IntPtr a, IntPtr b, IntPtr c);
            void RemoveMenusSB(IntPtr a);
            void SetStatusTextSB(IntPtr a);
            void EnableModelessSB(bool a);
            void TranslateAcceleratorSB(IntPtr a, short b);
            void BrowseObject(IntPtr a, uint b);
            void GetViewStateStream(uint a, out IntPtr b);
            void GetControlWindow(uint a, out IntPtr b);
            void SendControlMsg(uint a, uint b, IntPtr c, IntPtr d, out IntPtr e);
            void QueryActiveShellView(out IShellView view);
        }

        [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellView
        {
            void GetWindow(out IntPtr hwnd);                          // IOleWindow
            void ContextSensitiveHelp(bool enter);
            void TranslateAccelerator(IntPtr a);
            void EnableModeless(bool a);
            void UIActivate(uint a);
            void Refresh();
            void CreateViewWindow(IntPtr a, IntPtr b, IntPtr c, IntPtr d, out IntPtr e);
            void DestroyViewWindow();
            void GetCurrentInfo(IntPtr a);
            void AddPropertySheetPages(uint a, IntPtr b, IntPtr c);
            void SaveViewState();
            void SelectItem(IntPtr a, uint b);
            void GetItemObject(uint uItem, ref Guid riid, [MarshalAs(UnmanagedType.IDispatch)] out object ppv);
        }

        /// <summary>
        /// Gehört die Windows-Oberfläche einem anderen Benutzerkonto als Fensterpositionen, gleich mit welchen Rechten?
        /// Dann weder Neustart über sie noch „keine normalen Rechte“ annehmen (Befund P2 aus 2.73).
        /// </summary>
        private static bool ShellIsOtherUser
        {
            get { return IsElevated && ReadShell() == ShellState.OtherUser; }
        }

        private enum ShellState
        {
            /// <summary>Keine Oberfläche oder etwas nicht lesbar: nie öffnen, kein Update mit Administratorrechten.</summary>
            Unknown,
            /// <summary>Gehört zu einem anderen Benutzerkonto: zählt nie, auch nicht auf Systemen ohne normale Rechte.</summary>
            OtherUser,
            /// <summary>Eigenes Konto, normale Rechte.</summary>
            Normal,
            /// <summary>Eigenes Konto, Administratorrechte.</summary>
            Elevated
        }

        /// <summary>
        /// Zu welchem Konto gehört die Windows-Oberfläche (Explorer), und mit welchen Rechten läuft sie? Zuerst das Konto, dann
        /// die Rechte: Normal und Elevated gibt es nur bei nachgewiesen gleichem Konto (ab 2.97, Vorlage Sync Pilot 1.174,
        /// ShellOpen.cs; bis 2.96 ShellIsNormal, das bei einem Explorer mit Administratorrechten endete, bevor das Konto
        /// verglichen war). Das Token wird nur gelesen (TOKEN_QUERY: Benutzer-SID und Erhöhung), nicht kopiert oder verwendet.
        /// </summary>
        private static ShellState ReadShell()
        {
            return ReadShell(GetShellWindow());
        }

        /// <summary>Wie ReadShell() für den Prozess eines bestimmten Fensters der Oberfläche (ab 2.98, z. B. die Desktop-Ansicht).</summary>
        private static ShellState ReadShell(IntPtr shell)
        {
            IntPtr proc = IntPtr.Zero, token = IntPtr.Zero, buffer = IntPtr.Zero;
            try
            {
                if (shell == IntPtr.Zero) return ShellState.Unknown;
                uint pid;
                GetWindowThreadProcessId(shell, out pid);
                if (pid == 0) return ShellState.Unknown;
                proc = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
                if (proc == IntPtr.Zero) return ShellState.Unknown;
                if (!OpenProcessToken(proc, 0x0008, out token)) { token = IntPtr.Zero; return ShellState.Unknown; } // TOKEN_QUERY

                // 1. Konto: Benutzer-SID der Oberfläche (TokenUser) mit dem eigenen Konto vergleichen
                int len;
                GetTokenInformation(token, 1, IntPtr.Zero, 0, out len);
                if (len <= 0 || len >= 4096) return ShellState.Unknown;
                buffer = Marshal.AllocHGlobal(len);
                if (!GetTokenInformation(token, 1, buffer, len, out len)) return ShellState.Unknown;
                SecurityIdentifier shellSid = new SecurityIdentifier(Marshal.ReadIntPtr(buffer));
                using (WindowsIdentity me = WindowsIdentity.GetCurrent())
                {
                    if (me.User == null) return ShellState.Unknown;
                    if (!shellSid.Equals(me.User)) return ShellState.OtherUser;
                }

                // 2. Rechte (TokenElevation)
                int elevated;
                if (!GetTokenInformation(token, 20, out elevated, 4, out len)) return ShellState.Unknown;
                return elevated == 0 ? ShellState.Normal : ShellState.Elevated;
            }
            catch { return ShellState.Unknown; }
            finally
            {
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
                if (token != IntPtr.Zero) CloseHandle(token);
                if (proc != IntPtr.Zero) CloseHandle(proc);
            }
        }

        /// <summary>
        /// Läuft Fensterpositionen mit Administratorrechten auf einem System ohne normale Rechte? Dann gibt es keinen
        /// Neustart mit normalen Rechten; Update und Wiederherstellung laufen mit Administratorrechten, aber immer über den
        /// geschützten Arbeitsordner unter %ProgramData%. Nur bei eindeutig erkanntem Systemzustand (Globale Richtlinien
        /// vom 27.11.2026, Befund P3; Referenz: Wake on LAN ab 1.78, NoUnelevatedRights): Benutzerkontensteuerung aus
        /// (EnableLUA = 0) oder eingebautes Konto „Administrator“ (RID 500) ohne Filter (FilterAdministratorToken = 0
        /// bzw. nicht gesetzt). Dazu muss die Oberfläche nachweislich zum eigenen Konto gehören und selbst mit
        /// Administratorrechten laufen (ReadShell, ab 2.97). Fremdes Konto, fehlende oder nicht lesbare Oberfläche: nein,
        /// dann bleibt es bei „bitte normal starten“.
        /// </summary>
        public static bool AlwaysElevated
        {
            get
            {
                return IsElevated && ReadShell() == ShellState.Elevated && NoUnelevatedRights();
            }
        }

        /// <summary>Gibt es auf diesem System nachweislich keine normalen Rechte für das aktuelle Konto? Im Zweifel false.</summary>
        private static bool NoUnelevatedRights()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System"))
                {
                    if (key == null) return false;
                    object lua = key.GetValue("EnableLUA");
                    if (lua is int && (int)lua == 0) return true; // Benutzerkontensteuerung aus
                    if (!(lua is int)) return false;              // unklar
                    using (System.Security.Principal.WindowsIdentity id = System.Security.Principal.WindowsIdentity.GetCurrent())
                    {
                        System.Security.Principal.SecurityIdentifier sid = id.User;
                        // eingebautes Konto „Administrator“: Konto-SID (S-1-5-21-…) mit RID 500
                        bool builtin = sid != null && sid.IsAccountSid() && sid.Value.EndsWith("-500", StringComparison.Ordinal);
                        if (!builtin) return false;
                        object filter = key.GetValue("FilterAdministratorToken");
                        if (filter == null) return true;          // Standard: kein Filter
                        return filter is int && (int)filter == 0;
                    }
                }
            }
            catch { return false; }
        }

        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true)] private static extern bool GetTokenInformation(IntPtr token, int infoClass, out int info, int length, out int returned);
        [DllImport("advapi32.dll", SetLastError = true)] private static extern bool GetTokenInformation(IntPtr token, int infoClass, IntPtr info, int length, out int returned);

        /// <summary>Läuft die EXE im Projektordner (Erstellen.bat daneben)? Dort entsteht sie beim Bauen.</summary>
        private static bool InProjectFolder
        {
            get { return File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Erstellen.bat")); }
        }

        /// <summary>Schreibprobe mit Zufallsnamen, CreateNew und DeleteOnClose: berührt nie eine vorhandene Datei.</summary>
        private static bool CanWrite(string dir)
        {
            try
            {
                string probe = Path.Combine(dir, ".schreibprobe-" + Guid.NewGuid().ToString("N") + ".tmp");
                using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
                return true;
            }
            catch { return false; }
        }

        /// <summary>
        /// Diese Dateien übernimmt das Update aus dem ZIP – sonst nichts: EXE, Anleitung.txt (Deutsch) und ab 2.77 Manual.txt
        /// (Englisch, Globale Richtlinien „Sprachen“). Das Update-Skript stammt aus der bisherigen Version; Manual.txt kommt
        /// deshalb erst mit dem zweiten Update nach der Umstellung auf den PC (beim ersten liegt sie nur im ZIP).
        /// </summary>
        private const string ExeName = "Fensterpositionen wiederherstellen.exe", ManualName = L.ManualGerman, ManualEnName = L.ManualEnglish;

        // Ergebnis bis 2.67: eine gemeinsame Datei (nur noch, wenn ein altes Skript die neue EXE startet oder eine
        // Wiederherstellung eine ältere EXE zurückbringt). Ab 2.68 je Installationsziel und Versuch eine eigene Datei;
        // die Versuchskennung (32 Hex-Zeichen) gibt der Neustart mit --nach-update weiter.
        private static string LogFor(string attemptId) { return Path.Combine(BaseFor(attemptId), "Update-" + TargetId + "-" + attemptId + ".log"); }
        // Startbestätigung für den Neustarthelfer (Prozess-ID des erhöhten Skripts oder „ABBRUCH“), Bereitschaft des
        // Helfers, Empfangsbestätigung und Freigabe für das erhöhte Skript – je Versuch
        private static string StartFileFor(string attemptId) { return Path.Combine(BaseFor(attemptId), TargetId + "-" + attemptId + ".start"); }
        private static string ReadyFileFor(string attemptId) { return Path.Combine(BaseFor(attemptId), TargetId + "-" + attemptId + ".bereit"); }
        private static string ReleaseFileFor(string attemptId) { return Path.Combine(BaseFor(attemptId), TargetId + "-" + attemptId + ".freigabe"); }
        private static string AckFileFor(string attemptId) { return Path.Combine(BaseFor(attemptId), TargetId + "-" + attemptId + ".empfangen"); }

        // --- Vorbereitung mit Administratorrechten (Regel vom 22.12.2026, ab 2.94; Vorlage WindowGrid 1.112) --------
        // Läuft Fensterpositionen selbst mit Administratorrechten (nur AlwaysElevated), schreibt es nichts in den Temp-Ordner
        // des Benutzers. Paket, Manifest, Skript, Steuerdateien und Ergebnis liegen dann in einem eigenen Ordner je Versuch
        // direkt unter %ProgramData%, den nur Administratoren und SYSTEM öffnen können.
        // Der Name darf nicht mit „Fensterpositionen-Update-“ beginnen: Solche Ordner räumt das Update-Skript auf.
        private static string PrepPrefix { get { return "Fensterpositionen-Vorbereitung-" + TargetId + "-"; } }

        private static string PrepFolder(string attemptId)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), PrepPrefix + attemptId);
        }

        /// <summary>Ordner für Steuerdateien und Ergebnis eines Versuchs: normal der Temp-Ordner, erhöht der geschützte.</summary>
        private static string BaseFor(string attemptId) { return IsElevated ? PrepFolder(attemptId) : Folder; }

        /// <summary>Geschützten Ordner dieses Versuchs anlegen, gleich mit den Rechten; ältere als ein Tag vorher entfernen.</summary>
        private static string CreatePrepFolder(string attemptId)
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            if (!SafeDir(root)) throw new IOException(root); // lokal und ohne Umleitung, vor jedem Zugriff
            try
            {
                foreach (string old in Directory.GetDirectories(root, PrepPrefix + "*"))
                    if (Directory.GetLastWriteTimeUtc(old) < DateTime.UtcNow.AddDays(-1)) DeletePrepFolder(old);
            }
            catch { }
            SecurityIdentifier admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            SecurityIdentifier system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            DirectorySecurity security = new DirectorySecurity();
            security.SetAccessRuleProtection(true, false);
            security.SetOwner(admins);
            foreach (SecurityIdentifier sid in new SecurityIdentifier[] { admins, system })
                security.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            string dir = PrepFolder(attemptId);
            if (Directory.Exists(dir) || File.Exists(dir)) throw new IOException(dir);
            Directory.CreateDirectory(dir, security);
            if (!IsProtectedFolder(dir)) throw new IOException(dir);
            return dir;
        }

        /// <summary>Keine Verknüpfung und Besitzer Administratoren oder SYSTEM? (Unter %ProgramData% darf jeder Ordner anlegen.)</summary>
        private static bool IsProtectedFolder(string dir)
        {
            if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) return false;
            SecurityIdentifier owner = (SecurityIdentifier)Directory.GetAccessControl(dir, AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier));
            return owner.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid) || owner.IsWellKnown(WellKnownSidType.LocalSystemSid);
        }

        private static void DeletePrepFolder(string dir)
        {
            try { if (IsProtectedFolder(dir)) Directory.Delete(dir, true); } catch { }
        }

        /// <summary>Startzeit dieser Instanz (UTC-Ticks): Die Skripte erkennen die alte Instanz an Prozess-ID und Startzeit.</summary>
        private static long ProcessStartTicks
        {
            get
            {
                // ab 2.82 über GetProcessTimes wie in den Skripten (Get-PidStartTicks), damit beide Seiten denselben Wert bilden
                long creation, exit, kernel, user;
                try { if (GetProcessTimes(GetCurrentProcess(), out creation, out exit, out kernel, out user) && creation > 0) return DateTime.FromFileTimeUtc(creation).Ticks; }
                catch { }
                return 0;
            }
        }

        /// <summary>Gültige Versuchskennung (32 Hex-Zeichen, klein)?</summary>
        public static bool IsAttemptId(string id)
        {
            return id != null && RxMatch(id, "^[0-9a-f]{32}$").Success;
        }

        /// <summary>
        /// Selbst-Update nach globaler Vorgabe (Referenz Dock Pilot 1.73 bzw. RDP Pilot 1.57): ZIP begrenzt in einen eigenen Arbeitsordner laden,
        /// SHA-256 aus dem signierten Manifest prüfen, Update-Skript als Datei ablegen und über einen kurzen Lader starten, der
        /// die Prüfsumme des Skripts kontrolliert. Das Skript prüft die Signatur des Manifests selbst, tauscht nur EXE und
        /// Anleitung atomar aus (Journal, Rücksicherung) und arbeitet erhöht nur in einem geschützten Ordner unter %ProgramData%.
        /// Nach einem erhöhten Update startet ein nicht erhöhter Prozess das Programm neu. Danach muss der Aufrufer beenden.
        /// </summary>
        /// <param name="tray">nach dem Update wieder unsichtbar im Infobereich starten (automatisches Update im Hintergrund)</param>
        public static async Task Install(ReleaseInfo release, Action<int> progress, bool tray)
        {
            // nur ein Update zur Zeit: von Hand und automatisch teilen sich diese Sperre; sie bleibt nach dem Start
            // des Skripts gesetzt, weil sich das Programm danach beendet
            if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0) throw L.Fail("Ein Update läuft bereits.");
            bool started = false;
            try
            {
                await Task.Run(() => InstallLocked(release, progress, tray));
                started = true;
            }
            finally
            {
                if (!started) Interlocked.Exchange(ref _busy, 0);
            }
        }

        /// <summary>
        /// Prüfung unmittelbar vor dem Start des Update- bzw. Reparatur-Skripts (läuft auch im Hintergrund-Thread):
        /// null = nichts läuft mehr, sonst der Grund, warum verschoben wird. Gesetzt vom Hauptfenster, solange ein Update
        /// bzw. eine Wiederherstellung vorbereitet wird (Regel „Hintergrundarbeit vor dem Beenden“ vom 29.11.2026).
        /// </summary>
        public static volatile Func<Msg> BeforeStart;

        /// <summary>„Update“ bzw. „Wiederherstellung“ in der Sprache der Oberfläche (für Meldungen).</summary>
        private static Msg WhatMsg(string what)
        {
            return L.Both(what == "Update" ? "Update" : "Wiederherstellung");
        }

        /// <summary>Wirft eine als „verschoben“ markierte Ausnahme, wenn BeforeStart noch laufende Arbeit meldet.</summary>
        private static void CheckBeforeStart(string what)
        {
            Func<Msg> check = BeforeStart;
            Msg still = check != null ? check() : null;
            if (still == null) return;
            var later = L.Fail("{0} verschoben: {1}", WhatMsg(what), still);
            later.Data["Verschoben"] = true;
            throw later;
        }

        /// <summary>
        /// Läuft dieselbe EXE noch in einem anderen Prozess (zweites Fenster oder „Wiederherstellen“ per Verknüpfung)?
        /// Der Prozess hält die EXE geöffnet; das Update-Skript könnte sie dann nicht ersetzen und setzte alles zurück.
        /// Vergleich über den vollständigen Pfad (QueryFullProcessImageName mit PROCESS_QUERY_LIMITED_INFORMATION, geht
        /// auch bei Prozessen mit Adminrechten); Prozesse, deren Pfad sich nicht lesen lässt, zählen nicht (sie verhindern
        /// höchstens den Austausch, dann bleibt die bisherige Version). Referenz: Wake on LAN ab 1.85.
        /// </summary>
        public static bool OtherInstanceRunning()
        {
            string self = Application.ExecutablePath;
            int me = Process.GetCurrentProcess().Id;
            Process[] list;
            try { list = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(self)); }
            catch { return false; }
            foreach (Process p in list)
            {
                try
                {
                    if (p.Id == me) continue;
                    IntPtr h = OpenProcess(0x1000, false, (uint)p.Id);
                    if (h == IntPtr.Zero) continue;
                    try
                    {
                        var path = new StringBuilder(1024);
                        int size = path.Capacity;
                        if (QueryFullProcessImageName(h, 0, path, ref size) &&
                            string.Equals(path.ToString(0, size), self, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                    finally { CloseHandle(h); }
                }
                catch { }
                finally { p.Dispose(); }
            }
            return false;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
        private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);

        /// <summary>Läuft gerade ein Update (in diesem Programm oder als Skript nach einem früheren Start)?</summary>
        public static bool Busy
        {
            get { return _busy != 0 || ScriptRunning(); }
        }

        private static int _busy;
        private static string Running { get { return L.T("Ein Update läuft bereits."); } }

        /// <summary>
        /// Name der Sperre, die Update- und Reparatur-Skript bis zum Ende des Dateiaustauschs bzw. der Rücksicherung
        /// halten: sitzungsübergreifend (Global\) und je Installationsziel. Fensterpositionen hält sie selbst nur kurz zum Aufräumen.
        /// </summary>
        private static string LockName
        {
            get { return @"Global\Fensterpositionen-Update-" + TargetId; }
        }

        /// <summary>Kennung des Installationsziels (24 Zeichen der SHA-256 des Programmordners) für Sperre und Arbeitsordner.</summary>
        private static string TargetId
        {
            get
            {
                string dir = Path.GetFullPath(Application.StartupPath).TrimEnd('\\').ToUpperInvariant();
                using (SHA256 sha = SHA256.Create())
                    return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(dir))).Replace("-", "").Substring(0, 24);
            }
        }

        private static bool ScriptRunning()
        {
            try
            {
                Mutex m;
                if (!Mutex.TryOpenExisting(LockName, out m)) return false;
                m.Dispose();
                return true;
            }
            catch (UnauthorizedAccessException) { return true; } // vom Skript mit Administratorrechten oder aus einem anderen Konto angelegt
            catch { return false; }
        }

        private static void InstallLocked(ReleaseInfo release, Action<int> progress, bool tray)
        {
            if (release.Problem != null)
            {
                Exception unsigned = new TextException(L.Known(release.Problem));
                unsigned.Data["Detail"] = release.ProblemDetail;
                throw unsigned;
            }
            if (string.IsNullOrEmpty(release.ZipUrl) || string.IsNullOrEmpty(release.Sha256) || release.Manifest == null) throw L.Fail("Im Release ist keine passende ZIP-Datei.");
            string blocker = InstallBlocker();
            if (blocker != null) throw new TextException(L.Known(blocker));
            if (ScriptRunning()) throw L.Fail("Ein Update läuft bereits.");
            PrepareTls();
            if (!IsElevated) Directory.CreateDirectory(Folder); // erhöht nie in den Temp-Ordner schreiben (ab 2.94)
            // Aufräumen nur unter der Sperre des Installationsziels; ist sie belegt, läuft gerade ein Update
            if (!WithTargetLock(CleanupLocked)) throw L.Fail("Ein Update läuft bereits.");
            if (PendingRestore() != null) throw L.Fail("Das letzte Update wurde nicht abgeschlossen.");
            // eigener Arbeitsordner je Versuch; der Name beginnt mit der Zielkennung, damit die Sperrprüfung nur Ordner
            // dieses Installationsziels betrachtet
            string attemptId = Guid.NewGuid().ToString("N");
            // (erhöht: Unterordner des geschützten Ordners, weil der Neustarthelfer ihn am Ende löscht, das Ergebnis aber bleibt)
            string attempt = IsElevated ? Path.Combine(CreatePrepFolder(attemptId), "Paket") : Path.Combine(Folder, TargetId + "-" + attemptId);
            Directory.CreateDirectory(attempt);
            string zip = Path.Combine(attempt, AssetName(release.Version));
            // Download begrenzen: höchstens die von GitHub genannte Größe, in jedem Fall höchstens 64 MB
            long limit = MaxZip;
            if (release.ZipSize > 0)
            {
                if (release.ZipSize > MaxZip) throw L.Fail("Das Update ist ungewöhnlich groß und wird nicht geladen.");
                limit = release.ZipSize;
            }
            DownloadLimited(release.ZipUrl, zip, limit, progress);
            if (release.ZipSize > 0 && new FileInfo(zip).Length != release.ZipSize)
            {
                try { File.Delete(zip); } catch { }
                throw L.Fail("Download unvollständig.");
            }
            string hash = Sha256Of(zip);
            if (!string.Equals(hash, release.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(zip); } catch { }
                Exception bad = L.Fail("Download beschädigt.");
                bad.Data["Detail"] = "Die Prüfsumme (SHA-256) der heruntergeladenen Datei stimmt nicht mit dem signierten Manifest überein.\n" +
                                     "Erwartet: " + release.Sha256 + "\nErhalten: " + hash;
                throw bad;
            }
            string logFile = LogFor(attemptId);
            string exe = Application.ExecutablePath;
            // Ohne normale Rechte (AlwaysElevated) läuft Fensterpositionen schon erhöht: dann immer der geschützte Weg, auch
            // wenn die Schreibprobe gelingt (sonst liefe das Skript erhöht mit Arbeitsordner im Temp-Ordner)
            bool elevated = IsElevated || !CanWrite(Path.GetDirectoryName(exe));
            // Erhöht: eigener, nicht vorhersagbarer Arbeitsordner direkt unter ProgramData, den das Skript nur für
            // Administratoren beschreibbar anlegt. Sonst reicht der Arbeitsordner im Temp-Ordner des Benutzers.
            string work = elevated
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Fensterpositionen-Update-" + TargetId + "-" + Guid.NewGuid().ToString("N"))
                : attempt;
            int pid = Process.GetCurrentProcess().Id;
            // Manifest neben das ZIP legen: Das Skript prüft die Signatur selbst und nimmt die Prüfsumme nur daraus
            string manifestFile = Path.Combine(attempt, ManifestName(release.Version));
            File.WriteAllBytes(manifestFile, release.Manifest);
            StringBuilder vars = new StringBuilder();
            vars.Append("$ProcessId = ").Append(pid).Append("\n");
            Var(vars, "Zip", zip);
            vars.Append("$ZipSize = ").Append(new FileInfo(zip).Length).Append("\n");
            Var(vars, "Manifest", manifestFile);
            Var(vars, "Exe", exe);
            Var(vars, "Version", release.Version);
            Var(vars, "Sha256", release.Sha256.ToUpperInvariant());
            Var(vars, "AssetName", AssetName(release.Version));
            Var(vars, "MainKey", MainKey);
            Var(vars, "ReserveKey", ReserveKey);
            Var(vars, "LockName", LockName);
            Var(vars, "TargetId", TargetId);
            Var(vars, "TempRoot", Folder);
            Var(vars, "Log", logFile);
            vars.Append("$LegacyFallback = $false\n");
            Var(vars, "AttemptId", attemptId);
            Var(vars, "ReleaseId", attemptId);
            Var(vars, "ReleaseFile", elevated ? ReleaseFileFor(attemptId) : "");
            vars.Append("$ProcessStart = ").Append(ProcessStartTicks).Append("\n");
            Var(vars, "Work", work);
            Var(vars, "ExeName", ExeName);
            Var(vars, "ManualName", ManualName);
            Var(vars, "ManualEnName", ManualEnName);
            vars.Append("$Elevated = $").Append(elevated ? "true" : "false").Append("\n");
            vars.Append("$Tray = $").Append(tray ? "true" : "false").Append("\n");
            // Skript als Datei im Arbeitsordner, auf der Befehlszeile nur Lader, Werte und SHA-256 des Skripts:
            // Der Lader liest die Datei einmal in den Speicher, prüft die Prüfsumme und führt genau diese Bytes aus.
            byte[] body = new UTF8Encoding(false).GetBytes(Compact(InstallScript));
            string scriptFile = Path.Combine(attempt, "Update-Skript.txt");
            File.WriteAllBytes(scriptFile, body);
            string scriptHash;
            using (SHA256 sha = SHA256.Create()) scriptHash = BitConverter.ToString(sha.ComputeHash(body)).Replace("-", "");
            Var(vars, "ScriptFile", scriptFile);
            Var(vars, "ScriptHash", scriptHash);
            ProcessStartInfo start = PowerShell(vars + InstallLoader);
            // unmittelbar vor dem Start des Skripts noch einmal prüfen, ob doch noch etwas läuft (Regel „Hintergrundarbeit
            // vor dem Beenden“, Vorbild Sync Pilot 1.113 bzw. Wake on LAN 1.85): dann nichts starten, das Programm läuft weiter
            CheckBeforeStart("Update");
            if (!elevated)
            {
                Process.Start(start);
                return;
            }
            // Programmordner ohne Schreibrechte (z. B. unter Programme): Skript mit Administratorrechten starten.
            // Zuerst den Neustarthelfer (normale Rechte) – scheitert sein Start, wird nichts Erhöhtes gestartet.
            StartElevated(start, pid, attempt, exe, work, attemptId, "Update", logFile, tray);
        }

        /// <summary>
        /// Ablauf mit Administratorrechten: 1. Neustarthelfer (normale Rechte) starten und auf seine Bereitschaft warten,
        /// 2. erhöhtes Skript starten, 3. dessen Prozess-ID als Startbestätigung für den Helfer schreiben, 4. auf die
        /// Empfangsbestätigung des Helfers warten (bis dahin bleibt der eigene Handle auf den Prozess offen), 5. Freigabe
        /// für genau diesen Versuch schreiben. Das erhöhte Skript ändert erst nach dem Programmende und nur mit Freigabe
        /// etwas; scheitert ein Schritt, fehlt die Freigabe und es bricht ohne Änderung ab.
        /// </summary>
        private static void StartElevated(ProcessStartInfo start, int pid, string attempt, string exe, string work, string attemptId,
                                          string what, string helperLog, bool tray)
        {
            string startFile = StartFileFor(attemptId), readyFile = ReadyFileFor(attemptId);
            string releaseFile = ReleaseFileFor(attemptId), ackFile = AckFileFor(attemptId);
            foreach (string f in new string[] { startFile, readyFile, releaseFile, ackFile }) try { File.Delete(f); } catch { }
            Msg failed = L.Both("{0} nicht gestartet: Der Neustart konnte nicht vorbereitet werden. Es wurde nichts verändert.", WhatMsg(what));
            Process helper = StartRestartHelper(pid, attempt, exe, work, attemptId, startFile, readyFile, ackFile, helperLog, tray);
            DateTime until = DateTime.UtcNow.AddSeconds(20);
            while (!File.Exists(readyFile))
            {
                bool exited = true;
                try { exited = helper == null || helper.HasExited; } catch { }
                if (exited || DateTime.UtcNow > until)
                {
                    try { if (!exited) helper.Kill(); } catch { }
                    throw new TextException(failed);
                }
                Thread.Sleep(100);
            }
            start.Verb = "runas";
            Process elevatedProcess;
            try { elevatedProcess = Process.Start(start); }
            catch (System.ComponentModel.Win32Exception ex)
            {
                WriteStartFile(startFile, "ABBRUCH");
                if (ex.NativeErrorCode != 1223) throw;
                TextException declined = L.Fail("{0} abgebrochen (Administratorrechte nicht erteilt).", WhatMsg(what));
                declined.Data[AdminDeclinedKey] = true; // für „Automatisch aktualisieren“ (MainForm.RememberDeclined)
                throw declined;
            }
            catch { WriteStartFile(startFile, "ABBRUCH"); throw; }
            int id = 0;
            try { if (elevatedProcess != null) id = elevatedProcess.Id; } catch { }
            if (id <= 0 || !WriteStartFile(startFile, id.ToString(CultureInfo.InvariantCulture)))
            {
                WriteStartFile(startFile, "ABBRUCH");
                throw new TextException(failed);
            }
            // Zweite Bestätigung: Der Helfer hat die Prozess-ID empfangen und hält einen Handle darauf. Bis dahin bleibt
            // der Handle in elevatedProcess offen, die Prozess-ID kann also nicht neu vergeben werden.
            until = DateTime.UtcNow.AddSeconds(30);
            while (true)
            {
                string ack = null;
                try { if (File.Exists(ackFile)) ack = (ReadSmall(ackFile) ?? "").Trim(); } catch { }
                if (ack == id.ToString(CultureInfo.InvariantCulture)) break;
                bool exited = true;
                try { exited = helper.HasExited; } catch { }
                if (exited || DateTime.UtcNow > until) throw new TextException(failed); // ohne Freigabe: das Skript bricht ohne Änderung ab
                Thread.Sleep(100);
            }
            bool helperGone = true;
            try { helperGone = helper.HasExited; } catch { }
            if (helperGone) throw new TextException(failed);
            // Freigabe zuletzt: fehlt sie, bricht das erhöhte Skript nach dem Programmende ohne Änderung ab
            if (!WriteStartFile(releaseFile, attemptId)) throw new TextException(failed);
            GC.KeepAlive(elevatedProcess);
        }

        /// <summary>Startdatei für den Neustarthelfer: Hilfsdatei mit zufälligem Namen, nur neu angelegt, geschlossen, dann in
        /// einem Schritt umbenannt (ab 2.94). Nicht über SafeFile: Der Helfer liest sie, sobald sie erscheint, sie darf dann
        /// nicht mehr gesperrt sein (Ausnahme in den Globalen Richtlinien › Eigene Dateien speichern). Mit Administratorrechten
        /// liegt sie im geschützten Ordner (BaseFor), nicht im Temp-Ordner.</summary>
        private static bool WriteStartFile(string file, string text)
        {
            string tmp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            bool created = false;
            try
            {
                using (FileStream fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    byte[] data = new UTF8Encoding(false).GetBytes(text);
                    fs.Write(data, 0, data.Length);
                }
                if (File.Exists(file)) File.Replace(tmp, file, null);
                else File.Move(tmp, file);
                return true;
            }
            catch
            {
                if (created) try { File.Delete(tmp); } catch { }
                return false;
            }
        }

        private static Process StartRestartHelper(int pid, string attempt, string exe, string work, string attemptId,
                                                  string startFile, string readyFile, string ackFile, string log, bool tray)
        {
            StringBuilder r = new StringBuilder();
            r.Append("$ProcessId = ").Append(pid).Append("\n");
            r.Append("$ProcessStart = ").Append(ProcessStartTicks).Append("\n");
            Var(r, "Attempt", attempt);
            Var(r, "Exe", exe);
            Var(r, "Log", log);
            Var(r, "Work", work);
            // Wiederherstellung (attempt leer): die wiederhergestellte EXE kann älter sein; Start-Program prüft ihre Version
            Var(r, "AttemptId", attemptId);
            r.Append("$LegacyFallback = $").Append(string.IsNullOrEmpty(attempt) ? "true" : "false").Append("\n");
            Var(r, "StartFile", startFile);
            Var(r, "ReadyFile", readyFile);
            Var(r, "AckFile", ackFile);
            r.Append("$Tray = $").Append(tray ? "true" : "false").Append("\n");
            return Process.Start(PowerShell(r + RestartScript));
        }

        // --- Nicht abgeschlossenes Update (Globale Richtlinien, Selbst-Update › Offene Wiederherstellung) ----------

        /// <summary>Merker im Arbeitsordner: Rücksicherung unvollständig (Format 2: „Journalformat 2“ und der Alt-Ordner).</summary>
        private const string PendingMarker = "Wiederherstellung-offen";

        /// <summary>Kurzmeldung für Anwender: Ein Update wurde nicht abgeschlossen (Technisches steht im Fehlerprotokoll).</summary>
        public static string PendingText { get { return L.T("Das letzte Update wurde nicht abgeschlossen."); } }

        /// <summary>
        /// Arbeitsordner eines nicht abgeschlossenen Updates für dieses Installationsziel (null = keiner). Nur lesend:
        /// Aufgeräumt wird ausschließlich in CleanupLocked unter der Sperre des Installationsziels.
        /// </summary>
        private static string PendingRestore()
        {
            try { foreach (string dir in PendingDirs()) return dir; }
            catch { }
            return null;
        }

        /// <summary>Arbeitsordner mit Merker „Wiederherstellung-offen“ für dieses Ziel (Temp-Ordner und ProgramData).</summary>
        private static List<string> PendingDirs()
        {
            List<string> dirs = new List<string>();
            // Temp-Ordner und seine Arbeitsordner nur, wenn sie lokal und ohne Umleitung sind (ab 2.93, Befund P3 vom
            // 22.12.2026): die Abfragen danach (Merker-Datei) folgen sonst womöglich einer Umleitung ins Netzwerk.
            if (SafeDir(Folder)) dirs.AddRange(Array.FindAll(Directory.GetDirectories(Folder, TargetId + "-*"), SafeDir));
            // Ebenso ProgramData und jeder Arbeitsordner dort (ab 2.93, zweiter Befund P3 vom 22.12.2026).
            string data = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            if (SafeDir(data)) dirs.AddRange(Array.FindAll(Directory.GetDirectories(data, "Fensterpositionen-Update-" + TargetId + "-*"), SafeDir));
            return dirs.FindAll(d => File.Exists(Path.Combine(d, PendingMarker)));
        }

        /// <summary>
        /// Sperre des Installationsziels kurz selbst halten (dieselbe Mutex wie Update- und Reparatur-Skript), damit
        /// Aufräumen und Prüfen nie gleichzeitig mit einem laufenden Update oder einer Wiederherstellung geschehen.
        /// false = gerade gesperrt (ein Skript läuft) – dann nichts tun.
        /// </summary>
        private static bool WithTargetLock(Action action)
        {
            Mutex m;
            try { m = new Mutex(false, LockName); }
            catch (UnauthorizedAccessException) { return false; } // von einem Skript mit Administratorrechten gehalten
            using (m)
            {
                bool have;
                try { have = m.WaitOne(0); }
                catch (AbandonedMutexException) { have = true; }
                if (!have) return false;
                try { action(); }
                finally { m.ReleaseMutex(); }
                return true;
            }
        }

        /// <summary>
        /// Unter der Sperre: Temp-Arbeitsordner, bei denen laut Journal nichts zurückzusetzen ist, still entfernen, und
        /// abgebrochene Versuche (älter als ein Tag) aufräumen. Unter ProgramData wird nie still aufgeräumt: Fensterpositionen
        /// aktualisiert nie mit Adminrechten (InstallBlocker greift vorher), offene Ordner dort werden per Rückfrage
        /// wiederhergestellt.
        /// </summary>
        public static void QuietCleanup()
        {
            try { WithTargetLock(CleanupLocked); } catch { }
        }

        private static void CleanupLocked()
        {
            // Aufräumen im Temp-Ordner nie mit Administratorrechten und nur lokal ohne Umleitung (Globale Richtlinien
            // vom 27.11.2026, Referenz: RDP Pilot ab 1.62, SafeToTouch): erhöht folgte Directory.Delete sonst womöglich
            // einer vom Benutzer gelegten Verknüpfung.
            if (IsElevated || !SafeDir(Folder)) return;
            foreach (string dir in PendingDirs())
            {
                if (!dir.StartsWith(Folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                if (!SafeDir(dir)) continue;
                if (!NothingToRestore(dir)) continue;
                try
                {
                    Directory.Delete(dir, true);
                    TraceLog.Write("Nicht abgeschlossenes Update aufgeräumt, es war nichts zurückzusetzen: " + dir);
                }
                catch { }
            }
            CleanOldAttempts();
        }

        /// <summary>„Vorher“-Eintrag im Wiederherstellungsjournal.</summary>
        private sealed class JournalEntry { public string N, Kind, Dst, Hash, Tmp; }

        // Formate des Wiederherstellungsjournals – alle werden ausdrücklich unterschieden, alles andere gilt als
        // unbekannt (Ordner und Sicherungen bleiben erhalten):
        // - Format 2 (ab 2.68): Merker „Journalformat 2“ + Alt-Ordner; Journal mit Formatzeile, „Geplant 1..n“, „Bereit“,
        //   Sicherungen mit SHA-256, „Ersetzt k“ direkt nach „Vorher k“ (Pflicht). Journal entsteht vor dem Merker.
        // - Vorstufe (Stand WindowGrid 1.67, in Fensterpositionen nie veröffentlicht): Merker nur Alt-Ordner; Journal mit „Bereit“
        //   (ohne Formatzeile und Plan), Sicherungen mit SHA-256, „Ersetzt“ kann fehlen.
        // - Format 2.67: Merker nur Alt-Ordner; Journal ohne „Bereit“, Sicherungen ohne Prüfsumme, „Ersetzt“ kann
        //   fehlen. Der Merker entstand vor dem Journal.
        // Fehlt bei einem Merker im alten Aufbau das Journal, ist der Stand ungeklärt.
        private const string JournalFormat = "Journalformat 2";
        private enum MarkerKind { Unknown, Legacy, Format2 }

        /// <summary>Merker lesen: Format 2 = „Journalformat 2“ + Alt-Ordner; alter Aufbau = nur der Alt-Ordner; sonst Unknown.</summary>
        private static MarkerKind ReadMarker(string dir)
        {
            try
            {
                string marker = Path.Combine(dir, PendingMarker);
                // begrenzt lesen: ein Öffnen, Grenze beim Lesen (SafeIo); zu groß = ungeklärt
                string[] raw = SafeIo.ReadLines(marker, 4096, Encoding.UTF8);
                if (raw == null) return MarkerKind.Unknown;
                List<string> lines = new List<string>();
                foreach (string l in raw)
                {
                    string t = l.Trim().TrimStart('\uFEFF');
                    if (t.Length > 0) lines.Add(t);
                }
                string alt = Path.Combine(dir, "Alt");
                if (lines.Count == 2 && lines[0] == JournalFormat && string.Equals(lines[1], alt, StringComparison.OrdinalIgnoreCase)) return MarkerKind.Format2;
                if (lines.Count == 1 && string.Equals(lines[0], alt, StringComparison.OrdinalIgnoreCase)) return MarkerKind.Legacy;
            }
            catch { }
            return MarkerKind.Unknown;
        }

        /// <summary>
        /// Journal streng prüfen – dieselben Regeln wie im Reparatur-Skript. false = Stand ungeklärt (nichts aufräumen,
        /// Wiederherstellung endet mit OFFEN). Bei true enthält entries alle „Vorher“-Einträge in Reihenfolge.
        /// </summary>
        /// <summary>
        /// Regex auf fremde Daten (Manifest, Journal, Kennungen) nur mit Zeitlimit 250 ms (Globale Richtlinien,
        /// Regex-Prüfungen fremder Daten). Zeitüberschreitung = nicht eindeutig prüfbar: ergibt einen Fehlschlag
        /// (Match.Empty), der Aufrufer lehnt dann ab.
        /// </summary>
        private static readonly TimeSpan RxTimeout = TimeSpan.FromMilliseconds(250);
        internal static Match RxMatch(string input, string pattern)
        {
            try { return Regex.Match(input ?? "", pattern, RegexOptions.None, RxTimeout); }
            catch (RegexMatchTimeoutException) { return Match.Empty; }
        }

        private static bool ReadJournal(string dir, out List<JournalEntry> entries)
        {
            entries = null;
            string exe = Application.ExecutablePath;
            string manual = Path.Combine(Path.GetDirectoryName(exe), ManualName);
            string manualEn = Path.Combine(Path.GetDirectoryName(exe), ManualEnName);
            Func<string, bool> allowed = d => string.Equals(d, exe, StringComparison.OrdinalIgnoreCase) || string.Equals(d, manual, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(d, manualEn, StringComparison.OrdinalIgnoreCase);
            MarkerKind kind = ReadMarker(dir);
            if (kind == MarkerKind.Unknown) return false;
            string journal = Path.Combine(dir, "Wiederherstellung.txt");
            if (!File.Exists(journal)) return false;
            string[] lines = SafeIo.ReadLines(journal, 64 * 1024, Encoding.UTF8);
            if (lines == null) return false;
            if (lines.Length < 2 || !lines[0].StartsWith("Fensterpositionen-Update ", StringComparison.Ordinal) ||
                !lines[0].EndsWith(" - Wiederherstellungsjournal", StringComparison.Ordinal)) return false;
            bool format2 = kind == MarkerKind.Format2;
            bool formatReady = !format2 && Array.IndexOf(lines, "Bereit") >= 0;
            bool withHash = format2 || formatReady;
            List<string> planned = new List<string>();
            List<JournalEntry> list = new List<JournalEntry>();
            int i = 1;
            if (format2)
            {
                if (lines[1] != JournalFormat) return false;
                i = 2;
            }
            // Erklärtext bis zur ersten Zeile mit Schlüsselwort
            string first = format2 ? "Geplant " : formatReady ? "Bereit" : "Vorher ";
            while (i < lines.Length && !lines[i].StartsWith(first, StringComparison.Ordinal))
            {
                if (IsJournalKeyword(lines[i])) return false;
                i++;
            }
            if (format2)
            {
                for (; i < lines.Length && lines[i].StartsWith("Geplant ", StringComparison.Ordinal); i++)
                {
                    Match g = RxMatch(lines[i], @"^Geplant (\d+): Ziel: ([^|]+)$");
                    if (!g.Success || g.Groups[1].Value != (planned.Count + 1).ToString(CultureInfo.InvariantCulture) || !allowed(g.Groups[2].Value)) return false;
                    string p = g.Groups[2].Value;
                    if (planned.Exists(x => string.Equals(x, p, StringComparison.OrdinalIgnoreCase))) return false;
                    planned.Add(p);
                }
                if (planned.Count == 0) return false;
            }
            if (withHash)
            {
                if (i >= lines.Length || lines[i] != "Bereit") return false;
                i++;
            }
            bool replacedLast = true;
            for (; i < lines.Length; i++)
            {
                string line = lines[i];
                Match e = RxMatch(line, @"^Ersetzt (\d+)$");
                if (e.Success)
                {
                    if (list.Count == 0 || replacedLast || e.Groups[1].Value != list[list.Count - 1].N) return false;
                    replacedLast = true;
                    continue;
                }
                Match m = withHash
                    ? RxMatch(line, @"^Vorher (\d+): (Sicherung|Neu) \| Ziel: ([^|]+)(?: \| Sicherungsdatei: [^|]+ \| SHA256: ([0-9A-F]{64}))? \| Hilfsdatei: ([^|]+)$")
                    : RxMatch(line, @"^Vorher (\d+): (Sicherung|Neu) \| Ziel: ([^|]+)()(?: \| Sicherungsdatei: [^|]+)? \| Hilfsdatei: ([^|]+)$");
                if (!m.Success) return false;
                JournalEntry entry = new JournalEntry();
                entry.N = m.Groups[1].Value; entry.Kind = m.Groups[2].Value; entry.Dst = m.Groups[3].Value;
                entry.Hash = m.Groups[4].Value; entry.Tmp = m.Groups[5].Value;
                // fortlaufend ab 1; nur im Format 2 muss die vorige Datei bestätigt sein („Ersetzt“ wird dort mit Abbruch
                // bei Fehler geschrieben, eine fehlende Zeile bedeutet also ein beschädigtes Journal)
                if (entry.N != (list.Count + 1).ToString(CultureInfo.InvariantCulture) || (format2 && list.Count > 0 && !replacedLast) || !allowed(entry.Dst)) return false;
                if (withHash)
                {
                    if (entry.Kind == "Sicherung" && entry.Hash.Length == 0) return false;
                    if (entry.Kind == "Neu" && line.Contains(" | Sicherungsdatei: ")) return false;
                }
                if (format2 && (list.Count >= planned.Count || !string.Equals(planned[list.Count], entry.Dst, StringComparison.OrdinalIgnoreCase))) return false;
                // je Ziel höchstens eine „Vorher“-Zeile; ein doppeltes Ziel macht das Journal widersprüchlich
                if (list.Exists(x => string.Equals(x.Dst, entry.Dst, StringComparison.OrdinalIgnoreCase))) return false;
                list.Add(entry);
                replacedLast = false;
            }
            entries = list;
            return true;
        }

        private static bool IsJournalKeyword(string line)
        {
            return line == "Bereit" || line == JournalFormat || line.StartsWith("Geplant ", StringComparison.Ordinal) ||
                   line.StartsWith("Vorher ", StringComparison.Ordinal) || line.StartsWith("Ersetzt ", StringComparison.Ordinal);
        }

        /// <summary>
        /// true, wenn das Journal die strenge Prüfung besteht und jede eingetragene Datei noch der Sicherung entspricht
        /// bzw. bei „Neu“ nicht vorhanden ist (das Update hat dann nichts verändert). Übrig gebliebene Hilfsdateien werden
        /// erst danach entfernt. Im Zweifel bleibt der Arbeitsordner erhalten.
        /// </summary>
        private static bool NothingToRestore(string dir)
        {
            try
            {
                string target = Path.GetDirectoryName(Application.ExecutablePath);
                List<JournalEntry> entries;
                if (!ReadJournal(dir, out entries)) return false;
                foreach (JournalEntry e in entries)
                {
                    if (e.Kind == "Sicherung")
                    {
                        string bak = Path.Combine(Path.Combine(dir, "Alt"), e.N);
                        // Stromausfall zwischen Kopie und Umbenennen: .teil nur mit Prüfsumme aus dem Journal (unten verglichen)
                        if (!File.Exists(bak) && e.Hash.Length > 0 && File.Exists(bak + ".teil")) bak += ".teil";
                        if (!File.Exists(bak) || !File.Exists(e.Dst)) return false;
                        string hash = Sha256Of(bak);
                        if ((e.Hash.Length > 0 && hash != e.Hash) || hash != Sha256Of(e.Dst)) return false;
                    }
                    else if (File.Exists(e.Dst)) return false;
                }
                foreach (JournalEntry e in entries)
                    // Hilfsdatei nur im Programmordner und mit dem erwarteten Namen entfernen
                    if (string.Equals(Path.GetDirectoryName(e.Tmp), target, StringComparison.OrdinalIgnoreCase) &&
                        Path.GetFileName(e.Tmp).StartsWith("." + Path.GetFileName(e.Dst) + ".update-", StringComparison.OrdinalIgnoreCase))
                        try { if (File.Exists(e.Tmp)) File.Delete(e.Tmp); } catch { }
                return true;
            }
            catch { return false; }
        }

        /// <summary>
        /// Nicht abgeschlossenes Update: nachfragen und die vorherige Version wiederherstellen (Fensterpositionen wird dazu
        /// beendet und danach neu gestartet). true = Wiederherstellung läuft, Fensterpositionen soll sich beenden.
        /// </summary>
        public static bool OfferRepair(IWin32Window owner, bool tray)
        {
            // im Projektordner (Erstellen.bat neben der EXE) wird nie etwas zurückgesetzt, wie beim Update
            if (InProjectFolder) return false;
            // nie aus einer Instanz mit Administratorrechten (sonst liefe die Reparatur mit geerbten Rechten) – außer auf
            // Systemen ohne normale Rechte; dort nur geschützte Arbeitsordner unter ProgramData (Repair prüft das)
            if (IsElevated && !AlwaysElevated)
            {
                MessageBox.Show(owner, ElevatedText,
                    "Update", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            // erst unter der Sperre aufräumen, was nichts verändert hat; ist sie belegt, läuft gerade ein Update
            if (!WithTargetLock(CleanupLocked))
            {
                MessageBox.Show(owner, Running, "Update", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            string dir = PendingRestore();
            if (dir == null) return false;
            TraceLog.Write("Nicht abgeschlossenes Update gefunden: " + dir);
            if (ElevatedWithoutHash(dir))
            {
                TraceLog.Write("Erhöhte Wiederherstellung abgelehnt: Sicherungen ohne Prüfsumme (Format 2.67).");
                if (MessageBox.Show(owner, WithoutHashText + "\n\n" + L.T("Download-Seite jetzt öffnen?"),
                    "Update", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                    try { OpenNormal(owner, ReleasesPage); } catch { }
                return false;
            }
            if (MessageBox.Show(owner,
                PendingText + "\n\n" + L.T("Fensterpositionen stellt jetzt die vorherige Version wieder her und startet danach neu.\n\nJetzt wiederherstellen?"),
                "Update", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return false;
            try { Repair(dir, tray); return true; }
            catch (Exception ex)
            {
                TraceLog.Write("Wiederherstellung nicht gestartet: " + L.De(ex));
                MessageBox.Show(owner, ex.Message, "Update", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        /// <summary>
        /// Erhöhte Reparatur (Arbeitsordner unter %ProgramData%) nur mit Prüfsumme je Sicherung aus dem Journal. Sicherungen
        /// im Format 2.67 haben keine: dann nicht mit Administratorrechten zurücksetzen, sondern das signierte Paket
        /// neu installieren lassen (das Reparatur-Skript prüft das noch einmal selbst).
        /// </summary>
        private static bool ElevatedWithoutHash(string dir)
        {
            string data = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            if (!string.Equals(Path.GetDirectoryName(dir), data, StringComparison.OrdinalIgnoreCase)) return false;
            List<JournalEntry> entries;
            try { if (!ReadJournal(dir, out entries)) return false; } catch { return false; }
            foreach (JournalEntry e in entries)
                if (e.Kind == "Sicherung" && e.Hash.Length == 0) return true;
            return false;
        }

        private static string WithoutHashText { get { return L.T("Das nicht abgeschlossene Update stammt aus einer älteren Version, deren Sicherungen keine Prüfsumme haben. Mit Administratorrechten wird daraus nichts zurückgesetzt.\n\nBitte Fensterpositionen neu herunterladen (signiertes Paket von GitHub) und die Programmdatei ersetzen."); } }

        private static void Repair(string dir, bool tray)
        {
            if (InProjectFolder) throw L.Fail("Im Projektordner wird nichts zurückgesetzt.");
            string data = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            bool protectedDir = string.Equals(Path.GetDirectoryName(dir), data, StringComparison.OrdinalIgnoreCase);
            // Sicherungen aus dem Temp-Ordner nie erhöht zurückkopieren; erhöht nur ohne normale Rechte (AlwaysElevated)
            // und nur aus dem geschützten Arbeitsordner unter ProgramData
            if (IsElevated && !(AlwaysElevated && protectedDir))
                throw AlwaysElevated ? L.Fail("Die vorherige Version lässt sich nicht automatisch wiederherstellen. Bitte Fensterpositionen neu herunterladen.") : L.Fail("Fensterpositionen läuft gerade mit Administratorrechten. Bitte Fensterpositionen normal starten (nicht „Als Administrator“) und dann aktualisieren.");
            string exe = Application.ExecutablePath;
            bool writable = CanWrite(Path.GetDirectoryName(exe));
            // Sicherungen aus dem Temp-Ordner nie mit Administratorrechten zurückkopieren (jedes Programm des Benutzers
            // könnte sie verändert haben); dort hat das Update ohne Adminrechte gearbeitet, also reichen sie auch jetzt.
            if (!protectedDir && !writable)
                throw L.Fail("Die vorherige Version lässt sich nicht automatisch wiederherstellen. Bitte Fensterpositionen neu herunterladen.");
            bool elevated = protectedDir;
            if (elevated && ElevatedWithoutHash(dir)) throw L.Fail("Das nicht abgeschlossene Update stammt aus einer älteren Version, deren Sicherungen keine Prüfsumme haben. Mit Administratorrechten wird daraus nichts zurückgesetzt.\n\nBitte Fensterpositionen neu herunterladen (signiertes Paket von GitHub) und die Programmdatei ersetzen.");
            string attemptId = Guid.NewGuid().ToString("N");
            int pid = Process.GetCurrentProcess().Id;
            StringBuilder vars = new StringBuilder();
            vars.Append("$ProcessId = ").Append(pid).Append("\n");
            // Die wiederhergestellte EXE kann älter als 2.68 sein: Start-Program prüft ihre Version. Ab 2.68 mit Kennung
            // und eigener Ergebnisdatei, sonst normal starten und das Ergebnis selbst anzeigen (Show-Result, ab 2.71;
            // die gemeinsame Update.log wird nicht mehr beschrieben)
            Var(vars, "AttemptId", attemptId);
            vars.Append("$LegacyFallback = $true\n");
            Var(vars, "ReleaseId", attemptId);
            Var(vars, "ReleaseFile", elevated ? ReleaseFileFor(attemptId) : "");
            vars.Append("$ProcessStart = ").Append(ProcessStartTicks).Append("\n");
            Var(vars, "Work", dir);
            Var(vars, "Exe", exe);
            Var(vars, "ManualName", ManualName);
            Var(vars, "ManualEnName", ManualEnName);
            Var(vars, "LockName", LockName);
            Var(vars, "TargetId", TargetId);
            Var(vars, "Log", LogFor(attemptId));
            vars.Append("$Elevated = $").Append(elevated ? "true" : "false").Append("\n");
            vars.Append("$Tray = $").Append(tray ? "true" : "false").Append("\n");
            // Reparatur-Skript als Datei im Temp-Ordner, auf der Befehlszeile nur Lader, Werte und SHA-256 (wie beim
            // Update): Ein Austausch der Datei bleibt wirkungslos, und die Befehlszeile bleibt auch bei langen Pfaden kurz.
            // Mit Administratorrechten im geschützten Ordner statt im Temp-Ordner (ab 2.94).
            if (IsElevated) CreatePrepFolder(attemptId); else Directory.CreateDirectory(Folder);
            byte[] body = new UTF8Encoding(false).GetBytes(Compact(RepairScript));
            string scriptFile = Path.Combine(BaseFor(attemptId), "Reparatur-Skript-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllBytes(scriptFile, body);
            string scriptHash;
            using (SHA256 sha = SHA256.Create()) scriptHash = BitConverter.ToString(sha.ComputeHash(body)).Replace("-", "");
            Var(vars, "ScriptFile", scriptFile);
            Var(vars, "ScriptHash", scriptHash);
            ProcessStartInfo start = PowerShell(vars + RepairLoader);
            CheckBeforeStart("Wiederherstellung");
            if (!elevated)
            {
                Process.Start(start);
                return;
            }
            // Neustart mit normalen Rechten über den Neustarthelfer (liest das Ergebnis aus dem geschützten Ordner)
            StartElevated(start, pid, "", exe, dir, attemptId, "Wiederherstellung", LogFor(attemptId), tray);
        }

        /// <summary>
        /// Arbeitsordner abgebrochener Versuche (älter als ein Tag) im Temp-Ordner entfernen; Ordner mit offener
        /// Wiederherstellung nie. Dazu Reparatur-Skripte, Start- und Freigabedateien und nicht abgeholte Ergebnisse
        /// dieses Ziels nach einem Tag.
        /// </summary>
        /// <summary>Vorhandener Ordner, lokal und ohne Umleitung in irgendeinem Pfadteil (Store.SafeToTouch).</summary>
        private static bool SafeDir(string dir)
        {
            // Erst den Pfad prüfen (lokal, ohne Umleitung, vorhanden), dann Directory.Exists: sonst könnte schon die
            // Existenzabfrage über einen umgeleiteten Pfadteil das Netzwerk berühren (Befund P3 vom 22.12.2026, ab 2.93).
            bool missing;
            return Store.SafeToTouch(dir, out missing) && !missing && Directory.Exists(dir);
        }

        private static void CleanOldAttempts()
        {
            if (IsElevated || !SafeDir(Folder)) return; // siehe CleanupLocked
            try
            {
                foreach (string dir in Directory.GetDirectories(Folder))
                {
                    DirectoryInfo di = new DirectoryInfo(dir);
                    if (!SafeDir(dir)) continue;
                    if (File.Exists(Path.Combine(dir, PendingMarker))) continue; // Wiederherstellung offen: nie automatisch löschen
                    if (di.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-1)) try { di.Delete(true); } catch { }
                }
                foreach (string pattern in new string[] { "Reparatur-Skript-*.txt", TargetId + "-*.start", TargetId + "-*.bereit",
                    TargetId + "-*.freigabe", TargetId + "-*.empfangen", TargetId + "-*.tmp", "Update-" + TargetId + "-*.log" })
                    foreach (string f in Directory.GetFiles(Folder, pattern))
                        try { if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-1)) File.Delete(f); } catch { }
            }
            catch { }
        }

        private static string Sha256Of(string file)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = File.OpenRead(file))
                return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "");
        }

        /// <summary>PowerShell mit dem Skript als Kommando (-EncodedCommand): Es liegt nirgends als Datei, die man austauschen könnte.</summary>
        private static ProcessStartInfo PowerShell(string script)
        {
            string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string ps = Path.Combine(system, @"WindowsPowerShell\v1.0\powershell.exe");
            // nur der feste Systempfad, kein Suchen über PATH oder den aktuellen Ordner
            if (!File.Exists(ps)) throw L.Fail("Windows PowerShell wurde nicht gefunden.");
            string arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand " +
                               Convert.ToBase64String(Encoding.Unicode.GetBytes(Compact(script)));
            if (arguments.Length > 32000) throw L.Fail("Das Update-Skript ist zu lang.");
            ProcessStartInfo start = new ProcessStartInfo(ps, arguments);
            start.UseShellExecute = true;
            start.WindowStyle = ProcessWindowStyle.Hidden;
            start.WorkingDirectory = system;
            return start;
        }

        /// <summary>Kommentarzeilen und Einrückung weglassen: Die Befehlszeile darf höchstens 32767 Zeichen lang sein.</summary>
        internal static string Compact(string script)
        {
            StringBuilder compact = new StringBuilder();
            foreach (string raw in script.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                compact.Append(line).Append('\n');
            }
            return compact.ToString();
        }

        /// <summary>Variable für das Skript als PowerShell-Text in einfachen Anführungszeichen.</summary>
        private static void Var(StringBuilder sb, string name, string value)
        {
            sb.Append('$').Append(name).Append(" = '");
            foreach (char c in value ?? "")
            {
                sb.Append(c);
                // PowerShell nimmt auch typografische einfache Anführungszeichen als Begrenzer: verdoppeln
                if (c == '\'' || c == '\u2018' || c == '\u2019' || c == '\u201A' || c == '\u201B') sb.Append(c);
                if (c == '\n' || c == '\r') throw L.Fail("Ungültiger Pfad für das Update.");
            }
            sb.Append("'\n");
        }

        /// <summary>
        /// Ergebnis des letzten Updates („OK x“, „FEHLER …“, „ZURUECK …“, „OFFEN …“) nach dem Neustart mit --nach-update.
        /// attemptId: Versuchskennung aus --nach-update (ab 2.68); ohne Kennung die gemeinsame Datei bis 2.67. Nur das
        /// Ergebnis genau dieses Versuchs und dieses Installationsziels wird gelesen (höchstens 16 KB) und danach entfernt.
        /// </summary>
        public static string LastResult(string attemptId)
        {
            string file = IsAttemptId(attemptId) ? LogFor(attemptId) : LogFile;
            bool elevated = IsElevated, prep = elevated && IsAttemptId(attemptId);
            try
            {
                // Update von einer Version bis 2.93: Ergebnis noch im Temp-Ordner; erhöht dort nur lesen, nie löschen
                if (prep && !File.Exists(file)) file = Path.Combine(Folder, Path.GetFileName(file));
                if (elevated && file.StartsWith(Folder, StringComparison.OrdinalIgnoreCase))
                {
                    bool missing;
                    if (!Store.SafeToTouch(file, out missing) || missing) return null;
                }
                if (!File.Exists(file)) return null;
                string text;
                using (FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (fs.Length > 16 * 1024) text = "FEHLER Ergebnis des Updates unlesbar (Update.log zu groß).";
                    else text = Encoding.UTF8.GetString(ReadLimited(fs, 16 * 1024)).Trim().TrimStart('\uFEFF');
                }
                if (!elevated) try { File.Delete(file); } catch { }
                if (prep) DeletePrepFolder(PrepFolder(attemptId));
                return text;
            }
            catch { return null; }
        }

        // Skripte nach RDP Pilot 1.58 (Journalformat 2, Ergebnis je Versuch, Ablauf mit Rechteerhöhung), nur Namen
        // angepasst. Nur ASCII-Anführungszeichen. InstallLoader/RepairLoader stehen mit den Werten auf der Befehlszeile,
        // lesen $ScriptFile einmal in den Speicher, prüfen die SHA-256 gegen $ScriptHash und führen genau diese Bytes aus.
        // RestartScript: Neustarthelfer mit normalen Rechten für Update und Wiederherstellung mit Administratorrechten.
        private const string InstallLoader = @"
# alte Instanz an Prozess-ID und Startzeit erkennen (eine wiederverwendete Prozess-ID gilt nicht als alte Instanz)
# Startzeit ueber OpenProcess 0x1000 und GetProcessTimes (ab 2.82): Process.StartTime scheitert bei Prozessen mit
# Administratorrechten; unlesbar gilt weiter als alte Instanz (vorsichtig).
# Mit Administratorrechten: Startzeit direkt lesen (dort lesbar). Add-Type mit Quelltext uebersetzt ueber Dateien im
# Temp-Ordner des Benutzers, die jedes seiner Programme austauschen koennte (Regel vom 22.12.2026, ab 2.94). Massgeblich
# ist das tatsaechliche Token; nicht pruefbar = wie mit Administratorrechten.
function Test-AdminToken {
  if ($script:adminToken -eq $null) {
    try { $script:adminToken = (New-Object System.Security.Principal.WindowsPrincipal([System.Security.Principal.WindowsIdentity]::GetCurrent())).IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator) }
    catch { $script:adminToken = $true }
  }
  return $script:adminToken
}
function Get-PidStartTicks([int]$id) {
  if (Test-AdminToken) { try { return (Get-Process -Id $id -ErrorAction Stop).StartTime.ToUniversalTime().Ticks } catch { return $null } }
  try {
    if (-not $script:pidTimes) {
      $s = '[DllImport(""kernel32.dll"")] public static extern IntPtr OpenProcess(int a, bool i, int p); [DllImport(""kernel32.dll"")] public static extern bool CloseHandle(IntPtr h); [DllImport(""kernel32.dll"")] public static extern bool GetProcessTimes(IntPtr h, out long c, out long e, out long k, out long u);'
      $script:pidTimes = Add-Type -MemberDefinition $s -Name 'Startzeit' -Namespace 'FensterpositionenAlt' -PassThru
    }
    $h = $script:pidTimes::OpenProcess(0x1000, $false, $id)
    if ($h -eq [IntPtr]::Zero) { return $null }
    try {
      $c = 0L; $e = 0L; $k = 0L; $u = 0L
      if ($script:pidTimes::GetProcessTimes($h, [ref]$c, [ref]$e, [ref]$k, [ref]$u) -and $c -gt 0) { return [DateTime]::FromFileTimeUtc($c).Ticks }
      return $null
    } finally { [void]$script:pidTimes::CloseHandle($h) }
  } catch { return $null }
}
function Test-OldInstance {
  $p = Get-Process -Id $ProcessId -ErrorAction SilentlyContinue
  if (-not $p) { return $false }
  if ($ProcessStart -gt 0) { $t = Get-PidStartTicks $ProcessId; if ($t -eq $null) { return $true }; return ($t -eq $ProcessStart) }
  return $true
}
# Steuerdatei aus dem Temp-Ordner (Startdatei, Bestaetigung, Freigabe): einmal oeffnen und aus demselben Stream
# hoechstens 257 Bytes lesen; mehr als 256 Bytes oder nicht lesbar = ungueltig ($null)
function Read-Small([string]$p) {
  try {
    $fs = [System.IO.File]::Open($p, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
    try {
      $b = New-Object byte[] 257
      $n = 0
      while ($n -lt 257) { $k = $fs.Read($b, $n, 257 - $n); if ($k -le 0) { break }; $n += $k }
    } finally { $fs.Dispose() }
    if ($n -gt 256) { return $null }
    return [System.Text.Encoding]::ASCII.GetString($b, 0, $n).Trim()
  } catch { return $null }
}
# Ergebnis im Arbeitsordner je Versuch als Letztes atomar veroeffentlichen: erst .teil, dann umbenennen
function Publish-WorkResult([string]$text) {
  $final = Join-Path $Work ('Update-' + $AttemptId + '.log')
  $tmp = $final + '.teil'
  Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
  $text | Out-File -LiteralPath $tmp -Encoding utf8 -ErrorAction Stop
  Move-Item -LiteralPath $tmp -Destination $final -Force -ErrorAction Stop
}
# Ergebnis dieses Versuchs selbst anzeigen (fuer wiederhergestellte Fassungen ohne Versuchskennung): hoechstens 16 KB
# aus der eigenen Ergebnisdatei, ohne die gemeinsame Update.log anzufassen
function Show-Result {
  $text = $null
  try {
    $fs = [System.IO.File]::Open($Log, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
    try {
      $b = New-Object byte[] 16385
      $n = 0
      while ($n -lt 16385) { $k = $fs.Read($b, $n, 16385 - $n); if ($k -le 0) { break }; $n += $k }
    } finally { $fs.Dispose() }
    if ($n -le 16384) { $text = (New-Object System.Text.UTF8Encoding($false)).GetString($b, 0, $n).TrimStart([char]0xFEFF).Trim() }
  } catch {}
  if (-not $text) { $text = 'OFFEN Ergebnis des Updates unbekannt.' }
  $icon = 'Warning'
  if ($text.StartsWith('OK ')) { $icon = 'Information' }
  foreach ($k in @('OK ', 'FEHLER ', 'ZURUECK ', 'OFFEN ')) { if ($text.StartsWith($k)) { $text = $text.Substring($k.Length); break } }
  try {
    Add-Type -AssemblyName System.Windows.Forms
    [void][System.Windows.Forms.MessageBox]::Show($text, 'Fensterpositionen', 'OK', $icon)
  } catch {}
}
# Neustart mit --nach-update und Versuchskennung. Nach einer Wiederherstellung ($LegacyFallback) kann die EXE aelter
# als 2.68 sein und kennt keine Kennung: Dann normal starten und das Ergebnis dieses Versuchs hier anzeigen. Die
# gemeinsame Update.log der aelteren Fassungen wird nicht mehr beschrieben (parallele Versuche ueberschreiben sich nicht).
function Start-Program([bool]$tray) {
  $modern = $true
  if ($LegacyFallback) { try { $modern = ([Version][System.Diagnostics.FileVersionInfo]::GetVersionInfo($Exe).FileVersion) -ge [Version]'2.68' } catch { $modern = $false } }
  if ($modern -and $AttemptId) {
    $a = @('--nach-update', $AttemptId)
    if ($tray) { $a += '/tray' }
    Start-Process -FilePath $Exe -ArgumentList $a
    return
  }
  if ($tray) { Start-Process -FilePath $Exe -ArgumentList @('/tray') } else { Start-Process -FilePath $Exe }
  Show-Result
}
$ErrorActionPreference = 'Stop'
# geschuetzten Arbeitsordner anlegen: Besitzer Administratoren, schreiben nur SYSTEM und Administratoren, lesen angemeldete Benutzer
function New-WorkFolder {
  $admins = New-Object System.Security.Principal.SecurityIdentifier('S-1-5-32-544')
  $system = New-Object System.Security.Principal.SecurityIdentifier('S-1-5-18')
  $users = New-Object System.Security.Principal.SecurityIdentifier('S-1-5-11')
  $root = [Environment]::GetFolderPath('CommonApplicationData')
  if ((Split-Path $Work -Parent) -ne $root -or (Split-Path $Work -Leaf) -notlike ('Fensterpositionen-Update-' + $TargetId + '-*')) { throw 'Unerwarteter Arbeitsordner.' }
  $inherit = [System.Security.AccessControl.InheritanceFlags]'ContainerInherit, ObjectInherit'
  $none = [System.Security.AccessControl.PropagationFlags]::None
  $sec = New-Object System.Security.AccessControl.DirectorySecurity
  $sec.SetAccessRuleProtection($true, $false)
  $sec.SetOwner($admins)
  foreach ($sid in @($admins, $system)) {
    $sec.AddAccessRule((New-Object System.Security.AccessControl.FileSystemAccessRule($sid, 'FullControl', $inherit, $none, 'Allow')))
  }
  $sec.AddAccessRule((New-Object System.Security.AccessControl.FileSystemAccessRule($users, 'ReadAndExecute', $inherit, $none, 'Allow')))
  if (Test-Path -LiteralPath $Work) { throw 'Der Arbeitsordner fuer das Update existiert bereits.' }
  [void][System.IO.Directory]::CreateDirectory($Work, $sec)
  $o = (Get-Acl -LiteralPath $Work).GetOwner([System.Security.Principal.SecurityIdentifier])
  if (-not ($o -eq $admins -or $o -eq $system)) { throw 'Der Arbeitsordner fuer das Update ist nicht geschuetzt.' }
}
$code = $null
try {
  # hoechstens 256 KB lesen; waehrend des Lesens darf niemand schreiben (FileShare.Read)
  $fs = [System.IO.File]::Open($ScriptFile, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
  try {
    if ($fs.Length -gt 262144) { throw 'Das Update-Skript ist zu gross.' }
    $b = New-Object byte[] ([int]$fs.Length)
    $n = 0
    while ($n -lt $b.Length) { $k = $fs.Read($b, $n, $b.Length - $n); if ($k -le 0) { break }; $n += $k }
    if ($n -ne $b.Length) { throw 'Das Update-Skript ist unvollstaendig.' }
  } finally { $fs.Dispose() }
  $sha = [System.Security.Cryptography.SHA256]::Create()
  $h = [System.BitConverter]::ToString($sha.ComputeHash($b)).Replace('-', '')
  $sha.Dispose()
  if ($h -cne $ScriptHash) { throw 'Das Update-Skript wurde veraendert.' }
  $code = (New-Object System.Text.UTF8Encoding($false, $true)).GetString($b)
} catch {
  # eindeutiger Status: Skript nicht geladen, nichts veraendert (FEHLER = bisherige Version darf wieder starten)
  $msg = 'FEHLER Update-Skript nicht geladen, nichts veraendert: ' + $_.Exception.Message
  if ($Elevated) {
    # Ergebnis nur in den eigenen, geschuetzten Arbeitsordner; den Neustart macht der nicht erhoehte Helfer
    try { New-WorkFolder; Publish-WorkResult $msg } catch {}
  } else {
    try { $msg | Out-File -LiteralPath $Log -Encoding utf8 } catch {}
    $deadline = (Get-Date).AddSeconds(60)
    while ((Test-OldInstance) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 250 }
    # nach der Frist erneut pruefen: laeuft die alte Instanz noch, nicht starten (der Start wuerde ohnehin abgefangen)
    if (Test-OldInstance) {
      try { ($msg + ' Fensterpositionen wurde nicht neu gestartet, weil die alte Instanz noch laeuft.') | Out-File -LiteralPath $Log -Encoding utf8 } catch {}
    }
    elseif ($Tray) { Start-Program $true }
    else { Start-Program $false }
  }
  exit 1
}
. ([scriptblock]::Create($code))
";

        private const string InstallScript = @"
# Regex auf fremde Daten (Datei, Journal, Manifest, Ordnernamen) nur mit Zeitlimit 250 ms; Zeitueberschreitung =
# nicht eindeutig pruefbar, Abbruch (Globale Richtlinien, Regex-Pruefungen fremder Daten)
function Rx([string]$s, [string]$p) {
  try { return [System.Text.RegularExpressions.Regex]::Match($s, $p, [System.Text.RegularExpressions.RegexOptions]::None, [TimeSpan]::FromMilliseconds(250)) }
  catch [System.Text.RegularExpressions.RegexMatchTimeoutException] { throw 'Nicht eindeutig pruefbar (Zeitlimit bei der Pruefung).' }
}
$ErrorActionPreference = 'Stop'
# Jeder Pfadteil von der Wurzel an, ohne einer Umleitung zu folgen (wie Store.SafeToTouch, ab 2.93, Befunde P3 vom
# 22.12.2026; vor der erhoehten Bereinigung und der zweiten Suche nach offenen Wiederherstellungen):
# 'ok' = lokal und vorhanden, 'missing' = fehlt; Netzwerk, unbekanntes Laufwerk oder Reparse Point = Abbruch.
function Get-LocalState([string]$p) {
  $full = [System.IO.Path]::GetFullPath($p)
  $root = [System.IO.Path]::GetPathRoot($full)
  if ($full.StartsWith('\\') -or -not $root -or $root.Length -ne 3 -or $root[1] -ne ':') { throw ('Kein lokaler Pfad: ' + $full) }
  $type = (New-Object System.IO.DriveInfo($root.Substring(0, 1))).DriveType
  if ($type -eq [System.IO.DriveType]::Network -or $type -eq [System.IO.DriveType]::Unknown -or $type -eq [System.IO.DriveType]::NoRootDirectory) { throw ('Kein lokales Laufwerk: ' + $full) }
  $current = $root
  foreach ($part in $full.Substring($root.Length).Split([char[]]@([char]92), [System.StringSplitOptions]::RemoveEmptyEntries)) {
    $current = [System.IO.Path]::Combine($current, $part)
    try { $attr = [System.IO.File]::GetAttributes($current) }
    catch [System.IO.FileNotFoundException] { return 'missing' }
    catch [System.IO.DirectoryNotFoundException] { return 'missing' }
    if ($attr -band [System.IO.FileAttributes]::ReparsePoint) { throw ('Unerwartete Umleitung: ' + $current) }
  }
  return 'ok'
}
# Dateien begrenzt lesen bzw. kopieren; waehrenddessen darf niemand schreiben (FileShare.Read). Bei Ueberschreitung Abbruch, Teilkopie weg.
function Read-Limited([string]$path, [long]$max) {
  $fs = [System.IO.File]::Open($path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
  try {
    if ($fs.Length -gt $max) { throw ('Die Datei ist zu gross: ' + $path) }
    $buf = New-Object byte[] ([int]$fs.Length)
    $n = 0
    while ($n -lt $buf.Length) { $k = $fs.Read($buf, $n, $buf.Length - $n); if ($k -le 0) { break }; $n += $k }
    if ($n -ne $buf.Length) { throw ('Die Datei ist unvollstaendig: ' + $path) }
    return ,$buf
  } finally { $fs.Dispose() }
}
function Copy-Limited([string]$src, [string]$dst, [long]$max) {
  $in = [System.IO.File]::Open($src, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
  $out = $null
  try {
    if ($in.Length -gt $max) { throw ('Die Datei ist zu gross: ' + $src) }
    $out = [System.IO.File]::Open($dst, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
    $buf = New-Object byte[] 65536
    $total = 0
    while (($k = $in.Read($buf, 0, $buf.Length)) -gt 0) {
      $total += $k
      if ($total -gt $max) { throw ('Die Datei ist zu gross: ' + $src) }
      $out.Write($buf, 0, $k)
    }
    $out.Dispose()
    $out = $null
  } catch {
    if ($out) { $out.Dispose(); $out = $null; Remove-Item -LiteralPath $dst -Force -ErrorAction SilentlyContinue }
    throw
  } finally {
    if ($out) { $out.Dispose() }
    $in.Dispose()
  }
}
# ZIP hoechstens so gross wie heruntergeladen und nie ueber 64 MB
$zipMax = [Math]::Min([long]$ZipSize, [long]67108864)
$target = Split-Path $Exe -Parent
$workReady = -not $Elevated
$result = $null
$lock = $null
$haveLock = $false
$noRestart = $false
$archive = $null
$zipStream = $null
try {
  # nur ein Update zur Zeit (Sperre bis zum Ende dieses Skripts)
  $lock = New-Object System.Threading.Mutex($false, $LockName)
  try { $haveLock = $lock.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $haveLock = $true }
  if (-not $haveLock) { throw 'Ein anderes Update laeuft gerade.' }
  # tatsaechliches Token pruefen: erhoeht nur, wenn das Programm es so gestartet hat (geschuetzter Arbeitsordner)
  $isAdmin = (New-Object System.Security.Principal.WindowsPrincipal([System.Security.Principal.WindowsIdentity]::GetCurrent())).IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)
  if ($isAdmin -and -not $Elevated) { throw 'Das Update laeuft unerwartet mit Administratorrechten.' }
  # erst nach bestaetigtem Ende der alten Instanz Dateien aendern
  $deadline = (Get-Date).AddSeconds(60)
  while (Test-OldInstance) {
    if ((Get-Date) -gt $deadline) { throw 'Fensterpositionen wurde nicht beendet.' }
    Start-Sleep -Milliseconds 250
  }
  Start-Sleep -Milliseconds 500
  # erhoeht: nur mit ausdruecklicher Freigabe fuer genau diesen Versuch. Fensterpositionen erteilt sie erst, wenn der
  # Neustarthelfer bereit ist und die Startbestaetigung geschrieben wurde; ohne Freigabe nichts veraendern.
  if ($Elevated) {
    $released = $false
    $released = ((Read-Small $ReleaseFile) -ceq $ReleaseId)
    if (-not $released) { throw 'Das Update wurde nicht freigegeben.' }
  }
  if ($Elevated) {
    $admins = New-Object System.Security.Principal.SecurityIdentifier('S-1-5-32-544')
    $system = New-Object System.Security.Principal.SecurityIdentifier('S-1-5-18')
    $root = [Environment]::GetFolderPath('CommonApplicationData')
    if ((Split-Path $Work -Parent) -ne $root -or (Split-Path $Work -Leaf) -notlike ('Fensterpositionen-Update-' + $TargetId + '-*')) { throw 'Unerwarteter Arbeitsordner.' }
    # alte Arbeitsordner frueherer Updates entfernen: nur eigene (Besitzer Administratoren), keine Verknuepfungen,
    # und nur nachweislich inaktive: gleiches Ziel (diese Sperre halten wir) oder anderes Ziel ohne gehaltene Sperre
    # und mindestens eine Stunde unveraendert; Ordner ohne Zielkennung (aeltere Versionen) nur nach einer Stunde
    # Basisordner vor dem Auflisten komponentenweise pruefen (ab 2.93, Befund P3 vom 22.12.2026); Umleitung = Abbruch
    if ((Get-LocalState $root) -ne 'ok') { throw ('Arbeitsordner-Basis fehlt: ' + $root) }
    Get-ChildItem -LiteralPath $root -Directory -Filter 'Fensterpositionen-Update-*' -Force -ErrorAction SilentlyContinue | ForEach-Object {
      try {
        if (-not ($_.Attributes -band [System.IO.FileAttributes]::ReparsePoint)) {
          $o = (Get-Acl -LiteralPath $_.FullName).GetOwner([System.Security.Principal.SecurityIdentifier])
          if ($o -eq $admins -or $o -eq $system) {
            $inactive = $false
            $dm = Rx $_.Name '^Fensterpositionen-Update-([0-9A-F]{24})-[0-9a-f]{32}$'
            if ($dm.Success) {
              if ($dm.Groups[1].Value -ceq $TargetId) { $inactive = $true }
              else {
                $held = $true
                try { $other = $null; $held = [System.Threading.Mutex]::TryOpenExisting('Global\Fensterpositionen-Update-' + $dm.Groups[1].Value, [ref]$other); if ($other) { $other.Dispose() } } catch { $held = $true }
                $inactive = (-not $held) -and ($_.LastWriteTimeUtc -lt [DateTime]::UtcNow.AddHours(-1))
              }
            } else {
              $inactive = $_.LastWriteTimeUtc -lt [DateTime]::UtcNow.AddHours(-1)
            }
            if (Test-Path -LiteralPath (Join-Path $_.FullName 'Wiederherstellung-offen')) { $inactive = $false }
            if ($inactive) { [System.IO.Directory]::Delete($_.FullName, $true) }
          }
        }
      } catch {}
    }
    # Arbeitsordner gleich mit Rechten anlegen (New-WorkFolder steht im Lader)
    New-WorkFolder
    $workReady = $true
    $zipWork = Join-Path $Work 'Update.zip'
    $manifestWork = Join-Path $Work 'Update.manifest'
    Copy-Limited $Zip $zipWork $zipMax
    Copy-Limited $Manifest $manifestWork 8192
  } else {
    $zipWork = $Zip
    $manifestWork = $Manifest
  }
  # Signatur des Manifests selbst pruefen (eigene Herausgeberpruefung, an der Kopie, die verwendet wird)
  $bytes = Read-Limited $manifestWork 8192
  $marker = [System.Text.Encoding]::ASCII.GetBytes([string][char]10 + 'Signatur=')
  $at = -1
  for ($i = 0; $i -le $bytes.Length - $marker.Length -and $at -lt 0; $i++) {
    $j = 0
    while ($j -lt $marker.Length -and $bytes[$i + $j] -eq $marker[$j]) { $j++ }
    if ($j -eq $marker.Length) { $at = $i }
  }
  if ($at -lt 0) { throw 'Im Manifest fehlt die Signatur.' }
  $signed = New-Object byte[] ($at + 1)
  [System.Array]::Copy($bytes, $signed, $at + 1)
  $sig = [System.Convert]::FromBase64String([System.Text.Encoding]::ASCII.GetString($bytes, $at + $marker.Length, $bytes.Length - $at - $marker.Length).Trim())
  $lines = (New-Object System.Text.UTF8Encoding($false, $true)).GetString($signed).Split([char]10)
  $names = @('Programm', 'Version', 'Datei', 'SHA256', 'Schluessel', 'Erstellt')
  if ($lines.Count -ne 7 -or $lines[6] -ne '') { throw 'Das Manifest hat nicht den erwarteten Aufbau.' }
  $mv = @{}
  for ($i = 0; $i -lt 6; $i++) {
    $p = $names[$i] + '='
    if (-not $lines[$i].StartsWith($p, [System.StringComparison]::Ordinal)) { throw ('Im Manifest fehlt ' + $names[$i] + '.') }
    $mv[$names[$i]] = $lines[$i].Substring($p.Length)
  }
  if ($mv['Schluessel'] -ceq 'Haupt') { $keyXml = $MainKey }
  elseif ($mv['Schluessel'] -ceq 'Reserve') { $keyXml = $ReserveKey }
  else { throw 'Unbekannter Schluessel im Manifest.' }
  $csp = New-Object System.Security.Cryptography.CspParameters -ArgumentList 24
  $rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider -ArgumentList $csp
  $rsa.PersistKeyInCsp = $false
  $rsa.FromXmlString($keyXml)
  $valid = $rsa.VerifyData($signed, 'SHA256', $sig)
  $rsa.Clear()
  if (-not $valid) { throw 'Die Signatur des Updates ist ungueltig.' }
  if ($mv['Programm'] -cne 'Fensterpositionen wiederherstellen' -or $mv['Version'] -cne $Version -or $mv['Datei'] -cne $AssetName) { throw 'Das Manifest passt nicht zu diesem Update.' }
  if (-not (Rx $mv['SHA256'] '^[0-9a-f]{64}$').Success) { throw 'Die Pruefsumme im Manifest ist ungueltig.' }
  $expected = $mv['SHA256'].ToUpperInvariant()
  if ($expected -ne $Sha256) { throw 'Die Pruefsumme im Manifest weicht von der Pruefung im Programm ab.' }
  # ZIP einmal oeffnen (waehrenddessen darf niemand schreiben oder loeschen), Pruefsumme ueber genau diesen Stream
  # berechnen und denselben Stream entpacken; er bleibt bis nach dem Austausch offen
  $zipStream = [System.IO.File]::Open($zipWork, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
  if ($zipStream.Length -gt $zipMax) { throw 'Das Update ist zu gross.' }
  $sha = [System.Security.Cryptography.SHA256]::Create()
  $hash = [System.BitConverter]::ToString($sha.ComputeHash($zipStream)).Replace('-', '')
  $sha.Dispose()
  if ($hash -ne $expected) { throw ('Die Pruefsumme des Updates stimmt nicht (erwartet ' + $expected + ', erhalten ' + $hash + ').') }
  $zipStream.Position = 0
  Add-Type -AssemblyName System.IO.Compression
  $archive = New-Object System.IO.Compression.ZipArchive($zipStream, [System.IO.Compression.ZipArchiveMode]::Read, $true)
  # nur bekannte Eintraege (feste Namen im Stammordner), je Datei begrenzt; geschrieben wird direkt aus dem Archiv ins Ziel
  function Find-Entry([string]$name, [long]$max) {
    $hits = @($archive.Entries | Where-Object { $_.FullName -eq $name })
    if ($hits.Count -gt 1) { throw ('Im ZIP steht ' + $name + ' mehrfach.') }
    if ($hits.Count -eq 0) { return $null }
    if ($hits[0].Length -gt $max) { throw ('Im ZIP ist ' + $name + ' zu gross.') }
    return $hits[0]
  }
  # erst vollstaendig in eine Hilfsdatei im Zielordner schreiben, auf den Datentraeger bringen und pruefen,
  # dann das Ziel in einem Schritt ersetzen (File.Replace bzw. File.Move): Das Ziel ist nie halb geschrieben
  function Write-Entry($entry, [string]$dst, [string]$tmp, [long]$max) {
    try {
      $in = $entry.Open()
      try {
        $out = [System.IO.File]::Open($tmp, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
        try {
          $buf = New-Object byte[] 65536
          $total = 0
          while (($k = $in.Read($buf, 0, $buf.Length)) -gt 0) {
            $total += $k
            if ($total -gt $max) { throw ('Im ZIP ist ' + $entry.FullName + ' zu gross.') }
            $out.Write($buf, 0, $k)
          }
          $out.Flush($true)
        } finally { $out.Dispose() }
      } finally { $in.Dispose() }
      if ($total -ne $entry.Length) { throw ('Im ZIP ist ' + $entry.FullName + ' unvollstaendig.') }
      if (Test-Path -LiteralPath $dst) { [System.IO.File]::Replace($tmp, $dst, [NullString]::Value) }
      else { [System.IO.File]::Move($tmp, $dst) }
    } catch {
      Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
      throw
    }
  }
  # Ruecksicherung ebenso: Sicherung erst vollstaendig in eine Hilfsdatei im Zielordner, dann das Ziel in einem Schritt ersetzen
  function Restore-File([string]$src, [string]$dst) {
    $tmp = Join-Path (Split-Path $dst -Parent) ('.' + (Split-Path $dst -Leaf) + '.zurueck-' + [Guid]::NewGuid().ToString('N'))
    try {
      $in = [System.IO.File]::Open($src, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
      try {
        $out = [System.IO.File]::Open($tmp, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
        try { $in.CopyTo($out); $out.Flush($true) } finally { $out.Dispose() }
        if ((Get-Item -LiteralPath $tmp).Length -ne $in.Length) { throw ('Ruecksicherung von ' + $dst + ' unvollstaendig.') }
      } finally { $in.Dispose() }
      # [NullString]::Value statt $null: PowerShell macht aus $null sonst einen leeren Text (ungueltiger Pfad)
      if (Test-Path -LiteralPath $dst) { [System.IO.File]::Replace($tmp, $dst, [NullString]::Value) }
      else { [System.IO.File]::Move($tmp, $dst) }
    } catch {
      Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
      throw
    }
  }
  $exeEntry = Find-Entry $ExeName 33554432
  if (-not $exeEntry) { throw ('Im ZIP fehlt ' + $ExeName) }
  $pairs = @(,@($exeEntry, $Exe, 33554432))
  $manualEntry = Find-Entry $ManualName 1048576
  if ($manualEntry) { $pairs += ,@($manualEntry, (Join-Path $target $ManualName), 1048576) }
  $manualEnEntry = Find-Entry $ManualEnName 1048576
  if ($manualEnEntry) { $pairs += ,@($manualEnEntry, (Join-Path $target $ManualEnName), 1048576) }
  # unter der Sperre erneut nach offenen Wiederherstellungen fuer dieses Ziel suchen (ein anderer Versuch kann seit
  # der Vorpruefung im Programm abgebrochen sein); Treffer oder fehlgeschlagene Pruefung = nichts austauschen
  $open = $null
  try {
    $roots = @(@($TempRoot, ($TargetId + '-*')), @([Environment]::GetFolderPath('CommonApplicationData'), ('Fensterpositionen-Update-' + $TargetId + '-*')))
    foreach ($r in $roots) {
      # Basisordner vor dem Auflisten, jeden Arbeitsordner vor der Merkerdatei pruefen; eine Umleitung bricht ab.
      if ((Get-LocalState $r[0]) -eq 'ok') {
        foreach ($d in @(Get-ChildItem -LiteralPath $r[0] -Directory -Filter $r[1] -Force -ErrorAction Stop)) {
          if ($d.FullName -eq $Work) { continue }
          if ((Get-LocalState $d.FullName) -ne 'ok') { continue }
          if (Test-Path -LiteralPath (Join-Path $d.FullName 'Wiederherstellung-offen')) { $open = $d.FullName }
        }
      }
    }
  } catch { throw ('Offene Wiederherstellungen konnten nicht geprueft werden: ' + $_.Exception.Message) }
  if ($open) { throw ('Eine fruehere Wiederherstellung ist noch offen (' + $open + ').') }
  # Wiederherstellungsdaten dauerhaft schreiben (WriteThrough + Flush auf den Datentraeger), bevor die zugehoerige
  # Programmdatei ausgetauscht wird: Nach einem Stromausfall darf das Journal nie hinter dem Dateistand zurueckliegen.
  function Write-Durable([string]$path, [string[]]$lines, [bool]$append) {
    if ($append) { $mode = [System.IO.FileMode]::Append } else { $mode = [System.IO.FileMode]::CreateNew }
    $fs = New-Object System.IO.FileStream($path, $mode, [System.IO.FileAccess]::Write, [System.IO.FileShare]::Read, 4096, [System.IO.FileOptions]::WriteThrough)
    try {
      $nl = [string][char]13 + [char]10
      $bytes = (New-Object System.Text.UTF8Encoding($false)).GetBytes(($lines -join $nl) + $nl)
      $fs.Write($bytes, 0, $bytes.Length)
      $fs.Flush($true)
    } finally { $fs.Dispose() }
  }
  function Copy-Durable([string]$src, [string]$dst) {
    $in = [System.IO.File]::Open($src, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
    try {
      $out = New-Object System.IO.FileStream($dst, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None, 81920, [System.IO.FileOptions]::WriteThrough)
      try { $in.CopyTo($out); $out.Flush($true) } finally { $out.Dispose() }
      if ((Get-Item -LiteralPath $dst).Length -ne $in.Length) { throw ('Sicherung von ' + $src + ' unvollstaendig.') }
    } finally { $in.Dispose() }
  }
  # Rueckfallkopien im eigenen Arbeitsordner, nicht neben den Programmdateien
  $alt = Join-Path $Work 'Alt'
  New-Item -ItemType Directory -Path $alt -Force | Out-Null
  # Journal zuerst (Format 2: geplante Dateien, dann ""Bereit""), dann der Status: Ein Status ohne vollstaendiges Journal gilt als beschaedigt.
  # Wiederherstellungsjournal: vor jedem Austausch Zielpfad, Sicherungsdatei und ob das Ziel vorher existierte
  $journal = Join-Path $Work 'Wiederherstellung.txt'
  $plan = @()
  $k = 0
  foreach ($p in $pairs) { $k++; $plan += ('Geplant ' + $k + ': Ziel: ' + $p[1]) }
  $journalHead = @((('Fensterpositionen-Update ' + $Version + ' - Wiederherstellungsjournal'), 'Journalformat 2',
    'Jede Zeile ""Vorher"" gilt als moeglicherweise ueberschrieben, auch ohne folgende Zeile ""Ersetzt"" (Abbruch waehrend des Kopierens).',
    'Wiederherstellen fuer jede Zeile ""Vorher"": bei ""Sicherung"" die Sicherungsdatei auf das Ziel zurueckkopieren (sie ist vollstaendig), bei ""Neu"" die Zieldatei loeschen, falls vorhanden.',
    '""Ersetzt n"" bestaetigt nur, dass der Austausch dieser Datei abgeschlossen wurde. Eine uebrig gebliebene ""Hilfsdatei"" kann geloescht werden.',
    '') + $plan + @('Bereit'))
  Write-Durable $journal $journalHead $false
  # Status vor dem ersten Ueberschreiben dauerhaft anlegen: bricht der Austausch ab (auch hart beendet), bleibt der
  # Arbeitsordner geschuetzt und neue Updates gesperrt. Laesst er sich nicht schreiben, wird nichts ausgetauscht.
  $pending = Join-Path $Work 'Wiederherstellung-offen'
  Write-Durable $pending @('Journalformat 2', $alt) $false
  if (-not (Test-Path -LiteralPath $pending)) { throw 'Statusdatei konnte nicht angelegt werden.' }
  $done = @()
  $i = 0
  try {
    foreach ($p in $pairs) {
      $i++
      $bak = Join-Path $alt ([string]$i)
      $tmp = Join-Path (Split-Path $p[1] -Parent) ('.' + (Split-Path $p[1] -Leaf) + '.update-' + [Guid]::NewGuid().ToString('N'))
      $had = Test-Path -LiteralPath $p[1]
      if ($had) {
        # erst vollstaendig unter Hilfsnamen kopieren, dann umbenennen: vorhandene Sicherungsdatei = vollstaendig
        Remove-Item -LiteralPath ($bak + '.teil') -Force -ErrorAction SilentlyContinue
        Copy-Durable $p[1] ($bak + '.teil')
        Move-Item -LiteralPath ($bak + '.teil') -Destination $bak -Force
        $bakHash = (Get-FileHash -LiteralPath $bak -Algorithm SHA256).Hash
        $line = 'Vorher ' + $i + ': Sicherung | Ziel: ' + $p[1] + ' | Sicherungsdatei: ' + $bak + ' | SHA256: ' + $bakHash + ' | Hilfsdatei: ' + $tmp
      } else {
        $line = 'Vorher ' + $i + ': Neu | Ziel: ' + $p[1] + ' | Hilfsdatei: ' + $tmp
      }
      Write-Durable $journal @($line) $true
      $done += ,@($p[1], $bak, $had)
      Write-Entry $p[0] $p[1] $tmp $p[2]
      Write-Durable $journal @('Ersetzt ' + $i) $true
    }
  } catch {
    # jede Datei einzeln zuruecksetzen, Fehler sammeln; bei unvollstaendiger Ruecksicherung Sicherung behalten und nicht neu starten
    $err = $_.Exception.Message
    $failed = @()
    foreach ($d in $done) {
      try {
        if ($d[2]) { Restore-File $d[1] $d[0] }
        else { Remove-Item -LiteralPath $d[0] -Force -ErrorAction Stop }
      } catch { $failed += $d[0] }
    }
    if ($failed.Count -gt 0) {
      # Status bleibt stehen: Arbeitsordner wird nie automatisch bereinigt, neue Updates sind gesperrt
      $noRestart = $true
      throw ('Ruecksicherung unvollstaendig (' + ($failed -join ', ') + '). Die alten Dateien liegen in ' + $alt + ', die Zuordnung steht in ' + $journal + '. Fehler: ' + $err)
    }
    # Ruecksicherung vollstaendig bestaetigt: Status entfernen; klappt das nicht, sicherheitshalber nicht neu starten
    try { if (Test-Path -LiteralPath $pending) { Remove-Item -LiteralPath $pending -Force -ErrorAction Stop } } catch { $noRestart = $true }
    throw
  }
  # Installation vollstaendig: erst Status entfernen, dann die Rueckfallkopien
  try { Remove-Item -LiteralPath $pending -Force -ErrorAction Stop }
  catch { $noRestart = $true; throw ('Update installiert, aber der Status in ' + $Work + ' konnte nicht entfernt werden.') }
  Remove-Item -LiteralPath $alt -Recurse -Force -ErrorAction SilentlyContinue
  $archive.Dispose()
  $zipStream.Dispose()
  Remove-Item -LiteralPath $zipWork -Force -ErrorAction SilentlyContinue
  if ($Elevated) { Remove-Item -LiteralPath $manifestWork -Force -ErrorAction SilentlyContinue }
  $result = 'OK ' + $Version
} catch {
  if ($archive) { try { $archive.Dispose() } catch {} }
  if ($zipStream) { try { $zipStream.Dispose() } catch {} }
  # Abschlussstatus: FEHLER = nichts veraendert bzw. vollstaendig zurueckgesetzt (Neustart erlaubt),
  # OFFEN = Ruecksicherung unvollstaendig (kein Neustart, Sicherung bleibt)
  if ($noRestart) { $result = 'OFFEN ' + $_.Exception.Message } else { $result = 'FEHLER ' + $_.Exception.Message }
}
if ($Elevated) {
  # Ergebnis nur in den eigenen, geschuetzten Arbeitsordner schreiben; Neustart macht der nicht erhoehte Prozess
  if ($workReady) { try { Publish-WorkResult $result } catch {} }
} else {
  try { $result | Out-File -LiteralPath $Log -Encoding utf8 } catch { $noRestart = $true }
  if (-not $noRestart) { Remove-Item -LiteralPath $Work -Recurse -Force -ErrorAction SilentlyContinue }
}
if ($haveLock) { try { $lock.ReleaseMutex() } catch {} }
if (-not $Elevated -and -not $noRestart) {
  # nur starten, wenn die alte Instanz beendet ist (z. B. nicht nach Ablauf der Wartefrist)
  if (Test-OldInstance) {
    try { ($result + ' Fensterpositionen wurde nicht neu gestartet, weil die alte Instanz noch laeuft.') | Out-File -LiteralPath $Log -Encoding utf8 } catch {}
  }
  elseif ($Tray) { Start-Program $true }
  else { Start-Program $false }
}
";

        private const string RepairLoader = @"
# alte Instanz an Prozess-ID und Startzeit erkennen (eine wiederverwendete Prozess-ID gilt nicht als alte Instanz)
# Startzeit ueber OpenProcess 0x1000 und GetProcessTimes (ab 2.82): Process.StartTime scheitert bei Prozessen mit
# Administratorrechten; unlesbar gilt weiter als alte Instanz (vorsichtig).
# Mit Administratorrechten: Startzeit direkt lesen (dort lesbar). Add-Type mit Quelltext uebersetzt ueber Dateien im
# Temp-Ordner des Benutzers, die jedes seiner Programme austauschen koennte (Regel vom 22.12.2026, ab 2.94). Massgeblich
# ist das tatsaechliche Token; nicht pruefbar = wie mit Administratorrechten.
function Test-AdminToken {
  if ($script:adminToken -eq $null) {
    try { $script:adminToken = (New-Object System.Security.Principal.WindowsPrincipal([System.Security.Principal.WindowsIdentity]::GetCurrent())).IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator) }
    catch { $script:adminToken = $true }
  }
  return $script:adminToken
}
function Get-PidStartTicks([int]$id) {
  if (Test-AdminToken) { try { return (Get-Process -Id $id -ErrorAction Stop).StartTime.ToUniversalTime().Ticks } catch { return $null } }
  try {
    if (-not $script:pidTimes) {
      $s = '[DllImport(""kernel32.dll"")] public static extern IntPtr OpenProcess(int a, bool i, int p); [DllImport(""kernel32.dll"")] public static extern bool CloseHandle(IntPtr h); [DllImport(""kernel32.dll"")] public static extern bool GetProcessTimes(IntPtr h, out long c, out long e, out long k, out long u);'
      $script:pidTimes = Add-Type -MemberDefinition $s -Name 'Startzeit' -Namespace 'FensterpositionenAlt' -PassThru
    }
    $h = $script:pidTimes::OpenProcess(0x1000, $false, $id)
    if ($h -eq [IntPtr]::Zero) { return $null }
    try {
      $c = 0L; $e = 0L; $k = 0L; $u = 0L
      if ($script:pidTimes::GetProcessTimes($h, [ref]$c, [ref]$e, [ref]$k, [ref]$u) -and $c -gt 0) { return [DateTime]::FromFileTimeUtc($c).Ticks }
      return $null
    } finally { [void]$script:pidTimes::CloseHandle($h) }
  } catch { return $null }
}
function Test-OldInstance {
  $p = Get-Process -Id $ProcessId -ErrorAction SilentlyContinue
  if (-not $p) { return $false }
  if ($ProcessStart -gt 0) { $t = Get-PidStartTicks $ProcessId; if ($t -eq $null) { return $true }; return ($t -eq $ProcessStart) }
  return $true
}
# Steuerdatei aus dem Temp-Ordner (Startdatei, Bestaetigung, Freigabe): einmal oeffnen und aus demselben Stream
# hoechstens 257 Bytes lesen; mehr als 256 Bytes oder nicht lesbar = ungueltig ($null)
function Read-Small([string]$p) {
  try {
    $fs = [System.IO.File]::Open($p, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
    try {
      $b = New-Object byte[] 257
      $n = 0
      while ($n -lt 257) { $k = $fs.Read($b, $n, 257 - $n); if ($k -le 0) { break }; $n += $k }
    } finally { $fs.Dispose() }
    if ($n -gt 256) { return $null }
    return [System.Text.Encoding]::ASCII.GetString($b, 0, $n).Trim()
  } catch { return $null }
}
# Ergebnis im Arbeitsordner je Versuch als Letztes atomar veroeffentlichen: erst .teil, dann umbenennen
function Publish-WorkResult([string]$text) {
  $final = Join-Path $Work ('Update-' + $AttemptId + '.log')
  $tmp = $final + '.teil'
  Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
  $text | Out-File -LiteralPath $tmp -Encoding utf8 -ErrorAction Stop
  Move-Item -LiteralPath $tmp -Destination $final -Force -ErrorAction Stop
}
# Ergebnis dieses Versuchs selbst anzeigen (fuer wiederhergestellte Fassungen ohne Versuchskennung): hoechstens 16 KB
# aus der eigenen Ergebnisdatei, ohne die gemeinsame Update.log anzufassen
function Show-Result {
  $text = $null
  try {
    $fs = [System.IO.File]::Open($Log, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
    try {
      $b = New-Object byte[] 16385
      $n = 0
      while ($n -lt 16385) { $k = $fs.Read($b, $n, 16385 - $n); if ($k -le 0) { break }; $n += $k }
    } finally { $fs.Dispose() }
    if ($n -le 16384) { $text = (New-Object System.Text.UTF8Encoding($false)).GetString($b, 0, $n).TrimStart([char]0xFEFF).Trim() }
  } catch {}
  if (-not $text) { $text = 'OFFEN Ergebnis des Updates unbekannt.' }
  $icon = 'Warning'
  if ($text.StartsWith('OK ')) { $icon = 'Information' }
  foreach ($k in @('OK ', 'FEHLER ', 'ZURUECK ', 'OFFEN ')) { if ($text.StartsWith($k)) { $text = $text.Substring($k.Length); break } }
  try {
    Add-Type -AssemblyName System.Windows.Forms
    [void][System.Windows.Forms.MessageBox]::Show($text, 'Fensterpositionen', 'OK', $icon)
  } catch {}
}
# Neustart mit --nach-update und Versuchskennung. Nach einer Wiederherstellung ($LegacyFallback) kann die EXE aelter
# als 2.68 sein und kennt keine Kennung: Dann normal starten und das Ergebnis dieses Versuchs hier anzeigen. Die
# gemeinsame Update.log der aelteren Fassungen wird nicht mehr beschrieben (parallele Versuche ueberschreiben sich nicht).
function Start-Program([bool]$tray) {
  $modern = $true
  if ($LegacyFallback) { try { $modern = ([Version][System.Diagnostics.FileVersionInfo]::GetVersionInfo($Exe).FileVersion) -ge [Version]'2.68' } catch { $modern = $false } }
  if ($modern -and $AttemptId) {
    $a = @('--nach-update', $AttemptId)
    if ($tray) { $a += '/tray' }
    Start-Process -FilePath $Exe -ArgumentList $a
    return
  }
  if ($tray) { Start-Process -FilePath $Exe -ArgumentList @('/tray') } else { Start-Process -FilePath $Exe }
  Show-Result
}
$code = $null
try {
  # hoechstens 256 KB lesen; waehrend des Lesens darf niemand schreiben (FileShare.Read)
  $fs = [System.IO.File]::Open($ScriptFile, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
  try {
    if ($fs.Length -gt 262144) { throw 'Das Reparatur-Skript ist zu gross.' }
    $b = New-Object byte[] ([int]$fs.Length)
    $n = 0
    while ($n -lt $b.Length) { $k = $fs.Read($b, $n, $b.Length - $n); if ($k -le 0) { break }; $n += $k }
    if ($n -ne $b.Length) { throw 'Das Reparatur-Skript ist unvollstaendig.' }
  } finally { $fs.Dispose() }
  $sha = [System.Security.Cryptography.SHA256]::Create()
  $h = [System.BitConverter]::ToString($sha.ComputeHash($b)).Replace('-', '')
  $sha.Dispose()
  if ($h -cne $ScriptHash) { throw 'Das Reparatur-Skript wurde veraendert.' }
  $code = (New-Object System.Text.UTF8Encoding($false, $true)).GetString($b)
} catch {
  # nichts veraendert. Erhoeht: ohne Ergebnisdatei beenden (Neustarthelfer: Ergebnis unbekannt, kein Neustart).
  # Ohne Adminrechte: FEHLER ins Protokoll und die bisherige Version wieder starten.
  if (-not $Elevated) {
    $msg = 'FEHLER Reparatur-Skript nicht geladen, nichts veraendert: ' + $_.Exception.Message
    try { $msg | Out-File -LiteralPath $Log -Encoding utf8 } catch {}
    $deadline = (Get-Date).AddSeconds(60)
    while ((Test-OldInstance) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 250 }
    if (-not (Test-OldInstance)) { Start-Program ([bool]$Tray) }
  }
  exit 1
}
. ([scriptblock]::Create($code))
";

        private const string RepairScript = @"
function Read-LimitedLines([string]$path, [int]$max) {
  $fs = [System.IO.File]::Open($path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
  try {
    $buf = New-Object byte[] ($max + 1); $n = 0
    while ($n -lt $buf.Length) { $k = $fs.Read($buf, $n, $buf.Length - $n); if ($k -le 0) { break }; $n += $k }
    if ($n -gt $max) { return $null }
  } finally { $fs.Dispose() }
  $text = (New-Object System.Text.UTF8Encoding($false)).GetString($buf, 0, $n)
  if ($text.Length -gt 0 -and $text[0] -eq [char]0xFEFF) { $text = $text.Substring(1) }
  $l = @($text -split '\r?\n')
  if ($l.Count -gt 0 -and $l[$l.Count - 1].Length -eq 0) { $l = @($l[0..($l.Count - 2)]) }
  return ,$l
}
# Regex auf fremde Daten (Datei, Journal, Manifest, Ordnernamen) nur mit Zeitlimit 250 ms; Zeitueberschreitung =
# nicht eindeutig pruefbar, Abbruch (Globale Richtlinien, Regex-Pruefungen fremder Daten)
function Rx([string]$s, [string]$p) {
  try { return [System.Text.RegularExpressions.Regex]::Match($s, $p, [System.Text.RegularExpressions.RegexOptions]::None, [TimeSpan]::FromMilliseconds(250)) }
  catch [System.Text.RegularExpressions.RegexMatchTimeoutException] { throw 'Nicht eindeutig pruefbar (Zeitlimit bei der Pruefung).' }
}
$ErrorActionPreference = 'Stop'
$result = $null
$noRestart = $false
$haveLock = $false
$lock = $null
$workTrusted = $false
$target = Split-Path $Exe -Parent
try {
  $deadline = (Get-Date).AddSeconds(60)
  while ((Test-OldInstance) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 250 }
  if (Test-OldInstance) { throw 'Fensterpositionen wurde nicht beendet.' }
  # im Projektordner (Erstellen.bat neben der EXE) nie etwas zuruecksetzen
  if (Test-Path -LiteralPath (Join-Path $target 'Erstellen.bat')) { throw 'Im Projektordner wird nichts zurueckgesetzt.' }
  # tatsaechliches Token pruefen: erhoeht nur, wenn das Programm es so gestartet hat
  $isAdmin = (New-Object System.Security.Principal.WindowsPrincipal([System.Security.Principal.WindowsIdentity]::GetCurrent())).IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)
  if ($isAdmin -and -not $Elevated) { throw 'Die Wiederherstellung laeuft unerwartet mit Administratorrechten.' }
  # erhoeht: nur mit ausdruecklicher Freigabe fuer genau diesen Versuch. Fensterpositionen erteilt sie erst, wenn der
  # Neustarthelfer bereit ist und die Startbestaetigung geschrieben wurde; ohne Freigabe nichts veraendern.
  if ($Elevated) {
    $released = $false
    $released = ((Read-Small $ReleaseFile) -ceq $ReleaseId)
    if (-not $released) { throw 'Die Wiederherstellung wurde nicht freigegeben.' }
  }
  # dieselbe Sperre wie das Update: nie zwei Wiederherstellungen oder Update und Wiederherstellung gleichzeitig
  $lock = New-Object System.Threading.Mutex($false, $LockName)
  try { $haveLock = $lock.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $haveLock = $true }
  if (-not $haveLock) { throw 'Ein anderes Update laeuft gerade.' }
  # unter der Sperre erneut pruefen: Eine andere Wiederherstellung kann inzwischen fertig sein
  if (-not (Test-Path -LiteralPath (Join-Path $Work 'Wiederherstellung-offen'))) { throw 'Es ist keine Wiederherstellung mehr offen.' }
  $item = Get-Item -LiteralPath $Work -Force
  if ($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) { throw 'Unerwarteter Arbeitsordner.' }
  if ($Elevated) {
    $admins = New-Object System.Security.Principal.SecurityIdentifier('S-1-5-32-544')
    $system = New-Object System.Security.Principal.SecurityIdentifier('S-1-5-18')
    $root = [Environment]::GetFolderPath('CommonApplicationData')
    if ((Split-Path $Work -Parent) -ne $root -or (Split-Path $Work -Leaf) -notlike ('Fensterpositionen-Update-' + $TargetId + '-*')) { throw 'Unerwarteter Arbeitsordner.' }
    $o = (Get-Acl -LiteralPath $Work).GetOwner([System.Security.Principal.SecurityIdentifier])
    if (-not ($o -eq $admins -or $o -eq $system)) { throw 'Der Arbeitsordner ist nicht geschuetzt.' }
  }
  # Erhoeht: Arbeitsordner, Journal, Ordner Alt und jede Sicherung muessen den Administratoren oder SYSTEM gehoeren,
  # duerfen keine Umleitung sein und duerfen fuer niemand anderen beschreibbar sein (wirksame ACL, ohne reine
  # Vererbungseintraege). Sonst koennte ein Prozess ohne Adminrechte untergeschobene Dateien zuruecksetzen lassen.
  $trusted = @('S-1-5-32-544', 'S-1-5-18', 'S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464')
  $writeMask = 0x2 -bor 0x4 -bor 0x10 -bor 0x40 -bor 0x100 -bor 0x10000 -bor 0x40000 -bor 0x80000 -bor 0x10000000 -bor 0x40000000
  function Assert-Protected([string]$p) {
    if (-not $Elevated) { return }
    $it = Get-Item -LiteralPath $p -Force
    if ($it.Attributes -band [System.IO.FileAttributes]::ReparsePoint) { throw ('Unerwartete Umleitung: ' + $p) }
    $acl = Get-Acl -LiteralPath $p
    if ($trusted -notcontains $acl.GetOwner([System.Security.Principal.SecurityIdentifier]).Value) { throw ('Nicht geschuetzt (Besitzer): ' + $p) }
    foreach ($rule in $acl.GetAccessRules($true, $true, [System.Security.Principal.SecurityIdentifier])) {
      if ($rule.AccessControlType -ne [System.Security.AccessControl.AccessControlType]::Allow) { continue }
      if ($rule.PropagationFlags -band [System.Security.AccessControl.PropagationFlags]::InheritOnly) { continue }
      if ($trusted -contains $rule.IdentityReference.Value) { continue }
      if (([int64]$rule.FileSystemRights -band $writeMask) -ne 0) { throw ('Nicht geschuetzt (Schreibrecht fuer ' + $rule.IdentityReference.Value + '): ' + $p) }
    }
  }
  Assert-Protected $Work
  function Restore-File([string]$src, [string]$dst) {
    $tmp = Join-Path (Split-Path $dst -Parent) ('.' + (Split-Path $dst -Leaf) + '.zurueck-' + [Guid]::NewGuid().ToString('N'))
    try {
      $in = [System.IO.File]::Open($src, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
      try {
        $out = [System.IO.File]::Open($tmp, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
        try { $in.CopyTo($out); $out.Flush($true) } finally { $out.Dispose() }
        if ((Get-Item -LiteralPath $tmp).Length -ne $in.Length) { throw ('Ruecksicherung von ' + $dst + ' unvollstaendig.') }
      } finally { $in.Dispose() }
      if (Test-Path -LiteralPath $dst) { [System.IO.File]::Replace($tmp, $dst, [NullString]::Value) }
      else { [System.IO.File]::Move($tmp, $dst) }
    } catch {
      Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
      throw
    }
  }
  $allowed = @($Exe, (Join-Path $target $ManualName), (Join-Path $target $ManualEnName))
  $journal = Join-Path $Work 'Wiederherstellung.txt'
  # Journal vollstaendig und streng pruefen, bevor irgendetwas zurueckgesetzt wird (dieselben Regeln wie im Programm,
  # ReadMarker/ReadJournal). Passt etwas nicht: Stand ungeklaert, Merker bleibt, kein Neustart (OFFEN).
  # Drei Formate: Format 2 (Merker ""Journalformat 2"" + Alt-Ordner; Formatzeile, ""Geplant 1..n"", ""Bereit"", Hash,
  # ""Ersetzt"" Pflicht), Format Vorstufe (in Fensterpositionen nie veroeffentlicht; Merker nur Alt-Ordner; ""Bereit"", Hash, ""Ersetzt"" optional), Format 2.67
  # (Merker nur Alt-Ordner; ohne ""Bereit"" und Hash). Unbekannter Merker oder fehlendes Journal: ungeklaert.
  $noRestart = $true
  $markerFile = Join-Path $Work 'Wiederherstellung-offen'
  Assert-Protected $markerFile
  # begrenzt lesen: ein Oeffnen, Grenze beim Lesen
  $mraw = Read-LimitedLines $markerFile 4096
  if ($mraw -eq $null) { throw 'Der Status ist zu gross.' }
  $altDir = Join-Path $Work 'Alt'
  $mlines = @($mraw | ForEach-Object { $_.Trim().TrimStart([char]0xFEFF) } | Where-Object { $_.Length -gt 0 })
  if ($mlines.Count -eq 2 -and $mlines[0] -ceq 'Journalformat 2' -and $mlines[1] -eq $altDir) { $format2 = $true }
  elseif ($mlines.Count -eq 1 -and $mlines[0] -eq $altDir) { $format2 = $false }
  else { throw 'Der Status ist nicht lesbar.' }
  $entries = @()
  $keywords = '^(Bereit$|Journalformat 2$|Geplant |Vorher |Ersetzt )'
  if (-not (Test-Path -LiteralPath $journal -PathType Leaf)) { throw 'Das Wiederherstellungsjournal fehlt.' }
  Assert-Protected $journal
  if (Test-Path -LiteralPath $altDir) { Assert-Protected $altDir }
  $workTrusted = $true
  $lines = Read-LimitedLines $journal 65536
  if ($lines -eq $null) { throw 'Das Wiederherstellungsjournal ist zu gross.' }
  if ($lines.Count -lt 2 -or -not $lines[0].StartsWith('Fensterpositionen-Update ') -or -not $lines[0].EndsWith(' - Wiederherstellungsjournal')) { throw 'Das Journal ist nicht lesbar.' }
  $format155 = (-not $format2) -and ($lines -ccontains 'Bereit')
  $withHash = $format2 -or $format155
  $planned = @()
  $i = 1
  if ($format2) {
    if ($lines[1] -cne 'Journalformat 2') { throw 'Das Journal ist nicht lesbar.' }
    $i = 2
  }
  if ($format2) { $first = 'Geplant ' } elseif ($format155) { $first = 'Bereit' } else { $first = 'Vorher ' }
  while ($i -lt $lines.Count -and -not $lines[$i].StartsWith($first)) { if ((Rx $lines[$i] $keywords).Success) { throw 'Das Journal ist nicht lesbar.' }; $i++ }
  if ($format2) {
    while ($i -lt $lines.Count -and $lines[$i].StartsWith('Geplant ')) {
      $gm = Rx $lines[$i] '^Geplant (\d+): Ziel: ([^|]+)$'
      if (-not $gm.Success) { throw 'Das Journal ist nicht lesbar.' }
      if ($gm.Groups[1].Value -ne [string]($planned.Count + 1) -or $allowed -notcontains $gm.Groups[2].Value -or $planned -contains $gm.Groups[2].Value) { throw 'Unerwarteter Eintrag im Journal.' }
      $planned += $gm.Groups[2].Value
      $i++
    }
    if ($planned.Count -eq 0) { throw 'Das Journal ist unvollstaendig.' }
  }
  if ($withHash) {
    if ($i -ge $lines.Count -or $lines[$i] -cne 'Bereit') { throw 'Das Journal ist unvollstaendig.' }
    $i++
  }
  $replacedLast = $true
    for (; $i -lt $lines.Count; $i++) {
      $line = $lines[$i]
      $rm = Rx $line '^Ersetzt (\d+)$'
      if ($rm.Success) {
        if ($entries.Count -eq 0 -or $replacedLast -or $rm.Groups[1].Value -ne $entries[$entries.Count - 1].N) { throw 'Das Journal ist nicht lesbar.' }
        $replacedLast = $true
        continue
      }
      # Pfade enthalten nie ""|"": Felder als [^|]+ (eindeutig, lineare Laufzeit)
      if ($withHash) { $vm = Rx $line '^Vorher (\d+): (Sicherung|Neu) \| Ziel: ([^|]+)(?: \| Sicherungsdatei: [^|]+ \| SHA256: ([0-9A-F]{64}))? \| Hilfsdatei: ([^|]+)$' }
      else { $vm = Rx $line '^Vorher (\d+): (Sicherung|Neu) \| Ziel: ([^|]+)()(?: \| Sicherungsdatei: [^|]+)? \| Hilfsdatei: ([^|]+)$' }
      $ok = $vm.Success
      if (-not $ok) { throw 'Das Journal ist nicht lesbar.' }
      $e = @{ N = $vm.Groups[1].Value; Kind = $vm.Groups[2].Value; Dst = $vm.Groups[3].Value; Hash = [string]$vm.Groups[4].Value; Tmp = $vm.Groups[5].Value }
      if ($e.N -ne [string]($entries.Count + 1) -or ($format2 -and $entries.Count -gt 0 -and -not $replacedLast) -or $allowed -notcontains $e.Dst) { throw 'Unerwarteter Eintrag im Journal.' }
      if ($format2 -and ($entries.Count -ge $planned.Count -or $planned[$entries.Count] -ne $e.Dst)) { throw 'Unerwarteter Eintrag im Journal.' }
      # erhoeht nur Sicherungen mit Pruefsumme aus dem Journal (Format 2.67 hat keine): sonst nichts zuruecksetzen
      if ($Elevated -and $e.Kind -eq 'Sicherung' -and $e.Hash.Length -eq 0) { throw 'Die Sicherung stammt aus einer aelteren Version ohne Pruefsumme und wird mit Administratorrechten nicht zurueckgesetzt. Bitte Fensterpositionen neu herunterladen.' }
      if ($withHash) {
        if ($e.Kind -eq 'Sicherung' -and $e.Hash.Length -eq 0) { throw 'Das Journal ist nicht lesbar.' }
        if ($e.Kind -eq 'Neu' -and $line.Contains(' | Sicherungsdatei: ')) { throw 'Das Journal ist nicht lesbar.' }
      }
      if ($e.Kind -eq 'Sicherung') {
        $alt = Join-Path $Work 'Alt'
        $e.Bak = Join-Path $alt $e.N
        # Stromausfall zwischen Kopie und Umbenennen: die vollstaendige .teil-Datei nur mit passender Pruefsumme nehmen
        if (-not (Test-Path -LiteralPath $e.Bak -PathType Leaf) -and $e.Hash.Length -gt 0 -and (Test-Path -LiteralPath ($e.Bak + '.teil') -PathType Leaf)) { $e.Bak = $e.Bak + '.teil' }
        if (-not (Test-Path -LiteralPath $e.Bak -PathType Leaf)) { throw ('Sicherung fehlt: ' + $e.Bak) }
        Assert-Protected $alt
        Assert-Protected $e.Bak
        $bakHash = (Get-FileHash -LiteralPath $e.Bak -Algorithm SHA256).Hash
        if ($e.Hash.Length -gt 0 -and $bakHash -ne $e.Hash) { throw ('Sicherung veraendert: ' + $e.Bak) }
        $e.Hash = $bakHash
      }
      foreach ($x in $entries) { if ($x.Dst -eq $e.Dst) { throw 'Das Journal nennt ein Ziel doppelt.' } }
      $entries += ,$e
      $replacedLast = $false
  }
  # ab hier kann schon eine Datei zurueckgesetzt sein: jeder Abbruch ist OFFEN (Merker bleibt, kein Neustart)
  $failed = @()
  foreach ($e in $entries) {
    $kind = $e.Kind; $dst = $e.Dst; $tmp = $e.Tmp
    try {
      if ($kind -eq 'Sicherung') {
        $bak = $e.Bak
        $same = (Test-Path -LiteralPath $dst) -and ((Get-FileHash -LiteralPath $dst -Algorithm SHA256).Hash -eq $e.Hash)
        if (-not $same) { Restore-File $bak $dst }
      } elseif (Test-Path -LiteralPath $dst) {
        Remove-Item -LiteralPath $dst -Force
      }
      if ((Split-Path $tmp -Parent) -eq $target -and (Split-Path $tmp -Leaf) -like ('.' + (Split-Path $dst -Leaf) + '.update-*')) {
        Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
      }
    } catch { $failed += ($dst + ': ' + $_.Exception.Message) }
  }
  if ($failed.Count -gt 0) { $noRestart = $true; throw ('Wiederherstellung unvollstaendig (' + ($failed -join '; ') + ').') }
  Remove-Item -LiteralPath (Join-Path $Work 'Wiederherstellung-offen') -Force
  # vollstaendig zurueckgesetzt und Merker entfernt: Neustart erlaubt
  $noRestart = $false
  $result = 'ZURUECK Die vorherige Version wurde wiederhergestellt.'
} catch {
  if ($noRestart) { $result = 'OFFEN ' + $_.Exception.Message } else { $result = 'FEHLER ' + $_.Exception.Message }
}
if ($haveLock) { try { $lock.ReleaseMutex() } catch {} }
if ($Elevated) {
  # Ergebnis nur in einen gepruefen Arbeitsordner; sonst ohne Ergebnisdatei beenden (Neustarthelfer: Ergebnis unbekannt,
  # kein Neustart)
  if (-not $workTrusted) { if ($haveLock) { try { $lock.ReleaseMutex() } catch {} }; exit 1 }
  try { Publish-WorkResult $result } catch {}
} else {
  try { $result | Out-File -LiteralPath $Log -Encoding utf8 } catch { $noRestart = $true }
  if ($result.StartsWith('ZURUECK')) { Remove-Item -LiteralPath $Work -Recurse -Force -ErrorAction SilentlyContinue }
  if (-not $noRestart -and -not (Test-OldInstance)) {
    if ($Tray) { Start-Program $true }
    else { Start-Program $false }
  }
}
";

        private const string RestartScript = @"
# Regex auf fremde Daten (Datei, Journal, Manifest, Ordnernamen) nur mit Zeitlimit 250 ms; Zeitueberschreitung =
# nicht eindeutig pruefbar, Abbruch (Globale Richtlinien, Regex-Pruefungen fremder Daten)
function Rx([string]$s, [string]$p) {
  try { return [System.Text.RegularExpressions.Regex]::Match($s, $p, [System.Text.RegularExpressions.RegexOptions]::None, [TimeSpan]::FromMilliseconds(250)) }
  catch [System.Text.RegularExpressions.RegexMatchTimeoutException] { throw 'Nicht eindeutig pruefbar (Zeitlimit bei der Pruefung).' }
}
# alte Instanz an Prozess-ID und Startzeit erkennen (eine wiederverwendete Prozess-ID gilt nicht als alte Instanz)
# Startzeit ueber OpenProcess 0x1000 und GetProcessTimes (ab 2.82): Process.StartTime scheitert bei Prozessen mit
# Administratorrechten; unlesbar gilt weiter als alte Instanz (vorsichtig).
# Mit Administratorrechten: Startzeit direkt lesen (dort lesbar). Add-Type mit Quelltext uebersetzt ueber Dateien im
# Temp-Ordner des Benutzers, die jedes seiner Programme austauschen koennte (Regel vom 22.12.2026, ab 2.94). Massgeblich
# ist das tatsaechliche Token; nicht pruefbar = wie mit Administratorrechten.
function Test-AdminToken {
  if ($script:adminToken -eq $null) {
    try { $script:adminToken = (New-Object System.Security.Principal.WindowsPrincipal([System.Security.Principal.WindowsIdentity]::GetCurrent())).IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator) }
    catch { $script:adminToken = $true }
  }
  return $script:adminToken
}
function Get-PidStartTicks([int]$id) {
  if (Test-AdminToken) { try { return (Get-Process -Id $id -ErrorAction Stop).StartTime.ToUniversalTime().Ticks } catch { return $null } }
  try {
    if (-not $script:pidTimes) {
      $s = '[DllImport(""kernel32.dll"")] public static extern IntPtr OpenProcess(int a, bool i, int p); [DllImport(""kernel32.dll"")] public static extern bool CloseHandle(IntPtr h); [DllImport(""kernel32.dll"")] public static extern bool GetProcessTimes(IntPtr h, out long c, out long e, out long k, out long u);'
      $script:pidTimes = Add-Type -MemberDefinition $s -Name 'Startzeit' -Namespace 'FensterpositionenAlt' -PassThru
    }
    $h = $script:pidTimes::OpenProcess(0x1000, $false, $id)
    if ($h -eq [IntPtr]::Zero) { return $null }
    try {
      $c = 0L; $e = 0L; $k = 0L; $u = 0L
      if ($script:pidTimes::GetProcessTimes($h, [ref]$c, [ref]$e, [ref]$k, [ref]$u) -and $c -gt 0) { return [DateTime]::FromFileTimeUtc($c).Ticks }
      return $null
    } finally { [void]$script:pidTimes::CloseHandle($h) }
  } catch { return $null }
}
function Test-OldInstance {
  $p = Get-Process -Id $ProcessId -ErrorAction SilentlyContinue
  if (-not $p) { return $false }
  if ($ProcessStart -gt 0) { $t = Get-PidStartTicks $ProcessId; if ($t -eq $null) { return $true }; return ($t -eq $ProcessStart) }
  return $true
}
# Steuerdatei aus dem Temp-Ordner (Startdatei, Bestaetigung, Freigabe): einmal oeffnen und aus demselben Stream
# hoechstens 257 Bytes lesen; mehr als 256 Bytes oder nicht lesbar = ungueltig ($null)
function Read-Small([string]$p) {
  try {
    $fs = [System.IO.File]::Open($p, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
    try {
      $b = New-Object byte[] 257
      $n = 0
      while ($n -lt 257) { $k = $fs.Read($b, $n, 257 - $n); if ($k -le 0) { break }; $n += $k }
    } finally { $fs.Dispose() }
    if ($n -gt 256) { return $null }
    return [System.Text.Encoding]::ASCII.GetString($b, 0, $n).Trim()
  } catch { return $null }
}
# Ergebnis dieses Versuchs selbst anzeigen (fuer wiederhergestellte Fassungen ohne Versuchskennung): hoechstens 16 KB
# aus der eigenen Ergebnisdatei, ohne die gemeinsame Update.log anzufassen
function Show-Result {
  $text = $null
  try {
    $fs = [System.IO.File]::Open($Log, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
    try {
      $b = New-Object byte[] 16385
      $n = 0
      while ($n -lt 16385) { $k = $fs.Read($b, $n, 16385 - $n); if ($k -le 0) { break }; $n += $k }
    } finally { $fs.Dispose() }
    if ($n -le 16384) { $text = (New-Object System.Text.UTF8Encoding($false)).GetString($b, 0, $n).TrimStart([char]0xFEFF).Trim() }
  } catch {}
  if (-not $text) { $text = 'OFFEN Ergebnis des Updates unbekannt.' }
  $icon = 'Warning'
  if ($text.StartsWith('OK ')) { $icon = 'Information' }
  foreach ($k in @('OK ', 'FEHLER ', 'ZURUECK ', 'OFFEN ')) { if ($text.StartsWith($k)) { $text = $text.Substring($k.Length); break } }
  try {
    Add-Type -AssemblyName System.Windows.Forms
    [void][System.Windows.Forms.MessageBox]::Show($text, 'Fensterpositionen', 'OK', $icon)
  } catch {}
}
# Neustart mit --nach-update und Versuchskennung. Nach einer Wiederherstellung ($LegacyFallback) kann die EXE aelter
# als 2.68 sein und kennt keine Kennung: Dann normal starten und das Ergebnis dieses Versuchs hier anzeigen. Die
# gemeinsame Update.log der aelteren Fassungen wird nicht mehr beschrieben (parallele Versuche ueberschreiben sich nicht).
function Start-Program([bool]$tray) {
  $modern = $true
  # mit Administratorrechten liegt das Ergebnis im geschuetzten Ordner, den erst 2.94 kennt; aeltere Fassungen: hier anzeigen
  $min = '2.68'
  if (Test-AdminToken) { $min = '2.94' }
  if ($LegacyFallback) { try { $modern = ([Version][System.Diagnostics.FileVersionInfo]::GetVersionInfo($Exe).FileVersion) -ge [Version]$min } catch { $modern = $false } }
  if ($modern -and $AttemptId) {
    $a = @('--nach-update', $AttemptId)
    if ($tray) { $a += '/tray' }
    Start-Process -FilePath $Exe -ArgumentList $a
    return
  }
  if ($tray) { Start-Process -FilePath $Exe -ArgumentList @('/tray') } else { Start-Process -FilePath $Exe }
  Show-Result
}
$ErrorActionPreference = 'SilentlyContinue'
# Startbestaetigung abwarten: Fensterpositionen schreibt nach dem Start des erhoehten Skripts dessen Prozess-ID in $StartFile
# (oder ABBRUCH). Endet Fensterpositionen ohne Bestaetigung bzw. kommt ABBRUCH, wurde nichts Erhoehtes gestartet: beenden.
$Installer = 0
# Bereitschaft melden: erst danach startet Fensterpositionen das erhoehte Skript
try { 'bereit' | Out-File -LiteralPath $ReadyFile -Encoding ascii } catch {}
$end = (Get-Date).AddMinutes(15)
while ((Get-Date) -lt $end) {
  if (Test-Path -LiteralPath $StartFile) {
    $s = [string](Read-Small $StartFile)
    Remove-Item -LiteralPath $StartFile -Force
    try { if ((Rx $s.Trim() '^[0-9]{1,10}$').Success) { $Installer = [int]$s.Trim() } } catch {}
    break
  }
  if (-not (Test-OldInstance)) {
    Start-Sleep -Milliseconds 500
    if (-not (Test-Path -LiteralPath $StartFile)) { break }
  } else { Start-Sleep -Milliseconds 250 }
}
if ($Installer -le 0) { exit }
# Handle auf genau diesen Prozess oeffnen (SYNCHRONIZE | QUERY_LIMITED_INFORMATION, auch fuer erhoehte Prozesse
# erlaubt). Fensterpositionen haelt seinen eigenen Handle offen, bis diese Bestaetigung da ist: Die Prozess-ID kann bis
# dahin nicht neu vergeben werden, danach haelt dieser Handle den Prozess fest.
$hInst = [IntPtr]::Zero
$k32 = $null
$waitNote = $null
# Laeuft der Helfer mit Administratorrechten (keine normalen Rechte auf diesem System): ohne Add-Type, das Prozessobjekt
# haelt den Handle, solange es lebt (Vorlage: Monitor Dimmer 2.111)
$pInst = $null
if (Test-AdminToken) {
  try { $pInst = [System.Diagnostics.Process]::GetProcessById($Installer); [void]$pInst.Handle }
  catch { $pInst = $null; $waitNote = 'Warten ueber Handle nicht moeglich, Rueckfall auf die Prozess-ID: ' + $_.Exception.Message }
} else { try {
  $sig = '[DllImport(""kernel32.dll"", SetLastError = true)] public static extern IntPtr OpenProcess(int access, bool inherit, int pid); [DllImport(""kernel32.dll"", SetLastError = true)] public static extern uint WaitForSingleObject(IntPtr handle, int ms); [DllImport(""kernel32.dll"")] public static extern bool CloseHandle(IntPtr handle); [DllImport(""kernel32.dll"")] public static extern bool GetProcessTimes(IntPtr handle, out long creation, out long exit, out long kernel, out long user);'
  $k32 = Add-Type -MemberDefinition $sig -Name 'Warten' -Namespace 'FensterpositionenNeustart' -PassThru
  $hInst = $k32::OpenProcess(0x00101000, $false, $Installer)
  if ($hInst -eq [IntPtr]::Zero) { $waitNote = 'Kein Zugriff auf das Update (Windows-Fehler ' + [System.Runtime.InteropServices.Marshal]::GetLastWin32Error() + '), Rueckfall auf die Prozess-ID.' }
} catch { $waitNote = 'Warten ueber Handle nicht moeglich, Rueckfall auf die Prozess-ID: ' + $_.Exception.Message } }
# Startzeit des erhoehten Skripts merken (ueber den Handle bzw. OpenProcess 0x1000), damit im Rueckfall auf die
# Prozess-ID ein Prozess mit anderer Startzeit nicht als das Update gilt
function Get-StartTicks([IntPtr]$h) {
  if ($h -eq [IntPtr]::Zero -or -not $k32) { return $null }
  $c = 0L; $e = 0L; $kt = 0L; $u = 0L
  if ($k32::GetProcessTimes($h, [ref]$c, [ref]$e, [ref]$kt, [ref]$u)) { return $c }
  return $null
}
function Get-InstallerTicks {
  if (Test-AdminToken) { return (Get-PidStartTicks $Installer) }
  if ($hInst -ne [IntPtr]::Zero) { return (Get-StartTicks $hInst) }
  if (-not $k32) { return $null }
  $hq = $k32::OpenProcess(0x1000, $false, $Installer)
  if ($hq -eq [IntPtr]::Zero) { return $null }
  try { return (Get-StartTicks $hq) } finally { [void]$k32::CloseHandle($hq) }
}
$instTicks = Get-InstallerTicks
# Kein Handle (z. B. UAC mit einem anderen Administratorkonto): Rueckfall auf die Prozess-ID. Bis zur Bestaetigung
# haelt Fensterpositionen seinen eigenen Handle offen; die Prozess-ID kann bis dahin nicht neu vergeben werden.
# Empfang bestaetigen: erst danach gibt Fensterpositionen das erhoehte Skript frei
try { [string]$Installer | Out-File -LiteralPath $AckFile -Encoding ascii } catch { exit }
# $true = laeuft noch. Liegt das Ergebnis dieses Versuchs vor, ist das Skript fertig (es schreibt es als Letztes).
# WAIT_OBJECT_0 (0) = beendet, WAIT_TIMEOUT (258) = laeuft; WAIT_FAILED: Fehlercode merken und ab dann ueber die
# Prozess-ID pruefen. Im Rueckfall gilt ein Prozess mit anderer Startzeit nicht als das Update.
$workLog = Join-Path $Work ('Update-' + $AttemptId + '.log')
$unclearEnd = $null
# $endConfirmed: Ende des Updates belegt (Ergebnisdatei, Handle signalisiert, kein Prozess mit der ID, andere
# Startzeit). Nur dann darf der Versuchsordner geloescht werden; sonst bleibt er fuer die spaetere Bereinigung.
$endConfirmed = $false
function Test-Installer {
  if (Test-Path -LiteralPath $workLog) { $script:endConfirmed = $true; return $false }
  if ($pInst) {
    try {
      if (-not $pInst.HasExited) { return $true }
      $script:endConfirmed = $true
      return $false
    } catch {
      $script:waitNote = 'Warten auf das Update fehlgeschlagen, Rueckfall auf die Prozess-ID: ' + $_.Exception.Message
      $script:pInst = $null
    }
  }
  if ($hInst -ne [IntPtr]::Zero) {
    $r = $k32::WaitForSingleObject($hInst, 0)
    if ($r -eq 0) { $script:endConfirmed = $true; return $false }
    if ($r -eq 258) { return $true }
    $script:waitNote = 'Warten auf das Update fehlgeschlagen (Windows-Fehler ' + [System.Runtime.InteropServices.Marshal]::GetLastWin32Error() + '), Rueckfall auf die Prozess-ID.'
    try { [void]$k32::CloseHandle($hInst) } catch {}
    $script:hInst = [IntPtr]::Zero
  }
  $p = Get-Process -Id $Installer -ErrorAction SilentlyContinue
  if (-not $p) { $script:endConfirmed = $true; return $false }
  # Startzeit vergleichbar: gleiche Startzeit = noch das Update, andere = beendet. Laesst sich die aktuelle Startzeit
  # nicht lesen (ab 2.80, Befund P3 vom 07.12.2026), ist die Identitaet ebenso ungeklaert wie ohne gemerkte Startzeit.
  if ($instTicks -ne $null) {
    $now = Get-InstallerTicks
    if ($now -ne $null) { if ($now -ne $instTicks) { $script:endConfirmed = $true; return $false }; return $true }
  }
  # Identitaet ungeklaert (kein Handle, Startzeit nicht vergleichbar): Ein Prozess mit dieser ID beweist nichts. Dann zaehlt nur
  # noch die Ergebnisdatei dieses Versuchs (oben); kommt sie nicht innerhalb einer kurzen Frist, endet das Warten,
  # und ohne Ergebnis wird ein unklarer Zustand gemeldet (kein Neustart). Nur wenn gar kein Prozess mit dieser ID
  # mehr laeuft, ist das Update sicher beendet (siehe oben).
  if (-not $waitNote) { $script:waitNote = 'Das Update liess sich nur ueber die Prozess-ID verfolgen.' }
  if ($script:unclearEnd -eq $null) { $script:unclearEnd = (Get-Date).AddMinutes(2) }
  return ((Get-Date) -lt $script:unclearEnd)
}
# Neustart erst nach bestaetigtem Ende des Installers; bei Fristablauf Fehler melden und nicht starten
$end = (Get-Date).AddMinutes(15)
$finished = $false
while ((Get-Date) -lt $end) {
  if (-not (Test-Installer)) { $finished = $true; break }
  Start-Sleep -Milliseconds 500
}
if ($hInst -ne [IntPtr]::Zero) { try { [void]$k32::CloseHandle($hInst) } catch {} }
if (-not $finished) {
  $msg = 'FEHLER Das Update ist nach 15 Minuten nicht fertig geworden. Fensterpositionen wurde nicht neu gestartet.'
  if ($waitNote) { $msg += ' ' + $waitNote }
  $msg | Out-File -LiteralPath $Log -Encoding utf8
  exit
}
Start-Sleep -Milliseconds 300
$text = $null
try {
  $fs = [System.IO.File]::Open($workLog, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
  try {
    $b = New-Object byte[] 16385
    $n = 0
    while ($n -lt 16385) { $k = $fs.Read($b, $n, 16385 - $n); if ($k -le 0) { break }; $n += $k }
  } finally { $fs.Dispose() }
  if ($n -le 16384) { $text = (New-Object System.Text.UTF8Encoding($false)).GetString($b, 0, $n).TrimStart([char]0xFEFF) }
} catch {}
if ($text) { $text = $text.Trim() }
# Versuchsordner (Eingabedateien des Updates) nur bei belegtem Ende loeschen: Laeuft das Update moeglicherweise noch,
# bleibt er erhalten und wird spaeter von der Bereinigung entfernt
if ($Attempt -and $endConfirmed) { Remove-Item -LiteralPath $Attempt -Recurse -Force }
# Neustart nur bei eindeutigem Abschluss: installiert (OK) oder nichts veraendert bzw. vollstaendig zurueckgesetzt (FEHLER)
$clear = $text -and ($text.StartsWith('OK ') -or $text.StartsWith('FEHLER ') -or $text.StartsWith('ZURUECK ')) -and -not (Test-Path -LiteralPath (Join-Path $Work 'Wiederherstellung-offen'))
if (-not $clear) {
  if (-not $text) { $text = 'OFFEN Ergebnis des Updates unbekannt.'; if ($waitNote) { $text += ' ' + $waitNote } }
  ($text + ' Fensterpositionen wurde nicht neu gestartet.') | Out-File -LiteralPath $Log -Encoding utf8
  exit
}
$text | Out-File -LiteralPath $Log -Encoding utf8
# alte Instanz muss beendet sein (Ladefehler kommen sehr frueh)
$deadline = (Get-Date).AddSeconds(60)
while ((Test-OldInstance) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 250 }
if (Test-OldInstance) {
  ($text + ' Fensterpositionen wurde nicht neu gestartet, weil die alte Instanz noch laeuft.') | Out-File -LiteralPath $Log -Encoding utf8
  exit
}
if ($Tray) { Start-Program $true }
else { Start-Program $false }
";

        /// <summary>Aus dem Release-Text nur den Abschnitt "## Änderungen", Punkte als "•", ohne Markdown.</summary>
        internal static string ExtractNotes(string body)
        {
            if (string.IsNullOrEmpty(body)) return "";
            var lines = body.Replace("\r\n", "\n").Split('\n');
            var sb = new StringBuilder();
            bool inside = false, any = false;
            foreach (string raw in lines)
            {
                string l = raw.Trim();
                if (l.StartsWith("#"))
                {
                    if (inside) break;
                    inside = l.TrimStart('#').Trim().StartsWith("Änderungen", StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                if (!inside || l.Length == 0) continue;
                if (l.StartsWith("- ") || l.StartsWith("* ")) l = "•  " + l.Substring(2).Trim();
                l = l.Replace("**", "").Replace("`", "");
                if (any) sb.Append("\r\n");
                sb.Append(l);
                any = true;
            }
            return sb.ToString();
        }
    }

    /// <summary>Kleiner JSON-Leser (Objekte, Listen, Texte, Zahlen, true/false/null) für die GitHub-Antwort.</summary>
    internal static class MiniJson
    {
        /// <summary>Höchstens so viele Ebenen (Globale Richtlinien › Schutz vor fremden Daten, ab 2.94): tiefer gilt die
        /// Antwort als unlesbar, sonst droht ein Stapelüberlauf.</summary>
        private const int MaxDepth = 64;

        public static object Parse(string s)
        {
            int i = 0;
            object v = Value(s, ref i, 0);
            Skip(s, ref i);
            if (i != s.Length) throw new InvalidDataException("JSON: unerwartete Zeichen am Ende.");
            return v;
        }

        private static void Skip(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        private static object Value(string s, ref int i, int depth)
        {
            Skip(s, ref i);
            if (i >= s.Length) throw new InvalidDataException("JSON: unerwartetes Ende.");
            char c = s[i];
            if ((c == '{' || c == '[') && ++depth > MaxDepth) throw new InvalidDataException("JSON: zu tief verschachtelt.");
            if (c == '{')
            {
                var d = new Dictionary<string, object>();
                i++;
                Skip(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; return d; }
                while (true)
                {
                    Skip(s, ref i);
                    string key = Str(s, ref i);
                    Skip(s, ref i);
                    Expect(s, ref i, ':');
                    d[key] = Value(s, ref i, depth);
                    Skip(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    Expect(s, ref i, '}');
                    return d;
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++;
                Skip(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(s, ref i, depth));
                    Skip(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    Expect(s, ref i, ']');
                    return l;
                }
            }
            if (c == '"') return Str(s, ref i);
            if (Word(s, ref i, "true")) return true;
            if (Word(s, ref i, "false")) return false;
            if (Word(s, ref i, "null")) return null;
            int start = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (i == start) throw new InvalidDataException("JSON: unerwartetes Zeichen '" + c + "'.");
            double num;
            double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out num);
            return num;
        }

        private static bool Word(string s, ref int i, string w)
        {
            if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) return false;
            i += w.Length;
            return true;
        }

        private static void Expect(string s, ref int i, char c)
        {
            if (i >= s.Length || s[i] != c) throw new InvalidDataException("JSON: '" + c + "' erwartet.");
            i++;
        }

        private static string Str(string s, ref int i)
        {
            Expect(s, ref i, '"');
            var sb = new StringBuilder();
            while (true)
            {
                if (i >= s.Length) throw new InvalidDataException("JSON: Text ohne Ende.");
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) throw new InvalidDataException("JSON: Text ohne Ende.");
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw new InvalidDataException("JSON: \\u unvollständig.");
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: sb.Append(e); break; // \" \\ \/
                }
            }
        }
    }

// Hinweisleiste oben im Hauptfenster: neue Version mit "Jetzt aktualisieren", "Release-Seite" und "Später".
// Knöpfe wie in einer Kartenzeile (Regel „Knopfgröße und Aussehen“ 6., ab 2.90): 32 hoch, mindestens 96, 10 Abstand.
public class UpdateBar:Control {
 public readonly ModernButton Install=new ModernButton(L.T("Jetzt aktualisieren"),ButtonKind.Primary,"\uE896",ButtonSize.Row);
 public readonly ModernButton Page=new ModernButton(L.T("Release-Seite"),ButtonKind.Secondary,"\uE774",ButtonSize.Row);
 public readonly ModernButton Later=new ModernButton(L.T("Später"),ButtonKind.Ghost,"\uE823",ButtonSize.Row); // Uhr (Symbolliste, ab 2.93)
 public UpdateBar() {
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.SupportsTransparentBackColor,true);
  BackColor=Ui.Bg;
  foreach(var b in new[]{Install,Page,Later}){b.Margin=new Padding(0);Controls.Add(b);}
 }
 // Getönte Fläche der Leiste; die Knöpfe darauf malen ihren Hintergrund in dieser Farbe (Ui.ParentFill).
 public static Color Fill{get{return Ui.Blend(Ui.Bg,Ui.Accent,0.14f);}}
 protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);Invalidate();}
 protected override void OnLayout(LayoutEventArgs e) {
  base.OnLayout(e);
  int x=Width-Ui.Px(10);
  foreach(var b in new[]{Later,Page,Install}) {
   x-=b.Width;
   b.Location=new Point(x,(Height-b.Height)/2);
   x-=Ui.Px(10);
  }
 }
 protected override void OnPaint(PaintEventArgs e) {
  var g=e.Graphics;
  g.Clear(Ui.Bg);
  g.SmoothingMode=SmoothingMode.AntiAlias;
  var r=new Rectangle(0,0,Width-1,Height-1);
  using(var path=Ui.Round(r,Ui.Px(8)))
  using(var brush=new SolidBrush(Fill))
  using(var pen=new Pen(Ui.Blend(Ui.Bg,Ui.Accent,0.45f))) {g.FillPath(brush,path);g.DrawPath(pen,path);}
  int x=Ui.Px(16);
  if(Ui.IconFont!=null) {
   TextRenderer.DrawText(g,"\uE896",Ui.IconFont,new Rectangle(x,0,Ui.Px(20),Height),Ui.Accent,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
   x+=Ui.Px(34);
  }
  int right=Install.Left-Ui.Px(12);
  int room=Math.Max(10,right-x);
  const TextFormatFlags one=TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
  string text=Text??"";
  int dash=text.IndexOf(" – ",StringComparison.Ordinal);
  if(dash>0&&TextRenderer.MeasureText(g,text,Ui.UiSemibold,Size.Empty,one).Width>room) {
   // Wenig Platz (Globale Richtlinien, Hinweisleiste): zweizeilig – oben fett "Neue Version x", darunter grau "Installiert ist y".
   string top=text.Substring(0,dash).Replace(" verfügbar","").Replace(" available","");
   string rest=text.Substring(dash+3).TrimEnd('.');
   if(rest.Length>0)rest=Char.ToUpper(rest[0])+rest.Substring(1);
   var flags=(one&~TextFormatFlags.VerticalCenter)|TextFormatFlags.NoPadding;
   int h1=TextRenderer.MeasureText(g,top,Ui.UiSemibold,Size.Empty,flags).Height;
   int h2=TextRenderer.MeasureText(g,rest,Ui.SmallFont,Size.Empty,flags).Height;
   int gap=Ui.Px(2),y0=(Height-h1-gap-h2)/2;
   TextRenderer.DrawText(g,top,Ui.UiSemibold,new Rectangle(x,y0,room,h1),Ui.TextColor,flags);
   TextRenderer.DrawText(g,rest,Ui.SmallFont,new Rectangle(x,y0+h1+gap,room,h2),Ui.Muted,flags);
   return;
  }
  TextRenderer.DrawText(g,text,Ui.UiSemibold,new Rectangle(x,0,room,Height),Ui.TextColor,one);
 }
}
}
