using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Fensterpositionen
{
    /// <summary>
    /// Dateien mit Größengrenze: einmal öffnen und die Grenze beim Lesen durchsetzen (nicht erst FileInfo.Length prüfen
    /// und dann erneut öffnen – dazwischen könnte die Datei wachsen). Globale Richtlinien vom 27.11.2026, „Begrenztes
    /// Lesen“; Referenz: WindowGrid ab 1.72 (SafeIo.ReadText/ReadLines).
    /// </summary>
    internal static class SafeIo
    {
        /// <summary>Höchstens max Bytes lesen; null, wenn die Datei größer ist.</summary>
        public static byte[] ReadBytes(string path, int max)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                byte[] buf = new byte[max + 1];
                int total = 0, n;
                while (total < buf.Length && (n = fs.Read(buf, total, buf.Length - total)) > 0) total += n;
                if (total > max) return null;
                byte[] result = new byte[total];
                Buffer.BlockCopy(buf, 0, result, 0, total);
                return result;
            }
        }

        /// <summary>Text mit Grenze lesen (BOM wird erkannt, sonst die angegebene Codierung); null, wenn zu groß.</summary>
        public static string ReadText(string path, int max, Encoding encoding)
        {
            byte[] raw = ReadBytes(path, max);
            return raw == null ? null : Decode(raw, encoding);
        }

        /// <summary>Schon gelesene Bytes als Text (BOM wird erkannt, sonst die angegebene Codierung).</summary>
        public static string Decode(byte[] raw, Encoding encoding)
        {
            using (StreamReader r = new StreamReader(new MemoryStream(raw), encoding, true)) return r.ReadToEnd();
        }

        /// <summary>Wie ReadText, aber als Zeilen (Zeilenenden wie File.ReadAllLines); null, wenn zu groß.</summary>
        public static string[] ReadLines(string path, int max, Encoding encoding)
        {
            string text = ReadText(path, max, encoding);
            if (text == null) return null;
            List<string> lines = new List<string>(text.Split('\n'));
            for (int i = 0; i < lines.Count; i++) if (lines[i].EndsWith("\r")) lines[i] = lines[i].Substring(0, lines[i].Length - 1);
            if (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
            return lines.ToArray();
        }
    }
}
