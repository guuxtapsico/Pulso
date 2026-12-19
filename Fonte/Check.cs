using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Threading.Tasks;
using System.IO;
using System.Linq;
using System.Diagnostics;

namespace Pulso{
partial class MainPanel{
 void Snapshot(FrameworkElement el,string name){
 el.UpdateLayout();var img=new RenderTargetBitmap((int)el.ActualWidth,(int)el.ActualHeight,96,96,PixelFormats.Pbgra32);img.Render(el);
 var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));using(var file=File.Create(Path.Combine(Program.folder,name+".png")))png.Save(file);}
 async void TestUI(){
 try{
 File.Delete(Path.Combine(Program.folder,"teste.ini"));
 var tests=new System.Collections.Generic.List<string>();
 tests.Add("Driver instalado "+Hardware.DriverInstalled()+" · solicitar permissão "+Program.NeedsPermission());
 Hide();
 using(var relaunch=Process.Start(new ProcessStartInfo(Program.path,"--test"){UseShellExecute=false,WorkingDirectory=Program.folder})){
 for(int i=0;i<50&&!IsVisible;i++)await Task.Delay(100);
 if(!IsVisible)throw new Exception("Reabertura da bandeja não restaurou o painel.");
 tests.Add("Segunda execução restaurou painel: "+IsVisible);
 }
 SelectItems(selected.ToArray(),false);SelectItems(defaults,true);corner=0;display=0;Changed();
 await Task.Delay(3300);Snapshot(this,"painel");
 Log();await Task.Delay(1150);StopCsv();Status();tests.Add("CSV "+File.ReadAllLines(csvPath).Length+" linhas "+File.ReadAllLines(csvPath)[0]);
 tests.Add("Leituras "+last.Count+" sensores "+ticks.Count+" atalho "+registered+" seleção "+Active().Count);
 tests.Add(string.Join("   ",last.Where(p=>selected.Contains(p.Key)).Select(p=>p.Key+"="+p.Value)));
 PostMessage(handle,0x0312,(IntPtr)1,IntPtr.Zero);await Task.Delay(370);
 tests.Add("Mostrou "+overlay.IsVisible+" clique atravessa "+(WindowFromPoint(new System.Drawing.Point(55,55))!=new WindowInteropHelper(overlay).Handle));
 Snapshot(overlay,"hud");
 scale=150;RefreshOverlay();await Task.Delay(280);tests.Add("Escala 150% "+overlay.ActualWidth+" x "+overlay.ActualHeight);Snapshot(overlay,"zoom");
 scale=50;RefreshOverlay();await Task.Delay(150);tests.Add("Escala 50% "+overlay.ActualWidth+" x "+overlay.ActualHeight);
 scale=200;RefreshOverlay();await Task.Delay(150);tests.Add("Escala 200% "+overlay.ActualWidth+" x "+overlay.ActualHeight);
 scale=100;compact=false;Changed();await Task.Delay(250);Snapshot(overlay,"detalhe");
 SelectItems(selected.ToArray(),false);SelectItems(new[]{"used","volt","temp","gpu","cpu"},true);
 if(!visible)Toggle();
 await Task.Delay(300);Snapshot(overlay,"captura");Snapshot(this,"painel-atual");
 if(!hw.pawn)InstallNotice(false);
 foreach(bool mode in new[]{true,false}){
 compact=mode;Changed();await Task.Delay(120);
 var labels=FindRows(overlay).ToArray();
 if(!labels.SequenceEqual(new[]{"CPU","GPU","GPU","GPU","RAM"}))throw new Exception("Rótulos inválidos: "+string.Join(" ",labels));
 tests.Add("Componentes "+(compact?"compacto":"detalhado")+" "+string.Join(" ",labels));
 if(mode)Snapshot(overlay,"compacto");
 }
 SelectItems(new[]{"cTemp","cVolt","freq0","power","avgW"},true);
 await Task.Delay(300);Snapshot(overlay,"comparativo");
 ((Button)((StackPanel)categories[0].body.Parent).Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 var fold=(Button)((Grid)categories[0].body.Children[3]).Children[0];
 fold.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(1100);
 Snapshot(this,"nucleos");
 ((Button)((StackPanel)categories[1].body.Parent).Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(1100);
 Snapshot(this,"grafica");
 var section=(Grid)categories[1].body.Children[6];((Button)section.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));tests.Add("Grupo VRAM "+selected.Contains("reserved"));
 display=Screens().Count-1;corner=3;SelectItems(ticks.Keys,true);await Task.Delay(250);
 tests.Add("Tela "+display+" posição "+overlay.Left+","+overlay.Top+" tamanho "+overlay.ActualWidth+"x"+overlay.ActualHeight);
 Snapshot(overlay,"todos");
 PostMessage(handle,0x0312,(IntPtr)1,IntPtr.Zero);await Task.Delay(280);tests.Add("Ocultou "+!overlay.IsVisible);
 Hide();PostMessage(handle,0x0312,(IntPtr)1,IntPtr.Zero);await Task.Delay(180);tests.Add("Painel oculto e overlay visível "+(!IsVisible&&overlay.IsVisible));Toggle();
 SelectItems(selected.ToArray(),false);SelectItems(new[]{"cpu","freq3","t3"},true);Save();selected.Clear();ReadPrefs();
 tests.Add("Preferências restauradas "+string.Join(",",selected)+" canto "+corner+" tela "+display);
 var frames=new Frames();
 typeof(Frames).GetField("focus",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(frames,(uint)65000);
 frames.Parse("Application,ProcessID,SwapChainAddress,Runtime,SyncInterval,PresentFlags,Dropped,TimeInSeconds,msInPresentAPI,msBetweenPresents");
 for(int i=0;i<100;i++)frames.Parse("Teste.exe,65000,0x1,DXGI,0,0,0,1.0,0.72,"+(i==0?"20.00":"10.00"));
 var stats=new System.Collections.Generic.Dictionary<string,double>();
 frames.Calculate(stats);tests.Add("Teste de cálculo "+string.Join(" ",stats.Select(t=>t.Key+"="+t.Value)));
 File.WriteAllLines(Path.Combine(Program.folder,"testes.txt"),tests);
 }catch(Exception e){File.WriteAllText(Path.Combine(Program.folder,"erro.txt"),e.ToString());Environment.ExitCode=1;}Close();}
 System.Collections.Generic.IEnumerable<string> FindRows(DependencyObject node){
 var grid=node as Grid;
 if(grid!=null&&grid.Children.Count==3&&grid.Children[0] is TextBlock)
 yield return ((TextBlock)grid.Children[0]).Text;
 for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
 foreach(var label in FindRows(VisualTreeHelper.GetChild(node,i)))yield return label;
 }
}
}
