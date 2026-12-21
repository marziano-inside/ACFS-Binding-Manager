// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 ACFS Binding Manager contributors
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using EliteBindingManager;
class DiscoveryTests {
 static void Check(bool success,string msg){if(!success)throw new Exception(msg);Console.WriteLine("OK "+msg);}
 static string Make(string root,string product,string source){
  string dir=Path.Combine(root,"Products",product,"ControlSchemes");Directory.CreateDirectory(dir);
  File.Copy(source,Path.Combine(dir,"GenericJoystick.binds"));File.WriteAllText(Path.Combine(dir,"DeviceMappings.xml"),"<DeviceMappings/>");return dir;
 }
 static void Main(string[] args){
  string root=Path.Combine(args[0],"multi-"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(root);
  string steamRoot=Path.Combine(root,"Steam client"),library=Path.Combine(root,"Custom library");
  Directory.CreateDirectory(Path.Combine(steamRoot,"steamapps"));File.WriteAllText(Path.Combine(steamRoot,"steamapps","libraryfolders.vdf"),"\"libraryfolders\" { \"1\" { \"path\" \""+library.Replace(@"\",@"\\")+"\" } }");
  var libs=InstallDiscovery.SteamLibraries(steamRoot).ToArray();Check(libs.Contains(library),"Steam custom library read from VDF");
  Directory.CreateDirectory(Path.Combine(library,"steamapps"));File.WriteAllText(Path.Combine(library,"steamapps","appmanifest_359320.acf"),"\"AppState\" { \"installdir\" \"Nonstandard Elite folder\" }");Check(InstallDiscovery.SteamInstallDir(library)==Path.Combine(library,"steamapps","common","Nonstandard Elite folder"),"Steam install folder read from app manifest");
  string steam=Make(Path.Combine(library,"steamapps","common","Elite Dangerous"),"elite-dangerous-odyssey-64",args[1]);
  string epic=Path.Combine(root,"Custom Epic install");string epicLive=Make(epic,"elite-dangerous-odyssey-64",args[1]);string legacy=Make(epic,"elite-dangerous-64",args[1]);
  string manifest=Path.Combine(root,"elite.item");File.WriteAllText(manifest,new JavaScriptSerializer().Serialize(new Dictionary<string,object>{{"DisplayName","Elite Dangerous"},{"InstallLocation",epic}}));
  Check(InstallDiscovery.EpicRoot(manifest)==epic,"Epic custom path read from manifest");
  var epicInstall=InstallDiscovery.FromRoot(epic,"Epic Games");Check(epicInstall.Count==2&&epicInstall.Any(i=>i.Major==4)&&epicInstall.Any(i=>i.Major==3),"Live and Legacy recognized under identical launcher");
  Check(InstallDiscovery.FromRoot(steam,"Steam").Single().Major==4,"manual ControlSchemes folder recognized");
  Check(InstallDiscovery.FromRoot(Path.GetDirectoryName(Path.GetDirectoryName(legacy)),"Manual").Count==2,"manual Products folder recognized");
  string frontier=Make(Path.Combine(root,"Frontier custom"),"elite-dangerous-odyssey-64",args[1]);Check(InstallDiscovery.FromRoot(Path.GetDirectoryName(frontier),"Frontier Launcher").Single().Schemes==frontier,"manual Frontier product folder recognized");
  Check(InstallDiscovery.FromRoot(root,"Manual").Count==0,"invalid root rejected");
  string bindings=Path.Combine(root,"Bindings");Directory.CreateDirectory(bindings);
  var p=Profile.Load(Path.Combine(steam,"GenericJoystick.binds"));
  var a=PresetManager.CreateCopy(p,bindings,steam,"Live Copy");var b=PresetManager.CreateCopy(Profile.Load(Path.Combine(legacy,"GenericJoystick.binds")),bindings,legacy,"Legacy Copy");
  Check(a.Version=="4.2"&&b.Version=="3.0","versionless factory presets copied into correct generation");
  File.WriteAllText(Path.Combine(bindings,"StartPreset.4.start"),"Live Copy\nLive Copy\nLive Copy\nLive Copy\n");File.WriteAllText(Path.Combine(bindings,"StartPreset.start"),"Legacy Copy\n");
  Check(PresetManager.FindSource(bindings,steam)==a.FilePath,"Live active preset selected");
  Check(PresetManager.FindSource(bindings,legacy)==b.FilePath,"Legacy active preset selected");
  string oldLive=File.ReadAllText(Path.Combine(bindings,"StartPreset.4.start"));string oldLegacy=File.ReadAllText(Path.Combine(bindings,"StartPreset.start"));
  BackupManager.Activate(b,bindings,Path.Combine(root,"Backup"));Check(File.ReadAllLines(Path.Combine(bindings,"StartPreset.start")).SequenceEqual(new[]{"Legacy Copy"})&&File.ReadAllText(Path.Combine(bindings,"StartPreset.4.start"))==oldLive,"Legacy activation leaves Live selection untouched");
  BackupManager.Activate(a,bindings,Path.Combine(root,"Backup"));Check(File.ReadAllLines(Path.Combine(bindings,"StartPreset.4.start")).Length==4&&File.ReadAllLines(Path.Combine(bindings,"StartPreset.start")).Length==1,"Live activation keeps separate Legacy selection");
  string config=Path.Combine(root,"Settings.xml");new AppSettings{GameSchemes=epicLive}.Save(config);Check(AppSettings.Load(config).GameSchemes==epicLive,"reference installation persists");
  foreach(var i in InstallDiscovery.Discover())Console.WriteLine("REAL DETECTED "+i);
 }
}

