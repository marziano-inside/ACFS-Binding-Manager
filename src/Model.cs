// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 ACFS Binding Manager contributors
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;

namespace EliteBindingManager {
 public sealed class Profile {
  public XmlDocument Doc; public string FilePath;
  public XmlElement Root { get { return Doc.DocumentElement; } }
  public string Name { get { return Root.GetAttribute("PresetName"); } }
  public string Version { get { return Root.GetAttribute("MajorVersion")+"."+Root.GetAttribute("MinorVersion"); } }
  public static Profile Load(string path) {
   var doc=new XmlDocument(); doc.PreserveWhitespace=true; doc.XmlResolver=null;
   using(var reader=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null})) doc.Load(reader);
   if(doc.DocumentElement==null||doc.DocumentElement.Name!="Root") throw new InvalidDataException(L.T("Not a valid Elite preset."));
   if(!doc.DocumentElement.HasAttribute("PresetName")) throw new InvalidDataException(L.T("Missing PresetName."));
   return new Profile{Doc=doc,FilePath=path};
  }
  public IEnumerable<XmlElement> Actions {get {return Root.ChildNodes.OfType<XmlElement>().Where(x=>Slots(x).Any());}}
  public static IEnumerable<XmlElement> Slots(XmlElement n) {return n.ChildNodes.OfType<XmlElement>().Where(x=>x.Name=="Primary"||x.Name=="Secondary"||x.Name=="Binding");}
  public static XmlElement Slot(XmlElement n,string name) {return n[name];}
  public static bool Bound(XmlElement n) {return n!=null&&n.GetAttribute("Device")!=""&&n.GetAttribute("Device")!="{NoDevice}"&&n.GetAttribute("Key")!="";}
  // Move complete slot payloads, not just device and key. Keep the two slot names and positions.
  public static bool CanSwapBindings(XmlElement action) {
   return action!=null&&action["Binding"]==null&&action["Primary"]!=null&&action["Secondary"]!=null&&(Bound(action["Primary"])||Bound(action["Secondary"]));
  }
  static XmlElement CopySlotAs(XmlElement source,string name) {
   var copy=source.OwnerDocument.CreateElement(name);
   foreach(XmlAttribute attr in source.Attributes)copy.Attributes.Append((XmlAttribute)attr.CloneNode(true));
   foreach(XmlNode child in source.ChildNodes)copy.AppendChild(child.CloneNode(true));
   return copy;
  }
  public static bool SwapBindings(XmlElement action) {
   if(!CanSwapBindings(action))return false;
   var primary=action["Primary"];var secondary=action["Secondary"];
   var newPrimary=CopySlotAs(secondary,"Primary");var newSecondary=CopySlotAs(primary,"Secondary");
   action.ReplaceChild(newPrimary,primary);action.ReplaceChild(newSecondary,secondary);
   return true;
  }
  public static string Describe(XmlElement n) {
   if(!Bound(n))return "—";
   var keys=n.ChildNodes.OfType<XmlElement>().Where(x=>x.Name=="Modifier").Select(x=>x.GetAttribute("Device")+":"+x.GetAttribute("Key")).ToList();
   keys.Add(n.GetAttribute("Device")+":"+n.GetAttribute("Key")); return string.Join(" + ",keys.ToArray());
  }
  public static string Signature(XmlElement n) {
   if(!Bound(n))return "";
   return n.GetAttribute("Device")+":"+n.GetAttribute("Key")+"|"+string.Join("+",n.ChildNodes.OfType<XmlElement>().Where(x=>x.Name=="Modifier").Select(x=>x.GetAttribute("Device")+":"+x.GetAttribute("Key")).OrderBy(x=>x).ToArray());
  }
  public Dictionary<string,List<string>> Conflicts() {
   var d=new Dictionary<string,List<string>>(StringComparer.OrdinalIgnoreCase);
   foreach(var a in Actions)foreach(var s in Slots(a)){string k=Signature(s);if(k=="")continue;if(!d.ContainsKey(k))d[k]=new List<string>();d[k].Add(a.Name+" / "+s.Name);}
   return d;
  }
  public static void Set(XmlElement slot,string device,string key,IEnumerable<string> mods) {
   if(slot==null)throw new ArgumentException(L.T("Slot not found."));
   device=device.Trim(); key=key.Trim(); var parsed=new List<string[]>();
   if(device==""||device=="{NoDevice}"||key==""){device="{NoDevice}";key="";}
   else foreach(var text in mods) {
    if(string.IsNullOrWhiteSpace(text))continue; var parts=text.Trim().Split(new[]{':'},2);
    if(parts.Length!=2||parts[0].Trim()==""||parts[1].Trim()=="")throw new ArgumentException(L.T("Invalid modifier: ")+text+L.T(". Use device:key."));
    if(parts[0].Trim()==device&&parts[1].Trim()==key)throw new ArgumentException(L.T("Modifier matches the binding."));
    parsed.Add(new[]{parts[0].Trim(),parts[1].Trim()});
   }
   slot.SetAttribute("Device",device);slot.SetAttribute("Key",key);
   foreach(var m in slot.ChildNodes.OfType<XmlElement>().Where(x=>x.Name=="Modifier").ToArray())slot.RemoveChild(m);
   foreach(var v in parsed){var m=slot.OwnerDocument.CreateElement("Modifier");m.SetAttribute("Device",v[0]);m.SetAttribute("Key",v[1]);slot.AppendChild(m);}
  }
  public int MergeEmpty(Profile donor,Dictionary<string,string> replacements) {
   int count=0;
   foreach(var a in Actions.ToArray()) {
    if(Slots(a).Any(Bound))continue;var src=donor.Root[a.Name];if(src==null)continue;bool changed=false;
    foreach(var s in Slots(src).Where(Bound)) {
     var target=a[s.Name];if(target==null)continue; var imported=(XmlElement)Doc.ImportNode(s,true);
     foreach(var n in new[]{imported}.Concat(imported.SelectNodes(".//*[@Device]").OfType<XmlElement>())){
      string from=n.GetAttribute("Device");if(replacements.ContainsKey(from))n.SetAttribute("Device",replacements[from]);
     }
     if(imported.GetAttribute("Device")=="GenericJoystick"||imported.SelectNodes(".//*[@Device='GenericJoystick']").Count>0)continue;
     a.ReplaceChild(imported,target);changed=true;
    }
    if(changed)count++;
   }
   return count;
  }
  public int ReplaceDevice(string from,string to) {
   if(string.IsNullOrWhiteSpace(to)||to=="{NoDevice}")throw new ArgumentException(L.T("Invalid destination ID."));
   int count=0;foreach(XmlElement e in Doc.SelectNodes("//*[@Device]"))if(e.GetAttribute("Device")==from){e.SetAttribute("Device",to);count++;}return count;
  }
  public void Save(string path,string name,string backupDirectory=null) {
   if(string.IsNullOrWhiteSpace(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)throw new ArgumentException(L.T("Invalid preset name."));
   string old=Root.GetAttribute("PresetName"); Root.SetAttribute("PresetName",name);
   string temp=path+".tmp-"+Guid.NewGuid().ToString("N"); string backup=null;
   try {
    Doc.Save(temp);var check=Load(temp);if(check.Actions.Count()!=Actions.Count())throw new InvalidDataException(L.T("XML verification failed."));
    if(File.Exists(path)){backup=BackupManager.Copy(path,backupDirectory);File.Replace(temp,path,null);}
    else File.Move(temp,path);
    FilePath=path;
   }catch{Root.SetAttribute("PresetName",old);throw;}
   finally{if(File.Exists(temp))File.Delete(temp);}
  }
 }
 public static class GamePaths {
  public static string Bindings {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Frontier Developments","Elite Dangerous","Options","Bindings");}}
  public static string Schemes() {return InstallDiscovery.Discover().Select(i=>i.Schemes).FirstOrDefault();}
  public static Dictionary<string,string> Mapping(string directory) {
   var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   if(!string.IsNullOrEmpty(directory))try {
    var doc=new XmlDocument();doc.XmlResolver=null;doc.Load(Path.Combine(directory,"DeviceMappings.xml"));
    foreach(XmlElement e in doc.DocumentElement.ChildNodes.OfType<XmlElement>()){
     foreach(XmlElement n in new[]{e}.Concat(e.ChildNodes.OfType<XmlElement>().Where(x=>x.Name=="Alternative"))){
      if(n["VID"]!=null&&n["PID"]!=null){string id=(n["VID"].InnerText.Trim()+n["PID"].InnerText.Trim()).ToUpperInvariant();if(!map.ContainsKey(id))map[id]=e.Name;}
     }
    }
   }catch{}
   if(!map.ContainsKey("044FB687"))map["044FB687"]="T16000MTHROTTLE";
   return map;
  }
  public static string CurrentCustom() {
   if(!Directory.Exists(Bindings))return null;
   var start=Path.Combine(Bindings,"StartPreset.4.start");if(File.Exists(start))foreach(var n in File.ReadAllLines(start).Select(s=>s.Trim()).Distinct()){
    if(n.IndexOfAny(Path.GetInvalidFileNameChars())>=0)continue;
    var file=Directory.GetFiles(Bindings,n+".*.binds").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();if(file!=null)return file;
   }
   return Directory.GetFiles(Bindings,"*.binds").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
  }
 }
 public static class Labels {
  public static string Category(string n) {
   if(n.Contains("SAA"))return "Scanner superficie (DSS)";
   if(n.Contains("FSS"))return "Scanner spettro (FSS)";
   if(n.StartsWith("Humanoid"))return "A piedi";
   if(n.StartsWith("Buggy")||n.StartsWith("Steer")||n.EndsWith("_Buggy"))return "SRV";
   if(n.Contains("Camera")||n.Contains("Cam")||n.StartsWith("Vanity"))return "Telecamere";
   if(n.Contains("MultiCrew")||n.StartsWith("Order"))return "Multicrew / caccia";
   if(n.Contains("Galaxy")||n.Contains("Map"))return "Mappe";
   if(n.Contains("UI")||n.Contains("Panel")||n.Contains("Menu")||n.Contains("Comms"))return "Interfaccia";
   if(n.Contains("Target")||n.Contains("Fire")||n.Contains("Weapon")||n.Contains("Hardpoint"))return "Combattimento";
   if(n.StartsWith("Commander")||n.StartsWith("Store"))return "Comandante / negozio";
   return "Nave / generale";
  }
  static readonly Dictionary<string,string> DSS=new Dictionary<string,string>{
   {"ExplorationSAAChangeScannedAreaViewToggle","Change Scanned Area View"},{"ExplorationSAAExitThirdPerson","Exit Mode"},{"ExplorationSAANextGenus","Next Filter"},{"ExplorationSAAPreviousGenus","Previous Filter"},{"SAAThirdPersonYawAxisRaw","Third-Person Yaw Axis"},{"SAAThirdPersonYawLeftButton","Third-Person Yaw Left"},{"SAAThirdPersonYawRightButton","Third-Person Yaw Right"},{"SAAThirdPersonPitchAxisRaw","Third-Person Pitch Axis"},{"SAAThirdPersonPitchUpButton","Third-Person Pitch Up"},{"SAAThirdPersonPitchDownButton","Third-Person Pitch Down"},{"SAAThirdPersonFovAxisRaw","Third-Person Field of View Axis"},{"SAAThirdPersonFovOutButton","Third-Person Field of View Out"},{"SAAThirdPersonFovInButton","Third-Person Field of View In"}
  };
  public static string Action(string n) {if(DSS.ContainsKey(n))return DSS[n];return System.Text.RegularExpressions.Regex.Replace(n,"(?<=[a-z0-9])(?=[A-Z])"," ").Replace("_"," ").Replace(" Raw","").Replace(" Button","");}
 }
}

