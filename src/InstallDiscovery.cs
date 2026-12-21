// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 ACFS Binding Manager contributors
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace EliteBindingManager {
 public sealed class GameInstallation {
  public string Store, Schemes; public int Major;
  public string Product {get{return Major==4?"Live (4.x)":Major==3?"Legacy (3.x)":L.T("Unknown version");}}
  public override string ToString(){return Store+" | "+Product+" | "+Schemes;}
 }
 public static class InstallDiscovery {
  static readonly string[] Products={"elite-dangerous-odyssey-64","elite-dangerous-64","elite-dangerous"};
  static string Clean(string path){try{return Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'))).TrimEnd(Path.DirectorySeparatorChar);}catch{return null;}}
  static string[] Dirs(string p){try{return Directory.GetDirectories(p);}catch{return new string[0];}}
  static string[] Files(string p,string pattern){try{return Directory.GetFiles(p,pattern);}catch{return new string[0];}}
  static string RegistryValue(RegistryKey key,string path,string name){try{using(var k=key.OpenSubKey(path))return k==null?null:Convert.ToString(k.GetValue(name));}catch{return null;}}
  public static int MajorFor(string schemes){
   if(string.IsNullOrEmpty(schemes))return 0;
   string p=schemes.ToLowerInvariant();
   if(p.Contains("elite-dangerous-odyssey-64"))return 4;
   if(p.Contains("elite-dangerous-64")||p.Contains("elite-dangerous-32"))return 3;
   foreach(var f in Files(schemes,"*.binds"))try{int n;if(int.TryParse(Profile.Load(f).Version.Split('.')[0],out n)&&(n==3||n==4))return n;}catch{}
   return 0;
  }
  static bool Valid(string p){return Directory.Exists(p)&&File.Exists(Path.Combine(p,"DeviceMappings.xml"))&&Files(p,"*.binds").Length>0;}
  public static List<GameInstallation> FromRoot(string root,string store){
   var result=new List<GameInstallation>();if(string.IsNullOrWhiteSpace(root))return result;root=Clean(root);if(root==null)return result;
   var candidates=new List<string>{root,Path.Combine(root,"ControlSchemes")};
   foreach(var parent in new[]{root,Path.Combine(root,"Products"),Path.Combine(root,"EDLaunch"),Path.Combine(root,"EDLaunch","Products")}){
    foreach(var product in Products)candidates.Add(Path.Combine(parent,product,"ControlSchemes"));
    foreach(var dir in Dirs(parent).Where(d=>Path.GetFileName(d).StartsWith("elite-dangerous",StringComparison.OrdinalIgnoreCase)))candidates.Add(Path.Combine(dir,"ControlSchemes"));
   }
   foreach(var p in candidates.Where(Valid).Distinct(StringComparer.OrdinalIgnoreCase))result.Add(new GameInstallation{Store=store,Schemes=Clean(p),Major=MajorFor(p)});
   return result;
  }
  public static IEnumerable<string> SteamLibraries(string steamRoot){
   if(string.IsNullOrWhiteSpace(steamRoot))yield break;
   yield return steamRoot;
   string text;try{text=File.ReadAllText(Path.Combine(steamRoot,"steamapps","libraryfolders.vdf"));}catch{yield break;}
   foreach(Match m in Regex.Matches(text,@"""(?:path|[0-9]+)""\s+""([^""]+)""",RegexOptions.IgnoreCase)){
    string p=m.Groups[1].Value.Replace(@"\\",@"\");if(Path.IsPathRooted(p))yield return p;
   }
  }
  public static string SteamInstallDir(string library){
   try{string text=File.ReadAllText(Path.Combine(library,"steamapps","appmanifest_359320.acf"));
    var match=Regex.Match(text,@"""installdir""\s+""([^""]+)""",RegexOptions.IgnoreCase);
    if(match.Success){string name=match.Groups[1].Value;if(name==Path.GetFileName(name)&&name!="."&&name!="..")return Path.Combine(library,"steamapps","common",name);}
   }catch{}return null;
  }
  public static string EpicRoot(string file){
   try{var j=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(file));
    object v;if(!j.TryGetValue("InstallLocation",out v)||v==null)return null;
    string root=Convert.ToString(v);object display;object app; j.TryGetValue("DisplayName",out display);j.TryGetValue("AppName",out app);
    if((Convert.ToString(display)+" "+root+" "+Convert.ToString(app)).Replace(" ","").IndexOf("EliteDangerous",StringComparison.OrdinalIgnoreCase)>=0||FromRoot(root,"Epic Games").Count>0)return root;
   }catch{}return null;
  }
  public static List<GameInstallation> Discover(string remembered=null){
   var all=new List<GameInstallation>();Action<string,string> add=(root,store)=>all.AddRange(FromRoot(root,store));
   var steam=new List<string>{RegistryValue(Registry.CurrentUser,@"Software\Valve\Steam","SteamPath"),RegistryValue(Registry.LocalMachine,@"SOFTWARE\WOW6432Node\Valve\Steam","InstallPath"),RegistryValue(Registry.LocalMachine,@"SOFTWARE\Valve\Steam","InstallPath")};
   var drives=DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed).Select(d=>d.Name).ToArray();
   foreach(var drive in drives)foreach(var folder in new[]{"SteamLibrary","Steam","SteamFAST",@"Program Files (x86)\Steam",@"Program Files\Steam"})steam.Add(Path.Combine(drive,folder));
   foreach(var lib in steam.Where(p=>!string.IsNullOrWhiteSpace(p)).SelectMany(SteamLibraries).Distinct(StringComparer.OrdinalIgnoreCase)){
    string common=Path.Combine(lib,"steamapps","common");add(SteamInstallDir(lib),"Steam");add(Path.Combine(common,"Elite Dangerous"),"Steam");
    foreach(var d in Dirs(common).Where(d=>Path.GetFileName(d).Replace(" ","").Equals("EliteDangerous",StringComparison.OrdinalIgnoreCase)))add(d,"Steam");
   }
   string manifests=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),@"Epic\EpicGamesLauncher\Data\Manifests");
   foreach(var f in Files(manifests,"*.item"))add(EpicRoot(f),"Epic Games");
   // Windows uninstall metadata covers custom launcher install roots, including nonstandard drive paths.
   foreach(var hive in new[]{Registry.LocalMachine,Registry.CurrentUser})foreach(var branch in new[]{@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"})try{
    using(var key=hive.OpenSubKey(branch)){if(key==null)continue;foreach(var n in key.GetSubKeyNames())using(var sub=key.OpenSubKey(n)){if(sub==null)continue;string name=Convert.ToString(sub.GetValue("DisplayName"));if(name.IndexOf("Elite Dangerous",StringComparison.OrdinalIgnoreCase)<0)continue;string root=Convert.ToString(sub.GetValue("InstallLocation"));add(root,n.StartsWith("Steam",StringComparison.OrdinalIgnoreCase)?"Steam":"Frontier / launcher");}}
   }catch{}
   string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
   foreach(var dir in new[]{"Frontier Developments","Frontier_Developments"})add(Path.Combine(local,dir),"Frontier Launcher");
   foreach(var drive in drives)foreach(var folder in new[]{"Frontier","Frontier Developments",@"Program Files\Frontier",@"Program Files (x86)\Frontier",@"Program Files\Frontier Developments",@"Program Files (x86)\Frontier Developments"})add(Path.Combine(drive,folder),"Frontier Launcher");
   foreach(var drive in drives)foreach(var folder in new[]{@"Epic Games\EliteDangerous",@"Epic Games\Elite Dangerous",@"Program Files\Epic Games\EliteDangerous",@"Program Files (x86)\Epic Games\EliteDangerous"})add(Path.Combine(drive,folder),"Epic Games");
   add(remembered,L.T("Manual"));
   return all.GroupBy(i=>i.Schemes,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).OrderByDescending(i=>i.Major).ThenBy(i=>i.Store).ThenBy(i=>i.Schemes).ToList();
  }
 }
}
