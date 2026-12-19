using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Shell;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
using Forms=System.Windows.Forms;
using Map=System.Collections.Generic.Dictionary<string,double>;
[assembly:AssemblyTitle("Pulso")]
[assembly:AssemblyDescription("Painel de sensores e overlay para Windows")]
[assembly:AssemblyVersion("1.2.0.0")]
[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
namespace Pulso {
static class Program{
 public static string path=Assembly.GetExecutingAssembly().Location;
 public static string folder=Path.GetDirectoryName(path);
 public static bool test;
 public static readonly string Data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Pulso");
 public static string ActivationFile {get{return Path.Combine(test?folder:Data,"abrir-"+Process.GetCurrentProcess().SessionId+".signal");}}
 static void Wake(){
 try{
 string file=ActivationFile;
 Directory.CreateDirectory(Path.GetDirectoryName(file));
 File.WriteAllText(file,DateTime.UtcNow.Ticks.ToString());
 }catch{MessageBox.Show("Clique no ícone do Pulso ao lado do relógio para abrir o painel.","Pulso");}
 }
 static bool FullAccessNeeded(){
 if(Hardware.DriverInstalled())return true;
 try{var lines=File.ReadAllLines(Path.Combine(Data,"painel.ini"));return lines.Length>6&&lines[6].Split('|').Any(x=>x=="fps"||x=="low"||x=="frame");}catch{return false;}
 }
 internal static bool NeedsPermission(){return !Hardware.IsAdministrator()&&FullAccessNeeded();}
 static bool RequestFullAccess(){
 if(test||!NeedsPermission())return false;
 try{using(var child=Process.Start(new ProcessStartInfo(path,"--restart"){UseShellExecute=true,Verb="runas",WorkingDirectory=folder}))return child!=null;}
 catch(System.ComponentModel.Win32Exception){return false;}
 }
 [STAThread]static void Main(string[] args){
 #if DIAGNOSTIC
 test=args.Contains("--test");
 #else
 test=false;
 #endif
 Thread.CurrentThread.CurrentCulture=CultureInfo.GetCultureInfo("pt-BR");
 AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{
 string name=new AssemblyName(e.Name).Name;if(name.Contains("/")||name.Contains("\\")||name.EndsWith(".resources"))return null;
 string file=Path.Combine(folder,"Motores",name+".dll");return File.Exists(file)?Assembly.LoadFrom(file):null;};
 try{
 Mutex guard;
 try{guard=new Mutex(false,test?@"Local\PulsoCheck":@"Local\PulsoMonitorDesktop");}
 catch(UnauthorizedAccessException){Wake();return;}
 using(var mutex=guard){
 bool own=false;try{own=mutex.WaitOne(args.Contains("--restart")?12000:250);}catch(AbandonedMutexException){own=true;}
 if(!own){Wake();return;}
 try{
 if(!File.Exists(Path.Combine(folder,"Motores","LibreHardwareMonitorLib.dll")))throw new FileNotFoundException("Extraia a pasta completa do Pulso. Mantenha a pasta Motores ao lado do Pulso.exe.");
 if(!RequestFullAccess())Run();
 }finally{mutex.ReleaseMutex();}
 }
 }catch(Exception e){if(test)File.WriteAllText(Path.Combine(folder,"erro.txt"),e.ToString());else MessageBox.Show(e.GetBaseException().Message,"Pulso · erro");Environment.ExitCode=1;}
 }
 static void Run(){
 var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
 using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml"))app.Resources=(ResourceDictionary)XamlReader.Load(input);
 var pending=Task.Run(()=>new Hardware());
 var splash=MainPanel.LoadingWindow();
 app.MainWindow=splash;
 Exception failure=null;
 app.Startup+=async(s,e)=>{
 try{
 if(!test&&!pending.IsCompleted)splash.Show();
 var hw=await pending;
 if(app.Dispatcher.HasShutdownStarted)return;
 var panel=new MainPanel(hw);
 app.MainWindow=panel;panel.Show();splash.Close();
 }catch(Exception ex){failure=ex;app.Shutdown();}
 };
 try{app.Run();}finally{if(pending.Status==TaskStatus.RanToCompletion)pending.Result.Dispose();}
 if(failure!=null)throw failure;
 }
}
partial class MainPanel{
 internal static Window LoadingWindow(){
 var elements=new StackPanel{Margin=new Thickness(25,20,25,20)};
 Put(elements,T("Pulso",22,mint,true));
 Put(elements,Gap(T("Conectando sensores…",14,white),0,6,0,16));
 Put(elements,new ProgressBar{Height=3,IsIndeterminate=true,Foreground=B(mint),Background=B(edge),BorderThickness=new Thickness(0)});
 return new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen,
 Background=B(panel),Title="Pulso · Iniciando",FontFamily=new FontFamily("Segoe UI"),Width=325,SizeToContent=SizeToContent.Height,Content=Box(elements,panel,0,0,edge)};
 }
 [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint vk);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(System.Drawing.Point pt);
 [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 Hardware hw;
 string key="F8";
 IntPtr handle;
 bool registered,closing,working;
 HashSet<string> selected=new HashSet<string>();
 string[] defaults={"cpu","mhz","gpu","temp","volt","used"};
 string prefs=Path.Combine(Program.Data,"painel.ini");
 FileSystemWatcher activation;
 void ListenForLaunch(){
 try{
 var trigger=Program.ActivationFile;var dir=Path.GetDirectoryName(trigger);
 Directory.CreateDirectory(dir);
 activation=new FileSystemWatcher(dir,Path.GetFileName(trigger)){NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.FileName|NotifyFilters.Size};
 FileSystemEventHandler focus=(s,e)=>{if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(Restore));};
 activation.Created+=focus;activation.Changed+=focus;activation.EnableRaisingEvents=true;
 }catch{Notice("Use o ícone ao lado do relógio para voltar ao painel.");}
 }
 Map last=new Map();
 DispatcherTimer timer,saveTimer,noticeTimer;
 Forms.NotifyIcon tray;
 StreamWriter csv;List<Tuple<Category,Metric>> csvFields;
 string csvPath="";
 ScrollViewer settings;
 Task<Map> job;
 public MainPanel(Hardware hardware){
 if(Program.test){prefs=Path.Combine(Program.folder,"teste.ini");File.Delete(prefs);}
 hw=hardware;ReadPrefs();
 Title="Pulso · Monitor de hardware";FontFamily=new FontFamily("Segoe UI");FontSize=14;
 TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
 UseLayoutRounding=true;Background=B(bg);Foreground=B(white);
 WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.CanResize;WindowStartupLocation=WindowStartupLocation.CenterScreen;
 MinWidth=925;MinHeight=560;Width=Math.Min(1050,SystemParameters.WorkArea.Width-24);Height=Math.Min(786,SystemParameters.WorkArea.Height-32);
 WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,CornerRadius=new CornerRadius(0),GlassFrameThickness=new Thickness(0),ResizeBorderThickness=new Thickness(5),UseAeroCaptionButtons=false});
 var root=GridOf(-1,1,373);
 root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(70)});root.RowDefinitions.Add(new RowDefinition());root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(54)});
 Content=Box(root,bg,0,0,"#313948");
 var title=Put(root,Box(TitleBar(),"#151B26",0),0,0);Grid.SetColumnSpan(title,3);title.BorderBrush=B(edge);title.BorderThickness=new Thickness(0,0,0,1);
 title.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2)Zoom();else if(e.LeftButton==MouseButtonState.Pressed)DragMove();};
 Put(root,new Border{Background=B(edge)},1,1);
 overlay=new Hud();
 settings=(ScrollViewer)Sidebar();Put(root,Box(settings,"#151B26",0),2,1);
 var main=Put(root,new DockPanel(),0,1);
 var heading=Gap(GridOf(-1,0,0),27,18,25,16);DockPanel.SetDock(heading,Dock.Top);main.Children.Add(heading);
 var name=Put(heading,new StackPanel());Put(name,T("Sensores",21,white,true));
 var clear=Put(heading,Btn("Limpar",()=>SelectItems(selected.ToArray(),false)),1);clear.VerticalAlignment=VerticalAlignment.Center;
 var reset=Put(heading,Gap(Btn("Padrão",()=>{batch=true;SelectItems(selected.ToArray(),false);batch=false;SelectItems(defaults,true);},white,"#252E3D",12,8),7),2);reset.VerticalAlignment=VerticalAlignment.Center;Tip(reset,"Voltar à seleção inicial.");
 scroll=Put(main,new ScrollViewer{Content=Gap(list,26,0,16,10),VerticalScrollBarVisibility=ScrollBarVisibility.Visible,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
 BuildCards();
 var footer=Put(root,Box(Footer(),"#151B26",0),0,2);Grid.SetColumnSpan(footer,3);footer.BorderBrush=B(edge);footer.BorderThickness=new Thickness(0,1,0,0);
 saveTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(400)};saveTimer.Tick+=(s,e)=>Save();
 noticeTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(6)};noticeTimer.Tick+=(s,e)=>{noticeTimer.Stop();Status();};
 timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(period)};timer.Tick+=(s,e)=>Poll();
 SourceInitialized+=(s,e)=>{
 handle=new WindowInteropHelper(this).Handle;HwndSource.FromHwnd(handle).AddHook(Hook);
 if(!TryKey(key))Notice("Atalho ocupado. Escolha outro em Atalho global.");
 };
 StateChanged+=(s,e)=>{if(WindowState==WindowState.Minimized&&tray!=null)Hide();};
 Loaded+=(s,e)=>{if(!Program.test)SetupTray();ListenForLaunch();Changed();Poll();timer.Start();
 if(!Program.test)Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(StartupNotice));
 #if DIAGNOSTIC
 if(Program.test)TestUI();
 #endif
 };
 Closing+=(s,e)=>{closing=true;if(activation!=null)activation.Dispose();timer.Stop();Save();StopCsv();if(registered)UnregisterHotKey(handle,1);overlay.Close();if(tray!=null){tray.Visible=false;tray.Dispose();}if(job!=null)try{job.Wait();}catch{}};
 }
 UIElement TitleBar(){
 var bar=Gap(GridOf(46,0,0,-1,0,35,39,39,39),26,0,14);
 var logo=new System.Windows.Shapes.Path{Stroke=B(ink),StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeThickness=2.8,Data=Geometry.Parse("M 1,13 L 6,13 10,3 15,22 19,10 22,13 26,13"),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
 var brand=Put(bar,Box(logo,mint,11));brand.Height=37;brand.Width=37;brand.HorizontalAlignment=HorizontalAlignment.Left;
 Put(bar,Gap(T("Pulso",25,white,true),3),1);
 var mark=Row();Put(mark,new System.Windows.Shapes.Ellipse{Width=7,Height=7,Fill=B(mint)});Put(mark,Gap(T("Ao vivo",12,mint,true),7));
 var tag=Put(bar,Gap(Box(mark,"#1B3536",12),16),2);tag.VerticalAlignment=VerticalAlignment.Center;tag.Padding=new Thickness(10,4,10,4);
 if(hw.pawn&&(!hw.admin||!hw.advanced)){
 tag.Visibility=Visibility.Collapsed;
 var retry=Put(bar,Gap(Btn(hw.admin?"Reconectar sensores":"Ativar sensores",RestartForSensors,yellow,"#392F23",11,7),16),2);
 retry.VerticalAlignment=VerticalAlignment.Center;
 Tip(retry,hw.admin?"Reabrir o Pulso e conectar o PawnIO novamente.":"Modo básico. Confirme a solicitação do Windows para liberar CPU e FPS.");
 }else if(hw.advanced)Tip(tag,"PawnIO conectado");
 var row=Row();toggleText=Put(row,T("Mostrar overlay",14,ink,true));topKey=T(key,12,ink,true);var shortcut=Put(row,Gap(Box(topKey,"#220D2026",5),12));shortcut.Padding=new Thickness(7,3,7,3);
 showButton=Put(bar,ButtonOf(row,Toggle,mint,16,9),4);showButton.VerticalAlignment=VerticalAlignment.Center;
 Put(bar,new Border{Background=B("#343B4A"),Height=27,Width=1},5);
 var mini=Put(bar,ButtonOf(G("\uE921",13),()=>WindowState=WindowState.Minimized),6);
 var zoom=Put(bar,ButtonOf(G("\uE922",13),Zoom),7);
 var exit=Put(bar,ButtonOf(G("\uE8BB",13),Close),8);
 foreach(var b in new[]{mini,zoom,exit})b.Height=35;Tip(mini,"Minimizar para a bandeja do Windows");Tip(zoom,"Maximizar ou restaurar");Tip(exit,"Encerrar o Pulso");return bar;
 }
 void Zoom(){WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
 UIElement Footer(){
 var f=Gap(GridOf(22,-1,0,0,0),25,0,23);Put(f,G("\uE73E",13,mint));
 status=Put(f,Gap(T("Lendo sensores…",12.5,muted),6),1);
 fileStatus=T("Gravar CSV",13,white,true);
 var rec=Row();Put(rec,Gap(G("\uE7C8",13,pink),0,0,8));Put(rec,fileStatus);
 csvButton=Put(f,ButtonOf(rec,Log,"#252E3D",13,8),2);csvButton.VerticalAlignment=VerticalAlignment.Center;Tip(csvButton,"Salvar as leituras selecionadas no início da gravação em um arquivo CSV.");
 var folder=Put(f,Gap(ButtonOf(G("\uE838",16),()=>OpenLogs(),"Transparent",10,9),6),3);folder.VerticalAlignment=VerticalAlignment.Center;Tip(folder,"Abrir pasta de registros");
 var help=Put(f,Gap(Btn("Ajuda",Help,mint),5),4);help.VerticalAlignment=VerticalAlignment.Center;return f;
 }
 void Help(){
 var box=new StackPanel{Margin=new Thickness(25)};
 var dlg=new Window{Title="Pulso · Como usar",FontFamily=FontFamily,Background=B(bg),Content=box,Owner=this,Width=530,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner};
 Put(box,T("Como usar o Pulso",21,white,true));
 string[] titles={"Escolha os indicadores","Leve o painel para o jogo","Leia os sensores avançados","Meça os quadros do jogo","Registre uma sessão"};
 string[] details={"Clique na categoria e marque os sensores. Passe o mouse sobre o título para ver o hardware e sobre a leitura para ver mínimo, média e máximo. As frequências da CPU são estimadas pelo Windows. Um traço indica falta de leitura.",
 "Use "+key+" para mostrar ou ocultar. O overlay deixa os cliques passarem. Ajuste escala, estilo e posição aqui no aplicativo. Prefira janela sem bordas. Minimizar mantém o Pulso perto do relógio.",
 "O PawnIO funciona em segundo plano. Confirme a permissão do Windows ao abrir o Pulso. Se preferir ativar depois, clique em Ativar sensores. Em Sensores avançados, use Todas as tensões para mostrar as leituras em volts.",
 "Abra Desempenho em jogos e selecione os indicadores. Como administrador, o Pulso usa o PresentMon para medir o aplicativo em foco. Volte ao jogo e aguarde alguns segundos.",
 "Gravar CSV salva os indicadores marcados no início da sessão. Use o ícone de pasta para localizar os arquivos. As preferências do painel ficam salvas neste PC."};
 for(int i=0;i<titles.Length;i++){Put(box,Gap(T(titles[i],14,mint,true),0,14,0,4));var text=Put(box,T(details[i],13.5,"#D3DDE9"));text.TextWrapping=TextWrapping.Wrap;}
 Put(box,Gap(Btn("Entendi",dlg.Close,ink,mint,10,10),0,20));dlg.ShowDialog();
 }
 void SetupTray(){
 tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Program.path),Text="Pulso · Monitor de hardware",Visible=true};
 var menu=new Forms.ContextMenuStrip();menu.Items.Add("Abrir painel",null,(s,e)=>Restore());menu.Items.Add("Mostrar / ocultar overlay",null,(s,e)=>Toggle());menu.Items.Add("Sair",null,(s,e)=>Close());tray.ContextMenuStrip=menu;
 tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Restore();};
 }
 void Restore(){
 if(closing)return;
 if(!IsVisible)Show();
 if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
 if(!IsActive){Activate();if(!IsActive){Topmost=true;Topmost=false;}}
 }
 IntPtr Hook(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool done){
 if(msg==0x312&&w.ToInt32()==1){done=true;Toggle();}
 if(msg==0x7e&&IsLoaded)Dispatcher.BeginInvoke(new Action(()=>{if(display>=Screens().Count)display=0;Changed();}));
 return IntPtr.Zero;
 }
 bool TryKey(string value){
 uint mods=0x4000;if(value.Contains("Ctrl"))mods|=2;if(value.Contains("Alt"))mods|=1;if(value.Contains("Shift"))mods|=4;
 var k=(Key)Enum.Parse(typeof(Key),value.Split(' ').Last());
 registered=RegisterHotKey(handle,1,mods,(uint)KeyInterop.VirtualKeyFromKey(k));return registered;}
 void ChooseKey(string value){
 if(registered)UnregisterHotKey(handle,1);
 if(TryKey(value)){key=value;Notice("Atalho global definido como "+value+".");}
 else{TryKey(key);Notice("Tecla ocupada. Tente outro atalho.");}
 Changed();
 }
 void ReadPrefs(){
 selected=new HashSet<string>(defaults);
 try{var lines=File.ReadAllLines(prefs);if(lines.Length<7)return;
 if(keys.Contains(lines[0]))key=lines[0];int n;
 if(int.TryParse(lines[1],out n)&&n>=0&&n<=3)corner=n;
 if(int.TryParse(lines[2],out n)&&n>=0&&n<Screens().Count)display=n;
 if(int.TryParse(lines[3],out n)&&n>=50&&n<=200)scale=n;
 if(int.TryParse(lines[4],out n)&&n>=0&&n<=100)alpha=n;
 if(int.TryParse(lines[5],out n)&&rates.Contains(n))period=n;
 compact=lines.Length<8||lines[7]!="detalhado";selected=new HashSet<string>(lines[6].Split('|').Where(t=>t.Length>0));}catch{}
 }
 void DeferSave(){if(saveTimer!=null){saveTimer.Stop();saveTimer.Start();}}
 void Save(){
 saveTimer.Stop();
 try{Directory.CreateDirectory(Path.GetDirectoryName(prefs));File.WriteAllLines(prefs,new[]{key,""+corner,""+display,""+scale,""+alpha,""+period,string.Join("|",selected),compact?"compacto":"detalhado"});}
 catch{Notice("Não foi possível salvar as preferências.");}}
 void Elevate(){try{Save();Process.Start(new ProcessStartInfo(Program.path,"--restart"){UseShellExecute=true,Verb="runas",WorkingDirectory=Program.folder});Close();}catch{Notice("O Pulso continua sem elevação.");}}
 void Open(string url){try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch{Notice("Não foi possível abrir "+url);}}
 string Logs{get{return Path.Combine(Path.GetDirectoryName(prefs),"Registros");}}
 void OpenLogs(){try{Directory.CreateDirectory(Logs);Open(Logs);}catch{Notice("Não foi possível abrir a pasta.");}}
 void Log(){
 if(csv!=null){StopCsv();Notice("Registro salvo. Use o ícone de pasta para abrir.");return;}
 csvFields=Active();if(csvFields.Count==0){Notice("Selecione algum indicador para gravar.");return;}
 try{
 Directory.CreateDirectory(Logs);csvPath=Path.Combine(Logs,"Pulso-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".csv");
 csv=new StreamWriter(csvPath,false,new System.Text.UTF8Encoding(true)){AutoFlush=true};
 csv.WriteLine("Horário;"+string.Join(";",csvFields.Select(p=>"\""+(p.Item2.component+" "+p.Item2.title+" ("+p.Item2.unit+")").Replace("\"","\"\"")+"\"")));
 fileStatus.Text="Parar gravação";fileStatus.Foreground=B(pink);Notice("Gravando "+csvFields.Count+" indicadores em CSV.");}
 catch{StopCsv();Notice("Falha ao abrir o registro.");}}
 void StopCsv(){if(csv!=null)try{csv.Dispose();}catch{}csv=null;fileStatus.Text="Gravar CSV";fileStatus.Foreground=B(white);}
 void Notice(string msg){if(status==null)return;status.Foreground=B(yellow);status.Text=msg;if(noticeTimer!=null){noticeTimer.Stop();noticeTimer.Start();}}
 void Status(){if(noticeTimer.IsEnabled)return;
 bool basic=hw.pawn&&!hw.admin;
 bool cpuOnline=last.ContainsKey("cTemp")||last.ContainsKey("cVolt");
 status.Foreground=B(registered&&!basic?muted:yellow);
 status.Text=!registered?"Atalho indisponível. Escolha outra tecla.":csv!=null?"Gravando em "+Path.GetFileName(csvPath):
 basic?"Modo básico · CPU avançada e FPS precisam de permissão":
 (hw.pawn?(cpuOnline?"PawnIO ativo  ·  ":"CPU sem leitura  ·  "):"")+"Atualizado às "+DateTime.Now.ToString("HH:mm:ss");}
 async void Poll(){
 if(working||closing)return;working=true;
 try{job=Task.Run(()=>hw.Sample());var result=await job;if(closing)return;last=result;CheckSensors();
 foreach(var c in categories){
 double v;
 if(last.TryGetValue(c.primary,out v)){
 var metric=c.metrics.FirstOrDefault(x=>x.id==c.primary);
 c.value.Text=metric==null?v.ToString("F0")+" °C":metric.Format(last);
 c.graph.Add(v);if(c.graph.Count>36)c.graph.RemoveAt(0);
 double high=new[]{"cpu","gpu","ram","diskI"}.Contains(c.primary)?100:Math.Max(1,c.graph.Max()*1.1);
 var chart=new PointCollection();for(int k=0;k<c.graph.Count;k++)chart.Add(new Point(1+80.0*k/Math.Max(1,c.graph.Count-1),27-25*Math.Min(1,c.graph[k]/high)));
 c.spark.Points=chart;
 }else c.value.Text="";
 foreach(var m in c.metrics){
 Track(m);
 string str=m.Format(last);if(numbers[m.id].Text!=str)numbers[m.id].Text=str;
 List<TextBlock> fields;if(live.TryGetValue(m.id,out fields))foreach(var field in fields)field.Text=str;
 }}
 bool wants=selected.Overlaps(new[]{"fps","low","frame"});
 frameStatus.Text=!wants||!hw.admin?"":!hw.frames.Running?"O PresentMon não iniciou. Verifique a pasta Motores.":last.ContainsKey("fps")?"Medindo "+hw.frames.target:"Aguardando quadros do aplicativo em foco…";
 if(csv!=null)try{csv.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+";"+string.Join(";",csvFields.Select(p=>last.ContainsKey(p.Item2.id)?last[p.Item2.id].ToString("0.######"):"")));}catch{StopCsv();Notice("Erro de gravação. O registro foi interrompido.");}
 Status();
 }catch(Exception e){Notice("Falha de leitura · "+e.GetBaseException().Message);}finally{working=false;}
 }
}
}
