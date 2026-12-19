using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Management;
using System.Net.NetworkInformation;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.ServiceProcess;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;

namespace Pulso {
using Map=Dictionary<string,double>;
class Metric {
 public string id,title,shortName,unit,hint,component;
 public int decimals;
 public Metric(string i,string t,string s,string u,int d=0,string h=""){id=i;title=t;shortName=s;unit=u;decimals=d;hint=h;}
 public string Format(Map x) {double v; if(!x.TryGetValue(id,out v))return "—";
 string format=id=="volt"?"0.000###":id=="temp"&&v==Math.Truncate(v)?"0":"F"+decimals;
 return v.ToString(format)+(unit==""?"":" "+unit);}
}
class Hardware : IDisposable {
 [DllImport("kernel32.dll")] static extern bool GetLogicalProcessorInformation(IntPtr p,ref uint size);
 [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In,Out] ulong[] m);
 [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
 [DllImport("psapi.dll")] static extern bool GetPerformanceInfo([Out] byte[] p,int len);
 [DllImport("pdh.dll")] static extern uint PdhOpenQuery(string src,IntPtr u,out IntPtr q);
 [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(IntPtr q,string name,IntPtr u,out IntPtr c);
 [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr q);
 [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterValue(IntPtr c,uint fmt,IntPtr t,out Val val);
 [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr q);
 [StructLayout(LayoutKind.Explicit)] struct Val{[FieldOffset(0)]public uint status;[FieldOffset(8)]public double value;}
 IntPtr query;
 Dictionary<string,IntPtr> pdh=new Dictionary<string,IntPtr>();
 public List<int[]> cores=new List<int[]>();
 public int threads=Math.Min(Environment.ProcessorCount,64);
 public string cpu="Processador",board="Placa-mãe",gpu="NVIDIA",ram="Memória física";
 public double nominal=0,ramSpeed,ramSize;
 public List<string> drives=new List<string>();
 public List<Metric> extras=new List<Metric>();
 public static bool IsAdministrator(){return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);}
 public static bool DriverInstalled(){
 using(var key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO"))
 using(var pkg=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO"))
 return key!=null||pkg!=null;
 }
 public bool admin=IsAdministrator();
 public bool pawn,advanced;
 public string advError="";
 public Frames frames=new Frames();
 Computer computer;
 Nvidia nv=new Nvidia();
 void Add(string key,string path){IntPtr c;if(PdhAddEnglishCounterW(query,path,IntPtr.Zero,out c)==0)pdh[key]=c;}
 void Wmi(string select,Action<ManagementBaseObject> a){
 try{using(var s=new ManagementObjectSearcher("SELECT "+select))using(var items=s.Get())foreach(ManagementBaseObject b in items)using(b)a(b);}catch{}}
 public Hardware(){
 Wmi("Name,MaxClockSpeed FROM Win32_Processor",b=>{cpu=b["Name"].ToString().Trim().Replace("  "," ");nominal=Convert.ToDouble(b["MaxClockSpeed"]);});
 Wmi("Product FROM Win32_BaseBoard",b=>board=b["Product"].ToString().Trim());
 int sticks=0;
 Wmi("Capacity,ConfiguredClockSpeed FROM Win32_PhysicalMemory",b=>{sticks++;ramSize+=Convert.ToDouble(b["Capacity"])/1073741824;ramSpeed=Convert.ToDouble(b["ConfiguredClockSpeed"]);});
 if(sticks>0)ram=ramSize+" GB  ·  "+sticks+(sticks==1?" módulo":" módulos")+(ramSpeed>0?"  ·  "+ramSpeed+" MT/s":"");
 uint len=0;GetLogicalProcessorInformation(IntPtr.Zero,ref len);
 IntPtr ptr=Marshal.AllocHGlobal((int)len);
 try{if(GetLogicalProcessorInformation(ptr,ref len))for(int i=0;i+32<=len;i+=32)if(Marshal.ReadInt32(ptr,i+8)==0){
 long mask=Marshal.ReadInt64(ptr,i);var group=Enumerable.Range(0,threads).Where(t=>(mask&(1L<<t))!=0).ToArray();if(group.Length>0)cores.Add(group);
 }}finally{Marshal.FreeHGlobal(ptr);}
 if(cores.Count==0)for(int i=0;i<threads;i++)cores.Add(new[]{i});
 foreach(var d in DriveInfo.GetDrives())if(d.DriveType==DriveType.Fixed&&d.IsReady)drives.Add(d.Name.Substring(0,2));
 PdhOpenQuery(null,IntPtr.Zero,out query);
 for(int i=0;i<threads;i++){
 string prefix=@"\Processor Information(0,"+i+@")\";
 Add("t"+i,prefix+"% Processor Time");Add("f"+i,prefix+"% Processor Performance");
 }
 Add("cpu",@"\Processor Information(_Total)\% Processor Time");
 Add("queue",@"\System\Processor Queue Length");
 Add("page",@"\Memory\Pages/sec");
 Add("diskR",@"\PhysicalDisk(_Total)\Disk Read Bytes/sec");
 Add("diskW",@"\PhysicalDisk(_Total)\Disk Write Bytes/sec");
 Add("diskI",@"\PhysicalDisk(_Total)\% Idle Time");
 foreach(string d in drives){
 string prefix=@"\LogicalDisk("+d+@")\";
 Add(d+"R",prefix+"Disk Read Bytes/sec");Add(d+"W",prefix+"Disk Write Bytes/sec");Add(d+"I",prefix+"% Idle Time");
 }
 PdhCollectQueryData(query);
 gpu=nv.Name;
 pawn=DriverInstalled();
 if(pawn&&admin)OpenAdvanced();
 }
 void OpenAdvanced(){
 // Recheck the driver after a reboot without changing the Windows startup type.
 try{using(var service=new ServiceController("PawnIO")){
 if(service.Status==ServiceControllerStatus.Stopped&&service.StartType!=ServiceStartMode.Disabled)service.Start();
 if(service.Status==ServiceControllerStatus.StartPending)service.WaitForStatus(ServiceControllerStatus.Running,TimeSpan.FromSeconds(3));
 }}catch(Exception e){advError=e.GetBaseException().Message;}
 try{
 computer=new Computer{IsCpuEnabled=true,IsMotherboardEnabled=true};
 computer.Open();
 var first=new Map();Advanced(first,true);
 if(!first.ContainsKey("cTemp")||!first.ContainsKey("cVolt")){
 System.Threading.Thread.Sleep(180);Advanced(first,true);
 }
 advanced=first.Count>0;
 if(!advanced&&advError=="")advError="O driver não retornou leituras.";
 }catch(Exception e){advError=e.GetBaseException().Message;}
 }
 void Advanced(Map m,bool discover){
 foreach(var hw in computer.Hardware)try{ReadHw(hw,m,discover);}catch(Exception e){advError=e.GetBaseException().Message;}
 }
 void ReadHw(IHardware hw,Map m,bool discover){
 hw.Update();
 foreach(var s in hw.Sensors){
 if(!s.Value.HasValue)continue;
 string unit;int dec=0;
 switch(s.SensorType){
 case SensorType.Voltage:unit="V";dec=3;break;
 case SensorType.Temperature:unit="°C";dec=1;break;
 case SensorType.Power:unit="W";dec=1;break;
 case SensorType.Current:unit="A";dec=1;break;
 case SensorType.Clock:unit="MHz";break;
 case SensorType.Fan:unit="RPM";break;
 case SensorType.Factor:unit="×";dec=1;break;
 default:continue;
 }
 string name=s.Name,key="lh"+s.Identifier;
 if(hw.HardwareType==HardwareType.Cpu){
 if(unit=="°C"&&(name.Contains("Tctl/Tdie")||name=="CPU Package"||name=="Core (Tdie)"))key="cTemp";
 if(unit=="W"&&name.Contains("Package"))key="cPower";
 if(unit=="V"&&(name.StartsWith("Core (SVI")||name=="CPU Core"))key="cVolt";
 if(unit=="V"&&name.StartsWith("SoC"))key="soc";
 }
 if(discover&&key.StartsWith("lh")&&!extras.Any(a=>a.id==key))extras.Add(new Metric(key,name,name,unit,dec,hw.Name+" · "+s.SensorType){component=hw.HardwareType==HardwareType.Cpu?"CPU":"PLACA"});
 double v=s.Value.Value;if(!double.IsNaN(v)&&!double.IsInfinity(v))m[key]=v;
 }
 foreach(var sub in hw.SubHardware)ReadHw(sub,m,discover);
 }
 Stopwatch clock=Stopwatch.StartNew();
 long lastNet;Dictionary<string,long[]> previous=new Dictionary<string,long[]>();
 void Network(Map m){
 long now=clock.ElapsedMilliseconds;long rx=0,tx=0;int seen=0;
 var current=new Dictionary<string,long[]>();
 foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
 if(nic.OperationalStatus!=OperationalStatus.Up||nic.NetworkInterfaceType==NetworkInterfaceType.Loopback||nic.NetworkInterfaceType==NetworkInterfaceType.Tunnel)continue;
 try{var data=nic.GetIPStatistics();long[] old;
 long[] values={data.BytesReceived,data.BytesSent};current[nic.Id]=values;
 if(previous.TryGetValue(nic.Id,out old)){rx+=Math.Max(0,values[0]-old[0]);tx+=Math.Max(0,values[1]-old[1]);seen++;}
 }catch{}
 }
 if(seen>0&&now>lastNet){m["rx"]=rx*0.008/(now-lastNet);m["tx"]=tx*0.008/(now-lastNet);m["rxB"]=rx*0.001/(now-lastNet);m["txB"]=tx*0.001/(now-lastNet);}
 previous=current;lastNet=now;
 }
 public Map Sample(){
 Map m=new Map();
 if(PdhCollectQueryData(query)==0)foreach(var pair in pdh){Val v;
 if(PdhGetFormattedCounterValue(pair.Value,0x8200,IntPtr.Zero,out v)!=0||v.status>1||double.IsNaN(v.value)||double.IsInfinity(v.value))continue;
 double n=Math.Max(0,v.value);string k=pair.Key;
 if(k.StartsWith("f")){n=n*nominal/100;if(n<1||n>10000)continue;}
 if(k.EndsWith("R")||k.EndsWith("W"))n/=1048576;
 if(k.EndsWith("I"))n=Math.Max(0,100-n);
 if(k.StartsWith("t")||k=="cpu")n=Math.Min(100,n);
 m[k]=n;}
 for(int i=0;i<cores.Count;i++){
 foreach(string p in new[]{"t","f"}){
 var vals=cores[i].Select(t=>p+t).Where(m.ContainsKey).Select(k=>m[k]).ToList();
 if(vals.Count==cores[i].Length)m[(p=="t"?"load":"freq")+i]=vals.Average();
 }}
 var freqs=Enumerable.Range(0,cores.Count).Select(i=>"freq"+i).Where(m.ContainsKey).Select(k=>m[k]).ToList();
 if(freqs.Count==cores.Count&&freqs.Count>0){m["mhz"]=freqs.Average();m["maxMhz"]=freqs.Max();}
 ulong[] mem=new ulong[8];mem[0]=64;
 if(GlobalMemoryStatusEx(mem)){
 double total=mem[1]/1073741824.0,free=mem[2]/1073741824.0;
 m["ram"]=100*(1-free/total);m["used"]=total-free;m["free"]=free;m["total"]=total;
 }
 byte[] perf=new byte[104];if(GetPerformanceInfo(perf,104)){
 double scale=BitConverter.ToUInt64(perf,80)/1073741824.0;
 m["commit"]=BitConverter.ToUInt64(perf,8)*scale;m["limit"]=BitConverter.ToUInt64(perf,16)*scale;m["cache"]=BitConverter.ToUInt64(perf,48)*scale;
 m["handles"]=BitConverter.ToUInt32(perf,88);m["procs"]=BitConverter.ToUInt32(perf,92);m["threads"]=BitConverter.ToUInt32(perf,96);}
 m["up"]=GetTickCount64()/3600000.0;
 if(ramSpeed>0)m["ramSpeed"]=ramSpeed;
 foreach(string d in drives)try{var disk=new DriveInfo(d+@"\");double free=disk.TotalFreeSpace; m[d+"free"]=free/1073741824;m[d+"used"]=100*(1-free/disk.TotalSize);}catch{}
 try{Network(m);}catch{}
 try{nv.Read(m);}catch{}
 if(advanced)try{Advanced(m,false);}catch{}
 frames.Read(m);
 return m;
 }
 public void Dispose(){frames.Dispose();if(query!=IntPtr.Zero)PdhCloseQuery(query);nv.Dispose();if(computer!=null)try{computer.Close();}catch{}}
}

class Nvidia:IDisposable {
 const string lib="nvml.dll";
 [DllImport(lib)] static extern int nvmlInit_v2();
 [DllImport(lib)] static extern int nvmlShutdown();
 [DllImport(lib)] static extern int nvmlDeviceGetHandleByIndex_v2(uint i,out IntPtr h);
 [DllImport(lib)] static extern int nvmlDeviceGetName(IntPtr h,StringBuilder b,uint n);
 [DllImport(lib)] static extern int nvmlDeviceGetTemperature(IntPtr h,int kind,out uint v);
 [StructLayout(LayoutKind.Explicit,Size=40)] struct Field {
 [FieldOffset(0)]public uint id;
 [FieldOffset(4)]public uint scope;
 [FieldOffset(24)]public int type;
 [FieldOffset(28)]public int status;
 [FieldOffset(32)]public double number;
 [FieldOffset(32)]public uint integer;
 }
 [DllImport(lib)] static extern int nvmlDeviceGetFieldValues(IntPtr device,int count,[In,Out] Field[] fields);
 bool fieldApi=true;
 void HighResolution(Map m){
 if(!fieldApi)return;
 // NVML_FI_DEV_GPU_TEMP, NVML_FI_DEV_POWER_INSTANT, NVML_FI_DEV_POWER_AVERAGE.
 var fields=new[]{new Field{id=308,status=-1},new Field{id=186,status=-1},new Field{id=185,status=-1}};
 try{
 if(nvmlDeviceGetFieldValues(h,fields.Length,fields)!=0)return;
 foreach(var f in fields){
 if(f.status!=0)continue;
 if(f.id==308&&f.type==0&&f.number>=-40&&f.number<=150)m["temp"]=f.number;
 if((f.id==185||f.id==186)&&f.type==1&&f.integer<3000000)m[f.id==186?"power":"avgW"]=f.integer/1000.0;
 }
 }catch(EntryPointNotFoundException){fieldApi=false;}
 }
 [DllImport(lib)] static extern int nvmlDeviceGetUtilizationRates(IntPtr h,out Util u);
 [DllImport(lib)] static extern int nvmlDeviceGetMemoryInfo(IntPtr h,out Memory v);
 [DllImport(lib)] static extern int nvmlDeviceGetMemoryInfo_v2(IntPtr h,ref Memory2 v);
 [DllImport(lib)] static extern int nvmlDeviceGetClockInfo(IntPtr h,int kind,out uint v);
 [DllImport(lib)] static extern int nvmlDeviceGetPowerUsage(IntPtr h,out uint v);
 [DllImport(lib)] static extern int nvmlDeviceGetPowerManagementLimit(IntPtr h,out uint v);
 [DllImport(lib)] static extern int nvmlDeviceGetFanSpeed(IntPtr h,out uint v);
 [DllImport(lib)] static extern int nvmlDeviceGetFanSpeedRPM(IntPtr h,ref FanSpeed info);
 struct FanSpeed { public uint version,fan,rpm; }
 bool supportsRpm=true;
 [DllImport(lib)] static extern int nvmlDeviceGetEncoderUtilization(IntPtr h,out uint v,out uint period);
 [DllImport(lib)] static extern int nvmlDeviceGetDecoderUtilization(IntPtr h,out uint v,out uint period);
 [DllImport(lib)] static extern int nvmlDeviceGetCurrPcieLinkWidth(IntPtr h,out uint v);
 [DllImport(lib)] static extern int nvmlDeviceGetCurrPcieLinkGeneration(IntPtr h,out uint v);
 [DllImport(lib)] static extern int nvmlDeviceGetPcieThroughput(IntPtr h,int type,out uint v);
 [DllImport(lib)] static extern int nvmlDeviceGetPerformanceState(IntPtr h,out uint v);
 struct Memory { public ulong total,free,used; }
 struct Memory2 { public uint version;public ulong total,reserved,free,used; }
 bool memoryV2=true;
 struct Util { public uint gpu,memory; }
 [DllImport("nvapi64.dll",EntryPoint="nvapi_QueryInterface")] static extern IntPtr Query(uint token);
 delegate int Initialize();
 delegate int Devices([Out]IntPtr[] dev,out int count);
 delegate int Voltage(IntPtr dev,ref Rails volt);
 delegate int Tach(IntPtr dev,out uint speed);
 [StructLayout(LayoutKind.Explicit,Size=76)] struct Rails{[FieldOffset(0)]public uint version;[FieldOffset(40)]public ulong micro;}
 IntPtr h,device;bool init;Voltage voltage;Tach tach;
 public string Name="NVIDIA · sem conexão";
 public Nvidia(){
 try{if(nvmlInit_v2()!=0)return;init=true;
 if(nvmlDeviceGetHandleByIndex_v2(0,out h)!=0)return;StringBuilder b=new StringBuilder(128);if(nvmlDeviceGetName(h,b,128)==0)Name=b.ToString();
 if(((Initialize)Marshal.GetDelegateForFunctionPointer(Query(0x0150E828),typeof(Initialize)))()!=0)return;
 var dev=new IntPtr[64];int count;
 if(((Devices)Marshal.GetDelegateForFunctionPointer(Query(0xE5AC921F),typeof(Devices)))(dev,out count)!=0||count!=1)return;
 device=dev[0];
 var p=Query(0x465F9BCF);if(p!=IntPtr.Zero)voltage=(Voltage)Marshal.GetDelegateForFunctionPointer(p,typeof(Voltage));
 p=Query(0x5F608315);if(p!=IntPtr.Zero)tach=(Tach)Marshal.GetDelegateForFunctionPointer(p,typeof(Tach));
 }catch{}
 }
 public void Read(Map m){
 if(h==IntPtr.Zero)return;
 uint n,t;Util u;Memory a;
 if(nvmlDeviceGetUtilizationRates(h,out u)==0){m["gpu"]=u.gpu;m["memLoad"]=u.memory;}
 HighResolution(m);
 if(!m.ContainsKey("temp")&&nvmlDeviceGetTemperature(h,0,out n)==0)m["temp"]=n;
 if(memoryV2)try{
 var v=new Memory2{version=0x02000028};
 if(nvmlDeviceGetMemoryInfo_v2(h,ref v)==0&&v.total>0){
 m["vram"]=v.used/1073741824.0;m["vtotal"]=v.total/1073741824.0;m["vfree"]=v.free/1073741824.0;m["vpercent"]=v.used*100.0/v.total;m["reserved"]=v.reserved/1048576.0;
 }else memoryV2=false;
 }catch(EntryPointNotFoundException){memoryV2=false;}
 if(!memoryV2&&nvmlDeviceGetMemoryInfo(h,out a)==0&&a.total>0){m["vram"]=a.used/1073741824.0;m["vtotal"]=a.total/1073741824.0;m["vfree"]=a.free/1073741824.0;m["vpercent"]=a.used*100.0/a.total;}
 if(nvmlDeviceGetClockInfo(h,0,out n)==0)m["gclock"]=n;
 if(nvmlDeviceGetClockInfo(h,2,out n)==0)m["mclock"]=n;
 if(nvmlDeviceGetPowerManagementLimit(h,out n)==0)m["limitW"]=n/1000.0;
 if(nvmlDeviceGetFanSpeed(h,out n)==0)m["fan"]=n;
 if(voltage!=null){var volts=new Rails{version=0x1004c};if(voltage(device,ref volts)==0&&volts.micro>0&&volts.micro<3000000)m["volt"]=volts.micro/1000000.0;}
 if(supportsRpm)try{var speed=new FanSpeed{version=0x0100000C};
 if(nvmlDeviceGetFanSpeedRPM(h,ref speed)==0)m["rpm"]=speed.rpm;else supportsRpm=false;
 }catch(EntryPointNotFoundException){supportsRpm=false;}
 if(!supportsRpm&&tach!=null&&tach(device,out n)==0)m["rpm"]=n;
 if(nvmlDeviceGetEncoderUtilization(h,out n,out t)==0)m["enc"]=n;
 if(nvmlDeviceGetDecoderUtilization(h,out n,out t)==0)m["dec"]=n;
 if(nvmlDeviceGetCurrPcieLinkWidth(h,out n)==0)m["pcie"]=n;
 if(nvmlDeviceGetCurrPcieLinkGeneration(h,out n)==0)m["gen"]=n;
 if(nvmlDeviceGetPerformanceState(h,out n)==0)m["state"]=n;
 if(nvmlDeviceGetPcieThroughput(h,0,out n)==0)m["gtx"]=n/1024.0;
 if(nvmlDeviceGetPcieThroughput(h,1,out n)==0)m["grx"]=n/1024.0;
 }
 public void Dispose(){if(init)nvmlShutdown();}
}
}
