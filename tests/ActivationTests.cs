// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 ACFS Binding Manager contributors
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using EliteBindingManager;
class ActivationTests {
 static BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("OK "+msg);}
 static T Field<T>(MainForm f,string n){return (T)typeof(MainForm).GetField(n,flags).GetValue(f);}
 static void Call(MainForm f,string n,params object[] args){typeof(MainForm).GetMethod(n,flags).Invoke(f,args);}
 [STAThread] static void Main(string[] args){
  string folder=Path.Combine(args[1],"activation-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
  string backup=Path.Combine(folder,"backups"),external=Path.Combine(folder,"external");Directory.CreateDirectory(external);
  string start=Path.Combine(folder,"StartPreset.4.start");string generic=string.Join("\n",Enumerable.Repeat("GenericJoystick",4));File.WriteAllText(start,generic);
  var source=Profile.Load(args[0]);string old=source.Doc.OuterXml;
  var named=PresetManager.CreateCopy(source,folder,null,"Test HOTAS");
  var settings=new AppSettings{Language="it",ActivateNew=true,BackupDirectory=backup};
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  using(var f=new MainForm(named.FilePath,folder,settings)){
   f.Show();Application.DoEvents();Field<Timer>(f,"timer").Stop();
   var label=Field<Label>(f,"activeLabel");var status=Field<Label>(f,"status");var p=Field<Profile>(f,"profile");
   Check(label.Text.Contains("GenericJoystick"),"indicator reads actual file, not open profile");
   Check(Field<Button>(f,"activateButton").Enabled,"manual activation enabled on named local preset");
   p.Root["CycleNextPanel"]["Secondary"].SetAttribute("Key","Key_F5");
   Call(f,"CompleteSave",p.FilePath,p.Name,true,settings.ActivateNew,false);
   string expected=string.Join("\n",Enumerable.Repeat(p.Name,4));
   Check(File.ReadAllBytes(start).SequenceEqual(System.Text.Encoding.UTF8.GetBytes(expected)),"save activates all four Live categories with exact LF, no BOM or trailing newline");
   Check(Profile.Load(p.FilePath).Root["CycleNextPanel"]["Secondary"].GetAttribute("Key")=="Key_F5","binding changes persisted before activation");
   Check(label.Text.Contains(p.Name)&&status.Text.Contains("Attivazione verificata"),"verified activation shown in Italian");
   Check(File.ReadAllText(Directory.GetFiles(backup,"StartPreset.4.start.backup-*").Single())==generic,"selection backed up to preferred folder");
   int count=Directory.GetFiles(backup,"StartPreset.4.start.backup-*").Length;
   Call(f,"CompleteSave",p.FilePath,p.Name,false,true,false);
   Check(Directory.GetFiles(backup,"StartPreset.4.start.backup-*").Length==count,"re-activating already selected preset is idempotent");
   File.WriteAllText(start,generic);Call(f,"RefreshActivation");Check(label.Text.Contains("GenericJoystick"),"external game selection refreshes indicator");
   Call(f,"CompleteSave",p.FilePath,p.Name,false,settings.ActivateNew,false);Check(File.ReadAllText(start)==expected,"save without changes still activates");
   settings.ActivateNew=false;File.WriteAllText(start,generic);
   Call(f,"CompleteSave",p.FilePath,p.Name,true,settings.ActivateNew,false);Check(File.ReadAllText(start)==generic,"automatic activation off leaves selection unchanged");
   Call(f,"CompleteSave",p.FilePath,p.Name,false,true,false);Check(File.ReadAllText(start)==expected,"manual activation works with automatic option off");
   settings.ActivateNew=true;
   string next=Path.Combine(folder,"Second HOTAS.4.2.binds");Call(f,"CompleteSave",next,"Second HOTAS",true,settings.ActivateNew,false);
   Check(BackupManager.IsSelected(folder,4,"Second HOTAS"),"Save as in Bindings activates new name");
   string outside=Path.Combine(external,"External.4.2.binds");Call(f,"CompleteSave",outside,"External",true,settings.ActivateNew,false);
   Check(File.Exists(outside)&&BackupManager.IsSelected(folder,4,"Second HOTAS")&&!Field<Button>(f,"activateButton").Enabled,"external Save as persists without activation and warns");
   Call(f,"LoadProfile",named.FilePath);
   File.WriteAllText(start,"A\nB\nC\nD");Call(f,"RefreshActivation");Check(label.Text.Contains("preset diversi")&&label.Text.Contains("A, B, C, D"),"mixed selection shown accurately");
   File.WriteAllText(start,"A\nB");Call(f,"RefreshActivation");Check(label.Text.Contains("selezione incompleta"),"incomplete selection shown accurately");
   File.Delete(start);Call(f,"RefreshActivation");Check(label.Text.Contains("non impostato"),"missing selection indicated");
   Call(f,"CompleteSave",named.FilePath,named.Name,false,true,false);Check(BackupManager.IsSelected(folder,4,named.Name),"missing selection file safely created");
   File.WriteAllText(start,generic);settings.BackupDirectory=named.FilePath;
   Call(f,"CompleteSave",named.FilePath,named.Name,false,true,false);Check(File.ReadAllText(start)==generic&&status.Text.Contains("Attivazione non riuscita"),"backup failure reports activation failure without changing selection");
   settings.BackupDirectory=backup;
   string oldLang=L.Language;L.Language="de";Call(f,"Relocalize",oldLang);Check(label.Text.StartsWith("Nächster Start")&&Field<Button>(f,"activateButton").Text=="Profil aktivieren","German dynamic and static translations");
   oldLang=L.Language;L.Language="en";Call(f,"Relocalize",oldLang);Check(label.Text.StartsWith("Next launch")&&Field<Button>(f,"activateButton").Text=="Activate preset","English dynamic and static translations");
   f.Close();Application.DoEvents();
  }
  var legacy=Profile.Load(args[0]);legacy.Root.SetAttribute("MajorVersion","3");legacy.Root.SetAttribute("MinorVersion","0");legacy=PresetManager.CreateCopy(legacy,folder,null,"Legacy HOTAS");
  var liveBefore=File.ReadAllText(start);BackupManager.Activate(legacy,folder,backup);
  Check(File.ReadAllText(Path.Combine(folder,"StartPreset.start"))=="Legacy HOTAS"&&File.ReadAllText(start)==liveBefore,"Legacy activation separate, exact one-line format");
  Check(Profile.Load(args[0]).Doc.OuterXml==old,"source profile unchanged");
 }
}
