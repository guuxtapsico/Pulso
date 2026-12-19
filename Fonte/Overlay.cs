using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;

namespace Pulso{
class Hud:Window {
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int i);
 [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr h,int i,int v);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 IntPtr handle;
 public Hud(){
 WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowActivated=false;ShowInTaskbar=false;
 AllowsTransparency=true;Topmost=true;Background=Brushes.Transparent;IsHitTestVisible=false;Focusable=false;WindowStartupLocation=WindowStartupLocation.Manual;
 Width=1;Height=1;
 SourceInitialized+=(s,e)=>{handle=new WindowInteropHelper(this).Handle;SetWindowLong(handle,-20,GetWindowLong(handle,-20)|0x20|0x80|0x80000|0x08000000);};
 }
 public void Place(Forms.Screen screen,int corner,int w,int h){
 var rect=screen.Bounds;
 SetWindowPos(handle,new IntPtr(-1),corner%2==0?rect.Left+16:rect.Right-w-16,corner<2?rect.Top+16:rect.Bottom-h-16,w,h,0x10);
 }
}
partial class MainPanel {
 int corner=0,display=0,scale=100,alpha=78,period=1000;
 List<Forms.Screen> Screens(){return Forms.Screen.AllScreens.OrderByDescending(s=>s.Primary).ThenBy(s=>s.DeviceName).ToList();}
 Hud overlay;
 bool visible,compact=true;
 Button compactBtn,detailBtn;
 Grid preview;
 StackPanel previewLines;
 TextBlock posText,monitorText,keyText;
 Dictionary<string,List<TextBlock>> live=new Dictionary<string,List<TextBlock>>();
 List<Button> cornerBtns=new List<Button>();
 List<Button> rateBtns=new List<Button>();
 List<int> rates=new List<int>{500,1000,2000};
 List<string> keys=new List<string>{"F6","F7","F8","F9","F10","F11","Ctrl + F8","Ctrl + F10","Alt + F8","Ctrl + Shift + O"};
 UIElement Sidebar(){
 var s=new StackPanel{Margin=new Thickness(24,22,24,18)};
 var headline=Put(s,GridOf(-1,0));Put(headline,T("Overlay",20,white,true));
 previewCount=Put(headline,T("",12.5,muted),1);
 preview=new Grid{Height=162,ClipToBounds=true};
 var backdrop=new LinearGradientBrush(B("#132C31").Color,B("#121724").Color,35);
 var screen=Put(s,Gap(Box(preview,"#101820",11,0,"#323F4F"),0,14,0,16));screen.Background=backdrop;
 var d=new GeometryDrawing(B("#364C5D"),null,new EllipseGeometry(new Point(1,1),1,1));
 var dots=new DrawingBrush(d){Viewport=new Rect(0,0,13,13),ViewportUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,13,13),ViewboxUnits=BrushMappingMode.Absolute,TileMode=TileMode.Tile};
 Put(preview,new Border{Background=dots,Opacity=.6,Margin=new Thickness(4)});
 previewLines=Put(preview,new StackPanel{Margin=new Thickness(10)});
 var style=Put(s,Gap(new UniformGrid{Columns=2},0,0,0,15));
 compactBtn=Put(style,Gap(Btn("Compacto",()=>{compact=true;Changed();},white,"#222E40",8,8),0,0,3));
 detailBtn=Put(style,Gap(Btn("Detalhado",()=>{compact=false;Changed();},white,"#222E40",8,8),3));
 var monitor=Put(s,GridOf(-1,0));Put(monitor,T("Monitor",13.5,white,true));monitorText=T("",13,muted);var chooser=Row();Put(chooser,monitorText);Put(chooser,Gap(G("\uE70D",11),10));
 var mb=Put(monitor,ButtonOf(chooser,()=>{},"#242D3D",12,8),1);mb.Click+=(o,e)=>Menu(mb,Screens().Select((v,i)=>ScreenName(i)).ToList(),i=>{display=i;Changed();});
 var position=Put(s,Gap(GridOf(-1,0),0,14,0,14));var pl=Put(position,new StackPanel{VerticalAlignment=VerticalAlignment.Center});Put(pl,T("Posição",13.5,white,true));posText=Put(pl,Gap(T("",12.5,muted),0,3));
 var controls=Put(position,new UniformGrid{Columns=2},1);
 string[] labels={"Superior esquerdo","Superior direito","Inferior esquerdo","Inferior direito"};
 for(int i=0;i<4;i++){int k=i;
 var mark=new Border{Height=12,Width=23,BorderBrush=B(dim),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(2)};
 mark.Child=new Border{Background=B(white),CornerRadius=new CornerRadius(1),Width=9,Height=4,HorizontalAlignment=k%2==0?HorizontalAlignment.Left:HorizontalAlignment.Right,VerticalAlignment=k<2?VerticalAlignment.Top:VerticalAlignment.Bottom,Margin=new Thickness(2,1,2,1)};
 var btn=Put(controls,Gap(ButtonOf(mark,()=>{corner=k;Changed();},"#232D3D",12,6),3,1,0,2));Tip(btn,labels[i]);cornerBtns.Add(btn);
 }
 Put(s,Rule());ControlSlider(s,"Escala do overlay",50,200,scale,5,x=>scale=x);
 ControlSlider(s,"Opacidade do fundo",0,100,alpha,1,x=>alpha=x);
 var interval=Put(s,Gap(GridOf(-1,0),0,13,0,14));Put(interval,T("Atualização",13.5,white,true));var intervalBtns=Put(interval,Row(),1);
 foreach(int x in rates){var b=Put(intervalBtns,Gap(Btn(x==500?"0,5 s":(x/1000)+" s",()=>{period=x;Changed();},white,"#232D3D",10,6),3));rateBtns.Add(b);}
 Put(s,Rule());var keyLine=Put(s,Gap(GridOf(-1,0),0,14));var l=Put(keyLine,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
 Put(l,T("Atalho global",13.5,white,true));var kr=Row();
 Put(kr,Gap(G("\uE765",16),0,0,9));keyText=Put(kr,T("",13.5,white,true));Put(kr,Gap(G("\uE70D",11),10));
 var kb=Put(keyLine,ButtonOf(kr,()=>{},"#242D3D",12,9),1);kb.Click+=(o,e)=>Menu(kb,keys,i=>ChooseKey(keys[i]));
 return new ScrollViewer{Content=s,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
 }
 void ControlSlider(StackPanel parent,string title,int min,int max,int value,int step,Action<int> update){
 var l=Put(parent,Gap(GridOf(-1,0),0,13,0,4));Put(l,T(title,13.5,white,true));var text=Put(l,T(value+"%",13,mint,true),1);
 var slider=Put(parent,new Slider{Minimum=min,Maximum=max,Value=value,IsSnapToTickEnabled=true,TickFrequency=step,SmallChange=step});
 slider.ValueChanged+=(s,e)=>{update((int)slider.Value);text.Text=(int)slider.Value+"%";RefreshOverlay();DeferSave();};
 }
 string ScreenName(int i){var screens=Screens();if(i>=screens.Count)return "Principal";var r=screens[i];return r.Primary?"Principal":"Tela "+(i+1);}
 void Menu(Button sender,List<string> choices,Action<int> set){
 var list=new StackPanel();var popup=new Popup{PlacementTarget=sender,Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true,VerticalOffset=3};
 for(int i=0;i<choices.Count;i++){int k=i;var b=Put(list,Btn(choices[k],()=>{popup.IsOpen=false;set(k);},white,"Transparent",14,8));b.HorizontalContentAlignment=HorizontalAlignment.Left;}
 popup.Child=Box(list,"#222A38",8,5,"#394659");popup.IsOpen=true;
 }
 int ColumnWidth(){return compact?248:300;}
 int RowHeight(){return compact?20:24;}
 string Caption(Metric metric){
 if(compact)return metric.shortName;
 switch(metric.id){
 case "cpu":case "gpu":case "ram":return "Uso";
 case "cTemp":case "temp":return "Temperatura";
 case "cVolt":case "volt":return "Tensão do núcleo";
 case "cPower":return "Potência do pacote";
 case "power":return "Potência agora";
 case "avgW":return "Potência média · 1 s";
 case "used":return "Em uso";
 case "mhz":return "Clock médio ≈";
 case "maxMhz":return "Maior clock ≈";
 case "mclock":return "Clock da VRAM";
 case "gclock":return "Clock gráfico";
 case "vram":return "VRAM em uso";
 case "vpercent":return "Ocupação da VRAM";
 case "vfree":return "VRAM livre";
 case "vtotal":return "VRAM total";
 default:return metric.title;
 }
 }
 FrameworkElement MakeHud(List<Tuple<Category,Metric>> items,int maxRows){
 var stack=Row();
 for(int i=0;i<items.Count;i+=maxRows){
 if(i>0)Put(stack,new Border{Width=1,Background=B("#595F7186"),Margin=new Thickness(13,3,14,3)});
 var column=Put(stack,new StackPanel{Width=ColumnWidth(),VerticalAlignment=VerticalAlignment.Top});
 foreach(var entry in items.Skip(i).Take(maxRows)){
 var metric=entry.Item2;
 var row=Put(column,GridOf(compact?49:58,-1,0));row.Height=RowHeight();
 var color=metric.component=="CPU"?mint:entry.Item1.color;
 Put(row,T(metric.component,compact?12.5:14,color,true));
 Put(row,T(Caption(metric),compact?13:15,"#DAE1EC"),1);
 var val=Put(row,Gap(T(metric.Format(last),compact?13.5:15,white,true),6),2);
 val.FontFamily=new FontFamily("Consolas");
 if(!live.ContainsKey(metric.id))live[metric.id]=new List<TextBlock>();
 live[metric.id].Add(val);
 }
 }
 var back=Box(stack,"Transparent",7);back.Padding=new Thickness(12,7,12,7);
 back.Background=new SolidColorBrush(Color.FromArgb((byte)(alpha*255/100),6,10,17));
 if(alpha<38)stack.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=3,ShadowDepth=1,Opacity=1,Color=Colors.Black};
 return back;
 }
 List<Tuple<Category,Metric>> Active(){
 return categories.SelectMany(c=>c.metrics.Where(x=>selected.Contains(x.id)).Select(x=>Tuple.Create(c,x))).OrderBy(p=>p.Item2.component=="CPU"?0:p.Item2.component=="GPU"?1:p.Item2.component=="RAM"?2:3).ToList();}
 void RefreshOverlay(){
 if(previewLines==null)return;
 var items=Active();live.Clear();previewLines.Children.Clear();
 previewCount.Text=items.Count+(items.Count==1?" indicador":" indicadores");
 previewLines.HorizontalAlignment=corner%2==0?HorizontalAlignment.Left:HorizontalAlignment.Right;
 previewLines.VerticalAlignment=corner<2?VerticalAlignment.Top:VerticalAlignment.Bottom;
 if(items.Count==0){
 visible=false;Put(previewLines,Gap(T("Marque um sensor para começar.",13,muted),7,7));}
 else{
 int count=items.Count>6?5:6;
 var sample=MakeHud(items.Take(count).ToList(),6);
 var fit=new Viewbox{Child=sample,Stretch=Stretch.Uniform,Width=Math.Min(297,(ColumnWidth()+24)*.84*scale/100.0),MaxHeight=items.Count>6?114:140,HorizontalAlignment=previewLines.HorizontalAlignment};
 Put(previewLines,fit);
 if(items.Count>6)Put(previewLines,Gap(T("+ "+(items.Count-count)+" linhas",12,muted),5,4));
 }
 if(!visible){if(overlay.IsVisible)overlay.Hide();}
 else{
 var screens=Screens();if(display>=screens.Count)display=0;var monitor=screens[display];var bounds=monitor.Bounds;
 double z=scale*.01;
 int rows=Math.Max(1,(int)((bounds.Height-42-14*z)/(RowHeight()*z)));
 int columns=(items.Count+rows-1)/rows;
 rows=(items.Count+columns-1)/columns;
 var hud=MakeHud(items,rows);
 int hudWidth=ColumnWidth()*columns+24+28*(columns-1);
 double factor=Math.Min(z,(bounds.Width-36)/hudWidth);
 int w=(int)Math.Ceiling(hudWidth*factor),h=(int)Math.Ceiling((RowHeight()*rows+14)*factor);
 overlay.Content=new Viewbox{Child=hud,Stretch=Stretch.Uniform};
 if(!overlay.IsVisible)overlay.Show();
 overlay.Place(monitor,corner,w,h);
 }
 showButton.Background=B(visible?"#28433F":mint);toggleText.Foreground=B(visible?mint:ink);toggleText.Text=visible?"Ocultar overlay":"Mostrar overlay";
 topKey.Foreground=toggleText.Foreground;
 }
 void Toggle(){if(!Active().Any()){Notice("Selecione ao menos um indicador.");return;}visible=!visible;RefreshOverlay();}
 void Changed(){
 if(batch)return;
 compactBtn.Background=B(compact?"#215046":"#242D3D");detailBtn.Background=B(!compact?"#215046":"#242D3D");
 ((TextBlock)compactBtn.Content).Foreground=B(compact?mint:muted);((TextBlock)detailBtn.Content).Foreground=B(!compact?mint:muted);
 foreach(var c in categories){
 int n=c.metrics.Count(m=>selected.Contains(m.id));((Border)c.badge.Parent).Visibility=n==0?Visibility.Hidden:Visibility.Visible;c.badge.Text=n.ToString();c.badge.Foreground=B(n>0?c.color:dim);}
 for(int k=0;k<4;k++){
 bool chosen=k==corner;cornerBtns[k].Background=B(chosen?"#215046":"#252E3D");
 var mark=(Border)cornerBtns[k].Content;mark.BorderBrush=B(chosen?mint:dim);((Border)mark.Child).Background=B(chosen?mint:muted);}
 posText.Text=new[]{"Superior esquerdo","Superior direito","Inferior esquerdo","Inferior direito"}[corner];
 for(int k=0;k<rates.Count;k++){bool chosen=rates[k]==period;rateBtns[k].Background=B(chosen?"#215046":"#252E3D");((TextBlock)rateBtns[k].Content).Foreground=B(chosen?mint:muted);}
 monitorText.Text=ScreenName(display);keyText.Text=topKey.Text=key;
 if(timer!=null)timer.Interval=TimeSpan.FromMilliseconds(period);
 RefreshOverlay();DeferSave();
 bool wants=selected.Overlaps(new[]{"fps","frame","low"});
 if(wants&&hw.admin&&!hw.frames.Running){try{hw.frames.Start();}catch(Exception ex){Notice(ex.Message);}}
 if(!wants&&hw.frames.Running)hw.frames.Dispose();
 }
}
}
