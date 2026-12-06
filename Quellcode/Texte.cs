// Fensterpositionen wiederherstellen – Texte der Oberfläche (Deutsch und Englisch)
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later
//
// Texte der Oberfläche in Deutsch und Englisch (Muster: WindowGrid 1.82, Wake on LAN 1.87). Neue Texte immer gleich in
// beiden Sprachen anlegen. Die Klasse heißt Texte (nicht Ui), weil Ui hier schon Farben, Schriften und Skalierung enthält
// (wie beim IT-Themensammler). Technische Details („Details“), Skripte und die Protokolldateien bleiben deutsch
// (Texte.German). Das Protokoll im Fenster erscheint in der eingestellten Sprache (ab 2.77, Regel vom 02.12.2026):
// Meldungen entstehen als Msg mit beiden Fassungen (Texte.Both); das Fenster zeigt Ui, die Protokolldatei bekommt De.
// Ausnahmen mit eigenen Texten tragen ihre deutsche Fassung mit (TextException, Texte.Fail, Texte.De).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Fensterpositionen
{
    public enum UiLanguage { DE, EN, Auto }

    public enum TextId
    {
        MoveAccessDenied,
        WindowsError,
        OtherWindow,
        EdgeNotMeasured,
        WindowNotMoved,
        CenteredOverMain,
        NoWindowOpenAndMove,
        WindowMinMax,
        PositionNotRead,
        PositionValueMissing,
        SavedSizeInvalid,
        NoWindowOpenFirst,
        StartedNoWindow,
        StartedPrefix,
        NewPositionNotChecked,
        WindowWrongPosition,
        PositionResult,
        NoWindowOpen,
        NamedWindowMinMax,
        WorkAreaNotRead,
        VisibleEdgeNotMeasured,
        NoWindowProgramFirst,
        DpiNotSet,
        RestoreFromMinMax,
        WorkAreaTooSmall,
        WindowDoesNotFit,
        WindowNotAligned,
        NewEdgeNotChecked,
        VCenterFailed,
        VCenterResult,
        HCenterFailed,
        HCenterResult,
        EdgeTop,
        EdgeBottom,
        EdgeLeft,
        EdgeRight,
        EdgeFailed,
        EdgeRounding,
        AboutTitle,
        VersionLabel,
        Developer,
        BuildDate,
        ColorScheme,
        DarkFollowsWindows,
        LightFollowsWindows,
        PositionsFolder,
        Manual,
        Backups,
        Logs,
        Close,
        Updates,
        Details,
        ShowLess,
        CheckNow,
        UpdateButton,
        ReleasePage,
        CheckAutomatically,
        UpdateAutomatically,
        UpdateAutomaticallyTip,
        CheckingGitHub,
        OnlyPrereleases,
        NoFinalVersion,
        CheckFailed,
        AddProgram,
        AddIntro,
        AddSearchHint,
        AddOnlyThisWindow,
        AddNameInList,
        Refresh,
        Add,
        AddAlreadyListed,
        AddSeveralWindows,
        AddPathUnreadable,
        OneTimeTitle,
        OneTimeIntro,
        PickWindow,
        NoWindowChosen,
        PickHint,
        OpenWindows,
        RecentlyAligned,
        NothingAlignedYet,
        PickCancelled,
        PickNow,
        WindowWord,
        ProcessUnreadable,
        WindowChosen,
        WindowGoneRefresh,
        UpdatingNothingAligned,
        WindowGone,
        PickAgain,
        HCenterButton,
        VCenterButton,
        ProgramColumn,
        EdgesTitle,
        EdgesIntro,
        SortTip,
        Measure,
        Defaults,
        Save,
        CycleNotePair,
        CycleNoteRing,
        AndWord,
        RefAtEdge,
        RefAtNeighbor,
        ScreenEdge,
        RightOf,
        LeftOf,
        Below,
        Above,
        NeighborNotOpen,
        UpToNeighbor,
        OverlapZero,
        MeasuredAll,
        MeasuredTaken,
        MeasuredNoEdge,
        DefaultsRestored,
        GapRange,
        EdgesSaved,
        ImportSettingsTitle,
        ArrangementCountOne,
        ArrangementCountMany,
        ImportIntro,
        ImportNetworkSwitch,
        ImportSpecialSwitch,
        CheckAll,
        Import,
        ImportStart,
        ImportWrites,
        ImportWritesWindowOnly,
        ImportBlockedLocal,
        ImportBlockedWindow,
        ImportKnown,
        ImportApproved,
        ImportNotCheckedLocal,
        ImportNotCheckedWindow,
        IndirectTarget,
        NetworkPath,
        SpecialCase,
        InGroup,
        EndProgramTitle,
        EndNotResponding,
        EndExplain,
        EndAlways,
        EndKeep,
        EndKill,
        RestoreButton,
        SavePositions,
        Automatic,
        SelectAll,
        SelectNone,
        Subtitle,
        AsAdmin,
        Programs,
        AlignLabel,
        ArrangementLabel,
        GapLabel,
        TipEdges,
        TipTop,
        TipBottom,
        TipLeft,
        TipRight,
        TipSave,
        TipRestore,
        TipHCenter,
        TipVCenter,
        TipAuto,
        TipArrangement,
        TipGap,
        MainHint,
        LogTitle,
        NavToggle,
        TipOneTime,
        Settings,
        NavUnpin,
        NavPin,
        ShowHidden,
        LanguageAutomatic,
        LanguageRestartNow,
        LanguageAfterRestart,
        RestartFailed,
        DiscardChanges,
        NotSavedTitle,
        LastChecked,
        VersionAvailable,
        NotCheckedYet,
        UpToDate,
        BusyOneTime,
        BusyOtherInstance,
        UpdatePostponed,
        UpdatePostponedShort,
        UpdateNotInstalledWait,
        NoZipInRelease,
        UpdateNotInstalledKeep,
        OldInstanceUnknown,
        OldInstanceInvalid,
        OldInstanceNoAccess,
        OldInstanceUnreadable,
        OldInstanceStillRunning,
        UpdateBarText,
        WillNotInstall,
        TipRepair,
        TipElevatedRestart,
        TipOpensReleasePage,
        TipOpensReleasePageShort,
        TipInstall,
        ChangesOnReleasePage,
        ChangesColon,
        UpdateRunning,
        ConfirmElevatedUpdate,
        OpenReleasePageQuestion,
        ConfirmUpdate,
        WaitingForWork,
        Downloading,
        SelectionInfo,
        NeighborUnchanged,
        NotSavedColon,
        SelectAtLeastOne,
        StatusNoEdges,
        StatusSkipped,
        StatusMeasuring,
        StatusMoreWindows,
        StatusServiceRestarted,
        StatusServiceError,
        StatusNotAligned,
        StatusAdded,
        StatusPositionSaved,
        RenameProgramMenu,
        GroupMenu,
        HideProgramMenu,
        RemoveProgramMenu,
        RenameGroupMenu,
        DissolveGroupMenu,
        CollapseAll,
        ExpandAll,
        SortUngrouped,
        SortGroup,
        SortAllGroups,
        SortByName,
        EdgesMenu,
        RenameProgramTitle,
        RenameProgramText,
        Rename,
        EnterName,
        MaxChars,
        NameTaken,
        NoGroup,
        NewGroupMenu,
        GroupExists,
        NewGroupTitle,
        NewGroupText,
        Create,
        RenameGroupTitle,
        ExportSettingsTitle,
        SettingsFilter,
        ExportFailed,
        FileCannotImport,
        ImportFailed,
        ImportedNoRestart,
        RemoveProgramText,
        RemoveProgramTitle,
        StatusWorking,
        StatusMovedAligned,
        StatusMoved,
        StatusRestoredStarted,
        StatusError,
        NewArrangementMenu,
        RenameMenu,
        DeleteMenu,
        DesktopShortcut,
        NoSpecialChars,
        NoLeadingChars,
        AlreadyExists,
        NewArrangementTitle,
        NewArrangementText,
        RenameArrangementTitle,
        DeleteArrangementText,
        DeleteArrangementTitle,
        ShortcutName,
        ShortcutDescription,
        ShortcutFailed,
        Cancel,
        Yes,
        No,
        Retry,
        Abort,
        Ignore,
        StatusReady,
        GroupTip,
        RowTip,
        GroupCountOne,
        GroupCountMany,
        GroupSelected,
        ShowInfo,
        ImportTooLarge,
        ImportNoJson,
        ImportEmpty,
        ImportUnknown,
        ImportTooManyPrograms,
        ImportDuplicateId,
        ImportArrangementsInvalid,
        ImportTooManyArrangements,
        SpecialRestartService,
        SpecialEndTask,
        SpecialForceKill,
        TargetRegistry,
        TargetFile,
        RegValueReserved,
        RegOutsideSoftware,
        RegKeyBlocked,
        PosFileInvalidPath,
        PosFileNetwork,
        PosFileNotJson,
        PosFileOutside,
        PosFileOwnFolder,
        PosFileBehindLink,
        NotStartedSuffix,
        AllowNetworkHint,
        ExeMissingEntry,
        ExeInvalidPath,
        ExeNotExe,
        ExeInNetwork,
        ExeBehindLink,
        NotReadSuffix,
        NotWrittenSuffix,
        TooManyRequests,
        NoConnection,
        NoResponse,
        NotReachable,
        ResponseUnreadable,
        NotSigned,
        SignatureUnreadable,
        SignatureInvalid,
        OtherUserText,
        ElevatedText,
        ResponseTooLarge,
        UpdateLargerThanExpected,
        FileTooLarge,
        InProjectFolder,
        ExplorerNoResponse,
        WhatUpdate,
        WhatRepair,
        WhatPostponed,
        UpdateTooLarge,
        DownloadIncomplete,
        DownloadDamaged,
        WhatNotStarted,
        WhatCancelled,
        PendingText,
        OpenDownloadPage,
        RepairQuestion,
        WithoutHashText,
        NoRepairInProject,
        CannotRepair,
        NoPowerShell,
        ScriptTooLong,
        InvalidUpdatePath,
        UpdateNow,
        Later,
        LogOldSettingsTaken,
        LogOldSettingsFailed,
        LogProgramListCreated,
        LogProgramListNoStart,
        LogStartValuesNotRead,
        ErrExeMissing,
        ErrTempUnreadable,
        ErrFileTooLarge,
        ErrBackupName,
        ErrRegKeyMissing,
        ErrRegValueMissing,
        ErrPosFieldMissing,
        ErrRegKindUnsupported,
        ErrListExpected,
        ErrTextListExpected,
        ErrValueKindMismatch,
        ErrRegKindUnsupportedNothing,
        ErrRegKindChanged,
        ErrRegKindMissing,
        ErrSavedValueInvalid,
        ErrRegPartlyWritten,
        ErrRegNotWritten,
        LogOneTime,
        LogStart,
        LogDark,
        LogLight,
        LogColorScheme,
        LogProgramsNotMigrated,
        LogPositions,
        LogPositionsArrangement,
        LogFile,
        LogNotInstalled,
        LogHiddenStart,
        LogUpdateInstalled,
        LogUpdateRestored,
        LogUpdateNotInstalled,
        LogLanguage,
        LogNavNotSaved,
        LogAdminCancelled,
        LogUpdateSettingNotSaved,
        LogNewVersion,
        LogRestartForUpdate,
        LogUpdatePostponed,
        LogUpdateNotInstalledColon,
        LogUpdateNoNewer,
        LogRestoringPrevious,
        LogDownloading,
        LogInstalling,
        LogInstallingAuto,
        LogAutoUpdatePostponed,
        LogUpdateFailed,
        LogAutoUpdateFailed,
        LogGapNotSaved,
        NoteAtNeighbor,
        LogAtNeighbor,
        LogNone,
        LogEdgesSaved,
        LogAlignFor,
        LogServiceRestarting,
        ErrAlignedServiceFailed,
        LogSaveHint,
        LogNotSavedEntry,
        LogAdded,
        LogAddedWindow,
        LogAddedNoPath,
        LogAddedNote,
        LogGroupsNotSaved,
        LogRenamed,
        LogNoGroup,
        LogToGroup,
        LogGroupRenamed,
        LogGroupDissolved,
        LogNotHidden,
        LogHidden,
        LogShowHiddenFailed,
        LogShownAgain,
        LogOrderNotSaved,
        LogSortedEachGroup,
        LogSortedNoGroup,
        LogSortedGroup,
        LogExported,
        LogImportFailed,
        LogImported,
        LogImportedBackup,
        LogNotRemoved,
        LogRemoved,
        ErrOtherRights,
        LogForeignProcesses,
        ErrNotClosedUnsafe,
        ErrNotClosed,
        ErrStillRunning,
        ErrTaskSchedulerMissing,
        ErrTaskNotFound,
        ErrTaskStillRunning,
        ErrTaskNotEnded,
        LogForceKillNo,
        LogForceKillAlways,
        LogForceKillOnce,
        LogForceKillNotSaved,
        LogServiceRestartedAfter,
        ErrRestoredServiceFailed,
        LogStartedCorrecting,
        ErrNoReadyWindow,
        LogCheckedAfterStart,
        ErrStartAlignNotConfirmed,
        ErrStartPhaseOpen,
        ErrWindowNotReady,
        ErrNoPosition,
        ErrNoWindowPosition,
        ErrMovedAlignFailed,
        LogAlignedAfter,
        LogDone,
        LogSelectionNotSaved,
        LogArrangementMissing,
        LogNoPositionsInArrangement,
        LogRestoreViaShortcut,
        LogArrangementsNotRead,
        LogArrangementNotLoaded,
        LogArrangementNotSwitched,
        LogArrangementActive,
        LogArrangementNotCreated,
        LogArrangementCreated,
        LogArrangementNotRenamed,
        LogArrangementRenamed,
        LogArrangementNotDeleted,
        LogArrangementDeleted,
        LogShortcutCreated,
        SettingsGeneral,
        SetLanguage,
        SetLanguageHint,
        SettingsHelp,
        SetManual,
        SetManualHint,
        OpenButton,
        SetLogs,
        SetLogsHint,
        SettingsWindow,
        SetRememberPosition,
        SetRememberPositionHint,
        SetDefaultSize,
        SetDefaultSizeHint,
        SetCheckHint,
        SettingsBackup,
        SetExport,
        SetExportHint,
        ExportButton,
        SetImport,
        SetImportHint,
        ImportButton,
        SetBackups,
        SetBackupsHint,
        SettingsSavedMessage,
        Exit,
        SettingsBusy,
        SettingsNotSaved,
        BuildTooltip,
        AutoCheckOff,
    }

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

    public static class Texte
    {
        private struct Translation
        {
            internal readonly string De, En;

            internal Translation(string de, string en)
            {
                De = de;
                En = en;
            }
        }

        private static volatile UiLanguage _language = ResolveLanguage(UiLanguage.Auto);
        private static readonly CultureInfo GermanCulture = CultureInfo.GetCultureInfo("de-DE");
        private static readonly CultureInfo EnglishCulture = CultureInfo.GetCultureInfo("en-GB");

        /// <summary>Sprache der Oberfläche (aufgelöst, nie Auto).</summary>
        public static UiLanguage Language
        {
            get { return _language; }
            set { _language = value == UiLanguage.Auto ? ResolveLanguage(value) : value; }
        }

        public static bool IsGerman { get { return _language == UiLanguage.DE; } }

        /// <summary>Wert der Einstellung („Auto“, „DE“, „EN“) lesen; Unbekanntes gilt als Automatisch.</summary>
        public static UiLanguage ParseLanguage(string value)
        {
            switch ((value ?? "").Trim().ToUpperInvariant())
            {
                case "DE": return UiLanguage.DE;
                case "EN": return UiLanguage.EN;
                default: return UiLanguage.Auto;
            }
        }

        /// <summary>Wert für die Einstellung („Auto“, „DE“, „EN“).</summary>
        public static string LanguageValue(UiLanguage language)
        {
            return language == UiLanguage.DE ? "DE" : language == UiLanguage.EN ? "EN" : "Auto";
        }

        /// <summary>Automatisch: Deutsch bei deutscher Windows-Anzeigesprache, sonst Englisch.</summary>
        public static UiLanguage ResolveLanguage(UiLanguage selection)
        {
            if (selection != UiLanguage.Auto) return selection;
            return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? UiLanguage.DE : UiLanguage.EN;
        }

        /// <summary>Name der Sprache für die Auswahl (in der eigenen Sprache).</summary>
        public static string LanguageName(UiLanguage language)
        {
            return language == UiLanguage.EN ? "English" : "Deutsch";
        }

        /// <summary>Anleitung je Sprache (beide im ZIP; Update- und Reparatur-Skript kennen beide als feste Ziele).</summary>
        public const string ManualGerman = "Anleitung.txt", ManualEnglish = "Manual.txt";

        /// <summary>
        /// Anleitung in der eingestellten Sprache: Deutsch = Anleitung.txt, sonst Manual.txt. Fehlt die Datei (z. B. nach dem
        /// ersten Update auf die zweisprachige Version, das noch das alte Update-Skript ausführt), die andere Sprache.
        /// </summary>
        public static string ManualPath
        {
            get
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                string path = Path.Combine(dir, IsGerman ? ManualGerman : ManualEnglish);
                if (File.Exists(path)) return path;
                string other = Path.Combine(dir, IsGerman ? ManualEnglish : ManualGerman);
                return File.Exists(other) ? other : path;
            }
        }

        /// <summary>Kultur für Datum und Zahlen in der eingestellten Sprache.</summary>
        public static CultureInfo Culture { get { return IsGerman ? GermanCulture : EnglishCulture; } }

        public static string Date(DateTime value)
        {
            return IsGerman ? value.ToString("dd.MM.yyyy", GermanCulture) : value.ToString("d MMM yyyy", EnglishCulture);
        }

        public static string DateTimeText(DateTime value)
        {
            return IsGerman ? value.ToString("dd.MM.yyyy HH:mm", GermanCulture) : value.ToString("d MMM yyyy HH:mm", EnglishCulture);
        }

        /// <summary>Immer Deutsch (Protokoll, technische Details).</summary>
        public static string German(TextId id)
        {
            return Catalog[id].De;
        }

        public static string German(TextId id, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, Catalog[id].De, args);
        }

        public static string Get(TextId id)
        {
            Translation t = Catalog[id];
            return _language == UiLanguage.EN ? t.En : t.De;
        }

        public static string Get(TextId id, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, Get(id), args);
        }

        /// <summary>Text in beiden Fassungen (Anzeige und Protokolldatei). Argumente vom Typ Msg und Exception werden je
        /// Fassung eingesetzt (Exception: Message bzw. die deutsche Fassung über De), alle anderen unverändert.</summary>
        public static Msg Both(TextId id, params object[] args)
        {
            if (args == null || args.Length == 0) return new Msg(Get(id), German(id));
            var ui = new object[args.Length];
            var de = new object[args.Length];
            for (int i = 0; i < args.Length; i++)
            {
                Msg m = args[i] as Msg;
                Exception ex = args[i] as Exception;
                if (m != null) { ui[i] = m.Ui; de[i] = m.De; }
                else if (ex != null) { ui[i] = ex.Message; de[i] = De(ex); }
                else { ui[i] = args[i]; de[i] = args[i]; }
            }
            return new Msg(Get(id, ui), German(id, de));
        }

        /// <summary>Ausnahme mit Text aus dem Katalog (Message in der Sprache der Oberfläche, German für die Protokolldatei).</summary>
        public static TextException Fail(TextId id, params object[] args)
        {
            return new TextException(Both(id, args));
        }

        /// <summary>Deutsche Fassung einer Fehlermeldung für die Protokolldatei; Texte von Windows und .NET bleiben im Original.</summary>
        public static string De(Exception ex)
        {
            TextException t = ex as TextException;
            return t != null ? t.German : ex.Message;
        }

        /// <summary>Fertiger Text der Oberfläche in beiden Fassungen: steht er genau so (ohne Platzhalter) im Katalog,
        /// kommt die deutsche Fassung dazu, sonst bleibt er in beiden Fassungen gleich.</summary>
        public static Msg Known(string text)
        {
            if (text == null) return null;
            foreach (Translation t in Catalog.Values)
                if (text == t.De || text == t.En) return new Msg(text, t.De);
            return Msg.Plain(text);
        }

        /// <summary>Fehlermeldung in beiden Fassungen.</summary>
        public static Msg Of(Exception ex)
        {
            return new Msg(ex.Message, De(ex));
        }

        /// <summary>Text in beiden Sprachen (z. B. um gespeicherte Statustexte beider Sprachen zu erkennen).</summary>
        public static bool IsAny(TextId id, string value)
        {
            Translation t = Catalog[id];
            return value == t.De || value == t.En;
        }

        private static readonly Dictionary<TextId, Translation> Catalog = new Dictionary<TextId, Translation>
        {
            { TextId.MoveAccessDenied, new Translation("Zugriff verweigert: Das Programm läuft vermutlich mit Administratorrechten. Fensterpositionen dann ebenfalls als Administrator starten (Schaltfläche „Als Administrator“ oder Rechtsklick > Als Administrator ausführen).", "Access denied: the program is probably running with administrator rights. Then start Fensterpositionen as administrator too (“Run as administrator” button or right-click > Run as administrator).") },
            { TextId.WindowsError, new Translation("Windows-Fehler {0}: {1}", "Windows error {0}: {1}") },
            { TextId.OtherWindow, new Translation("Weiteres Fenster", "Other window") },
            { TextId.EdgeNotMeasured, new Translation("Fensterkante konnte nicht gemessen werden.", "The window edge could not be measured.") },
            { TextId.WindowNotMoved, new Translation("Fenster konnte nicht verschoben werden.", "The window could not be moved.") },
            { TextId.CenteredOverMain, new Translation("mittig über dem Hauptfenster (links {0} px, rechts {1} px)", "centred over the main window (left {0} px, right {1} px)") },
            { TextId.NoWindowOpenAndMove, new Translation("Kein offenes Fenster gefunden. {0} zuerst öffnen und an die gewünschte Stelle schieben.", "No open window found. Open {0} first and move it to the desired position.") },
            { TextId.WindowMinMax, new Translation("Fenster ist minimiert oder maximiert. Bitte zuerst normal anzeigen.", "The window is minimised or maximised. Please restore it to normal first.") },
            { TextId.PositionNotRead, new Translation("Fensterposition konnte nicht gelesen werden.", "The window position could not be read.") },
            { TextId.PositionValueMissing, new Translation("Gespeicherter Positionswert fehlt: {0}", "Saved position value missing: {0}") },
            { TextId.SavedSizeInvalid, new Translation("Gespeicherte Fenstergröße ist ungültig.", "The saved window size is invalid.") },
            { TextId.NoWindowOpenFirst, new Translation("Kein offenes Fenster gefunden. {0} bitte zuerst öffnen.", "No open window found. Please open {0} first.") },
            { TextId.StartedNoWindow, new Translation("Programm gestartet, aber nach 30 Sekunden kein Fenster gefunden.", "Program started, but no window found after 30 seconds.") },
            { TextId.StartedPrefix, new Translation("Gestartet; ", "Started; ") },
            { TextId.NewPositionNotChecked, new Translation("Neue Fensterposition konnte nicht geprüft werden.", "The new window position could not be checked.") },
            { TextId.WindowWrongPosition, new Translation("Fenster steht nach dem Verschieben bei {0}, {1} statt {2}, {3}.", "After moving, the window is at {0}, {1} instead of {2}, {3}.") },
            { TextId.PositionResult, new Translation("Position {0}, {1} ({2} × {3})", "Position {0}, {1} ({2} × {3})") },
            { TextId.NoWindowOpen, new Translation("Kein offenes Fenster gefunden. {0} zuerst öffnen.", "No open window found. Open {0} first.") },
            { TextId.NamedWindowMinMax, new Translation("{0} ist minimiert oder maximiert. Bitte zuerst normal anzeigen.", "{0} is minimised or maximised. Please restore it to normal first.") },
            { TextId.WorkAreaNotRead, new Translation("Bildschirmfläche konnte nicht gelesen werden.", "The screen area could not be read.") },
            { TextId.VisibleEdgeNotMeasured, new Translation("Sichtbare Fensterkante konnte nicht gemessen werden.", "The visible window edge could not be measured.") },
            { TextId.NoWindowProgramFirst, new Translation("Kein offenes Fenster gefunden. Programm zuerst öffnen.", "No open window found. Open the program first.") },
            { TextId.DpiNotSet, new Translation("DPI-Modus konnte nicht gesetzt werden.", "The DPI mode could not be set.") },
            { TextId.RestoreFromMinMax, new Translation("Fenster zuerst aus der Minimierung/Maximierung wiederherstellen.", "Restore the window from minimised/maximised first.") },
            { TextId.WorkAreaTooSmall, new Translation("Arbeitsbereich ist zu klein.", "The work area is too small.") },
            { TextId.WindowDoesNotFit, new Translation("Fenster passt mit diesem Abstand nicht in den Arbeitsbereich. Bitte zuerst die Breite verkleinern oder vollständig auf einen Bildschirm verschieben.", "With this gap the window does not fit into the work area. Please reduce its width first or move it completely onto one screen.") },
            { TextId.WindowNotAligned, new Translation("Fenster konnte nicht ausgerichtet werden.", "The window could not be aligned.") },
            { TextId.NewEdgeNotChecked, new Translation("Neue Fensterkante konnte nicht geprüft werden.", "The new window edge could not be checked.") },
            { TextId.VCenterFailed, new Translation("Mitte senkrecht: nach Verschieben oben {0} und unten {1} Pixel.", "Vertical centre: after moving {0} pixels at the top and {1} at the bottom.") },
            { TextId.VCenterResult, new Translation("Mitte ↕: oben {0} px, unten {1} px", "Centre ↕: top {0} px, bottom {1} px") },
            { TextId.HCenterFailed, new Translation("Mitte: nach Verschieben links {0} und rechts {1} Pixel.", "Centre: after moving {0} pixels on the left and {1} on the right.") },
            { TextId.HCenterResult, new Translation("Mitte ↔: links {0} px, rechts {1} px", "Centre ↔: left {0} px, right {1} px") },
            { TextId.EdgeTop, new Translation("Oben", "Top") },
            { TextId.EdgeBottom, new Translation("Unten", "Bottom") },
            { TextId.EdgeLeft, new Translation("Links", "Left") },
            { TextId.EdgeRight, new Translation("Rechts", "Right") },
            { TextId.EdgeFailed, new Translation("{0}: nach Verschieben {1} Pixel statt {2}.", "{0}: {1} pixels after moving instead of {2}.") },
            { TextId.EdgeRounding, new Translation(" (Ziel {0}, Windows-Rundung)", " (target {0}, Windows rounding)") },
            { TextId.AboutTitle, new Translation("Info über {0}", "About {0}") },
            { TextId.VersionLabel, new Translation("Version {0}", "Version {0}") },
            { TextId.Developer, new Translation("Entwickler", "Developer") },
            { TextId.BuildDate, new Translation("Erstellt", "Built") },
            { TextId.ColorScheme, new Translation("Farbschema", "Colour scheme") },
            { TextId.DarkFollowsWindows, new Translation("dunkel (folgt Windows)", "dark (follows Windows)") },
            { TextId.LightFollowsWindows, new Translation("hell (folgt Windows)", "light (follows Windows)") },
            { TextId.PositionsFolder, new Translation("Positionen", "Positions") },
            { TextId.Manual, new Translation("Anleitung", "Manual") },
            { TextId.Backups, new Translation("Sicherungen", "Backups") },
            { TextId.Logs, new Translation("Protokolle", "Logs") },
            { TextId.Close, new Translation("Schließen", "Close") },
            { TextId.Updates, new Translation("Updates", "Updates") },
            { TextId.Details, new Translation("Details", "Details") },
            { TextId.ShowLess, new Translation("Weniger", "Less") },
            { TextId.CheckNow, new Translation("Jetzt prüfen", "Check now") },
            { TextId.UpdateButton, new Translation("Aktualisieren", "Update") },
            { TextId.ReleasePage, new Translation("Release-Seite", "Release page") },
            { TextId.CheckAutomatically, new Translation("Automatisch prüfen", "Check automatically") },
            { TextId.UpdateAutomatically, new Translation("Automatisch aktualisieren", "Update automatically") },
            { TextId.UpdateAutomaticallyTip, new Translation("Eine neue Version ohne Rückfrage installieren, sobald {0} nicht beschäftigt ist. {0} startet danach von selbst neu.", "Install a new version without asking as soon as {0} is not busy. {0} then restarts by itself.") },
            { TextId.CheckingGitHub, new Translation("Prüfe auf GitHub …", "Checking GitHub …") },
            { TextId.OnlyPrereleases, new Translation("Nur Vorabversionen", "Pre-releases only") },
            { TextId.NoFinalVersion, new Translation("Noch keine fertige Version.", "No final version yet.") },
            { TextId.CheckFailed, new Translation("Prüfung nicht möglich", "Check not possible") },
            { TextId.AddProgram, new Translation("Programm hinzufügen", "Add program") },
            { TextId.AddIntro, new Translation("Wähle ein geöffnetes Fenster. Gespeichert wird nur seine Position und Größe – das Programm wird dafür nicht beendet.", "Choose an open window. Only its position and size are saved – the program is not closed for this.") },
            { TextId.AddSearchHint, new Translation("Suchen – Fenstertitel oder Programm, z.B. Steam", "Search – window title or program, e.g. Steam") },
            { TextId.AddOnlyThisWindow, new Translation("Nur das Fenster „{0}“ (für Programme mit mehreren Fenstern, z.B. Steam und Freundesliste)", "Only the window “{0}” (for programs with several windows, e.g. Steam and friends list)") },
            { TextId.AddNameInList, new Translation("Name in der Liste", "Name in the list") },
            { TextId.Refresh, new Translation("Aktualisieren", "Refresh") },
            { TextId.Add, new Translation("Hinzufügen", "Add") },
            { TextId.AddAlreadyListed, new Translation(" · schon in der Liste – nur mit Fenstertitel", " · already in the list – only with window title") },
            { TextId.AddSeveralWindows, new Translation(" · mehrere Fenster", " · several windows") },
            { TextId.AddPathUnreadable, new Translation(" · Pfad nicht lesbar (Administrator?)", " · path not readable (administrator?)") },
            { TextId.OneTimeTitle, new Translation("Einmalig ausrichten", "Align once") },
            { TextId.OneTimeIntro, new Translation("Ein beliebiges offenes Fenster anklicken oder unten in der Liste wählen, dann die Richtung anklicken. Es wird nicht in die Liste der Programme aufgenommen und nichts gespeichert.", "Click any open window or choose one in the list below, then click the direction. It is not added to the list of programs and nothing is saved.") },
            { TextId.PickWindow, new Translation("Fenster anklicken", "Click window") },
            { TextId.NoWindowChosen, new Translation("Noch kein Fenster gewählt", "No window chosen yet") },
            { TextId.PickHint, new Translation("„Fenster anklicken“ und danach auf das gewünschte Fenster klicken – oder unten in der Liste wählen", "Click “Click window” and then the desired window – or choose one in the list below") },
            { TextId.OpenWindows, new Translation("Offene Fenster", "Open windows") },
            { TextId.RecentlyAligned, new Translation("Zuletzt ausgerichtet", "Recently aligned") },
            { TextId.NothingAlignedYet, new Translation("Noch nichts ausgerichtet.", "Nothing aligned yet.") },
            { TextId.PickCancelled, new Translation("Auswahl abgebrochen.", "Selection cancelled.") },
            { TextId.PickNow, new Translation("Jetzt auf das gewünschte Fenster klicken … (Esc = abbrechen)", "Now click the desired window … (Esc = cancel)") },
            { TextId.WindowWord, new Translation("Fenster", "Window") },
            { TextId.ProcessUnreadable, new Translation("Prozess nicht lesbar", "Process not readable") },
            { TextId.WindowChosen, new Translation("Fenster gewählt – jetzt die Richtung anklicken. Mehrere Richtungen nacheinander ergänzen sich.", "Window chosen – now click the direction. Several directions one after another add up.") },
            { TextId.WindowGoneRefresh, new Translation("Das Fenster ist nicht mehr geöffnet – „Aktualisieren“ lädt die Liste neu.", "The window is no longer open – “Refresh” reloads the list.") },
            { TextId.UpdatingNothingAligned, new Translation("{0} wird gerade aktualisiert – nichts ausgerichtet.", "{0} is being updated – nothing aligned.") },
            { TextId.WindowGone, new Translation("Das Fenster ist nicht mehr geöffnet", "The window is no longer open") },
            { TextId.PickAgain, new Translation("Bitte erneut „Fenster anklicken“ oder ein Fenster in der Liste wählen.", "Please click “Click window” again or choose a window in the list.") },
            { TextId.HCenterButton, new Translation("↔ Mitte", "↔ Centre") },
            { TextId.VCenterButton, new Translation("↕ Mitte", "↕ Centre") },
            { TextId.ProgramColumn, new Translation("Programm", "Program") },
            { TextId.EdgesTitle, new Translation("Kanten je Programm", "Edges per program") },
            { TextId.EdgesIntro, new Translation("Angehakte Kanten werden ausgerichtet, nicht angehakte bleiben, wie sie sind. Neben dem Haken steht der Abstand in px: leer = allgemeiner Abstand ({0} px), sonst gilt die Zahl nur für dieses Programm. Darunter steht, wovon der Abstand gilt: vom Bildschirmrand oder von einem Nachbarprogramm (anklicken zum Ändern). „Messen“ übernimmt die aktuellen Abstände des offenen Fensters für die angehakten Kanten.\r\n„Automatisch“ richtet alle angehakten Kanten zusammen aus (Oben + Unten = volle Höhe, Links + Rechts = volle Breite). Die Vorgabe steht in der Programmliste; selbst hinzugefügte Programme haben keine.", "Checked edges are aligned, unchecked ones stay as they are. Next to the check box is the gap in px: empty = general gap ({0} px), otherwise the number applies to this program only. Below it you see what the gap refers to: the screen edge or a neighbouring program (click to change). “Measure” takes the current gaps of the open window for the checked edges.\r\n“Automatic” aligns all checked edges together (Top + Bottom = full height, Left + Right = full width). The default is in the program list; programs you added yourself have none.") },
            { TextId.SortTip, new Translation("Klicken zum Sortieren: Name A–Z, Name Z–A, Reihenfolge der Programmliste", "Click to sort: name A–Z, name Z–A, order of the program list") },
            { TextId.Measure, new Translation("Messen", "Measure") },
            { TextId.Defaults, new Translation("Standard", "Defaults") },
            { TextId.Save, new Translation("Speichern", "Save") },
            { TextId.CycleNotePair, new Translation("Hinweis: {0} beziehen sich gegenseitig (orange markiert). Beim Ausrichten zählt dann die Lage, die das andere Fenster gerade hat.", "Note: {0} refer to each other (marked orange). When aligning, the current position of the other window counts.") },
            { TextId.CycleNoteRing, new Translation("Hinweis: {0} beziehen sich im Kreis aufeinander (orange markiert). Beim Ausrichten zählt dann die Lage, die das andere Fenster gerade hat.", "Note: {0} refer to each other in a circle (marked orange). When aligning, the current position of the other window counts.") },
            { TextId.AndWord, new Translation(" und ", " and ") },
            { TextId.RefAtEdge, new Translation("am Rand ▾", "at the edge ▾") },
            { TextId.RefAtNeighbor, new Translation("an {0} ▾", "at {0} ▾") },
            { TextId.ScreenEdge, new Translation("Bildschirmrand", "Screen edge") },
            { TextId.RightOf, new Translation("rechts neben {0}", "right of {0}") },
            { TextId.LeftOf, new Translation("links neben {0}", "left of {0}") },
            { TextId.Below, new Translation("unter {0}", "below {0}") },
            { TextId.Above, new Translation("über {0}", "above {0}") },
            { TextId.NeighborNotOpen, new Translation("{0}: {1} ist nicht offen", "{0}: {1} is not open") },
            { TextId.UpToNeighbor, new Translation(" bis {0}", " to {0}") },
            { TextId.OverlapZero, new Translation(" (überlappt, 0 gesetzt)", " (overlaps, set to 0)") },
            { TextId.MeasuredAll, new Translation("oben {0}, unten {1}, links {2}, rechts {3} px", "top {0}, bottom {1}, left {2}, right {3} px") },
            { TextId.MeasuredTaken, new Translation("{0} gemessen ({1} zum Rand) – übernommen: {2}.", "{0} measured ({1} to the edge) – taken: {2}.") },
            { TextId.MeasuredNoEdge, new Translation("{0} gemessen ({1}). Keine Kante angehakt – zuerst die Kanten anhaken, die übernommen werden sollen.", "{0} measured ({1}). No edge checked – first check the edges that should be taken.") },
            { TextId.DefaultsRestored, new Translation("Vorgaben wiederhergestellt (erst mit „Speichern“ übernommen).", "Defaults restored (applied only with “Save”).") },
            { TextId.GapRange, new Translation("{0}, {1}: Abstand 0 bis {2} px", "{0}, {1}: gap 0 to {2} px") },
            { TextId.EdgesSaved, new Translation("Gespeichert – gilt ab jetzt für „Wiederherstellen“ und das Ausrichten.", "Saved – applies from now on to “Restore” and aligning.") },
            { TextId.ImportSettingsTitle, new Translation("Einstellungen importieren", "Import settings") },
            { TextId.ArrangementCountOne, new Translation("{0} Anordnung", "{0} arrangement") },
            { TextId.ArrangementCountMany, new Translation("{0} Anordnungen", "{0} arrangements") },
            { TextId.ImportIntro, new Translation("„{0}“: {1}, {2}. Programmliste, Positionen, Kanten und Anordnungen werden ersetzt; Update-Einstellungen, Navigation und Sprache bleiben wie auf diesem PC. Startbefehl und Schreibziel eines Programms gelten nur, wenn sie schon so auf diesem PC stehen oder hier angehakt sind – sonst bleiben die Angaben dieses PCs bzw. nur die Fensterposition. Die bisherigen Einstellungen werden vorher gesichert, danach startet {3} neu.", "“{0}”: {1}, {2}. The program list, positions, edges and arrangements are replaced; update settings, navigation and language stay as on this PC. A program’s start command and write target apply only if they are already set like this on this PC or are checked here – otherwise this PC’s settings or only the window position are kept. The previous settings are backed up first, then {3} restarts.") },
            { TextId.ImportNetworkSwitch, new Translation("Programme mit Netzwerkpfad oder indirektem Ziel übernehmen ({0}) – Windows meldet sich dabei eventuell mit deinem Benutzerkonto am Server an", "Import programs with a network path or indirect target ({0}) – Windows may sign in to the server with your user account") },
            { TextId.ImportSpecialSwitch, new Translation("Sonderfälle freigegebener Programme übernehmen ({0}) – Dienst neu starten, geplante Aufgabe beenden", "Import special cases of approved programs ({0}) – restart service, end scheduled task") },
            { TextId.CheckAll, new Translation("Alle anhaken", "Check all") },
            { TextId.Import, new Translation("Importieren", "Import") },
            { TextId.ImportStart, new Translation("Start: {0}", "Start: {0}") },
            { TextId.ImportWrites, new Translation("Schreibt: {0}", "Writes: {0}") },
            { TextId.ImportWritesWindowOnly, new Translation("Schreibt: nur Fensterposition", "Writes: window position only") },
            { TextId.ImportBlockedLocal, new Translation("Nicht zugelassen: {0} – es bleiben die Angaben dieses PCs.", "Not permitted: {0} – this PC’s settings are kept.") },
            { TextId.ImportBlockedWindow, new Translation("Nicht zugelassen: {0} – nur die Fensterposition wird übernommen.", "Not permitted: {0} – only the window position is imported.") },
            { TextId.ImportKnown, new Translation("Wie auf diesem PC.", "As on this PC.") },
            { TextId.ImportApproved, new Translation("Freigegeben: Startbefehl und Schreibziel aus der Datei.", "Approved: start command and write target from the file.") },
            { TextId.ImportNotCheckedLocal, new Translation("Nicht angehakt: Startbefehl und Schreibziel bleiben wie auf diesem PC.", "Not checked: start command and write target stay as on this PC.") },
            { TextId.ImportNotCheckedWindow, new Translation("Nicht angehakt: nur Name, Gruppe und Fensterposition – kein Start, kein Schreibziel.", "Not checked: only name, group and window position – no start, no write target.") },
            { TextId.IndirectTarget, new Translation("Indirektes Ziel", "Indirect target") },
            { TextId.NetworkPath, new Translation("Netzwerkpfad", "Network path") },
            { TextId.SpecialCase, new Translation("Sonderfall: {0}", "Special case: {0}") },
            { TextId.InGroup, new Translation(" (Gruppe {0})", " (group {0})") },
            { TextId.EndProgramTitle, new Translation("Programm beenden", "Close program") },
            { TextId.EndNotResponding, new Translation("„{0}“ reagiert nicht auf das normale Schließen.", "“{0}” does not respond to normal closing.") },
            { TextId.EndExplain, new Translation("Damit die Position gespeichert bzw. wiederhergestellt werden kann, muss das Programm beendet sein. „Beenden“ beendet genau diese Prozesse ({0}.exe, PID {1}); ungespeicherte Daten darin gehen verloren. „Immer ohne Rückfrage“ merkt sich das für dieses Programm (\"ForceKill\" in Positionen.json).", "To save or restore the position, the program must be closed. “Close” ends exactly these processes ({0}.exe, PID {1}); unsaved data in them is lost. “Always without asking” remembers this for this program (\"ForceKill\" in Positionen.json).") },
            { TextId.EndAlways, new Translation("Immer ohne Rückfrage", "Always without asking") },
            { TextId.EndKeep, new Translation("Nicht beenden", "Don’t close") },
            { TextId.EndKill, new Translation("Beenden", "Close") },
            { TextId.RestoreButton, new Translation("Wiederherstellen", "Restore") },
            { TextId.SavePositions, new Translation("Positionen speichern", "Save positions") },
            { TextId.Automatic, new Translation("Automatisch", "Automatic") },
            { TextId.SelectAll, new Translation("Alle auswählen", "Select all") },
            { TextId.SelectNone, new Translation("Auswahl aufheben", "Clear selection") },
            { TextId.Subtitle, new Translation("Fenster sichern, ausrichten und wiederherstellen", "Save, align and restore windows") },
            { TextId.AsAdmin, new Translation("Als Administrator", "As administrator") },
            { TextId.Programs, new Translation("Programme", "Programs") },
            { TextId.AlignLabel, new Translation("Ausrichten", "Align") },
            { TextId.ArrangementLabel, new Translation("Anordnung", "Arrangement") },
            { TextId.GapLabel, new Translation("Abstand", "Gap") },
            { TextId.TipEdges, new Translation("Je Programm festlegen, welche Kanten ausgerichtet werden", "Set per program which edges are aligned") },
            { TextId.TipTop, new Translation("Ausgewählte Fenster an die Oberkante des Arbeitsbereichs setzen", "Move the selected windows to the top edge of the work area") },
            { TextId.TipBottom, new Translation("Ausgewählte Fenster an die Unterkante des Arbeitsbereichs setzen (z.B. über die Taskleiste)", "Move the selected windows to the bottom edge of the work area (e.g. above the taskbar)") },
            { TextId.TipLeft, new Translation("Ausgewählte Fenster an den linken Rand setzen", "Move the selected windows to the left edge") },
            { TextId.TipRight, new Translation("Ausgewählte Fenster an den rechten Rand setzen", "Move the selected windows to the right edge") },
            { TextId.TipSave, new Translation("Lage, Größe und Bildschirm der ausgewählten Fenster merken.\r\nNötig für alles, was unter „Kanten je Programm“ nicht angehakt ist (z.B. die Breite bei nur Oben/Unten),\r\nund für Programme ohne angehakte Kante.", "Remember position, size and screen of the selected windows.\r\nNeeded for everything not checked under “Edges per program” (e.g. the width with only Top/Bottom),\r\nand for programs without a checked edge.") },
            { TextId.TipRestore, new Translation("Gespeicherte Lage, Größe und Bildschirm wiederherstellen,\r\ndanach die angehakten Kanten aus „Kanten je Programm“ ausrichten.", "Restore the saved position, size and screen,\r\nthen align the checked edges from “Edges per program”.") },
            { TextId.TipHCenter, new Translation("Ausgewählte Fenster waagerecht mittig setzen (gleicher Abstand links und rechts)", "Centre the selected windows horizontally (same gap left and right)") },
            { TextId.TipVCenter, new Translation("Ausgewählte Fenster senkrecht mittig setzen (gleicher Abstand oben und unten)", "Centre the selected windows vertically (same gap top and bottom)") },
            { TextId.TipAuto, new Translation("Alle angehakten Kanten aus „Kanten je Programm“ auf einmal ausrichten\r\n(Oben + Unten = volle Höhe, Links + Rechts = volle Breite, ↔/↕ Mitte = mittig)", "Align all checked edges from “Edges per program” at once\r\n(Top + Bottom = full height, Left + Right = full width, ↔/↕ Centre = centred)") },
            { TextId.TipArrangement, new Translation("Anordnung wählen, neu anlegen, umbenennen oder löschen.\r\nJede Anordnung hat eigene Positionen und Kanten; Programmliste und Gruppen gelten für alle.", "Choose, create, rename or delete an arrangement.\r\nEach arrangement has its own positions and edges; the program list and groups apply to all.") },
            { TextId.TipGap, new Translation("Abstand der sichtbaren Fensterkante zum Rand in Bildschirmpixeln (Standard 18)", "Gap between the visible window edge and the screen edge in screen pixels (default 18)") },
            { TextId.MainHint, new Translation("„Positionen speichern“ merkt sich Lage, Größe und Bildschirm; „Wiederherstellen“ setzt sie zurück und richtet danach die Kanten aus „Kanten je Programm“ aus.\r\nProgramme mit Einstellungsdatei oder Registry werden dafür beendet und neu gestartet; die übrigen bleiben offen.\r\nZiehen verschiebt ein Programm (auch in eine Gruppe); Rechtsklick: Gruppe, sortieren, ausblenden oder entfernen.", "“Save positions” remembers position, size and screen; “Restore” sets them back and then aligns the edges from “Edges per program”.\r\nPrograms with a settings file or registry entries are closed and restarted for this; the others stay open.\r\nDragging moves a program (also into a group); right-click: group, sort, hide or remove.") },
            { TextId.LogTitle, new Translation("Protokoll", "Log") },
            { TextId.NavToggle, new Translation("Navigation aus- bzw. einklappen", "Expand or collapse navigation") },
            { TextId.TipOneTime, new Translation("Ein beliebiges offenes Fenster anklicken und einmalig ausrichten\r\n(wird nicht in die Liste aufgenommen, nichts wird gespeichert)", "Click any open window and align it once\r\n(it is not added to the list, nothing is saved)") },
            { TextId.Settings, new Translation("Einstellungen", "Settings") },
            { TextId.NavUnpin, new Translation("Navigation lösen (einklappbar)", "Unpin navigation (collapsible)") },
            { TextId.NavPin, new Translation("Navigation anpinnen", "Pin navigation") },
            { TextId.ShowHidden, new Translation("Ausgeblendete wieder anzeigen ({0})", "Show hidden programs again ({0})") },
            { TextId.LanguageAutomatic, new Translation("Automatisch ({0})", "Automatic ({0})") },
            { TextId.LanguageRestartNow, new Translation("Die neue Sprache gilt nach einem Neustart von {0}. Jetzt neu starten?", "The new language applies after {0} restarts. Restart now?") },
            { TextId.LanguageAfterRestart, new Translation("Die neue Sprache gilt nach dem nächsten Start.", "The new language applies from the next start.") },
            { TextId.RestartFailed, new Translation("{0} konnte nicht neu gestartet werden.", "{0} could not be restarted.") },
            { TextId.DiscardChanges, new Translation("Die Änderungen auf der Seite „{0}“ sind noch nicht gespeichert.\r\n\r\nÄnderungen verwerfen?", "The changes on the page “{0}” have not been saved yet.\r\n\r\nDiscard changes?") },
            { TextId.NotSavedTitle, new Translation("Nicht gespeichert", "Not saved") },
            { TextId.LastChecked, new Translation("Zuletzt geprüft {0}", "Last checked {0}") },
            { TextId.VersionAvailable, new Translation("Version {0} verfügbar", "Version {0} available") },
            { TextId.NotCheckedYet, new Translation("Noch nicht geprüft", "Not checked yet") },
            { TextId.UpToDate, new Translation("Aktuell", "Up to date") },
            { TextId.BusyOneTime, new Translation("Es läuft noch ein einmaliges Ausrichten.", "A one-time alignment is still running.") },
            { TextId.BusyOtherInstance, new Translation("{0} ist noch in einem weiteren Fenster geöffnet oder stellt gerade per Verknüpfung wieder her.", "{0} is still open in another window or is currently restoring via a shortcut.") },
            { TextId.UpdatePostponed, new Translation("Das Update wurde verschoben: {0}\r\n\r\nBitte später erneut versuchen.", "The update was postponed: {0}\r\n\r\nPlease try again later.") },
            { TextId.UpdatePostponedShort, new Translation("Update verschoben: {0}", "Update postponed: {0}") },
            { TextId.UpdateNotInstalledWait, new Translation("Update nicht installiert – {0}\r\n\r\nBitte {1} vollständig beenden, neu starten und dann aktualisieren.", "Update not installed – {0}\r\n\r\nPlease close {1} completely, start it again and then update.") },
            { TextId.NoZipInRelease, new Translation("Im Release ist keine passende ZIP-Datei.", "The release contains no matching ZIP file.") },
            { TextId.UpdateNotInstalledKeep, new Translation("Update nicht installiert – Fensterpositionen läuft in der bisherigen Version weiter.", "Update not installed – Fensterpositionen keeps running in the previous version.") },
            { TextId.OldInstanceUnknown, new Translation("Die vorherige Instanz ist unbekannt (Start ohne Prozess-ID).", "The previous instance is unknown (started without a process ID).") },
            { TextId.OldInstanceInvalid, new Translation("Ungültige Prozess-ID der vorherigen Instanz.", "Invalid process ID of the previous instance.") },
            { TextId.OldInstanceNoAccess, new Translation("Kein Zugriff auf die vorherige Instanz (Windows-Fehler {0}).", "No access to the previous instance (Windows error {0}).") },
            { TextId.OldInstanceUnreadable, new Translation("Zustand der vorherigen Instanz nicht lesbar (Windows-Fehler {0}).", "State of the previous instance not readable (Windows error {0}).") },
            { TextId.OldInstanceStillRunning, new Translation("Die vorherige Instanz läuft nach {0} Sekunden noch.", "The previous instance is still running after {0} seconds.") },
            { TextId.UpdateBarText, new Translation("Neue Version {0} verfügbar – installiert ist {1}.", "New version {0} available – installed is {1}.") },
            { TextId.WillNotInstall, new Translation("{0} installiert dieses Update nicht: {1}", "{0} will not install this update: {1}") },
            { TextId.TipRepair, new Translation("Ein Klick stellt die vorherige Version wieder her.", "One click restores the previous version.") },
            { TextId.TipElevatedRestart, new Translation("{0} läuft mit Administratorrechten.\r\nEin Klick startet es mit normalen Rechten neu und installiert dann das Update.", "{0} is running with administrator rights.\r\nOne click restarts it with normal rights and then installs the update.") },
            { TextId.TipOpensReleasePage, new Translation("Klick öffnet stattdessen die Release-Seite.", "A click opens the release page instead.") },
            { TextId.TipOpensReleasePageShort, new Translation("Klick öffnet die Release-Seite.", "A click opens the release page.") },
            { TextId.TipInstall, new Translation("Signiertes Update laden, Programm beenden, EXE und Anleitung ersetzen und neu starten.\r\nGespeicherte Positionen und Einstellungen bleiben erhalten.", "Download the signed update, close the program, replace the EXE and manual and restart.\r\nSaved positions and settings are kept.") },
            { TextId.ChangesOnReleasePage, new Translation("Die Änderungen stehen auf der Release-Seite.", "The changes are listed on the release page.") },
            { TextId.ChangesColon, new Translation("Änderungen:", "Changes:") },
            { TextId.UpdateRunning, new Translation("Ein Update läuft bereits.", "An update is already running.") },
            { TextId.ConfirmElevatedUpdate, new Translation("{0} läuft gerade mit Administratorrechten. Für das Update startet {0} mit normalen Rechten neu und installiert dann Version {1}.\r\nEinstellungen bleiben erhalten.\r\n\r\nJetzt aktualisieren?", "{0} is currently running with administrator rights. For the update, {0} restarts with normal rights and then installs version {1}.\r\nSettings are kept.\r\n\r\nUpdate now?") },
            { TextId.OpenReleasePageQuestion, new Translation("Release-Seite auf GitHub öffnen?", "Open the release page on GitHub?") },
            { TextId.ConfirmUpdate, new Translation("{0} wird beendet, auf Version {1} aktualisiert und neu gestartet. Einstellungen bleiben erhalten.\r\n\r\nJetzt aktualisieren?", "{0} will be closed, updated to version {1} and restarted. Settings are kept.\r\n\r\nUpdate now?") },
            { TextId.WaitingForWork, new Translation("Warte auf laufende Vorgänge …", "Waiting for running tasks …") },
            { TextId.Downloading, new Translation("Lade Version {0} … {1} %", "Downloading version {0} … {1} %") },
            { TextId.SelectionInfo, new Translation("{0} von {1} ausgewählt", "{0} of {1} selected") },
            { TextId.NeighborUnchanged, new Translation("{0} unverändert ({1} ist nicht offen)", "{0} unchanged ({1} is not open)") },
            { TextId.NotSavedColon, new Translation("Nicht gespeichert:", "Not saved:") },
            { TextId.SelectAtLeastOne, new Translation("Bitte mindestens ein Programm auswählen.", "Please select at least one program.") },
            { TextId.StatusNoEdges, new Translation("Keine Kanten festgelegt", "No edges set") },
            { TextId.StatusSkipped, new Translation("Ausrichten übersprungen", "Alignment skipped") },
            { TextId.StatusMeasuring, new Translation("Fensterkante wird gemessen …", "Measuring window edge …") },
            { TextId.StatusMoreWindows, new Translation("{0} weitere(s) Fenster", "{0} more window(s)") },
            { TextId.StatusServiceRestarted, new Translation("Dienst neu gestartet", "service restarted") },
            { TextId.StatusServiceError, new Translation("Ausgerichtet; Dienstfehler – siehe Protokoll", "Aligned; service error – see log") },
            { TextId.StatusNotAligned, new Translation("Nicht ausgerichtet – siehe Protokoll", "Not aligned – see log") },
            { TextId.StatusAdded, new Translation("Hinzugefügt – Position noch nicht gespeichert", "Added – position not saved yet") },
            { TextId.StatusPositionSaved, new Translation("Position gespeichert", "Position saved") },
            { TextId.RenameProgramMenu, new Translation("„{0}“ umbenennen …", "Rename “{0}” …") },
            { TextId.GroupMenu, new Translation("Gruppe …", "Group …") },
            { TextId.HideProgramMenu, new Translation("„{0}“ ausblenden", "Hide “{0}”") },
            { TextId.RemoveProgramMenu, new Translation("„{0}“ entfernen …", "Remove “{0}” …") },
            { TextId.RenameGroupMenu, new Translation("Gruppe „{0}“ umbenennen …", "Rename group “{0}” …") },
            { TextId.DissolveGroupMenu, new Translation("Gruppe „{0}“ auflösen", "Dissolve group “{0}”") },
            { TextId.CollapseAll, new Translation("Alle Gruppen einklappen", "Collapse all groups") },
            { TextId.ExpandAll, new Translation("Alle Gruppen ausklappen", "Expand all groups") },
            { TextId.SortUngrouped, new Translation("Programme ohne Gruppe nach Name sortieren", "Sort programs without a group by name") },
            { TextId.SortGroup, new Translation("Gruppe „{0}“ nach Name sortieren", "Sort group “{0}” by name") },
            { TextId.SortAllGroups, new Translation("Alle Gruppen einzeln nach Name sortieren", "Sort each group by name") },
            { TextId.SortByName, new Translation("Nach Name sortieren", "Sort by name") },
            { TextId.EdgesMenu, new Translation("Kanten je Programm …", "Edges per program …") },
            { TextId.RenameProgramTitle, new Translation("Programm umbenennen", "Rename program") },
            { TextId.RenameProgramText, new Translation("Nur der Name in der Liste ändert sich; Positionen, Kanten und Gruppe bleiben.", "Only the name in the list changes; positions, edges and group stay.") },
            { TextId.Rename, new Translation("Umbenennen", "Rename") },
            { TextId.EnterName, new Translation("Bitte einen Namen eingeben.", "Please enter a name.") },
            { TextId.MaxChars, new Translation("Höchstens {0} Zeichen.", "{0} characters at most.") },
            { TextId.NameTaken, new Translation("Diesen Namen hat schon ein anderes Programm.", "Another program already has this name.") },
            { TextId.NoGroup, new Translation("Ohne Gruppe", "No group") },
            { TextId.NewGroupMenu, new Translation("Neue Gruppe …", "New group …") },
            { TextId.GroupExists, new Translation("Diese Gruppe gibt es schon.", "This group already exists.") },
            { TextId.NewGroupTitle, new Translation("Neue Gruppe", "New group") },
            { TextId.NewGroupText, new Translation("„{0}“ kommt in die neue Gruppe. Weitere Programme per Rechtsklick › „Gruppe …“ oder durch Ziehen hinzufügen.", "“{0}” goes into the new group. Add more programs via right-click › “Group …” or by dragging.") },
            { TextId.Create, new Translation("Anlegen", "Create") },
            { TextId.RenameGroupTitle, new Translation("Gruppe umbenennen", "Rename group") },
            { TextId.ExportSettingsTitle, new Translation("Einstellungen exportieren", "Export settings") },
            { TextId.SettingsFilter, new Translation("Einstellungen (*.json)|*.json", "Settings (*.json)|*.json") },
            { TextId.ExportFailed, new Translation("Die Einstellungen konnten nicht exportiert werden.", "The settings could not be exported.") },
            { TextId.FileCannotImport, new Translation("Die Datei kann nicht importiert werden.", "The file cannot be imported.") },
            { TextId.ImportFailed, new Translation("Die Einstellungen konnten nicht importiert werden.", "The settings could not be imported.") },
            { TextId.ImportedNoRestart, new Translation("Die Einstellungen sind importiert, aber {0} konnte nicht neu gestartet werden. Bitte von Hand starten.", "The settings have been imported, but {0} could not be restarted. Please start it manually.") },
            { TextId.RemoveProgramText, new Translation("„{0}“ wird aus der Programmliste in Positionen.json gelöscht, ebenso die gespeicherte Position und die Kanten-Einstellungen dieser Anordnung. Das Programm selbst bleibt unverändert.\r\n\r\nNur vorübergehend aus der Liste nehmen: „Ausblenden“ verwenden.\r\n\r\n„{0}“ entfernen?", "“{0}” will be deleted from the program list in Positionen.json, together with the saved position and the edge settings of this arrangement. The program itself stays unchanged.\r\n\r\nTo take it out of the list only temporarily, use “Hide”.\r\n\r\nRemove “{0}”?") },
            { TextId.RemoveProgramTitle, new Translation("Programm entfernen", "Remove program") },
            { TextId.StatusWorking, new Translation("Wird bearbeitet …", "Working …") },
            { TextId.StatusMovedAligned, new Translation("Fenster verschoben und ausgerichtet", "Window moved and aligned") },
            { TextId.StatusMoved, new Translation("Fenster verschoben", "Window moved") },
            { TextId.StatusRestoredStarted, new Translation("Wiederhergestellt und gestartet", "Restored and started") },
            { TextId.StatusError, new Translation("Fehler – siehe Protokoll", "Error – see log") },
            { TextId.NewArrangementMenu, new Translation("Neue Anordnung …", "New arrangement …") },
            { TextId.RenameMenu, new Translation("Umbenennen …", "Rename …") },
            { TextId.DeleteMenu, new Translation("Löschen …", "Delete …") },
            { TextId.DesktopShortcut, new Translation("Verknüpfung auf dem Desktop anlegen", "Create desktop shortcut") },
            { TextId.NoSpecialChars, new Translation("Bitte ohne die Zeichen \" \\ / : * ? < > |", "Please do not use the characters \" \\ / : * ? < > |") },
            { TextId.NoLeadingChars, new Translation("Der Name darf nicht mit _ oder - beginnen.", "The name must not start with _ or -.") },
            { TextId.AlreadyExists, new Translation("„{0}“ gibt es schon.", "“{0}” already exists.") },
            { TextId.NewArrangementTitle, new Translation("Neue Anordnung", "New arrangement") },
            { TextId.NewArrangementText, new Translation("Sie übernimmt Positionen und Kanten von „{0}“. Danach die Fenster anordnen und „Positionen speichern“ anklicken.", "It takes over positions and edges from “{0}”. Then arrange the windows and click “Save positions”.") },
            { TextId.RenameArrangementTitle, new Translation("Anordnung umbenennen", "Rename arrangement") },
            { TextId.DeleteArrangementText, new Translation("Die gespeicherten Positionen und Kanten dieser Anordnung werden gelöscht; die Fenster selbst bleiben, wie sie sind. Danach ist „{0}“ aktiv.\r\n\r\nAnordnung „{1}“ löschen?", "The saved positions and edges of this arrangement will be deleted; the windows themselves stay as they are. “{0}” is then active.\r\n\r\nDelete arrangement “{1}”?") },
            { TextId.DeleteArrangementTitle, new Translation("Anordnung löschen", "Delete arrangement") },
            { TextId.ShortcutName, new Translation("Fenster wiederherstellen", "Restore windows") },
            { TextId.ShortcutDescription, new Translation("Gespeicherte Fensterpositionen wiederherstellen (Anordnung {0})", "Restore saved window positions (arrangement {0})") },
            { TextId.ShortcutFailed, new Translation("Die Verknüpfung konnte nicht angelegt werden:", "The shortcut could not be created:") },
            { TextId.Cancel, new Translation("Abbrechen", "Cancel") },
            { TextId.Yes, new Translation("Ja", "Yes") },
            { TextId.No, new Translation("Nein", "No") },
            { TextId.Retry, new Translation("Wiederholen", "Retry") },
            { TextId.Abort, new Translation("Abbrechen", "Abort") },
            { TextId.Ignore, new Translation("Ignorieren", "Ignore") },
            { TextId.StatusReady, new Translation("Bereit", "Ready") },
            { TextId.GroupTip, new Translation("Gruppe „{0}“\r\nKlick: ein-/ausklappen – Kästchen: alle an-/abhaken – Ziehen: Gruppe verschieben – Rechtsklick: umbenennen oder auflösen", "Group “{0}”\r\nClick: expand/collapse – check box: check/uncheck all – drag: move group – right-click: rename or dissolve") },
            { TextId.RowTip, new Translation("Ziehen zum Verschieben (auch in eine Gruppe) – Rechtsklick für Gruppe, Sortieren, Ausblenden oder Entfernen", "Drag to move (also into a group) – right-click for group, sorting, hiding or removing") },
            { TextId.GroupCountOne, new Translation("{0} Programm", "{0} program") },
            { TextId.GroupCountMany, new Translation("{0} Programme", "{0} programs") },
            { TextId.GroupSelected, new Translation(", {0} ausgewählt", ", {0} selected") },
            { TextId.ShowInfo, new Translation("Info anzeigen", "Show info") },
            { TextId.ImportTooLarge, new Translation("Die Datei ist zu groß (höchstens {0} MB).", "The file is too large ({0} MB at most).") },
            { TextId.ImportNoJson, new Translation("Die Datei ist keine gültige JSON-Datei.", "The file is not a valid JSON file.") },
            { TextId.ImportEmpty, new Translation("Die Datei ist leer.", "The file is empty.") },
            { TextId.ImportUnknown, new Translation("Die Datei enthält keine Einstellungen von {0}.", "The file contains no {0} settings.") },
            { TextId.ImportTooManyPrograms, new Translation("Die Datei enthält zu viele Programme ({0}, höchstens {1}).", "The file contains too many programs ({0}, at most {1}).") },
            { TextId.ImportDuplicateId, new Translation("Die Datei enthält die Programm-Id „{0}“ mehrfach.", "The file contains the program ID “{0}” more than once.") },
            { TextId.ImportArrangementsInvalid, new Translation("Die Anordnungen in der Datei sind ungültig.", "The arrangements in the file are invalid.") },
            { TextId.ImportTooManyArrangements, new Translation("Die Datei enthält zu viele Anordnungen ({0}, höchstens {1}).", "The file contains too many arrangements ({0}, at most {1}).") },
            { TextId.SpecialRestartService, new Translation("Dienst „{0}“ neu starten", "restart service “{0}”") },
            { TextId.SpecialEndTask, new Translation("geplante Aufgabe „{0}“ beenden", "end scheduled task “{0}”") },
            { TextId.SpecialForceKill, new Translation("ohne Rückfrage beenden", "close without asking") },
            { TextId.TargetRegistry, new Translation("Registry HKCU\\{0} – Werte: {1}", "Registry HKCU\\{0} – values: {1}") },
            { TextId.TargetFile, new Translation("Datei {0} – Felder: {1}", "File {0} – fields: {1}") },
            { TextId.RegValueReserved, new Translation("Registry-Wert „{0}“ ist reserviert", "Registry value “{0}” is reserved") },
            { TextId.RegOutsideSoftware, new Translation("Registry-Schlüssel außerhalb von HKCU\\Software", "Registry key outside HKCU\\Software") },
            { TextId.RegKeyBlocked, new Translation("Registry-Schlüssel HKCU\\{0} ist nicht zugelassen", "Registry key HKCU\\{0} is not permitted") },
            { TextId.PosFileInvalidPath, new Translation("Ungültiger Pfad der Positionsdatei", "Invalid path of the position file") },
            { TextId.PosFileNetwork, new Translation("Positionsdatei im Netzwerk", "Position file on the network") },
            { TextId.PosFileNotJson, new Translation("Positionsdatei ist keine .json-Datei", "Position file is not a .json file") },
            { TextId.PosFileOutside, new Translation("Positionsdatei außerhalb von %LOCALAPPDATA% bzw. %APPDATA%", "Position file outside %LOCALAPPDATA% or %APPDATA%") },
            { TextId.PosFileOwnFolder, new Translation("Positionsdatei im Einstellungsordner von {0}", "Position file in the settings folder of {0}") },
            { TextId.PosFileBehindLink, new Translation("Positionsdatei hinter einer Verknüpfung (Reparse Point)", "Position file behind a link (reparse point)") },
            { TextId.NotStartedSuffix, new Translation(" – nicht gestartet.", " – not started.") },
            { TextId.AllowNetworkHint, new Translation(" Freigabe im Eintrag: \"AllowNetwork\": true.", " Permission in the entry: \"AllowNetwork\": true.") },
            { TextId.ExeMissingEntry, new Translation("Keine Programmdatei eingetragen", "No program file entered") },
            { TextId.ExeInvalidPath, new Translation("Ungültiger Pfad der Programmdatei", "Invalid path of the program file") },
            { TextId.ExeNotExe, new Translation("Programmdatei ist keine .exe-Datei", "Program file is not an .exe file") },
            { TextId.ExeInNetwork, new Translation("Programmdatei liegt im Netzwerk oder auf einem Laufwerk unbekannter Art", "Program file is on the network or on a drive of unknown type") },
            { TextId.ExeBehindLink, new Translation("Programmdatei liegt hinter einer Verknüpfung (Reparse Point)", "Program file is behind a link (reparse point)") },
            { TextId.NotReadSuffix, new Translation(" – nicht gelesen.", " – not read.") },
            { TextId.NotWrittenSuffix, new Translation(" – nicht geschrieben.", " – not written.") },
            { TextId.TooManyRequests, new Translation("Zu viele Anfragen.", "Too many requests.") },
            { TextId.NoConnection, new Translation("Keine Verbindung.", "No connection.") },
            { TextId.NoResponse, new Translation("Keine Antwort.", "No response.") },
            { TextId.NotReachable, new Translation("Nicht erreichbar.", "Not reachable.") },
            { TextId.ResponseUnreadable, new Translation("Antwort unlesbar.", "Response unreadable.") },
            { TextId.NotSigned, new Translation("Nicht signiert.", "Not signed.") },
            { TextId.SignatureUnreadable, new Translation("Signatur nicht lesbar.", "Signature not readable.") },
            { TextId.SignatureInvalid, new Translation("Signatur ungültig.", "Signature invalid.") },
            { TextId.OtherUserText, new Translation("Fensterpositionen läuft mit Administratorrechten unter einem anderen Benutzerkonto als die Windows-Oberfläche. Bitte Fensterpositionen in diesem Benutzerkonto normal starten (nicht „Als Administrator“) und dann aktualisieren.", "Fensterpositionen is running with administrator rights under a different user account than the Windows desktop. Please start Fensterpositionen normally in this user account (not “As administrator”) and then update.") },
            { TextId.ElevatedText, new Translation("Fensterpositionen läuft gerade mit Administratorrechten. Bitte Fensterpositionen normal starten (nicht „Als Administrator“) und dann aktualisieren.", "Fensterpositionen is currently running with administrator rights. Please start Fensterpositionen normally (not “As administrator”) and then update.") },
            { TextId.ResponseTooLarge, new Translation("Antwort zu groß.", "Response too large.") },
            { TextId.UpdateLargerThanExpected, new Translation("Das Update ist größer als erwartet.", "The update is larger than expected.") },
            { TextId.FileTooLarge, new Translation("Die Datei ist zu groß.", "The file is too large.") },
            { TextId.InProjectFolder, new Translation("Im Projektordner (mit Erstellen.bat) wird nicht automatisch aktualisiert – dort entsteht die EXE beim Erstellen.", "No automatic update in the project folder (with Erstellen.bat) – the EXE is created there by the build.") },
            { TextId.ExplorerNoResponse, new Translation("Der Explorer hat nicht geantwortet.", "Explorer did not respond.") },
            { TextId.WhatUpdate, new Translation("Update", "Update") },
            { TextId.WhatRepair, new Translation("Wiederherstellung", "Restore") },
            { TextId.WhatPostponed, new Translation("{0} verschoben: {1}", "{0} postponed: {1}") },
            { TextId.UpdateTooLarge, new Translation("Das Update ist ungewöhnlich groß und wird nicht geladen.", "The update is unusually large and is not downloaded.") },
            { TextId.DownloadIncomplete, new Translation("Download unvollständig.", "Download incomplete.") },
            { TextId.DownloadDamaged, new Translation("Download beschädigt.", "Download damaged.") },
            { TextId.WhatNotStarted, new Translation("{0} nicht gestartet: Der Neustart konnte nicht vorbereitet werden. Es wurde nichts verändert.", "{0} not started: the restart could not be prepared. Nothing was changed.") },
            { TextId.WhatCancelled, new Translation("{0} abgebrochen (Administratorrechte nicht erteilt).", "{0} cancelled (administrator rights not granted).") },
            { TextId.PendingText, new Translation("Das letzte Update wurde nicht abgeschlossen.", "The last update was not completed.") },
            { TextId.OpenDownloadPage, new Translation("Download-Seite jetzt öffnen?", "Open the download page now?") },
            { TextId.RepairQuestion, new Translation("Fensterpositionen stellt jetzt die vorherige Version wieder her und startet danach neu.\n\nJetzt wiederherstellen?", "Fensterpositionen now restores the previous version and then restarts.\n\nRestore now?") },
            { TextId.WithoutHashText, new Translation("Das nicht abgeschlossene Update stammt aus einer älteren Version, deren Sicherungen keine Prüfsumme haben. Mit Administratorrechten wird daraus nichts zurückgesetzt.\n\nBitte Fensterpositionen neu herunterladen (signiertes Paket von GitHub) und die Programmdatei ersetzen.", "The incomplete update comes from an older version whose backups have no checksum. Nothing is restored from it with administrator rights.\n\nPlease download Fensterpositionen again (signed package from GitHub) and replace the program file.") },
            { TextId.NoRepairInProject, new Translation("Im Projektordner wird nichts zurückgesetzt.", "Nothing is restored in the project folder.") },
            { TextId.CannotRepair, new Translation("Die vorherige Version lässt sich nicht automatisch wiederherstellen. Bitte Fensterpositionen neu herunterladen.", "The previous version cannot be restored automatically. Please download Fensterpositionen again.") },
            { TextId.NoPowerShell, new Translation("Windows PowerShell wurde nicht gefunden.", "Windows PowerShell was not found.") },
            { TextId.ScriptTooLong, new Translation("Das Update-Skript ist zu lang.", "The update script is too long.") },
            { TextId.InvalidUpdatePath, new Translation("Ungültiger Pfad für das Update.", "Invalid path for the update.") },
            { TextId.UpdateNow, new Translation("Jetzt aktualisieren", "Update now") },
            { TextId.Later, new Translation("Später", "Later") },
            { TextId.LogOldSettingsTaken, new Translation("Einstellungen aus {0} übernommen ({1} Datei(en)). Der alte Ordner bleibt unverändert und kann gelöscht werden.", "Settings taken over from {0} ({1} file(s)). The old folder remains unchanged and can be deleted.") },
            { TextId.LogOldSettingsFailed, new Translation("Alte Einstellungen konnten nicht übernommen werden: {0}", "The old settings could not be taken over: {0}") },
            { TextId.LogProgramListCreated, new Translation("Programmliste in Positionen.json angelegt: {0} Programme ({1} aus Startwerte.json, {2} selbst hinzugefügt){3}. Sicherung der bisherigen Datei: {4}.", "Program list created in Positionen.json: {0} programs ({1} from Startwerte.json, {2} added yourself){3}. Backup of the previous file: {4}.") },
            { TextId.LogProgramListNoStart, new Translation(" – keine Programmliste in Startwerte.json gefunden; weitere Programme über „Programm hinzufügen“ oder „Einstellungen importieren“ aufnehmen", " – no program list found in Startwerte.json; add further programs via “Add program” or “Import settings”") },
            { TextId.LogStartValuesNotRead, new Translation("Startwerte.json nicht gelesen: Der Programmordner liegt im Netzwerk, in OneDrive oder hinter einer Verknüpfung (Reparse Point).", "Startwerte.json not read: the program folder is on the network, in OneDrive or behind a link (reparse point).") },
            { TextId.ErrExeMissing, new Translation("Programmdatei fehlt: {0}", "Program file missing: {0}") },
            { TextId.ErrTempUnreadable, new Translation("Die Hilfsdatei ist nicht lesbar.", "The temporary file is not readable.") },
            { TextId.ErrFileTooLarge, new Translation("Die Datei ist zu groß (höchstens 16 MB): {0}", "The file is too large (at most 16 MB): {0}") },
            { TextId.ErrBackupName, new Translation("Ungültiger Name der Sicherungsdatei.", "Invalid backup file name.") },
            { TextId.ErrRegKeyMissing, new Translation("Registry-Schlüssel fehlt.", "Registry key missing.") },
            { TextId.ErrRegValueMissing, new Translation("Registry-Wert fehlt: {0}", "Registry value missing: {0}") },
            { TextId.ErrPosFieldMissing, new Translation("Positionsfeld fehlt: {0}", "Position field missing: {0}") },
            { TextId.ErrRegKindUnsupported, new Translation("Registry-Wert „{0}“ hat eine nicht unterstützte Werteart ({1}).", "Registry value “{0}” has an unsupported value type ({1}).") },
            { TextId.ErrListExpected, new Translation("Liste erwartet.", "List expected.") },
            { TextId.ErrTextListExpected, new Translation("Liste mit Text erwartet.", "List of text expected.") },
            { TextId.ErrValueKindMismatch, new Translation("Wert passt nicht zur Werteart {0}.", "The value does not match the value type {0}.") },
            { TextId.ErrRegKindUnsupportedNothing, new Translation("Registry-Wert „{0}“ hat eine nicht unterstützte Werteart ({1}) – nichts geändert.", "Registry value “{0}” has an unsupported value type ({1}) – nothing changed.") },
            { TextId.ErrRegKindChanged, new Translation("Die Werteart von „{0}“ hat sich geändert (gespeichert {1}, jetzt {2}) – nichts geändert. Bitte die Position neu speichern.", "The value type of “{0}” has changed (saved {1}, now {2}) – nothing changed. Please save the position again.") },
            { TextId.ErrRegKindMissing, new Translation("Für „{0}“ fehlt die gespeicherte Werteart – nichts geändert. Bitte die Position neu speichern.", "The saved value type for “{0}” is missing – nothing changed. Please save the position again.") },
            { TextId.ErrSavedValueInvalid, new Translation("Gespeicherter Wert „{0}“ ist ungültig – nichts geändert. {1}", "Saved value “{0}” is invalid – nothing changed. {1}") },
            { TextId.ErrRegPartlyWritten, new Translation("Registry-Werte nur teilweise geschrieben und nicht vollständig zurückgesetzt ({0}). Sicherung der vorherigen Werte: {1}. Ursache: {2}", "Registry values only partly written and not completely reset ({0}). Backup of the previous values: {1}. Cause: {2}") },
            { TextId.ErrRegNotWritten, new Translation("Registry-Werte konnten nicht geschrieben werden; die vorherigen Werte wurden zurückgesetzt. {0}", "The registry values could not be written; the previous values were reset. {0}") },
            { TextId.LogOneTime, new Translation("Einmalig ausrichten – {0}: {1}", "Align once – {0}: {1}") },
            { TextId.LogStart, new Translation("{0} Version {1} – Farbschema: {2}, Akzentfarbe {3}", "{0} version {1} – colour scheme: {2}, accent colour {3}") },
            { TextId.LogDark, new Translation("dunkel", "dark") },
            { TextId.LogLight, new Translation("hell", "light") },
            { TextId.LogColorScheme, new Translation("Farbschema: {0}, Akzentfarbe {1}", "Colour scheme: {0}, accent colour {1}") },
            { TextId.LogProgramsNotMigrated, new Translation("Programmliste konnte nicht in Positionen.json übernommen werden – {0}", "The program list could not be transferred to Positionen.json – {0}") },
            { TextId.LogPositions, new Translation("Positionen: {0}", "Positions: {0}") },
            { TextId.LogPositionsArrangement, new Translation("Positionen: {0} – Anordnung „{1}“", "Positions: {0} – arrangement “{1}”") },
            { TextId.LogFile, new Translation("Protokolldatei: {0}", "Log file: {0}") },
            { TextId.LogNotInstalled, new Translation("Nicht installiert (nicht angezeigt): {0}", "Not installed (not shown): {0}") },
            { TextId.LogHiddenStart, new Translation("Ausgeblendet: {0} – Rechtsklick in die Liste zeigt sie wieder an.", "Hidden: {0} – right-click the list to show them again.") },
            { TextId.LogUpdateInstalled, new Translation("Update auf Version {0} installiert.", "Update to version {0} installed.") },
            { TextId.LogUpdateRestored, new Translation("Vorherige Version wiederhergestellt – das Update kann jetzt erneut installiert werden.", "Previous version restored – the update can now be installed again.") },
            { TextId.LogUpdateNotInstalled, new Translation("Update nicht installiert – die bisherige Version läuft weiter. Einzelheiten stehen in der Protokolldatei.", "Update not installed – the previous version keeps running. Details are in the log file.") },
            { TextId.LogLanguage, new Translation("Sprache: {0}", "Language: {0}") },
            { TextId.LogNavNotSaved, new Translation("Navigation: Einstellung konnte nicht gespeichert werden – {0}", "Navigation: the setting could not be saved – {0}") },
            { TextId.LogAdminCancelled, new Translation("Start als Administrator abgebrochen.", "Start as administrator cancelled.") },
            { TextId.LogUpdateSettingNotSaved, new Translation("Update-Einstellung konnte nicht gespeichert werden: {0}", "The update setting could not be saved: {0}") },
            { TextId.LogNewVersion, new Translation("Neue Version {0} auf GitHub verfügbar (installiert: {1}).", "New version {0} available on GitHub (installed: {1}).") },
            { TextId.LogRestartForUpdate, new Translation("Fensterpositionen startet für das Update mit normalen Rechten neu.", "Fensterpositionen restarts with normal rights to install the update.") },
            { TextId.LogUpdatePostponed, new Translation("Update verschoben: {0}", "Update postponed: {0}") },
            { TextId.LogUpdateNotInstalledColon, new Translation("Update nicht installiert: {0}", "Update not installed: {0}") },
            { TextId.LogUpdateNoNewer, new Translation("Update nicht installiert – keine neuere Version gefunden.", "Update not installed – no newer version found.") },
            { TextId.LogRestoringPrevious, new Translation("Vorherige Version wird wiederhergestellt – Fensterpositionen startet gleich neu.", "The previous version is being restored – Fensterpositionen will restart shortly.") },
            { TextId.LogDownloading, new Translation("Lade Version {0} …", "Downloading version {0} …") },
            { TextId.LogInstalling, new Translation("Update wird installiert – Fensterpositionen startet gleich neu.", "The update is being installed – Fensterpositionen will restart shortly.") },
            { TextId.LogInstallingAuto, new Translation("Update wird automatisch installiert – Fensterpositionen startet gleich neu.", "The update is being installed automatically – Fensterpositionen will restart shortly.") },
            { TextId.LogAutoUpdatePostponed, new Translation("Automatisches Update verschoben: {0}", "Automatic update postponed: {0}") },
            { TextId.LogUpdateFailed, new Translation("Update fehlgeschlagen: {0}", "Update failed: {0}") },
            { TextId.LogAutoUpdateFailed, new Translation("Automatisches Update fehlgeschlagen: {0}", "Automatic update failed: {0}") },
            { TextId.LogGapNotSaved, new Translation("Abstand konnte nicht gespeichert werden: {0}", "The gap could not be saved: {0}") },
            { TextId.NoteAtNeighbor, new Translation("{0} an {1}", "{0} at {1}") },
            { TextId.LogAtNeighbor, new Translation("an {0}", "at {0}") },
            { TextId.LogNone, new Translation("keine", "none") },
            { TextId.LogEdgesSaved, new Translation("Kanten je Programm gespeichert – {0}", "Edges per program saved – {0}") },
            { TextId.LogAlignFor, new Translation("{0} ausrichten ({1} px) für: {2}", "Align {0} ({1} px) for: {2}") },
            { TextId.LogServiceRestarting, new Translation("{0} ist ausgerichtet. Dienst {1} wird neu gestartet …", "{0} is aligned. Service {1} is being restarted …") },
            { TextId.ErrAlignedServiceFailed, new Translation("Fenster ausgerichtet; Dienst-Neustart fehlgeschlagen: {0}", "Window aligned; service restart failed: {0}") },
            { TextId.LogSaveHint, new Translation("Zum dauerhaften Übernehmen der ausgerichteten Fenster jetzt Positionen speichern.", "To keep the aligned windows permanently, save the positions now.") },
            { TextId.LogNotSavedEntry, new Translation("{0}: konnte nicht gespeichert werden – {1}", "{0}: could not be saved – {1}") },
            { TextId.LogAdded, new Translation("Programm hinzugefügt: {0} ({1})", "Program added: {0} ({1})") },
            { TextId.LogAddedWindow, new Translation("Fenster „{0}“", "window “{0}”") },
            { TextId.LogAddedNoPath, new Translation("Programmpfad unbekannt – wird nicht automatisch gestartet", "program path unknown – not started automatically") },
            { TextId.LogAddedNote, new Translation("{0}: {1} Danach „Positionen speichern“ verwenden.", "{0}: {1} Then use “Save positions”.") },
            { TextId.LogGroupsNotSaved, new Translation("Gruppen konnten nicht gespeichert werden – {0}", "The groups could not be saved – {0}") },
            { TextId.LogRenamed, new Translation("„{0}“ heißt jetzt „{1}“.", "“{0}” is now called “{1}”.") },
            { TextId.LogNoGroup, new Translation("{0}: ohne Gruppe.", "{0}: no group.") },
            { TextId.LogToGroup, new Translation("{0} → Gruppe „{1}“.", "{0} → group “{1}”.") },
            { TextId.LogGroupRenamed, new Translation("Gruppe „{0}“ heißt jetzt „{1}“.", "Group “{0}” is now called “{1}”.") },
            { TextId.LogGroupDissolved, new Translation("Gruppe „{0}“ aufgelöst; ihre Programme stehen jetzt ohne Gruppe.", "Group “{0}” dissolved; its programs now have no group.") },
            { TextId.LogNotHidden, new Translation("{0}: konnte nicht ausgeblendet werden – {1}", "{0}: could not be hidden – {1}") },
            { TextId.LogHidden, new Translation("Ausgeblendet: {0} (Rechtsklick in die Liste zeigt es wieder an; gespeicherte Positionen bleiben erhalten)", "Hidden: {0} (right-click the list to show it again; saved positions are kept)") },
            { TextId.LogShowHiddenFailed, new Translation("Ausgeblendete Programme konnten nicht angezeigt werden – {0}", "Hidden programs could not be shown – {0}") },
            { TextId.LogShownAgain, new Translation("Wieder angezeigt: {0}", "Shown again: {0}") },
            { TextId.LogOrderNotSaved, new Translation("Reihenfolge konnte nicht gespeichert werden – {0}", "The order could not be saved – {0}") },
            { TextId.LogSortedEachGroup, new Translation("Programme innerhalb jeder Gruppe nach Name sortiert.", "Programs sorted by name within each group.") },
            { TextId.LogSortedNoGroup, new Translation("Programme ohne Gruppe nach Name sortiert.", "Programs without a group sorted by name.") },
            { TextId.LogSortedGroup, new Translation("Gruppe „{0}“ nach Name sortiert.", "Group “{0}” sorted by name.") },
            { TextId.LogExported, new Translation("Einstellungen exportiert ({0} Programme, Anordnungen und Positionen): {1}", "Settings exported ({0} programs, arrangements and positions): {1}") },
            { TextId.LogImportFailed, new Translation("Einstellungen konnten nicht importiert werden – {0}", "The settings could not be imported – {0}") },
            { TextId.LogImported, new Translation("Einstellungen importiert aus {0}. Programm wird neu gestartet …", "Settings imported from {0}. The program restarts …") },
            { TextId.LogImportedBackup, new Translation("Einstellungen importiert aus {0} – Sicherung der bisherigen: {1}. Programm wird neu gestartet …", "Settings imported from {0} – backup of the previous ones: {1}. The program restarts …") },
            { TextId.LogNotRemoved, new Translation("{0}: konnte nicht entfernt werden – {1}", "{0}: could not be removed – {1}") },
            { TextId.LogRemoved, new Translation("Programm entfernt: {0}", "Program removed: {0}") },
            { TextId.ErrOtherRights, new Translation("Läuft mit anderen Rechten oder unter einem anderen Konto (PID: {0}) – wird nicht beendet. Bitte selbst beenden und erneut versuchen.", "Running with other rights or under another account (PID: {0}) – will not be closed. Please close it yourself and try again.") },
            { TextId.LogForeignProcesses, new Translation("{0}: gleichnamige Prozesse aus einem anderen Ordner, einer anderen Sitzung oder einem anderen Benutzerkonto bleiben unberührt (PID: {1}).", "{0}: processes with the same name from another folder, session or user account are left untouched (PID: {1}).") },
            { TextId.ErrNotClosedUnsafe, new Translation("Nicht beendet – reagiert nicht auf das normale Schließen und lässt sich nicht sicher erzwungen beenden. Bitte selbst beenden und erneut versuchen.", "Not closed – it does not respond to normal closing and cannot be forced to close safely. Please close it yourself and try again.") },
            { TextId.ErrNotClosed, new Translation("Nicht beendet – reagiert nicht auf das normale Schließen. Bitte selbst beenden und erneut versuchen.", "Not closed – it does not respond to normal closing. Please close it yourself and try again.") },
            { TextId.ErrStillRunning, new Translation("Programm ist nach 20 Sekunden noch aktiv (PID: {0}). Bitte vollständig beenden und erneut versuchen.", "The program is still running after 20 seconds (PID: {0}). Please close it completely and try again.") },
            { TextId.ErrTaskSchedulerMissing, new Translation("Die Aufgabenplanung ist nicht verfügbar – geplante Aufgabe „{0}“ nicht beendet.", "Task Scheduler is not available – scheduled task “{0}” not ended.") },
            { TextId.ErrTaskNotFound, new Translation("Geplante Aufgabe „{0}“ nicht gefunden – nichts geändert. {1}", "Scheduled task “{0}” not found – nothing changed. {1}") },
            { TextId.ErrTaskStillRunning, new Translation("Geplante Aufgabe „{0}“ läuft nach 5 Sekunden noch – nichts geändert.", "Scheduled task “{0}” is still running after 5 seconds – nothing changed.") },
            { TextId.ErrTaskNotEnded, new Translation("Geplante Aufgabe „{0}“ konnte nicht beendet werden – nichts geändert. {1}", "Scheduled task “{0}” could not be ended – nothing changed. {1}") },
            { TextId.LogForceKillNo, new Translation("{0}: reagiert nicht auf das normale Schließen – nicht beendet.", "{0}: does not respond to normal closing – not closed.") },
            { TextId.LogForceKillAlways, new Translation("{0}: reagiert nicht auf das normale Schließen – wird beendet, künftig ohne Rückfrage („ForceKill“).", "{0}: does not respond to normal closing – will be closed, from now on without asking (“ForceKill”).") },
            { TextId.LogForceKillOnce, new Translation("{0}: reagiert nicht auf das normale Schließen – wird beendet (PID: {1}).", "{0}: does not respond to normal closing – will be closed (PID: {1}).") },
            { TextId.LogForceKillNotSaved, new Translation("{0}: Einstellung „ohne Rückfrage beenden“ konnte nicht gespeichert werden – {1}", "{0}: the setting “close without asking” could not be saved – {1}") },
            { TextId.LogServiceRestartedAfter, new Translation("{0}: {1} nach Wiederherstellen neu gestartet.", "{0}: {1} restarted after restoring.") },
            { TextId.ErrRestoredServiceFailed, new Translation("Wiederherstellung bearbeitet; Neustart von {0} fehlgeschlagen: {1}", "Restore processed; restart of {0} failed: {1}") },
            { TextId.LogStartedCorrecting, new Translation("{0}: gestartet; Fensterkante wird während des Starts nachkorrigiert …", "{0}: started; the window edge is corrected during start-up …") },
            { TextId.ErrNoReadyWindow, new Translation("Kein fertiges Fenster gefunden.", "No ready window found.") },
            { TextId.LogCheckedAfterStart, new Translation("{0}: nach Start geprüft – {1}", "{0}: checked after start – {1}") },
            { TextId.ErrStartAlignNotConfirmed, new Translation("Programm gestartet; Ausrichtung nach Start nicht bestätigt: {0}", "Program started; alignment after start not confirmed: {0}") },
            { TextId.ErrStartPhaseOpen, new Translation("Startphase nicht abgeschlossen.", "Start-up phase not finished.") },
            { TextId.ErrWindowNotReady, new Translation("Fenster nicht bereit.", "Window not ready.") },
            { TextId.ErrNoPosition, new Translation("Keine Position gespeichert.", "No position saved.") },
            { TextId.ErrNoWindowPosition, new Translation("Keine Fensterposition gespeichert. Fenster öffnen und einmal „Positionen speichern“ anklicken.", "No window position saved. Open the window and click “Save positions” once.") },
            { TextId.ErrMovedAlignFailed, new Translation("Fenster verschoben, Ausrichten fehlgeschlagen: {0}", "Window moved, alignment failed: {0}") },
            { TextId.LogAlignedAfter, new Translation("{0}: ausgerichtet – {1}", "{0}: aligned – {1}") },
            { TextId.LogDone, new Translation("Fertig. {0} erfolgreich, {1} Fehler.", "Done. {0} succeeded, {1} failed.") },
            { TextId.LogSelectionNotSaved, new Translation("Auswahl konnte nicht gespeichert werden: {0}", "The selection could not be saved: {0}") },
            { TextId.LogArrangementMissing, new Translation("Die Anordnung „{0}“ gibt es nicht – es gilt „{1}“.", "The arrangement “{0}” does not exist – “{1}” applies.") },
            { TextId.LogNoPositionsInArrangement, new Translation("In der Anordnung „{0}“ sind keine Positionen gespeichert – nichts wiederhergestellt.", "No positions are saved in the arrangement “{0}” – nothing restored.") },
            { TextId.LogRestoreViaShortcut, new Translation("Wiederherstellen per Verknüpfung – Anordnung „{0}“.", "Restore via shortcut – arrangement “{0}”.") },
            { TextId.LogArrangementsNotRead, new Translation("Anordnungen konnten nicht gelesen werden: {0}", "The arrangements could not be read: {0}") },
            { TextId.LogArrangementNotLoaded, new Translation("Anordnung konnte nicht geladen werden: {0}", "The arrangement could not be loaded: {0}") },
            { TextId.LogArrangementNotSwitched, new Translation("Anordnung konnte nicht gewechselt werden: {0}", "The arrangement could not be switched: {0}") },
            { TextId.LogArrangementActive, new Translation("Anordnung „{0}“ aktiv.", "Arrangement “{0}” active.") },
            { TextId.LogArrangementNotCreated, new Translation("Anordnung konnte nicht angelegt werden: {0}", "The arrangement could not be created: {0}") },
            { TextId.LogArrangementCreated, new Translation("Neue Anordnung „{0}“ angelegt (Kopie von „{1}“) und aktiv.", "New arrangement “{0}” created (copy of “{1}”) and active.") },
            { TextId.LogArrangementNotRenamed, new Translation("Anordnung konnte nicht umbenannt werden: {0}", "The arrangement could not be renamed: {0}") },
            { TextId.LogArrangementRenamed, new Translation("Anordnung „{0}“ heißt jetzt „{1}“. Verknüpfungen mit dem alten Namen bitte neu anlegen.", "Arrangement “{0}” is now called “{1}”. Please create shortcuts with the old name again.") },
            { TextId.LogArrangementNotDeleted, new Translation("Anordnung konnte nicht gelöscht werden: {0}", "The arrangement could not be deleted: {0}") },
            { TextId.LogArrangementDeleted, new Translation("Anordnung „{0}“ gelöscht – „{1}“ ist aktiv.", "Arrangement “{0}” deleted – “{1}” is active.") },
            { TextId.LogShortcutCreated, new Translation("Verknüpfung „{0}“ auf dem Desktop angelegt: Sie stellt die Anordnung „{1}“ wieder her, ohne das Programmfenster zu öffnen.", "Shortcut “{0}” created on the desktop: it restores the arrangement “{1}” without opening the program window.") },
            { TextId.SettingsGeneral, new Translation("Allgemein", "General") },
            { TextId.SetLanguage, new Translation("Sprache", "Language") },
            { TextId.SetLanguageHint, new Translation("„Automatisch“ folgt der Anzeigesprache von Windows. Eine andere Sprache gilt nach einem Neustart, den {0} nach dem Speichern anbietet.", "“Automatic” follows the Windows display language. A different language applies after a restart, which {0} offers after saving.") },
            { TextId.SettingsHelp, new Translation("Hilfe und Protokolle", "Help and logs") },
            { TextId.SetManual, new Translation("Anleitung", "Manual") },
            { TextId.SetManualHint, new Translation("Ausführliche Beschreibung aller Funktionen (Anleitung.txt bzw. Manual.txt neben dem Programm).", "Detailed description of all functions (Manual.txt or Anleitung.txt next to the program).") },
            { TextId.OpenButton, new Translation("Öffnen", "Open") },
            { TextId.SetLogs, new Translation("Protokolldateien", "Log files") },
            { TextId.SetLogsHint, new Translation("Eine Datei je Tag, 30 Tage aufbewahrt; die Dateien sind deutsch.", "One file per day, kept for 30 days; the files are in German.") },
            { TextId.SettingsWindow, new Translation("Fenster", "Window") },
            { TextId.SetRememberPosition, new Translation("Fensterposition merken", "Remember window position") },
            { TextId.SetRememberPositionHint, new Translation("Startet an der zuletzt benutzten Stelle statt mittig auf dem zuletzt benutzten Bildschirm. Größe und „maximiert“ merkt sich das Fenster immer.", "Starts at the last used place instead of centred on the last used screen. Size and “maximised” are always remembered.") },
            { TextId.SetDefaultSize, new Translation("Standardgröße", "Default size") },
            { TextId.SetDefaultSizeHint, new Translation("Setzt das Fenster auf die Standardgröße zurück, mittig auf dem aktuellen Bildschirm.", "Resets the window to the default size, centred on the current screen.") },
            { TextId.SetCheckHint, new Translation("Kurz nach jedem Start still auf GitHub nach einer neuen Version sehen.", "Quietly check GitHub for a new version shortly after every start.") },
            { TextId.SettingsBackup, new Translation("Sichern und Wiederherstellen", "Backup and restore") },
            { TextId.SetExport, new Translation("Einstellungen exportieren", "Export settings") },
            { TextId.SetExportHint, new Translation("Programmliste, Positionen, Kanten und Anordnungen als JSON-Datei, z. B. als Sicherung oder für einen anderen PC. Sprache, Fenster und Update-Einstellungen bleiben auf diesem PC.", "Program list, positions, edges and arrangements as a JSON file, e.g. as a backup or for another PC. Language, window and update settings stay on this PC.") },
            { TextId.ExportButton, new Translation("Exportieren", "Export") },
            { TextId.SetImport, new Translation("Einstellungen importieren", "Import settings") },
            { TextId.SetImportHint, new Translation("Liest eine exportierte Datei; vorher zeigt eine Vorschau alle Programme. Die bisherigen Einstellungen werden gesichert, danach startet das Programm neu.", "Reads an exported file; a preview shows all programs first. The previous settings are backed up, then the program restarts.") },
            { TextId.ImportButton, new Translation("Importieren", "Import") },
            { TextId.SetBackups, new Translation("Sicherungen", "Backups") },
            { TextId.SetBackupsHint, new Translation("Ordner mit den Sicherungen, die vor jeder Änderung an Einstellungsdateien und Registry der Programme angelegt werden.", "Folder with the backups created before every change to the programs’ settings files and registry.") },
            { TextId.SettingsSavedMessage, new Translation("Einstellungen gespeichert.", "Settings saved.") },
            { TextId.Exit, new Translation("Beenden", "Exit") },
            { TextId.SettingsBusy, new Translation("Bitte warten, bis der laufende Vorgang beendet ist, und dann erneut speichern.", "Please wait until the current operation has finished, then save again.") },
            { TextId.SettingsNotSaved, new Translation("Einstellungen konnten nicht gespeichert werden:", "The settings could not be saved:") },
            { TextId.BuildTooltip, new Translation("Build {0}", "Build {0}") },
            { TextId.AutoCheckOff, new Translation("Automatische Prüfung aus", "Automatic check off") },
        };
    }
}
