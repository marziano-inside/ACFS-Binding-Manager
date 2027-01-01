// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 ACFS Binding Manager contributors
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using EliteBindingManager;
class CoreTests {
 static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("OK "+msg);}
 static void Main(string[] args){
  var assembly=typeof(Profile).Assembly;bool branded=args.Length>2&&args[2]=="branded";
  var resources=assembly.GetManifestResourceNames();
  Check(new[]{"BrandLogo","AlienIcon","BrandAppIcon"}.All(n=>resources.Contains(n)==branded),"default build embeds branding; neutral build omits it");
  if(branded){
   foreach(string name in new[]{"BrandLogo","AlienIcon"})using(var stream=assembly.GetManifestResourceStream(name))using(var image=System.Drawing.Image.FromStream(stream))Check(image.Width>0&&image.Height>0,"valid embedded "+name);
   using(var stream=assembly.GetManifestResourceStream("BrandAppIcon"))using(var icon=new System.Drawing.Icon(stream))Check(icon.Width>0&&icon.Height>0,"valid embedded window icon");
   using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(assembly.Location))Check(icon!=null&&icon.Width>0,"native executable icon available");
  }
  string folder=Path.Combine(args[1],"core");Directory.CreateDirectory(folder);
  var source=Profile.Load(args[0]);string before=source.Doc.OuterXml;
  var p=PresetManager.CreateCopy(source,folder,null,"Test HOTAS");
  Check(p.Name=="Test HOTAS"&&p.Version=="4.2","named preset copy");
  Check(source.Doc.OuterXml==before,"source unchanged");
  Check(PresetManager.ValidateName("Test HOTAS",folder,null)!=null,"collision rejected");
  Check(PresetManager.ValidateName("Custom",folder,null)!=null&&PresetManager.ValidateName("../bad",folder,null)!=null,"unsafe names rejected");
  Profile.Set(p.Root["CycleNextPanel"]["Secondary"],"Keyboard","Key_F5",new[]{"DEMO0001:Joy_1"});
  Check(Profile.Describe(p.Root["CycleNextPanel"]["Secondary"]).Contains("Joy_1"),"modifier represented");
  Check(p.Conflicts().Values.Any(x=>x.Count==2),"shared input detected");
  string backup=Path.Combine(folder,"backups"),start=Path.Combine(folder,"StartPreset.4.start");
  p.Save(p.FilePath,p.Name,backup);
  Check(File.Exists(Directory.GetFiles(backup,"*.binds.backup-*").Single()),"overwrite backed up");
  Check(Profile.Load(p.FilePath).Root["CycleNextPanel"]["Secondary"].GetAttribute("Key")=="Key_F5","round trip persisted");
  File.WriteAllText(start,"GenericJoystick\nGenericJoystick\nGenericJoystick\nGenericJoystick");
  BackupManager.Activate(p,folder,backup);
  Check(File.ReadAllBytes(start).SequenceEqual(Encoding.UTF8.GetBytes(string.Join("\n",Enumerable.Repeat(p.Name,4)))),"exact Live selection format");
  Check(BackupManager.IsSelected(folder,4,p.Name),"selection verified");
  int count=Directory.GetFiles(backup,"StartPreset.4.start.backup-*").Length;
  BackupManager.Activate(p,folder,backup);
  Check(Directory.GetFiles(backup,"StartPreset.4.start.backup-*").Length==count,"activation idempotent");
  File.WriteAllText(start,"old");bool fail=false;
  try{BackupManager.Activate(p,folder,p.FilePath);}catch(IOException){fail=true;}
  Check(fail&&File.ReadAllText(start)=="old","backup failure protects selection");
  Check(AxisMath.Apply(.08,.1,false,false)==0&&Math.Abs(AxisMath.Apply(.55,.1,false,false)-.5)<.00001,"deadzone");
  Check(BindFinder.Find(p,new[]{"DEMO0001"},"Joy_7",false).Count==2,"bind finder shared input");
  Check(BindFinder.Find(p,new[]{"DEMO0001"},"Joy_XAxis",true).Count==1,"bind finder axis");
  var swapDoc=new System.Xml.XmlDocument{PreserveWhitespace=true};
  swapDoc.LoadXml("<Root PresetName='SwapDemo' MajorVersion='4' MinorVersion='2'><UI_Up><Primary Device='DEMO0001' Key='Joy_6' Extra='yes'><Modifier Device='Keyboard' Key='Key_LeftShift'/><Extra Value='1'/></Primary> <Secondary Device='Keyboard' Key='Key_W'/><ToggleOn Value='1'/></UI_Up><Other><Primary Device='Keyboard' Key='Key_W'/><Secondary Device='{NoDevice}' Key=''/></Other><Empty><Primary Device='{NoDevice}' Key=''/><Secondary Device='{NoDevice}' Key=''/></Empty><Axis><Binding Device='DEMO0001' Key='Joy_XAxis'/></Axis><Single><Primary Device='Keyboard' Key='Key_W'/></Single></Root>");
  var swapProfile=new Profile{Doc=swapDoc};var action=swapProfile.Root["UI_Up"];string swapOriginal=swapDoc.OuterXml;
  Check(Profile.CanSwapBindings(action)&&Profile.SwapBindings(action),"swap supported for digital slots");
  Check(action["Primary"].GetAttribute("Key")=="Key_W"&&action["Secondary"].GetAttribute("Key")=="Joy_6","both inputs swapped");
  Check(action["Secondary"].GetAttribute("Extra")=="yes"&&action["Secondary"]["Modifier"].GetAttribute("Key")=="Key_LeftShift"&&action["Secondary"]["Extra"].GetAttribute("Value")=="1"&&action["ToggleOn"].GetAttribute("Value")=="1","modifiers and all slot payload preserved; action settings unchanged");
  Check(BindFinder.Find(swapProfile,new[]{"DEMO0001"},"Joy_6",false).Single().Slot.Name=="Secondary","finder reflects swapped assignment");
  string swapPath=Path.Combine(folder,"SwapDemo.4.2.binds");swapProfile.Save(swapPath,"SwapDemo",backup);
  Check(Profile.Load(swapPath).Root["UI_Up"]["Secondary"]["Modifier"]!=null,"swapped modifier persists on save");
  Check(Profile.SwapBindings(action)&&swapDoc.OuterXml==swapOriginal,"double swap exactly restores XML");
  var other=swapProfile.Root["Other"];Check(Profile.SwapBindings(other)&&!Profile.Bound(other["Primary"])&&Profile.Bound(other["Secondary"]),"move into empty secondary");
  Check(Profile.SwapBindings(other)&&swapDoc.OuterXml==swapOriginal,"move into empty primary");
  Check(!Profile.SwapBindings(swapProfile.Root["Empty"])&&!Profile.SwapBindings(swapProfile.Root["Axis"])&&!Profile.SwapBindings(swapProfile.Root["Single"])&&swapDoc.OuterXml==swapOriginal,"empty, analog and incomplete actions unchanged");
  var settings=new AppSettings{Language="de",ActivateNew=true,BackupDirectory=backup};
  settings.Save(Path.Combine(folder,"Settings.xml"));
  Check(AppSettings.Load(Path.Combine(folder,"Settings.xml")).ActivateNew,"settings persistence");
  Check(Profile.Load(args[0]).Doc.OuterXml==before,"fixture unchanged");
 }
}
