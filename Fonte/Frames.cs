using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Linq;
using System.IO;

namespace Pulso {
class Frames:IDisposable {
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 readonly string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Motores","PresentMon.exe");
 readonly string session="PulsoFPS"+Process.GetCurrentProcess().Id;
 readonly uint self=(uint)Process.GetCurrentProcess().Id;
 class Record{public long tick;public double ms;public string chain;}
 readonly List<Record> rows=new List<Record>();
 readonly Stopwatch watch=Stopwatch.StartNew();
 Process process;
 int pidIndex=-1,timeIndex=-1,chainIndex=-1;
 volatile uint focus;
 public string target="";
 public bool Running {get{var p=process;try{return p!=null&&!p.HasExited;}catch(InvalidOperationException){return false;}}}
 public void Start(){
 if(Running)return;
 if(process!=null){process.Dispose();process=null;}
 pidIndex=timeIndex=chainIndex=-1;
 var start=new ProcessStartInfo(exe,"--session_name "+session+" --v1_metrics --output_stdout --no_console_stats --no_track_input --no_track_gpu --no_track_display");
 start.CreateNoWindow=true;start.UseShellExecute=false;start.RedirectStandardOutput=true;start.RedirectStandardError=true;
 process=new Process{StartInfo=start};
 process.OutputDataReceived+=(s,e)=>{if(e.Data!=null)Parse(e.Data);};
 process.Start();process.BeginOutputReadLine();process.BeginErrorReadLine();
 }
 internal void Parse(string line){
 string[] f=line.Split(',');
 if(f.Length<4)return;
 if(pidIndex<0){
 pidIndex=Array.FindIndex(f,v=>v.Equals("ProcessID",StringComparison.OrdinalIgnoreCase));
 timeIndex=Array.FindIndex(f,v=>v.Equals("MsBetweenPresents",StringComparison.OrdinalIgnoreCase));
 chainIndex=Array.FindIndex(f,v=>v.Equals("SwapChainAddress",StringComparison.OrdinalIgnoreCase));
 return;}
 if(timeIndex<0||chainIndex<0||f.Length<=Math.Max(timeIndex,Math.Max(pidIndex,chainIndex)))return;
 uint pid;double ms;
 if(!uint.TryParse(f[pidIndex],out pid)||pid==0||pid!=focus||!double.TryParse(f[timeIndex],NumberStyles.Float,CultureInfo.InvariantCulture,out ms)||ms<=0||ms>10000)return;
 lock(rows){if(focus!=pid)return;target=f[0];rows.Add(new Record{tick=watch.ElapsedMilliseconds,ms=ms,chain=f[chainIndex]});if(rows.Count>40000)rows.RemoveRange(0,10000);}
 }
 public void Read(Dictionary<string,double> m){
 if(!Running)return;uint pid;GetWindowThreadProcessId(GetForegroundWindow(),out pid);
 lock(rows){
 if(pid!=self&&pid!=focus&&pid!=0){focus=pid;target="";rows.Clear();}
 Calculate(m);
 }}
 internal void Calculate(Dictionary<string,double> m){
 long now=watch.ElapsedMilliseconds;rows.RemoveAll(r=>now-r.tick>10000);
 var group=rows.Where(r=>now-r.tick<=1600).GroupBy(r=>r.chain).OrderByDescending(g=>g.Count()).FirstOrDefault();
 if(group==null||group.Count()<2)return;
 double mean=group.Average(r=>r.ms);
 m["fps"]=1000/mean;m["frame"]=mean;
 var all=rows.Where(r=>r.chain==group.Key).Select(r=>r.ms).ToArray();
 if(all.Length>=100)m["low"]=1000/all.OrderByDescending(v=>v).Take((int)Math.Ceiling(all.Length*.01)).Average();
 }
 public void Dispose(){
 if(process==null)return;
 try{if(Running){
 using(var stop=Process.Start(new ProcessStartInfo(exe,"--session_name "+session+" --terminate_existing_session"){UseShellExecute=false,CreateNoWindow=true}))stop.WaitForExit(1800);
 if(!process.WaitForExit(2000))process.Kill();
 }}catch{}finally{process.Dispose();process=null;lock(rows){rows.Clear();target="";}}
 }
}
}
