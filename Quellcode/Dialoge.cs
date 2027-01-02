// Fensterpositionen wiederherstellen – Info-Fenster und Dialog „Programm hinzufügen“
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
public class AboutForm:FixedSizeForm {
 public AboutForm(Bitmap logo,Icon icon,EventHandler openBackups,UpdateHooks updates) {
  Text=L.F("Info über {0}",AppInfo.Product);
  // Normaler Rahmen wie die Hauptfenster (Icon mit gleichem Abstand), Größe fest: siehe FixedSizeForm.
  StartPosition=FormStartPosition.CenterParent;AutoScaleMode=AutoScaleMode.None;
  Font=Ui.UiFont;BackColor=Ui.Bg;ForeColor=Ui.TextColor;Icon=icon;
  // Ab 2.90 620 breit: vier Knöpfe nach der Regel „Knopfgröße und Aussehen“ (mindestens 120) passen nebeneinander.
  int w=Ui.Px(620),pad=Ui.Px(32),y=Ui.Px(16);
  if(logo!=null) {
   Controls.Add(new LogoView{Logo=logo,BackColor=Ui.Bg,Bounds=new Rectangle(pad,y,w-2*pad,Ui.Px(150))});
   y+=Ui.Px(158);
  }
  Controls.Add(new Label{Text="Fensterpositionen wiederherstellen",Font=Ui.HeadingFont,ForeColor=Ui.TextColor,BackColor=Ui.Bg,TextAlign=ContentAlignment.MiddleCenter,Bounds=new Rectangle(0,y,w,Ui.Px(34))});
  y+=Ui.Px(34);
  // Kurze Versionsnummer (ab 2.78), die volle Nummer (Dateiversion) im Tooltip.
  var versionLabel=new Label{Text=L.F("Version {0}",Ui.DisplayVersion),Font=Ui.SmallFont,ForeColor=Ui.Accent,BackColor=Ui.Bg,TextAlign=ContentAlignment.MiddleCenter,Bounds=new Rectangle(0,y,w,Ui.Px(24))};
  versionTips.SetToolTip(versionLabel,L.F("Build {0}",AppInfo.Version));
  Controls.Add(versionLabel);
  y+=Ui.Px(36);
  string built="";int year=DateTime.Now.Year;
  try{DateTime stamp=System.IO.File.GetLastWriteTime(Application.ExecutablePath);built=L.Date(stamp);year=stamp.Year;}catch{}
  string root=Store.Root;
  string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  if(root.StartsWith(local,StringComparison.OrdinalIgnoreCase))root="%LOCALAPPDATA%"+root.Substring(local.Length);
  var lines=new[]{new[]{L.T("Entwickler"),"Günther Schoder"},new[]{L.T("Erstellt"),built},new[]{L.T("Farbschema"),(Ui.Dark?L.T("dunkel (folgt Windows)"):L.T("hell (folgt Windows)"))},new[]{L.T("Positionen"),root}};
  // Updates: nur die Zeile "Updates" (49); die Karte endet danach (ab 2.78, Schalter in den Einstellungen).
  int lineH=Ui.Px(26),updateH=updates!=null?Ui.Px(49):0,cardH=lines.Length*lineH+Ui.Px(24)+updateH;
  var card=new Card{Bounds=new Rectangle(pad,y,w-2*pad,cardH),Padding=new Padding(0)};
  for(int i=0;i<lines.Length;i++) {
   card.Controls.Add(new Label{Text=lines[i][0],Font=Ui.SmallFont,ForeColor=Ui.Muted,BackColor=Ui.Surface,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Bounds=new Rectangle(Ui.Px(16),Ui.Px(12)+i*lineH,Ui.Px(96),lineH)});
   card.Controls.Add(new Label{Text=lines[i][1],Font=Ui.SmallFont,ForeColor=Ui.TextColor,BackColor=Ui.Surface,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Bounds=new Rectangle(Ui.Px(112),Ui.Px(12)+i*lineH,card.Width-Ui.Px(124),lineH)});
  }
  if(updates!=null)AddUpdateRows(card,Ui.Px(12)+lines.Length*lineH,updates);
  Controls.Add(card);
  y+=cardH+Ui.Px(18);
  string guide=L.ManualPath; // Anleitung.txt bzw. Manual.txt in der eingestellten Sprache
  var guideButton=new ModernButton(L.T("Anleitung"),ButtonKind.Secondary,"\uE8A5");
  guideButton.Enabled=System.IO.File.Exists(guide);
  guideButton.Click+=(s,e)=>{try{Updater.OpenNormal(this,guide);}catch(Exception ex){MessageBox.Show(this,ex.Message);}};
  var backupButton=new ModernButton(L.T("Sicherungen"),ButtonKind.Secondary,"\uE838");
  backupButton.Click+=openBackups;
  var traceButton=new ModernButton(L.T("Protokolle"),ButtonKind.Secondary,"\uE8A5");
  traceButton.Click+=(s,e)=>MainForm.OpenFolder(this,TraceLog.Folder);
  var closeButton=new ModernButton(L.T("Schließen"),ButtonKind.Primary,null);
  closeButton.DialogResult=DialogResult.OK;
  var buttons=new[]{guideButton,backupButton,traceButton,closeButton};
  int total=0;foreach(var b in buttons)total+=b.Width;total+=Ui.Px(10)*(buttons.Length-1);
  int bx=(w-total)/2;
  foreach(var b in buttons){b.Location=new Point(bx,y);bx+=b.Width+Ui.Px(10);Controls.Add(b);}
  AcceptButton=closeButton;CancelButton=closeButton;
  y+=Ui.Px(36)+Ui.Px(16);
  Controls.Add(new Label{Text="© "+year+" Günther Schoder",Font=Ui.SmallFont,ForeColor=Ui.Muted,BackColor=Ui.Bg,TextAlign=ContentAlignment.MiddleCenter,Bounds=new Rectangle(0,y,w,Ui.Px(22))});
  y+=Ui.Px(22)+Ui.Px(18);
  ClientSize=new Size(w,y);
 }
 // Updates (Globale Richtlinien, Abschnitt "Updates" › Anzeige; Referenz: Wake on LAN ab 1.113, AboutDialog.AddUpdateRows):
 // Zeile "Updates" im Raster der Zeilen darüber (Symbol, Überschrift, kurze zweite Zeile, bei Fehlern aufklappbare
 // "Details"), Knopf rechts neben beiden Zeilen. "Automatisch prüfen" und "Automatisch aktualisieren" stehen ab 2.78
 // in den Einstellungen; ist die Prüfung aus, zeigt die zweite Zeile bei "Aktuell" und "Noch nicht geprüft"
 // "Automatische Prüfung aus" (Datum der letzten Prüfung im Tooltip). uy = Beginn der Zeile, X0 = Beginn der Werte.
 static Font titleFont,detailFont;
 GlyphView statusGlyph;Label statusText,statusDetail,moreLink;ModernButton statusButton;
 Panel moreBox;TextBox moreText;
 UpdateHooks hooks;Card updateCard;
 readonly List<Control> belowDetails=new List<Control>();
 ToolTip updateTips;
 readonly ToolTip versionTips=new ModernToolTip();
 int uy,boxHeight;
 string moreValue="";
 bool moreOpen;
 enum ButtonMode {Check,Install,Page}
 ButtonMode mode;
 int X0{get{return Ui.Px(112);}}
 int ValuesRight{get{return updateCard.Width-Ui.Px(16);}}
 const TextFormatFlags OneLine=TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
 void AddUpdateRows(Card card,int top,UpdateHooks updates) {
  hooks=updates;updateCard=card;uy=top;
  if(titleFont==null)titleFont=new Font("Segoe UI",9.5f);
  if(detailFont==null)detailFont=new Font("Segoe UI",8.75f);
  updateTips=new ModernToolTip();
  card.Controls.Add(new Label{Text=L.T("Updates"),Font=Ui.SmallFont,ForeColor=Ui.Muted,BackColor=Ui.Surface,TextAlign=ContentAlignment.MiddleLeft,Bounds=new Rectangle(Ui.Px(16),uy+Ui.Px(2),Ui.Px(96),Ui.Px(22))});
  statusGlyph=new GlyphView{BackColor=Ui.Surface,Bounds=new Rectangle(X0,uy+Ui.Px(2),Ui.Px(20),Ui.Px(22))};
  statusText=new Label{Font=titleFont,ForeColor=Ui.TextColor,BackColor=Ui.Surface,AutoEllipsis=true,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft};
  statusDetail=new Label{Font=detailFont,ForeColor=Ui.Muted,BackColor=Ui.Surface,AutoEllipsis=true,UseMnemonic=false,TextAlign=ContentAlignment.TopLeft};
  moreLink=new Label{Text=L.T("Details"),Font=detailFont,ForeColor=Ui.Accent,BackColor=Ui.Surface,UseMnemonic=false,TextAlign=ContentAlignment.TopLeft,Cursor=Cursors.Hand,Visible=false};
  moreLink.Click+=(s,e)=>SetDetailsOpen(!moreOpen);
  // Aufgeklapptes Feld mit dem technischen Originaltext (markier- und kopierbar), kein Pop-up.
  moreBox=new Panel{BackColor=Ui.Bg,Visible=false,Padding=new Padding(Ui.Px(8),Ui.Px(6),Ui.Px(2),Ui.Px(6))};
  moreText=new TextBox{Multiline=true,ReadOnly=true,WordWrap=true,BorderStyle=BorderStyle.None,BackColor=Ui.Bg,ForeColor=Ui.TextColor,Font=detailFont,Dock=DockStyle.Fill,TabStop=false};
  // Schmale Bildlaufleiste wie in Windows 11 (ab 2.82).
  moreBox.Controls.Add(SlimScroll.Wrap(moreText));
  // Knopf wie in einer Kartenzeile (Regel „Knopfgröße und Aussehen“ 6.: 32 hoch, mindestens 96, Symbol links).
  statusButton=new ModernButton(L.T("Jetzt prüfen"),ButtonKind.Secondary,"\uE72C",ButtonSize.Row){Margin=new Padding(0)};
  statusButton.Click+=async(s,e)=>await StatusButtonClick();
  foreach(Control c in new Control[]{statusGlyph,statusText,statusDetail,moreLink,moreBox,statusButton})card.Controls.Add(c);
  statusButton.BringToFront();
  ShowStatus(updates.Status());
 }
 // Knopf rechtsbündig neben beiden Zeilen (Oberkante uy + 8); zweite Zeile endet vor dem Knopf,
 // zu lange Texte mit "…" gekürzt (ganzer Text im Tooltip); "Details" etwa ein Leerzeichen hinter dem Text.
 void LayoutStatus() {
  statusButton.Location=new Point(ValuesRight-statusButton.Width,uy+Ui.Px(8));
  int tx=X0+Ui.Px(23);
  int limit=Math.Max(Ui.Px(40),statusButton.Left-Ui.Px(6)-tx);
  statusText.SetBounds(tx,uy+Ui.Px(2),limit,Ui.Px(22));
  int linkW=moreLink.Visible?TextRenderer.MeasureText(moreLink.Text,detailFont,Size.Empty,OneLine).Width+Ui.Px(2):0;
  int textW=statusDetail.Text.Length==0?0:TextRenderer.MeasureText(statusDetail.Text,detailFont,Size.Empty,OneLine).Width;
  int room=(moreLink.Visible?limit-linkW-Ui.Px(3):limit)-Ui.Px(8);
  if(textW>room)textW=Math.Max(0,room);
  statusDetail.SetBounds(tx,uy+Ui.Px(23),Math.Max(1,textW+Ui.Px(8)),Ui.Px(20));
  int mx=statusDetail.Text.Length==0?tx:tx+textW+Ui.Px(3);
  moreLink.SetBounds(mx,uy+Ui.Px(23),linkW,Ui.Px(20));
  moreBox.SetBounds(X0,uy+Ui.Px(46),ValuesRight-X0,Math.Max(0,boxHeight-Ui.Px(8)));
 }
 // "Details" auf- bzw. zuklappen: höchstens sechs Zeilen (sonst Bildlauf im Feld); die Zeilen darunter,
 // die Karte, alles darunter und das Fenster rücken um Feldhöhe + 8.
 void SetDetailsOpen(bool on) {
  int want=0;
  if(on&&moreValue.Length>0) {
   int width=Math.Max(Ui.Px(40),ValuesRight-X0-Ui.Px(10)-SlimScroll.BarWidth);
   int line=TextRenderer.MeasureText("Ag",detailFont).Height;
   int h=TextRenderer.MeasureText(moreValue,detailFont,new Size(width,0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;
   bool scroll=h>line*6;
   h=Math.Min(h,line*6);
   moreText.ScrollBars=scroll?ScrollBars.Vertical:ScrollBars.None;
   want=h+Ui.Px(12)+Ui.Px(8);
  } else on=false;
  moreOpen=on;
  moreText.Text=moreValue;
  moreLink.Text=(on?L.T("Weniger"):L.T("Details"));
  moreBox.Visible=on;
  int d=want-boxHeight;
  boxHeight=want;
  foreach(var c in belowDetails)c.Top+=d;
  GrowCard(d);
  LayoutStatus();
 }
 // Die feste Fenstergröße (MinimumSize = MaximumSize) vorher lösen und danach neu setzen.
 void GrowCard(int d) {
  if(d==0||updateCard==null)return;
  bool locked=MinimumSize==MaximumSize&&MinimumSize!=Size.Empty;
  MinimumSize=Size.Empty;MaximumSize=Size.Empty;
  int bottom=updateCard.Bottom;
  foreach(Control c in Controls)if(c!=updateCard&&c.Top>=bottom)c.Top+=d;
  updateCard.Height+=d;
  ClientSize=new Size(ClientSize.Width,ClientSize.Height+d);
  if(locked){MinimumSize=Size;MaximumSize=Size;}
 }
 void ShowStatus(UpdateStatus st) {
  string glyph;Color color=Ui.Muted,textColor=Ui.TextColor;
  switch(st.State) {
   case UpdateState.Current:glyph="\uE930";color=Ui.SuccessColor;break;
   case UpdateState.Available:glyph="\uE896";color=Ui.Accent;textColor=Ui.Accent;break;
   case UpdateState.Error:glyph="\uE7BA";color=Ui.ErrorColor;break;
   case UpdateState.Checking:glyph="\uE895";textColor=Ui.Muted;break;
   default:glyph="\uE946";break;
  }
  statusGlyph.Glyph=glyph;statusGlyph.GlyphColor=color;
  statusText.Text=st.Text;statusText.ForeColor=textColor;
  updateTips.SetToolTip(statusText,st.Text);
  // "Automatisch prüfen" aus: bei "Aktuell" und "Noch nicht geprüft" steht das statt des Datums (das im Tooltip).
  string detail=st.Detail??"";
  string detailTip=detail;
  bool autoOff=hooks.Auto!=null&&!hooks.Auto();
  if(autoOff&&(st.State==UpdateState.Current||(st.State==UpdateState.Unknown&&st.Text==L.T("Noch nicht geprüft"))))detail=L.T("Automatische Prüfung aus");
  statusDetail.Text=detail;
  updateTips.SetToolTip(statusDetail,detailTip);
  moreValue=st.More??"";
  moreLink.Visible=moreValue.Length>0;
  if(st.State==UpdateState.Available&&hooks.CanInstall!=null&&hooks.CanInstall()) {
   mode=ButtonMode.Install;statusButton.Text=L.T("Aktualisieren");statusButton.Kind=ButtonKind.Primary;statusButton.Glyph="\uE896";
  } else if(st.State==UpdateState.Available) {
   mode=ButtonMode.Page;statusButton.Text=L.T("Release-Seite");statusButton.Kind=ButtonKind.Secondary;statusButton.Glyph="\uE71B";
  } else {
   mode=ButtonMode.Check;statusButton.Text=L.T("Jetzt prüfen");statusButton.Kind=ButtonKind.Secondary;statusButton.Glyph="\uE72C";
  }
  statusButton.Enabled=st.State!=UpdateState.Checking;
  // Neuer Stand: Feld schließen (auch wenn er keinen Detailtext hat).
  SetDetailsOpen(false);
 }
 async Task StatusButtonClick() {
  if(mode==ButtonMode.Install){Close();if(hooks.Install!=null)hooks.Install();return;}
  if(mode==ButtonMode.Page){if(hooks.OpenPage!=null)hooks.OpenPage();return;}
  ShowStatus(new UpdateStatus{State=UpdateState.Checking,Text=L.T("Prüfe auf GitHub …"),Detail=""});
  UpdateStatus result;
  try {result=await hooks.CheckNow();}
  catch(Exception ex){result=UpdateStatus.FromError(ex);}
  if(!IsDisposed)ShowStatus(result);
 }
}

// Stand der Update-Prüfung für das Info-Fenster.
public enum UpdateState {Unknown,Current,Available,Error,Checking}
public class UpdateStatus {
 public UpdateState State;
 public string Text,Detail;
 // Technischer Originaltext für "Details" (leer = kein "Details").
 public string More="";
 // Fehler der Prüfung als Stand: feste Kurzmeldung (Message) mit Originaltext in Data["Detail"];
 // unbekannte Fehler nur mit "Details". "Nur Vorabversionen" ist kein Fehler.
 public static UpdateStatus FromError(Exception ex) {
  if(ex.Data.Contains("Prerelease"))return new UpdateStatus{State=UpdateState.Unknown,Text=L.T("Nur Vorabversionen"),Detail=L.T("Noch keine fertige Version.")};
  if(ex.Data.Contains("Detail"))return new UpdateStatus{State=UpdateState.Error,Text=L.T("Prüfung nicht möglich"),Detail=ex.Message,More=ex.Data["Detail"] as string??""};
  return new UpdateStatus{State=UpdateState.Error,Text=L.T("Prüfung nicht möglich"),Detail="",More=ex.Message};
 }
}
// Verbindung des Info-Fensters zur Update-Prüfung im Hauptfenster (Globale Richtlinien, Abschnitt "Updates").
public class UpdateHooks {
 public Func<UpdateStatus> Status;
 public Func<bool> Auto;
 public Action<bool> SetAuto;
 public Func<Task<UpdateStatus>> CheckNow;
 public Func<bool> CanInstall;
 public Action Install;
 public Action OpenPage;
 // "Automatisch aktualisieren" (ohne diese Hooks fehlt die Zeile im Info-Fenster).
 public Func<bool> AutoInstall;
 public Action<bool> SetAutoInstall;
}

// Seite "Programm hinzufügen" (im Hauptfenster eingebettet, Überschrift kommt von dort):
// listet geöffnete Fenster; gespeichert wird nur die Fensterposition.
public class AddProgramForm:FixedSizeForm {
 class WindowChoice {
  public string Title,Process,Exe,Description;
  // Programm hat mehrere Fenster in der Liste (z.B. Steam: Hauptfenster und Freunde).
  public bool Shared;
  // Programm steht schon ohne Fenstertitel in der Liste: weitere Fenster nur mit Fenstertitel.
  public bool Listed;
 }
 // Alle gefundenen Fenster; die Liste zeigt die, die zur Suche passen.
 List<WindowChoice> allChoices=new List<WindowChoice>();
 readonly TextBox searchBox=new TextBox();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wParam,string lParam);
 readonly List<Entry> existingEntries=new List<Entry>();
 readonly CheckCell onlyThis=new CheckCell();
 readonly Label onlyThisLabel=new Label();
 readonly ListBox windows=new ListBox();
 readonly TextBox nameBox=new TextBox();
 readonly ModernButton addButton;
 readonly HashSet<string> excluded;
 readonly HashSet<string> usedIds;
 public Entry Result;
 public AddProgramForm(Icon icon,IEnumerable<Entry> existing) {
  excluded=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  usedIds=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var entry in existing) {
   existingEntries.Add(entry);
   // Programme mit Fenstertitel schließen nur dieses Fenster aus, nicht das ganze Programm.
   if(!String.IsNullOrEmpty(entry.WindowTitle))continue;
   if(!String.IsNullOrEmpty(entry.ProcessName))excluded.Add(entry.ProcessName);
   if(!String.IsNullOrEmpty(entry.AltProcessName))excluded.Add(entry.AltProcessName);
   usedIds.Add(entry.Id);
  }
  Text=L.T("Programm hinzufügen");
  StartPosition=FormStartPosition.CenterParent;AutoScaleMode=AutoScaleMode.None;
  Font=Ui.UiFont;BackColor=Ui.Bg;ForeColor=Ui.TextColor;Icon=icon;
  int w=Ui.Px(640),pad=Ui.Px(24),y=Ui.Px(4),inner=w-2*pad;
  var intro=new Label{Text=L.T("Wähle ein geöffnetes Fenster. Gespeichert wird nur seine Position und Größe – das Programm wird dafür nicht beendet."),Font=Ui.SmallFont,ForeColor=Ui.Muted,BackColor=Ui.Bg,Tag="muted",Bounds=new Rectangle(pad,y,inner,Ui.Px(40))};
  Controls.Add(intro);
  y+=Ui.Px(46);
  // Suche (ab 2.52): filtert nach Fenstertitel, Programm (.exe) und Beschreibung.
  var searchCard=new Card{Bounds=new Rectangle(pad,y,inner,Ui.Px(36)),Padding=new Padding(Ui.Px(10),Ui.Px(8),Ui.Px(10),0)};
  searchBox.Dock=DockStyle.Fill;searchBox.BorderStyle=BorderStyle.None;searchBox.BackColor=Ui.Surface;searchBox.ForeColor=Ui.TextColor;searchBox.Font=Ui.UiFont;
  searchBox.HandleCreated+=(s,e)=>SendMessage(searchBox.Handle,0x1501,new IntPtr(1),L.T("Suchen – Fenstertitel oder Programm, z.B. Steam"));
  searchBox.TextChanged+=(s,e)=>ApplyFilter();
  searchBox.KeyDown+=(s,e)=>{
   // Pfeiltasten wählen in der Liste, Enter fügt hinzu.
   if(e.KeyCode==Keys.Down&&windows.Items.Count>0){windows.SelectedIndex=Math.Min(windows.Items.Count-1,windows.SelectedIndex+1);e.Handled=true;}
   else if(e.KeyCode==Keys.Up&&windows.Items.Count>0){windows.SelectedIndex=Math.Max(0,windows.SelectedIndex-1);e.Handled=true;}
   else if(e.KeyCode==Keys.Enter&&addButton.Enabled){Accept();e.Handled=e.SuppressKeyPress=true;}
  };
  searchCard.Controls.Add(searchBox);
  Controls.Add(searchCard);
  y+=searchCard.Height+Ui.Px(10);
  var listCard=new Card{Bounds=new Rectangle(pad,y,inner,Ui.Px(268)),Padding=new Padding(Ui.Px(4))};
  windows.Dock=DockStyle.Fill;windows.BorderStyle=BorderStyle.None;windows.IntegralHeight=false;
  windows.DrawMode=DrawMode.OwnerDrawFixed;windows.ItemHeight=Ui.Px(44);
  windows.BackColor=Ui.Surface;windows.ForeColor=Ui.TextColor;
  windows.DrawItem+=DrawWindow;
  windows.HandleCreated+=(s,e)=>Native.DarkScroll(windows);
  windows.SelectedIndexChanged+=(s,e)=>{
   var choice=windows.SelectedItem as WindowChoice;
   if(choice!=null) {
    // Mehrere Fenster eines Programms: Fenstertitel als Name vorschlagen und nur dieses Fenster aufnehmen.
    nameBox.Text=choice.Shared||choice.Listed?choice.Title:String.IsNullOrEmpty(choice.Description)?choice.Process:choice.Description;
    onlyThis.Checked=choice.Shared||choice.Listed;
    // Steht das Programm schon ohne Fenstertitel in der Liste, geht nur "dieses Fenster".
    onlyThis.Enabled=!choice.Listed;
    onlyThisLabel.Text=L.F("Nur das Fenster „{0}“ (für Programme mit mehreren Fenstern, z.B. Steam und Freundesliste)",choice.Title);
   }
   UpdateButtons();
  };
  windows.DoubleClick+=(s,e)=>{if(windows.SelectedItem!=null)Accept();};
  listCard.Controls.Add(SlimScroll.Wrap(windows));
  Controls.Add(listCard);
  y+=listCard.Height+Ui.Px(14);
  var nameLabel=new Label{Text=L.T("Name in der Liste"),Font=Ui.SmallFont,ForeColor=Ui.Muted,BackColor=Ui.Bg,Tag="muted",Bounds=new Rectangle(pad,y,inner,Ui.Px(22))};
  Controls.Add(nameLabel);
  y+=Ui.Px(24);
  var nameCard=new Card{Bounds=new Rectangle(pad,y,inner,Ui.Px(36)),Padding=new Padding(Ui.Px(10),Ui.Px(8),Ui.Px(10),0)};
  nameBox.Dock=DockStyle.Fill;nameBox.BorderStyle=BorderStyle.None;nameBox.BackColor=Ui.Surface;nameBox.ForeColor=Ui.TextColor;nameBox.Font=Ui.UiFont;
  nameBox.TextChanged+=(s,e)=>UpdateButtons();
  nameCard.Controls.Add(nameBox);
  Controls.Add(nameCard);
  y+=nameCard.Height+Ui.Px(10);
  // Fenstertitel (ab 2.52): Eintrag gilt nur für dieses Fenster des Programms.
  onlyThis.BackColor=Ui.Bg;onlyThis.Bounds=new Rectangle(pad-Ui.Px(6),y,Ui.Px(30),Ui.Px(28));
  onlyThisLabel.Font=Ui.SmallFont;onlyThisLabel.ForeColor=Ui.TextColor;onlyThisLabel.BackColor=Ui.Bg;onlyThisLabel.AutoEllipsis=true;onlyThisLabel.UseMnemonic=false;
  onlyThisLabel.TextAlign=ContentAlignment.MiddleLeft;onlyThisLabel.Cursor=Cursors.Hand;
  onlyThisLabel.Bounds=new Rectangle(onlyThis.Right+Ui.Px(4),y,inner-Ui.Px(28),Ui.Px(28));
  onlyThisLabel.Click+=(s,e)=>{if(onlyThis.Enabled)onlyThis.Checked=!onlyThis.Checked;};
  Controls.Add(onlyThis);Controls.Add(onlyThisLabel);
  y+=Ui.Px(28)+Ui.Px(14);
  var refresh=new ModernButton(L.T("Aktualisieren", "Anzeige"),ButtonKind.Secondary,"\uE72C");
  refresh.Location=new Point(pad,y);
  refresh.Click+=(s,e)=>LoadWindows();
  Controls.Add(refresh);
  addButton=new ModernButton(L.T("Hinzufügen"),ButtonKind.Primary,"\uE710");
  var cancel=new ModernButton(L.T("Abbrechen"),ButtonKind.Secondary,null);
  ModernButton.SameWidth(cancel,addButton);
  cancel.DialogResult=DialogResult.Cancel;
  // Wie bei den Einstellungsseiten: "Abbrechen" links, Primärknopf ganz rechts, 10 Abstand.
  addButton.Location=new Point(w-pad-addButton.Width,y);
  cancel.Location=new Point(addButton.Left-Ui.Px(10)-cancel.Width,y);
  addButton.Click+=(s,e)=>Accept();
  Controls.Add(cancel);Controls.Add(addButton);
  CancelButton=cancel;
  y+=Ui.Px(36)+Ui.Px(20);
  ClientSize=new Size(w,y);
  // Im Hauptfenster füllt die Seite den Inhaltsbereich: Liste wächst mit, Name und Knöpfe bleiben unten.
  // (Anker erst nach der endgültigen Startgröße setzen, sonst stimmen die Abstände nicht.)
  intro.Anchor=searchCard.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
  listCard.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
  nameLabel.Anchor=nameCard.Anchor=onlyThisLabel.Anchor=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
  onlyThis.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;
  refresh.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;
  addButton.Anchor=cancel.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
  LoadWindows();
  ActiveControl=searchBox;
 }
 void UpdateButtons(){addButton.Enabled=windows.SelectedItem!=null&&nameBox.Text.Trim().Length>0;}
 void LoadWindows() {
  var choices=new List<WindowChoice>();
  if(MainForm.DemoMode) {
   // Screenshots: feste Demo-Liste statt der tatsächlich offenen Fenster (deren Titel privat sein können).
   choices.Add(new WindowChoice{Title="Downloads – Datei-Explorer",Process="explorer",Exe=@"C:\Windows\explorer.exe",Description="Windows-Explorer"});
   choices.Add(new WindowChoice{Title="Paint",Process="mspaint",Exe=@"C:\Windows\System32\mspaint.exe",Description="Paint"});
   choices.Add(new WindowChoice{Title="Rechner",Process="CalculatorApp",Exe=@"C:\Program Files\WindowsApps\CalculatorApp.exe",Description="Rechner"});
   choices.Add(new WindowChoice{Title="Terminal",Process="WindowsTerminal",Exe=@"C:\Program Files\WindowsApps\WindowsTerminal.exe",Description="Terminal"});
   choices.Add(new WindowChoice{Title="Unbenannt – Editor",Process="Notepad",Exe=@"C:\Windows\System32\notepad.exe",Description="Editor"});
   allChoices=choices;
   ApplyFilter();
   windows.SelectedIndex=choices.Count-1;
   UpdateButtons();
   return;
  }
  // Alle sichtbaren Fenster mit Titel (nicht nur das Hauptfenster je Programm), damit z.B. bei Steam das
  // Hauptfenster und die Freundesliste getrennt wählbar sind.
  int own=Process.GetCurrentProcess().Id;
  var infos=new Dictionary<int,WindowChoice>();
  foreach(var window in VisibleAlignment.TitledWindows()) {
   if(window.ProcessId==own)continue;
   WindowChoice info;
   if(!infos.TryGetValue(window.ProcessId,out info)) {
    info=null;
    try {
     using(var process=Process.GetProcessById(window.ProcessId)) {
      info=new WindowChoice{Process=process.ProcessName};
      // Pfad und Beschreibung sind bei Programmen mit Administratorrechten ohne eigene Adminrechte nicht lesbar.
      try {
       info.Exe=process.MainModule.FileName;
       info.Description=FileVersionInfo.GetVersionInfo(info.Exe).FileDescription;
       if(info.Description!=null) {
        info.Description=info.Description.Trim();
        // Manche Programme (z.B. der Windows-11-Editor) tragen nur den Dateinamen ein: "Notepad.exe" -> "Notepad".
        if(info.Description.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))info.Description=info.Description.Substring(0,info.Description.Length-4);
       }
      } catch {}
     }
    } catch {}
    infos[window.ProcessId]=info;
   }
   if(info==null)continue;
   string title=window.Title.Trim();
   // Schon mit genau diesem Fenstertitel in der Liste.
   if(existingEntries.Any(x=>!String.IsNullOrEmpty(x.WindowTitle)&&String.Equals(x.ProcessName,info.Process,StringComparison.OrdinalIgnoreCase)&&String.Equals(x.WindowTitle.Trim(),title,StringComparison.CurrentCultureIgnoreCase)))continue;
   choices.Add(new WindowChoice{Title=title,Process=info.Process,Exe=info.Exe,Description=info.Description,Listed=excluded.Contains(info.Process)});
  }
  foreach(var choice in choices)choice.Shared=choices.Count(x=>String.Equals(x.Process,choice.Process,StringComparison.OrdinalIgnoreCase))>1;
  choices.Sort((a,b)=>String.Compare(a.Title,b.Title,StringComparison.CurrentCultureIgnoreCase));
  allChoices=choices;
  ApplyFilter();
 }
 // Liste nach dem Suchtext filtern (alle Wörter müssen in Titel, Programm oder Beschreibung vorkommen).
 void ApplyFilter() {
  var previous=windows.SelectedItem as WindowChoice;
  string[] words=searchBox.Text.Trim().Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
  var shown=allChoices.Where(c=>words.All(word=>(c.Title+" "+c.Process+".exe "+(c.Description??"")).IndexOf(word,StringComparison.CurrentCultureIgnoreCase)>=0)).ToList();
  windows.BeginUpdate();
  windows.Items.Clear();
  foreach(var c in shown)windows.Items.Add(c);
  windows.EndUpdate();
  if(previous!=null&&shown.Contains(previous))windows.SelectedItem=previous;
  else if(windows.Items.Count>0)windows.SelectedIndex=0;
  else nameBox.Text="";
  UpdateButtons();
 }
 void DrawWindow(object sender,DrawItemEventArgs e) {
  var g=e.Graphics;
  using(var back=new SolidBrush(Ui.Surface)) g.FillRectangle(back,e.Bounds);
  if(e.Index<0||e.Index>=windows.Items.Count)return;
  var choice=(WindowChoice)windows.Items[e.Index];
  bool selected=(e.State&DrawItemState.Selected)==DrawItemState.Selected;
  g.SmoothingMode=SmoothingMode.AntiAlias;
  var r=Rectangle.Inflate(e.Bounds,-Ui.Px(2),-Ui.Px(2));
  if(selected) {
   using(var path=Ui.Round(r,Ui.Px(4)))
   using(var brush=new SolidBrush(Ui.Blend(Ui.Surface,Ui.Accent,0.16f))) g.FillPath(brush,path);
   // Schmale Akzentmarke links wie in Windows-11-Listen.
   using(var path=Ui.Round(new Rectangle(r.X+Ui.Px(2),r.Y+r.Height/2-Ui.Px(8),Ui.Px(3),Ui.Px(16)),Ui.Px(1)))
   using(var brush=new SolidBrush(Ui.Accent)) g.FillPath(brush,path);
  }
  var flags=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.Left|TextFormatFlags.NoPadding;
  int x=r.X+Ui.Px(14),width=r.Width-Ui.Px(24);
  TextRenderer.DrawText(g,choice.Title,Ui.UiSemibold,new Rectangle(x,r.Y+Ui.Px(4),width,Ui.Px(20)),Ui.TextColor,flags);
  string detail=choice.Process+".exe"+(String.IsNullOrEmpty(choice.Description)?"":" · "+choice.Description)+(choice.Listed?L.T(" · schon in der Liste – nur mit Fenstertitel"):choice.Shared?L.T(" · mehrere Fenster"):"")+(choice.Exe==null?L.T(" · Pfad nicht lesbar (Administrator?)"):"");
  TextRenderer.DrawText(g,detail,Ui.SmallFont,new Rectangle(x,r.Y+Ui.Px(22),width,Ui.Px(18)),Ui.Muted,flags);
 }
 void Accept() {
  var choice=windows.SelectedItem as WindowChoice;
  string name=nameBox.Text.Trim();
  if(choice==null||name.Length==0)return;
  string windowTitle=onlyThis.Checked||choice.Listed?choice.Title:null;
  var id=new StringBuilder("eigen-");
  foreach(char c in (choice.Process+(windowTitle!=null?"-"+windowTitle:"")).ToLowerInvariant())id.Append(Char.IsLetterOrDigit(c)?c:'-');
  string baseId=id.ToString(),unique=baseId;
  for(int i=2;usedIds.Contains(unique);i++)unique=baseId+"-"+i;
  Result=new Entry{Id=unique,Name=name,ProcessName=choice.Process,Exe=choice.Exe,WindowOnly=true,Keys=new[]{"Window"},WindowTitle=windowTitle};
  DialogResult=DialogResult.OK;
  Close();
 }
}

// Seite "Einmalig ausrichten" (im Hauptfenster eingebettet): ein beliebiges offenes Fenster anklicken bzw. in der Liste wählen und ausrichten,
// ohne es in die Liste aufzunehmen. Es wird nichts gespeichert (keine Regel, keine Nachkorrektur).
public class OneTimeAlignForm:FixedSizeForm {
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint processId);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder name,int max);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder text,int max);
 // Desktop, Taskleiste, Startmenü und Infobereich zählen nicht als Fenster.
 static readonly string[] IgnoredClasses={"Progman","WorkerW","Shell_TrayWnd","Shell_SecondaryTrayWnd","Windows.UI.Core.CoreWindow","NotifyIconOverflowWindow","TopLevelWindowForOverflowXamlIsland","XamlExplorerHostIslandWindow"};
 // Offenes Fenster in der Liste.
 class WindowItem {public IntPtr Handle;public string Title,Process;}
 // Ergebnis einer Ausrichtung (bleibt bis zum Programmende erhalten, neueste oben).
 class Result {public DateTime Time;public string Title,Text;public bool Failed;}
 static readonly List<Result> recent=new List<Result>();
 readonly Func<int> gap;
 readonly Action<Msg> log;
 readonly Label intro,windowTitle,windowDetail,listTitle,recentTitle,recentEmpty;
 readonly StatusLine status;
 readonly Card card,listCard,recentCard;
 readonly ModernButton pick,refresh;
 readonly ListBox windows=new ListBox(),results=new ListBox();
 Panel resultsHost;
 readonly List<ModernButton> directions=new List<ModernButton>();
 readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=150};
 readonly uint ownProcess=(uint)Process.GetCurrentProcess().Id;
 IntPtr target=IntPtr.Zero;
 string targetName="";
 bool picking,loading,demo;
 // Läuft gerade ein Ausrichten (Task im Hintergrund)? Wird vom Hauptfenster vor einem Update auch aus einem
 // Hintergrund-Thread gelesen (Regel „Hintergrundarbeit vor dem Beenden“), deshalb volatile.
 volatile bool working;
 public bool Working{get{return working;}}
 // Vom Hauptfenster gesetzt: true = ein Update ist bestätigt, kein neues Ausrichten mehr starten.
 public Func<bool> Blocked;
 public OneTimeAlignForm(Icon icon,Func<int> gap,Action<Msg> log) {
  this.gap=gap;this.log=log;
  Text=L.T("Einmalig ausrichten");
  StartPosition=FormStartPosition.CenterParent;AutoScaleMode=AutoScaleMode.None;
  Font=Ui.UiFont;BackColor=Ui.Bg;ForeColor=Ui.TextColor;Icon=icon;
  KeyPreview=true;
  int w=Ui.Px(760);
  intro=new Label{Text=L.T("Ein beliebiges offenes Fenster anklicken oder unten in der Liste wählen, dann die Richtung anklicken. Es wird nicht in die Liste der Programme aufgenommen und nichts gespeichert."),Font=Ui.SmallFont,ForeColor=Ui.Muted,BackColor=Ui.Bg,Tag="muted"};
  Controls.Add(intro);
  card=new Card{Size=new Size(Ui.Px(600),Ui.Px(64))};
  pick=new ModernButton(L.T("Fenster anklicken"),ButtonKind.Primary,"\uE7C9",ButtonSize.Row);
  pick.Click+=(s,e)=>StartPick();
  windowTitle=new Label{Text=L.T("Noch kein Fenster gewählt"),Font=Ui.UiSemibold,ForeColor=Ui.TextColor,BackColor=Ui.Surface,AutoEllipsis=true,UseMnemonic=false};
  windowDetail=new Label{Text=L.T("„Fenster anklicken“ und danach auf das gewünschte Fenster klicken – oder unten in der Liste wählen"),Font=Ui.SmallFont,ForeColor=Ui.Muted,BackColor=Ui.Surface,Tag="muted",AutoEllipsis=true,UseMnemonic=false};
  card.Controls.Add(windowTitle);card.Controls.Add(windowDetail);card.Controls.Add(pick);
  card.Resize+=(s,e)=>LayoutCard();
  Controls.Add(card);
  string[] modes={"top","bottom","left","right","hcenter","vcenter"};
  string[] names={L.T("Oben"),L.T("Unten"),L.T("Links"),L.T("Rechts"),L.T("↔ Mitte"),L.T("↕ Mitte")};
  string[] glyphs={"\uE74A","\uE74B","\uE72B","\uE72A",null,null};
  for(int i=0;i<modes.Length;i++) {
   // Knopfleiste (36 hoch); sechs Richtungen passen mit mindestens 120 nicht in die Seite, daher Breite nach Text.
   var button=new ModernButton(names[i],ButtonKind.Secondary,glyphs[i],ButtonSize.Bar){MinWidth=0};
   string mode=modes[i],name=names[i];
   button.Click+=async(s,e)=>await Apply(mode,name);
   directions.Add(button);Controls.Add(button);
  }
  // Statuszeile über die Inhaltsbreite (ab 2.89, Regel „Info- und Statuszeilen“ vom 21.12.2026).
  status=new StatusLine();
  Controls.Add(status);
  // Links: offene Fenster zum Auswählen (falls das Fenster verdeckt ist), rechts: zuletzt ausgerichtet.
  listTitle=new Label{Text=L.T("Offene Fenster"),Font=Ui.UiSemibold,ForeColor=Ui.TextColor,BackColor=Ui.Bg,AutoSize=true};
  Controls.Add(listTitle);
  refresh=new ModernButton(L.T("Aktualisieren", "Anzeige"),ButtonKind.Ghost,"\uE72C",ButtonSize.Row){MinWidth=0};
  refresh.Margin=new Padding(0);
  refresh.Click+=(s,e)=>LoadWindows();
  Controls.Add(refresh);
  listCard=new Card{Padding=new Padding(Ui.Px(4))};
  SetupList(windows,Ui.Px(44),DrawWindow);
  windows.SelectedIndexChanged+=(s,e)=>ChooseFromList();
  listCard.Controls.Add(SlimScroll.Wrap(windows));
  Controls.Add(listCard);
  recentTitle=new Label{Text=L.T("Zuletzt ausgerichtet"),Font=Ui.UiSemibold,ForeColor=Ui.TextColor,BackColor=Ui.Bg,AutoSize=true};
  Controls.Add(recentTitle);
  recentCard=new Card{Padding=new Padding(Ui.Px(4))};
  SetupList(results,Ui.Px(44),DrawResult);
  results.SelectionMode=SelectionMode.None;
  recentEmpty=new Label{Text=L.T("Noch nichts ausgerichtet."),Font=Ui.SmallFont,ForeColor=Ui.Muted,BackColor=Ui.Surface,Tag="muted",TextAlign=ContentAlignment.MiddleCenter,Dock=DockStyle.Fill};
  resultsHost=SlimScroll.Wrap(results);
  recentCard.Controls.Add(resultsHost);recentCard.Controls.Add(recentEmpty);
  Controls.Add(recentCard);
  ClientSize=new Size(w,Ui.Px(560));
  Resize+=(s,e)=>Arrange();
  HandleCreated+=(s,e)=>{Arrange();PerformLayout();};
  Arrange();
  timer.Tick+=(s,e)=>CheckForeground();
  FormClosed+=(s,e)=>{timer.Stop();timer.Dispose();};
  LoadWindows();
  ShowResults();
  UpdateButtons();
 }
 void SetupList(ListBox box,int itemHeight,DrawItemEventHandler draw) {
  box.Dock=DockStyle.Fill;box.BorderStyle=BorderStyle.None;box.IntegralHeight=false;
  box.DrawMode=DrawMode.OwnerDrawFixed;box.ItemHeight=itemHeight;
  box.BackColor=Ui.Surface;box.ForeColor=Ui.TextColor;
  box.DrawItem+=draw;
  box.HandleCreated+=(s,e)=>Native.DarkScroll((Control)s);
 }
 void LayoutCard() {
  pick.Location=new Point(card.Width-Ui.Px(13)-pick.Width,(card.Height-pick.Height)/2);
  int textWidth=Math.Max(Ui.Px(40),pick.Left-Ui.Px(28));
  windowTitle.Bounds=new Rectangle(Ui.Px(16),Ui.Px(10),textWidth,Ui.Px(22));
  windowDetail.Bounds=new Rectangle(Ui.Px(16),Ui.Px(33),textWidth,Ui.Px(20));
 }
 // Seite füllt den Inhaltsbereich: oben Auswahl und Richtungen, darunter zwei Listen nebeneinander.
 // Selbst angeordnete Bildlauf-Seite (Globale Richtlinien): nicht anordnen, solange die Seite noch nicht im Fenster
 // sitzt oder das Fenster minimiert ist – sonst bleibt ein zu großer Bildlaufbereich mit leerer Fläche.
 bool ReadyToArrange() {
  if(!IsHandleCreated||ClientSize.Width<Ui.Px(400))return false;
  var top=TopLevelControl as Form;
  return top==null||top.WindowState!=FormWindowState.Minimized;
 }
 void Arrange() {
  if(!ReadyToArrange())return;
  int pad=Ui.Px(24),inner=Math.Max(Ui.Px(500),ClientSize.Width-2*pad),y=Ui.Px(4);
  int h=TextRenderer.MeasureText(intro.Text,intro.Font,new Size(inner,0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+Ui.Px(4);
  intro.Bounds=new Rectangle(pad,y,inner,h);
  y+=h+Ui.Px(14);
  card.Bounds=new Rectangle(pad,y,inner,Ui.Px(64));
  y+=card.Height+Ui.Px(16);
  int x=pad;
  foreach(var button in directions){button.Location=new Point(x,y);x+=button.Width+Ui.Px(10);}
  y+=Ui.Px(36)+Ui.Px(10);
  status.Bounds=new Rectangle(pad,y+Ui.Px(4),inner,Ui.Px(32));
  y+=Ui.Px(40)+Ui.Px(12);
  int gapBetween=Ui.Px(16);
  int left=(int)((inner-gapBetween)*0.58),right=inner-gapBetween-left;
  int headH=Ui.Px(32);
  listTitle.Location=new Point(pad,y+(headH-listTitle.Height)/2);
  refresh.Location=new Point(pad+left-refresh.Width,y+(headH-refresh.Height)/2);
  recentTitle.Location=new Point(pad+left+gapBetween,y+(headH-recentTitle.Height)/2);
  y+=headH+Ui.Px(6);
  int listH=Math.Max(Ui.Px(140),ClientSize.Height-Ui.Px(20)-y);
  listCard.Bounds=new Rectangle(pad,y,left,listH);
  recentCard.Bounds=new Rectangle(pad+left+gapBetween,y,right,listH);
 }
 // Vom Hauptfenster nach dem Anzeigen aufgerufen: gleich auf den Klick warten, meist ist genau das gewünscht.
 public void Begin(){StartPick();}
 protected override void OnKeyDown(KeyEventArgs e) {
  base.OnKeyDown(e);
  if(e.KeyCode!=Keys.Escape)return;
  e.Handled=true;
  if(picking){StopPick();status.Show(L.T("Auswahl abgebrochen."),StatusKind.Info);}
  else Close();
 }
 void UpdateButtons() {
  bool ready=(target!=IntPtr.Zero||demo)&&!picking&&!working;
  foreach(var button in directions)button.Enabled=ready;
  pick.Enabled=!picking&&!working;
  windows.Enabled=!working;
 }
 void StartPick() {
  if(working)return;
  picking=true;
  status.Show(L.T("Jetzt auf das gewünschte Fenster klicken … (Esc = abbrechen)"),StatusKind.Info);
  timer.Start();
  UpdateButtons();
 }
 void StopPick(){picking=false;timer.Stop();UpdateButtons();}
 // Das angeklickte Fenster wird zum Vordergrundfenster; eigene Fenster, Desktop und Taskleiste werden übergangen.
 void CheckForeground() {
  IntPtr handle=GetForegroundWindow();
  if(handle==IntPtr.Zero)return;
  IntPtr root=GetAncestor(handle,2);
  if(root!=IntPtr.Zero)handle=root;
  uint process;
  GetWindowThreadProcessId(handle,out process);
  if(process==ownProcess||!IsWindowVisible(handle))return;
  var cls=new StringBuilder(256);
  GetClassName(handle,cls,cls.Capacity);
  if(IgnoredClasses.Contains(cls.ToString()))return;
  var title=new StringBuilder(512);
  GetWindowText(handle,title,title.Capacity);
  string processName="";
  try {using(var p=Process.GetProcessById((int)process))processName=p.ProcessName+".exe";} catch {}
  SetTarget(handle,title.ToString(),processName);
  // Das angeklickte Fenster liegt jetzt vorn: Programmfenster wieder nach vorn holen, damit die Richtungen erreichbar sind.
  var top=TopLevelControl as Form;
  if(top!=null)top.Activate();
 }
 void SetTarget(IntPtr handle,string title,string processName) {
  target=handle;
  targetName=title.Length>0?title:(processName.Length>0?processName:L.T("Fenster"));
  windowTitle.Text=targetName;
  windowDetail.Text=processName.Length>0?processName:L.T("Prozess nicht lesbar");
  StopPick();
  status.Show(L.T("Fenster gewählt – jetzt die Richtung anklicken. Mehrere Richtungen nacheinander ergänzen sich."),StatusKind.Info);
  // Auswahl in der Liste mitführen (ohne erneut auszuwählen).
  loading=true;
  int index=-1;
  for(int i=0;i<windows.Items.Count;i++)if(((WindowItem)windows.Items[i]).Handle==handle){index=i;break;}
  windows.SelectedIndex=index;
  loading=false;
 }
 void ChooseFromList() {
  if(loading)return;
  var item=windows.SelectedItem as WindowItem;
  if(item==null||item.Handle==IntPtr.Zero)return;
  if(!IsWindow(item.Handle)){status.Show(L.T("Das Fenster ist nicht mehr geöffnet – „Aktualisieren“ lädt die Liste neu."),StatusKind.Warning);return;}
  SetTarget(item.Handle,item.Title,item.Process);
 }
 void LoadWindows() {
  var items=new List<WindowItem>();
  if(MainForm.DemoMode) {
   // Screenshots: feste Demo-Liste statt der tatsächlich offenen Fenster (deren Titel privat sein können).
   items.Add(new WindowItem{Title="Downloads – Datei-Explorer",Process="explorer.exe"});
   items.Add(new WindowItem{Title="Paint",Process="mspaint.exe"});
   items.Add(new WindowItem{Title="Rechner",Process="CalculatorApp.exe"});
   items.Add(new WindowItem{Title="Unbenannt – Editor",Process="Notepad.exe"});
  } else {
   // Alle sichtbaren Fenster mit Titel (ab 2.52 auch weitere Fenster eines Programms, z.B. die Steam-Freundesliste).
   var names=new Dictionary<int,string>();
   foreach(var window in VisibleAlignment.TitledWindows()) {
    try {
     if(window.ProcessId==(int)ownProcess)continue;
     var cls=new StringBuilder(256);
     GetClassName(window.Handle,cls,cls.Capacity);
     if(IgnoredClasses.Contains(cls.ToString()))continue;
     string name;
     if(!names.TryGetValue(window.ProcessId,out name)) {
      try {using(var process=Process.GetProcessById(window.ProcessId))name=process.ProcessName+".exe";}
      catch {name="";}
      names[window.ProcessId]=name;
     }
     if(name.Length==0)continue;
     items.Add(new WindowItem{Handle=window.Handle,Title=window.Title.Trim(),Process=name});
    } catch {}
   }
   items.Sort((a,b)=>String.Compare(a.Title,b.Title,StringComparison.CurrentCultureIgnoreCase));
  }
  loading=true;
  windows.BeginUpdate();
  windows.Items.Clear();
  foreach(var item in items)windows.Items.Add(item);
  windows.EndUpdate();
  windows.SelectedIndex=-1;
  for(int i=0;i<windows.Items.Count;i++)if(target!=IntPtr.Zero&&((WindowItem)windows.Items[i]).Handle==target)windows.SelectedIndex=i;
  loading=false;
 }
 void ShowResults() {
  results.BeginUpdate();
  results.Items.Clear();
  foreach(var r in recent)results.Items.Add(r);
  results.EndUpdate();
  recentEmpty.Visible=recent.Count==0;
  resultsHost.Visible=recent.Count>0;
 }
 void AddResult(string text,bool failed) {
  recent.Insert(0,new Result{Time=DateTime.Now,Title=targetName,Text=text,Failed=failed});
  if(recent.Count>30)recent.RemoveAt(recent.Count-1);
  ShowResults();
 }
 // Zwei Zeilen wie in "Programm hinzufügen": Titel fett, darunter grau der Prozess bzw. das Ergebnis.
 void DrawRow(DrawItemEventArgs e,ListBox box,string title,string detail,string right,Color detailColor) {
  var g=e.Graphics;
  using(var back=new SolidBrush(Ui.Surface)) g.FillRectangle(back,e.Bounds);
  bool selected=box.SelectionMode!=SelectionMode.None&&(e.State&DrawItemState.Selected)==DrawItemState.Selected;
  g.SmoothingMode=SmoothingMode.AntiAlias;
  var r=Rectangle.Inflate(e.Bounds,-Ui.Px(2),-Ui.Px(2));
  if(selected) {
   using(var path=Ui.Round(r,Ui.Px(4)))
   using(var brush=new SolidBrush(Ui.Blend(Ui.Surface,Ui.Accent,0.16f))) g.FillPath(brush,path);
   using(var path=Ui.Round(new Rectangle(r.X+Ui.Px(2),r.Y+r.Height/2-Ui.Px(8),Ui.Px(3),Ui.Px(16)),Ui.Px(1)))
   using(var brush=new SolidBrush(Ui.Accent)) g.FillPath(brush,path);
  }
  var flags=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.Left|TextFormatFlags.NoPadding;
  int x=r.X+Ui.Px(14),width=r.Width-Ui.Px(24);
  int rightWidth=0;
  if(right!=null) {
   rightWidth=TextRenderer.MeasureText(right,Ui.SmallFont,Size.Empty,flags).Width+Ui.Px(8);
   TextRenderer.DrawText(g,right,Ui.SmallFont,new Rectangle(r.Right-Ui.Px(10)-rightWidth,r.Y+Ui.Px(5),rightWidth,Ui.Px(20)),Ui.Muted,flags|TextFormatFlags.Right);
  }
  TextRenderer.DrawText(g,title,Ui.UiSemibold,new Rectangle(x,r.Y+Ui.Px(4),width-rightWidth,Ui.Px(20)),Ui.TextColor,flags);
  TextRenderer.DrawText(g,detail,Ui.SmallFont,new Rectangle(x,r.Y+Ui.Px(22),width,Ui.Px(18)),detailColor,flags);
 }
 void DrawWindow(object sender,DrawItemEventArgs e) {
  if(e.Index<0||e.Index>=windows.Items.Count){using(var back=new SolidBrush(Ui.Surface))e.Graphics.FillRectangle(back,e.Bounds);return;}
  var item=(WindowItem)windows.Items[e.Index];
  DrawRow(e,windows,item.Title,item.Process,null,Ui.Muted);
 }
 void DrawResult(object sender,DrawItemEventArgs e) {
  if(e.Index<0||e.Index>=results.Items.Count){using(var back=new SolidBrush(Ui.Surface))e.Graphics.FillRectangle(back,e.Bounds);return;}
  var item=(Result)results.Items[e.Index];
  DrawRow(e,results,item.Title,item.Text,item.Time.ToString("HH:mm"),item.Failed?Ui.ErrorColor:Ui.Muted);
 }
 // Screenshots: Beispielwerte statt echter Fenster (nichts wird verschoben).
 internal void DemoFill() {
  demo=true;
  targetName="Unbenannt – Editor";
  windowTitle.Text=targetName;windowDetail.Text="Notepad.exe";
  windows.SelectedIndex=windows.Items.Count-1;
  recent.Clear();
  recent.Add(new Result{Time=DateTime.Today.AddHours(22).AddMinutes(4),Title="Unbenannt – Editor",Text="Rechts: 18 px"});
  recent.Add(new Result{Time=DateTime.Today.AddHours(22).AddMinutes(3),Title="Unbenannt – Editor",Text="Unten: 18 px"});
  recent.Add(new Result{Time=DateTime.Today.AddHours(21).AddMinutes(58),Title="Rechner",Text="Waagerecht mittig"});
  status.Show(L.T("Fenster gewählt – jetzt die Richtung anklicken. Mehrere Richtungen nacheinander ergänzen sich."),StatusKind.Info);
  ShowResults();
  UpdateButtons();
 }
 async Task Apply(string mode,string name) {
  if(demo||target==IntPtr.Zero||working||picking)return;
  if(Blocked!=null&&Blocked()){status.Show(L.F("{0} wird gerade aktualisiert – nichts ausgerichtet.",AppInfo.Product),StatusKind.Warning);return;}
  if(!IsWindow(target)) {
   target=IntPtr.Zero;windowTitle.Text=L.T("Noch kein Fenster gewählt");windowDetail.Text=L.T("Das Fenster ist nicht mehr geöffnet");
   status.Show(L.T("Bitte erneut „Fenster anklicken“ oder ein Fenster in der Liste wählen."),StatusKind.Warning);UpdateButtons();LoadWindows();return;
  }
  working=true;UpdateButtons();
  IntPtr handle=target;int pixels=gap();
  status.Show(name+" …",StatusKind.Info);
  try {
   Msg result=await Task.Run(()=>VisibleAlignment.AlignHandle(handle,pixels,mode));
   status.Show(result.Ui,StatusKind.Success);
   AddResult(result.Ui,false);
   log(L.Both("Einmalig ausrichten – {0}: {1}",targetName,result));
  } catch(Exception ex) {
   // Programm mit Administratorrechten: kurzer Hinweis, der ganze Text steht im Tooltip und im Protokoll (ab 2.98)
   string text=VisibleAlignment.NeedsAdmin(ex)?L.T("Nicht ausgerichtet – Fensterpositionen als Administrator starten"):ex.Message;
   if(text!=ex.Message)status.SetDetail(text,ex.Message);
   status.Show(text,StatusKind.Error);
   AddResult(text,true);
   log(L.Both("Einmalig ausrichten – {0}: {1}",targetName,ex));
  } finally {working=false;UpdateButtons();}
 }
}

// Einstellungsseite "Kanten je Programm" (im Hauptfenster eingebettet): je Programm die Kanten festlegen,
// an denen ausgerichtet wird. Übernommen wird erst mit "Speichern"; "Abbrechen" oder ein Wechsel über die Navigation verwirft.
public class AlignRulesForm:FixedSizeForm {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wParam,string lParam);
 static readonly string[] Directions={"top","bottom","left","right","hcenter","vcenter"};
 static string[] Titles{get{return new[]{L.T("Oben"),L.T("Unten"),L.T("Links"),L.T("Rechts"),L.T("↔ Mitte"),L.T("↕ Mitte")};}}
 // Nur Oben/Unten/Links/Rechts haben einen eigenen Abstand; bei Mitte wird gleich verteilt.
 const int EdgeCount=4;
 readonly List<Entry> programs;
 readonly Dictionary<string,CheckCell[]> cells=new Dictionary<string,CheckCell[]>(StringComparer.OrdinalIgnoreCase);
 readonly Dictionary<string,TextBox[]> boxes=new Dictionary<string,TextBox[]>(StringComparer.OrdinalIgnoreCase);
 // Nachbarprogramm je Kante (null = Bildschirmrand) und die Beschriftung darunter.
 readonly Dictionary<string,string[]> refs=new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase);
 readonly Dictionary<string,Label[]> refLabels=new Dictionary<string,Label[]>(StringComparer.OrdinalIgnoreCase);
 readonly ContextMenuStrip refMenu=new ContextMenuStrip();
 readonly StatusLine status;
 // Speichern (Globale Richtlinien, Einstellungsseiten): liefert eine Fehlermeldung oder null; bei Fehler bleibt der Dialog offen.
 public Func<string> Save;
 public Dictionary<string,HashSet<string>> Rules;
 public Dictionary<string,Dictionary<string,int>> Gaps;
 public Dictionary<string,Dictionary<string,string>> Refs;
 // Seitenaufbau: Spalten und Knöpfe passen sich an die Breite an (Arrange), die Tabelle an die Höhe.
 readonly Label description;
 readonly Card card;
 readonly Panel rows;
 readonly CardHead header;
 bool headHover;
 readonly ModernButton standard,ok,cancel;
 readonly List<Action> placers=new List<Action>();
 readonly int head,rowH;
 readonly ToolTip tips=new ModernToolTip();
 // Zustand beim Öffnen: Vergleich zeigt, ob es ungespeicherte Änderungen gibt (Rückfrage beim Verlassen).
 string initialState;
 // Hinweis auf gegenseitige Nachbarbezüge (steht in der Statuszeile, solange nichts anderes dort steht).
 string cycleNote="";
 int[] colW=new int[6],colLeft=new int[6];
 int colX,measureW,tableWidth;
 // Anzeigeplatz je Programm (Index in programs → Zeile) und Sortierung; die Sortierung gilt bis zum Programmende.
 int[] slot;
 // Sortierung: 0 = wie die Programmliste (mit Gruppen), 1 = Name A–Z, 2 = Name Z–A. Ab 2.83 beim Öffnen immer 0.
 int sortMode;
 readonly List<Panel> rowPanels=new List<Panel>();
 // Gruppen wie in der Programmliste (ab 2.83): dieselben Gruppen (Entry.Group) und dieselbe Reihenfolge, keine eigene
 // Pflege. Zugeklappt ist, was in der Programmliste zugeklappt ist; Auf- und Zuklappen hier gilt auch dort
 // (CollapseChanged). Nur ohne Sortierung; bei A–Z bzw. Z–A eine flache Liste.
 readonly HashSet<string> collapsed;
 public Action<string,bool> CollapseChanged;
 readonly List<string> groupNames=new List<string>();
 readonly Dictionary<string,int> groupTop=new Dictionary<string,int>(StringComparer.CurrentCultureIgnoreCase);
 int[] rowTop;
 bool[] rowShown;
 // Zeile steht direkt unter einer Gruppenzeile: Trennlinie dann über die volle Breite (ab 2.88).
 bool[] afterGroup;
 readonly int groupH;
 string GroupOf(int k){return String.IsNullOrEmpty(programs[k].Group)?"":programs[k].Group;}
 bool Grouped(int k){return sortMode==0&&GroupOf(k).Length>0;}
 void ToggleGroup(string group) {
  bool close=!collapsed.Contains(group);
  if(close)collapsed.Add(group);else collapsed.Remove(group);
  if(CollapseChanged!=null)CollapseChanged(group,close);
  ApplySort();Arrange();
 }
 // Gruppenzeile wie in der Programmliste: Name, Anzahl, Pfeil rechts; Klick klappt auf oder zu.
 sealed class GroupLine:Panel {
  readonly AlignRulesForm owner;
  public readonly string Group;
  readonly int count;
  bool hover;
  public GroupLine(AlignRulesForm owner,string group,int count) {
   this.owner=owner;Group=group;this.count=count;
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
   BackColor=Ui.Surface;Cursor=Cursors.Hand;
  }
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
  protected override void OnMouseClick(MouseEventArgs e){base.OnMouseClick(e);if(e.Button==MouseButtons.Left)owner.ToggleGroup(Group);}
  protected override void OnPaint(PaintEventArgs e) {
   var g=e.Graphics;
   // Getönt wie in der Programmliste (ab 2.85, Regel „Listen in Karten“ vom 10.12.2026).
   g.Clear(ProgramList.GroupTint);
   g.SmoothingMode=SmoothingMode.AntiAlias;
   int h=Height;
   if(hover)
    using(var path=Ui.Round(new Rectangle(Ui.Px(2),Ui.Px(2),Width-Ui.Px(4),h-Ui.Px(4)),Ui.Px(4)))
    using(var brush=new SolidBrush(Ui.Blend(ProgramList.GroupTint,Ui.Border,0.35f))) g.FillPath(brush,path);
   g.SmoothingMode=SmoothingMode.None;
   // Trennlinie über der Gruppe über die volle Breite, nicht an der ersten Zeile der Tabelle
   if(Top-owner.rows.AutoScrollPosition.Y>0)
    using(var pen=new Pen(Ui.Border)) g.DrawLine(pen,0,0,Width,0);
   bool closed=owner.collapsed.Contains(Group);
   var flags=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.Left;
   int x=Ui.Px(16);
   int nameWidth=Math.Min(Width-Ui.Px(140),TextRenderer.MeasureText(g,Group,Ui.UiSemibold,Size.Empty,flags).Width);
   TextRenderer.DrawText(g,Group,Ui.UiSemibold,new Rectangle(x,0,Math.Max(0,nameWidth),h),Ui.TextColor,flags|TextFormatFlags.EndEllipsis);
   int infoX=x+nameWidth+Ui.Px(12);
   if(infoX<Width-Ui.Px(100))
    TextRenderer.DrawText(g,L.F(count==1?"{0} Programm":"{0} Programme",count),Ui.SmallFont,new Rectangle(infoX,0,Width-Ui.Px(52)-infoX,h),Ui.Muted,flags);
   if(Ui.IconFont!=null)
    using(var chevron=new Font(Ui.IconFont.FontFamily,8f))
     TextRenderer.DrawText(g,closed?"\uE76C":"\uE70D",chevron,new Rectangle(Width-Ui.Px(40),0,Ui.Px(24),h),Ui.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
  }
 }
 readonly Label programHead;
 // Haken in der Zelle mittig: Zelle 36 breit, Haken 18 – der Haken beginnt 9 hinter dem Spaltenanfang.
 static int CheckCellWidth{get{return Ui.Px(36);}}
 static int CheckInset{get{return (Ui.Px(36)-Ui.Px(18))/2;}}
 // Luft unter dem Kopf bzw. unter der letzten Zeile in Gruppenfarbe, wenn dort eine Gruppenzeile angrenzt (ab 2.85).
 Panel headGap;
 void UpdateTints() {
  if(headGap==null)return;
  Color top=Ui.Surface,bottom=Ui.Surface;
  int lastBottom=-1;bool lastGroup=false;
  foreach(Control c in rows.Controls) {
   if(!c.Visible)continue;
   if(c is GroupLine&&c.Top==0)top=ProgramList.GroupTint;
   if(c.Bottom>lastBottom){lastBottom=c.Bottom;lastGroup=c is GroupLine;}
  }
  if(lastGroup&&Math.Abs(lastBottom-rows.ClientSize.Height)<=1)bottom=ProgramList.GroupTint;
  if(headGap.BackColor!=top)headGap.BackColor=top;
  card.FootColor=bottom;
 }
 void ApplySort() {
  var order=Enumerable.Range(0,programs.Count).ToList();
  if(sortMode==1)order=order.OrderBy(k=>programs[k].Name,StringComparer.CurrentCultureIgnoreCase).ToList();
  else if(sortMode==2)order=order.OrderByDescending(k=>programs[k].Name,StringComparer.CurrentCultureIgnoreCase).ToList();
  // Lage jeder Zeile: ohne Sortierung erst die Programme ohne Gruppe, dann je Gruppe Kopfzeile und (aufgeklappt)
  // ihre Programme – wie ProgramList.Rebuild; sonst eine flache Liste.
  groupTop.Clear();
  for(int k=0;k<programs.Count;k++)rowShown[k]=false;
  int y=0,tab=0;bool underGroup=false;
  Action<int> place=k=>{rowTop[k]=y;rowShown[k]=true;afterGroup[k]=underGroup;underGroup=false;slot[k]=tab++;y+=rowH;};
  if(sortMode==0) {
   foreach(int k in order)if(GroupOf(k).Length==0)place(k);
   foreach(string group in groupNames) {
    groupTop[group]=y;y+=groupH;tab++;underGroup=true;
    if(collapsed.Contains(group))continue;
    foreach(int k in order)if(String.Equals(GroupOf(k),group,StringComparison.CurrentCultureIgnoreCase))place(k);
   }
  }
  else foreach(int k in order)place(k);
  programHead.Invalidate();
 }
 // Spaltenkopf „Programm“ (ab 2.82 nach „Listen in Karten“): aktive Sortierung dunkel mit Pfeil aus Segoe Fluent Icons
 // (E70E A–Z, E70D Z–A), ohne Sortierung grau; beim Darüberfahren hinterlegt und mit grauem Pfeil als Hinweis.
 void DrawProgramHead(object sender,PaintEventArgs e) {
  var g=e.Graphics;
  g.Clear(CardHead.Fill);
  g.SmoothingMode=SmoothingMode.AntiAlias;
  bool active=sortMode!=0;
  string text=L.T("Programm");
  var flags=TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
  int tx=Ui.Px(6),tw=TextRenderer.MeasureText(g,text,Ui.SmallFont,Size.Empty,flags).Width;
  int gap=Ui.Px(5),gw=Ui.Px(12),ph=Ui.Px(24),h=programHead.Height;
  if(headHover)
   using(var path=Ui.Round(new Rectangle(0,(h-ph)/2,Math.Min(programHead.Width-1,tw+gap+gw+Ui.Px(12)),ph),Ui.Px(4)))
   using(var brush=new SolidBrush(Ui.SurfaceHover)) g.FillPath(brush,path);
  TextRenderer.DrawText(g,text,Ui.SmallFont,new Rectangle(tx,0,Math.Max(0,programHead.Width-tx),h),active?Ui.TextColor:Ui.Muted,flags|TextFormatFlags.EndEllipsis);
  if((active||headHover)&&Ui.IconFont!=null)
   using(var glyph=new Font(Ui.IconFont.FontFamily,7f))
    TextRenderer.DrawText(g,sortMode==2?"\uE70D":"\uE70E",glyph,new Rectangle(tx+tw+gap,0,gw,h),active?Ui.TextColor:Ui.Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
 }
 public AlignRulesForm(Icon icon,IEnumerable<Entry> list,IEnumerable<string> collapsedGroups,Dictionary<string,HashSet<string>> current,Dictionary<string,Dictionary<string,int>> currentGaps,Dictionary<string,Dictionary<string,string>> currentRefs,int globalGap) {
  programs=new List<Entry>(list);
  // Eigene Kopie: die Programmliste übernimmt Änderungen über CollapseChanged (ProgramList.SetCollapsed).
  collapsed=new HashSet<string>(collapsedGroups,StringComparer.CurrentCultureIgnoreCase);
  for(int k=0;k<programs.Count;k++) {
   string group=GroupOf(k);
   if(group.Length>0&&!groupNames.Contains(group,StringComparer.CurrentCultureIgnoreCase))groupNames.Add(group);
  }
  rowTop=new int[programs.Count];rowShown=new bool[programs.Count];afterGroup=new bool[programs.Count];
  // Gruppenzeilen 44 wie in der Programmliste (Regel vom 10.12.2026); die Programmzeilen bleiben fest 50, weil jede
  // Zelle zwei Zeilen hat (Haken mit Abstand, darunter der Bezug) – begründete Ausnahme, entschieden 10.12.2026.
  groupH=Ui.Px(44);
  Refs=new Dictionary<string,Dictionary<string,string>>(StringComparer.OrdinalIgnoreCase);
  refMenu.Opened+=(s,e)=>MenuStyle.RoundCorners(refMenu);
  Rules=new Dictionary<string,HashSet<string>>(StringComparer.OrdinalIgnoreCase);
  Gaps=new Dictionary<string,Dictionary<string,int>>(StringComparer.OrdinalIgnoreCase);
  Text=L.T("Kanten je Programm");
  StartPosition=FormStartPosition.CenterParent;AutoScaleMode=AutoScaleMode.None;
  Font=Ui.UiFont;BackColor=Ui.Bg;ForeColor=Ui.TextColor;Icon=icon;
  int w=Ui.Px(944),pad=Ui.Px(24),inner=w-2*pad;
  // Ab 2.52 flacher (vorher 64): Zeile 28 hoch, Bezug ("am Rand") direkt darunter.
  // Ab 2.82 Spaltenkopf 34 hoch (Regel „Listen in Karten“), darunter und unter der letzten Zeile je 4 Luft.
  head=CardHead.HeadHeight;rowH=Ui.Px(50);
  description=new Label{Text=L.F("Angehakte Kanten werden ausgerichtet, nicht angehakte bleiben, wie sie sind. Neben dem Haken steht der Abstand in px: leer = allgemeiner Abstand ({0} px), sonst gilt die Zahl nur für dieses Programm. Darunter steht, wovon der Abstand gilt: vom Bildschirmrand oder von einem Nachbarprogramm (anklicken zum Ändern). „Messen“ übernimmt die aktuellen Abstände des offenen Fensters für die angehakten Kanten.\r\n„Automatisch“ richtet alle angehakten Kanten zusammen aus (Oben + Unten = volle Höhe, Links + Rechts = volle Breite). Die Vorgabe steht in der Programmliste; selbst hinzugefügte Programme haben keine.",globalGap),Font=Ui.SmallFont,ForeColor=Ui.Muted,BackColor=Ui.Bg,Tag="muted"};
  Controls.Add(description);
  // Höchstens 10 Zeilen, auf kleinen Bildschirmen weniger (darüber wird in der Tabelle gescrollt).
  int fitRows=(Screen.PrimaryScreen.WorkingArea.Height-Ui.Px(540))/rowH;
  int visibleRows=Math.Max(3,Math.Min(programs.Count,Math.Min(10,fitRows)));
  card=new Card{Bounds=new Rectangle(pad,0,inner,head+visibleRows*rowH+2*CardHead.Gap+2),Padding=new Padding(1,1,1,1+CardHead.Gap)};
  header=new CardHead{Dock=DockStyle.Top};
  // Sortieren (ab 2.52): Klick auf "Programm" wechselt Name A–Z, Name Z–A und die Reihenfolge der Programmliste.
  programHead=new Label{Font=Ui.SmallFont,ForeColor=Ui.Muted,BackColor=CardHead.Fill,Cursor=Cursors.Hand,UseMnemonic=false};
  programHead.Paint+=DrawProgramHead;
  programHead.MouseEnter+=(s,e)=>{headHover=true;programHead.Invalidate();};
  programHead.MouseLeave+=(s,e)=>{headHover=false;programHead.Invalidate();};
  programHead.Click+=(s,e)=>{sortMode=(sortMode+1)%3;ApplySort();Arrange();};
  tips.SetToolTip(programHead,L.T("Klicken zum Sortieren: Name A–Z, Name Z–A, wie die Programmliste (mit Gruppen)"));
  header.Controls.Add(programHead);
  slot=new int[programs.Count];
  ApplySort();
  // Text bei 16 wie die Namen darunter; die Hervorhebung beginnt 6 davor.
  placers.Add(()=>programHead.Bounds=new Rectangle(Ui.Px(10),0,colX-Ui.Px(10),head-1));
  for(int i=0;i<Titles.Length;i++) {
   int index=i;
   // Ab 2.85 (Regel vom 10.12.2026): Titel linksbündig genau dort, wo der Haken der Spalte beginnt; ohne Innenabstand
   // gezeichnet, damit er nicht vom Inhalt abweicht.
   var title=new Label{Text="",Font=Ui.SmallFont,ForeColor=Ui.Muted,BackColor=CardHead.Fill,Tag="muted",UseMnemonic=false};
   string titleText=Titles[i];
   title.Paint+=(s,e)=>TextRenderer.DrawText(e.Graphics,titleText,Ui.SmallFont,((Label)s).ClientRectangle,Ui.Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis);
   header.Controls.Add(title);
   placers.Add(()=>title.Bounds=new Rectangle(colLeft[index]+CheckInset,0,colW[index]-CheckInset,head-1));
  }
  rows=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Ui.Surface};
  rows.HandleCreated+=(s,e)=>Native.DarkScroll(rows);
  for(int r=0;r<programs.Count;r++) {
   var entry=programs[r];
   // Jede Zeile in einem eigenen Feld, damit sie sich beim Sortieren als Ganzes verschieben lässt.
   var rowPanel=new Panel{BackColor=Ui.Surface};
   rows.Controls.Add(rowPanel);rowPanels.Add(rowPanel);
   int rowIndex=r;
   // Feine Trennlinie oben an jeder Zeile, 12 eingerückt (ab 2.85, Regel vom 10.12.2026), direkt unter einer Gruppe
   // über die volle Breite (ab 2.88, wie Wake on LAN); nicht an der ersten Zeile.
   rowPanel.Paint+=(s,e)=>{
    if(rowTop[rowIndex]<=0)return;
    int inset=afterGroup[rowIndex]?0:Ui.Px(12);
    using(var pen=new Pen(Ui.Border)) e.Graphics.DrawLine(pen,inset,0,rowPanel.Width-inset,0);
   };
   // Zeilen zugeklappter Gruppen ausgeblendet und nach oben gelegt, damit sie den Bildlaufbereich nicht vergrößern.
   placers.Add(()=>{rowPanel.Visible=rowShown[rowIndex];rowPanel.Bounds=new Rectangle(0,rowShown[rowIndex]?rowTop[rowIndex]:0,tableWidth,rowH);rowPanel.TabIndex=slot[rowIndex];rowPanel.Invalidate();});
   int top=0;
   int lineTop=top+Ui.Px(4),lineH=Ui.Px(28);
   var name=new Label{Text=entry.Name,Font=Ui.UiSemibold,ForeColor=Ui.TextColor,BackColor=Ui.Surface,AutoEllipsis=true,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft};
   rowPanel.Controls.Add(name);
   // Programme einer Gruppe etwas eingerückt (wie in der Programmliste).
   placers.Add(()=>{int indent=Grouped(rowIndex)?Ui.Px(24):0;name.Bounds=new Rectangle(Ui.Px(16)+indent,lineTop,Math.Max(0,colX-Ui.Px(20)-indent),lineH);});
   var row=new CheckCell[Directions.Length];
   var fields=new TextBox[EdgeCount];
   var labels=new Label[EdgeCount];
   var chosen=new string[EdgeCount];
   Dictionary<string,string> entryRefs;
   if(!currentRefs.TryGetValue(entry.Id,out entryRefs))entryRefs=new Dictionary<string,string>();
   HashSet<string> allowed;
   if(!current.TryGetValue(entry.Id,out allowed))allowed=MainForm.DefaultEdgesFor(entry);
   Dictionary<string,int> gaps;
   if(!currentGaps.TryGetValue(entry.Id,out gaps))gaps=new Dictionary<string,int>();
   for(int i=0;i<Directions.Length;i++) {
    bool edge=i<EdgeCount;
    int index=i;
    var cell=new CheckCell{Checked=allowed.Contains(Directions[i])};
    row[i]=cell;
    rowPanel.Controls.Add(cell);
    // Ab 2.85 auch die Mitte-Spalten linksbündig wie die Kanten (Titel darüber an derselben Stelle).
    placers.Add(()=>cell.Bounds=new Rectangle(colLeft[index],lineTop,CheckCellWidth,lineH));
    if(!edge)continue;
    // Abstandsfeld erscheint nur bei angehakter Kante.
    var field=new Card{Size=new Size(Ui.Px(58),Ui.Px(26)),Padding=new Padding(Ui.Px(6),Ui.Px(4),Ui.Px(6),0)};
    placers.Add(()=>field.Location=new Point(colLeft[index]+Ui.Px(38),lineTop+(lineH-Ui.Px(26))/2));
    var box=new TextBox{Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,TextAlign=HorizontalAlignment.Center,MaxLength=4,Font=Ui.UiFont,BackColor=Ui.Surface,ForeColor=Ui.TextColor};
    if(gaps.ContainsKey(Directions[i]))box.Text=gaps[Directions[i]].ToString();
    string cue=globalGap.ToString();
    box.HandleCreated+=(s,e)=>SendMessage(((TextBox)s).Handle,0x1501,new IntPtr(1),cue);
    box.KeyPress+=(s,e)=>{if(!Char.IsDigit(e.KeyChar)&&!Char.IsControl(e.KeyChar))e.Handled=true;};
    field.Controls.Add(box);
    // Bezug unter dem Feld: "am Rand" oder "an <Programm>"; Klick öffnet die Auswahl.
    string refId;
    if(entryRefs.TryGetValue(Directions[i],out refId)&&programs.Any(x=>String.Equals(x.Id,refId,StringComparison.OrdinalIgnoreCase)&&x.Id!=entry.Id))chosen[i]=refId;
    var refLabel=new Label{Font=Ui.SmallFont,ForeColor=Ui.Accent,BackColor=Ui.Surface,Tag="accent",AutoEllipsis=true,UseMnemonic=false,Cursor=Cursors.Hand,TextAlign=ContentAlignment.MiddleLeft};
    placers.Add(()=>refLabel.Bounds=new Rectangle(colLeft[index]+Ui.Px(4),lineTop+lineH,colW[index]-Ui.Px(8),Ui.Px(17)));
    var owner=entry;
    refLabel.Click+=(s,e)=>ShowRefMenu(owner,index,(Label)s);
    field.Visible=refLabel.Visible=cell.Checked;
    cell.CheckedChanged+=(s,e)=>{field.Visible=cell.Checked;refLabel.Visible=cell.Checked;UpdateCycles();};
    rowPanel.Controls.Add(field);rowPanel.Controls.Add(refLabel);
    fields[i]=box;labels[i]=refLabel;
   }
   var measure=new ModernButton(L.T("Messen"),ButtonKind.Ghost,null,ButtonSize.Row){MinWidth=0};
   measure.Margin=new Padding(0);
   placers.Add(()=>measure.Location=new Point(colX+colW.Sum()+(measureW-measure.Width)/2,lineTop+(lineH-measure.Height)/2));
   var measured=entry;
   measure.Click+=(s,e)=>Measure(measured);
   rowPanel.Controls.Add(measure);
   cells[entry.Id]=row;boxes[entry.Id]=fields;refs[entry.Id]=chosen;refLabels[entry.Id]=labels;
   for(int i=0;i<EdgeCount;i++)UpdateRefLabel(entry.Id,i);
  }
  foreach(string g in groupNames) {
   string group=g;
   var line=new GroupLine(this,group,programs.Count(x=>String.Equals(x.Group,group,StringComparison.CurrentCultureIgnoreCase)));
   tips.SetToolTip(line,L.F("Gruppe „{0}“ – Klick: ein-/ausklappen (gilt auch in der Programmliste). Gruppen ändern Sie in der Programmliste.",group));
   rows.Controls.Add(line);
   placers.Add(()=>{
    bool shown=groupTop.ContainsKey(group);
    line.Visible=shown;
    line.Bounds=new Rectangle(0,shown?groupTop[group]:0,tableWidth,groupH);
    line.Invalidate();
   });
  }
  // Schmale Bildlaufleiste wie in Windows 11 (ab 2.82, Regel „Listen in Karten“).
  SlimScroll rowsBar;
  var rowsHost=SlimScroll.Wrap(rows,out rowsBar);
  // Getönte Gruppenzeilen auch in der Spalte der Bildlaufleiste.
  rowsBar.PaintBack=(g,area)=>{
   UpdateTints();
   using(var brush=new SolidBrush(ProgramList.GroupTint))
    foreach(Control c in rows.Controls)
     if(c is GroupLine&&c.Visible)g.FillRectangle(brush,new Rectangle(area.X,c.Top,area.Width,c.Height));
  };
  rows.Paint+=(s,e)=>UpdateTints();
  headGap=new Panel{Dock=DockStyle.Top,Height=CardHead.Gap,BackColor=Ui.Surface};
  card.Controls.Add(rowsHost);card.Controls.Add(headGap);card.Controls.Add(header);rowsHost.BringToFront();
  Controls.Add(card);
  // Statuszeile zwischen "Standard" und "Abbrechen" auf Höhe der Knöpfe (ab 2.89 nach der Regel „Info- und
  // Statuszeilen“ vom 21.12.2026: einzeilig, voller Text im Tooltip; Hinweis auf gegenseitige Bezüge als Warnung,
  // Fehler rot, „Gespeichert“ und Messergebnisse verschwinden nach 5 s und machen der Meldung davor wieder Platz).
  status=new StatusLine();
  Controls.Add(status);
  standard=new ModernButton(L.T("Standard"),ButtonKind.Secondary,"\uE7A7");
  standard.Click+=(s,e)=>ResetToDefaults();
  ok=new ModernButton(L.T("Speichern"),ButtonKind.Primary,"\uE74E");
  cancel=new ModernButton(L.T("Abbrechen"),ButtonKind.Secondary,null);
  ModernButton.SameWidth(cancel,ok);
  cancel.DialogResult=DialogResult.Cancel;
  ok.Click+=(s,e)=>Accept();
  Controls.Add(standard);Controls.Add(cancel);Controls.Add(ok);
  AcceptButton=ok;CancelButton=cancel;
  // Starthöhe: Beschreibung, Tabelle, Statuszeile und Knöpfe; im Hauptfenster füllt die Seite den Inhaltsbereich.
  ClientSize=new Size(w,Ui.Px(4)+DescriptionHeight(inner)+Ui.Px(14)+card.Height+Ui.Px(16)+Ui.Px(36)+Ui.Px(20));
  Resize+=(s,e)=>Arrange();
  HandleCreated+=(s,e)=>{Arrange();PerformLayout();};
  Arrange();
  UpdateCycles();
  initialState=State();
 }
 public bool HasChanges{get{return initialState!=null&&State()!=initialState;}}
 string State() {
  var text=new StringBuilder();
  foreach(var entry in programs) {
   text.Append(entry.Id).Append(':');
   foreach(var cell in cells[entry.Id])text.Append(cell.Checked?'1':'0');
   foreach(var box in boxes[entry.Id])text.Append('|').Append(box==null?"":box.Text.Trim());
   foreach(var target in refs[entry.Id])text.Append('|').Append(target??"");
   text.Append(';');
  }
  return text.ToString();
 }
 // Gegenseitige Nachbarbezüge erkennen (z.B. Task-Manager links an TeamSpeak 3 und TeamSpeak 3 rechts an Task-Manager):
 // Das funktioniert, ist aber schwer zu durchschauen – beim Ausrichten zählt die Lage, die das andere Fenster gerade hat.
 // Bezüge innerhalb eines solchen Kreises werden orange markiert, die Statuszeile nennt die Programme.
 void UpdateCycles() {
  var graph=new Dictionary<string,HashSet<string>>(StringComparer.OrdinalIgnoreCase);
  foreach(var entry in programs) {
   var targets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   for(int i=0;i<EdgeCount;i++) {
    var neighbor=NeighborOf(refs[entry.Id][i]);
    if(neighbor!=null&&cells[entry.Id][i].Checked)targets.Add(neighbor.Id);
   }
   graph[entry.Id]=targets;
  }
  var reach=new Dictionary<string,HashSet<string>>(StringComparer.OrdinalIgnoreCase);
  foreach(var id in graph.Keys) {
   var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   var open=new Stack<string>(graph[id]);
   while(open.Count>0) {
    string next=open.Pop();
    if(!seen.Add(next))continue;
    HashSet<string> more;
    if(graph.TryGetValue(next,out more))foreach(var m in more)open.Push(m);
   }
   reach[id]=seen;
  }
  var groups=new List<List<Entry>>();
  var grouped=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var entry in programs) {
   if(grouped.Contains(entry.Id)||!reach[entry.Id].Contains(entry.Id))continue;
   var group=programs.Where(x=>reach[entry.Id].Contains(x.Id)&&reach[x.Id].Contains(entry.Id)).ToList();
   foreach(var x in group)grouped.Add(x.Id);
   groups.Add(group);
  }
  foreach(var entry in programs)
   for(int i=0;i<EdgeCount;i++) {
    var neighbor=NeighborOf(refs[entry.Id][i]);
    var owner=entry;
    bool inCycle=neighbor!=null&&cells[entry.Id][i].Checked&&groups.Any(g=>g.Contains(owner)&&g.Contains(neighbor));
    var label=refLabels[entry.Id][i];
    label.Tag=inCycle?"warning":"accent";
    label.ForeColor=inCycle?Ui.WarningColor:Ui.Accent;
   }
  string note="";
  if(groups.Count>0) {
   var parts=groups.Select(g=>NameList(g.Select(x=>"„"+x.Name+"“").ToList())).ToArray();
   bool pair=groups.All(g=>g.Count==2);
   note=L.F(pair?"{0} beziehen sich gegenseitig (orange markiert).":"{0} beziehen sich im Kreis aufeinander (orange markiert).",String.Join("; ",parts));
  }
  bool showNote=status.Kind==StatusKind.Success||status.Text.Length==0||status.Text==cycleNote;
  cycleNote=note;
  // Kurzer Text in der Zeile, die Erklärung im Tooltip (ab 2.95)
  status.SetDetail(note,L.T("Beim Ausrichten zählt dann die Lage, die das andere Fenster gerade hat."));
  if(showNote)ShowNote();
 }
 // Hinweis auf gegenseitige Bezüge (Warnung) bzw. leere Zeile, wenn es keine gibt.
 void ShowNote(){status.ShowAfter(cycleNote,StatusKind.Warning);}
 static string NameList(List<string> names) {
  if(names.Count<2)return names.Count==1?names[0]:"";
  return String.Join(", ",names.Take(names.Count-1).ToArray())+L.T(" und ")+names[names.Count-1];
 }
 int DescriptionHeight(int width) {
  return TextRenderer.MeasureText(description.Text,description.Font,new Size(width,0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+Ui.Px(4);
 }
 // Breite und Höhe verteilen: Die Spalten wachsen mit (bis 1,5-fach), der Rest geht an die Programmspalte;
 // die Tabelle nimmt die Höhe zwischen Beschreibung und Knöpfen ein und scrollt bei Bedarf.
 // Selbst angeordnete Bildlauf-Seite (Globale Richtlinien): nicht anordnen, solange die Seite noch nicht im Fenster
 // sitzt oder das Fenster minimiert ist – sonst bleibt ein zu großer Bildlaufbereich mit leerer Fläche.
 bool ReadyToArrange() {
  if(!IsHandleCreated||ClientSize.Width<Ui.Px(400))return false;
  var top=TopLevelControl as Form;
  return top==null||top.WindowState!=FormWindowState.Minimized;
 }
 void Arrange() {
  if(!ReadyToArrange())return;
  int pad=Ui.Px(24),inner=Math.Max(Ui.Px(400),ClientSize.Width-2*pad);
  int y=Ui.Px(4);
  int descriptionHeight=DescriptionHeight(inner);
  description.Bounds=new Rectangle(pad,y,inner,descriptionHeight);
  y+=descriptionHeight+Ui.Px(14);
  int buttonsTop=ClientSize.Height-Ui.Px(20)-Ui.Px(36);
  int cardHeight=Math.Max(head+rowH+2*CardHead.Gap+2,buttonsTop-Ui.Px(16)-y);
  card.Bounds=new Rectangle(pad,y,inner,cardHeight);
  buttonsTop=card.Bottom+Ui.Px(16);
  standard.Location=new Point(pad,buttonsTop);
  ok.Location=new Point(pad+inner-ok.Width,buttonsTop);
  // Globale Richtlinien, Einstellungsseiten: "Abbrechen" links, "Speichern" als Primärknopf ganz rechts, 10 Abstand.
  cancel.Location=new Point(ok.Left-Ui.Px(10)-cancel.Width,buttonsTop);
  // Statuszeile und rote Fehlerzeile teilen sich den Platz zwischen "Standard" und "Abbrechen".
  var line=new Rectangle(standard.Right+Ui.Px(16),buttonsTop,Math.Max(0,cancel.Left-Ui.Px(16)-standard.Right-Ui.Px(16)),ok.Height);
  status.Bounds=line;
  // Spalten: Grundbreiten 124 (Kanten), 70 (Mitte), 96 (Messen); Programmspalte mindestens 220.
  // Mindestbreite für den Namen (ab 2.89, Regel vom 21.12.2026): reicht der Platz nicht, werden zuerst die Spalten
  // schmaler (bis 82 %, Haken, Abstandsfeld und „Messen“ passen dann noch), erst danach der Name.
  float baseSum=4*124+2*70+96;
  int available=inner-Ui.Px(14)-Ui.Px(220);
  float factor=Math.Max(0.82f,Math.Min(1.5f,available/(baseSum*Ui.S)));
  for(int i=0;i<colW.Length;i++)colW[i]=(int)Math.Round((i<EdgeCount?124:70)*factor*Ui.S);
  measureW=(int)Math.Round(96*factor*Ui.S);
  // Platz für die schmale Bildlaufleiste der Tabelle freihalten (ab 2.82 eigene Leiste, die von Windows liegt außerhalb).
  tableWidth=inner-2-SlimScroll.BarWidth;
  colX=tableWidth-Ui.Px(12)-colW.Sum()-measureW;
  for(int i=0,x=colX;i<colW.Length;x+=colW[i],i++)colLeft[i]=x;
  // In einer gescrollten Tabelle gelten Positionen relativ zur Ansicht: erst nach oben, dann zurück.
  int scroll=-rows.AutoScrollPosition.Y;
  rows.AutoScrollPosition=new Point(0,0);
  rows.SuspendLayout();header.SuspendLayout();
  foreach(var place in placers)place();
  header.ResumeLayout();rows.ResumeLayout();
  rows.AutoScrollPosition=new Point(0,scroll);
 }
 Entry NeighborOf(string id){return id==null?null:programs.FirstOrDefault(x=>String.Equals(x.Id,id,StringComparison.OrdinalIgnoreCase));}
 void UpdateRefLabel(string id,int index) {
  var neighbor=NeighborOf(refs[id][index]);
  refLabels[id][index].Text=neighbor==null?L.T("am Rand ▾"):L.F("an {0} ▾",neighbor.Name);
 }
 // Auswahl, wovon der Abstand gilt: Bildschirmrand oder ein anderes Programm der Liste.
 void ShowRefMenu(Entry entry,int index,Label anchor) {
  MenuStyle.Prepare(refMenu);
  refMenu.Items.Add(MenuStyle.TopSpacer());
  string current=refs[entry.Id][index];
  refMenu.Items.Add(MenuStyle.Choice(L.T("Bildschirmrand"),current==null,(s,a)=>{refs[entry.Id][index]=null;UpdateRefLabel(entry.Id,index);UpdateCycles();}));
  refMenu.Items.Add(new ToolStripSeparator());
  string side=Directions[index]=="left"?"rechts neben {0}":Directions[index]=="right"?"links neben {0}":Directions[index]=="top"?"unter {0}":"über {0}";
  foreach(var other in programs) {
   if(other.Id==entry.Id)continue;
   var target=other;
   bool isCurrent=String.Equals(current,other.Id,StringComparison.OrdinalIgnoreCase);
   refMenu.Items.Add(MenuStyle.Choice(L.F(side,other.Name),isCurrent,(s,a)=>{refs[entry.Id][index]=target.Id;UpdateRefLabel(entry.Id,index);UpdateCycles();}));
  }
  refMenu.Items.Add(MenuStyle.BottomSpacer());
  MenuStyle.ShowOnScreen(refMenu,anchor,new Point(0,anchor.Height),ToolStripDropDownDirection.BelowRight);
 }
 // Aktuelle Abstände des offenen Fensters in die Felder der angehakten Kanten übernehmen.
 void Measure(Entry entry) {
  var row=cells[entry.Id];var fields=boxes[entry.Id];var chosen=refs[entry.Id];
  Dictionary<string,int> m;
  Rectangle own;
  try {m=VisibleAlignment.MeasureGaps(entry);}
  catch(Exception ex){status.Show(ex.Message,StatusKind.Error);return;}
  VisibleAlignment.TryVisibleRect(entry,out own);
  var taken=new List<string>();
  for(int i=0;i<EdgeCount;i++) {
   if(!row[i].Checked)continue;
   int measured=m[Directions[i]];
   string suffix="";
   Entry neighbor=NeighborOf(chosen[i]);
   if(neighbor!=null) {
    // Abstand zur gegenüberliegenden Kante des Nachbarprogramms.
    Rectangle r;
    if(!VisibleAlignment.TryVisibleRect(neighbor,out r)){taken.Add(L.F("{0}: {1} ist nicht offen",Titles[i],neighbor.Name));continue;}
    measured=Directions[i]=="left"?own.Left-r.Right:Directions[i]=="right"?r.Left-own.Right:Directions[i]=="top"?own.Top-r.Bottom:r.Top-own.Bottom;
    suffix=L.F(" bis {0}",neighbor.Name);
    if(measured<0)suffix+=L.T(" (überlappt, 0 gesetzt)");
   }
   int value=Math.Max(0,Math.Min(MainForm.MaxEdgeGap,measured));
   fields[i].Text=value.ToString();
   taken.Add(Titles[i]+" "+value+" px"+suffix);
  }
  string all=L.F("oben {0}, unten {1}, links {2}, rechts {3} px",m["top"],m["bottom"],m["left"],m["right"]);
  if(taken.Count>0)status.Show(L.F("{0} gemessen ({1} zum Rand) – übernommen: {2}.",entry.Name,all,String.Join(", ",taken.ToArray())),StatusKind.Success);
  else status.Show(L.F("{0} gemessen ({1}). Keine Kante angehakt – zuerst die Kanten anhaken, die übernommen werden sollen.",entry.Name,all),StatusKind.Info);
 }
 void ResetToDefaults() {
  foreach(var entry in programs) {
   var allowed=MainForm.DefaultEdgesFor(entry);
   var row=cells[entry.Id];
   for(int i=0;i<Directions.Length;i++)row[i].Checked=allowed.Contains(Directions[i]);
   foreach(var box in boxes[entry.Id])box.Text="";
   for(int i=0;i<EdgeCount;i++){refs[entry.Id][i]=null;UpdateRefLabel(entry.Id,i);}
  }
  status.Clear();
  UpdateCycles();
  status.Show(L.T("Vorgaben wiederhergestellt (erst mit „Speichern“ übernommen)."),StatusKind.Info);
 }
 void Accept() {
  if(status.Kind==StatusKind.Error)ShowNote();
  var rules=new Dictionary<string,HashSet<string>>(StringComparer.OrdinalIgnoreCase);
  var allGaps=new Dictionary<string,Dictionary<string,int>>(StringComparer.OrdinalIgnoreCase);
  var allRefs=new Dictionary<string,Dictionary<string,string>>(StringComparer.OrdinalIgnoreCase);
  foreach(var entry in programs) {
   var set=new HashSet<string>();
   var gaps=new Dictionary<string,int>();
   var row=cells[entry.Id];var fields=boxes[entry.Id];
   for(int i=0;i<Directions.Length;i++) {
    if(!row[i].Checked)continue;
    set.Add(Directions[i]);
    if(i>=EdgeCount)continue;
    string text=fields[i].Text.Trim();
    if(text.Length==0)continue;
    int value;
    // Erst alles prüfen, dann speichern.
    if(!Int32.TryParse(text,out value)||value<0||value>MainForm.MaxEdgeGap) {
     status.Show(L.F("{0}, {1}: Abstand 0 bis {2} px",entry.Name,Titles[i],MainForm.MaxEdgeGap),StatusKind.Error);
     fields[i].Focus();fields[i].SelectAll();
     return;
    }
    gaps[Directions[i]]=value;
   }
   var entryRefs=new Dictionary<string,string>();
   for(int i=0;i<EdgeCount;i++)if(row[i].Checked&&refs[entry.Id][i]!=null)entryRefs[Directions[i]]=refs[entry.Id][i];
   rules[entry.Id]=set;allGaps[entry.Id]=gaps;allRefs[entry.Id]=entryRefs;
  }
  Rules=rules;Gaps=allGaps;Refs=allRefs;
  if(Save==null){DialogResult=DialogResult.OK;Close();return;}
  string message=Save();
  if(message!=null){status.Show(message,StatusKind.Error);return;}
  // Globale Richtlinien, Einstellungsseiten: Speichern schließt die Seite nicht, sondern zeigt eine kurze grüne Meldung
  // (verschwindet nach 5 s, danach wieder der Hinweis auf gegenseitige Bezüge).
  initialState=State();
  status.Show(SavedText,StatusKind.Success);
 }
 static string SavedText{get{return L.T("Gespeichert – gilt ab jetzt für „Wiederherstellen“ und das Ausrichten.");}}
}
// Einzelnes Häkchen (wie in der Programmliste), anklickbar und per Leertaste umschaltbar.
// Vorschau beim Import (Globale Richtlinien, Sicherung wiederherstellen; ab 2.67): alle Programme der Datei mit
// vollständigem Startbefehl (Programmdatei und Parameter) und Schreibziel (Positionsdatei mit Feldern bzw.
// Registry-Schlüssel mit Wertnamen). Programme mit Netzwerkpfad/indirektem Ziel und Sonderfälle werden nur mit dem
// eigenen Schalter übernommen (Standard aus). Ab 2.68 gelten Startbefehl und Schreibziel eines Eintrags nur, wenn
// sie schon so auf diesem PC stehen oder der Eintrag hier angehakt (freigegeben) ist; Vorauswahl ist „Abbrechen“.
public class ImportPreviewForm:FixedSizeForm {
 readonly ListBox items=new ListBox();
 readonly CheckCell network=new CheckCell(),special=new CheckCell();
 readonly ModernToolTip tips=new ModernToolTip();
 int tipIndex=-1;
 public bool Network{get{return network.Checked;}}
 public bool Special{get{return special.Checked;}}
 // Freigaben je Datensatz (ImportItem.Key: Id und alle Aktionsfelder)
 public List<string> ApprovedIds{get{return items.Items.Cast<ImportItem>().Where(x=>x.Approved).Select(x=>x.Key).ToList();}}
 const TextFormatFlags Wrap=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.Left|TextFormatFlags.NoPadding|TextFormatFlags.TextBoxControl;
 public ImportPreviewForm(Icon icon,string file,List<ImportItem> programs,int arrangements) {
  Text=L.T("Einstellungen importieren");
  StartPosition=FormStartPosition.CenterParent;AutoScaleMode=AutoScaleMode.None;
  Font=Ui.UiFont;BackColor=Ui.Bg;ForeColor=Ui.TextColor;Icon=icon;
  int w=Ui.Px(700),pad=Ui.Px(24),y=Ui.Px(4),inner=w-2*pad;
  int networkCount=programs.Count(x=>x.Network),specialCount=programs.Count(x=>x.Special!=null);
  var intro=new Label{Text=L.F("„{0}“: {1}, {2}. Programmliste, Positionen, Kanten und Anordnungen werden ersetzt; Update-Einstellungen, Navigation und Sprache bleiben wie auf diesem PC. Startbefehl und Schreibziel eines Programms gelten nur, wenn sie schon so auf diesem PC stehen oder hier angehakt sind – sonst bleiben die Angaben dieses PCs bzw. nur die Fensterposition. Die bisherigen Einstellungen werden vorher gesichert, danach startet {3} neu.",Path.GetFileName(file),L.F(programs.Count==1?"{0} Programm":"{0} Programme",programs.Count),L.F(arrangements==1?"{0} Anordnung":"{0} Anordnungen",arrangements),AppInfo.Product),
   Font=Ui.SmallFont,ForeColor=Ui.Muted,BackColor=Ui.Bg,Tag="muted",UseMnemonic=false,Bounds=new Rectangle(pad,y,inner,Ui.Px(76))};
  // Höhe nach dem Text (ab 2.96), sonst fehlen die letzten Zeilen
  intro.Height=LabelHeight(intro.Text,inner);
  Controls.Add(intro);
  y+=intro.Height+Ui.Px(6);
  var listCard=new Card{Bounds=new Rectangle(pad,y,inner,Ui.Px(300)),Padding=new Padding(Ui.Px(4))};
  textWidth=Math.Max(Ui.Px(100),inner-Ui.Px(8)-SlimScroll.BarWidth-Ui.Px(2*2+44+10));
  items.Dock=DockStyle.Fill;items.BorderStyle=BorderStyle.None;items.IntegralHeight=false;
  items.DrawMode=DrawMode.OwnerDrawVariable;
  items.BackColor=Ui.Surface;items.ForeColor=Ui.TextColor;
  items.MeasureItem+=MeasureItem;
  items.DrawItem+=DrawItem;
  items.HandleCreated+=(s,e)=>Native.DarkScroll(items);
  // Haken per Klick auf die Zeile oder Leertaste; nur bei Einträgen, die eine Freigabe brauchen.
  items.MouseClick+=(s,e)=>{int i=items.IndexFromPoint(e.Location);if(i>=0)Toggle(i);};
  items.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Space&&items.SelectedIndex>=0){Toggle(items.SelectedIndex);e.Handled=true;}};
  // Volltext (ohne Zeilenkürzung) als Tooltip
  items.MouseMove+=(s,e)=>{
   int i=items.IndexFromPoint(e.Location);
   if(i==tipIndex)return;
   tipIndex=i;
   tips.SetToolTip(items,i>=0?Describe((ImportItem)items.Items[i]):"");
  };
  foreach(var item in programs)items.Items.Add(item);
  listCard.Controls.Add(SlimScroll.Wrap(items));
  Controls.Add(listCard);
  y+=listCard.Height+Ui.Px(14);
  y=AddSwitch(network,L.F("Programme mit Netzwerkpfad oder indirektem Ziel übernehmen ({0}) – Windows meldet sich dabei eventuell mit deinem Benutzerkonto am Server an",networkCount),networkCount>0,pad,y,inner);
  y=AddSwitch(special,L.F("Sonderfälle freigegebener Programme übernehmen ({0}) – Dienst neu starten, geplante Aufgabe beenden",specialCount),specialCount>0,pad,y,inner);
  y+=Ui.Px(14);
  var all=new ModernButton(L.T("Alle anhaken"),ButtonKind.Secondary,"\uE8B3");
  all.Location=new Point(pad,y);
  all.Enabled=programs.Any(NeedsApproval);
  all.Click+=(s,e)=>{foreach(ImportItem item in items.Items)if(NeedsApproval(item))item.Approved=true;items.Invalidate();};
  var import=new ModernButton(L.T("Importieren"),ButtonKind.Primary,"\uE896");
  var cancel=new ModernButton(L.T("Abbrechen"),ButtonKind.Secondary,null);
  ModernButton.SameWidth(cancel,import);
  import.DialogResult=DialogResult.OK;cancel.DialogResult=DialogResult.Cancel;
  import.Location=new Point(w-pad-import.Width,y);
  cancel.Location=new Point(import.Left-Ui.Px(10)-cancel.Width,y);
  Controls.Add(all);Controls.Add(cancel);Controls.Add(import);
  CancelButton=cancel;AcceptButton=cancel;
  y+=Ui.Px(36)+Ui.Px(20);
  ClientSize=new Size(w,y);
  ActiveControl=cancel;
  FormClosed+=(s,e)=>tips.Dispose();
  // Veränderbar ohne gemerkte Größe (ab 2.89, Regel „Veränderbare Fenster“): die Liste nimmt den zusätzlichen Platz,
  // Schalter und Knöpfe bleiben unten. Anker erst nach ClientSize setzen, damit die Abstände stimmen.
  Resizable=true;
  foreach(Control c in Controls) {
   if(c==intro)c.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
   else if(c==listCard)c.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
   else if(c==cancel||c==import)c.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
   else if(c is Label)c.Anchor=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
   else c.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;
  }
  int startText=textWidth,startW=ClientSize.Width;
  SizeChanged+=(s,e)=>{
   int next=Math.Max(startText,startText+ClientSize.Width-startW);
   if(next==textWidth||!items.IsHandleCreated)return;
   textWidth=next;
   // Zeilenhöhen neu messen (OwnerDrawVariable misst nur beim Einfügen).
   int top=items.TopIndex;
   var entriesNow=items.Items.Cast<object>().ToArray();
   items.BeginUpdate();
   items.Items.Clear();
   items.Items.AddRange(entriesNow);
   if(top<items.Items.Count)items.TopIndex=top;
   items.EndUpdate();
  };
 }
 // Freigabe nötig: Startbefehl/Schreibziel weicht von diesem PC ab und ist zugelassen.
 static bool NeedsApproval(ImportItem item){return !item.Known&&item.Blocked==null;}
 void Toggle(int index) {
  var item=(ImportItem)items.Items[index];
  if(!NeedsApproval(item))return;
  item.Approved=!item.Approved;
  items.Invalidate(items.GetItemRectangle(index));
 }
 static string StartText(ImportItem item){return L.F("Start: {0}",item.Start.Length>0?item.Start:"–");}
 static string TargetText(ImportItem item){return item.Target.Length>0?L.F("Schreibt: {0}",item.Target):L.T("Schreibt: nur Fensterposition");}
 static string StatusText(ImportItem item) {
  if(item.Blocked!=null)return L.F(item.Local?"Nicht zugelassen: {0} – es bleiben die Angaben dieses PCs.":"Nicht zugelassen: {0} – nur die Fensterposition wird übernommen.",item.Blocked);
  if(item.Known)return L.T("Wie auf diesem PC.");
  if(item.Approved)return L.T("Freigegeben: Startbefehl und Schreibziel aus der Datei.");
  return (item.Local?L.T("Nicht angehakt: Startbefehl und Schreibziel bleiben wie auf diesem PC."):L.T("Nicht angehakt: nur Name, Gruppe und Fensterposition – kein Start, kein Schreibziel."));
 }
 static string Notes(ImportItem item) {
  var notes=new List<string>();
  if(item.Network)notes.Add((item.Indirect?L.T("Indirektes Ziel"):L.T("Netzwerkpfad")));
  if(item.Special!=null)notes.Add(L.F("Sonderfall: {0}",item.Special));
  return String.Join(" · ",notes);
 }
 static string Describe(ImportItem item) {
  string notes=Notes(item);
  return item.Name+(String.IsNullOrEmpty(item.Group)?"":L.F(" (Gruppe {0})",item.Group))+"\r\n"+StartText(item)+"\r\n"+TargetText(item)+(notes.Length>0?"\r\n"+notes:"")+"\r\n"+StatusText(item);
 }
 // Textbreite fest aus der Breite der Liste (MeasureItem läuft schon beim Hinzufügen, vor dem Layout)
 int textWidth;
 int TextWidth(){return textWidth;}
 int TextHeight(string text,Font font){return TextRenderer.MeasureText(text,font,new Size(textWidth,Int32.MaxValue),Wrap).Height;}
 void MeasureItem(object sender,MeasureItemEventArgs e) {
  if(e.Index<0||e.Index>=items.Items.Count)return;
  var item=(ImportItem)items.Items[e.Index];
  string notes=Notes(item);
  int h=Ui.Px(6)+Ui.Px(20)+TextHeight(StartText(item),Ui.SmallFont)+TextHeight(TargetText(item),Ui.SmallFont)+(notes.Length>0?TextHeight(notes,Ui.SmallFont):0)+TextHeight(StatusText(item),Ui.SmallFont)+Ui.Px(8);
  e.ItemHeight=Math.Min(255,h);
 }
 void DrawItem(object sender,DrawItemEventArgs e) {
  var g=e.Graphics;
  using(var back=new SolidBrush(Ui.Surface)) g.FillRectangle(back,e.Bounds);
  if(e.Index<0||e.Index>=items.Items.Count)return;
  var item=(ImportItem)items.Items[e.Index];
  var r=Rectangle.Inflate(e.Bounds,-Ui.Px(2),-Ui.Px(2));
  bool selected=(e.State&DrawItemState.Selected)==DrawItemState.Selected;
  g.SmoothingMode=SmoothingMode.AntiAlias;
  if(selected)
   using(var path=Ui.Round(r,Ui.Px(4)))
   using(var brush=new SolidBrush(Ui.Blend(Ui.Surface,Ui.Accent,0.10f))) g.FillPath(brush,path);
  // Kästchen links: nur bei Einträgen, die eine Freigabe brauchen
  var box=new Rectangle(r.X+Ui.Px(12),r.Y+Ui.Px(6),Ui.Px(18),Ui.Px(18));
  if(NeedsApproval(item)) {
   using(var path=Ui.Round(box,Ui.Px(4))) {
    if(item.Approved){using(var brush=new SolidBrush(Ui.Accent))g.FillPath(brush,path);}
    else using(var pen=new Pen(Ui.Muted,Math.Max(1f,Ui.S))) g.DrawPath(pen,path);
   }
   if(item.Approved)
    using(var pen=new Pen(Ui.OnPrimary,Math.Max(1.5f,1.6f*Ui.S))) g.DrawLines(pen,new[]{new Point(box.X+Ui.Px(4),box.Y+Ui.Px(9)),new Point(box.X+Ui.Px(8),box.Y+Ui.Px(13)),new Point(box.X+Ui.Px(14),box.Y+Ui.Px(5))});
  }
  var one=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.Left|TextFormatFlags.NoPadding;
  int x=r.X+Ui.Px(44),width=TextWidth(),top=r.Y+Ui.Px(4);
  TextRenderer.DrawText(g,item.Name+(String.IsNullOrEmpty(item.Group)?"":" · "+item.Group),Ui.UiSemibold,new Rectangle(x,top,width,Ui.Px(20)),Ui.TextColor,one);
  top+=Ui.Px(22);
  Color warn=Ui.WarningColor;
  foreach(var part in new[]{
   Tuple.Create(StartText(item),item.Network&&item.Start.Length>0?warn:Ui.Muted),
   Tuple.Create(TargetText(item),Ui.Muted),
   Tuple.Create(Notes(item),warn),
   Tuple.Create(StatusText(item),item.Blocked!=null?warn:item.Known||item.Approved?Ui.TextColor:Ui.Muted)}) {
   if(part.Item1.Length==0)continue;
   int h=TextHeight(part.Item1,Ui.SmallFont);
   TextRenderer.DrawText(g,part.Item1,Ui.SmallFont,new Rectangle(x,top,width,h),part.Item2,Wrap);
   top+=h;
  }
 }
 // Platz für den ganzen Text eines Label mit Umbruch (etwas schmaler gemessen, weil das Label innen Rand hat)
 static int LabelHeight(string text,int width) {
  return TextRenderer.MeasureText(text,Ui.SmallFont,new Size(width-Ui.Px(8),Int32.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+Ui.Px(4);
 }
 int AddSwitch(CheckCell box,string text,bool enabled,int pad,int y,int inner) {
  box.BackColor=Ui.Bg;box.Enabled=enabled;box.Bounds=new Rectangle(pad-Ui.Px(6),y,Ui.Px(30),Ui.Px(28));
  var label=new Label{Text=text,Font=Ui.SmallFont,ForeColor=enabled?Ui.TextColor:Ui.Muted,BackColor=Ui.Bg,AutoEllipsis=true,UseMnemonic=false,
   TextAlign=ContentAlignment.MiddleLeft,Cursor=enabled?Cursors.Hand:Cursors.Default,Bounds=new Rectangle(box.Right+Ui.Px(4),y,inner-Ui.Px(28),Ui.Px(28))};
  label.Click+=(s,e)=>{if(box.Enabled)box.Checked=!box.Checked;};
  // Langer Text bricht um (ab 2.96), das Kästchen bleibt mittig daneben
  label.Height=Math.Max(Ui.Px(28),LabelHeight(text,label.Width));
  box.Top=y+(label.Height-box.Height)/2;
  Controls.Add(box);Controls.Add(label);
  return y+label.Height+Ui.Px(2);
 }
}
// Rückfrage vor dem erzwungenen Beenden (ab 2.68): Das Programm reagiert nicht auf das normale Schließen (z.B.
// Discord bleibt im Infobereich). Vorausgewählt ist „Nicht beenden“; „Immer ohne Rückfrage“ setzt "ForceKill".
public class ForceKillForm:FixedSizeForm {
 public string Answer;
 public ForceKillForm(Icon icon,string name,string process,List<string> ids) {
  Text=L.T("Programm beenden");
  StartPosition=FormStartPosition.CenterScreen;TopMost=true;AutoScaleMode=AutoScaleMode.None;
  Font=Ui.UiFont;BackColor=Ui.Bg;ForeColor=Ui.TextColor;Icon=icon;
  int w=Ui.Px(560),pad=Ui.Px(24),y=Ui.Px(16),inner=w-2*pad;
  var title=new Label{Text=L.F("„{0}“ reagiert nicht auf das normale Schließen.",name),Font=Ui.UiSemibold,ForeColor=Ui.TextColor,BackColor=Ui.Bg,UseMnemonic=false,AutoEllipsis=true,Bounds=new Rectangle(pad,y,inner,Ui.Px(24))};
  Controls.Add(title);
  y+=Ui.Px(30);
  var text=new Label{Text=L.F("Damit die Position gespeichert bzw. wiederhergestellt werden kann, muss das Programm beendet sein. „Beenden“ beendet genau diese Prozesse ({0}.exe, PID {1}); ungespeicherte Daten darin gehen verloren. „Immer ohne Rückfrage“ merkt sich das für dieses Programm (\"ForceKill\" in Positionen.json).",process,String.Join(", ",ids.ToArray())),
   Font=Ui.SmallFont,ForeColor=Ui.Muted,BackColor=Ui.Bg,Tag="muted",UseMnemonic=false,Bounds=new Rectangle(pad,y,inner,Ui.Px(76))};
  Controls.Add(text);
  y+=Ui.Px(88);
  var always=new ModernButton(L.T("Immer ohne Rückfrage"),ButtonKind.Secondary,null);
  var keep=new ModernButton(L.T("Nicht beenden"),ButtonKind.Secondary,null);
  // Riskante Rückfrage (Regel „Knopfgröße und Aussehen“ 2., ergänzt 21.12.2026): erzwungenes „Beenden“ rot mit E7E8,
  // „Nicht beenden“ ohne Symbol; beide gleich breit, mindestens 120 × 36.
  var kill=new ModernButton(L.T("Beenden", "Programm"),ButtonKind.Danger,"\uE7E8");
  ModernButton.SameWidth(keep,kill);
  always.Location=new Point(pad,y);
  kill.Location=new Point(w-pad-kill.Width,y);
  keep.Location=new Point(kill.Left-Ui.Px(10)-keep.Width,y);
  always.Click+=(s,e)=>{Answer="immer";DialogResult=DialogResult.OK;};
  kill.Click+=(s,e)=>{Answer="einmal";DialogResult=DialogResult.OK;};
  keep.DialogResult=DialogResult.Cancel;
  Controls.Add(always);Controls.Add(keep);Controls.Add(kill);
  CancelButton=keep;AcceptButton=keep;
  y+=Ui.Px(36)+Ui.Px(20);
  ClientSize=new Size(w,y);
  ActiveControl=keep;
 }
}
public class CheckCell:Control {
 bool isChecked;
 public CheckCell() {
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
  BackColor=Ui.Surface;Cursor=Cursors.Hand;TabStop=true;
 }
 public event EventHandler CheckedChanged;
 public bool Checked{get{return isChecked;}set{if(isChecked==value)return;isChecked=value;Invalidate();if(CheckedChanged!=null)CheckedChanged(this,EventArgs.Empty);}}
 protected override void OnMouseClick(MouseEventArgs e){base.OnMouseClick(e);if(e.Button==MouseButtons.Left){Focus();Checked=!Checked;}}
 protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(e.KeyCode==Keys.Space){Checked=!Checked;e.Handled=true;}}
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
 protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
 protected override void OnPaint(PaintEventArgs e) {
  var g=e.Graphics;
  g.Clear(BackColor);
  g.SmoothingMode=SmoothingMode.AntiAlias;
  int size=Ui.Px(18);
  var box=new Rectangle((Width-size)/2,(Height-size)/2,size,size);
  ProgramList.DrawCheck(g,box,isChecked,Enabled);
  if(Focused&&ShowFocusCues)
   using(var path=Ui.Round(Rectangle.Inflate(box,Ui.Px(3),Ui.Px(3)),Ui.Px(5)))
   using(var pen=new Pen(Ui.Blend(Ui.Accent,Ui.Surface,0.3f))) g.DrawPath(pen,path);
 }
}
}
