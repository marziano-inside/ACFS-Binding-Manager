// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 ACFS Binding Manager contributors
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
namespace EliteBindingManager {
 public class InputObject {
  public string Name,Key,Kind; public uint Type; public Guid Guid; public int Offset,Min=0,Max=65535,Value,Previous,Baseline; public bool Initialized;
  public string Direction {get {if(Value<0||(Value&65535)==65535)return "";int v=Value%36000;return new[]{"Up","UpRight","Right","DownRight","Down","DownLeft","Left","UpLeft"}[((v+2250)/4500)%8];}}
  public string Display {get {if(Kind=="Pulsante")return Value>0?L.T("PRESSED"):"—";if(Kind=="POV")return Direction==""?"—":Direction;return Value.ToString()+"  ["+Min+"…"+Max+"]";}}
  public IEnumerable<string> Keys {get {if(Kind=="POV"){foreach(string dir in new[]{"Up","Right","Down","Left"})yield return Key+dir;}else if(Key!="")yield return Key;}}
  public string Captured(bool axis) {
   if(!Initialized)return null;
   if(Kind=="Asse"){if(axis && Key!="" && Math.Abs((long)Value-Baseline)>Math.Max(5,(Max-(long)Min)*0.20))return Key;}
   else if(!axis&&Kind=="Pulsante"&&Value>0&&Previous==0)return Key;
   else if(!axis&&Kind=="POV"&&Value!=Previous){string d=Direction;if(d=="Up"||d=="Down"||d=="Left"||d=="Right")return Key+d;}
   return null;
  }
 }
 public class Controller : IDisposable {
  public string Name,RawId,EliteId,Status; public Guid Instance; public List<InputObject> Objects=new List<InputObject>(); internal IntPtr Ptr; internal int Size;
  public override string ToString(){return Name+"  ["+EliteId+"]";}
  public void Dispose(){if(Ptr!=IntPtr.Zero){try{DI.Call<DI.Simple>(Ptr,8)(Ptr);}catch{} DI.Call<DI.Release>(Ptr,2)(Ptr);Ptr=IntPtr.Zero;}}
  public void Poll(){
   if(Ptr==IntPtr.Zero||Size==0)return;
   byte[] buffer=new byte[Size];
   DI.Call<DI.Simple>(Ptr,25)(Ptr);
   int hr=DI.Call<DI.GetState>(Ptr,9)(Ptr,(uint)Size,buffer);
   if(hr<0){DI.Call<DI.Simple>(Ptr,7)(Ptr);DI.Call<DI.Simple>(Ptr,25)(Ptr);hr=DI.Call<DI.GetState>(Ptr,9)(Ptr,(uint)Size,buffer);}
   if(hr<0){Status=L.T("Not acquired")+" (0x"+hr.ToString("X8")+")";foreach(var o in Objects)o.Initialized=false;return;}
   Status=L.T("Active");
   foreach(var o in Objects){
    int val=o.Kind=="Pulsante"?((buffer[o.Offset]&0x80)!=0?1:0):BitConverter.ToInt32(buffer,o.Offset);
    o.Previous=o.Initialized?o.Value:val;o.Value=val;if(!o.Initialized){o.Baseline=val;o.Initialized=true;}
   }
  }
 }
 public sealed class DI : IDisposable {
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] internal struct DeviceInst {public uint Size;public Guid Instance,Product;public uint Type;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string InstanceName;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string ProductName;public Guid FF; public ushort UsagePage,Usage;}
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] internal struct ObjInst {public uint Size;public Guid Guid;public uint Offset,Type,Flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string Name;public uint FFMax,FFRes;public ushort Collection,Designator,UsagePage,Usage;public uint Dimension;public ushort Exponent,Report;}
  [StructLayout(LayoutKind.Sequential)] internal struct ObjFormat {public IntPtr Guid; public uint Offset,Type,Flags;}
  [StructLayout(LayoutKind.Sequential)] internal struct Format {public uint Size,ObjSize,Flags,DataSize,Count;public IntPtr Objects;}
  [StructLayout(LayoutKind.Sequential)] internal struct Range {public uint Size,HeaderSize,Obj,How;public int Min,Max;}
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int EnumDeviceCallback(ref DeviceInst info,IntPtr data);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int EnumObjCallback(ref ObjInst info,IntPtr data);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int EnumDevices(IntPtr self,uint type,EnumDeviceCallback callback,IntPtr data,uint flags);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int CreateDevice(IntPtr self,ref Guid instance,out IntPtr dev,IntPtr outer);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int EnumObjects(IntPtr self,EnumObjCallback callback,IntPtr data,uint flags);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int SetFormat(IntPtr self,ref Format format);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int SetCoop(IntPtr self,IntPtr hwnd,uint flags);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int Property(IntPtr self,IntPtr property,ref Range range);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int Simple(IntPtr self);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate uint Release(IntPtr self);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int GetState(IntPtr self,uint size,[Out]byte[] state);
  [DllImport("dinput8.dll",CallingConvention=CallingConvention.StdCall)] static extern int DirectInput8Create(IntPtr module,uint version,ref Guid iid,out IntPtr input,IntPtr outer);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
  internal static T Call<T>(IntPtr p,int index) where T:class {
   var v=Marshal.ReadIntPtr(p);return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(v,index*IntPtr.Size),typeof(T)) as T;
  }
  IntPtr handle; public List<Controller> Devices=new List<Controller>();
  public List<string> Errors=new List<string>();
  public void Refresh(IntPtr hwnd,Dictionary<string,string> map){
   Dispose();Errors.Clear();
   Guid iid=new Guid("BF798031-483A-4DA2-AA99-5D64ED369700");
   int hr=DirectInput8Create(GetModuleHandle(null),0x0800,ref iid,out handle,IntPtr.Zero);
   if(hr<0)throw new InvalidOperationException("DirectInput 0x"+hr.ToString("X8"));
   var infos=new List<DeviceInst>();EnumDeviceCallback cb=delegate(ref DeviceInst i,IntPtr p){infos.Add(i);return 1;};
   hr=Call<EnumDevices>(handle,4)(handle,4,cb,IntPtr.Zero,1);GC.KeepAlive(cb);
   if(hr<0)throw new InvalidOperationException(L.T("DirectInput enumeration 0x")+hr.ToString("X8"));
   foreach(var i in infos) {
    var bytes=i.Product.ToByteArray();string id=BitConverter.ToUInt16(bytes,0).ToString("X4")+BitConverter.ToUInt16(bytes,2).ToString("X4");
    var d=new Controller{Name=i.InstanceName,RawId=id,EliteId=map.ContainsKey(id)?map[id]:id,Instance=i.Instance,Status=L.T("Detected")};
    Devices.Add(d);
    try{Initialize(d,hwnd);}catch(Exception ex){d.Status=L.T("Error: ")+ex.Message;Errors.Add(d.Name+": "+ex.Message);d.Dispose();}
   }
  }
  void Initialize(Controller d,IntPtr hwnd){
   Guid g=d.Instance;int hr=Call<CreateDevice>(handle,3)(handle,ref g,out d.Ptr,IntPtr.Zero);Check(hr,"CreateDevice");
   EnumObjCallback cb=delegate(ref ObjInst info,IntPtr data){
    uint kind=info.Type&255;int number=(int)((info.Type>>8)&65535);string key="",type="";
    if((kind&12)!=0){type="Pulsante";key="Joy_"+(number+1);}
    else if((kind&16)!=0){type="POV";key="Joy_POV"+(number+1);}
    else if((kind&3)!=0){
     type="Asse";uint a=BitConverter.ToUInt32(info.Guid.ToByteArray(),0);
     switch(a){case 0xA36D02E0:key="Joy_XAxis";break;case 0xA36D02E1:key="Joy_YAxis";break;case 0xA36D02E2:key="Joy_ZAxis";break;case 0xA36D02E3:key="Joy_RZAxis";break;case 0xA36D02F4:key="Joy_RXAxis";break;case 0xA36D02F5:key="Joy_RYAxis";break;case 0xA36D02E4:key=d.Objects.Any(o=>o.Key=="Joy_UAxis")?"Joy_VAxis":"Joy_UAxis";break;}
    }
    if(type!="")d.Objects.Add(new InputObject{Name=info.Name,Type=info.Type,Guid=info.Guid,Kind=type,Key=key});
    return 1;
   };
   Check(Call<EnumObjects>(d.Ptr,4)(d.Ptr,cb,IntPtr.Zero,0),"EnumObjects");GC.KeepAlive(cb);
   if(d.Objects.Count==0)throw new InvalidOperationException(L.T("No axes or buttons."));
   int objSize=Marshal.SizeOf(typeof(ObjFormat)),offset=0;var allocations=new List<IntPtr>();IntPtr fmt=Marshal.AllocHGlobal(objSize*d.Objects.Count);
   try {
    for(int n=0;n<d.Objects.Count;n++){
     var o=d.Objects[n];if(o.Kind!="Pulsante")offset=(offset+3)&~3;o.Offset=offset;offset+=o.Kind=="Pulsante"?1:4;
     IntPtr guid=Marshal.AllocHGlobal(16);allocations.Add(guid);Marshal.StructureToPtr(o.Guid,guid,false);
     Marshal.StructureToPtr(new ObjFormat{Guid=guid,Offset=(uint)o.Offset,Type=o.Type&0x00FFFFFF,Flags=0},IntPtr.Add(fmt,n*objSize),false);
    }
    d.Size=(offset+3)&~3;var f=new Format{Size=(uint)Marshal.SizeOf(typeof(Format)),ObjSize=(uint)objSize,Flags=1,DataSize=(uint)d.Size,Count=(uint)d.Objects.Count,Objects=fmt};
    Check(Call<SetFormat>(d.Ptr,11)(d.Ptr,ref f),"SetDataFormat");
   }finally{foreach(var p in allocations)Marshal.FreeHGlobal(p);Marshal.FreeHGlobal(fmt);}
   Check(Call<SetCoop>(d.Ptr,13)(d.Ptr,hwnd,10),"SetCooperativeLevel");
   foreach(var o in d.Objects.Where(o=>o.Kind=="Asse")){
    var r=new Range{Size=(uint)Marshal.SizeOf(typeof(Range)),HeaderSize=16,Obj=o.Type,How=2,Min=-1000,Max=1000};
    int result=Call<Property>(d.Ptr,6)(d.Ptr,new IntPtr(4),ref r);
    if(result<0){r.Min=0;r.Max=65535;result=Call<Property>(d.Ptr,5)(d.Ptr,new IntPtr(4),ref r);}
    if(result>=0){o.Min=r.Min;o.Max=r.Max;}
   }
   hr=Call<Simple>(d.Ptr,7)(d.Ptr);d.Status=hr<0?L.T("Not acquired"):L.T("Active");
  }
  static void Check(int hr,string op){if(hr<0)throw new InvalidOperationException(op+" 0x"+hr.ToString("X8"));}
  public void Dispose(){foreach(var d in Devices)d.Dispose();Devices.Clear();if(handle!=IntPtr.Zero){Call<Release>(handle,2)(handle);handle=IntPtr.Zero;}}
 }
}
