using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Markup;
using FolderDialog=System.Windows.Forms.FolderBrowserDialog;

namespace QingZhou
{
    internal partial class Desk
    {
        ContentControl tray=new ContentControl();
        string diskRoot=Path.GetPathRoot(Scan.Win),largeRoot=Path.GetPathRoot(Scan.Win);
        int threshold=200;
        bool combined;
        readonly Stack<string> back=new Stack<string>();
        static readonly string[] intros={"","清理临时文件、错误报告和浏览器缓存，检查 Windows 更新下载缓存。","分开查看微信、飞书和企业微信的缓存、日志与个人附件。","查看各文件夹和文件的大小，逐层找出占用空间最多的内容。","按文件大小和类型筛选。系统目录和程序组件仅供查看。","在 Windows 中卸载桌面程序，卸载后可继续检查残留文件。","检查在青舟中发起卸载的软件，查找仍保留在电脑上的同名目录。"};
        string ChooseDir(string current){
            using(var chooser=new FolderDialog{Description="选择本地磁盘中的文件夹",ShowNewFolderButton=false,SelectedPath=current}){
                if(chooser.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return null;
                if(!Scan.Plain(chooser.SelectedPath))throw new IOException("请选择本地固定磁盘上的普通文件夹。");
                return chooser.SelectedPath;
            }
        }
        void Work<T>(string title,bool modify,Func<CancellationToken,Action<string>,T> process,Action<T> success){
            if(busy){MessageBox.Show(this,"请先等待当前任务结束，或取消当前扫描。","青舟清理");return;}
            jobPage=page;writing=modify;var token=job=new CancellationTokenSource();
            var panel=GridOf(-1,0);var left=Add(panel,Stack());
            var head=Add(left,Txt(title,14,Blue,true));
            var status=Add(left,Pad(Txt("正在准备…",12,Dim),0,5));
            var progress=Add(left,new ProgressBar{IsIndeterminate=true,Height=4,Foreground=B(Blue),Background=B("#DBE9FE"),BorderThickness=new Thickness(0),Margin=new Thickness(0,11,8,0)});
            if(!modify){
                var cancel=Add(panel,Pad(Btn("取消扫描",()=>{token.Cancel();head.Text="正在取消…";}),12),1);
            }
            bar.Content=Pad(Card(panel,16,Pale,12,null),0,0,0,15);
            Render();
            Action<string> post=msg=>Dispatcher.BeginInvoke(new Action(()=>status.Text=msg),DispatcherPriority.Background);
            var thread=new Thread(()=>{
                T value=default(T);Exception failure=null;
                try{value=process(token.Token,post);}catch(OperationCanceledException){}catch(Exception ex){failure=ex;}
                Dispatcher.BeginInvoke(new Action(()=>{
                    bar.Content=null;job=null;writing=false;
                    bool cancelled=token.IsCancellationRequested;token.Dispose();
                    if(failure!=null){Render();MessageBox.Show(this,failure.Message,"任务未完成",MessageBoxButton.OK,MessageBoxImage.Warning);}
                    else if(cancelled)Render();
                    else Try(()=>{success(value);Render();});
                    if(page==5 && jobPage!=5 && !busy && !results.ContainsKey(5)) StartScan();
                }));
            });
            thread.IsBackground=!modify;thread.SetApartmentState(ApartmentState.STA);thread.Start();
        }
        void StartScan(){StartScan(page==1 && combined);}
        void StartScan(bool all){
            int n=page;string root=n==3?diskRoot:largeRoot;int limit=threshold;
            int days=Store.Days;
            if(n==1)combined=all;
            Work<Result>(n==5?"正在读取已安装软件":n==3?"正在分析磁盘":n==6?"正在检查残留":"正在扫描"+(all?"系统与应用缓存":titles[n]),false,
            (token,report)=>{
                var scan=new Scan(token,report,days);
                Result r;
                switch(n){
                    case 1:r=scan.Junk(all);break;
                    case 2:r=scan.AppCache();break;
                    case 3:r=scan.Disk(root,0);break;
                    case 4:r=scan.Disk(root,limit*1048576L);break;
                    case 5:r=new Result{Rows=Shell.Installed()};break;
                    default:r=scan.Remains();break;
                }
                r.Time=DateTime.Now;return r;
            },r=>{
                results[n]=r;
#if !TESTING
                if(n!=5)Store.Log(titles[n]+"扫描完成   ·   检查 "+r.Count.ToString("N0")+" 个文件，跳过 "+r.Skipped.ToString("N0")+" 项");
#endif
            });
        }
        static readonly ControlTemplate dropTemplate=(ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ComboBox'>
  <Grid>
    <ToggleButton Focusable='False' ClickMode='Press' Cursor='Hand'
        IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
      <ToggleButton.Template>
        <ControlTemplate TargetType='ToggleButton'>
          <Border Name='edge' BorderThickness='1' BorderBrush='#DCE4F0' CornerRadius='8' Background='White'>
            <Path HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,14,0'
                  Stroke='#61748E' StrokeThickness='1.4' Data='M 0,0 L 4,4 8,0'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='edge' Property='BorderBrush' Value='#729AF0'/></Trigger>
            <Trigger Property='IsChecked' Value='True'><Setter TargetName='edge' Property='BorderBrush' Value='#2465EB'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </ToggleButton.Template>
    </ToggleButton>
    <ContentPresenter Content='{TemplateBinding SelectionBoxItem}' VerticalAlignment='Center' Margin='13,0,27,0' IsHitTestVisible='False'/>
    <Popup Name='PART_Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False'>
      <Border Margin='0,3,0,3' Background='White' BorderBrush='#DAE3F0' BorderThickness='1' CornerRadius='8' Padding='4'
              MinWidth='{TemplateBinding ActualWidth}' MaxHeight='{TemplateBinding MaxDropDownHeight}'>
        <ScrollViewer VerticalScrollBarVisibility='Auto'><ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/></ScrollViewer>
      </Border>
    </Popup>
  </Grid>
</ControlTemplate>");
        static ComboBox Select(string[] list,int index,Action<int> onChange,double width=144){
            var c=new ComboBox{Width=width,Height=35,FontSize=13.5,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(9,4,4,4),
                ItemsSource=list,SelectedIndex=index,Foreground=B(Ink),Background=B(White),BorderBrush=B(Line),VerticalAlignment=VerticalAlignment.Center};
            c.Template=dropTemplate;
            var style=new Style(typeof(ComboBoxItem));
            style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(10,7,10,7)));
            style.Setters.Add(new Setter(Control.CursorProperty,Cursors.Hand));
            c.ItemContainerStyle=style;
            c.SelectionChanged+=(s,e)=>{if(c.SelectedIndex>=0)Try(()=>onChange(c.SelectedIndex));};return c;
        }
        void SetTarget(string root){
            if(page==3){diskRoot=root;back.Clear();}else largeRoot=root;
            results.Remove(page);Render();
        }
        void ManualRemain(){
            var win=Dialog("检查以前卸载的软件",562,315);
            var panel=Pad(Stack(),24,10,24,12);win.Content=panel;win.ResizeMode=ResizeMode.NoResize;
            Add(panel,Txt("输入已卸载的软件名称",18,Ink,true));
            Add(panel,Pad(Wrap("仅检查用户应用数据与程序目录下的同名子文件夹。不会搜索相似名称或修改注册表。若软件仍在列表中，会跳过该软件。",13),0,8,0,14));
            var field=Add(panel,new TextBox{Height=38,MaxLength=100,VerticalContentAlignment=VerticalAlignment.Center,
                Padding=new Thickness(10,0,8,0),BorderBrush=B(Line),BorderThickness=new Thickness(1),FontSize=14});
            var note=Add(panel,Pad(Txt("请使用文件夹的准确名称，不含路径。",12,Dim),0,5,0,12));
            var buttons=Add(panel,Stack(true));buttons.HorizontalAlignment=HorizontalAlignment.Right;
            Add(buttons,Pad(Btn("取消",()=>win.DialogResult=false),0,0,8)).IsCancel=true;
            Add(buttons,Btn("添加并检查",()=>{
                string name=field.Text.Trim();
                if(!Shell.SpecificName(name)){note.Text="请输入具体的软件名，至少 3 个字母、数字或汉字。";note.Foreground=B(Red);return;}
                Store.Track(new Entry{Name=name,Key="manual|"+name,Path=""});
                win.DialogResult=true;
            },true)).IsDefault=true;
            win.Loaded+=(s,e)=>field.Focus();
            if(win.ShowDialog()==true){results.Remove(6);StartScan();}
        }
        void Options(StackPanel root){
            bool disk=page==3;
            string target=disk?diskRoot:largeRoot;
            var box=Stack();Add(root,Pad(Card(box,17),0,0,0,14));
            var tools=Add(box,GridOf(0,0,0,-1,0));
            tools.IsEnabled=!busy;
            var choices=Scan.Drives().Select(d=>d.Name).ToList();
            int found=choices.FindIndex(p=>Scan.Same(p,target));choices.Add("自选目录");
            Add(tools,Select(choices.ToArray(),found<0?choices.Count-1:found,i=>{
                if(i<choices.Count-1)SetTarget(choices[i]);
                else{var dir=ChooseDir(target);if(dir!=null)SetTarget(dir);else Render();}
            },128));
            Add(tools,Pad(Btn("选择文件夹",()=>{var dir=ChooseDir(target);if(dir!=null)SetTarget(dir);},false,"\uE8B7"),10),1);
            if(!disk){
                int[] sizes={10,50,100,200,500,1024,2048,5120,10240};
                Add(tools,Pad(Select(sizes.Select(v=>"≥ "+Size(v*1048576L)).ToArray(),Array.IndexOf(sizes,threshold),i=>{threshold=sizes[i];results.Remove(4);Render();},125),10),2);
            }else Add(tools,Pad(Link("在此查找大文件",()=>{largeRoot=target;results.Remove(4);Navigate(4);},Blue,"\uE72A"),8),2);
            var run=Add(tools,Btn(disk?"开始分析":"查找大文件",StartScan,true,"\uE721"),4);run.IsEnabled=!busy;
            var line=Add(box,Pad(GridOf(0,0,-1),0,10));
            if(disk){
                var parent=Directory.GetParent(target);
                if(back.Count>0)Add(line,Link("返回",()=>{diskRoot=back.Pop();results.Remove(3);StartScan();},Blue),0).IsEnabled=!busy;
                if(parent!=null)Add(line,Link("上一级",()=>{back.Push(target);diskRoot=parent.FullName;results.Remove(3);StartScan();}),1).IsEnabled=!busy;
            }
            var label=Add(line,Txt(target,13,Dim),2);label.ToolTip=target;
        }
        void ToolsPage(StackPanel root){
            if(page==3||page==4)Options(root);
            if(busy&&jobPage==page){
                Add(root,Note(writing?"请等待文件处理完成，期间不要关闭软件。":"扫描在后台进行，可切换页面。取消不会修改文件。"));return;
            }
            if(page==6){
                var tools=Add(root,Pad(GridOf(-1,0),0,0,0,12));
                Add(tools,Wrap("也可指定以前卸载的软件，按准确名称查找。",13));
                Add(tools,Btn("添加软件名",ManualRemain,false,"\uE710"),1).IsEnabled=!busy;
            }
            Result r;
            if(!results.TryGetValue(page,out r)){
                if(page==3||page==4){
                    Empty(root,page==3?"选择磁盘或文件夹进行分析":"按大小查找文件",intros[page]);return;
                }
                var intro=Stack();Add(root,Pad(Card(intro,26),0,0,0,16));
                var row=Add(intro,GridOf(68,-1,0));
                Add(row,Chip(icons[page],Blue,Pale,50));
                var copy=Add(row,Pad(Stack(),0,0,20));
                Add(copy,Txt(page==1?"查找可清理的系统文件":page==2?"管理办公与聊天数据":page==5?"已安装的软件":"查找卸载后留下的文件",19,Ink,true));
                Add(copy,Pad(Wrap(intros[page]),0,7));
                var go=Add(row,Btn(page==5?"读取列表":page==6?"检查残留":"开始扫描",StartScan,true,"\uE721",41),2);go.IsEnabled=!busy;
                if(page==1){
                    Add(root,Note("只列出超过 "+Store.Days+" 天的普通缓存。更新下载目录和回收站单独统计，交由 Windows 管理。"));
                    Info(root,"\uE950","系统临时文件","Windows 临时目录、错误报告、崩溃转储、DirectX 缓存");
                    Info(root,"\uE774","浏览器缓存","Microsoft Edge 与 Google Chrome 的页面、代码和图形缓存");
                    Info(root,"\uE72C","Windows 更新","检查更新下载目录和传递优化缓存的占用");
                }
                if(page==2){
                    Add(root,Note("仅列出超过 "+Store.Days+" 天的文件。聊天数据库和备份不参与专清，附件需逐个选择。更改过保存位置时，可在清理设置中添加。"));
                    Info(root,"\uE8F2","微信","新版与经典版微信的缓存、日志、文档、图片和视频");
                    Info(root,"\uE715","飞书","桌面端页面缓存、日志和接收文件");
                    Info(root,"\uE716","企业微信","应用缓存、运行日志与接收文件");
                    Add(root,Link("设置数据目录",()=>Navigate(8),Blue,"\uE72A")).HorizontalAlignment=HorizontalAlignment.Right;
                }
                if(page==6){
                    Add(root,Note("仅检查有记录或手动添加的软件。疑似残留可能包含设置、存档或个人文件，请核对后再移入回收站。"));
                    foreach(var x in Store.Tracked())Info(root,"\uE71D",x.Name,x.Key.StartsWith("manual|")?"手动添加，扫描时会核对安装状态。":"已打开过卸载界面，扫描时会核对安装状态。");
                    if(Store.Tracked().Count==0)Add(root,Link("前往软件卸载",()=>Navigate(5),Blue,"\uE72A")).HorizontalAlignment=HorizontalAlignment.Left;
                }
                return;
            }
            if(page==5){
                var tip=Add(root,Pad(GridOf(-1,0),0,0,0,12));Add(tip,Wrap("显示 "+r.Rows.Count+" 个可卸载的桌面程序。大小由安装程序提供。",13));
                Add(tip,Link("Windows 已安装的应用",Shell.Settings,Blue,"\uE8A7"),1);
            }else{
                var summary=Add(root,Pad(GridOf(-1,0),0,0,0,12));
                string desc=page==3?"目录内容合计":page==4?"发现 "+r.Rows.Count.ToString("N0")+" 个大文件":page==6?"疑似残留":page==2?"缓存与附件":combined?"系统与应用缓存":"可选缓存";
                long count=page==1?r.Rows.Where(e=>e.Kind==Kind.Cache).Sum(e=>e.Size):r.Bytes;
                var labels=Add(summary,Stack(true));
                Add(labels,Txt(desc,14,Dim));Add(labels,Pad(Txt(Size(count),20,Ink,true),9));
                var detail=Add(summary,Txt(r.Time.ToString("HH:mm")+"  ·  已检查 "+r.Count.ToString("N0")+" 个文件"+(r.Skipped>0?"  ·  跳过 "+r.Skipped.ToString("N0")+" 项":""),12,Muted),1);
                detail.ToolTip="按文件逻辑大小统计。跳过无权限、重解析点和离线项目，结果可能不完整。";
            }
            if(page==2)Add(root,Note("仅包含超过 "+Store.Days+" 天的已识别文件。聊天附件可能无法重新下载，请先备份。可在清理设置中添加目录。"));
            if(page==1){
                var notice=Add(root,Pad(GridOf(-1,0),0,0,0,12));Add(notice,Wrap("普通缓存仅列出超过 "+Store.Days+" 天的文件。系统管理的项目单独统计。",13));
                Add(notice,Link("Windows 磁盘清理",Shell.Cleanup,Blue,"\uE8A7"),1);
            }
            if(r.Rows.Count==0){
                Empty(root,page==6?"未发现可核对的残留":"没有符合条件的项目",page==6?"仅检查在本工具中发起过卸载或手动添加的软件。":page==2?"可在清理设置中补充自定义数据目录。":"可以调整扫描范围，或稍后重新扫描。");return;
            }
            if(page==3)Distribution(root,r);
            BuildRows(root,r);
        }
        static void Empty(StackPanel p,string title,string desc){
            var copy=Stack();var box=Add(p,Card(copy,54));
            Add(copy,Chip("\uE8B7",Blue,Pale,58));
            Add(copy,Pad(Txt(title,18,Ink,true),0,19,0,8)).HorizontalAlignment=HorizontalAlignment.Center;
            Add(copy,Wrap(desc)).HorizontalAlignment=HorizontalAlignment.Center;
        }
        static Border Note(string text){
            var g=GridOf(28,-1);Add(g,Glyph("\uE946",16,Blue));Add(g,Pad(Wrap(text,13,"#3E6095"),5),1);
            return Pad(Card(g,12,Pale,10,null),0,0,0,14);
        }
        static void Info(StackPanel root,string glyph,string name,string body){
            var g=GridOf(56,-1);Add(root,Pad(Card(g,18),0,0,0,12));Add(g,Chip(glyph));
            var copy=Add(g,Stack(),1);Add(copy,Txt(name,15,Ink,true));Add(copy,Pad(Wrap(body,13),0,4));
        }
    }
}

