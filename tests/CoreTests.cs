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
  var settings=new AppSettings{Language="de",ActivateNew=true,BackupDirectory=backup};
  settings.Save(Path.Combine(folder,"Settings.xml"));
  Check(AppSettings.Load(Path.Combine(folder,"Settings.xml")).ActivateNew,"settings persistence");
  Check(Profile.Load(args[0]).Doc.OuterXml==before,"fixture unchanged");
 }
}
