// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 ACFS Binding Manager contributors
using System;
using System.IO;
using System.Xml;
using System.Text;
using System.Linq;
namespace EliteBindingManager {
 public sealed class AppSettings {
  public string Language="it",BackupDirectory="",GameSchemes="";
  public bool Marziano,ActivateNew;
  public static string FilePath {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EliteBindingManager","Settings.xml");}}
  public static AppSettings Load(string configPath=null){var s=new AppSettings();try{var d=new XmlDocument();d.XmlResolver=null;using(var r=XmlReader.Create(configPath??FilePath,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null}))d.Load(r);var root=d.DocumentElement;var lang=root.GetAttribute("Language");if(new[]{"en","it","de"}.Contains(lang))s.Language=lang;s.BackupDirectory=root.GetAttribute("BackupDirectory");s.GameSchemes=root.GetAttribute("GameSchemes");s.Marziano=root.GetAttribute("Marziano")=="true";s.ActivateNew=root.GetAttribute("ActivateNew")=="true";}catch{}return s;}
  public void Save(string configPath=null){var d=new XmlDocument();var el=d.CreateElement("Settings");d.AppendChild(el);el.SetAttribute("Language",Language);el.SetAttribute("BackupDirectory",BackupDirectory);el.SetAttribute("GameSchemes",GameSchemes);el.SetAttribute("Marziano",Marziano?"true":"false");el.SetAttribute("ActivateNew",ActivateNew?"true":"false");
   string path=configPath??FilePath;Directory.CreateDirectory(Path.GetDirectoryName(path));string temp=path+".tmp-"+Guid.NewGuid().ToString("N");try{d.Save(temp);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
 }
 public static class BackupManager {
  public static string Copy(string original,string backupDirectory){
   if(!File.Exists(original))return null;
   string folder=string.IsNullOrWhiteSpace(backupDirectory)?Path.GetDirectoryName(original):backupDirectory;
   Directory.CreateDirectory(folder);
   string backup=Path.Combine(folder,Path.GetFileName(original)+".backup-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
   File.Copy(original,backup,false);return backup;
  }
  // Preserve the actual game's LF-separated format (no trailing line ending/BOM).
  public static string[] ReadSelection(string bindings,int major){
   string path=Path.Combine(bindings,PresetManager.StartFile(major));
   try{return File.ReadAllLines(path).Select(x=>x.Trim()).ToArray();}
   catch(FileNotFoundException){return new string[0];}catch(DirectoryNotFoundException){return new string[0];}
  }
  public static bool IsSelected(string bindings,int major,string name){
   return ReadSelection(bindings,major).SequenceEqual(Enumerable.Repeat(name,major==3?1:4),StringComparer.Ordinal);
  }
  public static string Activate(Profile profile,string bindings,string backupDirectory){
   if(!PresetManager.IsNamedLocal(profile,bindings)||!File.Exists(profile.FilePath))throw new InvalidOperationException(L.T("Save a named preset in the Bindings folder first."));
   var saved=Profile.Load(profile.FilePath);
   if(saved.Name!=profile.Name||saved.Version!=profile.Version)throw new InvalidDataException(L.T("Saved preset does not match the selected profile."));
   int major=PresetManager.Major(saved);if(major!=3&&major!=4)throw new InvalidOperationException(L.T("Unsupported preset version for activation."));
   string path=Path.Combine(bindings,PresetManager.StartFile(major)),temp=path+".tmp-"+Guid.NewGuid().ToString("N");
   string content=string.Join("\n",Enumerable.Repeat(saved.Name,major==3?1:4));
   if(File.Exists(path)&&File.ReadAllBytes(path).SequenceEqual(new UTF8Encoding(false).GetBytes(content)))return null;
   string backup=null;
   try{
    File.WriteAllText(temp,content,new UTF8Encoding(false));
    if(File.Exists(path)){backup=Copy(path,backupDirectory);File.Replace(temp,path,null);}
    else File.Move(temp,path);
    if(!IsSelected(bindings,major,saved.Name)||!File.ReadAllBytes(path).SequenceEqual(new UTF8Encoding(false).GetBytes(content)))throw new IOException(L.T("Activation verification failed."));
    return backup;
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }
 }
}
