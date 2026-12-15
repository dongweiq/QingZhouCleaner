using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Collections.Generic;

namespace QingZhou
{
    internal partial class Desk
    {
        Action refreshList;
        static TextBox Search(Grid g,string placeholder){
            var shell=GridOf(28,-1);
            var holder=Add(g,Card(shell,5,White,8,"#DCE4F0"));holder.Height=36;
            Add(shell,Glyph("\uE721",15,Muted));
            var hint=Add(shell,Txt(placeholder,13,Muted),1);hint.IsHitTestVisible=false;
            var input=Add(shell,new TextBox{BorderThickness=new Thickness(0),Background=B("Transparent"),FontSize=13,Foreground=B(Ink),VerticalContentAlignment=VerticalAlignment.Center},1);
            input.TextChanged+=(s,e)=>hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Hidden;
            return input;
        }
        static bool Match(Entry e,string query) {
            return String.IsNullOrWhiteSpace(query) || new[]{e.Name,e.Note,e.Path}.Any(v=>v!=null&&v.IndexOf(query.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0);
        }
        static bool KindFilter(Entry x,int k){
            switch(k){
                case 1:return Scan.Ext(x.Name,Scan.Movies);
                case 2:return Scan.Ext(x.Name,Scan.Media);
                case 3:return Scan.Ext(x.Name,Scan.Archives);
                case 4:return Scan.Ext(x.Name,Scan.Documents);
                case 5:return x.Selectable;
                case 6:return !x.Selectable;
                default:return true;
            }
        }
        static CheckBox Check(bool? state,Action<bool> change){
            var box=new CheckBox{IsChecked=state,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,Cursor=Cursors.Hand,
                LayoutTransform=new ScaleTransform(1.17,1.17),Padding=new Thickness(3)};
            box.Click+=(s,e)=>{change(box.IsChecked==true);e.Handled=true;};
            return box;
        }
        static bool? Checked(Entry e){
            if(e.Items==null)return e.Selected;
            if(!e.Items.Any(i=>i.Selected))return false;
            return e.Items.All(i=>i.Selected)?(bool?)true:null;
        }
        static void SetSelection(Entry e,bool value){
            if(e.Items==null)e.Selected=value;
            else foreach(var f in e.Items)f.Selected=value;
        }
        static Border Badge(Entry x){
            switch(x.Kind){
                case Kind.App:return Chip("\uE71D",Violet,"#F1EEFF",35);
                case Kind.Folder:return Chip("\uE8B7","#CB861A","#FFF3DA",36);
                case Kind.Personal:case Kind.Leftover:return Chip("\uE7BA",Amber,"#FFF3DE",35);
                case Kind.Cache:return Chip("\uEA99",Blue,Pale,35);
                case Kind.System:return Chip("\uE72C",Dim,Bg,35);
                case Kind.Bin:return Chip("\uE74D",Dim,Bg,35);
                default:return Chip(Scan.Ext(x.Name,Scan.Movies)?"\uE714":"\uE8A5",Teal,"#E3F8F4",35);
            }
        }
        static void Paginate(StackPanel root,int total,int from,int count,Action<int> change){
            if(total<=count)return;
            var row=Add(root,Pad(GridOf(-1,0,0,0),0,12,0,2));
            Add(row,Txt("共 "+total.ToString("N0")+" 项",13,Muted));
            Add(row,Btn("上一页",()=>change(Math.Max(0,from-count))),1).IsEnabled=from!=0;
            Add(row,Pad(Txt((from/count+1)+" / "+((total-1)/count+1),13,Dim),14,0,14),2);
            Add(row,Btn("下一页",()=>change(from+count)),3).IsEnabled=from+count<total;
        }
        static string Detail(Entry e){
            if(e.Kind==Kind.App)return String.IsNullOrWhiteSpace(e.Note)?"未提供发布者":e.Note;
            if(e.Kind==Kind.System || e.Kind==Kind.Bin)return e.Note;
            if(e.Items!=null)return e.Items.Count.ToString("N0")+" 个文件  ·  "+e.Note;
            return e.Path;
        }
        void Enter(Entry entry){
            if(busy)return;
            if(entry.Kind!=Kind.Folder){Shell.Locate(entry.Path);return;}
            back.Push(diskRoot);diskRoot=entry.Path;results.Remove(3);StartScan();
        }
        void Distribution(StackPanel root,Result data){
            var colors=new[]{Blue,"#10B2A1","#8873ED","#FFA34C","#51AEE5","#B8C8E2"};
            long total=data.Bytes;
            if(total==0)return;
            var parts=data.Rows.Where(e=>e.Size>0).Take(5).ToList();
            long other=total-parts.Sum(e=>e.Size);
            if(other>0)parts.Add(new Entry{Name="其他项目",Size=other});
            var box=Stack();Add(root,Pad(Card(box,16),0,0,0,14));
            var track=Add(box,GridOf()); track.Height=18;
            track.SizeChanged+=(s,e)=>track.Clip=new RectangleGeometry(new Rect(track.RenderSize),6,6);
            var key=Add(box,Pad(new UniformGrid{Columns=3},0,8));
            for(int i=0;i<parts.Count;i++){
                var x=parts[i];double portion=x.Size/(double)total;string color=colors[i];
                track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(portion,GridUnitType.Star)});
                string tip=x.Name+"   ·   "+Size(x.Size)+"   ·   "+(portion*100).ToString("0.#")+"%";
                var block=Add(track,new Border{Background=B(color),ToolTip=tip,Margin=new Thickness(0,0,i==parts.Count-1?0:1,0)},i);
                var row=GridOf(16,-1,50);
                Add(row,new Border{Width=9,Height=9,CornerRadius=new CornerRadius(3),Background=B(color),HorizontalAlignment=HorizontalAlignment.Left});
                Add(row,Txt(x.Name,13,Ink),1);
                Add(row,Txt((portion*100).ToString("0.#")+"%",12,Dim,true),2).HorizontalAlignment=HorizontalAlignment.Right;
                var select=Add(key,Pad(ButtonOf(row,()=>Enter(x),"Transparent",29,6),0,2,10));
                select.HorizontalContentAlignment=HorizontalAlignment.Stretch;select.ToolTip=tip;
                if(x.Path==null||busy){select.IsHitTestVisible=false;select.Focusable=false;}
                else{block.Cursor=Cursors.Hand;block.MouseLeftButtonUp+=(s,e)=>Try(()=>Enter(x));}
            }
        }
        void BuildRows(StackPanel root,Result data){
            int start=0,filter=0,sort=0;
            const int limit=40;
            int n=page;
            bool flexible=n==3||n==4||n==5;
            if(n==4 && data.Rows.Any(x=>x.Selectable))filter=5;
            TextBox input=null;
            if(flexible){
                var tools=Add(root,Pad(GridOf(-1,0,0),0,0,0,14));
                input=Search(tools,n==5?"搜索软件名称、版本或发布者":"按名称或路径筛选");
                input.TextChanged+=(s,e)=>{start=0;refreshList();};
                if(n==4)Add(tools,Pad(Select(new[]{"全部类型","视频","图片与音频","压缩包与镜像","文档","可处理文件","受保护文件"},filter,i=>{filter=i;start=0;refreshList();},150),10),1);
                Add(tools,Pad(Select(new[]{"大小降序","大小升序","名称排序"},0,i=>{sort=i;start=0;refreshList();},124),10),2);
            }
            var table=Add(root,Stack());
            var all=(n==5?data.Rows:data.Files.Where(x=>x.Selectable)).ToList();
            var checks=new List<Action>();
            bool filePage=n==3||n==4;
            Action updateTotal=()=>{
                foreach(var a in checks)a();
                if(n==3&&all.Count==0)return;
                SelectionBar(all,n);
            };
            refreshList=()=>{
                table.Children.Clear();checks.Clear();
                var rows=data.Rows.Where(x=>Match(x,input==null?"":input.Text)&&KindFilter(x,filter));
                if(sort==1)rows=rows.OrderBy(x=>x.Size);
                if(sort==2)rows=rows.OrderBy(x=>x.Name);
                var filtered=rows.ToList();
                if(filePage && filtered.Count>0){
                    var banner=Add(table,Pad(GridOf(0,-1,0),2,0,2,7));
                    var matches=filtered.Where(x=>x.Selectable).ToList();
                    if(matches.Count>0){
                        bool full=matches.All(x=>x.Selected);
                        var check=Add(banner,Check(full?true:matches.Any(x=>x.Selected)?(bool?)null:false,v=>{
                            foreach(var f in matches)f.Selected=v;
                            updateTotal();
                        }));
                        System.Windows.Automation.AutomationProperties.SetName(check,"全选匹配文件");
                        checks.Add(()=>check.IsChecked=matches.All(x=>x.Selected)?true:matches.Any(x=>x.Selected)?(bool?)null:false);
                    }
                    string msg=matches.Count==0?"当前没有可操作的文件":"全选筛选结果中的 "+matches.Count.ToString("N0")+" 个文件"+(matches.Count>limit?"（跨页）":"");
                    Add(banner,Pad(Txt(msg,13,Ink,true),8),1);
                    int locked=data.Rows.Count(x=>x.Kind==Kind.File);
                    if(n==4 && locked>0)Add(banner,Txt(locked+" 个受保护  ·  类型筛选中可查看",12,Dim),2);
                    else Add(banner,Txt("文件夹请点「进入」后选择文件",12,Dim),2).Visibility=n==3?Visibility.Visible:Visibility.Collapsed;
                }
                if(filtered.Count==0)Add(table,Note("没有匹配项。请调整筛选条件。"));
                else{
                    var block=Stack();var container=Add(table,Card(block,0));container.Padding=new Thickness(16,0,16,0);
                    if(n==1||n==2){
                        var banner=Add(block,Pad(GridOf(-1,0),0,7,0,7));
                        Add(banner,Txt("项目与明细",13,Muted,true));
                        var pick=Add(banner,Link("选择全部缓存",()=>{foreach(var item in all.Where(i=>i.Kind==Kind.Cache))item.Selected=true;refreshList();}),1);
                        pick.IsEnabled=all.Any(x=>x.Kind==Kind.Cache);Add(block,Rule());
                    }
                    int index=0;
                    long max=data.Rows.Max(e=>e.Size),totalSize=data.Bytes;
                    foreach(var item in filtered.Skip(start).Take(limit)){
                        var x=item;
                        if(index++>0)Add(block,Rule());
                        var line=Add(block,Pad(GridOf(31,44,-1,n==3?131:0,96,filePage?120:98),0,12,0,12));
                        if(x.Selectable || n==5){
                            var check=Add(line,Check(Checked(x),v=>{SetSelection(x,v);updateTotal();}));
                            check.ToolTip=x.Name;
                            checks.Add(()=>check.IsChecked=Checked(x));
                        }
                        if(filePage && x.Kind==Kind.File)Add(line,Glyph("\uE72E",14,Muted)).ToolTip=x.Note;
                        Add(line,Badge(x),1);
                        var text=Add(line,Stack(),2);
                        var name=Add(text,Txt(x.Name,14,Ink,true));name.ToolTip=x.Name;
                        if(n!=3){
                            var desc=Add(text,Pad(Txt(Detail(x),12,x.Kind==Kind.Personal||x.Kind==Kind.Leftover?Amber:Muted),0,4));
                            desc.ToolTip=Detail(x);if(n==4 && !x.Selectable){desc.Text=x.Note+"  ·  "+x.Path;desc.ToolTip=desc.Text;}
                        }else{
                            Grid barGrid;var fill=Bar(out barGrid);var barWrap=Add(line,GridOf(-1,53),3);
                            Add(barWrap,barGrid);SetBar(fill,(double)x.Size/Math.Max(1,max),Blue);
                            var percentage=Add(barWrap,Txt(Percent(100.0*x.Size/Math.Max(1,totalSize)),12,Dim),1);
                            percentage.HorizontalAlignment=HorizontalAlignment.Right;
                        }
                        string bytes=(n==5||x.Partial)&&x.Size==0?"未知":(x.Partial?"≥ ":"")+Size(x.Size);
                        var amount=Add(line,Txt(bytes,14,Ink,true),4);amount.HorizontalAlignment=HorizontalAlignment.Right;
                        Button action;
                        if(n==5) action=Link(x.Action==null?"系统卸载":"卸载",()=>Uninstall(x));
                        else if(n==3&&x.Kind==Kind.Folder)action=Link("进入",()=>Enter(x),Blue,"\uE76C");
                        else if(x.Kind==Kind.System)action=Link("系统清理",Shell.Cleanup);
                        else if(x.Kind==Kind.Bin)action=Link("查看",Shell.Bin);
                        else if(x.Items!=null)action=Link("查看明细",()=>{FileList(x.Name,x.Items,false);refreshList();});
                        else if(filePage && x.Selectable){
                            var ops=Add(line,Stack(true),5);ops.HorizontalAlignment=HorizontalAlignment.Right;
                            Add(ops,Link("定位",()=>Shell.Locate(x.Path)));
                            Add(ops,Link("删除",()=>Review(new List<Entry>{x}),Red)).IsEnabled=!busy;
                            continue;
                        }
                        else {action=Link("定位",()=>Shell.Locate(x.Path));action.ToolTip=x.Note;}
                        Add(line,action,5).HorizontalAlignment=HorizontalAlignment.Right;
                        if(n==3||n==5)action.IsEnabled=!busy;
                    }
                    Paginate(table,filtered.Count,start,limit,offset=>{start=offset;refreshList();body.ScrollToTop();});
                }
                updateTotal();
            };
            refreshList();
        }
        Window Dialog(string title,double width,double height){
            return new Window{Owner=this,Title=title,Icon=logo,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,
                Width=Math.Min(width,SystemParameters.WorkArea.Width-28),Height=Math.Min(height,SystemParameters.WorkArea.Height-28),
                MinWidth=Math.Min(width,580),MinHeight=Math.Min(height,360),Background=B(Bg),FontFamily=FontFamily,UseLayoutRounding=true};
        }
        static string When(Entry e){
            return new DateTime(e.Stamp,DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        }
        bool FileList(string title,List<Entry> list,bool confirm,string destination=null){
            var win=Dialog(title,860,665);
            var panel=Pad(GridOf(-1),22,16,22,18);Heights(panel,0,0,-1,0);win.Content=panel;
            bool cacheOnly=list.All(f=>f.Kind==Kind.Cache);
            var main=Add(panel,Stack());
            Add(main,Pad(Txt(title,20,Ink,true),0,0,0,12));
            if(destination!=null)Add(main,Note("将移动到 "+destination+" 。如有同名文件则跳过，不会覆盖。"));
            else if(confirm)Add(main,Note(cacheOnly?"仅永久删除下列缓存，不进入回收站。请退出相关应用。此操作不可撤销。":"以下文件将请求移入 Windows 回收站，清空后才能释放空间。如果系统提示永久删除，请取消。"));
            else if(!cacheOnly)Add(main,Note("请先备份重要文件。聊天记录中的附件或图片可能无法再次下载，移走文件后可能无法在应用内打开。"));
            var search=Add(panel,Pad(GridOf(-1,0),0,0,0,10),0,1);
            var field=Search(search,"搜索文件名或路径");
            if(confirm)search.Visibility=Visibility.Collapsed;
            var rows=Stack();rows.VerticalAlignment=VerticalAlignment.Top;
            var scroll=Add(panel,Scroll(rows),0,2);
            var bottom=Add(panel,Pad(GridOf(-1,0,0),0,14),0,3);
            var sum=Add(bottom,Txt("",14,Ink,true));
            Action calc=()=>{
                var selected=confirm?list:list.Where(f=>f.Selected).ToList();
                sum.Text="已选 "+selected.Count.ToString("N0")+" / "+list.Count.ToString("N0")+" 个文件   ·   "+Size(selected.Sum(e=>e.Size));
            };
            int start=0;const int count=60;Action draw=null;
            draw=()=>{
                var filtered=list.Where(e=>Match(e,field.Text)).ToList();
                rows.Children.Clear();scroll.ScrollToTop();
                var block=Stack();Add(rows,Card(block,12));int i=0;
                foreach(var f in filtered.Skip(start).Take(count)){
                    var entry=f;
                    if(i++>0)Add(block,Rule());
                    var row=Add(block,Pad(GridOf(confirm?0.01:30,-1,100,66),0,10,0,10));
                    if(!confirm)Add(row,Check(entry.Selected,v=>{entry.Selected=v;calc();}));
                    var labels=Add(row,Stack(),1);
                    var file=Add(labels,Txt(f.Name,14,Ink,true));file.ToolTip=f.Path;
                    var path=Add(labels,Pad(Txt(f.Path,12,Dim),0,4));path.ToolTip=f.Path;
                    var amount=Add(row,Stack(),2);
                    Add(amount,Txt(Size(f.Size),13,Ink,true)).HorizontalAlignment=HorizontalAlignment.Right;
                    Add(amount,Pad(Txt(When(f).Substring(0,10),12,Dim),0,4)).HorizontalAlignment=HorizontalAlignment.Right;
                    Add(row,Link("定位",()=>Shell.Locate(entry.Path)),3).HorizontalAlignment=HorizontalAlignment.Right;
                }
                if(i==0)Add(block,Txt("没有匹配项",14,Muted));
                Paginate(rows,filtered.Count,start,count,n=>{start=n;draw();});
                calc();
            };
            field.TextChanged+=(s,e)=>{start=0;draw();};
            if(!confirm && cacheOnly)Add(search,Link("选中匹配缓存",()=>{foreach(var item in list.Where(f=>Match(f,field.Text)))item.Selected=true;draw();}),1);
            if(confirm)Add(bottom,Pad(Btn("取消",()=>win.DialogResult=false),0,0,10),1).IsCancel=true;
            var ok=Add(bottom,Btn(destination!=null?"确认移动":confirm?(cacheOnly?"永久清理缓存":"移入回收站"):"完成",()=>win.DialogResult=true,true,null,39),2);
            if(cacheOnly&&confirm)ok.Background=B(Red);
            draw();return win.ShowDialog()==true;
        }
        void Review(List<Entry> selected){
            if(busy||selected.Count==0)return;
            bool permanent=selected.All(e=>e.Kind==Kind.Cache);
            if(!FileList("核对待处理文件",selected,true))return;
            if(selected.Any(e=>!e.Selectable))return;
            var handle=new WindowInteropHelper(this).Handle;
            Work<Outcome>("正在处理选中的文件",true,(token,post)=>Shell.Remove(selected,permanent,handle,post),outcome=>{
                AfterFiles(selected);
                string msg=(permanent?"已清理 ":"已从原位置移走 ")+outcome.Done.ToString("N0")+" 个文件，共 "+Size(outcome.Bytes)+"。";
                msg+="\n跳过 "+outcome.Skipped+" 个文件（占用、已变化、权限不足或取消）。";
                if(!permanent)msg+="\n回收站中的文件仍占用空间。请在核对后自行清空回收站。";
                Store.Log(msg);MessageBox.Show(this,msg,"操作结果",MessageBoxButton.OK,MessageBoxImage.Information);
            });
        }
        void Uninstall(Entry app){
            string msg=Scan.FixedPath(app.Action)?"将启动此软件登记的卸载程序，请核对路径和发布者。\n"+app.Action:app.Action!=null?"将启动 Windows Installer，请在系统窗口中确认卸载。":"将打开 Windows「已安装的应用」。请搜索下方名称并在系统中点击卸载。";
            if(MessageBox.Show(this,msg+"\n\n"+app.Name+"\n"+app.Note+"\n\n卸载完成后，请进入「卸载残留」重新扫描。","卸载软件",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
            Shell.Uninstall(app);results.Remove(6);
        }
    }
}

