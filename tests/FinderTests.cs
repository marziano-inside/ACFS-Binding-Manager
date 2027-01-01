// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 ACFS Binding Manager contributors
using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Reflection;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Xml;
using EliteBindingManager;
class FinderTests {
 static void Check(bool success,string msg){if(!success)throw new Exception(msg);Console.WriteLine("OK "+msg);}
 static BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static void Call(FinderDialog f,string m,params object[] args){typeof(FinderDialog).GetMethod(m,flags).Invoke(f,args);}
 static T Field<T>(FinderDialog f,string n){return (T)typeof(FinderDialog).GetField(n,flags).GetValue(f);}
 [STAThread] static void Main(string[] args){
  var xml=new XmlDocument();xml.LoadXml(@"<Root PresetName='Demo Finder' MajorVersion='4' MinorVersion='2'>
   <UI_Select><Primary Device='DEMO0001' Key='Joy_7'/><Secondary Device='Keyboard' Key='Key_E'/></UI_Select>
   <PrimaryFire><Primary Device='DEMO0001' Key='Joy_7'/><Secondary Device='DEMO0002' Key='Joy_7'/></PrimaryFire>
   <HumanoidPrimaryInteractButton><Primary Device='Keyboard' Key='Key_Q'><Modifier Device='DEMO0001' Key='Joy_7'/></Primary><Secondary Device='{NoDevice}' Key=''/></HumanoidPrimaryInteractButton>
   <BuggyPrimaryFireButton><Primary Device='1234ABCD' Key='Joy_7'/></BuggyPrimaryFireButton>
   <YawAxisRaw><Binding Device='DEMO0001' Key='Joy_RZAxis'/></YawAxisRaw>
   <CycleNextPanel><Primary Device='DEMO0001' Key='Pos_Joy_RZAxis'/></CycleNextPanel>
   <CyclePreviousPanel><Primary Device='DEMO0001' Key='Neg_Joy_RZAxis'/></CyclePreviousPanel>
   <UI_Back><Primary Device='{NoDevice}' Key='Joy_7'><Modifier Device='DEMO0001' Key='Joy_7'/></Primary></UI_Back>
   </Root>");
  var p=new Profile{Doc=xml};string before=xml.OuterXml;
  L.Language="en";var rows=BindFinder.Find(p,new[]{"demo0001","1234abcd"},"joy_7",false);
  Check(rows.Count==4,"button matches same device and its raw ID across four contexts");
  Check(rows.Select(r=>r.Action.Name).SequenceEqual(new[]{"UI_Select","PrimaryFire","BuggyPrimaryFireButton","HumanoidPrimaryInteractButton"}),"ordered by game contexts; other device excluded");
  Check(rows.Single(r=>r.Modifier).Combination.Contains("DEMO0001:Joy_7 + Keyboard:Key_Q"),"modifier includes complete combination");
  Check(rows.Any(x=>x.Context.Contains("Interface Mode"))&&rows.Any(x=>x.Context.Contains("Weapons"))&&rows.Any(x=>x.Context.Contains("On Foot")),"context includes group and subsection");
  Check(BindFinder.Find(p,new[]{"Keyboard"},"Key_E",false).Single().Slot.Name=="Secondary","secondary key found");
  Check(BindFinder.Find(p,new[]{"DEMO0001"},"Joy_RZAxis",true).Count==3,"full and positive and negative axis directions found");
  Check(BindFinder.Find(p,new[]{"DEMO0001"},"Pos_Joy_RZAxis",false).Single().Action.Name=="CycleNextPanel","directional input exact when not searching complete axis");
  Check(!BindFinder.Find(p,new[]{"DEMO0001"},"Joy_99",false).Any(),"unknown input returns empty result");
  Check(xml.OuterXml==before,"finder is read-only");
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  using(var di=new DI()){
   var d=new Controller{EliteId="DEMO0001",RawId="1234ABCD",Name="Demo controller"};var button=new InputObject{Kind="Pulsante",Key="Joy_7",Initialized=true,Value=0};var axis=new InputObject{Kind="Asse",Key="Joy_RZAxis",Min=-1000,Max=1000,Initialized=true,Value=0};d.Objects.Add(button);d.Objects.Add(axis);di.Devices.Add(d);
   using(var f=new FinderDialog(p,di,new Dictionary<string,string>{{"1234ABCD","DEMO0001"}},k=>k==Keys.E?"Key_E":null,Color.Orange,Color.Black,Color.FromArgb(33,43,47),Color.White)){
    f.Show();Application.DoEvents();Check(Field<bool>(f,"listening"),"dialog begins listening automatically");
    button.Previous=0;button.Value=1;Call(f,"PollInput");var g=Field<DataGridView>(f,"results");Check(g.Rows.Count==4&&!Field<bool>(f,"listening"),"controller event populates all matches and stops capture");
    Call(f,"Arm",true);Check(g.Rows.Count==0,"new capture clears previous results");axis.Value=600;Call(f,"PollInput");Check(g.Rows.Count==3,"axis movement finds directional and analog uses");
    Call(f,"Arm",false);f.Activate();Application.DoEvents();var keyMessage=Message.Create(f.Handle,0x100,(IntPtr)Keys.E,IntPtr.Zero);if(Form.ActiveForm==f){Check(f.PreFilterMessage(ref keyMessage),"keyboard input captured by real message filter");}else{Call(f,"ShowMatches","Keyboard","Key_E",false,null);Console.WriteLine("INFO keyboard filter focus unavailable; query tested directly");}Check(g.Rows.Count==1&&Convert.ToString(g.Rows[0].Cells["slot"].Value)=="Secondary","keyboard result displays assignment slot");
    Call(f,"Arm",false);Call(f,"ShowMatches","Keyboard","Key_F24",false,null);Check(g.Rows.Count==0&&Field<Label>(f,"resultLabel").Text.Contains("No assignments found."),"unassigned input clearly reported");
    Call(f,"Arm",false);typeof(FinderDialog).GetField("deadline",flags).SetValue(f,DateTime.Now.AddSeconds(-1));Call(f,"PollInput");Check(!Field<bool>(f,"listening"),"capture timeout stops listening");
    Check(xml.OuterXml==before,"UI queries never modify bindings");f.Close();
   }
   foreach(string lang in new[]{"it","de"}){
    L.Language=lang;var m=BindFinder.Find(p,new[]{"DEMO0001"},"Joy_7",false).First();
    Check(m.Command==ControlCatalog.Label(m.Action)&&m.Context!=ControlCatalog.Path(m.Action),"context localized, commands remain English "+lang);
   }
  }
  string file=Path.Combine(args[0],"DemoFinder-"+Guid.NewGuid().ToString("N")+".binds");xml.Save(file);
  using(var f=new MainForm(file,args[0],new AppSettings{Language="it"})){
   f.Show();Application.DoEvents();var mainType=typeof(MainForm);
   bool hasBrand=mainType.Assembly.GetManifestResourceNames().Contains("BrandLogo");
   var logo=f.Controls.Find("SquadronLogo",true).OfType<PictureBox>().Single();
   Check((logo.Image!=null)==hasBrand,"window logo matches compiled branding");
   var alien=(Button)mainType.GetField("alienButton",flags).GetValue(f);
   Check((alien.Image!=null)==hasBrand,"Marziano icon matches compiled branding");
   var loaded=(Profile)mainType.GetField("profile",flags).GetValue(f);
   var nav=(TreeView)mainType.GetField("navigation",flags).GetValue(f);
   var grid=(DataGridView)mainType.GetField("grid",flags).GetValue(f);
   var slot=(ComboBox)mainType.GetField("slot",flags).GetValue(f);
   var search=(TextBox)mainType.GetField("search",flags).GetValue(f);
   var empty=(CheckBox)mainType.GetField("empty",flags).GetValue(f);
   var duplicates=(CheckBox)mainType.GetField("duplicates",flags).GetValue(f);
   var tabs=(TabControl)mainType.GetField("tabs",flags).GetValue(f);
   string original=loaded.Doc.OuterXml;
   search.Text="unrelated search";empty.Checked=true;duplicates.Checked=true;tabs.SelectedIndex=1;
   using(var t=new Timer{Interval=100}){
    t.Tick+=delegate{var finder=Application.OpenForms.OfType<FinderDialog>().FirstOrDefault();if(finder==null)return;t.Stop();
      Call(finder,"ShowMatches","Keyboard","Key_E",false,null);var result=Field<DataGridView>(finder,"results");
      typeof(DataGridView).GetMethod("OnCellMouseClick",flags).Invoke(result,new object[]{new DataGridViewCellMouseEventArgs(1,0,10,5,new MouseEventArgs(MouseButtons.Left,1,10,5,0))});
    };t.Start();mainType.GetMethod("ShowBindFinder",flags).Invoke(f,null);
   }
   Check(tabs.SelectedIndex==0&&object.ReferenceEquals(nav.SelectedNode.Tag,loaded.Root["UI_Select"]),"click result returns to exact editor command from another tab");
   Check(Convert.ToString(slot.SelectedItem)=="Secondary"&&grid.CurrentCell.OwningColumn.Name=="secondary","secondary assignment selected exactly");
   Check(search.Text==""&&!empty.Checked&&!duplicates.Checked,"filters hiding result are cleared");
   Check(!(bool)mainType.GetField("capturing",flags).GetValue(f)&&!(bool)mainType.GetField("dirty",flags).GetValue(f)&&loaded.Doc.OuterXml==original,"navigation does not capture or edit any binding");
   var axis=BindFinder.Find(loaded,new[]{"DEMO0001"},"Joy_RZAxis",true).Single(m=>m.Action.Name=="YawAxisRaw");
   mainType.GetMethod("NavigateToBindMatch",flags).Invoke(f,new object[]{axis});
   Check(Convert.ToString(slot.SelectedItem)=="Binding"&&object.ReferenceEquals(nav.SelectedNode.Tag,axis.Action),"analog axis selects Binding slot");
   var modifier=BindFinder.Find(loaded,new[]{"DEMO0001"},"Joy_7",false).Single(m=>m.Modifier);
   mainType.GetMethod("NavigateToBindMatch",flags).Invoke(f,new object[]{modifier});
   Check(Convert.ToString(slot.SelectedItem)=="Primary"&&object.ReferenceEquals(nav.SelectedNode.Tag,modifier.Action)&&((TextBox)mainType.GetField("mods",flags).GetValue(f)).Text.Contains("DEMO0001:Joy_7"),"modifier opens its owning binding and modifier editor");
   Check(loaded.Doc.OuterXml==original,"all navigation remains read-only");
   var swap=(Button)mainType.GetField("swapBindings",flags).GetValue(f);
   Check(swap.Enabled&&swap.Text=="Scambia primario / secondario","swap enabled and localized for selected digital command");
   string oldPrimary=modifier.Action["Primary"].OuterXml,oldSecondary=modifier.Action["Secondary"].OuterXml;
   string diskBefore=File.ReadAllText(file);swap.PerformClick();Application.DoEvents();
   Check(Profile.Describe(modifier.Action["Secondary"]).Contains("Joy_7")&&Convert.ToString(grid.CurrentRow.Cells[3].Value)==Profile.Describe(modifier.Action["Secondary"]),"swap button moves modifier and refreshes grid");
   Check((bool)mainType.GetField("dirty",flags).GetValue(f)&&File.ReadAllText(file)==diskBefore,"swap marks profile dirty without touching disk");
   swap.PerformClick();Application.DoEvents();Check(modifier.Action["Primary"].OuterXml==oldPrimary&&modifier.Action["Secondary"].OuterXml==oldSecondary,"second click restores original slots");
   mainType.GetMethod("NavigateToBindMatch",flags).Invoke(f,new object[]{axis});Check(!swap.Enabled,"swap disabled for analog axis");
   mainType.GetField("dirty",flags).SetValue(f,false);f.Close();
  }
 }
}

