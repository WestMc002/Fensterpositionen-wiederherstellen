// Fensterpositionen wiederherstellen – Sprachen der Oberfläche (Technik)
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later
//
// Texte stehen im Code auf Deutsch: L.T("deutscher Text"), mit Platzhaltern L.F("… {0}", wert). Je Sprache eine Tabelle
// „deutscher Text → Übersetzung“ in L.<Code>.cs (L.en.cs). Rückfall: Zielsprache → Englisch → deutscher Text.
// Gleicher deutscher Text mit anderer Bedeutung: L.T("Text", "Kontext") bzw. L.FC("… {0}", "Kontext", wert); der Kontext
// wird nicht angezeigt, der Tabellenschlüssel ist Kontext + U+0004 + Text (wie gettext).
// Einheitliche Technik nach den Globalen Richtlinien (Sprachen › Einheitliche Technik in L.cs, 21.12.2026), ab 2.89.
// Zusätzlich für dieses Programm: Msg und TextException (Text in beiden Fassungen) mit L.Both, L.Fail, L.Of, L.Known,
// L.IsAny und L.De(Exception); das Protokoll im Fenster erscheint in der eingestellten Sprache, die Protokolldatei
// bekommt die deutsche Fassung (Regel vom 02.12.2026). Technische Details, Skripte und Protokolldateien bleiben deutsch.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Fensterpositionen
{
    /// <summary>Text in beiden Sprachen: Ui für die Anzeige, De für Protokolldatei und Details (deutsch).</summary>
    public sealed class Msg
    {
        public readonly string Ui, De;

        public Msg(string ui, string de)
        {
            Ui = ui ?? "";
            De = de ?? "";
        }

        /// <summary>Gleicher Text in beiden Fassungen (Namen, Pfade, Zahlen, Texte von Windows).</summary>
        public static Msg Plain(string text)
        {
            return new Msg(text, text);
        }

        public static Msg operator +(Msg a, Msg b)
        {
            return new Msg(a.Ui + b.Ui, a.De + b.De);
        }

        public static Msg operator +(Msg a, string b)
        {
            return new Msg(a.Ui + b, a.De + b);
        }

        public static Msg operator +(string a, Msg b)
        {
            return new Msg(a + b.Ui, a + b.De);
        }

        public static Msg Join(string separator, IEnumerable<Msg> parts)
        {
            var ui = new List<string>();
            var de = new List<string>();
            foreach (Msg m in parts)
            {
                ui.Add(m.Ui);
                de.Add(m.De);
            }
            return new Msg(string.Join(separator, ui.ToArray()), string.Join(separator, de.ToArray()));
        }

        public override string ToString()
        {
            return Ui;
        }
    }

    /// <summary>Ausnahme mit Text in der Sprache der Oberfläche (Message) und deutscher Fassung für die Protokolldatei.</summary>
    public sealed class TextException : Exception
    {
        public readonly string German;

        public TextException(Msg text) : base(text.Ui)
        {
            German = text.De;
        }

        public TextException(Msg text, Exception inner) : base(text.Ui, inner)
        {
            German = text.De;
        }
    }

    internal static partial class L
    {
        /// <summary>Eine Sprache der Oberfläche: Code („de“, „en“ …), eigener Name und Tabelle (null bei Deutsch).</summary>
        internal sealed class Language
        {
            public readonly string Code, Name;
            public readonly Dictionary<string, string> Table;

            public Language(string code, string name, Dictionary<string, string> table)
            {
                Code = code;
                Name = name;
                Table = table;
            }
        }

        /// <summary>Gespeicherter Wert für „Automatisch“.</summary>
        public const string AutoSetting = "Auto";

        private const char ContextSeparator = '\u0004';

        private static readonly Language GermanLanguage = new Language("de", "Deutsch", null);
        private static readonly Language EnglishLanguage = new Language("en", "English", En());

        /// <summary>Vorhandene Sprachen in der festen Reihenfolge des Sprachmenüs (Deutsch zuerst, dann Englisch).</summary>
        public static readonly Language[] Languages = { GermanLanguage, EnglishLanguage };

        private static volatile Language _current = Resolve(AutoSetting);
        private static readonly CultureInfo GermanCulture = CultureInfo.GetCultureInfo("de-DE");
        private static readonly CultureInfo EnglishCulture = CultureInfo.GetCultureInfo("en-GB");

        /// <summary>Sprache zu einem Code (ohne Groß-/Kleinschreibung); null, wenn es sie nicht gibt.</summary>
        public static Language Find(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            foreach (Language l in Languages)
                if (string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase)) return l;
            return null;
        }

        /// <summary>Einstellung in eine Sprache auflösen. „Automatisch“ folgt der Windows-Anzeigesprache; gibt es sie nicht,
        /// gilt Englisch. Meldet Windows nur „pt“, gilt Brasilien, solange es nur eine Fassung gibt.</summary>
        public static Language Resolve(string setting)
        {
            Language chosen = string.Equals(setting, AutoSetting, StringComparison.OrdinalIgnoreCase) ? null : Find(setting);
            if (chosen != null) return chosen;
            CultureInfo ui = CultureInfo.CurrentUICulture;
            Language found = Find(ui.Name) ?? Find(ui.TwoLetterISOLanguageName);
            if (found == null && ui.TwoLetterISOLanguageName == "pt") found = Find("pt-BR") ?? Find("pt-PT");
            return found ?? EnglishLanguage;
        }

        /// <summary>Sprache der Oberfläche setzen (Code oder „Auto“).</summary>
        public static void Set(string setting)
        {
            _current = Resolve(setting);
        }

        /// <summary>Gespeicherten Wert lesen: Code einer vorhandenen Sprache oder „Auto“; alte Werte („DE“, „EN“) werden
        /// gelesen, Unbekanntes gilt als Automatisch.</summary>
        public static string ParseSetting(string value)
        {
            Language l = Find((value ?? "").Trim());
            return l != null ? l.Code : AutoSetting;
        }

        /// <summary>Aktuelle Sprache der Oberfläche (aufgelöst, nie „Automatisch“).</summary>
        public static Language Current { get { return _current; } }

        /// <summary>Oberfläche auf Deutsch.</summary>
        public static bool German { get { return _current == GermanLanguage; } }

        /// <summary>Schlüssel für einen Text mit Kontext (Kontext + U+0004 + Text).</summary>
        public static string K(string de, string context)
        {
            return context + ContextSeparator + de;
        }

        public static string T(string de)
        {
            return Lookup(de, de);
        }

        public static string T(string de, string context)
        {
            return Lookup(K(de, context), de);
        }

        public static string F(string de, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, T(de), args);
        }

        public static string FC(string de, string context, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, T(de, context), args);
        }

        /// <summary>Immer Deutsch (Protokolldatei, technische Details).</summary>
        public static string De(string de, params object[] args)
        {
            return args == null || args.Length == 0 ? de : string.Format(CultureInfo.InvariantCulture, de, args);
        }

        private static string Lookup(string key, string de)
        {
            Language l = _current;
            string text;
            if (l.Table == null) return de;
            if (l.Table.TryGetValue(key, out text)) return text;
            if (l != EnglishLanguage && EnglishLanguage.Table.TryGetValue(key, out text)) return text;
            return de;
        }

        /// <summary>Kultur für Datum und Zahlen in der eingestellten Sprache.</summary>
        public static CultureInfo Culture { get { return German ? GermanCulture : EnglishCulture; } }

        public static string Date(DateTime value)
        {
            return German ? value.ToString("dd.MM.yyyy", GermanCulture) : value.ToString("d MMM yyyy", EnglishCulture);
        }

        public static string DateTimeText(DateTime value)
        {
            return German ? value.ToString("dd.MM.yyyy HH:mm", GermanCulture) : value.ToString("d MMM yyyy HH:mm", EnglishCulture);
        }

        /// <summary>Anleitung je Sprache (beide im ZIP; Update- und Reparatur-Skript kennen beide als feste Ziele).</summary>
        public const string ManualGerman = "Anleitung.txt", ManualEnglish = "Manual.txt";

        /// <summary>
        /// Anleitung in der eingestellten Sprache: Deutsch = Anleitung.txt, sonst Manual.txt. Fehlt die Datei, die andere.
        /// </summary>
        public static string ManualPath
        {
            get
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                string path = Path.Combine(dir, German ? ManualGerman : ManualEnglish);
                if (File.Exists(path)) return path;
                string other = Path.Combine(dir, German ? ManualEnglish : ManualGerman);
                return File.Exists(other) ? other : path;
            }
        }

        /// <summary>Text in beiden Fassungen (Anzeige und Protokolldatei). Argumente vom Typ Msg und Exception werden je
        /// Fassung eingesetzt (Exception: Message bzw. die deutsche Fassung über De), alle anderen unverändert.</summary>
        public static Msg Both(string de, params object[] args)
        {
            if (args == null || args.Length == 0) return new Msg(T(de), de);
            var ui = new object[args.Length];
            var ger = new object[args.Length];
            for (int i = 0; i < args.Length; i++)
            {
                Msg m = args[i] as Msg;
                Exception ex = args[i] as Exception;
                if (m != null) { ui[i] = m.Ui; ger[i] = m.De; }
                else if (ex != null) { ui[i] = ex.Message; ger[i] = De(ex); }
                else { ui[i] = args[i]; ger[i] = args[i]; }
            }
            return new Msg(F(de, ui), De(de, ger));
        }

        /// <summary>Ausnahme mit Text (Message in der Sprache der Oberfläche, German für die Protokolldatei).</summary>
        public static TextException Fail(string de, params object[] args)
        {
            return new TextException(Both(de, args));
        }

        /// <summary>Deutsche Fassung einer Fehlermeldung für die Protokolldatei; Texte von Windows und .NET bleiben im Original.</summary>
        public static string De(Exception ex)
        {
            TextException t = ex as TextException;
            return t != null ? t.German : ex.Message;
        }

        /// <summary>Fehlermeldung in beiden Fassungen.</summary>
        public static Msg Of(Exception ex)
        {
            return new Msg(ex.Message, De(ex));
        }

        /// <summary>Fertiger Text der Oberfläche in beiden Fassungen: steht er genau so (ohne Platzhalter) in einer Tabelle,
        /// kommt die deutsche Fassung dazu, sonst bleibt er in beiden Fassungen gleich.</summary>
        public static Msg Known(string text)
        {
            if (text == null) return null;
            foreach (Language l in Languages)
            {
                if (l.Table == null) continue;
                foreach (KeyValuePair<string, string> p in l.Table)
                {
                    string de = p.Key;
                    int cut = de.IndexOf(ContextSeparator);
                    if (cut >= 0) de = de.Substring(cut + 1);
                    if (text == de || text == p.Value) return new Msg(text, de);
                }
            }
            return Msg.Plain(text);
        }

        /// <summary>Text in einer der vorhandenen Sprachen (z. B. um gespeicherte Statustexte beider Sprachen zu erkennen).</summary>
        public static bool IsAny(string de, string value)
        {
            if (value == de) return true;
            foreach (Language l in Languages)
            {
                string text;
                if (l.Table != null && l.Table.TryGetValue(de, out text) && value == text) return true;
            }
            return false;
        }
    }
}
