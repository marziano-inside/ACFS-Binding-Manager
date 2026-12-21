// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 ACFS Binding Manager contributors
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Xml;

namespace EliteBindingManager {
 public sealed class BindMatch {
  public XmlElement Action, Slot;
  public bool Modifier;
  public string Context {get{return string.Join(" / ",ControlCatalog.Path(Action).Split('/').Select(L.T).ToArray());}}
  public string Command {get{return ControlCatalog.Label(Action);}}
  public string Assignment {get{return L.T(Slot.Name=="Binding"?"Axis":ControlCatalog.PropertyLabel(Slot.Name));}}
  public string Role {get{return L.T(Modifier?"Modifier":"Assigned input");}}
  public string Combination {get{return Profile.Describe(Slot);}}
 }
 public static class BindFinder {
  static string AxisKey(string k){if(k.StartsWith("Pos_",StringComparison.OrdinalIgnoreCase)||k.StartsWith("Neg_",StringComparison.OrdinalIgnoreCase))return k.Substring(4);return k;}
  public static List<BindMatch> Find(Profile profile,IEnumerable<string> devices,string key,bool axis){
   if(profile==null||string.IsNullOrEmpty(key))return new List<BindMatch>();
   var ids=new HashSet<string>(devices.Where(s=>!string.IsNullOrWhiteSpace(s)),StringComparer.OrdinalIgnoreCase);
   Func<XmlElement,bool> matches=e=>ids.Contains(e.GetAttribute("Device"))&&string.Equals(axis?AxisKey(e.GetAttribute("Key")):e.GetAttribute("Key"),axis?AxisKey(key):key,StringComparison.OrdinalIgnoreCase);
   var result=new List<BindMatch>();
   foreach(var a in profile.Actions)foreach(var slot in Profile.Slots(a).Where(Profile.Bound)){
    if(matches(slot))result.Add(new BindMatch{Action=a,Slot=slot});
    if(slot.ChildNodes.OfType<XmlElement>().Any(e=>e.Name=="Modifier"&&matches(e)))result.Add(new BindMatch{Action=a,Slot=slot,Modifier=true});
   }
   return result.OrderBy(m=>{int i=Array.IndexOf(ControlCatalog.Paths,ControlCatalog.Path(m.Action));return i<0?int.MaxValue:i;}).ThenBy(m=>ControlCatalog.Path(m.Action)).ThenBy(m=>m.Command).ThenBy(m=>m.Slot.Name).ThenBy(m=>m.Modifier).ToList();
  }
 }
 public sealed class FinderDialog : Form, IMessageFilter {
  readonly Profile profile; readonly DI input; readonly Func<Keys,string> keyCode;
  readonly Dictionary<string,string> mapping; readonly Color accent,navy,surface,textColor;
  readonly DataGridView results=new DataGridView(); readonly Label pad=new Label(),resultLabel=new Label();
  public BindMatch SelectedMatch {get;private set;}
  readonly Timer poll=new Timer{Interval=35}; bool listening,axisMode,filterAdded; DateTime deadline;
  public FinderDialog(Profile p,DI di,Dictionary<string,string> map,Func<Keys,string> keyboard,Color color,Color dark,Color panel,Color foreground){
   profile=p;input=di;mapping=map;keyCode=keyboard;accent=color;navy=dark;surface=panel;textColor=foreground;
   Text=L.T("Bind Finder");ClientSize=new Size(1110,590);MinimumSize=new Size(850,450);StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.Sizable;MaximizeBox=true;MinimizeBox=false;ShowInTaskbar=false;KeyPreview=true;BackColor=surface;ForeColor=textColor;Font=new Font("Segoe UI",10);
   var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(16),ColumnCount=1,RowCount=7};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   foreach(int h in new[]{32,48,82,42})layout.RowStyles.Add(new RowStyle(SizeType.Absolute,h));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,42));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,43));Controls.Add(layout);
   layout.Controls.Add(new Label{Text=L.T("Find every use of a physical input"),Dock=DockStyle.Fill,Font=new Font("Segoe UI",14,FontStyle.Bold)},0,0);
   var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};
   buttons.Controls.Add(Button(L.T("Listen for button / key"),delegate{Arm(false);},true));buttons.Controls.Add(Button(L.T("Listen for axis"),delegate{Arm(true);},false));
   buttons.Controls.Add(new Label{Text=L.T("Profile: ")+profile.Name,AutoSize=true,Margin=new Padding(15,9,3,3),ForeColor=textColor});layout.Controls.Add(buttons,0,1);
   pad.Dock=DockStyle.Fill;pad.BackColor=navy;pad.ForeColor=accent;pad.TextAlign=ContentAlignment.MiddleCenter;pad.BorderStyle=BorderStyle.FixedSingle;pad.Font=new Font("Segoe UI",11,FontStyle.Bold);pad.Cursor=Cursors.Hand;layout.Controls.Add(pad,0,2);pad.MouseDown+=MouseInput;pad.MouseWheel+=WheelInput;
   resultLabel.Dock=DockStyle.Fill;resultLabel.TextAlign=ContentAlignment.MiddleLeft;resultLabel.Font=new Font("Segoe UI",10,FontStyle.Bold);resultLabel.ForeColor=accent;layout.Controls.Add(resultLabel,0,3);
   results.Dock=DockStyle.Fill;results.ReadOnly=true;results.AllowUserToAddRows=false;results.AllowUserToDeleteRows=false;results.AllowUserToResizeRows=false;results.RowHeadersVisible=false;results.MultiSelect=false;results.SelectionMode=DataGridViewSelectionMode.FullRowSelect;results.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;results.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells;results.BackgroundColor=navy;results.BorderStyle=BorderStyle.FixedSingle;results.GridColor=Color.FromArgb(65,84,86);results.EnableHeadersVisualStyles=false;results.ColumnHeadersDefaultCellStyle.BackColor=navy;results.ColumnHeadersDefaultCellStyle.ForeColor=accent;results.ColumnHeadersHeight=34;results.DefaultCellStyle.BackColor=surface;results.DefaultCellStyle.ForeColor=textColor;results.DefaultCellStyle.SelectionBackColor=Color.FromArgb(62,76,80);results.DefaultCellStyle.SelectionForeColor=Color.White;results.DefaultCellStyle.WrapMode=DataGridViewTriState.True;results.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(27,36,39);
   foreach(var pair in new[]{new[]{"context","Context","190"},new[]{"command","Control","145"},new[]{"slot","Slot","77"},new[]{"role","Role","90"},new[]{"combination","Full binding","220"}}){int i=results.Columns.Add(pair[0],L.T(pair[1]));results.Columns[i].FillWeight=float.Parse(pair[2],System.Globalization.CultureInfo.InvariantCulture);results.Columns[i].SortMode=DataGridViewColumnSortMode.NotSortable;}
   results.CellMouseClick+=delegate(object sender,DataGridViewCellMouseEventArgs e){if(e.Button==MouseButtons.Left)OpenResult(e.RowIndex);};
   results.CellMouseEnter+=delegate(object sender,DataGridViewCellEventArgs e){results.Cursor=e.RowIndex>=0?Cursors.Hand:Cursors.Default;};results.CellMouseLeave+=delegate{results.Cursor=Cursors.Default;};
   results.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter&&results.SelectedRows.Count>0){e.Handled=true;e.SuppressKeyPress=true;OpenResult(results.SelectedRows[0].Index);}};
   layout.Controls.Add(results,0,4);
   layout.Controls.Add(new Label{Text=L.T("Click a result to open its command in the editor. Contexts refer to editor categories. No bindings are changed."),Dock=DockStyle.Fill,ForeColor=textColor,TextAlign=ContentAlignment.MiddleLeft},0,5);
   var footer=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};var close=Button(L.T("Close"),delegate{Close();},false);footer.Controls.Add(close);layout.Controls.Add(footer,0,6);
   poll.Tick+=delegate{try{PollInput();}catch(Exception e){Stop(L.T("Capture cancelled.")+" "+e.Message);}};
   Shown+=delegate{Application.AddMessageFilter(this);filterAdded=true;Arm(false);};
   FormClosed+=delegate{poll.Stop();if(filterAdded){Application.RemoveMessageFilter(this);filterAdded=false;}};
   Deactivate+=delegate{if(listening)Stop(L.T("Capture cancelled (focus lost)."));};
  }
  Button Button(string title,Action action,bool primary){var b=new Button{Text=title,AutoSize=true,Height=34,FlatStyle=FlatStyle.Flat,BackColor=primary?accent:navy,ForeColor=primary?navy:textColor,Padding=new Padding(8,0,8,0),Margin=new Padding(3),Cursor=Cursors.Hand};b.FlatAppearance.BorderColor=accent;b.Click+=delegate{action();};return b;}
  void Arm(bool axis){axisMode=axis;listening=true;results.Rows.Clear();deadline=DateTime.Now.AddSeconds(15);foreach(var d in input.Devices){d.Poll();foreach(var o in d.Objects){o.Baseline=o.Value;o.Previous=o.Value;}}pad.Text=axis?L.T("Move an axis, or scroll here. Esc cancels (15 s)."):L.T("Press a controller button, hat or keyboard key.\nFor mouse buttons or wheel, use this area. Esc cancels (15 s).");resultLabel.Text=L.T("Listening for input...");poll.Start();pad.Focus();}
  void Stop(string message){listening=false;poll.Stop();pad.Text=L.T("Choose a listening mode to find another input.");resultLabel.Text=message;}
  void PollInput(){
   if(!listening)return;if(DateTime.Now>deadline){Stop(L.T("Capture timed out. No binding changed."));return;}
   foreach(var d in input.Devices)d.Poll();
   if(axisMode){Controller bestDevice=null;InputObject best=null;double strongest=0;foreach(var d in input.Devices)foreach(var o in d.Objects)if(o.Kind=="Asse"&&o.Initialized&&!string.IsNullOrEmpty(o.Key)&&o.Max>o.Min){double movement=Math.Abs((double)o.Value-o.Baseline)/((double)o.Max-o.Min);if(movement>strongest){strongest=movement;best=o;bestDevice=d;}}if(best!=null&&strongest>=.12)ShowMatches(bestDevice.EliteId,best.Key,true,bestDevice.RawId);}
   else foreach(var d in input.Devices)foreach(var o in d.Objects){string k=o.Captured(false);if(k!=null){ShowMatches(d.EliteId,k,false,d.RawId);return;}}
  }
  void ShowMatches(string dev,string key,bool axis,string raw=null){
   var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase){dev};if(!string.IsNullOrEmpty(raw))ids.Add(raw);
   if(mapping!=null){string alias;if(mapping.TryGetValue(dev,out alias))ids.Add(alias);if(!string.IsNullOrEmpty(raw)&&mapping.TryGetValue(raw,out alias))ids.Add(alias);}
   var matches=BindFinder.Find(profile,ids,key,axis);
   Stop(dev+":"+key+"  |  "+(matches.Count==0?L.T("No assignments found."):matches.Count+" "+L.T("matching assignments")));
   results.Rows.Clear();foreach(var match in matches){int index=results.Rows.Add(match.Context,match.Command,match.Assignment,match.Role,match.Combination);results.Rows[index].Tag=match;foreach(DataGridViewCell c in results.Rows[index].Cells)c.ToolTipText=Convert.ToString(c.Value);}
   results.ClearSelection();
  }
  void OpenResult(int rowIndex){
   if(listening||rowIndex<0||rowIndex>=results.Rows.Count)return;var match=results.Rows[rowIndex].Tag as BindMatch;if(match==null)return;
   SelectedMatch=match;DialogResult=DialogResult.OK;Close();
  }
  public bool PreFilterMessage(ref Message m){
   if(!listening||Form.ActiveForm!=this)return false;
   if(m.Msg==0x20A&&pad.RectangleToScreen(pad.ClientRectangle).Contains(Cursor.Position)){short delta=(short)((m.WParam.ToInt64()>>16)&65535);ShowMatches("Mouse",axisMode?"Mouse_ZAxis":delta>0?"Neg_Mouse_ZAxis":"Pos_Mouse_ZAxis",axisMode);return true;}
   if(m.Msg!=0x100&&m.Msg!=0x104)return false;
   if((m.LParam.ToInt64()&0x40000000L)!=0)return true;
   Keys k=(Keys)(int)m.WParam;
   if(k==Keys.Escape){Stop(L.T("Capture cancelled."));return true;}if(axisMode)return true;
   bool extended=(m.LParam.ToInt64()&0x01000000L)!=0;
   if(k==Keys.ControlKey)k=extended?Keys.RControlKey:Keys.LControlKey;else if(k==Keys.Menu)k=extended?Keys.RMenu:Keys.LMenu;else if(k==Keys.ShiftKey)k=((m.LParam.ToInt64()>>16)&255)==0x36?Keys.RShiftKey:Keys.LShiftKey;
   string key=keyCode(k);if(key!=null)ShowMatches("Keyboard",key,false);return true;
  }
  void MouseInput(object sender,MouseEventArgs e){if(!listening||axisMode)return;string k=e.Button==MouseButtons.Left?"Mouse_1":e.Button==MouseButtons.Right?"Mouse_2":e.Button==MouseButtons.Middle?"Mouse_3":e.Button==MouseButtons.XButton1?"Mouse_4":e.Button==MouseButtons.XButton2?"Mouse_5":null;if(k!=null)ShowMatches("Mouse",k,false);}
  void WheelInput(object sender,MouseEventArgs e){if(listening)ShowMatches("Mouse",axisMode?"Mouse_ZAxis":e.Delta>0?"Neg_Mouse_ZAxis":"Pos_Mouse_ZAxis",axisMode);}
  protected override void Dispose(bool disposing){if(disposing){if(filterAdded){Application.RemoveMessageFilter(this);filterAdded=false;}poll.Dispose();}base.Dispose(disposing);}
 }
}
