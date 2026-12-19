using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Forms=System.Windows.Forms;

namespace Pulso {
class Category {
 public string name,code,color,primary;
 public List<Metric> metrics=new List<Metric>();
 public StackPanel body;
 public TextBlock value,badge,chevron;
 public Polyline spark;
 public List<double> graph=new List<double>();
}
partial class MainPanel:Window{
 const string bg="#10141D",panel="#191F2B",edge="#2A3241",mint="#5CE3BF",white="#F0F4FA",muted="#9BA9BC",dim="#8392AA",ink="#0B2020",blue="#70B1FF",purple="#BC9AFF",yellow="#F5C177",pink="#F48DAE";
 static Dictionary<string,SolidColorBrush> palette=new Dictionary<string,SolidColorBrush>();
 static SolidColorBrush B(string hex){
 SolidColorBrush v;if(!palette.TryGetValue(hex,out v)){v=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));v.Freeze();palette[hex]=v;}return v;}
 static Grid GridOf(params double[] sizes){var g=new Grid();foreach(double s in sizes)g.ColumnDefinitions.Add(new ColumnDefinition{Width=s<0?new GridLength(-s,GridUnitType.Star):s==0?GridLength.Auto:new GridLength(s)});return g;}
 static T Put<T>(Panel p,T child,int col=0,int row=0) where T:UIElement {p.Children.Add(child);if(col>0)Grid.SetColumn(child,col);if(row>0)Grid.SetRow(child,row);return child;}
 static TextBlock T(string str,double size=14,string color=white,bool bold=false){
 return new TextBlock{Text=str,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};}
 static TextBlock G(string icon,double size=16,string color=muted){var t=T(icon,size,color);t.FontFamily=new FontFamily("Segoe MDL2 Assets");t.HorizontalAlignment=HorizontalAlignment.Center;return t;}
 static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};}
 static Border Box(UIElement content,string color,int radius=9,double inset=0,string outline=null){
 return new Border{Child=content,Background=B(color),CornerRadius=new CornerRadius(radius),Padding=new Thickness(inset),BorderBrush=outline==null?null:B(outline),BorderThickness=new Thickness(outline==null?0:1)};}
 static Button ButtonOf(UIElement content,Action click,string fill="Transparent",double dx=0,double dy=0){
 var btn=new Button{Content=content,Padding=new Thickness(dx,dy,dx,dy),Background=B(fill),HorizontalContentAlignment=HorizontalAlignment.Center};
 btn.Click+=(s,e)=>click();return btn;}
 static Button Btn(string text,Action click,string color=muted,string fill="Transparent",double dx=10,double dy=6){return ButtonOf(T(text,13,color,true),click,fill,dx,dy);}
 static Border Rule(){return new Border{Background=B(edge),Height=1};}
 static T Gap<T>(T obj,double left=0,double top=0,double right=0,double bottom=0)where T:FrameworkElement{obj.Margin=new Thickness(left,top,right,bottom);return obj;}
 static UIElement TipText(string str){var t=T(str,13,white);t.TextWrapping=TextWrapping.Wrap;t.MaxWidth=345;return t;}
 static void Tip(FrameworkElement el,string tip){el.ToolTip=TipText(tip);ToolTipService.SetInitialShowDelay(el,340);ToolTipService.SetShowDuration(el,20000);}
 public List<Category> categories=new List<Category>();
 Dictionary<string,CheckBox> ticks=new Dictionary<string,CheckBox>();
 Dictionary<string,TextBlock> numbers=new Dictionary<string,TextBlock>();
 Dictionary<string,double> lowest=new Dictionary<string,double>(),highest=new Dictionary<string,double>(),mean=new Dictionary<string,double>();
 Dictionary<string,int> samples=new Dictionary<string,int>();
 void Track(Metric m){
 double n;if(!last.TryGetValue(m.id,out n))return;
 string key=m.id;
 if(!samples.ContainsKey(key)){lowest[key]=highest[key]=mean[key]=n;samples[key]=1;return;}
 lowest[key]=Math.Min(lowest[key],n);highest[key]=Math.Max(highest[key],n);
 mean[key]+=(n-mean[key])/++samples[key];
 }
 StackPanel list=new StackPanel();
 ScrollViewer scroll;
 TextBlock status,previewCount,toggleText,topKey,frameStatus,fileStatus;
 Button showButton,csvButton;
 bool batch;
 Category Cat(string name,string shortCode,string desc,string color,string glyph,string primary,bool opened=false){
 var c=new Category{name=name,code=shortCode,color=color,primary=primary};categories.Add(c);
 var layout=new StackPanel();
 var head=GridOf(52,-1,84,86,29,28);head.Height=59;
 var tile=Put(head,Box(G(glyph,21,color),"#19"+color.Substring(1),10));tile.Width=35;tile.Height=35;tile.HorizontalAlignment=HorizontalAlignment.Left;
 var descBox=Put(head,new StackPanel{VerticalAlignment=VerticalAlignment.Center},1);
 Put(descBox,T(name,15,white,true));Tip(head,desc);
 c.spark=Put(head,new Polyline{Width=82,Height=29,VerticalAlignment=VerticalAlignment.Center,Stroke=B(color),StrokeThickness=1.7,StrokeLineJoin=PenLineJoin,SnapsToDevicePixels=false},2);
 c.value=Put(head,Gap(T("",14,color,true),0,0,9),3);c.value.HorizontalAlignment=HorizontalAlignment.Right;
 c.badge=T("",11.5,muted,true);c.badge.HorizontalAlignment=HorizontalAlignment.Center;
 var badge=Put(head,Box(c.badge,"#283142",6),4);badge.Height=23;badge.Width=25;Tip(badge,"Quantidade de indicadores selecionados nesta categoria.");
 var arrow=c.chevron=Put(head,G(opened?"\uE70E":"\uE70D",12),5);arrow.HorizontalAlignment=HorizontalAlignment.Right;
 c.body=new StackPanel{Visibility=opened?Visibility.Visible:Visibility.Collapsed,Margin=new Thickness(14,0,14,13)};
 var header=Put(layout,ButtonOf(head,()=>{bool expand=c.body.Visibility!=Visibility.Visible;
 if(expand)foreach(var other in categories.Where(x=>x!=c)){other.body.Visibility=Visibility.Collapsed;other.chevron.Text="\uE70D";}
 c.body.Visibility=expand?Visibility.Visible:Visibility.Collapsed;arrow.Text=expand?"\uE70E":"\uE70D";if(expand)Dispatcher.BeginInvoke(new Action(()=>{list.UpdateLayout();scroll.ScrollToVerticalOffset(layout.TranslatePoint(new Point(0,0),list).Y-1);}));},"Transparent",16,0));header.HorizontalContentAlignment=HorizontalAlignment.Stretch;
 Put(layout,c.body);Put(c.body,Gap(Rule(),2,0,2,8));
 Put(list,Gap(Box(layout,panel,10,0,edge),0,0,0,8));return c;
 }
 static readonly PenLineJoin PenLineJoin=System.Windows.Media.PenLineJoin.Round;
 UniformGrid Pairs(StackPanel body){return Put(body,new UniformGrid{Columns=2});}
 UniformGrid Section(Category c,string label){
 int index=c.metrics.Count;
 UniformGrid grid=null;
 Func<IEnumerable<string>> ids=()=>c.metrics.Skip(index).Take(grid.Children.Count).Select(m=>m.id);
 var fold=Fold(c,label,()=>SelectItems(ids(),true),()=>SelectItems(ids(),false));
 grid=Pairs(fold);return grid;
 }
 void Add(Category c,Panel grid,string id,string title,string label,string unit,int precision=0,string hint="",string component=null){
 var m=new Metric(id,title,label,unit,precision,hint){component=component??c.code};c.metrics.Add(m);
 var content=GridOf(-1,0);
 var caption=Put(content,T(title,13.5,"#DCE3EE"));
 var val=Put(content,Gap(T("—",13,c.color,true),5),1);numbers[id]=val;
 var check=new CheckBox{Content=content,IsChecked=selected.Contains(id),Foreground=B(c.color),MinHeight=34,Margin=new Thickness(0,0,5,0)};
 ticks[id]=check;
 string description=hint==""?title+(unit==""?"":" em "+unit)+".":hint;
 Tip(check,description);
 check.ToolTipOpening+=(s,e)=>{
 string detail=samples.ContainsKey(id)?"Nesta sessão\nMín. "+m.Format(lowest)+"  ·  Média "+m.Format(mean)+"  ·  Máx. "+m.Format(highest):"Sem leitura. Verifique o suporte do sensor ou as permissões.";
 ((TextBlock)check.ToolTip).Text=description+"\n\n"+detail;};
 check.Click+=(s,e)=>{if(check.IsChecked==true)selected.Add(id);else selected.Remove(id);Changed();};
 Put(grid,check);
 }
 StackPanel Fold(Category c,string label,Action all,Action clear){
 var h=GridOf(-1,0,0);var inner=new StackPanel{Visibility=Visibility.Collapsed};
 var line=Row();var a=Put(line,Gap(G("\uE76C",11,muted),2,0,10));Put(line,T(label,13,white,true));
 var btn=Put(h,ButtonOf(line,()=>{bool expand=inner.Visibility!=Visibility.Visible;inner.Visibility=expand?Visibility.Visible:Visibility.Collapsed;a.Text=expand?"\uE70D":"\uE76C";},"Transparent",6,7));btn.HorizontalContentAlignment=HorizontalAlignment.Left;
 Put(h,Btn("Todos",all,c.color),1);Put(h,Btn("Limpar",clear),2);
 Put(c.body,Gap(Rule(),2,6,2,3));Put(c.body,h);Put(c.body,inner);return inner;
 }
 void SelectItems(IEnumerable<string> ids,bool on){
 foreach(var id in ids){if(on)selected.Add(id);else selected.Remove(id);if(ticks.ContainsKey(id))ticks[id].IsChecked=on;}Changed();}
 void BuildCores(Category c,bool threads){
 int n=threads?hw.threads:hw.cores.Count;
 var loads=Enumerable.Range(0,n).Select(i=>(threads?"t":"load")+i).ToArray();
 var freqs=Enumerable.Range(0,n).Select(i=>(threads?"f":"freq")+i).ToArray();
 var keys=loads.Concat(freqs);
 var body=Fold(c,(threads?"Threads lógicas":"Núcleos físicos")+"  ·  "+n,()=>SelectItems(keys,true),()=>SelectItems(keys,false));
 var bar=GridOf(-1,-1);Put(bar,Btn("Alternar uso",()=>SelectItems(loads,!loads.All(selected.Contains)),c.color,"#232C3A"));Put(bar,Gap(Btn("Alternar frequências",()=>SelectItems(freqs,!freqs.All(selected.Contains)),c.color,"#232C3A"),6),1);
 Put(body,Gap(bar,4,5,7,6));var p=Pairs(body);
 for(int i=0;i<n;i++){
 string name=(threads?"Thread ":"Núcleo ")+(i+1).ToString("00");
 string tag=(threads?"T":"N")+(i+1).ToString("00");
 string detail=threads?"Processador lógico "+i+" do Windows.":"Média das threads "+string.Join(" e ",hw.cores[i].Select(v=>(v+1).ToString()))+".";
 Add(c,p,loads[i],name+" · uso",tag+" uso","%",1,detail);
 Add(c,p,freqs[i],name+" · MHz ≈",tag+" clock ≈","MHz",0,"Frequência estimada pelo Windows. "+detail);
 }}
 void Hint(StackPanel body,string msg,string action,Action command){
 var box=GridOf(-1,0);var t=Put(box,T(msg,12.5,muted));t.TextWrapping=TextWrapping.Wrap;
 if(command!=null)Put(box,Gap(Btn(action,command,mint,"#253443",9,6),8),1);
 Put(body,Gap(Box(box,"#131A26",7,10),3,6,3,4));}
 void BuildCards(){
 var c=Cat("Processador","CPU",hw.cpu,mint,"\uE950","cpu",false);
 var p=Pairs(c.body);
 Add(c,p,"cpu","Uso total","Uso","%",1,"Tempo ocupado de todos os processadores lógicos.");
 Add(c,p,"mhz","Frequência média ≈","Clock ≈","MHz",0,"Média estimada a partir do desempenho relativo de cada thread e da frequência nominal.");
 Add(c,p,"maxMhz","Maior frequência ≈","Pico ≈","MHz",0,"Maior frequência estimada entre os núcleos nesta leitura.");
 Add(c,p,"queue","Fila de execução","Fila","",0,"Threads aguardando tempo de processador.");
 BuildCores(c,false);BuildCores(c,true);
 string[] adv={"cTemp","cVolt","cPower","soc"};
 var ad=Fold(c,"Temperatura e energia",()=>SelectItems(adv,true),()=>SelectItems(adv,false));p=Pairs(ad);
 Add(c,p,"cTemp","Temperatura","Temp.","°C",1);
 Add(c,p,"cVolt","Tensão do núcleo","Tensão","V",3,"Leitura de tensão do processador, quando disponível pelo sensor SVI.");
 Add(c,p,"cPower","Potência do pacote","Pacote","W",1);Add(c,p,"soc","Tensão do SoC","SoC","V",3);
 AdvancedTip(ad);
 c=Cat("Placa de vídeo","GPU",hw.gpu,blue,"\uE7F4","gpu");p=Pairs(c.body);
 Add(c,p,"gpu","Uso da GPU","Uso","%",0,"Utilização da GPU medida pelo driver NVIDIA (NVML).");Add(c,p,"temp","Temperatura","Temp.","°C",2,"Temperatura da GPU lida pelo driver NVIDIA (NVML).");
 Add(c,p,"gclock","Clock gráfico","Clock","MHz");Add(c,p,"mclock","Clock da memória","Clock VRAM","MHz");
 Add(c,p,"volt","Tensão do núcleo","Tensão","V",6,"Tensão do núcleo gráfico informada pelo driver da NVIDIA.");
 Add(c,p,"power","Potência agora","Potência","W",2,"Potência instantânea da placa de vídeo informada pela NVIDIA.");
 p=Section(c,"Energia e ventilação");
 Add(c,p,"avgW","Potência média · 1 s","Média 1 s","W",2,"Potência média no intervalo de um segundo informada pela NVIDIA.");
 Add(c,p,"limitW","Limite de potência","Limite","W",1);Add(c,p,"fan","Ventoinha","Vent.","%");
 Add(c,p,"rpm","Rotação","Rotação","RPM",0,"Algumas placas informam apenas a porcentagem da ventoinha.");Add(c,p,"state","Estado P","P-state","",0,"Estado de desempenho da NVIDIA. P0 é o de maior desempenho.");
 p=Section(c,"Memória de vídeo");
 Add(c,p,"vram","VRAM usada","VRAM","GiB",2);Add(c,p,"vpercent","Ocupação da VRAM","VRAM","%",1);
 Add(c,p,"vfree","VRAM livre","VRAM livre","GiB",2);Add(c,p,"vtotal","VRAM total","VRAM total","GiB",1);
 Add(c,p,"reserved","VRAM reservada","Reservada","MiB",0,"Espaço reservado para o driver e o firmware da placa.");
 Add(c,p,"memLoad","Atividade da memória","Ativ. mem.","%");
 p=Section(c,"Vídeo e PCIe");
 Add(c,p,"enc","Codificador","Encoder","%");Add(c,p,"dec","Decodificador","Decoder","%");
 Add(c,p,"pcie","Pistas PCIe","PCIe","×");Add(c,p,"gen","Geração PCIe","Geração","");
 Add(c,p,"grx","Recepção PCIe","PCIe RX","MiB/s",1);Add(c,p,"gtx","Envio PCIe","PCIe TX","MiB/s",1);
 c=Cat("Memória RAM","RAM",hw.ram,purple,"\uE964","ram");p=Pairs(c.body);
 Add(c,p,"ram","Uso da RAM","Uso","%",1);Add(c,p,"used","Em uso","Usada","GiB",2,"Memória física total menos a disponível, segundo o Windows.");
 Add(c,p,"free","Disponível","Livre","GiB",2);Add(c,p,"total","Total utilizável","Total","GiB",2);
 p=Section(c,"Velocidade e alocação");
 Add(c,p,"ramSpeed","Taxa configurada","Taxa","MT/s");Add(c,p,"cache","Cache do sistema","Cache","GiB",2);
 Add(c,p,"commit","Comprometida","Comprom.","GiB",2);Add(c,p,"limit","Limite de alocação","Limite","GiB",2);
 Add(c,p,"page","Paginação","Páginas","pág/s",0,"Páginas lidas ou gravadas em disco por segundo.");
 c=Cat("Jogos e FPS","FPS","FPS, tempo de quadro e 1% low",yellow,"\uE7FC","fps");p=Pairs(c.body);
 Add(c,p,"fps","Quadros por segundo","Média","FPS",1);Add(c,p,"frame","Tempo de quadro","Quadro","ms",2,"Intervalo médio entre apresentações nos últimos 1,6 segundos.");
 Add(c,p,"low","1% low","1% low","FPS",0,"Inverso da duração média do 1% de quadros mais lentos em até 10 segundos. Requer ao menos 100 quadros.");
 frameStatus=Put(c.body,Gap(T("",12.5,yellow),7,4,0,5));frameStatus.TextWrapping=TextWrapping.Wrap;
 if(!hw.admin)Hint(c.body,"O FPS requer permissão de administrador.","Reabrir como admin",Elevate);
 else Hint(c.body,"Marque um indicador e volte ao jogo.","",null);
 c=Cat("Armazenamento","DISCO","Discos físicos  ·  "+string.Join("   ",hw.drives),"#70D6F8","\uEDA2","diskI");p=Pairs(c.body);
 Add(c,p,"diskI","Atividade","Ativ.","%",1);Add(c,p,"diskR","Leitura","Leitura","MiB/s",1);Add(c,p,"diskW","Gravação","Grav.","MiB/s",1);
 foreach(var d in hw.drives){
 p=Section(c,"Unidade "+d);
 Add(c,p,d+"I",d+"  Atividade",d+" ativ.","%");Add(c,p,d+"free",d+"  Espaço livre",d+" livre","GiB",1);
 Add(c,p,d+"R",d+"  Leitura",d+" ler","MiB/s",1);Add(c,p,d+"W",d+"  Gravação",d+" grav.","MiB/s",1);
 Add(c,p,d+"used",d+"  Ocupação",d+" ocup.","%");}
 c=Cat("Rede","REDE","Tráfego das interfaces ativas",pink,"\uE701","rx");p=Pairs(c.body);
 Add(c,p,"rx","Download","Baixar","Mb/s",2);Add(c,p,"tx","Upload","Enviar","Mb/s",2);
 Add(c,p,"rxB","Download","Baixar","MB/s",2);Add(c,p,"txB","Upload","Enviar","MB/s",2);
 c=Cat("Sistema","SIST","Windows  ·  processos e tempo de atividade","#8FA7FF","\uE770","procs");p=Pairs(c.body);
 Add(c,p,"up","Tempo ligado","Ligado","h",2);Add(c,p,"procs","Processos","Processos","");
 Add(c,p,"threads","Threads","Threads","");Add(c,p,"handles","Handles","Handles","",0,"Referências a objetos do sistema abertas pelos programas.");
 c=Cat("Sensores avançados","AUX",hw.board+"  ·  CPU e placa-mãe","#E5A175","\uE9D9","cTemp");
 AdvancedTip(c.body);
 if(hw.advanced){
 var row=Put(c.body,Gap(GridOf(-1,0),3,5,3,6));
 Put(row,Btn("Todas as tensões",()=>SelectVoltages(true),mint,"#213C38",12,7));
 Put(row,Btn("Limpar tensões",()=>SelectVoltages(false)),1);
 }
 p=Pairs(c.body);foreach(var x in hw.extras)Add(c,p,x.id,x.title,x.shortName,x.unit,x.decimals,x.hint,x.component);
 }
 void SelectVoltages(bool enable){
 var ids=categories.SelectMany(c=>c.metrics).Where(m=>m.unit=="V"&&(!enable||last.ContainsKey(m.id))).Select(m=>m.id).ToArray();
 if(ids.Length==0){Notice("Aguardando a primeira leitura de tensão.");return;}
 SelectItems(ids,enable);
 }
 void AdvancedTip(StackPanel body){
 if(!hw.pawn)Hint(body,"Sensores internos da CPU","Instalar PawnIO",()=>InstallNotice(false));
 else if(!hw.admin)Hint(body,"PawnIO instalado","Ativar sensores",Elevate);
 else if(!hw.advanced)Hint(body,"Falha na conexão. "+hw.advError,"Tentar de novo",RestartForSensors);
 }
}
}
