// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 ACFS Binding Manager contributors
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
namespace EliteBindingManager {
 public static class PresetManager {
  static readonly Regex VersionSuffix=new Regex(@"\.\d+\.\d+\.binds$",RegexOptions.IgnoreCase);
  public static string FilePresetName(string file){return VersionSuffix.Replace(Path.GetFileName(file),"").Replace(".binds","");}
  static IEnumerable<string> ValidFiles(string directory){
   if(string.IsNullOrEmpty(directory)||!Directory.Exists(directory))yield break;
   foreach(var f in Directory.GetFiles(directory,"*.binds").OrderByDescending(File.GetLastWriteTimeUtc)){
    bool valid=false;try{var p=Profile.Load(f);valid=p.Actions.Any();}catch{}if(valid)yield return f;
   }
  }
  public static int Major(Profile p){int major;if(int.TryParse(p.Version.Split('.')[0],out major))return major;return InstallDiscovery.MajorFor(Path.GetDirectoryName(p.FilePath));}
  public static string StartFile(int major){return major==3?"StartPreset.start":"StartPreset.4.start";}
  static string[] ActiveNames(string directory,int major){
   var f=Path.Combine(directory,StartFile(major));if(!File.Exists(f))return new string[0];
   try{return File.ReadAllLines(f).Select(s=>s.Trim()).Where(s=>s.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();}catch(IOException){return new string[0];}
  }
  public static string FindSource(string directory,string schemes,int major=0){
   if(major==0)major=InstallDiscovery.MajorFor(schemes);bool unspecified=major==0;if(major==0)major=4;
   var active=ActiveNames(directory,major);var local=ValidFiles(directory).Where(f=>Major(Profile.Load(f))==major).ToArray();
   foreach(var name in active){var match=local.FirstOrDefault(x=>string.Equals(FilePresetName(x),name,StringComparison.OrdinalIgnoreCase));if(match!=null)return match;}
   if(local.Length>0)return local[0];
   var defaults=ValidFiles(schemes).Where(f=>Major(Profile.Load(f))==0||Major(Profile.Load(f))==major).ToArray();
   foreach(var name in active){var match=defaults.FirstOrDefault(x=>string.Equals(FilePresetName(x),name,StringComparison.OrdinalIgnoreCase));if(match!=null)return match;}
   var fallback=defaults.FirstOrDefault(x=>string.Equals(FilePresetName(x),"GenericJoystick",StringComparison.OrdinalIgnoreCase));return fallback??(unspecified?FindSource(directory,schemes,3):null);
  }
  public static string Version(Profile source){return Regex.IsMatch(source.Version,@"^\d+\.\d+$")?source.Version:(Major(source)==3?"3.0":"4.2");}
  public static string ValidateName(string name,string directory,string schemes){
   if(string.IsNullOrWhiteSpace(name))return L.T("Enter a preset name.");
   if(name!=name.Trim()||name.Length>80||name.EndsWith(".")||name.EndsWith(".binds",StringComparison.OrdinalIgnoreCase)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name.Contains("."))
    return L.T("Use up to 80 characters: letters, numbers, spaces, hyphens or underscores; no dots or invalid filename characters.");
   if(!Regex.IsMatch(name,@"^[\p{L}\p{M}\p{N} _-]+$"))return L.T("Use letters, numbers, spaces, hyphens and underscores.");
   if(Regex.IsMatch(name,@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$",RegexOptions.IgnoreCase))return L.T("This name is reserved by Windows.");
   if(string.Equals(name,"Custom",StringComparison.OrdinalIgnoreCase))return L.T("'Custom' is reserved for the game's own preset.");
   foreach(var folder in new[]{directory,schemes}){
    if(string.IsNullOrEmpty(folder)||!Directory.Exists(folder))continue;
    foreach(var f in Directory.GetFiles(folder,"*.binds")){
     if(string.Equals(FilePresetName(f),name,StringComparison.OrdinalIgnoreCase))return L.T("A preset with this name already exists. Choose a different name.");
     try{if(string.Equals(Profile.Load(f).Name,name,StringComparison.OrdinalIgnoreCase))return L.T("A preset with this name already exists. Choose a different name.");}catch{}
    }
   }
   return null;
  }
  public static string TargetPath(Profile source,string directory,string name){return Path.Combine(directory,name+"."+Version(source)+".binds");}
  public static Profile CreateCopy(Profile source,string directory,string schemes,string name){
   if(source==null)throw new ArgumentNullException("source");
   string error=ValidateName(name,directory,schemes);if(error!=null)throw new ArgumentException(error);
   Directory.CreateDirectory(directory);
   string path=TargetPath(source,directory,name),temp=path+".tmp-"+Guid.NewGuid().ToString("N");
   var doc=(XmlDocument)source.Doc.CloneNode(true);var root=doc.DocumentElement;root.SetAttribute("PresetName",name);
   string[] version=Version(source).Split('.');root.SetAttribute("MajorVersion",version[0]);root.SetAttribute("MinorVersion",version[1]);
   try{
    doc.Save(temp);var check=Profile.Load(temp);
    if(check.Root.OuterXml!=root.OuterXml)throw new InvalidDataException(L.T("Preset verification failed."));
    File.Move(temp,path); // never overwrite, even if another file appears after validation
    return Profile.Load(path);
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }
  public static bool IsNamedLocal(Profile p,string directory){
   if(p==null||string.IsNullOrEmpty(p.FilePath)||string.Equals(p.Name,"Custom",StringComparison.OrdinalIgnoreCase))return false;
   return string.Equals(Path.GetFullPath(Path.GetDirectoryName(p.FilePath)).TrimEnd(Path.DirectorySeparatorChar),Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase)
      &&string.Equals(Path.GetFileName(p.FilePath),p.Name+"."+Version(p)+".binds",StringComparison.OrdinalIgnoreCase);
  }
 }
}
