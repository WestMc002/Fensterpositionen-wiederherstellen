// Fensterpositionen wiederherstellen – Programmeinträge, Einstellungen, Protokolldateien und Selbsttest
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Drawing;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Drawing.Drawing2D;

namespace Fensterpositionen {
public class Entry {
 public string Id, Name, ProcessName, AltProcessName, Exe, Args, File, RegistryPath;
 public string[] Keys;
 public bool Registry;
 // WindowOnly: Position wird direkt am offenen Fenster gemessen und gesetzt (keine Einstellungsdatei).
 public bool WindowOnly;
 // Ab 2.52 stehen alle Programme in Positionen.json ("_programme"); diese Angaben ersetzen die früher fest
 // eingebauten Sonderfälle: Vorgabe-Kanten, weitere Fenster mittig über dem Hauptfenster (Easy2Sync),
 // Dienst nach dem Ändern neu starten (DU Meter) und geplante Aufgabe vor dem Beenden stoppen (Task-Manager).
 public string[] DefaultEdges;
 public bool CenterOthers;
 public string RestartService, EndTask;
 // Gruppe in der Programmliste (ab 2.52), leer = ohne Gruppe.
 public string Group;
 // Fenstertitel (ab 2.52): nur das Fenster mit diesem Titel (sonst eines, das ihn enthält) gehört zum Eintrag,
 // z.B. "Steam" und "Freunde" bei steamwebhelper. Leer = Hauptfenster des Programms.
 public string WindowTitle;
 // Ab 2.68: AllowNetwork = Programmdatei darf im Netzwerk bzw. hinter einem Reparse Point liegen (sonst startet
 // StartProgram sie nicht); ForceKill = reagiert das Programm nicht auf das normale Schließen, ohne Rückfrage beenden.
 public bool AllowNetwork,ForceKill;
}
// Ein Programm in der Vorschau beim Import (ab 2.67).
public class ImportItem {
 public string Id,Key,Name,Group,Start,Target,Special,Blocked;
 // Network: Netzwerkpfad oder indirektes Ziel; Known: Startbefehl/Schreibziel wie auf diesem PC (oder keins);
 // Local: Programm mit dieser Id gibt es hier schon; Approved: in der Vorschau freigegeben.
 public bool Network,Indirect,Known,Local,Approved;
}
public static class Store {
 // Einstellungsordner: %LOCALAPPDATA%\Fensterpositionen wiederherstellen (Positionen.json, Sicherungen, TraceLogs).
 public const string FolderName="Fensterpositionen wiederherstellen";
 public static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),FolderName);
 public static string Profiles=Path.Combine(Root,"Positionen.json");
 // Früherer Ordner bis Version 2.12; wird beim ersten Start einmalig kopiert und bleibt unverändert liegen.
 public static readonly string OldRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WestMc","Fensterpositionen");
 // Bis 2.51: selbst hinzugefügte Programme; wird beim ersten Start in "_programme" übernommen.
 public const string CustomKey="_custom";
 // Ab 2.52: vollständige Programmliste (Reihenfolge = Reihenfolge in der Liste), gilt für alle Anordnungen.
 public const string ProgramsKey="_programme";
 // Eingeklappte Gruppen der Programmliste (Namen), gilt für alle Anordnungen.
 public const string CollapsedKey="_gruppenzu";
 // Ausgeblendete Programme (Ids), gespeichert in Positionen.json; sie bleiben in der Programmliste.
 public const string HiddenKey="_hidden";
 public static HashSet<string> HiddenIds(Dictionary<string,object> profiles) {
  var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  if(profiles==null||!profiles.ContainsKey(HiddenKey))return result;
  var items=profiles[HiddenKey] as System.Collections.IEnumerable;
  if(items!=null)foreach(object item in items)if(item!=null)result.Add(Convert.ToString(item));
  return result;
 }
 public static void SetHiddenIds(Dictionary<string,object> profiles,IEnumerable<string> ids) {
  var list=new List<object>();
  foreach(string id in ids)list.Add(id);
  if(list.Count==0)profiles.Remove(HiddenKey);
  else profiles[HiddenKey]=list;
 }
 // Pfad für Anzeige und Protokoll ohne Benutzernamen: C:\Users\<Name>\AppData\Local -> %LOCALAPPDATA%.
 public static string Display(string path) {
  if(String.IsNullOrEmpty(path))return path;
  string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  if(local.Length>0&&path.StartsWith(local,StringComparison.OrdinalIgnoreCase))return "%LOCALAPPDATA%"+path.Substring(local.Length);
  return path;
 }
 // Gibt eine Meldung für das Protokoll zurück, wenn Daten aus dem alten Ordner übernommen wurden, sonst null.
 public static Msg MigrateOldFolder() {
  try {
   if(System.IO.File.Exists(Profiles)||!Directory.Exists(OldRoot))return null;
   string oldProfiles=Path.Combine(OldRoot,"Positionen.json");
   string oldBackups=Path.Combine(OldRoot,"Sicherungen");
   if(!System.IO.File.Exists(oldProfiles)&&!Directory.Exists(oldBackups))return null;
   SafeFile.CreateFolder(Root);
   int copied=0;
   if(Directory.Exists(oldBackups))copied+=CopyFolder(oldBackups,Path.Combine(Root,"Sicherungen"));
   // Positionen.json zuletzt kopieren: Sie zeigt an, dass die Übernahme abgeschlossen ist.
   if(System.IO.File.Exists(oldProfiles)){CopyFile(oldProfiles,Profiles,false);copied++;}
   return L.Both("Einstellungen aus {0} übernommen ({1} Datei(en)). Der alte Ordner bleibt unverändert und kann gelöscht werden.",Display(OldRoot),copied);
  } catch(Exception ex) {
   return L.Both("Alte Einstellungen konnten nicht übernommen werden: {0}",ex);
  }
 }
 // Eigene Dateien nur über SafeFile schreiben (ab 2.94, Globale Richtlinien › Eigene Dateien speichern): begrenzt lesen,
 // dann über Hilfsdatei und Handle anlegen bzw. ersetzen.
 static void CopyFile(string source,string dest,bool replace) {
  byte[] data=SafeIo.ReadBytes(source,ReadMaxBytes);
  if(data==null)throw L.Fail("Die Datei ist zu groß (höchstens 16 MB): {0}",source);
  SafeFile.WriteBytes(dest,data,replace,true);
 }
 static int CopyFolder(string source,string target) {
  int count=0;
  SafeFile.CreateFolder(target);
  foreach(string file in Directory.GetFiles(source)) {
   string dest=Path.Combine(target,Path.GetFileName(file));
   if(!System.IO.File.Exists(dest)){CopyFile(file,dest,false);count++;}
  }
  foreach(string dir in Directory.GetDirectories(source))count+=CopyFolder(dir,Path.Combine(target,Path.GetFileName(dir)));
  return count;
 }
 // Bis 2.51 selbst hinzugefügte Programme (nur Fensterposition) aus den Profilen lesen (nur für die Übernahme).
 public static List<Entry> CustomEntries(Dictionary<string,object> profiles) {
  var result=new List<Entry>();
  if(profiles==null||!profiles.ContainsKey(CustomKey))return result;
  var items=profiles[CustomKey] as System.Collections.IEnumerable;
  if(items==null)return result;
  foreach(object item in items) {
   var d=item as Dictionary<string,object>;
   if(d==null)continue;
   string id=Field(d,"Id"),process=Field(d,"ProcessName");
   if(String.IsNullOrEmpty(id)||String.IsNullOrEmpty(process))continue;
   string name=Field(d,"Name");
   result.Add(new Entry{Id=id,Name=String.IsNullOrEmpty(name)?process:name,ProcessName=process,Exe=Field(d,"Exe"),WindowOnly=true,Keys=new[]{"Window"}});
  }
  return result;
 }
 // ---------------------------------------------------------------- Programmliste (ab 2.52)
 // Ein Programm in Positionen.json (bzw. in exportierten Einstellungen):
 //   Id, Name, ProcessName, AltProcessName, Exe, Args
 //   File + Keys              Position steht in einer JSON-Datei des Programms (z.B. Discord)
 //   RegistryPath + Keys      Position steht in der Registry (HKEY_CURRENT_USER, z.B. DU Meter)
 //   sonst                    Fensterposition wird direkt am offenen Fenster gemessen und gesetzt
 //   DefaultEdges             Vorgabe für "Kanten je Programm" (top, bottom, left, right, hcenter, vcenter)
 //   CenterOthers, RestartService, EndTask   Sonderfälle (siehe Entry)
 //   Group                    Gruppe in der Programmliste (leer = ohne Gruppe)
 //   WindowTitle              nur das Fenster mit diesem Titel (z.B. "Freunde" bei Steam)
 // Pfade stehen mit Platzhaltern (%LOCALAPPDATA%, %APPDATA%, %ProgramFiles%, …), ohne Benutzernamen.
 public static List<Entry> Programs(Dictionary<string,object> profiles){return ProgramsFrom(profiles,ProgramsKey);}
 public static List<Entry> ProgramsFrom(Dictionary<string,object> data,string key) {
  var result=new List<Entry>();
  if(data==null||!data.ContainsKey(key))return result;
  var items=data[key] as System.Collections.IEnumerable;
  if(items==null||data[key] is string)return result;
  var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(object item in items) {
   var e=ProgramFromRecord(item as Dictionary<string,object>);
   if(e!=null&&ids.Add(e.Id))result.Add(e);
  }
  return result;
 }
 static string[] Strings(Dictionary<string,object> d,string key) {
  if(!d.ContainsKey(key)||d[key]==null)return null;
  if(d[key] is string)return new[]{(string)d[key]};
  var items=d[key] as System.Collections.IEnumerable;
  if(items==null)return null;
  var list=new List<string>();
  foreach(object item in items)if(item!=null&&Convert.ToString(item).Length>0)list.Add(Convert.ToString(item));
  return list.ToArray();
 }
 static bool Flag(Dictionary<string,object> d,string key) {
  if(!d.ContainsKey(key)||d[key]==null)return false;
  if(d[key] is bool)return (bool)d[key];
  bool value;
  return Boolean.TryParse(Convert.ToString(d[key]),out value)&&value;
 }
 // Ungültige Einträge (ohne Id oder Prozessname, Datei/Registry ohne Werte) werden übergangen.
 public static Entry ProgramFromRecord(Dictionary<string,object> d) {
  if(d==null)return null;
  string id=Field(d,"Id"),process=Field(d,"ProcessName");
  if(String.IsNullOrEmpty(id)||id.StartsWith("_")||String.IsNullOrEmpty(process))return null;
  string name=Field(d,"Name"),file=Field(d,"File"),registry=Field(d,"RegistryPath");
  var e=new Entry{Id=id,Name=String.IsNullOrEmpty(name)?process:name,ProcessName=process,AltProcessName=Empty(Field(d,"AltProcessName")),
   Exe=ExpandPath(Field(d,"Exe")),Args=Empty(Field(d,"Args")),Keys=Strings(d,"Keys"),DefaultEdges=Strings(d,"DefaultEdges")??new string[0],
   CenterOthers=Flag(d,"CenterOthers"),RestartService=Empty(Field(d,"RestartService")),EndTask=Empty(Field(d,"EndTask")),Group=Empty((Field(d,"Group")??"").Trim()),WindowTitle=Empty(Field(d,"WindowTitle")),AllowNetwork=Flag(d,"AllowNetwork"),ForceKill=Flag(d,"ForceKill")};
  if(!String.IsNullOrEmpty(file))e.File=ExpandPath(file);
  else if(!String.IsNullOrEmpty(registry)){e.Registry=true;e.RegistryPath=registry;}
  else {e.WindowOnly=true;e.Keys=new[]{"Window"};}
  if(e.Keys==null||e.Keys.Length==0)return null;
  return e;
 }
 static string Empty(string value){return String.IsNullOrEmpty(value)?null:value;}
 public static Dictionary<string,object> ProgramRecord(Entry e) {
  var d=new Dictionary<string,object>{{"Id",e.Id},{"Name",e.Name},{"ProcessName",e.ProcessName}};
  if(!String.IsNullOrEmpty(e.Group))d["Group"]=e.Group;
  if(!String.IsNullOrEmpty(e.AltProcessName))d["AltProcessName"]=e.AltProcessName;
  d["Exe"]=CompactPath(e.Exe)??"";
  if(!String.IsNullOrEmpty(e.Args))d["Args"]=e.Args;
  if(!String.IsNullOrEmpty(e.WindowTitle))d["WindowTitle"]=e.WindowTitle;
  if(!e.WindowOnly) {
   if(e.Registry)d["RegistryPath"]=e.RegistryPath;else d["File"]=CompactPath(e.File);
   d["Keys"]=new List<object>(e.Keys);
  }
  if(e.DefaultEdges!=null&&e.DefaultEdges.Length>0)d["DefaultEdges"]=new List<object>(e.DefaultEdges);
  if(e.CenterOthers)d["CenterOthers"]=true;
  if(!String.IsNullOrEmpty(e.RestartService))d["RestartService"]=e.RestartService;
  if(!String.IsNullOrEmpty(e.EndTask))d["EndTask"]=e.EndTask;
  if(e.AllowNetwork)d["AllowNetwork"]=true;
  if(e.ForceKill)d["ForceKill"]=true;
  return d;
 }
 public static List<object> ProgramRecords(IEnumerable<Entry> entries) {
  var list=new List<object>();
  foreach(var e in entries)list.Add(ProgramRecord(e));
  return list;
 }
 // Programmliste in einer Profilkopie ersetzen.
 public static void SetPrograms(Dictionary<string,object> profiles,IEnumerable<Entry> entries){profiles[ProgramsKey]=ProgramRecords(entries);}
 // Platzhalter: längste passende Ordner zuerst, damit z.B. %LOCALAPPDATA% vor %USERPROFILE% greift.
 static List<KeyValuePair<string,string>> Folders() {
  var list=new List<KeyValuePair<string,string>>();
  Action<string,string> add=(name,path)=>{if(!String.IsNullOrEmpty(path))list.Add(new KeyValuePair<string,string>(name,path.TrimEnd('\\')));};
  add("%LOCALAPPDATA%",Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
  add("%APPDATA%",Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
  add("%ProgramFiles(x86)%",Environment.GetEnvironmentVariable("ProgramFiles(x86)"));
  add("%ProgramFiles%",Environment.GetEnvironmentVariable("ProgramW6432")??Environment.GetEnvironmentVariable("ProgramFiles"));
  add("%WINDIR%",Environment.GetFolderPath(Environment.SpecialFolder.Windows));
  add("%USERPROFILE%",Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
  list.Sort((x,y)=>y.Value.Length.CompareTo(x.Value.Length));
  return list;
 }
 public static string CompactPath(string path) {
  if(String.IsNullOrEmpty(path))return path;
  foreach(var pair in Folders())
   if(path.StartsWith(pair.Value+"\\",StringComparison.OrdinalIgnoreCase))return pair.Key+path.Substring(pair.Value.Length);
  return path;
 }
 public static string ExpandPath(string path) {
  if(String.IsNullOrEmpty(path))return path;
  // %ProgramFiles% immer als 64-Bit-Ordner (C:\Program Files), auch wenn dieses Programm als 32-Bit-Prozess läuft.
  string programs=Environment.GetEnvironmentVariable("ProgramW6432");
  if(!String.IsNullOrEmpty(programs)&&path.StartsWith("%ProgramFiles%",StringComparison.OrdinalIgnoreCase))path=programs+path.Substring(14);
  return Environment.ExpandEnvironmentVariables(path);
 }
 // Einmalige Übernahme (ab 2.52 stehen keine Programme mehr im Programm selbst): Fehlt in Positionen.json
 // "_programme", wird die Programmliste aus Resources\Startwerte.json ("_programme", falls vorhanden) und den
 // eigenen Programmen ("_custom") gebildet und in Positionen.json geschrieben; vorher wird die Datei gesichert.
 // Ohne Positionen.json gilt Startwerte.json unverändert (mit oder ohne Programmliste).
 // Gibt eine Meldung für das Protokoll zurück, sonst null.
 public static Msg MigratePrograms() {
  if(!System.IO.File.Exists(Profiles))return null;
  byte[] bytes;
  var raw=Read(Profiles,out bytes);
  if(raw.ContainsKey(ProgramsKey))return null;
  string backup=BackupFile(Profiles,"vor-Programmliste",bytes);
  var programs=ProgramsFrom(LoadStart(),ProgramsKey);
  int start=programs.Count,custom=0;
  foreach(var e in CustomEntries(raw))
   if(!programs.Any(x=>String.Equals(x.Id,e.Id,StringComparison.OrdinalIgnoreCase))){programs.Add(e);custom++;}
  SetPrograms(raw,programs);
  raw.Remove(CustomKey);
  Write(Profiles,raw);
  return L.Both("Programmliste in Positionen.json angelegt: {0} Programme ({1} aus Startwerte.json, {2} selbst hinzugefügt){3}. Sicherung der bisherigen Datei: {4}.",programs.Count,start,custom,start==0?L.Both(" – keine Programmliste in Startwerte.json gefunden; weitere Programme über „Programm hinzufügen“ oder „Einstellungen importieren“ aufnehmen"):Msg.Plain(""),Display(backup));
 }
 // Export/Import (ab 2.52): die ganze Positionen.json – Programmliste, Positionen, Kanten, Anordnungen,
 // Navigation und Update-Einstellungen. "_export" enthält nur Angaben zur Datei und wird beim Import entfernt.
 public const string ExportKey="_export";
 public static void ExportSettings(string path) {
  var raw=LoadRaw();
  // Ab 2.78: PC-bezogene Werte gehören nicht in die Datei (sie werden beim Import ohnehin nicht übernommen).
  foreach(string key in LocalKeys)raw.Remove(key);
  raw[ExportKey]=new Dictionary<string,object>{{"Programm",AppInfo.Product},{"Version",AppInfo.Version},{"Datum",DateTime.Now.ToString("yyyy-MM-dd HH:mm")}};
  // Vom Benutzer gewähltes Ziel (auch Netzlaufwerk): ohne Ordnerprüfung; höchstens so groß, wie der Import wieder liest.
  byte[] bytes=ToBytes(raw);
  if(bytes.Length>ImportMaxBytes)throw L.Fail("Die Datei ist zu groß (höchstens {0} MB).",ImportMaxBytes/1024/1024);
  SafeFile.WriteBytes(path,bytes);
 }
 // Import (Globale Richtlinien, Projektstruktur › Sicherung wiederherstellen; ab 2.67): erst vollständig lesen und
 // mit Grenzen prüfen, dann Vorschau (ImportPreviewForm). Programme mit Netzwerkpfad und Sonderfälle (Dienst neu
 // starten, geplante Aufgabe beenden) nur mit eigenem Schalter; PC-bezogene Werte bleiben lokal.
 public const long ImportMaxBytes=8L*1024*1024;
 public const int ImportMaxPrograms=500,ImportMaxArrangements=100;
 // PC-bezogen, werden nie aus der Datei übernommen: Update-Schalter und letzte Prüfung ("_update"),
 // Navigation angeheftet ("_nav", Stecknadel), Sprache der Oberfläche ("_sprache", ab 2.77).
 // Zeilenhöhe der Programmliste ("_zeilenhoehe", ab 2.85).
 public static readonly string[] LocalKeys={"_update","_nav","_sprache","_zeilenhoehe"};
 // Liest eine exportierte Datei (auch eine Positionen.json oder Startwerte.json) und prüft sie.
 public static Dictionary<string,object> ReadSettings(string path) {
  // begrenzt lesen (ab 2.75, Globale Richtlinien „Begrenztes Lesen“): ein Öffnen, Grenze beim Lesen; geprüft und
  // übernommen wird genau dieser Text
  string text=SafeIo.ReadText(path,(int)ImportMaxBytes,Encoding.UTF8);
  if(text==null)throw L.Fail("Die Datei ist zu groß (höchstens {0} MB).",ImportMaxBytes/1024/1024);
  Dictionary<string,object> data;
  // Die Meldung des JSON-Lesers enthält den ganzen Dateiinhalt: nie anzeigen oder protokollieren (ab 2.94).
  try {data=Json().Deserialize<Dictionary<string,object>>(text);}
  catch(Exception) {throw L.Fail("Die Datei ist keine gültige JSON-Datei.");}
  if(data==null)throw L.Fail("Die Datei ist leer.");
  data.Remove(ExportKey);
  bool known=data.ContainsKey(ProgramsKey)||data.ContainsKey(CustomKey)||data.ContainsKey(ArrangementsKey)||data.Values.Any(x=>x is Dictionary<string,object>);
  if(!known)throw L.Fail("Die Datei enthält keine Einstellungen von {0}.",AppInfo.Product);
  foreach(string key in new[]{ProgramsKey,CustomKey}) {
   var items=data.ContainsKey(key)?data[key] as System.Collections.ICollection:null;
   if(items!=null&&items.Count>ImportMaxPrograms)throw L.Fail("Die Datei enthält zu viele Programme ({0}, höchstens {1}).",items.Count,ImportMaxPrograms);
   // Jede Programm-Id nur einmal (ab 2.68): Vorschau und Freigabe gelten sonst womöglich für einen anderen Datensatz.
   var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   if(items!=null&&!(data[key] is string))
    foreach(object item in items) {
     var record=item as Dictionary<string,object>;
     string id=record!=null?Field(record,"Id"):null;
     if(!String.IsNullOrEmpty(id)&&!ids.Add(id))throw L.Fail("Die Datei enthält die Programm-Id „{0}“ mehrfach.",id);
    }
  }
  if(data.ContainsKey(ArrangementsKey)&&!(data[ArrangementsKey] is Dictionary<string,object>))throw L.Fail("Die Anordnungen in der Datei sind ungültig.");
  int arrangements=Arrangements(data).Count;
  if(arrangements>ImportMaxArrangements)throw L.Fail("Die Datei enthält zu viele Anordnungen ({0}, höchstens {1}).",arrangements,ImportMaxArrangements);
  return data;
 }
 // Liste der Programme, die die Datei mitbringt (ab 2.52 "_programme", bis 2.51 "_custom").
 static string ImportListKey(Dictionary<string,object> data){return data.ContainsKey(ProgramsKey)?ProgramsKey:CustomKey;}
 // Startbefehle und Schreibziele (ab 2.68): Ein importierter Eintrag bringt Programmdatei, Parameter, Positionsdatei
 // bzw. Registry-Schlüssel mit. Übernommen werden sie nur, wenn sie genau so schon auf diesem PC stehen ("wie auf
 // diesem PC") oder in der Vorschau für den Eintrag freigegeben sind. Sonst gelten für ein hier bekanntes Programm
 // (gleiche Id) die Angaben von diesem PC, für ein unbekanntes nur die Fensterposition (kein Start, kein Schreibziel).
 static readonly string[] ActionKeys={"ProcessName","AltProcessName","Exe","Args","File","RegistryPath","Keys","RestartService","EndTask","AllowNetwork","ForceKill"};
 static Dictionary<string,Dictionary<string,object>> LocalRecords() {
  var result=new Dictionary<string,Dictionary<string,object>>(StringComparer.OrdinalIgnoreCase);
  Dictionary<string,object> raw;
  try {raw=LoadRaw();} catch {return result;}
  var items=raw!=null&&raw.ContainsKey(ProgramsKey)?raw[ProgramsKey] as System.Collections.IEnumerable:null;
  if(items!=null&&!(raw[ProgramsKey] is string))
   foreach(object item in items) {
    var record=item as Dictionary<string,object>;
    var e=ProgramFromRecord(record);
    if(e!=null&&!result.ContainsKey(e.Id))result[e.Id]=record;
   }
  return result;
 }
 static bool SameKeys(string[] a,string[] b){return (a??new string[0]).SequenceEqual(b??new string[0],StringComparer.Ordinal);}
 static bool SameActions(Entry a,Entry b) {
  Func<string,string,bool> same=(x,y)=>String.Equals(x??"",y??"",StringComparison.OrdinalIgnoreCase);
  return same(a.ProcessName,b.ProcessName)&&same(a.AltProcessName,b.AltProcessName)&&same(CompactPath(a.Exe),CompactPath(b.Exe))&&
   String.Equals(a.Args??"",b.Args??"",StringComparison.Ordinal)&&same(CompactPath(a.File),CompactPath(b.File))&&same(a.RegistryPath,b.RegistryPath)&&
   a.WindowOnly==b.WindowOnly&&SameKeys(a.Keys,b.Keys)&&same(a.RestartService,b.RestartService)&&same(a.EndTask,b.EndTask)&&
   a.AllowNetwork==b.AllowNetwork&&a.ForceKill==b.ForceKill;
 }
 static bool HasActions(Entry e){return !String.IsNullOrEmpty(e.Exe)||!e.WindowOnly||e.RestartService!=null||e.EndTask!=null||e.AllowNetwork||e.ForceKill;}
 // Gültige Programmeinträge der Datei in Dateireihenfolge – dieselbe Liste für Vorschau und Übernahme.
 static List<KeyValuePair<Dictionary<string,object>,Entry>> ImportRecords(Dictionary<string,object> data,string key) {
  var result=new List<KeyValuePair<Dictionary<string,object>,Entry>>();
  var items=data.ContainsKey(key)?data[key] as System.Collections.IEnumerable:null;
  if(items==null||data[key] is string)return result;
  var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(object item in items) {
   var record=item as Dictionary<string,object>;
   var e=ProgramFromRecord(record);
   if(e!=null&&ids.Add(e.Id))result.Add(new KeyValuePair<Dictionary<string,object>,Entry>(record,e));
  }
  return result;
 }
 // Freigabe gilt für genau diesen Datensatz: Id und alle Aktionsfelder, wie sie in der Datei stehen.
 static string ApprovalKey(Dictionary<string,object> record) {
  var values=new List<object>();
  foreach(string k in ActionKeys)values.Add(record.ContainsKey(k)?record[k]:null);
  return Field(record,"Id")+"\n"+Json().Serialize(values);
 }
 static List<string> Specials(Entry e) {
  var specials=new List<string>();
  if(e.RestartService!=null)specials.Add(L.F("Dienst „{0}“ neu starten",e.RestartService));
  if(e.EndTask!=null)specials.Add(L.F("geplante Aufgabe „{0}“ beenden",e.EndTask));
  if(e.ForceKill)specials.Add(L.T("ohne Rückfrage beenden"));
  return specials;
 }
 public static List<ImportItem> AnalyzeImport(Dictionary<string,object> data) {
  var result=new List<ImportItem>();
  var local=LocalRecords();
  foreach(var pair in ImportRecords(data,ImportListKey(data))) {
   var e=pair.Value;
   var item=new ImportItem{Id=e.Id,Key=ApprovalKey(pair.Key),Name=e.Name,Group=e.Group};
   item.Start=String.IsNullOrEmpty(e.Exe)?"":CompactPath(e.Exe)+(String.IsNullOrEmpty(e.Args)?"":" "+e.Args);
   item.Target=e.WindowOnly?"":e.Registry?L.F("Registry HKCU\\{0} – Werte: {1}",e.RegistryPath,String.Join(", ",e.Keys)):L.F("Datei {0} – Felder: {1}",CompactPath(e.File),String.Join(", ",e.Keys));
   var specials=Specials(e);
   item.Special=specials.Count>0?String.Join(", ",specials):null;
   item.Indirect=IndirectProgram(e);
   item.Network=UsesNetwork(e)||item.Indirect;
   Dictionary<string,object> mine;
   item.Local=local.TryGetValue(e.Id,out mine);
   item.Known=!HasActions(e)||(item.Local&&SameActions(ProgramFromRecord(mine),e));
   Msg blocked=WriteTargetProblem(e)??ProgramFileProblem(e);
   item.Blocked=blocked==null?null:blocked.Ui;
   result.Add(item);
  }
  return result;
 }
 // Endgültige Einstellungen aus der Datei: Netzwerk-Programme bzw. Sonderfälle nur mit Zustimmung, Startbefehle und
 // Schreibziele nur "wie auf diesem PC" (dann mit den Feldern von diesem PC) oder für genau diesen Datensatz
 // freigegeben (approved = ImportItem.Key), lokale Werte (LocalKeys) aus der bisherigen Positionen.json.
 // Ungültige Programmeinträge fallen weg.
 public static Dictionary<string,object> PrepareImport(Dictionary<string,object> data,bool network,bool special,ICollection<string> approved) {
  var copy=Json().Deserialize<Dictionary<string,object>>(Json().Serialize(data));
  var local=LocalRecords();
  foreach(string key in new[]{ProgramsKey,CustomKey}) {
   if(!copy.ContainsKey(key))continue;
   var kept=new List<object>();
   foreach(var pair in ImportRecords(copy,key)) {
    var record=pair.Key;
    var e=pair.Value;
    bool net=UsesNetwork(e)||IndirectProgram(e);
    if(!network&&net)continue;
    Dictionary<string,object> mine;
    bool isLocal=local.TryGetValue(e.Id,out mine);
    bool known=!HasActions(e)||(isLocal&&SameActions(ProgramFromRecord(mine),e));
    bool allowed=WriteTargetProblem(e)==null&&ProgramFileProblem(e)==null;
    bool freed=allowed&&!known&&approved!=null&&approved.Contains(ApprovalKey(record));
    if(freed) {
     if(!special)foreach(string k in new[]{"RestartService","EndTask","ForceKill"})record.Remove(k);
     // Netzwerk/indirektes Ziel nur mit Schalter und Freigabe startbar
     if(net)record["AllowNetwork"]=true;else record.Remove("AllowNetwork");
    } else if(isLocal) {
     // bekannt oder nicht freigegeben, Programm gibt es hier: Aktionsfelder von diesem PC
     foreach(string k in ActionKeys){if(mine.ContainsKey(k))record[k]=mine[k];else record.Remove(k);}
    } else {
     // unbekanntes Programm ohne Freigabe: nur Name, Gruppe und Fensterposition (kein Start, kein Schreibziel)
     foreach(string k in ActionKeys)if(k!="ProcessName")record.Remove(k);
    }
    kept.Add(record);
   }
   copy[key]=kept;
  }
  foreach(string key in LocalKeys)copy.Remove(key);
  var current=System.IO.File.Exists(Profiles)?Read(Profiles):null;
  if(current!=null)foreach(string key in LocalKeys)if(current.ContainsKey(key))copy[key]=current[key];
  return copy;
 }
 // Zugelassene Schreibziele (ab 2.68), geprüft beim Import und vor jedem Schreiben:
 // - Positionsdatei: .json unter %LOCALAPPDATA% oder %APPDATA%, nicht im Netzwerk, nicht im eigenen Einstellungsordner,
 //   ohne Reparse Point (Verknüpfung, Junction, symbolischer Link) im Pfad.
 // - Registry: HKCU\Software\…, nicht unter Classes, Policies, Wow6432Node, Windows\CurrentVersion (z.B. Run),
 //   Windows NT\CurrentVersion (z.B. Winlogon) und Command Processor (AutoRun).
 static readonly string[] BlockedRegistry={@"Software\Classes",@"Software\Policies",@"Software\Wow6432Node",@"Software\Microsoft\Windows\CurrentVersion",
  @"Software\Microsoft\Windows NT\CurrentVersion",@"Software\Microsoft\Command Processor"};
 public static Msg WriteTargetProblem(Entry e) {
  if(e.WindowOnly)return null;
  if(e.Registry) {
   // "_Registrytypen" ist im Profil für die Wertearten reserviert und darf kein Registry-Wert in Keys sein
   if(e.Keys!=null&&e.Keys.Any(k=>String.Equals(k,RegistryTypesKey,StringComparison.OrdinalIgnoreCase)))
    return L.Both("Registry-Wert „{0}“ ist reserviert",RegistryTypesKey);
   string key=e.RegistryPath??"";
   if(key.StartsWith("\\")||key.EndsWith("\\")||key.Contains("\\\\")||!key.StartsWith(@"Software\",StringComparison.OrdinalIgnoreCase)||key.Split('\\').Any(x=>x.Trim()=="."||x.Trim()==".."))
    return L.Both("Registry-Schlüssel außerhalb von HKCU\\Software");
   foreach(string blocked in BlockedRegistry)
    if(key.Equals(blocked,StringComparison.OrdinalIgnoreCase)||key.StartsWith(blocked+"\\",StringComparison.OrdinalIgnoreCase))return L.Both("Registry-Schlüssel HKCU\\{0} ist nicht zugelassen",blocked);
   return null;
  }
  string path;
  try {path=Path.GetFullPath(e.File);} catch {return L.Both("Ungültiger Pfad der Positionsdatei");}
  if(IsNetworkPath(path))return L.Both("Positionsdatei im Netzwerk");
  if(!path.EndsWith(".json",StringComparison.OrdinalIgnoreCase))return L.Both("Positionsdatei ist keine .json-Datei");
  string root=null;
  foreach(var folder in new[]{Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ApplicationData}) {
   string r=Environment.GetFolderPath(folder).TrimEnd('\\');
   if(r.Length>0&&path.StartsWith(r+"\\",StringComparison.OrdinalIgnoreCase))root=r;
  }
  if(root==null)return L.Both("Positionsdatei außerhalb von %LOCALAPPDATA% bzw. %APPDATA%");
  if(path.StartsWith(Root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))return L.Both("Positionsdatei im Einstellungsordner von {0}",AppInfo.Product);
  if(HasReparsePoint(path,root))return L.Both("Positionsdatei hinter einer Verknüpfung (Reparse Point)");
  return null;
 }
 // Programm starten (ab 2.68, gemeinsam für Wiederherstellen und Fensterprogramme): Pfad unmittelbar vorher auflösen
 // und prüfen – nur .exe, vorhanden, nicht im Netzwerk und ohne Reparse Point im Pfad (außer der Eintrag erlaubt es,
 // "AllowNetwork", z.B. nach Freigabe beim Import). Gestartet wird die EXE direkt (ohne Shell); nur wenn Windows dafür
 // Administratorrechte verlangt (z.B. Task-Manager), über die Shell mit demselben geprüften .exe-Pfad.
 // Läuft Fensterpositionen selbst mit Administratorrechten, startet die Windows-Oberfläche das Programm mit normalen
 // Rechten (ab 2.97, Updater.StartNormal); geht das nicht, wird nichts gestartet (Ausnahme). Rückgabe: null oder ein
 // Hinweis, dass der Start noch nicht bestätigt ist (Ausgang unklar, nicht noch einmal starten).
 public static Msg StartProgram(Entry e) {
  Msg problem=ProgramPathProblem(e);
  if(problem!=null)throw new TextException(problem+L.Both(" – nicht gestartet.")+(L.IsAny("Programmdatei liegt im Netzwerk oder auf einem Laufwerk unbekannter Art",problem.Ui)||L.IsAny("Programmdatei liegt hinter einer Verknüpfung (Reparse Point)",problem.Ui)?L.Both(" Freigabe im Eintrag: \"AllowNetwork\": true."):Msg.Plain("")));
  string exe=Path.GetFullPath(e.Exe);
  if(!System.IO.File.Exists(exe))throw L.Fail("Programmdatei fehlt: {0}",e.Exe);
  if(Updater.StartsOverDesktop)return Updater.StartNormal(exe,e.Args??"",Path.GetDirectoryName(exe));
  var info=new ProcessStartInfo(exe,e.Args??""){WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false};
  try {using(Process.Start(info)){}}
  catch(System.ComponentModel.Win32Exception ex) {
   if(ex.NativeErrorCode!=740)throw; // ERROR_ELEVATION_REQUIRED
   info.UseShellExecute=true;
   using(Process.Start(info)){}
  }
  return null;
 }
 // Pfadprüfung der Programmdatei (ab 2.68) vor jedem Dateisystemzugriff auf sie: zuerst ohne Zugriff (Text und
 // Laufwerkstyp) Netzwerkpfade erkennen, erst danach lokal nach Reparse Points suchen (von der Wurzel abwärts, an
 // einem Reparse Point wird nicht weiter abgefragt). Mit "AllowNetwork" entfallen Netzwerk- und Reparse-Prüfung.
 public static Msg ProgramPathProblem(Entry e) {
  if(String.IsNullOrEmpty(e.Exe))return L.Both("Keine Programmdatei eingetragen");
  string exe;
  try {exe=Path.GetFullPath(e.Exe);} catch {return L.Both("Ungültiger Pfad der Programmdatei");}
  if(!exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return L.Both("Programmdatei ist keine .exe-Datei");
  if(e.AllowNetwork)return null;
  if(IsNetworkPath(exe))return L.Both("Programmdatei liegt im Netzwerk oder auf einem Laufwerk unbekannter Art");
  if(HasReparsePoint(exe,Path.GetPathRoot(exe)))return L.Both("Programmdatei liegt hinter einer Verknüpfung (Reparse Point)");
  return null;
 }
 // Programmdatei vorhanden? Abgefragt wird nur nach bestandener Pfadprüfung, sonst false ohne Zugriff.
 public static bool ProgramFileExists(Entry e) {
  return ProgramPathProblem(e)==null&&System.IO.File.Exists(Path.GetFullPath(e.Exe));
 }
 // Systemprogramme nur über feste Pfade, nie über den Suchpfad (Globale Richtlinien, ab 2.68).
 public static string SystemExe(string name){return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),name);}
 // Programmdatei: nur .exe (keine Verknüpfung, kein Skript), sonst würde der Start etwas anderes ausführen.
 public static Msg ProgramFileProblem(Entry e) {
  if(String.IsNullOrEmpty(e.Exe))return null;
  return e.Exe.TrimEnd().EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?null:L.Both("Programmdatei ist keine .exe-Datei");
 }
 // Indirektes Ziel: Programmdatei oder Positionsdatei hinter einem Reparse Point (z.B. App-Ausführungsalias,
 // Junction, symbolischer Link). Wohin Windows dann tatsächlich geht, lässt sich vorab nicht sicher sagen; solche
 // Einträge gelten wie Netzwerkpfade und brauchen denselben Schalter.
 public static bool IndirectProgram(Entry e) {
  // Programmdatei und Positionsdatei so aufgelöst wie beim späteren Zugriff (Path.GetFullPath), dazu Pfade in den
  // Parametern relativ zum Programmordner (ab 2.75, Globale Richtlinien vom 27.11.2026)
  var paths=new List<string>();
  foreach(string file in new[]{e.Exe,e.File}) {
   if(String.IsNullOrEmpty(file))continue;
   string full=ResolveLikeAccess(file,null,true);
   if(full==null)return true; // nicht auflösbar: wie indirekt
   paths.Add(full);
  }
  foreach(string full in ArgPaths(e)) {
   if(full==null)return true;
   paths.Add(full);
  }
  foreach(string path in paths) {
   try {
    if(IsNetworkPath(path))continue; // Netzwerkpfade nie abfragen (zählen ohnehin als Netzwerk)
    if(HasReparsePoint(path,Path.GetPathRoot(path)))return true;
   } catch {return true;}
  }
  return false;
 }
 // Pfad aus einer Sicherung so auflösen wie beim späteren Zugriff (ab 2.75, Globale Richtlinien vom 27.11.2026,
 // Referenz: Dock Pilot ab 1.87, Backup.IsNetwork/IsNetworkIcon): Programm- und Positionsdatei über Path.GetFullPath
 // (wie StartProgram und WriteTargetProblem), Pfade in Parametern relativ zum Programmordner (Arbeitsordner des
 // gestarteten Programms). Rückgabe: vollständiger Pfad, "" = keine Dateiangabe (z. B. https:, shell:, Name ohne
 // Ordnerteil in den Parametern), null = nicht eindeutig auflösbar (gilt wie ein Netzwerkpfad).
 static string ResolveLikeAccess(string value,string baseDir,bool alwaysFile) {
  if(String.IsNullOrEmpty(value))return "";
  string p=value.Trim().Trim('"');
  if(p.Length==0)return "";
  string x=Environment.ExpandEnvironmentVariables(p).Replace('/','\\');
  if(x.StartsWith(@"\\",StringComparison.Ordinal)||x.StartsWith("file:",StringComparison.OrdinalIgnoreCase))return x; // Netzwerk bzw. Geräte-/Dateiadresse: IsNetworkPath entscheidet
  bool drive=x.Length>=2&&Char.IsLetter(x[0])&&x[1]==':';
  if(!drive&&x.IndexOf(':')>=0)return ""; // Adresse wie https:, shell: – keine Dateiangabe
  bool folderPart=drive||x.IndexOf('\\')>=0||x.StartsWith(".",StringComparison.Ordinal);
  if(!folderPart&&!alwaysFile)return "";
  try {
   return Path.GetFullPath(baseDir==null||Path.IsPathRooted(x)?x:Path.Combine(baseDir,x));
  } catch {return null;}
 }
 // Pfade in den Parametern (Token, auch nach "=") relativ zum Programmordner aufgelöst; null-Einträge = unklar.
 static List<string> ArgPaths(Entry e) {
  var result=new List<string>();
  if(String.IsNullOrEmpty(e.Args))return result;
  string baseDir=null;
  try {if(!String.IsNullOrEmpty(e.Exe))baseDir=Path.GetDirectoryName(Path.GetFullPath(e.Exe));} catch {result.Add(null);return result;}
  try {
   foreach(System.Text.RegularExpressions.Match m in new System.Text.RegularExpressions.Regex("\"([^\"]*)\"|([^\\s\"]\\S*)",System.Text.RegularExpressions.RegexOptions.None,TimeSpan.FromMilliseconds(250)).Matches(e.Args)) {
    string token=m.Groups[1].Success?m.Groups[1].Value:m.Groups[2].Value;
    var candidates=new List<string>{token};
    int equals=token.IndexOf('=');
    if(equals>=0)candidates.Add(token.Substring(equals+1));
    foreach(string c in candidates) {
     string full=ResolveLikeAccess(c,baseDir,false);
     if(full==null||full.Length>0)result.Add(full);
    }
   }
  } catch(System.Text.RegularExpressions.RegexMatchTimeoutException) {result.Add(null);}
  return result;
 }
 // Reparse Point im Pfad unterhalb von root: von oben nach unten, nur vorhandene Teile; an einem Reparse Point wird
 // nicht weiter abgefragt (sonst würde Windows ihm folgen, z.B. zu einem Server). Fehler gelten als Reparse Point.
 public static bool HasReparsePoint(string path,string root) {
  try {
   string full=Path.GetFullPath(path);
   string stop=(root??"").TrimEnd('\\');
   var parts=new List<string>();
   for(string current=full;!String.IsNullOrEmpty(current)&&current.TrimEnd('\\').Length>stop.Length;current=Path.GetDirectoryName(current))parts.Add(current);
   parts.Reverse();
   foreach(string part in parts) {
    FileAttributes attributes;
    try {attributes=System.IO.File.GetAttributes(part);}
    catch(FileNotFoundException) {return false;}
    catch(DirectoryNotFoundException) {return false;}
    if((attributes&FileAttributes.ReparsePoint)!=0)return true;
   }
  } catch {return true;}
  return false;
 }
 // Netzwerkpfade (Globale Richtlinien, Sicherung wiederherstellen): nach ExpandEnvironmentVariables \\Server\…,
 // \\?\UNC\…, //Server/…, file://Server/… und verbundene Netzlaufwerke (DriveType Network, ohne den Server anzusprechen).
 // Gerätepfade: \\?\X:\ wird auf X:\ gekürzt, alle anderen gelten als Netzwerk.
 public static bool IsNetworkPath(string path) {
  if(String.IsNullOrEmpty(path))return false;
  string p=Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')).Replace('/','\\');
  if(p.StartsWith("file:",StringComparison.OrdinalIgnoreCase)) {
   string rest=p.Substring(5).TrimStart('\\');
   if(rest.Length>=2&&Char.IsLetter(rest[0])&&rest[1]==':')p=rest;else return true;
  }
  if(p.StartsWith(@"\\?\",StringComparison.Ordinal)) {
   string rest=p.Substring(4);
   if(rest.Length>=2&&Char.IsLetter(rest[0])&&rest[1]==':')p=rest;else return true;
  }
  if(p.StartsWith(@"\\",StringComparison.Ordinal))return true;
  if(p.Length>=2&&Char.IsLetter(p[0])&&p[1]==':') {
   // Laufwerkstyp unbekannt (Abfrage scheitert, Typ Unknown/NoRootDirectory): wie Netzwerk behandeln – ohne
   // Freigabe wird dann nicht auf den Pfad zugegriffen (ab 2.68).
   try {
    var type=new DriveInfo(p.Substring(0,1)).DriveType;
    return type==DriveType.Network||type==DriveType.Unknown||type==DriveType.NoRootDirectory;
   } catch {return true;}
  }
  return false;
 }
 // Programm, Positionsdatei oder ein Pfad in den Parametern liegt im Netzwerk.
 public static bool UsesNetwork(Entry e) {
  if(IsNetworkPath(e.Exe)||IsNetworkPath(e.File))return true;
  // relative Angaben erst auflösen wie beim späteren Zugriff, dann prüfen (ab 2.75); unklar = wie Netzwerk
  foreach(string file in new[]{e.Exe,e.File}) {
   if(String.IsNullOrEmpty(file))continue;
   string full=ResolveLikeAccess(file,null,true);
   if(full==null||(full.Length>0&&IsNetworkPath(full)))return true;
  }
  foreach(string full in ArgPaths(e))if(full==null||IsNetworkPath(full))return true;
  if(String.IsNullOrEmpty(e.Args))return false;
  // Parameter stammen ggf. aus einer importierten Sicherung (fremde Daten): Regex mit Zeitlimit 250 ms; die beiden
  // Alternativen beginnen mit verschiedenen Zeichen (" bzw. kein "), damit die Laufzeit linear bleibt. Zeitüberschreitung
  // = nicht eindeutig prüfbar, gilt wie ein Netzwerkpfad (nur mit Freigabe).
  try {
   foreach(System.Text.RegularExpressions.Match m in new System.Text.RegularExpressions.Regex("\"([^\"]*)\"|([^\\s\"]\\S*)",System.Text.RegularExpressions.RegexOptions.None,TimeSpan.FromMilliseconds(250)).Matches(e.Args)) {
    string token=m.Groups[1].Success?m.Groups[1].Value:m.Groups[2].Value;
    if(IsNetworkPath(token))return true;
    int equals=token.IndexOf('=');
    if(equals>=0&&IsNetworkPath(token.Substring(equals+1)))return true;
   }
  } catch(System.Text.RegularExpressions.RegexMatchTimeoutException) {return true;}
  return false;
 }
 // Ersetzt Positionen.json (Globale Richtlinien): Inhalt prüfen, vollständig in eine Hilfsdatei schreiben, dann den
 // bisherigen Stand sichern (scheitert das, wird nichts ersetzt), dann austauschen (SafeFile, ab 2.94); bei einem
 // Fehler danach den alten Stand zurückholen. Bei älteren Dateien wird die Programmliste angelegt.
 // Gibt den Pfad der Sicherung zurück (null, wenn es noch keine Positionen.json gab).
 public static string ReplaceSettings(Dictionary<string,object> data) {
  string backup=null;
  byte[] bytes=ToBytes(data);
  if(bytes.Length>ReadMaxBytes)throw L.Fail("Die Datei ist zu groß (höchstens 16 MB): {0}",Profiles);
  if(Json().Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(bytes))==null)throw L.Fail("Die Hilfsdatei ist nicht lesbar.");
  // before läuft nach dem Schreiben der Hilfsdatei, unmittelbar vor dem Austausch (bei einer Wiederholung erneut).
  SafeFile.WriteBytes(Profiles,bytes,true,true,true,()=>{if(backup==null&&System.IO.File.Exists(Profiles))backup=BackupFile(Profiles,"vor-Import");});
  try {MigratePrograms();}
  catch {
   if(backup!=null)try {CopyFile(backup,Profiles,true);} catch {}
   throw;
  }
  return backup;
 }
 static string Field(Dictionary<string,object> d,string key){return d.ContainsKey(key)&&d[key]!=null?Convert.ToString(d[key]):null;}
 // Verschachtelung höchstens 64 Ebenen (ab 2.94, Globale Richtlinien › Schutz vor fremden Daten; bisher 200).
 public static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength=16000000, RecursionLimit=64 }; }
 // JSON-Dateien (Positionen.json, Startwerte, Positionsdateien der Programme) begrenzt lesen (ab 2.75): ein Öffnen,
 // höchstens 16 MB (so viel lässt auch der JSON-Leser zu); größer = Fehler wie bei einer unlesbaren Datei.
 public const int ReadMaxBytes=16*1024*1024;
 public static Dictionary<string,object> Read(string path) {byte[] raw;return Read(path,out raw);}
 // raw = genau die gelesenen Bytes, damit eine Sicherung denselben Stand enthält wie die Prüfung (ab 2.94, Regel „Prüfen
 // und Sichern aus demselben Lesevorgang“). Fehler des JSON-Lesers enthalten den ganzen Dateiinhalt und werden deshalb
 // durch eine eigene Meldung ersetzt.
 static Dictionary<string,object> Read(string path,out byte[] raw) {
  raw=SafeIo.ReadBytes(path,ReadMaxBytes);
  if(raw==null)throw L.Fail("Die Datei ist zu groß (höchstens 16 MB): {0}",path);
  string text=SafeIo.Decode(raw,Encoding.UTF8);
  try {return Json().Deserialize<Dictionary<string,object>>(text);}
  catch(Exception) {throw L.Fail("Die Datei ist keine gültige JSON-Datei oder zu tief verschachtelt: {0}",path);}
 }
 static byte[] ToBytes(object value){return new UTF8Encoding(false).GetBytes(Json().Serialize(value));}
 // Automatisch geschriebene JSON-Dateien (Positionen.json, Sicherungen, Positionsdateien der Programme): gemeinsame
 // SafeFile.cs (ab 2.94) – Hilfsdatei mit Zufallsnamen, nur neu angelegt, über denselben Handle umbenannt; mit
 // Administratorrechten nur in einem geprüften Ordner ohne Umleitung. Schreiben mit derselben Grenze wie Lesen.
 public static void Write(string path, object value) {
  byte[] bytes=ToBytes(value);
  if(bytes.Length>ReadMaxBytes)throw L.Fail("Die Datei ist zu groß (höchstens 16 MB): {0}",path);
  SafeFile.WriteBytes(path,bytes,true,true);
 }
 // Anordnungen (ab 2.48): Neben der Standard-Anordnung (Werte direkt in Positionen.json) lassen sich weitere
 // Anordnungen anlegen, z.B. "Arbeit" und "Spielen". Sie stehen in Positionen.json unter "_anordnungen" und enthalten
 // je Anordnung die Programmpositionen und die Kanten-Einstellungen; die aktive steht unter "_anordnung".
 // Programmliste, ausgeblendete Programme, Navigation und Update-Einstellungen gelten für alle Anordnungen.
 // Load() liefert immer die Sicht der aktiven Anordnung, SaveProfiles() schreibt sie an die richtige Stelle zurück.
 public const string ArrangementsKey="_anordnungen",ActiveKey="_anordnung",StandardName="Standard";
 static readonly string[] PerArrangement={"_edges","_edgegaps","_edgerefs","_gap","_skip","_alignment","_auswahl"};
 // Nur für diesen Programmlauf (Aufruf mit --wiederherstellen "Name"); wird nicht gespeichert.
 public static string Override;
 public static bool IsArrangementKey(string key){return !key.StartsWith("_")||Array.IndexOf(PerArrangement,key)>=0;}
 public static Dictionary<string,object> Arrangements(Dictionary<string,object> raw) {
  var found=raw!=null&&raw.ContainsKey(ArrangementsKey)?raw[ArrangementsKey] as Dictionary<string,object>:null;
  return found??new Dictionary<string,object>();
 }
 // Gespeicherter Name in der Schreibweise der Datei (Groß/klein egal), sonst null.
 public static string FindArrangement(Dictionary<string,object> raw,string name) {
  if(String.IsNullOrEmpty(name))return null;
  if(String.Equals(name,StandardName,StringComparison.OrdinalIgnoreCase))return StandardName;
  foreach(string key in Arrangements(raw).Keys)if(String.Equals(key,name,StringComparison.OrdinalIgnoreCase))return key;
  return null;
 }
 public static string ActiveName(Dictionary<string,object> raw) {
  string name=FindArrangement(raw,Override);
  if(name==null&&raw!=null&&raw.ContainsKey(ActiveKey))name=FindArrangement(raw,Convert.ToString(raw[ActiveKey]));
  return name??StandardName;
 }
 public static List<string> ArrangementNames(Dictionary<string,object> raw) {
  var names=new List<string>(Arrangements(raw).Keys);
  names.Sort(StringComparer.CurrentCultureIgnoreCase);
  names.Insert(0,StandardName);
  return names;
 }
 // Inhalt von Positionen.json, wie er in der Datei steht (ohne Umrechnung auf die aktive Anordnung).
 public static Dictionary<string,object> LoadRaw() {
  if(System.IO.File.Exists(Profiles))return Read(Profiles);
  return LoadStart();
 }
 // Sicht der aktiven Anordnung: globale Einstellungen + Positionen und Kanten der Anordnung.
 public static Dictionary<string,object> Load() {
  var raw=LoadRaw();
  string active=ActiveName(raw);
  if(active==StandardName)return raw;
  var view=new Dictionary<string,object>();
  foreach(var pair in raw)if(!IsArrangementKey(pair.Key))view[pair.Key]=pair.Value;
  var data=Arrangements(raw)[active] as Dictionary<string,object>;
  if(data!=null)foreach(var pair in data)if(IsArrangementKey(pair.Key))view[pair.Key]=pair.Value;
  return view;
 }
 // Sicht der aktiven Anordnung zurückschreiben (statt Write(Profiles,…)): Werte der Anordnung landen unter
 // "_anordnungen", globale Einstellungen direkt in Positionen.json, die anderen Anordnungen bleiben unverändert.
 public static void SaveProfiles(Dictionary<string,object> view) {
  var raw=System.IO.File.Exists(Profiles)?Read(Profiles):new Dictionary<string,object>();
  string active=ActiveName(raw);
  var output=new Dictionary<string,object>();
  if(active==StandardName) {
   foreach(var pair in view)if(pair.Key!=ArrangementsKey&&pair.Key!=ActiveKey)output[pair.Key]=pair.Value;
  } else {
   foreach(var pair in raw)if(IsArrangementKey(pair.Key))output[pair.Key]=pair.Value;
   foreach(var pair in view)if(!IsArrangementKey(pair.Key)&&pair.Key!=ArrangementsKey&&pair.Key!=ActiveKey)output[pair.Key]=pair.Value;
   var arrangements=new Dictionary<string,object>(Arrangements(raw));
   var data=new Dictionary<string,object>();
   foreach(var pair in view)if(IsArrangementKey(pair.Key))data[pair.Key]=pair.Value;
   arrangements[active]=data;
   output[ArrangementsKey]=arrangements;
  }
  if(active==StandardName&&raw.ContainsKey(ArrangementsKey))output[ArrangementsKey]=raw[ArrangementsKey];
  if(raw.ContainsKey(ActiveKey))output[ActiveKey]=raw[ActiveKey];
  Write(Profiles,output);
 }
 public static void SetActiveArrangement(string name) {
  var raw=LoadRaw();
  if(name==StandardName)raw.Remove(ActiveKey);else raw[ActiveKey]=name;
  Write(Profiles,raw);
 }
 // Neue Anordnung als Kopie der Werte aus view (Positionen und Kanten); wird gleich aktiv.
 public static void CreateArrangement(string name,Dictionary<string,object> view) {
  var raw=LoadRaw();
  var arrangements=new Dictionary<string,object>(Arrangements(raw));
  var data=new Dictionary<string,object>();
  foreach(var pair in view)if(IsArrangementKey(pair.Key))data[pair.Key]=pair.Value;
  arrangements[name]=Json().Deserialize<Dictionary<string,object>>(Json().Serialize(data));
  raw[ArrangementsKey]=arrangements;
  raw[ActiveKey]=name;
  Write(Profiles,raw);
 }
 public static void RenameArrangement(string oldName,string newName) {
  var raw=LoadRaw();
  var arrangements=new Dictionary<string,object>(Arrangements(raw));
  if(!arrangements.ContainsKey(oldName))return;
  object data=arrangements[oldName];
  arrangements.Remove(oldName);
  arrangements[newName]=data;
  raw[ArrangementsKey]=arrangements;
  if(raw.ContainsKey(ActiveKey)&&Convert.ToString(raw[ActiveKey])==oldName)raw[ActiveKey]=newName;
  Write(Profiles,raw);
 }
 public static void DeleteArrangement(string name) {
  var raw=LoadRaw();
  var arrangements=new Dictionary<string,object>(Arrangements(raw));
  arrangements.Remove(name);
  if(arrangements.Count==0)raw.Remove(ArrangementsKey);else raw[ArrangementsKey]=arrangements;
  if(raw.ContainsKey(ActiveKey)&&Convert.ToString(raw[ActiveKey])==name)raw.Remove(ActiveKey);
  Write(Profiles,raw);
 }
 // Startwerte.json liegt im Ordner Resources (früher direkt neben der EXE). Sie enthält eigene Startpositionen
 // und ab 2.52 die Programmliste ("_programme") für neue Einstellungen; StartOverride nur für den Selbsttest.
 public static string StartOverride;
 // Automatischer Zugriff (Globale Richtlinien 25.11.2026, „Automatische Dateizugriffe“): Startwerte.json wird nur
 // gelesen, wenn der Programmordner lokal ist und über keine Umleitung führt (SafeToTouch); sonst leere Startwerte und
 // ein Hinweis im Protokoll (StartNote).
 public static Msg StartNote;
 static Dictionary<string,object> LoadStart() {
  string folder=AppDomain.CurrentDomain.BaseDirectory;
  bool missing;
  if(StartOverride==null&&!SafeToTouch(folder,out missing)) {
   StartNote=L.Both("Startwerte.json nicht gelesen: Der Programmordner liegt im Netzwerk, in OneDrive oder hinter einer Verknüpfung (Reparse Point).");
   return new Dictionary<string,object>();
  }
  string start=StartOverride??Path.Combine(folder,"Resources","Startwerte.json");
  if(StartOverride==null&&!(SafeToTouch(start,out missing)&&!missing))start=Path.Combine(folder,"Startwerte.json");
  // Ohne Startwerte (z.B. nur die EXE aus einem GitHub-Release) mit leeren Positionen beginnen.
  if(StartOverride==null&&!(SafeToTouch(start,out missing)&&!missing))return new Dictionary<string,object>();
  if(!System.IO.File.Exists(start))return new Dictionary<string,object>();
  return Read(start);
 }
 // Automatische Dateizugriffe (Globale Richtlinien 25.11.2026, Referenz RDP Pilot 1.58, RdpFile.SafeToTouch):
 // true = lokaler Pfad ohne Umleitung, darf ohne ausdrückliche Auswahl gelesen werden; missing = existiert nicht.
 // Jeder Pfadteil wird von der Wurzel an geprüft, ohne einem Reparse Point zu folgen; Netzwerk, OneDrive und
 // jeder Zweifel = false.
 public static bool SafeToTouch(string path,out bool missing) {
  missing=false;
  return !UnderOneDrive(path)&&LocalPath(path,out missing);
 }
 // Lokal und in keinem Pfadteil umgeleitet; OneDrive zählt hier nicht als Umleitung.
 static bool LocalPath(string path,out bool missing) {
  missing=false;
  if(String.IsNullOrEmpty(path)||IsNetworkPath(path))return false;
  try {
   string full=Path.GetFullPath(path);
   string root=Path.GetPathRoot(full);
   if(String.IsNullOrEmpty(root)||root.Length!=3||root[1]!=':')return false;
   string current=root;
   foreach(string part in full.Substring(root.Length).Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries)) {
    current=Path.Combine(current,part);
    FileAttributes attributes;
    try {attributes=System.IO.File.GetAttributes(current);}
    catch(FileNotFoundException){missing=true;return true;}
    catch(DirectoryNotFoundException){missing=true;return true;}
    if((attributes&FileAttributes.ReparsePoint)!=0)return false;
   }
   return true;
  } catch {return false;}
 }
 // Vor Zugriffen auf den eigenen Datenordner, die nicht über SafeFile laufen (Auflisten beim Aufräumen der Protokolle, ab
 // 2.94): mit Administratorrechten nur lokal und ohne Umleitung. SafeFile prüft selbst, seit Stand 23.12.2026 00:52 schon
 // vor dem ersten Zugriff auf jeden Pfadteil.
 public static void CheckWrite(string path) {
  bool admin;
  try {
   using(var id=System.Security.Principal.WindowsIdentity.GetCurrent())
    admin=new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
  } catch {admin=true;} // im Zweifel ja, wie SafeFile
  if(!admin)return;
  bool missing;
  if(!LocalPath(path,out missing))throw new SafeFile.RedirectedException(path);
 }
 // OneDrive-Ordner (OneDrive, OneDriveConsumer, OneDriveCommercial) zählen als Umleitung.
 static bool UnderOneDrive(string path) {
  try {
   string full=Path.GetFullPath(path).TrimEnd('\\')+"\\";
   foreach(string name in new[]{"OneDrive","OneDriveConsumer","OneDriveCommercial"}) {
    string od=Environment.GetEnvironmentVariable(name);
    if(String.IsNullOrEmpty(od))continue;
    od=Path.GetFullPath(od).TrimEnd('\\')+"\\";
    if(full.StartsWith(od,StringComparison.OrdinalIgnoreCase))return true;
   }
   return false;
  } catch {return true;}
 }
 // Sicherungsdateien (ab 2.68): Der Dateiname wird intern gebildet; die Programm-Id (aus Positionen.json, auch
 // importiert) geht nur als bereinigter Namensteil ein, und das Ziel muss im neuen Sicherungsordner liegen.
 // data: schon gelesener Inhalt (derselbe Lesevorgang wie die Prüfung); null = Datei jetzt lesen.
 public static string BackupFile(string path,string id,byte[] data=null) {
  string dir=Path.Combine(Root,"Sicherungen",DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
  string dest=InFolder(dir,SafeName(id)+"-"+SafeName(Path.GetFileName(path)));
  if(data==null)CopyFile(path,dest,false);else SafeFile.WriteBytes(dest,data,false,true);
  return dest;
 }
 // Nur Buchstaben, Ziffern, '-', '_' und '.' (keine Pfadtrenner, kein "..", höchstens 80 Zeichen).
 public static string SafeName(string name) {
  var sb=new StringBuilder();
  foreach(char c in name??"")sb.Append(Char.IsLetterOrDigit(c)||c=='-'||c=='_'||c=='.'?c:'-');
  string result=sb.ToString();
  while(result.Contains(".."))result=result.Replace("..",".");
  result=result.Trim('.',' ');
  if(result.Length>80)result=result.Substring(0,80);
  return result.Length==0?"programm":result;
 }
 static string InFolder(string dir,string name) {
  string folder=Path.GetFullPath(dir).TrimEnd('\\')+"\\";
  string full=Path.GetFullPath(Path.Combine(folder,name));
  if(!full.StartsWith(folder,StringComparison.OrdinalIgnoreCase)||full.IndexOf('\\',folder.Length)>=0)throw L.Fail("Ungültiger Name der Sicherungsdatei.");
  return full;
 }
 public static Dictionary<string,object> Capture(Entry e) {
  var result=new Dictionary<string,object>();
  // Positionsdatei bzw. Registry-Schlüssel nur lesen, wenn er ein zugelassenes Ziel ist (Datei: kein Netzwerk, kein
  // Reparse Point; Registry: HKCU\Software ohne gesperrte Bereiche; ab 2.68). Gelesen werden nur die Werte aus Keys.
  if(!e.WindowOnly) {
   Msg problem=WriteTargetProblem(e);
   if(problem!=null)throw new TextException(problem+L.Both(" – nicht gelesen."));
  }
  if(e.Registry) {
   // Werteart und Rohwert (ab 2.68): ohne Expansion gelesen, Werteart je Wert in "_Registrytypen"
   var types=new Dictionary<string,object>();
   using(var key=Registry.CurrentUser.OpenSubKey(e.RegistryPath)) {
    if(key==null) throw L.Fail("Registry-Schlüssel fehlt.");
    foreach(string name in e.Keys) {
     object value=key.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
     if(value==null) throw L.Fail("Registry-Wert fehlt: {0}",name);
     var kind=key.GetValueKind(name);
     result[name]=RegistryToJson(name,value,kind);
     types[name]=kind.ToString();
    }
   }
   result[RegistryTypesKey]=types;
  } else {
   var data=Read(e.File);
   foreach(string key in e.Keys) {
    if(!data.ContainsKey(key)) throw L.Fail("Positionsfeld fehlt: {0}",key);
    result[key]=data[key];
   }
  }
  return result;
 }
 // Registry-Werte in Positionen.json (ab 2.68): Binär als Base64, DWord/QWord als Text (invariant), String und
 // ExpandString als Rohtext (nicht expandiert), MultiString als Liste; Werteart je Wert unter "_Registrytypen".
 public const string RegistryTypesKey="_Registrytypen";
 static bool SupportedKind(RegistryValueKind kind) {
  return kind==RegistryValueKind.Binary||kind==RegistryValueKind.DWord||kind==RegistryValueKind.QWord||
   kind==RegistryValueKind.String||kind==RegistryValueKind.ExpandString||kind==RegistryValueKind.MultiString;
 }
 static object RegistryToJson(string name,object value,RegistryValueKind kind) {
  var inv=System.Globalization.CultureInfo.InvariantCulture;
  switch(kind) {
   case RegistryValueKind.Binary: return Convert.ToBase64String((byte[])value);
   case RegistryValueKind.DWord: return Convert.ToString((int)value,inv);
   case RegistryValueKind.QWord: return Convert.ToString((long)value,inv);
   case RegistryValueKind.String:
   case RegistryValueKind.ExpandString: return (string)value;
   case RegistryValueKind.MultiString: return new List<object>((string[])value);
   default: throw L.Fail("Registry-Wert „{0}“ hat eine nicht unterstützte Werteart ({1}).",name,kind);
  }
 }
 static object RegistryFromJson(object stored,RegistryValueKind kind) {
  var inv=System.Globalization.CultureInfo.InvariantCulture;
  if(kind==RegistryValueKind.MultiString) {
   var list=stored as System.Collections.IEnumerable;
   if(list==null||stored is string)throw L.Fail("Liste erwartet.");
   var result=new List<string>();
   foreach(object item in list) {
    if(!(item is string))throw L.Fail("Liste mit Text erwartet.");
    result.Add((string)item);
   }
   return result.ToArray();
  }
  if(stored is string) {
   string text=(string)stored;
   switch(kind) {
    case RegistryValueKind.Binary: return Convert.FromBase64String(text);
    case RegistryValueKind.DWord: return Int32.Parse(text,System.Globalization.NumberStyles.Integer,inv);
    case RegistryValueKind.QWord: return Int64.Parse(text,System.Globalization.NumberStyles.Integer,inv);
    case RegistryValueKind.String:
    case RegistryValueKind.ExpandString: return text;
   }
  } else if((stored is int||stored is long)&&(kind==RegistryValueKind.DWord||kind==RegistryValueKind.QWord)) {
   if(kind==RegistryValueKind.DWord)return checked((int)Convert.ToInt64(stored,inv));
   return Convert.ToInt64(stored,inv);
  }
  throw L.Fail("Wert passt nicht zur Werteart {0}.",kind);
 }
 public static void Restore(Entry e,Dictionary<string,object> positions) {
  foreach(string k in e.Keys) if(!positions.ContainsKey(k)) throw L.Fail("Gespeicherter Positionswert fehlt: {0}",k);
  // Schreibziel vor jedem Schreiben prüfen (ab 2.68, siehe WriteTargetProblem)
  Msg problem=WriteTargetProblem(e);
  if(problem!=null)throw new TextException(problem+L.Both(" – nicht geschrieben."));
  if(e.Registry) {
   var current=Capture(e);
   string backup=InFolder(Path.Combine(Root,"Sicherungen"),DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+SafeName(e.Id)+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".json");
   Write(backup,current);
   using(var key=Registry.CurrentUser.OpenSubKey(e.RegistryPath,true)) {
    if(key==null) throw L.Fail("Registry-Schlüssel fehlt.");
    // Werteart wie vorhanden: Binärwerte stehen als Base64 in Positionen.json (z.B. DU Meter), Zahlen als Text,
    // Zeichenfolgenlisten als Liste. Ab 2.68 alles oder nichts: erst alle Werte prüfen und umwandeln (Werteart muss
    // zur gespeicherten passen, nicht unterstützte Arten werden abgelehnt), dann schreiben; scheitert ein
    // Schreibzugriff, werden die schon geänderten Werte mit Inhalt und Werteart von vorher zurückgesetzt.
    var types=positions.ContainsKey(RegistryTypesKey)?positions[RegistryTypesKey] as Dictionary<string,object>:null;
    var planned=new List<Tuple<string,object,RegistryValueKind>>();
    var original=new List<Tuple<string,object,RegistryValueKind>>();
    foreach(string name in e.Keys) {
     object old=key.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
     if(old==null) throw L.Fail("Registry-Wert fehlt: {0}",name);
     var kind=key.GetValueKind(name);
     if(!SupportedKind(kind))throw L.Fail("Registry-Wert „{0}“ hat eine nicht unterstützte Werteart ({1}) – nichts geändert.",name,kind);
     if(types!=null&&types.ContainsKey(name)) {
      string saved=Convert.ToString(types[name],System.Globalization.CultureInfo.InvariantCulture);
      if(!String.Equals(saved,kind.ToString(),StringComparison.Ordinal))
       throw L.Fail("Die Werteart von „{0}“ hat sich geändert (gespeichert {1}, jetzt {2}) – nichts geändert. Bitte die Position neu speichern.",name,saved,kind);
     } else if(kind==RegistryValueKind.ExpandString||kind==RegistryValueKind.MultiString)
      throw L.Fail("Für „{0}“ fehlt die gespeicherte Werteart – nichts geändert. Bitte die Position neu speichern.",name);
     object value;
     try {value=RegistryFromJson(positions[name],kind);}
     catch(Exception ex) {throw new TextException(L.Both("Gespeicherter Wert „{0}“ ist ungültig – nichts geändert. {1}",name,ex),ex);}
     planned.Add(Tuple.Create(name,value,kind));
     original.Add(Tuple.Create(name,old,kind));
    }
    int written=0;
    try {
     foreach(var item in planned){key.SetValue(item.Item1,item.Item2,item.Item3);written++;}
    } catch(Exception ex) {
     var failed=new List<string>();
     // auch den Wert, bei dem der Fehler auftrat (falls er doch geändert wurde)
     for(int i=0;i<=written&&i<original.Count;i++) {
      try {key.SetValue(original[i].Item1,original[i].Item2,original[i].Item3);}
      catch(Exception undo) {failed.Add(original[i].Item1+": "+undo.Message);}
     }
     if(failed.Count>0)throw new TextException(L.Both("Registry-Werte nur teilweise geschrieben und nicht vollständig zurückgesetzt ({0}). Sicherung der vorherigen Werte: {1}. Ursache: {2}",String.Join("; ",failed.ToArray()),Display(backup),ex),ex);
     throw new TextException(L.Both("Registry-Werte konnten nicht geschrieben werden; die vorherigen Werte wurden zurückgesetzt. {0}",ex),ex);
    }
   }
  } else {
   byte[] bytes;
   var data=Read(e.File,out bytes);
   foreach(string k in e.Keys) if(!data.ContainsKey(k)) throw L.Fail("Positionsfeld fehlt: {0}",k);
   BackupFile(e.File,e.Id,bytes);
   foreach(string k in e.Keys) data[k]=positions[k];
   Write(e.File,data);
  }
 }
}
// Protokoll zusätzlich als Datei: %LOCALAPPDATA%\Fensterpositionen wiederherstellen\TraceLogs\Protokoll-JJJJ-MM-TT.txt
// Dateien älter als 30 Tage werden beim Start entfernt.
public static class TraceLog {
 public static bool Enabled=true;
 static readonly object sync=new object();
 public static string Folder{get{return Path.Combine(Store.Root,"TraceLogs");}}
 public static string Today{get{return Path.Combine(Folder,"Protokoll-"+DateTime.Now.ToString("yyyy-MM-dd")+".txt");}}
 public static void Write(string text) {
  if(!Enabled)return;
  try {
   lock(sync) {
    // SafeFile (ab 2.94): keine Verknüpfung, kein Hardlink, als Administrator kein umgeleiteter Ordner
    SafeFile.Append(Today,DateTime.Now.ToString("HH:mm:ss")+"  "+OneLine(text)+Environment.NewLine);
   }
  } catch {}
 }
 // Eine Zeile je Eintrag (ab 2.68): Zeilenumbrüche und Steuerzeichen aus Programmnamen, Fenstertiteln usw. werden
 // sichtbar maskiert (\n, \r, \t, \uXXXX), damit Folgezeilen nicht wie eigene Einträge aussehen.
 public static string OneLine(string text) {
  var sb=new StringBuilder();
  foreach(char c in text??"") {
   if(c=='\n')sb.Append("\\n");
   else if(c=='\r')sb.Append("\\r");
   else if(c=='\t')sb.Append("\\t");
   else if(Char.IsControl(c)||c=='\u2028'||c=='\u2029'||c=='\u0085')sb.Append("\\u").Append(((int)c).ToString("X4"));
   else sb.Append(c);
  }
  return sb.ToString();
 }
 public static void Cleanup(int days) {
  if(!Enabled)return;
  try {
   Store.CheckWrite(Folder);
   if(!Directory.Exists(Folder))return;
   DateTime limit=DateTime.Now.Date.AddDays(-days);
   foreach(string file in Directory.GetFiles(Folder,"Protokoll-*.txt"))
    if(System.IO.File.GetLastWriteTime(file)<limit)SafeFile.DeleteFile(file);
  } catch {}
 }
}
// Selbsttest: --self-test, arbeitet nur im Temp-Ordner (%TEMP%\Fensterpositionen wiederherstellen).
// Ergebnis steht in %TEMP%\Fensterpositionen wiederherstellen\Testergebnis.txt; Testdaten werden danach gelöscht.
static class SelfTest {
 public static void Run() {
  string baseDir=Path.Combine(Path.GetTempPath(),Store.FolderName);
  string test=Path.Combine(baseDir,"Test-"+Guid.NewGuid().ToString("N"));
  string resultFile=Path.Combine(baseDir,"Testergebnis.txt");
  Directory.CreateDirectory(test);Store.Root=test;Store.Profiles=Path.Combine(test,"Positionen.json");TraceLog.Enabled=false;
  bool ok=false;
  try {
   // Positionsdatei außerhalb des Einstellungsordners (dort schreibt Restore ab 2.68 nicht)
   string path=Path.Combine(test+"-Programm","settings.json");
   Store.Write(path,new Dictionary<string,object>{{"windowState",new Dictionary<string,object>{{"x",1},{"y",2}}},{"other","unveraendert"}});
   var e=new Entry{Id="test",File=path,Keys=new[]{"windowState"}};
   var target=new Dictionary<string,object>{{"windowState",new Dictionary<string,object>{{"x",2208},{"y",13}}}};
   Store.Restore(e,target);
   var result=Store.Read(path);
   if((string)result["other"]!="unveraendert")throw new Exception("Andere Einstellung veraendert");
   if(Store.Json().Serialize(result["windowState"])!=Store.Json().Serialize(target["windowState"]))throw new Exception("Falsche Position");
   if(Directory.GetFiles(Path.Combine(test,"Sicherungen"),"*",SearchOption.AllDirectories).Length!=1)throw new Exception("Sicherung fehlt");
   bool rejected=false;try{Store.Restore(e,new Dictionary<string,object>());}catch{rejected=true;}if(!rejected)throw new Exception("Ungueltige Werte akzeptiert");
   var profiles=new Dictionary<string,object>{{"test",target}};
   // Format bis 2.51: eigene Programme unter "_custom"; die Übernahme bildet die Programmliste aus
   // Startwerte.json (hier eine Testdatei) und den eigenen Programmen.
   profiles[Store.CustomKey]=new List<object>{new Dictionary<string,object>{{"Id","eigenes-notepad"},{"Name","Editor"},{"ProcessName","notepad"},{"Exe",@"C:\Windows\notepad.exe"}}};
   Store.Write(Store.Profiles,profiles);
   Store.StartOverride=Path.Combine(test,"Startwerte.json");
   Store.Write(Store.StartOverride,new Dictionary<string,object>{{Store.ProgramsKey,new List<object>{
    new Dictionary<string,object>{{"Id","dumeter"},{"Name","DU Meter"},{"ProcessName","DUMeter"},{"Exe",@"%ProgramFiles(x86)%\DU Meter\DUMeter.exe"},
     {"RegistryPath",@"Software\Hagel\DU Meter\Window"},{"Keys",new[]{"WindowPosition"}},{"DefaultEdges",new[]{"top","right"}},{"RestartService","DUMeterSvc"}},
    new Dictionary<string,object>{{"Id","discord"},{"Name","Discord"},{"ProcessName","Discord"},{"Exe",@"%LOCALAPPDATA%\Discord\Update.exe"},{"Args","--processStart Discord.exe"},
     {"File",@"%APPDATA%\discord\settings.json"},{"Keys",new[]{"WINDOW_BOUNDS","IS_MAXIMIZED","IS_MINIMIZED"}}},
    new Dictionary<string,object>{{"Id","easy2sync"},{"Name","Easy2Sync"},{"ProcessName","Easy2Sync"},{"CenterOthers",true}},
    new Dictionary<string,object>{{"Name","ungültig ohne Id"},{"ProcessName","x"}}}}});
   if(Store.MigratePrograms()==null)throw new Exception("Programmliste nicht übernommen");
   if(Store.MigratePrograms()!=null)throw new Exception("Programmliste zweimal übernommen");
   var loaded=Store.Load();
   if(!loaded.ContainsKey("test"))throw new Exception("Profil nicht gespeichert");
   if(loaded.ContainsKey(Store.CustomKey))throw new Exception("Alte Liste _custom nicht entfernt");
   var programs=Store.Programs(loaded);
   int expected=4;
   if(programs.Count!=expected)throw new Exception("Programmliste unvollständig: "+programs.Count);
   var custom=programs[programs.Count-1];
   if(custom.ProcessName!="notepad"||!custom.WindowOnly)throw new Exception("Eigenes Programm nicht übernommen");
   var dumeter=programs.First(x=>x.Id=="dumeter");
   if(!dumeter.Registry||dumeter.RestartService!="DUMeterSvc"||!dumeter.DefaultEdges.Contains("right"))throw new Exception("Sonderfälle DU Meter fehlen");
   var discord=programs.First(x=>x.Id=="discord");
   if(discord.File.Contains("%")||!Store.Json().Serialize(Store.ProgramRecord(discord)).Contains("%APPDATA%"))throw new Exception("Platzhalter in Pfaden falsch");
   if(!programs.First(x=>x.Id=="easy2sync").CenterOthers)throw new Exception("Sonderfall Easy2Sync fehlt");
   // Export und Import ergeben dieselben Einstellungen.
   string export=Path.Combine(test,"Einstellungen.json");
   Store.ExportSettings(export);
   var imported=Store.ReadSettings(export);
   if(imported.ContainsKey(Store.ExportKey))throw new Exception("Exportangaben nicht entfernt");
   Store.ReplaceSettings(Store.PrepareImport(imported,true,true,null));
   if(Store.Json().Serialize(Store.LoadRaw())!=Store.Json().Serialize(imported))throw new Exception("Export/Import unterschiedlich");
   // Import-Regeln (ab 2.67): Netzwerkpfade und Sonderfälle nur mit Schalter, lokale Werte bleiben.
   foreach(string sample in new[]{@"\\server\x.exe",@"//server/x.exe",@"file://server/x.exe",@"\\?\UNC\server\x.exe",@"\\.\pipe\x"})
    if(!Store.IsNetworkPath(sample))throw new Exception("Netzwerkpfad nicht erkannt: "+sample);
   foreach(string sample in new[]{@"C:\Windows\notepad.exe",@"%WINDIR%\notepad.exe",@"\\?\C:\Windows\notepad.exe",@"file:///C:/Windows/notepad.exe",""})
    if(Store.IsNetworkPath(sample))throw new Exception("Lokaler Pfad als Netzwerk erkannt: "+sample);
   var foreign=Store.Json().Deserialize<Dictionary<string,object>>(Store.Json().Serialize(imported));
   var list=(System.Collections.IList)foreign[Store.ProgramsKey];
   list.Add(new Dictionary<string,object>{{"Id","netz"},{"Name","Netz"},{"ProcessName","netz"},{"Exe",@"\\server\netz.exe"}});
   list.Add(new Dictionary<string,object>{{"Id","parameter"},{"Name","Parameter"},{"ProcessName","p"},{"Exe",@"C:\p.exe"},{"Args","--config=\"//server/p.ini\""}});
   // Ab 2.68: fremder Startbefehl für ein hier bekanntes Programm und ein unbekanntes Programm mit Schreibziel
   foreach(object o in list) {
    var r=(Dictionary<string,object>)o;
    if((string)r["Id"]=="discord")r["Args"]="--fremd";
    if((string)r["Id"]=="dumeter")r["EndTask"]="Aufgabe";
   }
   list.Add(new Dictionary<string,object>{{"Id","neu"},{"Name","Neu"},{"ProcessName","neu"},{"Exe",@"C:\Windows\notepad.exe"},{"Args","--neu"},{"File",@"%APPDATA%\Neu\fenster.json"},{"Keys",new[]{"Bounds"}}});
   list.Add(new Dictionary<string,object>{{"Id","run"},{"Name","Run"},{"ProcessName","run"},{"RegistryPath",@"Software\Microsoft\Windows\CurrentVersion\Run"},{"Keys",new[]{"X"}}});
   list.Add(new Dictionary<string,object>{{"Id","..\\..\\x"},{"Name","Pfad"},{"ProcessName","pfad"}});
   foreign["_update"]=new Dictionary<string,object>{{"auto",false}};
   foreign["_nav"]=new Dictionary<string,object>{{"pinned",false}};
   var local=Store.LoadRaw();
   local["_update"]=new Dictionary<string,object>{{"auto",true}};
   Store.Write(Store.Profiles,local);
   var preview=Store.AnalyzeImport(foreign);
   if(preview.Count(x=>x.Network)!=2||preview.Count(x=>x.Special!=null)!=1)throw new Exception("Vorschau erkennt Netzwerkpfade/Sonderfälle nicht");
   if(preview.First(x=>x.Id=="discord").Known||!preview.First(x=>x.Id=="discord").Local||!preview.First(x=>x.Id=="easy2sync").Known)throw new Exception("Vorschau erkennt bekannte Startbefehle nicht");
   if(preview.First(x=>x.Id=="run").Blocked==null||preview.First(x=>x.Id=="neu").Blocked!=null)throw new Exception("Schreibziele falsch geprüft");
   var safe=Store.PrepareImport(foreign,false,false,null);
   var safePrograms=Store.ProgramsFrom(safe,Store.ProgramsKey);
   if(safePrograms.Count!=expected+3)throw new Exception("Netzwerk-Programme ohne Zustimmung übernommen: "+safePrograms.Count);
   var safeDiscord=safePrograms.First(x=>x.Id=="discord");
   var safeDumeter=safePrograms.First(x=>x.Id=="dumeter");
   if(safeDiscord.Args!="--processStart Discord.exe"||safeDumeter.EndTask!=null||safeDumeter.RestartService!="DUMeterSvc")throw new Exception("Startbefehl ohne Freigabe übernommen");
   var safeNew=safePrograms.First(x=>x.Id=="neu");
   if(!safeNew.WindowOnly||!String.IsNullOrEmpty(safeNew.Exe)||safeNew.Args!=null||!safePrograms.First(x=>x.Id=="run").WindowOnly)throw new Exception("Unbekanntes Programm ohne Freigabe mit Start/Schreibziel übernommen");
   // Freigabe gilt für den konkreten Datensatz (ab 2.68): Schlüssel aus der Vorschau
   var approvedKeys=preview.Where(x=>new[]{"neu","discord","dumeter","run","netz"}.Contains(x.Id)).Select(x=>x.Key).ToList();
   var freed=Store.ProgramsFrom(Store.PrepareImport(foreign,true,false,approvedKeys),Store.ProgramsKey);
   if(freed.Count!=expected+5||freed.First(x=>x.Id=="neu").File==null||freed.First(x=>x.Id=="discord").Args!="--fremd")throw new Exception("Freigabe nicht übernommen");
   if(freed.First(x=>x.Id=="dumeter").EndTask!=null||freed.First(x=>x.Id=="dumeter").RestartService!=null)throw new Exception("Sonderfälle ohne Schalter übernommen");
   if(!freed.First(x=>x.Id=="run").WindowOnly||String.IsNullOrEmpty(freed.First(x=>x.Id=="netz").Exe))throw new Exception("Nicht zugelassenes Schreibziel trotz Freigabe übernommen");
   if(!freed.First(x=>x.Id=="netz").AllowNetwork||freed.First(x=>x.Id=="neu").AllowNetwork)throw new Exception("Netzwerkfreigabe falsch gesetzt");
   // Geänderter Datensatz nach der Vorschau: die Freigabe gilt nicht mehr
   foreach(object o in list){var r=(Dictionary<string,object>)o;if((string)r["Id"]=="discord")r["Args"]="--anders";}
   if(Store.ProgramsFrom(Store.PrepareImport(foreign,true,false,approvedKeys),Store.ProgramsKey).First(x=>x.Id=="discord").Args!="--processStart Discord.exe")throw new Exception("Freigabe auf anderen Datensatz übertragen");
   // Doppelte Programm-Ids werden schon beim Lesen abgelehnt
   var twice=Store.Json().Deserialize<Dictionary<string,object>>(Store.Json().Serialize(foreign));
   ((System.Collections.IList)twice[Store.ProgramsKey]).Add(new Dictionary<string,object>{{"Id","NEU"},{"Name","Doppelt"},{"ProcessName","x"},{"Exe",@"C:\x.exe"}});
   string twiceFile=Path.Combine(test,"Doppelt.json");
   Store.Write(twiceFile,twice);
   bool duplicate=false;try{Store.ReadSettings(twiceFile);}catch{duplicate=true;}
   if(!duplicate)throw new Exception("Doppelte Programm-Id nicht abgelehnt");
   // Sicherungsnamen: Id wird bereinigt, Ziel bleibt im Sicherungsordner
   if(Store.SafeName(@"..\..\x").Contains("\\")||Store.SafeName("..").Length==0||Store.SafeName(@"C:\Windows").Contains(":"))throw new Exception("Sicherungsname nicht bereinigt");
   string escaped=Store.BackupFile(path,@"..\..\..\x");
   if(!Path.GetFullPath(escaped).StartsWith(Path.Combine(test,"Sicherungen")+"\\",StringComparison.OrdinalIgnoreCase))throw new Exception("Sicherung außerhalb des Sicherungsordners");
   if(safe.ContainsKey("_nav")||!Convert.ToBoolean(((Dictionary<string,object>)safe["_update"])["auto"]))throw new Exception("Lokale Werte aus der Datei übernommen");
   Store.ReplaceSettings(Store.PrepareImport(foreign,false,false,null));
   // Anordnungen: eigene Positionen je Anordnung, die Programmliste gilt für alle.
   Store.CreateArrangement("Spielen",loaded);
   var play=Store.Load();
   play["test"]=new Dictionary<string,object>{{"windowState",new Dictionary<string,object>{{"x",5},{"y",6}}}};
   play["_gap"]=30;
   Store.SaveProfiles(play);
   Store.SetActiveArrangement(Store.StandardName);
   var standard=Store.Load();
   if(Store.Json().Serialize(standard["test"])!=Store.Json().Serialize(target)||standard.ContainsKey("_gap"))throw new Exception("Anordnung Standard veraendert");
   if(Store.Programs(standard).Count!=expected)throw new Exception("Programmliste fehlt in Standard");
   Store.Override="spielen";
   var again=Store.Load();
   Store.Override=null;
   if(Convert.ToInt32(again["_gap"])!=30||Store.Programs(again).Count!=expected)throw new Exception("Anordnung Spielen nicht gespeichert");
   // Registry (ab 2.68): Werteart und Rohwert bleiben erhalten (ExpandString nicht expandiert, MultiString als Liste),
   // geänderte Werteart wird abgelehnt, gesperrte Bereiche werden nicht gelesen.
   string regPath=@"Software\Fensterpositionen wiederherstellen\Selbsttest-"+Guid.NewGuid().ToString("N");
   try {
    using(var key=Registry.CurrentUser.CreateSubKey(regPath)) {
     key.SetValue("Bin",new byte[]{1,2,3},RegistryValueKind.Binary);
     key.SetValue("Dw",-5,RegistryValueKind.DWord);
     key.SetValue("Qw",1234567890123L,RegistryValueKind.QWord);
     key.SetValue("Txt","links",RegistryValueKind.String);
     key.SetValue("Exp",@"%TEMP%\fenster",RegistryValueKind.ExpandString);
     key.SetValue("Multi",new[]{"a","b"},RegistryValueKind.MultiString);
    }
    var reg=new Entry{Id="regtest",Name="Registry",ProcessName="regtest",Registry=true,RegistryPath=regPath,Keys=new[]{"Bin","Dw","Qw","Txt","Exp","Multi"}};
    var saved=Store.Json().Deserialize<Dictionary<string,object>>(Store.Json().Serialize(Store.Capture(reg)));
    if(Convert.ToString(saved["Exp"])!=@"%TEMP%\fenster"||!(saved["Multi"] is System.Collections.IList)||!saved.ContainsKey(Store.RegistryTypesKey))throw new Exception("Registry nicht verlustfrei gelesen");
    using(var key=Registry.CurrentUser.OpenSubKey(regPath,true)) {
     key.SetValue("Bin",new byte[]{9},RegistryValueKind.Binary);
     key.SetValue("Dw",7,RegistryValueKind.DWord);
     key.SetValue("Exp",@"%APPDATA%\anders",RegistryValueKind.ExpandString);
     key.SetValue("Multi",new[]{"x"},RegistryValueKind.MultiString);
    }
    Store.Restore(reg,saved);
    using(var key=Registry.CurrentUser.OpenSubKey(regPath)) {
     if(key.GetValueKind("Exp")!=RegistryValueKind.ExpandString||(string)key.GetValue("Exp",null,RegistryValueOptions.DoNotExpandEnvironmentNames)!=@"%TEMP%\fenster")throw new Exception("ExpandString nicht verlustfrei geschrieben");
     if(String.Join("|",(string[])key.GetValue("Multi"))!="a|b"||(int)key.GetValue("Dw")!=-5||((byte[])key.GetValue("Bin")).Length!=3)throw new Exception("Registry-Werte nicht wiederhergestellt");
    }
    // Werteart geändert: nichts schreiben
    using(var key=Registry.CurrentUser.OpenSubKey(regPath,true)) {key.SetValue("Txt",1,RegistryValueKind.DWord);key.SetValue("Dw",8,RegistryValueKind.DWord);}
    bool typeRejected=false;try{Store.Restore(reg,saved);}catch{typeRejected=true;}
    using(var key=Registry.CurrentUser.OpenSubKey(regPath)) if(!typeRejected||(int)key.GetValue("Dw")!=8)throw new Exception("Geänderte Werteart nicht abgelehnt");
    // Ohne gespeicherte Werteart werden ExpandString/MultiString nicht geschrieben
    var old=new Dictionary<string,object>(saved);old.Remove(Store.RegistryTypesKey);
    using(var key=Registry.CurrentUser.OpenSubKey(regPath,true)) key.SetValue("Txt","links",RegistryValueKind.String);
    bool oldRejected=false;try{Store.Restore(reg,old);}catch{oldRejected=true;}
    if(!oldRejected)throw new Exception("ExpandString ohne Werteart geschrieben");
    // Gesperrter Bereich wird nicht gelesen
    bool readRejected=false;
    try{Store.Capture(new Entry{Id="run",Name="Run",ProcessName="run",Registry=true,RegistryPath=@"Software\Microsoft\Windows\CurrentVersion\Run",Keys=new[]{"X"}});}catch{readRejected=true;}
    if(!readRejected)throw new Exception("Gesperrter Registry-Bereich gelesen");
    // Reservierter Name für die Wertearten wird als Registry-Wert abgelehnt
    bool reservedRejected=false;
    try{Store.Capture(new Entry{Id="regtest2",Name="Registry",ProcessName="regtest",Registry=true,RegistryPath=regPath,Keys=new[]{"Txt","_registrytypen"}});}catch{reservedRejected=true;}
    if(!reservedRejected)throw new Exception("Reservierter Registry-Wertname akzeptiert");
   } finally {
    try {Registry.CurrentUser.DeleteSubKeyTree(regPath);} catch {}
    try {using(var parent=Registry.CurrentUser.OpenSubKey(@"Software\Fensterpositionen wiederherstellen",true)) if(parent!=null&&parent.SubKeyCount==0&&parent.ValueCount==0)Registry.CurrentUser.DeleteSubKey(@"Software\Fensterpositionen wiederherstellen",false);} catch {}
   }
   System.IO.File.WriteAllText(resultFile,"OK: Position wiederhergestellt, andere Einstellungen erhalten, Sicherung erstellt, unvollstaendige Werte abgewiesen, Profil, Programmliste (Übernahme), Export/Import (mit Import-Regeln), Anordnungen und Registry (Werteart) geprüft.");
   ok=true;
  } catch(Exception ex) {System.IO.File.WriteAllText(resultFile,"FEHLER: "+ex);Environment.ExitCode=1;}
  if(ok)try{Directory.Delete(test,true);Directory.Delete(test+"-Programm",true);}catch{}
 }
}
}
