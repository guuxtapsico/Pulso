using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Pulso {
partial class MainPanel {
 const string SetupDigest="1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032";
 string SetupFile {get{return Path.Combine(Program.folder,"Motores","PawnIO_setup.exe");}}
 string SeenFile {get{return Path.Combine(Path.GetDirectoryName(prefs),"aviso-pawnio-2");}}
 bool setupShown;
 bool checkedSensors;
 void CheckSensors(){
 if(checkedSensors||Program.test||!hw.pawn||!hw.admin||last.Count==0)return;
 checkedSensors=true;
 var state="PawnIO detectado";
 if(hw.advanced)state+=" · "+string.Join(", ",new[]{"cTemp","cVolt","soc","cPower"}.Where(last.ContainsKey));
 else state+=" · "+hw.advError;
 try{Directory.CreateDirectory(Path.GetDirectoryName(prefs));File.WriteAllText(SeenFile,state);}catch{}
 }
 static bool DriverInstalled(){return Hardware.DriverInstalled();}
 void StartupNotice(){
 if(Program.test||hw.pawn)return;
 bool requested=Array.IndexOf(Environment.GetCommandLineArgs(),"--instalar-pawnio")>=0;
 if(requested||!File.Exists(SeenFile))InstallNotice(requested);
 }
 void InstallNotice(bool requested){
 if(setupShown||closing)return;
 if(!Program.test&&DriverInstalled()){RestartForSensors();return;}
 setupShown=true;
 var content=new StackPanel{Margin=new Thickness(24,22,24,22)};
 var dialog=new Window{Title="Pulso · Sensores da CPU",Owner=this,ShowInTaskbar=false,FontFamily=FontFamily,Width=428,WindowStartupLocation=WindowStartupLocation.CenterOwner,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.Height,Background=B(panel),Content=Box(content,panel,0,0,"#3F5660")};
 var head=Put(content,GridOf(46,-1));
 var icon=Put(head,Box(G("\uE950",20,mint),"#1B3939",8));icon.Width=36;icon.Height=36;icon.HorizontalAlignment=HorizontalAlignment.Left;
 var title=Put(head,T("Sensores da CPU",19,white,true),1);
 var body=Put(content,Gap(T("O driver PawnIO permite ler temperatura, tensão e potência da CPU. A instalação requer permissão de administrador.",14,"#CDD7E5"),0,15,0,6));body.TextWrapping=TextWrapping.Wrap;
 var detail=Put(content,Gap(T("PawnIO 2.2.0  ·  Edição oficial assinada",12.5,muted),0,4,0,4));
 var progress=Put(content,Gap(new ProgressBar{IsIndeterminate=true,Height=4,Foreground=B(mint),Background=B(edge),BorderThickness=new Thickness(0),Visibility=Visibility.Collapsed},0,14));
 var actions=Put(content,Gap(GridOf(-1,0,0),0,17));
 bool running=false,finished=false,reopen=false;
 var skip=Put(actions,Btn("Agora não",dialog.Close,muted,"Transparent",13,9),1);
 var go=Put(actions,Gap(Btn("Instalar",()=>{},ink,mint,19,9),8),2);
 dialog.Closing+=(s,e)=>{if(running)e.Cancel=true;};
 dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape&&!running)dialog.Close();};
 Action mark=()=>{try{Directory.CreateDirectory(Path.GetDirectoryName(prefs));File.WriteAllText(SeenFile,"2.2.0");}catch{}};
 Action begin=async ()=>{
 if(running||finished||!dialog.IsVisible)return;
 if(Program.test){dialog.Close();return;}
 running=true;mark();actions.Visibility=Visibility.Collapsed;progress.Visibility=Visibility.Visible;
 title.Text=hw.admin?"Instalando o PawnIO":"Preparando a instalação";
 body.Text=hw.admin?"Estamos instalando o driver para ler os sensores da CPU.":"Confirme a abertura do Pulso como administrador para instalar o driver dos sensores da CPU.";
 try{
 await Task.Delay(hw.admin?500:1100);
 if(!hw.admin){
 Save();
 using(var elevated=Process.Start(new ProcessStartInfo(Program.path,"--restart --instalar-pawnio"){UseShellExecute=true,Verb="runas",WorkingDirectory=Program.folder})){
 if(elevated==null)throw new InvalidOperationException("Não foi possível abrir o Pulso como administrador.");}
 running=false;finished=true;dialog.Close();Close();return;
 }
 int code=await Task.Run(()=>InstallVerified());
 if(code==3010){
 title.Text="Reinicialização necessária";body.Text="O PawnIO foi instalado. Reinicie o Windows para ativar o driver.";detail.Text="";
 }else if(code==0&&DriverInstalled()){
 title.Text="PawnIO instalado";body.Text="O Pulso vai reabrir para identificar os sensores.";detail.Text="";
 await Task.Delay(1300);reopen=true;running=false;finished=true;dialog.Close();return;
 }else throw new InvalidOperationException("Não foi possível confirmar o driver. Código "+code+". Tente novamente em Sensores avançados.");
 }catch(Win32Exception e){
 title.Text=e.NativeErrorCode==1223?"Instalação cancelada":"Falha na instalação";
 body.Text=e.NativeErrorCode==1223?"Você pode instalar depois em Sensores avançados.":e.Message;
 }catch(Exception e){
 title.Text="Instalação não concluída";body.Text=e.GetBaseException().Message;
 }
 running=false;finished=true;detail.Visibility=progress.Visibility=skip.Visibility=Visibility.Collapsed;
 actions.Visibility=Visibility.Visible;((TextBlock)go.Content).Text="Continuar";
 };
 go.Click+=(s,e)=>{if(finished)dialog.Close();else begin();};
 dialog.ContentRendered+=async(s,e)=>{
 if(Program.test){await Task.Delay(240);
 #if DIAGNOSTIC
 Snapshot(dialog,"aviso");
 #endif
 dialog.Close();return;}
 if(requested)begin();
 };
 dialog.ShowDialog();setupShown=false;
 if(!Program.test)mark();
 if(reopen)RestartForSensors();
 }
 int InstallVerified(){
 if(DriverInstalled())return 0;
 using(var file=new FileStream(SetupFile,FileMode.Open,FileAccess.Read,FileShare.Read))
 using(var hash=SHA256.Create()){
 if(BitConverter.ToString(hash.ComputeHash(file)).Replace("-","")!=SetupDigest)
 throw new InvalidDataException("O instalador não corresponde à versão oficial. Extraia o pacote original do Pulso novamente.");
 using(var process=Process.Start(new ProcessStartInfo(SetupFile,"-install -silent"){WorkingDirectory=Path.GetDirectoryName(SetupFile),UseShellExecute=false,CreateNoWindow=true})){
 process.WaitForExit();return process.ExitCode;}
 }
 }
 void RestartForSensors(){
 if(!hw.admin){Elevate();return;}
 try{Save();Process.Start(new ProcessStartInfo(Program.path,"--restart"){UseShellExecute=false,WorkingDirectory=Program.folder});Close();}
 catch{Notice("Reabra o Pulso para atualizar os sensores.");}
 }
}
}
