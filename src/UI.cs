using System;
using System.Linq;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Shapes;
using System.Collections.Generic;
using System.Windows.Shell;
using System.Windows.Threading;
using System.Threading;

using Path=System.IO.Path;
using Color=System.Windows.Media.Color;
using Point=System.Windows.Point;
using Brushes=System.Windows.Media.Brushes;
using Brush=System.Windows.Media.Brush;
using Image=System.Windows.Controls.Image;
using FontFamily=System.Windows.Media.FontFamily;

namespace QingZhou
{
    internal partial class Desk:Window
    {
        const string Ink="#192B47",Dim="#61748E",Muted="#6A7D95",Line="#E4EAF3",Blue="#2465EB",Pale="#EAF2FF",Bg="#F4F7FC",White="#FFFFFF",Teal="#009D88",Violet="#7759DC",Amber="#B9650A",Red="#CC4649";
        static readonly Dictionary<string,Brush> brushes=new Dictionary<string,Brush>();
        static Brush B(string hex){
            Brush b;
            if(!brushes.TryGetValue(hex,out b)){ b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze();brushes.Add(hex,b);}
            return b;
        }
        static BitmapImage Art(string file){
            var im=new BitmapImage();im.BeginInit();im.CacheOption=BitmapCacheOption.OnLoad;
            im.StreamSource=typeof(Desk).Assembly.GetManifestResourceStream(file);
            im.EndInit();im.Freeze();return im;
        }
        static readonly BitmapImage logo=Art("logo.png"),sea=Art("sea.png");
        static readonly ControlTemplate buttonTemplate=(ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
  <Border Name='shell' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8'>
    <Grid><ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/>
      <Border Name='hover' Background='#152A63DA' CornerRadius='8' Opacity='0'/></Grid>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='hover' Property='Opacity' Value='1'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='hover' Property='Background' Value='#382151AF'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter TargetName='shell' Property='Opacity' Value='0.48'/></Trigger>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='shell' Property='BorderBrush' Value='#427CF3'/><Setter TargetName='shell' Property='BorderThickness' Value='1'/></Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>");
        static T Add<T>(Panel p,T el,int col=0,int row=0) where T:UIElement{Grid.SetColumn(el,col);Grid.SetRow(el,row);p.Children.Add(el);return el;}
        static Grid GridOf(params double[] widths){
            var g=new Grid();
            foreach(var v in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=v==0?GridLength.Auto:v<0?new GridLength(-v,GridUnitType.Star):new GridLength(v)});
            return g;
        }
        static void Heights(Grid g,params double[] heights){
            foreach(var v in heights)g.RowDefinitions.Add(new RowDefinition{Height=v==0?GridLength.Auto:v<0?new GridLength(-v,GridUnitType.Star):new GridLength(v)});
        }
        static T Pad<T>(T el,double x=0,double y=0,double r=0,double bottom=0)where T:FrameworkElement{el.Margin=new Thickness(x,y,r,bottom);return el;}
        static StackPanel Stack(bool across=false){return new StackPanel{Orientation=across?Orientation.Horizontal:Orientation.Vertical,VerticalAlignment=VerticalAlignment.Center};}
        static TextBlock Txt(string s,double size=14,string c=Ink,bool bold=false){
            return new TextBlock{Text=s,Foreground=B(c),FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        }
        static TextBlock Wrap(string s,double size=14,string c=Dim){
            var t=Txt(s,size,c);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=size*1.65;return t;
        }
        static Border Card(UIElement child,double padding=20,string bg=White,double radius=14,string stroke=Line){
            return new Border{Background=B(bg),CornerRadius=new CornerRadius(radius),Padding=new Thickness(padding),Child=child,BorderBrush=stroke==null?null:B(stroke),BorderThickness=new Thickness(stroke==null?0:1)};
        }
        static Border Rule(){return new Border{Height=1,Background=B(Line)};}
        static ScrollViewer Scroll(UIElement body){
            return new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false,PanningMode=PanningMode.VerticalOnly};
        }
        static TextBlock Glyph(string code,double size=18,string c=Blue){
            var t=Txt(code,size,c);t.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");t.TextTrimming=TextTrimming.None;t.HorizontalAlignment=HorizontalAlignment.Center;return t;
        }
        static Border Chip(string icon,string color=Blue,string bg=Pale,double size=40){
            var b=Card(Glyph(icon,size*0.49,color),0,bg,10,null);b.Width=b.Height=size;b.VerticalAlignment=VerticalAlignment.Center;return b;
        }
        static Button ButtonOf(UIElement child,Action click,string bg="Transparent",double h=36,double pad=12,string border=null){
            var b=new Button{Content=child,Template=buttonTemplate,Height=h,Cursor=Cursors.Hand,Background=B(bg),BorderBrush=border==null?null:B(border),
                BorderThickness=new Thickness(border==null?0:1),HorizontalContentAlignment=HorizontalAlignment.Center,Padding=new Thickness(pad,0,pad,0),VerticalAlignment=VerticalAlignment.Center};
            b.Click+=(s,e)=>{e.Handled=true;Try(click);};return b;
        }
        static Button Btn(string title,Action click,bool primary=false,string icon=null,double h=36){
            var p=Stack(true);string fg=primary?White:Ink;
            if(icon!=null)Add(p,Pad(Glyph(icon,15,fg),0,0,8));
            Add(p,Txt(title,13.5,fg,true));
            return ButtonOf(p,click,primary?Blue:White,h,15,primary?null:"#DAE2EE");
        }
        static Button Link(string title,Action click,string c=Blue,string icon=null){
            var p=Stack(true);Add(p,Txt(title,13,c,true));
            if(icon!=null)Add(p,Pad(Glyph(icon,12,c),7));
            return ButtonOf(p,click,"Transparent",31,7);
        }
        static string Size(long v){
            string[] units={"B","KB","MB","GB","TB","PB"};double n=v;int i=0;
            while(n>=1024 && i<units.Length-1){n/=1024;i++;}
            return n.ToString(i==0?"0":(n>=100?"0.#":"0.##"))+" "+units[i];
        }
        static string Percent(double n){return n<0?"—":n.ToString("0")+"%";}
        static void Try(Action a){
            try{a();}catch(Exception ex){MessageBox.Show("操作未完成。\n"+ex.Message,"青舟清理",MessageBoxButton.OK,MessageBoxImage.Warning);}
        }
        static readonly string[] titles={"电脑概览","垃圾清理","应用专清","磁盘分析","大文件管理","软件卸载","卸载残留","操作记录","清理设置","重复文件"};
        static readonly string[] icons={"\uE80F","\uEA99","\uECA5","\uEDA2","\uE8B7","\uE71D","\uE74D","\uE81C","\uE713","\uE8C8"};
        int page;
        StackPanel nav;
        Grid work;
        ScrollViewer body;
        ContentControl foot=new ContentControl(),bar=new ContentControl(),caption=new ContentControl();
        readonly SystemStats stats=new SystemStats();
        Action update;
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
        readonly List<double> cpuData=new List<double>(),ramData=new List<double>();
        CancellationTokenSource job;
        bool writing;
        int jobPage;
        bool busy {get{return job!=null;}}
        readonly Dictionary<int,Result> results=new Dictionary<int,Result>();
        public Desk(){
            Title="青舟清理 2";Icon=logo;Background=B(Bg);FontFamily=new FontFamily("Microsoft YaHei UI, Microsoft YaHei");FontSize=14;
            Language=System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN");
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);UseLayoutRounding=true;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            Width=Math.Min(1170,SystemParameters.WorkArea.Width-24);Height=Math.Min(822,SystemParameters.WorkArea.Height-24);
            MinWidth=Math.Min(960,SystemParameters.WorkArea.Width-16);MinHeight=Math.Min(610,SystemParameters.WorkArea.Height-16);
            WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=41,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),UseAeroCaptionButtons=false,CornerRadius=new CornerRadius(0)});
            var frame=new Border{BorderBrush=B("#CDD8E9"),BorderThickness=new Thickness(1)};Content=frame;
            var grid=GridOf(202,-1);frame.Child=grid;
            StateChanged+=(s,e)=>frame.Padding=new Thickness(WindowState==WindowState.Maximized?7:0);
            var side=GridOf(-1);Heights(side,76,-1,0);
            Add(grid,new Border{Background=B(White),Child=side,BorderBrush=B(Line),BorderThickness=new Thickness(0,0,1,0)});
            var brand=Add(side,Pad(Stack(true),24,1));
            Add(brand,new Image{Source=logo,Width=37,Height=37});
            Add(brand,Pad(Txt("青舟清理",19,Ink,true),9));
            Add(brand,Pad(Card(Txt("2",12,Blue,true),5,Pale,6,null),6));
            nav=Stack();nav.VerticalAlignment=VerticalAlignment.Top;
            var sc=Add(side,Scroll(nav),0,1);WindowChrome.SetIsHitTestVisibleInChrome(sc,true);
            var bottom=Add(side,Pad(Stack(),15,8,15,18),0,2);
            Add(bottom,Pad(Rule(),8,0,8,12));Add(bottom,foot);
            work=Add(grid,GridOf(-1),1); Heights(work,42,0,0,-1,0);
            var header=Add(work,GridOf(-1,0));
            var ctl=Add(header,Pad(Stack(true),0,1,6),1);WindowChrome.SetIsHitTestVisibleInChrome(ctl,true);
            Action<string,string,Action> sys=(symbol,label,click)=>{
                var b=Add(ctl,ButtonOf(Glyph(symbol,13,Dim),click,"Transparent",32,15));
                b.ToolTip=label;};
            sys("\uE921","最小化",()=>WindowState=WindowState.Minimized);
            sys("\uE922","最大化 / 还原",()=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized);
            sys("\uE8BB","关闭",Close);
            Add(work,Pad(caption,26,0,26,14),0,1);Add(work,Pad(bar,30,0,30),0,2);
            body=Add(work,Scroll(null),0,3);
            Add(work,Pad(tray,26,0,26,12),0,4);
            stats.Sample();timer.Tick+=(s,e)=>Tick();timer.Start();
            Closing+=(s,e)=>{if(writing){e.Cancel=true;MessageBox.Show(this,"请等本次文件操作结束后再退出。","青舟清理");}else if(job!=null)job.Cancel();};
            Closed+=(s,e)=>timer.Stop();
            Navigate(0);
        }
        void Tick(){
            stats.Sample();
            if(stats.Cpu>=0)cpuData.Add(stats.Cpu);ramData.Add(stats.Ram);
            if(cpuData.Count>30)cpuData.RemoveAt(0);if(ramData.Count>30)ramData.RemoveAt(0);
            if(update!=null)update();
        }
        void Navigation(){
            nav.Children.Clear();var tail=Stack();foot.Content=tail;
            foreach(int i in new[]{0,1,2,3,4,9,5,6,7,8}){
                if(i==1 || i==3 || i==5) Add(nav,Pad(Txt(i==1?"清理工具":i==3?"空间管理":"软件管理",12,Muted,true),29,13,0,5));
                int n=i;bool current=i==page;
                var row=Stack(true);var fg=current?Blue:"#455975";
                var glyph=Add(row,Glyph(icons[i],18,fg));glyph.Width=24;
                Add(row,Pad(Txt(titles[i],14.5,fg,current),12));
                var button=Add(i==7||i==8?tail:nav,ButtonOf(row,()=>Navigate(n),current?Pale:"Transparent",39,12));
                button.HorizontalContentAlignment=HorizontalAlignment.Left;
                Pad(button,i==7||i==8?0:15,1,i==7||i==8?0:15,1);
            }
        }
        void Navigate(int index){
            page=index; Navigation();Render();
            if(page==5 && !results.ContainsKey(5)&& !busy)StartScan();
        }
        void Render(){
            update=null;tray.Content=null;refreshList=null;
            var line=GridOf(-1,0);caption.Content=line;
            Add(line,Txt(titles[page],25,Ink,true));
            var right=Add(line,Stack(true),1);
            if(page==0){
                Add(right,new Ellipse{Fill=B(Teal),Width=7,Height=7});
                Add(right,Pad(Txt("实时监测中",13,Dim),8));
            }else if(page==3||page==4||page==9){
                Add(right,Link("打开回收站",Shell.Bin,Dim,"\uE8A7"));
            }else if((page<3 || page==5 || page==6) && !busy && results.ContainsKey(page)){
                Add(right,Btn(page==5?"刷新列表":"重新扫描",StartScan,false,"\uE72C"));
            }
            var content=Stack();content.VerticalAlignment=VerticalAlignment.Top;
            body.Content=Pad(content,26,0,26,8);body.ScrollToTop();
            if(page==0)Dashboard(content);
            else if(page==7)History(content);
            else if(page==8)Settings(content);
            else ToolsPage(content);
        }
        void Dashboard(StackPanel root){
            var hero=GridOf(-1);hero.Height=174;
            var bg=new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#E4F0FF"),(Color)ColorConverter.ConvertFromString("#D8E9FF"),0);
            var heroCard=Add(root,Card(hero,0,Pale,16,null));heroCard.Background=bg;
            var art=Add(hero,new Image{Source=sea,Stretch=Stretch.Fill,HorizontalAlignment=HorizontalAlignment.Right,Width=555});
            hero.SizeChanged+=(s,e)=>{hero.Clip=new RectangleGeometry(new Rect(hero.RenderSize),16,16);art.Width=Math.Min(580,hero.ActualWidth*0.67);};
            var h=Add(hero,Pad(Stack(),30,0));
            Add(h,Txt("腾出更多磁盘空间",26,"#17396F",true));
            Add(h,Pad(Txt("查找占空间的大文件，批量转移或删除",14,"#46638E"),0,8,0,22));
            var shortcuts=Add(h,Stack(true));
            var launch=Add(shortcuts,Btn(busy?"查看进度":"查找大文件",()=>{if(busy) Navigate(jobPage);else{Navigate(4);if(!results.ContainsKey(4))StartScan();}},true,"\uE721",41));
            launch.Width=139;launch.HorizontalAlignment=HorizontalAlignment.Left;
            Add(shortcuts,Pad(Btn("扫描垃圾",()=>{Navigate(1);StartScan(true);},false,"\uEA99",41),10)).IsEnabled=!busy;
            Add(shortcuts,Pad(Link("重复文件",()=>Navigate(9),Blue,"\uE72A"),7));
            var metrics=Add(root,Pad(GridOf(-1,16,-1,16,-1),0,15,0,15));
            TextBlock cpu,mem,disk,cs,ms,ds;
            var cp=Metric(metrics,0,"\uE950","CPU 使用率",Blue,Pale,out cpu,out cs);
            var mp=Metric(metrics,2,"\uE964","内存使用率",Violet,"#F2EEFF",out mem,out ms);
            var dp=Metric(metrics,4,"\uEDA2","磁盘可用空间",Teal,"#DEF7F2",out disk,out ds);
            var drives=Stack();Add(root,Card(drives,16));
            var top=Add(drives,GridOf(-1,0));Add(top,Txt("磁盘空间",17,Ink,true));
            Add(top,Link("分析磁盘",()=>Navigate(3),Blue,"\uE72A"),1);
            var volumes=Add(drives,Pad(Stack(),0,5));
            var refs=new List<Action>();
            string last="";
            update=()=>{
                cpu.Text=Percent(stats.Cpu);mem.Text=Percent(stats.Ram);
                cs.Text=Environment.ProcessorCount+" 个逻辑处理器";
                ms.Text=Size(stats.Used)+" / "+Size(stats.Total);
                Chart(cp,cpuData,Blue);Chart(mp,ramData,Violet);
                try{
                    var list=Scan.Drives().ToList();
                    long free=list.Sum(d=>d.AvailableFreeSpace),total=list.Sum(d=>d.TotalSize);
                    disk.Text=Size(free);ds.Text="共 "+Size(total);
                    Capacity(dp,total-free,total);
                    string names=String.Join(",",list.Select(d=>d.Name));
                    if(names!=last){
                        last=names;volumes.Children.Clear();refs.Clear();
                        foreach(var d in list){
                            string rootPath=d.Name;string label=d.VolumeLabel;
                            var row=Add(volumes,Pad(GridOf(49,157,-1,56,196,31),0,10,0,5));
                            Add(row,Chip("\uEDA2",Dim,Bg,34));
                            var name=Add(row,Txt((String.IsNullOrWhiteSpace(label)?"本地磁盘":label)+" ("+rootPath.Substring(0,2)+")",14,Ink,true),1);
                            name.ToolTip=name.Text;
                            Grid track;
                            var fill=Bar(out track);Add(row,track,2);
                            var pct=Add(row,Txt("",13,Dim,true),3);pct.HorizontalAlignment=HorizontalAlignment.Center;
                            var info=Add(row,Txt("",13,Dim),4);info.HorizontalAlignment=HorizontalAlignment.Right;
                            var go=Add(row,ButtonOf(Glyph("\uE76C",13,Muted),()=>{if(busy){Navigate(jobPage);return;}back.Clear();results.Remove(3);diskRoot=rootPath;Navigate(3);StartScan();},"Transparent",30,7),5);
                            go.ToolTip="分析 "+rootPath;
                            refs.Add(()=>{var now=new DriveInfo(rootPath);double used=1.0-(double)now.AvailableFreeSpace/now.TotalSize;
                                pct.Text=Percent(used*100);info.Text=Size(now.AvailableFreeSpace)+" 可用 / "+Size(now.TotalSize);
                                SetBar(fill,used,used>=0.9?"#F3943E":Blue);});
                        }
                    }
                    foreach(var render in refs)render();
                }catch(IOException){}catch(UnauthorizedAccessException){}
            };
            update();
        }
        static Canvas Metric(Grid g,int col,string icon,string title,string c,string bg,out TextBlock value,out TextBlock desc){
            var p=Stack();var card=Add(g,Card(p,18),col);card.Height=141;
            var top=Add(p,Stack(true));Add(top,Chip(icon,c,bg,31));Add(top,Pad(Txt(title,14,Dim,true),10));
            var line=Add(p,Pad(GridOf(-1,0),0,9));
            var nums=Add(line,Stack());
            value=Add(nums,Txt("—",26,Ink,true));desc=Add(nums,Pad(Txt("",12,Dim),0,4));
            var canvas=Add(line,new Canvas{Width=84,Height=45,ClipToBounds=true},1);
            line.SizeChanged+=(s,e)=>{canvas.Width=Math.Min(96,Math.Max(8,line.ActualWidth-(col==4?146:122)));canvas.Opacity=canvas.Width<32?0:1;};
            return canvas;
        }
        static Border Bar(out Grid g){
            g=GridOf(-1);g.Height=8;Add(g,Card(null,0,"#E9EEF6",5,null));
            var fill=Add(g,Card(null,0,Blue,5,null));fill.HorizontalAlignment=HorizontalAlignment.Left;
            g.SizeChanged+=(s,e)=>{fill.Width=e.NewSize.Width*(fill.Tag==null?0:(double)fill.Tag);};return fill;
        }
        static void SetBar(Border fill,double ratio,string c){
            ratio=Math.Min(1,Math.Max(0,ratio));fill.Tag=ratio;fill.Width=((Grid)fill.Parent).ActualWidth*ratio;fill.Background=B(c);
        }
        static void Chart(Canvas host,List<double> data,string color){
            host.Children.Clear(); if(data.Count==0)return;
            var p=new Polygon();var line=new Polyline{Stroke=B(color),StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round};
            var co=((SolidColorBrush)B(color)).Color;co.A=68;
            p.Fill=new LinearGradientBrush(co,Color.FromArgb(0,co.R,co.G,co.B),90);
            double w=host.Width;
            p.Points.Add(new Point(0,45));
            for(int i=0;i<30;i++){
                double v=data[Math.Max(0,i+data.Count-30)];
                var pt=new Point(i*w/29,41-38*v/100);
                line.Points.Add(pt);p.Points.Add(pt);
            }
            p.Points.Add(new Point(w,45));Add(host,p);Add(host,line);
        }
        static void Capacity(Canvas host,long used,long total){
            host.Children.Clear();double w=host.Width;
            for(int i=0;i<14;i++)Add(host,new Border{Width=Math.Max(1,w/14-2.4),Height=32,CornerRadius=new CornerRadius(2.5),
                Background=B(i<Math.Round((double)used*14/Math.Max(1,total))?"#20B7A2":"#D6F2EE"),Margin=new Thickness(i*w/14,9,0,0)});
        }
    }
}

