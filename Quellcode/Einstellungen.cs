// Fensterpositionen wiederherstellen – Seite "Einstellungen" im Hauptfenster (ab 2.78)
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Fensterpositionen {
// Werte der Seite, die erst mit "Speichern" übernommen werden.
public class SettingsValues {
 public string Language; // Code („de“, „en“) oder „Auto“ (ab 2.89, vorher DE/EN)
 public int RowSize=44;
 public bool RememberPosition,UpdateCheck,UpdateAutoInstall;
 // "Automatisch aktualisieren" wurde seit dem letzten Speichern eingeschaltet, auch nach Aus- und Wiedereinschalten (ab 2.98)
 public bool AutoInstallTurnedOn;
}
// Einstellungen als eigene Seite statt des früheren Menüs am Zahnrad (Globale Richtlinien vom 03.12.2026,
// Navigation links und Einstellungsseiten; Referenz: Wake on LAN ab 1.113, SettingsForm.cs).
// Karten in der festen Reihenfolge: Allgemein, Programmliste (Fachkarte, ab 2.85), Hilfe und Protokolle (Fachkarte),
// Fenster, Updates, Sichern und Wiederherstellen. Jede Zeile: Titel, darunter grau die Erklärung, rechts Schalter, Auswahl oder Knopf.
// Schalter und Auswahl gelten erst mit "Speichern"; Knöpfe sind Aktionen und wirken sofort.
// Eine Spalte, ab 900 × Skalierung Inhaltsbreite zwei Spalten (jede Karte der Reihe nach in die kürzere Spalte),
// ohne Höchstbreite (ab 2.89, Regel vom 21.12.2026: die Karten wachsen mit der Fensterbreite); unten rechts "Abbrechen"
// und "Speichern", links daneben die Statuszeile.
public class SettingsPage:FixedSizeForm {
 public Func<SettingsValues,string> Saved;
 public Action OpenManual,OpenLogs,ResetSize,ExportSettings,ImportSettings,OpenBackups;
 class RowRef {public Card Card;public Label Title,Desc;public Control Right;}
 readonly List<RowRef> rows=new List<RowRef>();
 readonly List<Card> cards=new List<Card>();
 readonly Dictionary<Card,Label> cardTitles=new Dictionary<Card,Label>();
 readonly ModernButton language,save,cancel;
 readonly ModernButton manualButton,importButton;
 readonly ContextMenuStrip languageMenu=new ContextMenuStrip();
 string languageChoice;
 readonly ModernButton rowSize;
 readonly ContextMenuStrip rowSizeMenu=new ContextMenuStrip();
 int rowSizeChoice;
 readonly ToggleSwitch position,check,auto;
 bool autoInstallTurnedOn;
 readonly StatusLine status;
 readonly ToolTip tips=new ModernToolTip();
 string initialState;
 bool arranging;
 static Font descFont,cardFont;
 static int S(float v){return Ui.Px(v);}

 public SettingsPage(Icon icon,SettingsValues current) {
  Text=L.T("Einstellungen");
  StartPosition=FormStartPosition.CenterParent;AutoScaleMode=AutoScaleMode.None;
  Font=Ui.UiFont;BackColor=Ui.Bg;ForeColor=Ui.TextColor;Icon=icon;
  AutoScroll=true;
  if(descFont==null)descFont=new Font("Segoe UI",8.75f);
  if(cardFont==null)cardFont=new Font("Segoe UI Semibold",11.5f);

  // ---------- Allgemein ----------
  var general=NewCard(L.T("Allgemein"));
  languageChoice=current.Language;
  language=new ModernButton(LanguageText(languageChoice),ButtonKind.Secondary,null,ButtonSize.Row){DropDown=true,Margin=new Padding(0)};
  language.Click+=(s,e)=>ShowLanguageMenu();
  languageMenu.Opened+=(s,e)=>MenuStyle.RoundCorners(languageMenu);
  AddRow(general,L.T("Sprache"),L.F("„Automatisch“ folgt der Anzeigesprache von Windows. Eine andere Sprache gilt nach einem Neustart, den {0} nach dem Speichern anbietet.",AppInfo.Product),language,null);

  // ---------- Programmliste (Fachkarte, ab 2.85) ----------
  // Zeilenhöhe nach „Listen in Karten“ (Regel vom 10.12.2026): Kompakt 40, Normal 44, Groß 48; gilt beim Speichern.
  var listCard=NewCard(L.T("Programmliste"));
  rowSizeChoice=ProgramList.ValidRowSize(current.RowSize);
  rowSize=new ModernButton(RowSizeText(rowSizeChoice),ButtonKind.Secondary,null,ButtonSize.Row){DropDown=true,Margin=new Padding(0)};
  rowSize.Click+=(s,e)=>ShowRowSizeMenu();
  rowSizeMenu.Opened+=(s,e)=>MenuStyle.RoundCorners(rowSizeMenu);
  AddRow(listCard,L.T("Zeilenhöhe"),L.T("Höhe der Zeilen in der Programmliste. Gilt nach dem Speichern."),rowSize,null);

  // ---------- Hilfe und Protokolle (Fachkarte) ----------
  var help=NewCard(L.T("Hilfe und Protokolle"));
  manualButton=ActionRow(help,L.T("Anleitung"),L.T("Ausführliche Beschreibung aller Funktionen (Anleitung.txt bzw. Manual.txt neben dem Programm)."),L.T("Öffnen"),"\uE8A5",()=>OpenManual);
  manualButton.Enabled=System.IO.File.Exists(L.ManualPath);
  ActionRow(help,L.T("Protokolldateien"),L.T("Eine Datei je Tag, 30 Tage aufbewahrt; die Dateien sind deutsch."),L.T("Öffnen"),"\uE8A5",()=>OpenLogs);

  // ---------- Fenster ----------
  var window=NewCard(L.T("Fenster"));
  position=SwitchRow(window,L.T("Fensterposition merken"),L.T("Startet an der zuletzt benutzten Stelle statt mittig auf dem zuletzt benutzten Bildschirm. Größe und „maximiert“ merkt sich das Fenster immer."),current.RememberPosition);
  ActionRow(window,L.T("Standardgröße"),L.T("Setzt das Fenster auf die Standardgröße zurück, mittig auf dem aktuellen Bildschirm."),L.T("Wiederherstellen"),"\uE7A7",()=>ResetSize);

  // ---------- Updates ----------
  var updates=NewCard(L.T("Updates"));
  check=SwitchRow(updates,L.T("Automatisch prüfen"),L.T("Kurz nach jedem Start still auf GitHub nach einer neuen Version sehen."),current.UpdateCheck);
  auto=SwitchRow(updates,L.T("Automatisch aktualisieren"),L.F("Eine neue Version ohne Rückfrage installieren, sobald {0} nicht beschäftigt ist. {0} startet danach von selbst neu.",AppInfo.Product),current.UpdateCheck&&current.UpdateAutoInstall);
  // "Automatisch aktualisieren" nur zusammen mit "Automatisch prüfen" (Globale Richtlinien, Updates › Anzeige).
  check.CheckedChanged+=(s,e)=>{auto.Enabled=check.Checked;if(!check.Checked)auto.Checked=false;};
  auto.Enabled=check.Checked;
  // Erst hier angemeldet: der beim Öffnen geladene Wert zählt nicht als eingeschaltet.
  auto.CheckedChanged+=(s,e)=>{if(auto.Checked)autoInstallTurnedOn=true;};

  // ---------- Sichern und Wiederherstellen ----------
  var backup=NewCard(L.T("Sichern und Wiederherstellen"));
  ActionRow(backup,L.T("Einstellungen exportieren"),L.T("Programmliste, Positionen, Kanten und Anordnungen als JSON-Datei, z. B. als Sicherung oder für einen anderen PC. Sprache, Fenster und Update-Einstellungen bleiben auf diesem PC."),L.T("Exportieren"),"\uE898",()=>ExportSettings);
  importButton=ActionRow(backup,L.T("Einstellungen importieren"),L.T("Liest eine exportierte Datei; vorher zeigt eine Vorschau alle Programme. Die bisherigen Einstellungen werden gesichert, danach startet das Programm neu."),L.T("Importieren"),"\uE896",()=>ImportSettings);
  ActionRow(backup,L.T("Sicherungen"),L.T("Ordner mit den Sicherungen, die vor jeder Änderung an Einstellungsdateien und Registry der Programme angelegt werden."),L.T("Öffnen"),"\uE838",()=>OpenBackups);

  foreach(var c in cards)Controls.Add(c);

  // ---------- Knöpfe: "Abbrechen" links, "Speichern" ganz rechts, rote bzw. grüne Meldung links daneben ----------
  cancel=new ModernButton(L.T("Abbrechen"),ButtonKind.Secondary,null){DialogResult=DialogResult.Cancel,Margin=new Padding(0)};
  save=new ModernButton(L.T("Speichern"),ButtonKind.Primary,"\uE74E"){Margin=new Padding(0)};
  ModernButton.SameWidth(cancel,save);
  save.Click+=(s,e)=>Save();
  // Statuszeile links neben „Abbrechen“ (Regel „Info- und Statuszeilen“ vom 21.12.2026, ab 2.89).
  status=new StatusLine();
  Controls.Add(status);Controls.Add(cancel);Controls.Add(save);
  AcceptButton=save;CancelButton=cancel;
  // Startgröße: eine Spalte; im Hauptfenster füllt die Seite den Inhaltsbereich und ordnet sich bei jeder Größe neu an.
  ClientSize=new Size(S(560),S(480));
  Resize+=(s,e)=>Arrange();
  HandleCreated+=(s,e)=>{Arrange();PerformLayout();};
  FormClosed+=(s,e)=>{languageMenu.Dispose();rowSizeMenu.Dispose();};
  Arrange();
  initialState=State();
 }
 // Import ersetzt die Einstellungen und startet neu: nur, wenn gerade nichts läuft.
 public bool ImportEnabled{set{importButton.Enabled=value;}}
 public bool HasChanges{get{return initialState!=null&&State()!=initialState;}}
 string State() {
  var text=new StringBuilder();
  text.Append(languageChoice).Append('|').Append(rowSizeChoice).Append('|').Append(position.Checked).Append('|').Append(check.Checked).Append('|').Append(auto.Checked);
  return text.ToString();
 }
 static string RowSizeText(int value) {
  return (value==40?L.T("Kompakt"):value==48?L.T("Groß"):L.T("Normal"));
 }
 void ShowRowSizeMenu() {
  MenuStyle.Prepare(rowSizeMenu);
  rowSizeMenu.Items.Add(MenuStyle.TopSpacer());
  foreach(int choice in new[]{40,44,48}) {
   int value=choice;
   rowSizeMenu.Items.Add(MenuStyle.Choice(RowSizeText(value),rowSizeChoice==value,(s,a)=>{rowSizeChoice=value;rowSize.Text=RowSizeText(value);Arrange();}));
  }
  rowSizeMenu.Items.Add(MenuStyle.BottomSpacer());
  MenuStyle.ShowOnScreen(rowSizeMenu,rowSize,new Point(0,rowSize.Height+S(2)),ToolStripDropDownDirection.BelowRight);
 }
 static string LanguageText(string value) {
  return value==L.AutoSetting?L.F("Automatisch ({0})",L.Resolve(L.AutoSetting).Name):L.Resolve(value).Name;
 }
 void ShowLanguageMenu() {
  MenuStyle.Prepare(languageMenu);
  languageMenu.Items.Add(MenuStyle.TopSpacer());
  // Reihenfolge wie überall: „Automatisch“ oben, dann die vorhandenen Sprachen in fester Reihenfolge (L.Languages).
  var choices=new List<string>{L.AutoSetting};
  foreach(var l in L.Languages)choices.Add(l.Code);
  foreach(var choice in choices) {
   var value=choice;
   languageMenu.Items.Add(MenuStyle.Choice(LanguageText(value),languageChoice==value,(s,a)=>{languageChoice=value;language.Text=LanguageText(value);Arrange();}));
  }
  languageMenu.Items.Add(MenuStyle.BottomSpacer());
  MenuStyle.ShowOnScreen(languageMenu,language,new Point(0,language.Height+S(2)),ToolStripDropDownDirection.BelowRight);
 }
 Card NewCard(string title) {
  var card=new Card{Padding=new Padding(0)};
  var label=new Label{Text=title,Font=cardFont,ForeColor=Ui.TextColor,BackColor=Ui.Surface,AutoSize=true,UseMnemonic=false};
  card.Controls.Add(label);
  cardTitles[card]=label;
  cards.Add(card);
  return card;
 }
 Label TitleLabel(string title){return new Label{Text=title,Font=Ui.SmallFont,ForeColor=Ui.TextColor,BackColor=Ui.Surface,AutoSize=true,UseMnemonic=false};}
 Label DescLabel(string desc){return new Label{Text=desc,Font=descFont,ForeColor=Ui.Muted,BackColor=Ui.Surface,Tag="muted",AutoSize=false,UseMnemonic=false};}
 void AddRow(Card card,string title,string desc,Control right,Label titleLabel) {
  var t=titleLabel??TitleLabel(title);
  var d=DescLabel(desc);
  card.Controls.Add(t);card.Controls.Add(d);card.Controls.Add(right);
  rows.Add(new RowRef{Card=card,Title=t,Desc=d,Right=right});
 }
 // Schalterzeile: ein Klick auf den Titel schaltet ebenfalls um; gesperrt grau (z.B. "Automatisch aktualisieren").
 ToggleSwitch SwitchRow(Card card,string title,string desc,bool value) {
  var sw=new ToggleSwitch{Checked=value,BackColor=Ui.Surface};
  sw.AccessibleName=title;
  var t=TitleLabel(title);
  t.Cursor=Cursors.Hand;
  t.Click+=(s,e)=>{if(sw.Enabled)sw.Checked=!sw.Checked;};
  sw.EnabledChanged+=(s,e)=>{t.ForeColor=sw.Enabled?Ui.TextColor:Ui.Blend(Ui.Muted,Ui.Surface,0.4f);t.Cursor=sw.Enabled?Cursors.Hand:Cursors.Default;};
  AddRow(card,title,desc,sw,t);
  return sw;
 }
 // Aktionszeile: rechts ein Knopf, der sofort wirkt (ändert keine Einstellung dieser Seite).
 ModernButton ActionRow(Card card,string title,string desc,string button,string glyph,Func<Action> action) {
  // Knopf in einer Kartenzeile (Regel „Knopfgröße und Aussehen“ 3.): 32 hoch, mindestens 96, Symbol links.
  var b=new ModernButton(button,ButtonKind.Secondary,glyph,ButtonSize.Row){Margin=new Padding(0)};
  b.AccessibleName=title;
  b.Click+=(s,e)=>{var a=action();if(a!=null)a();};
  var t=TitleLabel(title);
  b.EnabledChanged+=(s,e)=>{t.ForeColor=b.Enabled?Ui.TextColor:Ui.Blend(Ui.Muted,Ui.Surface,0.4f);};
  AddRow(card,title,desc,b,t);
  return b;
 }
 void Save() {
  if(Saved==null)return;
  SetMessage("",false);
  string problem=Saved(new SettingsValues{
   Language=languageChoice,
   RowSize=rowSizeChoice,
   RememberPosition=position.Checked,
   UpdateCheck=check.Checked,
   UpdateAutoInstall=check.Checked&&auto.Checked,
   AutoInstallTurnedOn=autoInstallTurnedOn
  });
  if(IsDisposed)return;
  if(problem!=null){SetMessage(problem,false);return;}
  // Globale Richtlinien, Einstellungsseiten: Speichern schließt die Seite nicht, sondern zeigt eine kurze grüne Meldung.
  initialState=State();
  autoInstallTurnedOn=false;
  // Erfolg verschwindet nach 5 s von selbst (StatusLine); Fehler bleiben stehen.
  SetMessage(L.T("Einstellungen gespeichert."),true);
 }
 void SetMessage(string text,bool ok) {
  status.Show(text,ok?StatusKind.Success:StatusKind.Error);
 }

 // ================================================================== Anordnung
 int TextHeight(Label l,int width) {
  if(String.IsNullOrEmpty(l.Text))return 0;
  return TextRenderer.MeasureText(l.Text,l.Font,new Size(Math.Max(10,width),0),TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl|TextFormatFlags.NoPrefix).Height+S(2);
 }
 // Höhe einer Karte bei Breite W (ordnet ihren Inhalt dabei an): Titel bei 16, Zeilen ab 52.
 int LayoutCard(Card card,int W) {
  cardTitles[card].Location=new Point(S(20),S(16));
  int y=S(52);
  foreach(var r in rows) {
   if(r.Card!=card)continue;
   int dw=Math.Max(S(10),W-S(20)-r.Right.Width-S(32));
   int dh=Math.Max(S(20),TextHeight(r.Desc,dw));
   int h=Math.Max(S(64),S(31)+dh+S(10));
   r.Right.SetBounds(W-S(20)-r.Right.Width,y+(h-r.Right.Height)/2,r.Right.Width,r.Right.Height);
   r.Title.Location=new Point(S(20),y+S(10));
   r.Desc.SetBounds(S(20),y+S(31),dw,dh);
   y+=h;
  }
  return y+S(8);
 }
 // Selbst angeordnete Bildlauf-Seite (Globale Richtlinien): nicht anordnen, solange die Seite noch nicht im Fenster
 // sitzt oder das Fenster minimiert ist, sonst bleibt ein zu großer Bildlaufbereich.
 void Arrange() {
  if(arranging||save==null)return;
  if(!TopLevel&&(!IsHandleCreated||ClientSize.Width<S(400)))return;
  var top=TopLevelControl as Form;
  if(top!=null&&top.WindowState==FormWindowState.Minimized)return;
  arranging=true;
  try {
   int scrollY=AutoScroll?-AutoScrollPosition.Y:0;
   bool redraw=!TopLevel&&IsHandleCreated;
   if(redraw)SendMessage(Handle,WM_SETREDRAW,IntPtr.Zero,IntPtr.Zero);
   SuspendLayout();
   int pad=S(24),gap=S(16);
   int width=ClientSize.Width;
   int W=Math.Max(S(420),width-2*pad);
   bool two=W>=S(900);
   int bottom;
   if(two) {
    int cw=(W-gap)/2,cw2=W-gap-cw,rx=pad+cw+gap;
    int ly=S(4),ry=S(4);
    foreach(var c in cards) {
     bool left=ly<=ry;
     int w=left?cw:cw2;
     int h=LayoutCard(c,w);
     if(left){c.SetBounds(pad,ly,w,h);ly+=h+gap;}
     else{c.SetBounds(rx,ry,w,h);ry+=h+gap;}
    }
    bottom=Math.Max(ly,ry)-gap;
   } else {
    int ly=S(4);
    foreach(var c in cards) {
     int h=LayoutCard(c,W);
     c.SetBounds(pad,ly,W,h);
     ly+=h+gap;
    }
    bottom=ly-gap;
   }
   int by=bottom+S(20);
   save.Location=new Point(pad+W-save.Width,by);
   cancel.Location=new Point(save.Left-S(10)-cancel.Width,by);
   status.SetBounds(pad,by,Math.Max(S(40),cancel.Left-pad-S(12)),save.Height);
   if(TopLevel){AutoScroll=false;ClientSize=new Size(W+2*pad,by+save.Height+pad);}
   else AutoScrollMinSize=new Size(0,by+save.Height+pad);
   if(scrollY!=0)foreach(Control c in Controls)c.Top-=scrollY;
   ResumeLayout(true);
   if(redraw){SendMessage(Handle,WM_SETREDRAW,(IntPtr)1,IntPtr.Zero);Invalidate(true);}
  } finally {arranging=false;}
 }
 const int WM_SETREDRAW=0x000B;
 [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);
}
}
