// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 ACFS Binding Manager contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml;
namespace EliteBindingManager {
 public class MainForm : Form, IMessageFilter {
  Color teal=Color.FromArgb(255,154,53); readonly Color navy=Color.FromArgb(15,21,24), paper=Color.FromArgb(23,30,33), surface=Color.FromArgb(33,43,47), textColor=Color.FromArgb(226,235,230);
  readonly string bindingsFolder; AppSettings settings; Button alienButton,activateButton; Label activeLabel=new Label(); ToolTip tip=new ToolTip(); Dictionary<Control,string> staticLabels=new Dictionary<Control,string>(); Profile profile; bool dirty,updating; string schemes; List<GameInstallation> installations; GameInstallation installation; Dictionary<string,string> mapping; DI input=new DI();
  DataGridView grid=new DataGridView(),monitor=new DataGridView();
  TreeView navigation=new TreeView(); ComboBox device=new ComboBox(),key=new ComboBox(),slot=new ComboBox(),deviceFilter=new ComboBox();
  TextBox search=new TextBox(),mods=new TextBox(); CheckBox empty=new CheckBox(),duplicates=new CheckBox(),invert=new CheckBox(),includeSettings=new CheckBox();
  NumericUpDown deadzone=new NumericUpDown(); Label profileLabel=new Label(),status=new Label(),summary=new Label(),actionLabel=new Label(),rawLabel=new Label(),warning=new Label(),deviceSummary=new Label();
  Button apply,clear,capture,captureMod,swapBindings; TabControl tabs=new TabControl(); Timer timer=new Timer(); XmlElement selected;
  List<string> keyNames=new List<string>(); string preferred; bool capturing,captureModifier; DateTime captureDeadline; bool captureAxis;
  bool directCapture; XmlElement directAction,directSlot; DataGridViewCell directCell;
  object oldCellValue; DataGridViewCellStyle oldCellStyle; int swallowedMouseUp;
  AxisPreview axisPreview=new AxisPreview(); int pollCount;
  static readonly int[] MouseDownMessages={0x201,0x204,0x207,0x20B};
  
  string SlotName {get{return slot.SelectedItem as string??"";}}
  public MainForm(string path):this(path,GamePaths.Bindings,null){}
  public MainForm(string path,string bindings,AppSettings settingsOverride) {
   bindingsFolder=bindings;settings=settingsOverride??AppSettings.Load();L.Language=settings.Language;teal=settings.Marziano?Color.FromArgb(139,214,129):Color.FromArgb(255,154,53);preferred=path; Text="ACFS Binding Manager 0.7.3"; Size=new Size(1510,900); MinimumSize=new Size(1180,760); StartPosition=FormStartPosition.CenterScreen;
   Font=new Font("Segoe UI",10); BackColor=paper; ForeColor=textColor; KeyPreview=true;
   installations=InstallDiscovery.Discover(settings.GameSchemes); installation=installations.FirstOrDefault(i=>string.Equals(i.Schemes,settings.GameSchemes,StringComparison.OrdinalIgnoreCase))??(installations.Count==1?installations[0]:null); schemes=installation==null?null:installation.Schemes; mapping=GamePaths.Mapping(schemes); LoadKeyNames();
   var outer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,BackColor=paper};outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));outer.RowStyles.Add(new RowStyle(SizeType.Absolute,100));outer.RowStyles.Add(new RowStyle(SizeType.Absolute,54));outer.RowStyles.Add(new RowStyle(SizeType.Percent,100));outer.RowStyles.Add(new RowStyle(SizeType.Absolute,35)); Controls.Add(outer);
   var header=new Panel{Dock=DockStyle.Fill,BackColor=navy,Padding=new Padding(20,8,20,8)};
   var logo=new PictureBox{Name="SquadronLogo",Location=new Point(12,5),Size=new Size(310,90),SizeMode=PictureBoxSizeMode.Zoom,Image=BrandImage("BrandLogo"),BackColor=Color.Black};header.Controls.Add(logo);
   if(logo.Image==null){logo.Visible=false;header.Controls.Add(new Label{Location=new Point(12,5),Size=new Size(310,90),Text="ELITE BINDINGS MANAGER",TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Segoe UI",18,FontStyle.Bold),ForeColor=textColor});Text="Elite Bindings Manager 0.7.3";}
   try{using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("BrandAppIcon"))if(stream!=null)using(var icon=new Icon(stream))Icon=(Icon)icon.Clone();}catch{}
   var headerButtons=new FlowLayoutPanel{Dock=DockStyle.Right,Width=235,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(8,24,8,0)};
   alienButton=new Button{Width=51,Height=51,Image=BrandImage("AlienIcon",46,46),FlatStyle=FlatStyle.Flat,BackColor=navy,Cursor=Cursors.Hand,AccessibleName="Marziano Mode",Margin=new Padding(4)};alienButton.FlatAppearance.BorderColor=teal;alienButton.Click+=delegate{try{settings.Marziano=!settings.Marziano;settings.Save();ApplyTheme();}catch(Exception e){Error(e);}};tip.SetToolTip(alienButton,"Marziano Mode");
   if(alienButton.Image==null)alienButton.Text="M";
   headerButtons.Controls.Add(alienButton);headerButtons.Controls.Add(Btn(L.T("Options"),ShowOptions));header.Controls.Add(headerButtons);

   profileLabel.ForeColor=Color.FromArgb(170,194,177);profileLabel.Location=new Point(336,12);profileLabel.AutoSize=false;profileLabel.AutoEllipsis=true;profileLabel.Height=48;profileLabel.Text=L.T("No profile loaded");header.Controls.Add(profileLabel);
   activeLabel.Name="ActivePresetIndicator";activeLabel.Location=new Point(336,60);activeLabel.AutoSize=false;activeLabel.AutoEllipsis=true;activeLabel.Height=32;activeLabel.Font=new Font(Font,FontStyle.Bold);header.Controls.Add(activeLabel);
   Action resizeHeader=delegate{activeLabel.Width=profileLabel.Width=Math.Max(100,header.ClientSize.Width-336-240);};header.Resize+=delegate{resizeHeader();};outer.Controls.Add(header,0,0);resizeHeader();
   var tools=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(15,8,0,0),WrapContents=true,BackColor=surface};
   tools.Controls.Add(Btn(L.T("Open preset"),OpenProfile));tools.Controls.Add(Btn(L.T("Create named preset"),CreateNamedPreset,true));tools.Controls.Add(Btn(L.T("Save preset"),SaveCurrent));activateButton=Btn(L.T("Activate preset"),ActivateCurrent);activateButton.Name="ActivatePresetButton";tools.Controls.Add(activateButton);tools.Controls.Add(Btn(L.T("New empty"),NewBlank));tools.Controls.Add(Btn(L.T("Save as..."),SaveProfile));tools.Controls.Add(Btn(L.T("Merge empty"),Merge));tools.Controls.Add(Btn(L.T("Migrate device"),Migrate));tools.Controls.Add(Btn(L.T("Bind Finder"),ShowBindFinder));tools.Controls.Add(Btn(L.T("Bindings folder"),delegate{try{Process.Start("explorer.exe",bindingsFolder);}catch(Exception e){Error(e);}}));tools.Controls.Add(Btn(L.T("Game folder"),SelectSchemes));outer.Controls.Add(tools,0,1);Action updateToolbar=delegate{int needed=tools.Controls.Cast<Control>().Sum(c=>c.GetPreferredSize(Size.Empty).Width+c.Margin.Horizontal)+tools.Padding.Horizontal;float height=needed>tools.ClientSize.Width?89:54;if(outer.RowStyles[1].Height!=height)outer.RowStyles[1].Height=height;};tools.Layout+=delegate{updateToolbar();};tools.SizeChanged+=delegate{updateToolbar();};
   tabs.Dock=DockStyle.Fill;tabs.Padding=new Point(16,7);tabs.DrawMode=TabDrawMode.OwnerDrawFixed;tabs.DrawItem+=delegate(object sender,DrawItemEventArgs e){using(var bg=new SolidBrush(e.Index==tabs.SelectedIndex?surface:navy))e.Graphics.FillRectangle(bg,e.Bounds);TextRenderer.DrawText(e.Graphics,tabs.TabPages[e.Index].Text,Font,e.Bounds,e.Index==tabs.SelectedIndex?teal:textColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);};var editTab=new TabPage(L.T("Binding editor")){BackColor=paper}; var monitorTab=new TabPage(L.T("Device monitor")){BackColor=paper};tabs.TabPages.Add(editTab);tabs.TabPages.Add(monitorTab);outer.Controls.Add(tabs,0,2);
   var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(12)};body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));body.RowStyles.Add(new RowStyle(SizeType.Absolute,52));body.RowStyles.Add(new RowStyle(SizeType.Percent,100));editTab.Controls.Add(body);
   var filter=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,Padding=new Padding(0,3,0,0)};
   search.Width=245;search.TextChanged+=delegate{RefreshRows();};empty.Text=L.T("Unassigned only");empty.AutoSize=true;empty.CheckedChanged+=delegate{RefreshRows();};duplicates.Text=L.T("Overlaps only");duplicates.AutoSize=true;duplicates.CheckedChanged+=delegate{RefreshRows();};summary.AutoSize=true;summary.ForeColor=teal;summary.Margin=new Padding(12,9,3,3);
   filter.Controls.Add(Lab(L.T("Search"),true));filter.Controls.Add(search);filter.Controls.Add(empty);filter.Controls.Add(duplicates);includeSettings.Text=L.T("Include settings");includeSettings.Checked=true;includeSettings.AutoSize=true;includeSettings.CheckedChanged+=delegate{RefreshRows();};filter.Controls.Add(includeSettings);filter.Controls.Add(summary);body.Controls.Add(filter,0,0);
   var workspace=new SplitContainer{Name="NavigationSplitter",Dock=DockStyle.Fill,FixedPanel=FixedPanel.Panel1,Size=new Size(1200,600),SplitterWidth=7,SplitterDistance=260,Panel1MinSize=155,Panel2MinSize=600,BackColor=Color.FromArgb(65,84,86),IsSplitterFixed=false};workspace.Panel1.BackColor=navy;workspace.Panel2.BackColor=paper;body.Controls.Add(workspace,0,1);
   navigation.Dock=DockStyle.Fill;navigation.BackColor=navy;navigation.ForeColor=textColor;navigation.BorderStyle=BorderStyle.None;navigation.ItemHeight=25;navigation.ShowNodeToolTips=true;navigation.FullRowSelect=true;navigation.HideSelection=false;navigation.ShowLines=false;navigation.ShowPlusMinus=true;navigation.Indent=18;navigation.DrawMode=TreeViewDrawMode.OwnerDrawText;navigation.DrawNode+=delegate(object sender,DrawTreeNodeEventArgs e){bool sel=(e.State&TreeNodeStates.Selected)!=0;using(var b=new SolidBrush(sel?surface:navy))e.Graphics.FillRectangle(b,new Rectangle(e.Bounds.X,e.Bounds.Y,navigation.Width-e.Bounds.X,e.Bounds.Height));TextRenderer.DrawText(e.Graphics,e.Node.Text,Font,e.Bounds,sel?teal:textColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);};navigation.AfterSelect+=delegate{RefreshRows();};workspace.Panel1.Controls.Add(navigation);
   var split=new SplitContainer{Dock=DockStyle.Fill,FixedPanel=FixedPanel.Panel2,Size=new Size(1200,600),SplitterDistance=810,Panel2MinSize=345,SplitterWidth=7};workspace.Panel2.Controls.Add(split);split.Resize+=delegate{if(split.ClientSize.Width>620)split.SplitterDistance=Math.Max(200,split.ClientSize.Width-380-split.SplitterWidth);};
   ConfigureGrid(grid);grid.Columns.Add("category",L.T("Section"));grid.Columns.Add("action",L.T("Control"));grid.Columns.Add("primary",L.T("Primary / axis"));grid.Columns.Add("secondary",L.T("Secondary"));grid.Columns.Add("conflict",L.T("Overlap"));grid.Columns[0].FillWeight=75;grid.Columns[1].FillWeight=115;grid.Columns[2].FillWeight=125;grid.Columns[3].FillWeight=90;grid.Columns[4].AutoSizeMode=DataGridViewAutoSizeColumnMode.None;grid.Columns[4].Width=95;grid.Columns[4].MinimumWidth=74;grid.CurrentCellChanged+=delegate{LoadSelection();};grid.CellMouseClick+=GridBindingClick;grid.CellMouseEnter+=delegate(object sender,DataGridViewCellEventArgs e){grid.Cursor=BindingCell(e.RowIndex,e.ColumnIndex)!=null?Cursors.Hand:Cursors.Default;};grid.CellMouseLeave+=delegate{grid.Cursor=Cursors.Default;};split.Panel1.Controls.Add(grid);
   var editorLayout=new Panel{Dock=DockStyle.Fill,BackColor=surface};split.Panel2.Controls.Add(editorLayout);
   var editorScroll=new Panel{Dock=DockStyle.Fill,BackColor=surface,AutoScroll=true,Margin=new Padding(0)};editorLayout.Controls.Add(editorScroll);var panel=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,RowCount=16,Padding=new Padding(12),BackColor=surface};panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));editorScroll.Controls.Add(panel);
   actionLabel.Text=L.T("Select a control");actionLabel.Font=new Font("Segoe UI",14,FontStyle.Bold);actionLabel.AutoSize=true;actionLabel.MaximumSize=new Size(360,0);rawLabel.ForeColor=Color.FromArgb(163,181,173);rawLabel.AutoSize=true;rawLabel.MaximumSize=new Size(360,0);
   panel.Controls.Add(actionLabel);panel.Controls.Add(rawLabel);
   panel.Controls.Add(Lab(L.T("Slot"),false));slot.DropDownStyle=ComboBoxStyle.DropDownList;slot.FormattingEnabled=true;slot.Format+=delegate(object sender,ListControlConvertEventArgs e){e.Value=L.T(ControlCatalog.PropertyLabel(Convert.ToString(e.ListItem)));};slot.Dock=DockStyle.Top;slot.SelectedIndexChanged+=delegate{LoadSlot();};panel.Controls.Add(slot);
   swapBindings=Btn(L.T("Swap primary / secondary"),SwapBindings);swapBindings.Name="SwapBindingsButton";swapBindings.Dock=DockStyle.Top;swapBindings.Enabled=false;panel.Controls.Add(swapBindings);
   panel.Controls.Add(Lab(L.T("Device (editable Elite ID)"),false));device.Dock=DockStyle.Top;device.DropDownStyle=ComboBoxStyle.DropDown;device.TextChanged+=delegate{if(!updating){UpdateKeys();UpdateAxisPreview();}};panel.Controls.Add(device);
   panel.Controls.Add(Lab(L.T("Key / axis / value"),false));key.Dock=DockStyle.Top;key.DropDownStyle=ComboBoxStyle.DropDown;panel.Controls.Add(key);
   var buttons=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=true};capture=Btn(L.T("Capture input"),StartCapture,true);clear=Btn(L.T("Clear"),delegate{device.Text="{NoDevice}";key.Text="";mods.Clear();});buttons.Controls.Add(capture);buttons.Controls.Add(clear);panel.Controls.Add(buttons);
   var axisRow=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true};invert.Text=L.T("Invert axis");invert.AutoSize=true;deadzone.DecimalPlaces=3;deadzone.Minimum=0;deadzone.Maximum=1;deadzone.Increment=0.01M;deadzone.Width=80;axisRow.Controls.Add(invert);axisRow.Controls.Add(Lab(L.T("Deadzone"),true));axisRow.Controls.Add(deadzone);panel.Controls.Add(axisRow);
   panel.Controls.Add(axisPreview);axisPreview.Visible=false;
   deadzone.ValueChanged+=delegate{if(!updating)UpdateAxisPreview();};invert.CheckedChanged+=delegate{if(!updating)UpdateAxisPreview();};key.TextChanged+=delegate{if(!updating)UpdateAxisPreview();};
   panel.Controls.Add(Lab(L.T("Modifiers (one per line: ID:Key)"),false));mods.Multiline=true;mods.Height=68;mods.Dock=DockStyle.Top;mods.ScrollBars=ScrollBars.Vertical;panel.Controls.Add(mods);
   captureMod=Btn(L.T("Capture modifier"),delegate{BeginCapture(true);});captureMod.Dock=DockStyle.Top;panel.Controls.Add(captureMod);
   var footer=new TableLayoutPanel{Dock=DockStyle.Bottom,Height=88,AutoSize=false,ColumnCount=1,RowCount=2,Padding=new Padding(12,1,12,8),BackColor=surface,Margin=new Padding(0)};footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));editorLayout.Controls.Add(footer);footer.SendToBack();
   apply=Btn(L.T("Apply to profile"),Apply,true);apply.Dock=DockStyle.Top;footer.Controls.Add(apply);warning.AutoSize=true;warning.MaximumSize=new Size(340,41);warning.AutoEllipsis=true;warning.ForeColor=Color.FromArgb(255,184,99);footer.Controls.Add(warning);
   for(int i=0;i<16;i++)panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   var monLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(12)};monLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));monLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,55));monLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,32));monLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));monitorTab.Controls.Add(monLayout);
   var monTools=new FlowLayoutPanel{Dock=DockStyle.Fill};monTools.Controls.Add(Btn(L.T("Refresh devices"),RefreshDevices,true));deviceFilter.DropDownStyle=ComboBoxStyle.DropDownList;deviceFilter.Width=420;deviceFilter.SelectedIndexChanged+=delegate{BuildMonitor();};monTools.Controls.Add(deviceFilter);monLayout.Controls.Add(monTools);deviceSummary.AutoSize=true;deviceSummary.Text=L.T("Devices not detected yet");monLayout.Controls.Add(deviceSummary);ConfigureGrid(monitor);monitor.Columns.Add("dev",L.T("Device"));monitor.Columns.Add("type",L.T("Type"));monitor.Columns.Add("obj",L.T("DirectInput name"));monitor.Columns.Add("key",L.T("Elite key"));monitor.Columns.Add("val",L.T("Live value"));monitor.Columns[0].FillWeight=140;monitor.Columns[4].FillWeight=105;monLayout.Controls.Add(monitor);
   status.Dock=DockStyle.Fill;status.Padding=new Padding(12,7,0,0);status.BackColor=navy;status.ForeColor=Color.White;status.Text=L.T("Ready. Offline.");outer.Controls.Add(status,0,3);ApplyDark(this);RegisterLabels(this);ApplyTheme();
   timer.Interval=35;timer.Tick+=delegate{Poll();};KeyDown+=OnCaptureKey;FormClosing+=HandleClosing;Application.AddMessageFilter(this);Disposed+=delegate{Application.RemoveMessageFilter(this);};Deactivate+=delegate{if(directCapture)CancelCapture(L.T("Capture cancelled (focus lost)."));};Shown+=delegate{if(installations.Count>1&&installation==null&&preferred==null)SelectSchemes();InitialLoad();RefreshDevices();timer.Start();};
  }
  Button Btn(string text,Action action,bool primary=false){var b=new Button{Text=text,Tag=primary,AutoSize=true,Height=33,FlatStyle=FlatStyle.Flat,BackColor=primary?teal:surface,ForeColor=primary?navy:textColor,Font=new Font("Segoe UI",9,FontStyle.Bold),Padding=new Padding(7,0,7,0),Margin=new Padding(3),Cursor=Cursors.Hand};b.FlatAppearance.BorderColor=primary?teal:Color.FromArgb(65,84,86);b.Click+=delegate{try{action();}catch(Exception e){Error(e);}};return b;}
  Label Lab(string text,bool inline){return new Label{Text=text,AutoSize=true,ForeColor=textColor,Margin=inline?new Padding(4,8,4,0):new Padding(3,8,3,2),Font=new Font("Segoe UI",9,FontStyle.Bold)};}
  void ConfigureGrid(DataGridView g){g.Dock=DockStyle.Fill;g.ReadOnly=true;g.AllowUserToAddRows=false;g.AllowUserToDeleteRows=false;g.AllowUserToResizeRows=false;g.RowHeadersVisible=false;g.SelectionMode=DataGridViewSelectionMode.FullRowSelect;g.MultiSelect=false;g.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;g.BackgroundColor=navy;g.GridColor=Color.FromArgb(55,69,72);g.BorderStyle=BorderStyle.None;g.EnableHeadersVisualStyles=false;g.ColumnHeadersDefaultCellStyle.BackColor=navy;g.ColumnHeadersDefaultCellStyle.ForeColor=teal;g.ColumnHeadersHeight=34;g.DefaultCellStyle.BackColor=surface;g.DefaultCellStyle.ForeColor=textColor;g.DefaultCellStyle.SelectionBackColor=settings.Marziano?Color.FromArgb(53,78,67):Color.FromArgb(104,65,35);g.DefaultCellStyle.SelectionForeColor=Color.White;g.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(27,36,39);g.RowTemplate.Height=29;}
  void ApplyDark(Control c){if(c is TextBox||c is ComboBox||c is NumericUpDown){c.BackColor=navy;c.ForeColor=textColor;}else if(c is Label||c is CheckBox)c.ForeColor=c==summary?teal:c==warning?Color.FromArgb(255,184,99):c==profileLabel?Color.FromArgb(170,194,177):c==status?Color.White:textColor;foreach(Control child in c.Controls)ApplyDark(child);}
  void LoadKeyNames(){keyNames.Clear();if(schemes!=null)try{foreach(Match m in Regex.Matches(File.ReadAllText(Path.Combine(schemes,"Help.txt")),"\"((?:Key_|Mouse_|Joy_|Pos_|Neg_)[^\"]+)\""))if(!keyNames.Contains(m.Groups[1].Value))keyNames.Add(m.Groups[1].Value);}catch{} if(keyNames.Count==0){foreach(char c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789")keyNames.Add("Key_"+c);for(int i=1;i<=12;i++)keyNames.Add("Key_F"+i);keyNames.AddRange(new[]{"Key_Space","Key_Escape","Key_Enter","Key_Tab","Key_Backspace","Key_UpArrow","Key_DownArrow","Key_LeftArrow","Key_RightArrow","Key_Comma","Key_Period","Key_LeftBracket","Key_RightBracket"});for(int i=1;i<=128;i++)keyNames.Add("Joy_"+i);foreach(var a in new[]{"X","Y","Z","RX","RY","RZ","U","V"})keyNames.Add("Joy_"+a+"Axis");for(int i=1;i<=4;i++)foreach(var d in new[]{"Up","Right","Down","Left"})keyNames.Add("Joy_POV"+i+d);for(int i=1;i<=8;i++)keyNames.Add("Mouse_"+i);keyNames.AddRange(new[]{"Mouse_XAxis","Mouse_YAxis","Mouse_ZAxis","Pos_Mouse_ZAxis","Neg_Mouse_ZAxis"});}}
  void InitialLoad(){try{var p=preferred??PresetManager.FindSource(bindingsFolder,schemes);if(p!=null&&File.Exists(p))LoadProfile(p);else {SetTitle();status.Text=L.T("No valid preset found. Open a .binds file or select the Game folder.");}}catch(Exception e){Error(e);}}
  bool ConfirmDiscard(){return !dirty||MessageBox.Show(this,L.T("Discard applied but unsaved changes?"),L.T("Unsaved changes"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning)==DialogResult.Yes;}
  void LoadProfile(string path){if(capturing)CancelCapture(L.T("Capture cancelled."));profile=Profile.Load(path);dirty=false;selected=null;updating=true;BuildTree(false);updating=false;RefreshDeviceChoices();RefreshRows();SetTitle();status.Text=L.T("Loaded: ")+path;}
  IEnumerable<TreeNode> WalkNodes(TreeNodeCollection nodes){foreach(TreeNode n in nodes){yield return n;foreach(var child in WalkNodes(n.Nodes))yield return child;}}
  void BuildTree(bool preserve){
   if(profile==null)return;object current=preserve&&navigation.SelectedNode!=null?navigation.SelectedNode.Tag:null;
   var expanded=new HashSet<object>();if(preserve)foreach(var n in WalkNodes(navigation.Nodes))if(n.IsExpanded&&n.Tag!=null)expanded.Add(n.Tag);
   var roots=new List<TreeNode>();var all=new TreeNode(L.T("All controls")){Tag=""};roots.Add(all);
   var items=profile.Root.ChildNodes.OfType<XmlElement>().ToArray();
   foreach(var group in ControlCatalog.Groups){
    var gn=new TreeNode(L.T(group)){Tag=group};roots.Add(gn);
    foreach(var pathName in ControlCatalog.Paths.Concat(items.Select(ControlCatalog.Path)).Distinct().Where(x=>x.StartsWith(group+"/"))){
     var section=new TreeNode(L.T(pathName.Substring(group.Length+1))){Tag=pathName};section.ToolTipText=section.Text;gn.Nodes.Add(section);
     foreach(var item in items.Where(x=>ControlCatalog.Path(x)==pathName)){
      var node=new TreeNode(ControlCatalog.Label(item)){Tag=item};node.ToolTipText=node.Text+" | "+item.Name;section.Nodes.Add(node);
      foreach(var prop in ControlCatalog.Properties(item)){var leaf=new TreeNode(L.T(ControlCatalog.PropertyLabel(prop.Name))){Tag=prop};leaf.ToolTipText=leaf.Text;node.Nodes.Add(leaf);}
     }
    }
   }
   bool wasUpdating=updating;updating=true;navigation.BeginUpdate();try{navigation.Nodes.Clear();navigation.Nodes.AddRange(roots.ToArray());TreeNode chosen=null;
    foreach(var n in WalkNodes(navigation.Nodes)){if(preserve&&n.Tag!=null&&expanded.Contains(n.Tag))n.Expand();if(current!=null&&object.Equals(n.Tag,current))chosen=n;}
    navigation.SelectedNode=chosen??navigation.Nodes[2];if(!preserve)navigation.Nodes[2].Expand();
   }finally{navigation.EndUpdate();updating=wasUpdating;}
  }
  void OpenProfile(){if(!ConfirmDiscard())return;using(var d=new OpenFileDialog{Filter=L.T("Elite preset")+" (*.binds)|*.binds|"+L.T("All files")+"|*.*",InitialDirectory=Directory.Exists(bindingsFolder)?bindingsFolder:(schemes??""),CheckFileExists=true})if(d.ShowDialog(this)==DialogResult.OK)LoadProfile(d.FileName);}
  void NewBlank(){if(profile==null)return;if(MessageBox.Show(this,L.T("Create an empty profile in memory? All bindings will be cleared, other settings retained. The source file will not change."),L.T("New profile"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;foreach(var a in profile.Actions)foreach(var x in Profile.Slots(a))Profile.Set(x,"{NoDevice}","",new string[0]);profile.Root.SetAttribute("PresetName","NewPreset");dirty=true;RefreshRows();SetTitle();status.Text=L.T("Empty profile created in memory. Assign controls, then Save as.");}
  void SetTitle(){profileLabel.Text=profile==null?L.T("No profile loaded"):profile.Name+"  ·  v"+profile.Version+"  ·  "+profile.Actions.Count()+L.T(" controls")+(dirty?"  ·  "+L.T("MODIFIED"):"");profileLabel.Text+="\n"+(installation==null?L.T("No game installation selected"):installation.Store+" / "+installation.Product+(installations.Count>1?"  ·  "+L.T("Shared bindings"):""));tip.SetToolTip(profileLabel,(profile==null?"":profile.FilePath)+"\n"+(schemes??""));RefreshActivation();}
  Image BrandImage(string key,int w=0,int h=0){try{using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(key)){if(stream==null)return null;using(var im=Image.FromStream(stream))return w>0?new Bitmap(im,w,h):new Bitmap(im);}}catch{return null;}}
  void ShowLicense(){
   using(var dialog=new Form{Text=L.T("License and credits"),ClientSize=new Size(700,470),StartPosition=FormStartPosition.CenterParent,BackColor=surface,ForeColor=textColor,Font=Font,MinimizeBox=false}){
    var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(14),ColumnCount=1,RowCount=3};layout.RowStyles.Add(new RowStyle(SizeType.Absolute,100));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,42));dialog.Controls.Add(layout);
    layout.Controls.Add(new Label{Dock=DockStyle.Fill,Text="GNU GPL v3 (GPL-3.0-only)\n"+L.T("Software without warranty to the extent permitted by law. ACFS branding and third-party material are excluded from the GPL. Manual text: CC BY-SA 4.0; see NOTICE.md.")+"\nhttps://github.com/marziano-inside/ACFS-Binding-Manager"},0,0);
    string license="https://www.gnu.org/licenses/gpl-3.0.html";using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("GPLLicense"))if(stream!=null)using(var reader=new StreamReader(stream))license=reader.ReadToEnd();
    layout.Controls.Add(new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Text=license.Replace("\r\n","\n").Replace("\n","\r\n")},0,1);
    var close=Btn(L.T("Close"),delegate{dialog.Close();},true);layout.Controls.Add(close,0,2);dialog.CancelButton=close;ApplyDark(dialog);dialog.ShowDialog(this);
   }
  }
  void RegisterLabels(Control root){foreach(Control c in root.Controls){if((c is Button||c is CheckBox||c is Label||c is TabPage)&&c!=profileLabel&&c!=activeLabel&&c!=status&&c!=summary&&c!=actionLabel&&c!=rawLabel&&c!=warning&&c!=deviceSummary&&c!=alienButton)staticLabels[c]=L.Original(c.Text,L.Language);RegisterLabels(c);}}
  void ApplyTheme(){teal=settings.Marziano?Color.FromArgb(139,214,129):Color.FromArgb(255,154,53);
   foreach(var b in staticLabels.Keys.OfType<Button>())if(b.Tag is bool&&(bool)b.Tag){b.BackColor=teal;b.FlatAppearance.BorderColor=teal;b.ForeColor=navy;}
   alienButton.FlatAppearance.BorderColor=settings.Marziano?teal:Color.FromArgb(65,84,86);summary.ForeColor=teal;RefreshActivation();
   foreach(var g in new[]{grid,monitor}){g.ColumnHeadersDefaultCellStyle.ForeColor=teal;g.DefaultCellStyle.SelectionBackColor=settings.Marziano?Color.FromArgb(53,78,67):Color.FromArgb(104,65,35);}
   foreach(DataGridViewRow row in grid.Rows)if(row.Tag is XmlElement&&ControlCatalog.IsSetting((XmlElement)row.Tag))row.Cells[1].Style.ForeColor=teal;
   axisPreview.Accent=teal;axisPreview.Invalidate();navigation.Invalidate();tabs.Invalidate();grid.Invalidate();monitor.Invalidate();
  }
  void Relocalize(string old){SuspendLayout();navigation.BeginUpdate();try{slot.Refresh();
   foreach(var entry in staticLabels)entry.Key.Text=L.T(entry.Value);
   foreach(var g in new[]{grid,monitor})foreach(DataGridViewColumn col in g.Columns)col.HeaderText=L.Other(col.HeaderText,old);
   BuildTree(true);
   if(deviceFilter.Items.Count>0)deviceFilter.Items[0]=L.T("All devices");BuildMonitor();RefreshRows();SetTitle();axisPreview.Invalidate();tabs.Invalidate();}finally{navigation.EndUpdate();ResumeLayout(true);}
  }
  void ShowOptions(){
   using(var dialog=new Form{Text=L.T("Options"),ClientSize=new Size(680,280),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,BackColor=surface,ForeColor=textColor,Font=Font}){
    var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(16),ColumnCount=1,RowCount=7};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(int h in new[]{23,33,23,36,32,38,44})layout.RowStyles.Add(new RowStyle(SizeType.Absolute,h));dialog.Controls.Add(layout);
    layout.Controls.Add(new Label{Text=L.T("Language"),Dock=DockStyle.Fill},0,0);
    var language=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList};language.Items.AddRange(new object[]{"Italiano","English","Deutsch"});language.SelectedIndex=settings.Language=="en"?1:settings.Language=="de"?2:0;layout.Controls.Add(language,0,1);
    layout.Controls.Add(new Label{Text=L.T("Backup folder"),Dock=DockStyle.Fill},0,2);
    var row=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));layout.Controls.Add(row,0,3);
    var folder=new TextBox{Dock=DockStyle.Fill,Text=settings.BackupDirectory};row.Controls.Add(folder,0,0);
    var browse=Btn(L.T("Browse..."),delegate{using(var d=new FolderBrowserDialog{Description=L.T("Choose backup folder"),SelectedPath=Directory.Exists(folder.Text)?folder.Text:bindingsFolder})if(d.ShowDialog(dialog)==DialogResult.OK)folder.Text=d.SelectedPath;});row.Controls.Add(browse,1,0);
    var useDefault=new CheckBox{Text=L.T("Default (alongside the original file)"),Dock=DockStyle.Fill,Checked=string.IsNullOrEmpty(settings.BackupDirectory)};layout.Controls.Add(useDefault,0,4);useDefault.CheckedChanged+=delegate{folder.Enabled=browse.Enabled=!useDefault.Checked;};folder.Enabled=browse.Enabled=!useDefault.Checked;
    var active=new CheckBox{Text=L.T("Automatically activate preset when saving"),Dock=DockStyle.Fill,Checked=settings.ActivateNew};layout.Controls.Add(active,0,5);
    var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};layout.Controls.Add(actions,0,6);
    var cancelButton=Btn(L.T("Cancel"),delegate{dialog.DialogResult=DialogResult.Cancel;dialog.Close();});var ok=Btn(L.T("Apply"),delegate{},true);actions.Controls.Add(cancelButton);actions.Controls.Add(ok);actions.Controls.Add(Btn(L.T("License and credits"),ShowLicense));dialog.CancelButton=cancelButton;dialog.AcceptButton=ok;
    ok.Click+=delegate{try{string directory=useDefault.Checked?"":folder.Text.Trim();if(!useDefault.Checked&&directory.Length==0){MessageBox.Show(dialog,L.T("Choose backup folder"),L.T("Options"));return;}if(directory.Length>0){directory=Path.GetFullPath(directory);Directory.CreateDirectory(directory);}
      string old=L.Language;var next=new AppSettings{Language=new[]{"it","en","de"}[language.SelectedIndex],BackupDirectory=directory,ActivateNew=active.Checked,Marziano=settings.Marziano,GameSchemes=settings.GameSchemes};next.Save();settings=next;L.Language=next.Language;dialog.DialogResult=DialogResult.OK;dialog.Close();Relocalize(old);ApplyTheme();status.Text=L.T("Settings saved.");}catch(Exception ex){MessageBox.Show(dialog,ex.Message,L.T("Options"));}};
    ApplyDark(dialog);dialog.ShowDialog(this);
   }
  }
  void RefreshRows(){if(profile==null||updating)return;if(directCapture)CancelCapture(L.T("Capture cancelled."));XmlElement prior=selected;var conflicts=profile.Conflicts();int shown=0;updating=true;grid.Rows.Clear();
   object tag=navigation.SelectedNode==null?null:navigation.SelectedNode.Tag;
   XmlElement target=tag as XmlElement;XmlElement property=null;
   if(target!=null&&target.ParentNode!=profile.Root){property=target;target=target.ParentNode as XmlElement;}
   string filter=target!=null?ControlCatalog.Path(target):Convert.ToString(tag);
   if(target!=null)prior=target;grid.Columns[0].Visible=!filter.Contains("/");
   var nodes=profile.Root.ChildNodes.OfType<XmlElement>().ToList();
   foreach(var a in nodes.OrderBy(a=>{int i=Array.IndexOf(ControlCatalog.Paths,ControlCatalog.Path(a));return i<0?999:i;})){
    string path=ControlCatalog.Path(a),cat=ControlCatalog.Section(a),label=ControlCatalog.Label(a);var slots=Profile.Slots(a).ToArray();bool setting=slots.Length==0;
    int count=slots.Where(Profile.Bound).Select(x=>conflicts[Profile.Signature(x)].Count-1).Sum();bool blank=!setting&&!slots.Any(Profile.Bound);
    if(filter!=""&&path!=filter&&!path.StartsWith(filter+"/"))continue;if(setting&&(!includeSettings.Checked||empty.Checked||duplicates.Checked))continue;if(empty.Checked&&!blank)continue;if(duplicates.Checked&&count==0)continue;
    if(search.Text!=""&&(a.Name+" "+label+" "+path+" "+(setting?ControlCatalog.Value(a):string.Join(" ",slots.Select(Profile.Describe).ToArray()))).IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)<0)continue;
    string primary=setting?(ControlCatalog.Value(a)==""?L.T("(empty)"):ControlCatalog.Value(a)):Profile.Describe(a["Binding"]??a["Primary"]);
    int i=grid.Rows.Add(L.T(cat),label,primary,setting?"—":Profile.Describe(a["Secondary"]),count==0?"—":count+L.T(" possible"));var row=grid.Rows[i];row.Tag=a;row.Cells[0].ToolTipText=path;row.Cells[1].ToolTipText=a.Name;row.Cells[2].ToolTipText=primary+(setting?"":L.T(" | Click to capture ")+(a["Binding"]!=null?L.T("an axis"):L.T("a button")));row.Cells[3].ToolTipText=Convert.ToString(row.Cells[3].Value)+(a["Secondary"]!=null?L.T(" | Click to capture a button"):"");if(count>0)row.Cells[4].Style.ForeColor=Color.FromArgb(255,184,99);if(blank)row.Cells[2].Style.ForeColor=Color.FromArgb(140,160,157);if(setting)row.Cells[1].Style.ForeColor=teal;if(object.ReferenceEquals(a,prior))grid.CurrentCell=row.Cells[1];shown++;
   }
   summary.Text=shown+L.T(" shown / ")+profile.Actions.Count()+L.T(" bindings");updating=false;LoadSelection();if(property!=null&&selected==target&&slot.Items.Contains(property.Name))slot.SelectedItem=property.Name;}
  void LoadSelection(){if(updating)return;selected=grid.CurrentRow==null?null:grid.CurrentRow.Tag as XmlElement;updating=true;slot.Items.Clear();if(selected!=null){actionLabel.Text=ControlCatalog.Label(selected);rawLabel.Text=selected.Name;foreach(var x in Profile.Slots(selected))slot.Items.Add(x.Name);if(slot.Items.Count==0)slot.Items.Add("Value");foreach(var prop in ControlCatalog.Properties(selected))slot.Items.Add(prop.Name);slot.SelectedIndex=0;}else{actionLabel.Text=L.T("Select a control");rawLabel.Text="";}updating=false;LoadSlot();}
  void LoadSlot(){if(updating)return;var x=selected==null?null:selected[SlotName];bool scalar=selected!=null&&SlotName=="Value";bool property=x!=null&&!Profile.Slots(selected).Contains(x);bool setting=scalar||property;bool binding=x!=null&&!property;var valueNode=scalar?selected:x;updating=true;apply.Enabled=setting||binding;clear.Enabled=capture.Enabled=captureMod.Enabled=device.Enabled=mods.Enabled=binding;key.Enabled=setting||binding;
   swapBindings.Enabled=Profile.CanSwapBindings(selected)&&(SlotName=="Primary"||SlotName=="Secondary");
   tip.SetToolTip(swapBindings,L.T("Exchange both assignments, including modifiers. Save the preset to keep the change."));
   device.Text=setting?L.T("Setting"):x==null?"":x.GetAttribute("Device");UpdateKeys();
   if(setting){key.Items.Clear();if(property&&x.Name=="ToggleOn")key.Items.AddRange(new object[]{L.T("Hold"),L.T("Toggle")});if(property&&x.Name=="Inverted")key.Items.AddRange(new object[]{L.T("Regular"),L.T("Inverted")});}
   key.Text=setting?ControlCatalog.DisplayValue(valueNode):x==null?"":x.GetAttribute("Key");
   mods.Text=!binding?"":string.Join(Environment.NewLine,x.ChildNodes.OfType<XmlElement>().Where(y=>y.Name=="Modifier").Select(y=>y.GetAttribute("Device")+":"+y.GetAttribute("Key")).ToArray());
   bool axis=binding&&x.Name=="Binding";invert.Enabled=axis&&selected["Inverted"]!=null;deadzone.Enabled=axis&&selected["Deadzone"]!=null;invert.Checked=invert.Enabled&&selected["Inverted"].GetAttribute("Value")=="1";decimal v=0;if(deadzone.Enabled)decimal.TryParse(selected["Deadzone"].GetAttribute("Value"),NumberStyles.Float,CultureInfo.InvariantCulture,out v);deadzone.Value=Math.Min(1,Math.Max(0,v));updating=false;UpdateAxisPreview();if(setting)warning.Text=property?L.T(ControlCatalog.PropertyLabel(x.Name))+L.T(" setting; bindings are not changed."):L.T("Raw XML value. Use a valid game setting.");else ShowConflict(x);}
  void ShowConflict(XmlElement s){warning.Text="";if(!Profile.Bound(s)||profile==null)return;var d=profile.Conflicts();var sig=Profile.Signature(s);if(d.ContainsKey(sig)&&d[sig].Count>1)warning.Text=L.T("Possible overlaps: ")+string.Join("; ",d[sig].Where(x=>x!=selected.Name+" / "+s.Name).ToArray())+L.T(". Different contexts may share a key.");}
  void RefreshDeviceChoices(){string text=device.Text;device.Items.Clear();var ids=new List<string>{"{NoDevice}","Keyboard","Mouse"};if(profile!=null)ids.AddRange(profile.Doc.SelectNodes("//*[@Device]").OfType<XmlElement>().Select(x=>x.GetAttribute("Device")));ids.AddRange(input.Devices.Select(x=>x.EliteId));foreach(var id in ids.Where(x=>x!="").Distinct())device.Items.Add(id);device.Text=text;}
  void UpdateKeys(){string old=key.Text;key.Items.Clear();IEnumerable<string> options;if(device.Text=="Keyboard")options=keyNames.Where(x=>x.StartsWith("Key_"));else if(device.Text=="Mouse")options=keyNames.Where(x=>x.Contains("Mouse_"));else{var found=input.Devices.Where(d=>d.EliteId==device.Text).SelectMany(d=>d.Objects.SelectMany(o=>o.Keys));options=found.Any()?found:keyNames.Where(x=>x.StartsWith("Joy_"));}foreach(var k in options.Distinct())key.Items.Add(k);key.Text=old;}
  void SwapBindings(){
   if(!Profile.CanSwapBindings(selected)||(SlotName!="Primary"&&SlotName!="Secondary"))return;
   if(capturing)CancelCapture(L.T("Capture cancelled."));
   var current=selected[SlotName];
   string loadedMods=string.Join(Environment.NewLine,current.ChildNodes.OfType<XmlElement>().Where(y=>y.Name=="Modifier").Select(y=>y.GetAttribute("Device")+":"+y.GetAttribute("Key")).ToArray());
   if(device.Text!=current.GetAttribute("Device")||key.Text!=current.GetAttribute("Key")||mods.Text!=loadedMods){
    MessageBox.Show(this,L.T("Apply pending slot edits first, or reselect the command to discard them."),L.T("Swap primary / secondary"),MessageBoxButtons.OK,MessageBoxIcon.Information);return;
   }
   string keep=SlotName;
   if(!Profile.SwapBindings(selected))return;
   dirty=true;SetTitle();RefreshRows();if(slot.Items.Contains(keep))slot.SelectedItem=keep;
   status.Text=L.T("Primary and secondary swapped in memory. Save preset to write the file.");
  }
  void Apply(){if(selected==null)return;var s=selected[SlotName];if(SlotName=="Value"||(s!=null&&!Profile.Slots(selected).Contains(s))){string keep=SlotName;ControlCatalog.SetDisplayValue(keep=="Value"?selected:s,key.Text);dirty=true;SetTitle();RefreshRows();if(slot.Items.Contains(keep))slot.SelectedItem=keep;status.Text=L.T("Setting updated in memory.");return;}if(s==null)return;Profile.Set(s,device.Text,key.Text,mods.Lines);if(invert.Enabled)selected["Inverted"].SetAttribute("Value",invert.Checked?"1":"0");if(deadzone.Enabled)selected["Deadzone"].SetAttribute("Value",deadzone.Value.ToString("0.00000000",CultureInfo.InvariantCulture));dirty=true;SetTitle();string selectedSlot=SlotName;RefreshRows();if(slot.Items.Contains(selectedSlot))slot.SelectedItem=selectedSlot;status.Text=L.T("Binding updated in memory. Save as to write the file.");}
  bool CanSave(){if(Process.GetProcessesByName("EliteDangerous64").Length>0||Process.GetProcessesByName("EliteDangerous").Length>0){MessageBox.Show(this,L.T("Close Elite Dangerous before saving."),L.T("Game running"),MessageBoxButtons.OK,MessageBoxIcon.Information);return false;}return true;}
  int ActivationMajor(){int m=installation==null?0:installation.Major;if(m==3||m==4)return m;return profile!=null&&PresetManager.Major(profile)==3?3:4;}
  void RefreshActivation(){
   int major=ActivationMajor();string detail="";
   try{
    var names=BackupManager.ReadSelection(bindingsFolder,major);int expected=major==3?1:4;
    string prefix=L.T("Next launch")+ " ("+(major==3?"Legacy":"Live") + "): ";
    if(names.Length==0){activeLabel.Text=prefix+L.T("not set");detail=L.T("No selection file found or empty.");}
    else if(names.Length!=expected||names.Any(string.IsNullOrWhiteSpace)){activeLabel.Text=prefix+L.T("incomplete selection");detail=string.Join("\n",names);}
    else if(names.All(x=>x==names[0])){activeLabel.Text=prefix+names[0];detail=names[0];}
    else{activeLabel.Text=prefix+L.T("mixed presets")+" ("+string.Join(", ",names.Distinct().ToArray())+")";detail=string.Join("\n",names.Select((x,i)=>L.T(ControlCatalog.Groups[i])+": "+x).ToArray());}
    activeLabel.ForeColor=profile!=null&&PresetManager.Major(profile)==major&&names.Length==expected&&names.All(n=>n==profile.Name)?teal:textColor;
   }catch(Exception e){activeLabel.Text=L.T("Next launch")+": "+L.T("selection unreadable");activeLabel.ForeColor=Color.FromArgb(255,184,99);detail=e.Message;}
   tip.SetToolTip(activeLabel,Path.Combine(bindingsFolder,PresetManager.StartFile(major))+"\n"+detail);
   if(activateButton!=null)activateButton.Enabled=profile!=null&&PresetManager.IsNamedLocal(profile,bindingsFolder)&&File.Exists(profile.FilePath);
  }
  string ActivateSaved(){
   if(installation!=null&&installation.Major!=0&&installation.Major!=PresetManager.Major(profile))throw new InvalidOperationException(L.T("Preset version differs from the selected installation. Select a matching game installation before activation."));
   BackupManager.Activate(profile,bindingsFolder,settings.BackupDirectory);
   RefreshActivation();
   return L.T("Activation verified: ")+profile.Name+"\n"+L.T(PresetManager.Major(profile)==3?"Legacy selection file updated.":"Selection file updated for all four Live categories.");
  }
  string MaybeActivate(bool activate){
   if(!activate){RefreshActivation();return L.T("Active preset selection unchanged.");}
   if(!PresetManager.IsNamedLocal(profile,bindingsFolder)){RefreshActivation();return L.T("Automatic activation skipped: save a named preset in the Bindings folder.");}
   return ActivateSaved();
  }
  void ActivateCurrent(){
   if(profile==null||!CanSave())return;
   if(!PresetManager.IsNamedLocal(profile,bindingsFolder)){MessageBox.Show(this,L.T("Save a named preset in the Bindings folder first."),L.T("Activate preset"));return;}
   if(MessageBox.Show(this,(dirty?L.T("Save changes and activate this preset for the next game launch?"):L.T("Activate this saved preset for the next game launch?"))+"\n"+profile.Name,L.T("Activate preset"),MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
   CompleteSave(profile.FilePath,profile.Name,dirty,true);
  }
  void CompleteSave(string path,string name,bool write,bool activate,bool notify=true){
   // A successful save and a failed activation are distinct outcomes.
   if(write){profile.Save(path,name,settings.BackupDirectory);dirty=false;SetTitle();}
   string message;bool failed=false;
   try{message=MaybeActivate(activate);}catch(Exception e){failed=true;message=L.T("Activation failed: ")+e.Message;RefreshActivation();}
   status.Text=(write?L.T("Saved: ")+path+" | ":"")+message.Replace("\n"," ");
   if(notify&&(activate||write))MessageBox.Show(this,(write?L.T("Saved: ")+path+"\n\n":"")+message,L.T(failed?"Activation failed":"Saved successfully"),MessageBoxButtons.OK,failed?MessageBoxIcon.Warning:MessageBoxIcon.Information);
  }
  void CreateNamedPreset(){
   if(!CanSave())return;
   if(profile==null){string detected=PresetManager.FindSource(bindingsFolder,schemes);if(detected==null){MessageBox.Show(this,L.T("No local bindings or game preset found. Use Game folder or Open preset."),L.T("Preset not found"));return;}LoadProfile(detected);}
   using(var dialog=new Form{Text=L.T("Create named preset"),ClientSize=new Size(740,355),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,BackColor=surface,ForeColor=textColor,Font=Font}){
    var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(16),ColumnCount=1,RowCount=8};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(int height in new[]{22,45,24,36,42,48,44,45})layout.RowStyles.Add(new RowStyle(SizeType.Absolute,height));dialog.Controls.Add(layout);
    var label=new Label{Text=L.T("Source preset")+(dirty?L.T(" (includes applied changes in memory)"):""),Dock=DockStyle.Fill,ForeColor=teal};layout.Controls.Add(label,0,0);
    var sourceLabel=new Label{Text=profile.FilePath??profile.Name,Dock=DockStyle.Fill,ForeColor=textColor,AutoSize=false};layout.Controls.Add(sourceLabel,0,1);
    layout.Controls.Add(new Label{Text=L.T("New preset name"),Dock=DockStyle.Fill,ForeColor=textColor},0,2);
    var name=new TextBox{Dock=DockStyle.Top,Font=Font,BackColor=navy,ForeColor=textColor};layout.Controls.Add(name,0,3);
    var path=new Label{Dock=DockStyle.Fill,ForeColor=textColor,AutoSize=false};layout.Controls.Add(path,0,4);
    var error=new Label{Dock=DockStyle.Fill,ForeColor=Color.FromArgb(255,184,99),AutoSize=false};layout.Controls.Add(error,0,5);var activate=new CheckBox{Text=L.T(PresetManager.Major(profile)==3?"Activate this Legacy preset at next game launch":"Activate this preset at next game launch (all four categories)"),Checked=settings.ActivateNew,Dock=DockStyle.Fill};layout.Controls.Add(activate,0,6);string activationMessage="";
    var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};layout.Controls.Add(actions,0,7);
    var cancelButton=Btn(L.T("Cancel"),delegate{dialog.DialogResult=DialogResult.Cancel;dialog.Close();});var createButton=Btn(L.T("Create preset"),delegate{},true);actions.Controls.Add(cancelButton);actions.Controls.Add(createButton);dialog.CancelButton=cancelButton;dialog.AcceptButton=createButton;
    string folder=bindingsFolder;Action validate=delegate{string problem=PresetManager.ValidateName(name.Text,folder,schemes);createButton.Enabled=problem==null;error.Text=problem??L.T("Original preset will remain unchanged.");
      path.Text=problem==null?L.T("Destination: ")+PresetManager.TargetPath(profile,folder,name.Text):L.T("Destination folder: ")+folder;};
    name.TextChanged+=delegate{validate();};
    createButton.Click+=delegate{try{var created=PresetManager.CreateCopy(profile,folder,schemes,name.Text);LoadProfile(created.FilePath);if(activate.Checked)try{activationMessage=ActivateSaved();}catch(Exception ex){activationMessage=L.T("Preset created, but activation failed: ")+ex.Message;RefreshActivation();}dialog.DialogResult=DialogResult.OK;dialog.Close();}catch(Exception ex){error.Text=ex.Message;}};
    string suggested=profile.Name=="Custom"?"My HOTAS":profile.Name+" "+L.T("Copy");name.Text=suggested;validate();name.SelectAll();
    if(dialog.ShowDialog(this)!=DialogResult.OK)return;
    status.Text=L.T("Created: ")+profile.FilePath;MessageBox.Show(this,L.T("Preset created: ")+profile.Name+". "+(activationMessage==""?L.T(". Select it in the game's control categories. The original and active preset selection are unchanged.").TrimStart('.',' '):activationMessage),L.T("Preset created"),MessageBoxButtons.OK,MessageBoxIcon.Information);
   }
  }
  void SaveCurrent(){
   if(profile==null||!PresetManager.IsNamedLocal(profile,bindingsFolder)){CreateNamedPreset();return;}
   if(!CanSave())return;
   if(!dirty){if(settings.ActivateNew)CompleteSave(profile.FilePath,profile.Name,false,true);else status.Text=L.T("No changes to save: ")+profile.Name;return;}
   if(MessageBox.Show(this,L.T("Save applied changes to '")+profile.Name+L.T("'? A backup will be created.\n")+profile.FilePath,L.T("Save preset"),MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
   CompleteSave(profile.FilePath,profile.Name,true,settings.ActivateNew);
  }
  void SaveProfile(){if(profile==null||!CanSave())return;
   string version=profile.Version;if(version=="."){version=PresetManager.Version(profile);profile.Root.SetAttribute("MajorVersion",version.Split('.')[0]);profile.Root.SetAttribute("MinorVersion",version.Split('.')[1]);}using(var d=new SaveFileDialog{Filter=L.T("Elite preset")+" (*.binds)|*.binds",InitialDirectory=Directory.Exists(bindingsFolder)?bindingsFolder:Path.GetDirectoryName(profile.FilePath),FileName=(profile.Name=="Custom"?"ACFSBindingManager":profile.Name)+"."+version+".binds",OverwritePrompt=true,AddExtension=true,DefaultExt="binds"})if(d.ShowDialog(this)==DialogResult.OK){
    string ending="."+version+".binds";string path=d.FileName;if(!path.EndsWith(ending,StringComparison.OrdinalIgnoreCase)){path=Path.Combine(Path.GetDirectoryName(path),Path.GetFileNameWithoutExtension(path)+ending);if(File.Exists(path)&&MessageBox.Show(this,L.T("Overwrite ")+path+L.T("? A backup will be created."),L.T("Confirm"),MessageBoxButtons.YesNo)!=DialogResult.Yes)return;}
    string name=Path.GetFileName(path).Substring(0,Path.GetFileName(path).Length-ending.Length);CompleteSave(path,name,true,settings.ActivateNew);}}
  void Merge(){if(profile==null)return;using(var dlg=new OpenFileDialog{Filter=L.T("Elite preset")+" (*.binds)|*.binds",InitialDirectory=schemes??Path.GetDirectoryName(profile.FilePath)})if(dlg.ShowDialog(this)==DialogResult.OK){
    var donor=Profile.Load(dlg.FileName);var replacements=new Dictionary<string,string>();if(donor.Doc.SelectNodes("//*[@Device='GenericJoystick']").Count>0){string id=Prompt(L.T("Elite ID to replace GenericJoystick (blank = skip those bindings)"),"", L.T("Merge"));if(id==null)return;if(id.Trim()!="")replacements["GenericJoystick"]=id.Trim();}
    int n=profile.MergeEmpty(donor,replacements);if(n>0)dirty=true;SetTitle();RefreshDeviceChoices();RefreshRows();status.Text=L.T("Merge: ")+n+L.T(" unassigned controls filled.");}
  }
  void Migrate(){if(profile==null)return;string from=Prompt(L.T("Device ID to replace"),device.Text,L.T("Migration"));if(from==null||from=="")return;string to=Prompt(L.T("New Elite ID (see Device monitor)"),"",L.T("Migration"));if(to==null||to=="")return;int n=profile.ReplaceDevice(from,to);if(n>0)dirty=true;SetTitle();RefreshDeviceChoices();RefreshRows();status.Text=L.T("Migrated ")+n+L.T(" references, including modifiers.");}
  string Prompt(string caption,string text,string title){using(var f=new Form{Text=title,Size=new Size(640,190),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){var label=new Label{Text=caption,AutoSize=false,Bounds=new Rectangle(12,12,610,50)};var field=new TextBox{Text=text,Bounds=new Rectangle(12,65,600,28)};var ok=new Button{Text="OK",DialogResult=DialogResult.OK,Bounds=new Rectangle(435,105,80,30)};var cancel=new Button{Text=L.T("Cancel"),DialogResult=DialogResult.Cancel,Bounds=new Rectangle(525,105,95,30)};f.Controls.AddRange(new Control[]{label,field,ok,cancel});f.AcceptButton=ok;f.CancelButton=cancel;return f.ShowDialog(this)==DialogResult.OK?field.Text:null;}}
  void SelectSchemes(){
   installations=InstallDiscovery.Discover(settings.GameSchemes);
   using(var dialog=new Form{Text=L.T("Game folder"),ClientSize=new Size(850,375),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,BackColor=surface,ForeColor=textColor,Font=Font}){
    var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(15),ColumnCount=1,RowCount=5};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
    layout.RowStyles.Add(new RowStyle(SizeType.Absolute,48));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,64));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,45));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,43));dialog.Controls.Add(layout);
    layout.Controls.Add(new Label{Text=L.T("Choose the game installation used for factory presets and device mappings."),Dock=DockStyle.Fill},0,0);
    var list=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true,BackColor=navy,ForeColor=textColor,IntegralHeight=false};layout.Controls.Add(list,0,1);
    var note=new Label{Dock=DockStyle.Fill,ForeColor=Color.FromArgb(255,184,99),Text=L.T("Installations under the same Windows user share the Bindings folder. Activation affects all installations of the same game generation. Live and Legacy use different preset versions.")};layout.Controls.Add(note,0,2);
    var actions=new FlowLayoutPanel{Dock=DockStyle.Fill};layout.Controls.Add(actions,0,3);
    var footer=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};layout.Controls.Add(footer,0,4);
    var ok=Btn(L.T("Apply"),delegate{},true);var cancel=Btn(L.T("Cancel"),delegate{dialog.Close();});footer.Controls.Add(ok);footer.Controls.Add(cancel);
    Action populate=delegate{list.Items.Clear();foreach(var i in installations)list.Items.Add(i);if(list.Items.Count>0){int idx=installations.FindIndex(i=>string.Equals(i.Schemes,schemes,StringComparison.OrdinalIgnoreCase));list.SelectedIndex=idx>=0?idx:0;}ok.Enabled=list.SelectedItem!=null;};
    actions.Controls.Add(Btn(L.T("Rescan"),delegate{installations=InstallDiscovery.Discover(settings.GameSchemes);populate();}));
    actions.Controls.Add(Btn(L.T("Browse..."),delegate{using(var d=new FolderBrowserDialog{Description=L.T("Select the game root, Products folder, or ControlSchemes folder"),SelectedPath=schemes??""})if(d.ShowDialog(dialog)==DialogResult.OK){var found=InstallDiscovery.FromRoot(d.SelectedPath,L.T("Manual"));if(found.Count==0){MessageBox.Show(dialog,L.T("No valid ControlSchemes folder found."),L.T("Game folder"));return;}foreach(var i in found)if(!installations.Any(x=>string.Equals(x.Schemes,i.Schemes,StringComparison.OrdinalIgnoreCase)))installations.Add(i);populate();list.SelectedItem=installations.First(i=>string.Equals(i.Schemes,found[0].Schemes,StringComparison.OrdinalIgnoreCase));}}));
    list.SelectedIndexChanged+=delegate{ok.Enabled=list.SelectedItem!=null;};
    ok.Click+=delegate{var choice=list.SelectedItem as GameInstallation;if(choice==null)return;bool changed=schemes!=choice.Schemes;
      if(changed&&(profile==null||(choice.Major!=0&&PresetManager.Major(profile)!=choice.Major))){if(!ConfirmDiscard())return;var next=PresetManager.FindSource(bindingsFolder,choice.Schemes,choice.Major);if(next==null){MessageBox.Show(dialog,L.T("No matching preset found. Open a compatible preset manually."),L.T("Game folder"));}else LoadProfile(next);}
      installation=choice;schemes=choice.Schemes;settings.GameSchemes=schemes;settings.Save();mapping=GamePaths.Mapping(schemes);LoadKeyNames();RefreshDevices();SetTitle();status.Text=L.T("Mapping loaded from ")+schemes;dialog.DialogResult=DialogResult.OK;dialog.Close();
    };dialog.CancelButton=cancel;dialog.AcceptButton=ok;populate();dialog.ShowDialog(this);
   }
  }
  void ShowBindFinder(){
   if(profile==null){MessageBox.Show(this,L.T("No profile loaded"),L.T("Bind Finder"),MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
   if(capturing)CancelCapture(L.T("Capture cancelled."));
   bool wasRunning=timer.Enabled;timer.Stop();
   try{using(var dialog=new FinderDialog(profile,input,mapping,KeyCode,teal,navy,surface,textColor)){if(dialog.ShowDialog(this)==DialogResult.OK&&dialog.SelectedMatch!=null)NavigateToBindMatch(dialog.SelectedMatch);}}
   finally{if(wasRunning)timer.Start();}
  }
  void NavigateToBindMatch(BindMatch match){
   if(profile==null||match==null||match.Action==null||match.Slot==null||match.Action.ParentNode!=profile.Root||match.Slot.ParentNode!=match.Action||!Profile.Slots(match.Action).Contains(match.Slot))return;
   if(capturing)CancelCapture(L.T("Capture cancelled."));
   // Show the exact result, even if the previous tree selection or filters would hide it.
   var node=WalkNodes(navigation.Nodes).FirstOrDefault(n=>object.ReferenceEquals(n.Tag,match.Action));
   if(node==null)return;
   tabs.SelectedIndex=0;
   bool oldUpdating=updating;updating=true;
   try{search.Clear();empty.Checked=false;duplicates.Checked=false;navigation.SelectedNode=node;node.EnsureVisible();}
   finally{updating=oldUpdating;}
   RefreshRows();
   var row=grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r=>object.ReferenceEquals(r.Tag,match.Action));
   if(row==null)return;
   grid.CurrentCell=row.Cells[match.Slot.Name=="Secondary"?"secondary":"primary"];row.Selected=true;LoadSelection();
   if(slot.Items.Contains(match.Slot.Name))slot.SelectedItem=match.Slot.Name;
   // Selecting a cell programmatically only opens the editor; no capture or XML edit.
   grid.Focus();
   status.Text=L.T("Binding selected. Click the binding cell to capture a new input, or use the editor.");
  }
  void RefreshDevices(){try{input.Refresh(Handle,mapping);deviceFilter.Items.Clear();deviceFilter.Items.Add(L.T("All devices"));foreach(var d in input.Devices)deviceFilter.Items.Add(d);deviceFilter.SelectedIndex=0;RefreshDeviceChoices();BuildMonitor();status.Text=input.Devices.Count+L.T(" DirectInput controllers detected. Keyboard and mouse are available in the editor.");if(input.Errors.Count>0)status.Text+=" "+input.Errors.Count+L.T(" errors.");}catch(Exception e){deviceSummary.Text="DirectInput: "+e.Message;status.Text=deviceSummary.Text;}}
  void BuildMonitor(){monitor.Rows.Clear();foreach(var d in input.Devices){if(deviceFilter.SelectedIndex>0&&deviceFilter.SelectedItem!=d)continue;foreach(var o in d.Objects){int i=monitor.Rows.Add(d.ToString(),o.Kind=="Pulsante"?L.T("Button"):o.Kind=="Asse"?L.T("Axis"):o.Kind,o.Name,o.Key,o.Display);monitor.Rows[i].Tag=o;}}
   deviceSummary.Text=input.Devices.Count==0?L.T("No DirectInput controllers detected. Connect devices and refresh."):string.Join("  •  ",input.Devices.Select(d=>d.Name+" ["+d.EliteId+"] "+d.Status).ToArray());}
  void Poll(){try{
   foreach(var d in input.Devices)d.Poll();
   if(++pollCount%30==0)RefreshActivation();
   if(pollCount%4==0&&tabs.SelectedIndex==1){foreach(DataGridViewRow row in monitor.Rows){var o=row.Tag as InputObject;if(o!=null){row.Cells[4].Value=o.Display;row.Cells[4].Style.ForeColor=o.Kind=="Pulsante"&&o.Value>0?teal:textColor;}}if(input.Devices.Count>0)deviceSummary.Text=string.Join("  |  ",input.Devices.Select(d=>d.Name+" ["+d.EliteId+"] "+d.Status).ToArray());}
   if(tabs.SelectedIndex==0)UpdateAxisPreview();
   if(capturing){if(DateTime.Now>captureDeadline){CancelCapture(L.T("Capture timed out. No binding changed."));return;}
    if(captureAxis){
     Controller bestDevice=null;InputObject best=null;double strongest=0;
     foreach(var d in input.Devices)foreach(var o in d.Objects)if(o.Kind=="Asse"&&o.Initialized&&o.Key!=""&&o.Max>o.Min){double movement=Math.Abs((double)o.Value-o.Baseline)/((double)o.Max-o.Min);if(movement>strongest){strongest=movement;best=o;bestDevice=d;}}
     if(best!=null&&strongest>=0.12){FinishCapture(bestDevice.EliteId,best.Key);return;}
    }else foreach(var d in input.Devices)foreach(var o in d.Objects){string k=o.Captured(false);if(k!=null){FinishCapture(d.EliteId,k);return;}}
   }
   }catch(Exception e){if(capturing)CancelCapture(L.T("Capture cancelled."));timer.Stop();status.Text=L.T("Monitor paused: ")+e.Message;}}
  XmlElement BindingCell(int row,int column){
   if(row<0||column<0||row>=grid.Rows.Count||column>=grid.Columns.Count)return null;
   var action=grid.Rows[row].Tag as XmlElement;if(action==null)return null;
   string name=grid.Columns[column].Name;
   return name=="primary"?action["Binding"]??action["Primary"]:name=="secondary"?action["Secondary"]:null;
  }
  void GridBindingClick(object sender,DataGridViewCellMouseEventArgs e){
   if(e.Button!=MouseButtons.Left||updating)return;var target=BindingCell(e.RowIndex,e.ColumnIndex);if(target==null)return;
   BeginDirectCapture(target,grid.Rows[e.RowIndex].Cells[e.ColumnIndex]);
  }
  void BeginDirectCapture(XmlElement target,DataGridViewCell cell){
   if(capturing)CancelCapture(L.T("Capture cancelled."));if(target==null||cell==null||profile==null||target.OwnerDocument!=profile.Doc)return;
   selected=(XmlElement)target.ParentNode;grid.CurrentCell=cell;LoadSelection();if(slot.Items.Contains(target.Name))slot.SelectedItem=target.Name;
   directCapture=true;directAction=(XmlElement)target.ParentNode;directSlot=target;directCell=cell;
   oldCellValue=cell.Value;oldCellStyle=cell.Style.Clone();cell.Value=target.Name=="Binding"?L.T("Move axis..."):L.T("Press button...");
   cell.Style.BackColor=Color.FromArgb(96,76,37);cell.Style.ForeColor=Color.FromArgb(255,210,135);cell.Style.SelectionBackColor=Color.FromArgb(96,76,37);cell.Style.SelectionForeColor=Color.FromArgb(255,210,135);
   Arm(false,target.Name=="Binding");grid.Focus();
   status.Text=captureAxis?L.T("Move the desired controller axis. Esc cancels (15 s)."):L.T("Press a controller button or key; for mouse, click this cell again. Esc cancels (15 s).");
  }
  // Focused in-place capture; consume the mouse press/release pair so it cannot re-arm a cell.
  public bool PreFilterMessage(ref Message m){
   if(swallowedMouseUp!=0&&m.Msg==swallowedMouseUp){swallowedMouseUp=0;return true;}
   if(!directCapture||!capturing)return false;
   if(m.Msg==0x100||m.Msg==0x104){if((m.LParam.ToInt64()&0x40000000L)!=0)return true;var keyCode=(Keys)(int)m.WParam;if(keyCode==Keys.Escape){CancelCapture(L.T("Capture cancelled. No binding changed."));return true;}if(!captureAxis){string id=KeyCode(keyCode);if(id!=null)FinishCapture("Keyboard",id);}return true;}
   if(MouseDownMessages.Contains(m.Msg)||m.Msg==0x20A){
    var hit=grid.HitTest(grid.PointToClient(Cursor.Position).X,grid.PointToClient(Cursor.Position).Y);
    bool same=directCell!=null&&hit.RowIndex==directCell.RowIndex&&hit.ColumnIndex==directCell.ColumnIndex&&grid.RectangleToScreen(grid.ClientRectangle).Contains(Cursor.Position);
    if(!same){CancelCapture(L.T("Capture cancelled. No binding changed."));return false;}
    if(m.Msg==0x20A){short delta=(short)((m.WParam.ToInt64()>>16)&65535);FinishCapture("Mouse",captureAxis?"Mouse_ZAxis":delta>0?"Neg_Mouse_ZAxis":"Pos_Mouse_ZAxis");return true;}
    if(!captureAxis){string id=m.Msg==0x201?"Mouse_1":m.Msg==0x204?"Mouse_2":m.Msg==0x207?"Mouse_3":((m.WParam.ToInt64()>>16)&65535)==1?"Mouse_4":"Mouse_5";swallowedMouseUp=m.Msg+1;FinishCapture("Mouse",id);}return true;
   }
   return false;
  }
  void Arm(bool mod,bool axis){captureModifier=mod;captureAxis=axis;capturing=true;captureDeadline=DateTime.Now.AddSeconds(15);foreach(var d in input.Devices){d.Poll();foreach(var o in d.Objects){o.Baseline=o.Value;o.Previous=o.Value;}}capture.Text=L.T("Waiting...");}
  void StartCapture(){BeginCapture(false);}
  void BeginCapture(bool mod){if(selected==null||!Profile.Slots(selected).Any(x=>x.Name==SlotName))return;if(capturing)CancelCapture(L.T("Capture cancelled."));Arm(mod,!mod&&SlotName=="Binding");status.Text=captureAxis?L.T("Move the desired axis (15 s, Esc cancels)."):L.T("Press a button or key (15 s, Esc cancels).");CaptureOverlay();}
  string RangeSetting(XmlElement action){
   if(action==null)return "";string n=action.Name=="ThrottleAxis"?"ThrottleRange":action.Name=="DriveSpeedAxis"?"BuggyThrottleRange":action.Name=="MoveFreeCamY"?"ThrottleRangeFreeCam":"";
   return n!=""&&profile.Root[n]!=null?ControlCatalog.Value(profile.Root[n]):"";
  }
  void UpdateAxisPreview(){
   bool show=selected!=null&&selected["Binding"]!=null;axisPreview.Visible=show;if(!show)return;
   var bound=selected["Binding"];bool editingBinding=SlotName=="Binding";
   string dev=editingBinding?device.Text:bound.GetAttribute("Device"),k=editingBinding?key.Text:bound.GetAttribute("Key");
   double dz=0;var dn=selected["Deadzone"];if(dn!=null)double.TryParse(dn.GetAttribute("Value"),NumberStyles.Float,CultureInfo.InvariantCulture,out dz);
   if(editingBinding&&deadzone.Enabled)dz=(double)deadzone.Value;
   else if(SlotName=="Deadzone"){double draft;if(double.TryParse(key.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out draft))dz=draft;}
   bool inv=editingBinding&&invert.Enabled?invert.Checked:selected["Inverted"]!=null&&selected["Inverted"].GetAttribute("Value")=="1";
   if(SlotName=="Inverted")inv=key.Text==L.T("Inverted")||key.Text=="1";
   string range=RangeSetting(selected);bool forwardOnly=range.IndexOf("ForewardOnly",StringComparison.OrdinalIgnoreCase)>=0||range.IndexOf("ForwardOnly",StringComparison.OrdinalIgnoreCase)>=0;
   var matches=input.Devices.Where(d=>string.Equals(d.EliteId,dev,StringComparison.OrdinalIgnoreCase)).SelectMany(d=>d.Objects.Where(o=>o.Kind=="Asse"&&o.Key==k&&o.Initialized&&o.Max>o.Min)).ToArray();
   bool ready=dev!="{NoDevice}"&&k!=""&&matches.Length==1;string detail=k==""||dev=="{NoDevice}"?L.T("Assign an axis to enable live testing."):matches.Length>1?L.T("Multiple devices share this axis ID."):dev=="Mouse"?L.T("Mouse axis: live preview unavailable."):L.T("Assigned controller axis unavailable.");
   double raw=ready?AxisMath.Normalize(matches[0].Value,matches[0].Min,matches[0].Max):0;
   axisPreview.UpdateSample(ready,raw,dz,inv,forwardOnly,detail);
  }
  Form overlay;
  void CaptureOverlay(){if(overlay!=null){overlay.Close();overlay=null;}overlay=new Form{Text=L.T("Input capture"),FormBorderStyle=FormBorderStyle.FixedToolWindow,StartPosition=FormStartPosition.CenterParent,Size=new Size(370,170),KeyPreview=true,ShowInTaskbar=false,BackColor=paper};var l=new Label{Text=captureAxis?L.T("Move a controller axis.\nESC to cancel."):L.T("Press a button or key.\nClick here to capture a mouse button.\nESC to cancel."),Dock=DockStyle.Fill,ForeColor=textColor,TextAlign=ContentAlignment.MiddleCenter,Font=new Font("Segoe UI",11)};overlay.Controls.Add(l);overlay.KeyDown+=OnCaptureKey;overlay.MouseDown+=MouseCapture;l.MouseDown+=MouseCapture;overlay.MouseWheel+=WheelCapture;l.MouseWheel+=WheelCapture;overlay.FormClosed+=delegate{overlay=null;if(capturing)CancelCapture(L.T("Capture cancelled."));};overlay.Show(this);overlay.Focus();}
  void MouseCapture(object sender,MouseEventArgs e){if(!capturing||captureAxis)return;string k=e.Button==MouseButtons.Left?"Mouse_1":e.Button==MouseButtons.Right?"Mouse_2":e.Button==MouseButtons.Middle?"Mouse_3":e.Button==MouseButtons.XButton1?"Mouse_4":e.Button==MouseButtons.XButton2?"Mouse_5":null;if(k!=null)FinishCapture("Mouse",k);}
  void WheelCapture(object sender,MouseEventArgs e){if(capturing)FinishCapture("Mouse",captureAxis?"Mouse_ZAxis":e.Delta>0?"Neg_Mouse_ZAxis":"Pos_Mouse_ZAxis");}
  void OnCaptureKey(object sender,KeyEventArgs e){if(!capturing)return;e.Handled=true;e.SuppressKeyPress=true;if(e.KeyCode==Keys.Escape){CancelCapture(L.T("Capture cancelled."));return;}if(captureAxis)return;string k=KeyCode(e.KeyCode);if(k!=null)FinishCapture("Keyboard",k);}
  string KeyCode(Keys k){if(k>=Keys.A&&k<=Keys.Z||k>=Keys.F1&&k<=Keys.F24)return "Key_"+k;if(k>=Keys.D0&&k<=Keys.D9)return "Key_"+((int)k-(int)Keys.D0);if(k>=Keys.NumPad0&&k<=Keys.NumPad9)return "Key_Numpad_"+((int)k-(int)Keys.NumPad0);switch(k){case Keys.Space:return "Key_Space";case Keys.Return:return "Key_Enter";case Keys.Back:return "Key_Backspace";case Keys.Tab:return "Key_Tab";case Keys.Up:case Keys.Down:case Keys.Left:case Keys.Right:return "Key_"+k+"Arrow";case Keys.ControlKey:case Keys.LControlKey:return "Key_LeftControl";case Keys.RControlKey:return "Key_RightControl";case Keys.ShiftKey:case Keys.LShiftKey:return "Key_LeftShift";case Keys.RShiftKey:return "Key_RightShift";case Keys.Menu:case Keys.LMenu:return "Key_LeftAlt";case Keys.RMenu:return "Key_RightAlt";case Keys.Oemcomma:return "Key_Comma";case Keys.OemPeriod:return "Key_Period";case Keys.OemOpenBrackets:return "Key_LeftBracket";case Keys.OemCloseBrackets:return "Key_RightBracket";case Keys.OemMinus:return "Key_Minus";case Keys.Oemplus:return "Key_Equals";case Keys.Home:case Keys.End:case Keys.Delete:case Keys.Insert:return "Key_"+k;case Keys.Prior:return "Key_PageUp";case Keys.Next:return "Key_PageDown";default:return null;}}
  void FinishCapture(string dev,string k){
   if(!capturing)return;
   if(directCapture){var target=directSlot;var action=directAction;string name=target.Name;
    // The slot and action are frozen when clicked; direct capture replaces the combination only.
    CancelCapture(L.T("Captured: ")+dev+":"+k);
    if(profile==null||action.ParentNode!=profile.Root||target.ParentNode!=action)return;
    try{Profile.Set(target,dev,k,new string[0]);dirty=true;selected=action;SetTitle();RefreshDeviceChoices();RefreshRows();foreach(DataGridViewRow row in grid.Rows)if(object.ReferenceEquals(row.Tag,action)){grid.CurrentCell=row.Cells[name=="Secondary"?"secondary":"primary"];break;}if(slot.Items.Contains(name))slot.SelectedItem=name;status.Text=L.T("Assigned ")+dev+":"+k+L.T(" to ")+ControlCatalog.Label(action)+" ("+name+L.T("). Save as to write the file.");}catch(Exception e){Error(e);}return;
   }
   bool mod=captureModifier;CancelCapture(L.T("Captured: ")+dev+":"+k+L.T(" (click Apply)"));
   if(mod){string entry=dev+":"+k;if(!mods.Lines.Contains(entry))mods.Text=(mods.Text.Trim()==""?"":mods.Text.Trim()+Environment.NewLine)+entry;}else{device.Text=dev;key.Text=k;}
   UpdateAxisPreview();
  }
  void CancelCapture(string message){
   capturing=false;directCapture=false;
   if(directCell!=null&&directCell.DataGridView==grid){directCell.Value=oldCellValue;if(oldCellStyle!=null)directCell.Style=oldCellStyle;}
   directCell=null;directSlot=null;directAction=null;oldCellStyle=null;oldCellValue=null;
   capture.Text=L.T("Capture input");if(overlay!=null){var f=overlay;overlay=null;f.Close();}status.Text=message;
  }
  void Error(Exception e){status.Text=e.Message;MessageBox.Show(this,e.Message,"ACFS Binding Manager",MessageBoxButtons.OK,MessageBoxIcon.Error);}
  void HandleClosing(object sender,FormClosingEventArgs e){if(capturing)CancelCapture(L.T("Capture cancelled."));if(!ConfirmDiscard()){e.Cancel=true;return;}timer.Stop();input.Dispose();}
 }
 public static class Program {
  [STAThread] public static void Main(string[] args){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new MainForm(args.Length>0?args[0]:null));}
 }
}







