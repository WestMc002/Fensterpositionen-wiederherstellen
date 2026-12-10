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
 public UiLanguage Language;
 public int RowSize=44;
 public bool RememberPosition,UpdateCheck,UpdateAutoInstall;
}
// Einstellungen als eigene Seite statt des früheren Menüs am Zahnrad (Globale Richtlinien vom 03.12.2026,
// Navigation links und Einstellungsseiten; Referenz: Wake on LAN ab 1.113, SettingsForm.cs).
// Karten in der festen Reihenfolge: Allgemein, Programmliste (Fachkarte, ab 2.85), Hilfe und Protokolle (Fachkarte),
// Fenster, Updates, Sichern und Wiederherstellen. Jede Zeile: Titel, darunter grau die Erklärung, rechts Schalter, Auswahl oder Knopf.
// Schalter und Auswahl gelten erst mit "Speichern"; Knöpfe sind Aktionen und wirken sofort.
// Eine Spalte, ab 900 × Skalierung Inhaltsbreite zwei Spalten (jede Karte der Reihe nach in die kürzere Spalte),
// höchstens 1200 × Skalierung breit; unten rechts "Abbrechen" und "Speichern".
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
 UiLanguage languageChoice;
 readonly ModernButton rowSize;
 readonly ContextMenuStrip rowSizeMenu=new ContextMenuStrip();
 int rowSizeChoice;
 readonly ToggleSwitch position,check,auto;
 readonly Label error;
 readonly ToolTip tips=new ModernToolTip();
 string initialState;
 bool arranging;
 static Font descFont,cardFont;
 static int S(float v){return Ui.Px(v);}

 public SettingsPage(Icon icon,SettingsValues current) {
  Text=Texte.Get(TextId.Settings);
  StartPosition=FormStartPosition.CenterParent;AutoScaleMode=AutoScaleMode.None;
  Font=Ui.UiFont;BackColor=Ui.Bg;ForeColor=Ui.TextColor;Icon=icon;
  AutoScroll=true;
  if(descFont==null)descFont=new Font("Segoe UI",8.75f);
  if(cardFont==null)cardFont=new Font("Segoe UI Semibold",11.5f);

  // ---------- Allgemein ----------
  var general=NewCard(Texte.Get(TextId.SettingsGeneral));
  languageChoice=current.Language;
  language=new ModernButton(LanguageText(languageChoice),ButtonKind.Secondary,null){DropDown=true,Margin=new Padding(0)};
  language.Click+=(s,e)=>ShowLanguageMenu();
  languageMenu.Opened+=(s,e)=>MenuStyle.RoundCorners(languageMenu);
  AddRow(general,Texte.Get(TextId.SetLanguage),Texte.Get(TextId.SetLanguageHint,AppInfo.Product),language,null);

  // ---------- Programmliste (Fachkarte, ab 2.85) ----------
  // Zeilenhöhe nach „Listen in Karten“ (Regel vom 10.12.2026): Kompakt 40, Normal 44, Groß 48; gilt beim Speichern.
  var listCard=NewCard(Texte.Get(TextId.SettingsList));
  rowSizeChoice=ProgramList.ValidRowSize(current.RowSize);
  rowSize=new ModernButton(RowSizeText(rowSizeChoice),ButtonKind.Secondary,null){DropDown=true,Margin=new Padding(0)};
  rowSize.Click+=(s,e)=>ShowRowSizeMenu();
  rowSizeMenu.Opened+=(s,e)=>MenuStyle.RoundCorners(rowSizeMenu);
  AddRow(listCard,Texte.Get(TextId.SetRowSize),Texte.Get(TextId.SetRowSizeHint),rowSize,null);

  // ---------- Hilfe und Protokolle (Fachkarte) ----------
  var help=NewCard(Texte.Get(TextId.SettingsHelp));
  manualButton=ActionRow(help,Texte.Get(TextId.SetManual),Texte.Get(TextId.SetManualHint),Texte.Get(TextId.OpenButton),"",()=>OpenManual);
  manualButton.Enabled=System.IO.File.Exists(Texte.ManualPath);
  ActionRow(help,Texte.Get(TextId.SetLogs),Texte.Get(TextId.SetLogsHint),Texte.Get(TextId.OpenButton),"",()=>OpenLogs);

  // ---------- Fenster ----------
  var window=NewCard(Texte.Get(TextId.SettingsWindow));
  position=SwitchRow(window,Texte.Get(TextId.SetRememberPosition),Texte.Get(TextId.SetRememberPositionHint),current.RememberPosition);
  ActionRow(window,Texte.Get(TextId.SetDefaultSize),Texte.Get(TextId.SetDefaultSizeHint),Texte.Get(TextId.RestoreButton),"",()=>ResetSize);

  // ---------- Updates ----------
  var updates=NewCard(Texte.Get(TextId.Updates));
  check=SwitchRow(updates,Texte.Get(TextId.CheckAutomatically),Texte.Get(TextId.SetCheckHint),current.UpdateCheck);
  auto=SwitchRow(updates,Texte.Get(TextId.UpdateAutomatically),Texte.Get(TextId.UpdateAutomaticallyTip,AppInfo.Product),current.UpdateCheck&&current.UpdateAutoInstall);
  // "Automatisch aktualisieren" nur zusammen mit "Automatisch prüfen" (Globale Richtlinien, Updates › Anzeige).
  check.CheckedChanged+=(s,e)=>{auto.Enabled=check.Checked;if(!check.Checked)auto.Checked=false;};
  auto.Enabled=check.Checked;

  // ---------- Sichern und Wiederherstellen ----------
  var backup=NewCard(Texte.Get(TextId.SettingsBackup));
  ActionRow(backup,Texte.Get(TextId.SetExport),Texte.Get(TextId.SetExportHint),Texte.Get(TextId.ExportButton),"",()=>ExportSettings);
  importButton=ActionRow(backup,Texte.Get(TextId.SetImport),Texte.Get(TextId.SetImportHint),Texte.Get(TextId.ImportButton),"",()=>ImportSettings);
  ActionRow(backup,Texte.Get(TextId.SetBackups),Texte.Get(TextId.SetBackupsHint),Texte.Get(TextId.OpenButton),"",()=>OpenBackups);

  foreach(var c in cards)Controls.Add(c);

  // ---------- Knöpfe: "Abbrechen" links, "Speichern" ganz rechts, rote bzw. grüne Meldung links daneben ----------
  cancel=new ModernButton(Texte.Get(TextId.Cancel),ButtonKind.Secondary,null){DialogResult=DialogResult.Cancel,Margin=new Padding(0)};
  save=new ModernButton(Texte.Get(TextId.Save),ButtonKind.Primary,null){Margin=new Padding(0)};
  save.Click+=(s,e)=>Save();
  error=new Label{Text="",Font=Ui.SmallFont,ForeColor=Ui.ErrorColor,BackColor=Ui.Bg,Tag="error",AutoEllipsis=true,UseMnemonic=false,TextAlign=ContentAlignment.MiddleRight};
  error.TextChanged+=(s,e)=>tips.SetToolTip(error,error.Text);
  Controls.Add(error);Controls.Add(cancel);Controls.Add(save);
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
  text.Append(Texte.LanguageValue(languageChoice)).Append('|').Append(rowSizeChoice).Append('|').Append(position.Checked).Append('|').Append(check.Checked).Append('|').Append(auto.Checked);
  return text.ToString();
 }
 static string RowSizeText(int value) {
  return Texte.Get(value==40?TextId.RowSizeCompact:value==48?TextId.RowSizeLarge:TextId.RowSizeNormal);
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
 static string LanguageText(UiLanguage value) {
  return value==UiLanguage.Auto?Texte.Get(TextId.LanguageAutomatic,Texte.LanguageName(Texte.ResolveLanguage(UiLanguage.Auto))):Texte.LanguageName(value);
 }
 void ShowLanguageMenu() {
  MenuStyle.Prepare(languageMenu);
  languageMenu.Items.Add(MenuStyle.TopSpacer());
  // Reihenfolge wie überall: Automatisch, Deutsch, English (Globale Richtlinien, Sprachen).
  foreach(var choice in new[]{UiLanguage.Auto,UiLanguage.DE,UiLanguage.EN}) {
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
  var b=new ModernButton(button,ButtonKind.Secondary,glyph){Margin=new Padding(0)};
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
   UpdateAutoInstall=check.Checked&&auto.Checked
  });
  if(IsDisposed)return;
  if(problem!=null){SetMessage(problem,false);return;}
  // Globale Richtlinien, Einstellungsseiten: Speichern schließt die Seite nicht, sondern zeigt eine kurze grüne Meldung.
  initialState=State();
  SetMessage(Texte.Get(TextId.SettingsSavedMessage),true);
  string shown=error.Text;
  var timer=new System.Windows.Forms.Timer{Interval=4000};
  timer.Tick+=(s,e)=>{timer.Dispose();if(!IsDisposed&&error.Text==shown)SetMessage("",false);};
  timer.Start();
 }
 void SetMessage(string text,bool ok) {
  error.Tag=ok?"success":"error";
  error.ForeColor=ok?Ui.SuccessColor:Ui.ErrorColor;
  error.Text=text;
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
   int W=Math.Max(S(420),Math.Min(width-2*pad,S(1200)));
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
   error.SetBounds(pad,by,Math.Max(S(40),cancel.Left-pad-S(12)),save.Height);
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
