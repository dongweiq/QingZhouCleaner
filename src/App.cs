using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Reflection;
[assembly:AssemblyTitle("青舟清理 2")]
[assembly:AssemblyProduct("青舟清理 2")]
[assembly:AssemblyDescription("Windows 空间分析和文件清理工具")]
[assembly:AssemblyVersion("2.0.1.0")]
namespace QingZhou
{
    internal partial class Desk
    {
        void Settings(StackPanel root){
            var days=new[]{1,7,14,30,90};
            var line=GridOf(-1,0);
            Add(root,Pad(Card(line),0,0,0,16));
            var desc=Add(line,Stack());
            Add(desc,Txt("缓存与附件保留时间",16,Ink,true));
            Add(desc,Pad(Wrap("垃圾清理和应用专清只列出超过所选天数的文件。",13),0,6));
            var choice=Add(line,Select(days.Select(d=>"最近 "+d+" 天").ToArray(),Array.IndexOf(days,Store.Days),i=>{
                Store.Days=days[i];results.Remove(1);results.Remove(2);
            }),1);choice.IsEnabled=!busy;
            var app=Stack();Add(root,Pad(Card(app),0,0,0,16));
            Add(app,Txt("应用数据目录",16,Ink,true));
            Add(app,Pad(Wrap("自动检测默认位置，也可额外指定一个应用数据根目录，例如 xwechat_files、WeChat Files、WXWork 或飞书 User Data。仅检查可识别的子目录。",13),0,6,0,16));
            var map=Store.Custom();
            foreach(string name in new[]{"微信","飞书","企业微信"}){
                var label=name;Add(app,Rule());
                var row=Add(app,Pad(GridOf(90,-1,0,0),0,11,0,11));
                Add(row,Txt(name,14,Ink,true));
                var detail=Add(row,Txt(map.ContainsKey(name)?map[name]:"自动检测",13,Dim),1);
                detail.ToolTip=detail.Text;
                if(map.ContainsKey(name))Add(row,Link("移除路径",()=>{Store.SetCustom(label,null);results.Remove(1);results.Remove(2);Render();}),2).IsEnabled=!busy;
                Add(row,Btn("选择目录",()=>{
                    string dir=ChooseDir(map.ContainsKey(label)?map[label]:Scan.Docs);
                    if(dir==null)return;
                    if(Directory.GetParent(dir)==null||new[]{Scan.Win,Scan.Home,Scan.Docs,Scan.Local,Scan.Roam,Scan.Common,Environment.GetFolderPath(Environment.SpecialFolder.Desktop)}.Any(p=>Scan.Same(dir,p))||Scan.Under(dir,Scan.Win))
                        throw new IOException("请选择具体的应用数据目录，不能直接使用磁盘根目录或通用系统目录。");
                    Store.SetCustom(label,dir);results.Remove(1);results.Remove(2);Render();
                }),3).IsEnabled=!busy;
            }
            Add(root,Note("所有扫描均在本机进行。普通缓存可永久清理，个人文件与疑似残留请求移入回收站。程序不会自动清空回收站，也不会强制关闭其他程序。"));
            var about=Add(root,Pad(GridOf(-1,0),0,3));
            Add(about,Txt("青舟清理 2    "+typeof(Desk).Assembly.GetName().Version.ToString(3)+"    ·    Windows x64",13,Muted));
            Add(about,Link("打开回收站",Shell.Bin,Blue,"\uE8A7"),1);
        }
        void History(StackPanel root){
            var records=Store.Read("history");var tracked=Store.Tracked();
            var head=Add(root,Pad(GridOf(-1,0),0,0,0,15));
            Add(head,Wrap("本机仅保留最近 200 条操作摘要，卸载跟踪单独保存。",13));
            if(records.Length>0) Add(head,Link("清空记录",()=>{
                if(MessageBox.Show(this,"清空操作记录？此操作不会删除其他数据。","青舟清理 2",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes){
                    Store.Save("history",new string[0]);Render();
                }
            }),1).IsEnabled=!busy;
            if(tracked.Count>0){
                var panel=Stack();Add(root,Pad(Card(panel,16),0,0,0,12));
                Add(panel,Txt("已跟踪的卸载",15,Ink,true));
                foreach(var app in tracked){
                    var row=Add(panel,GridOf(-1,0));
                    Add(row,Txt(app.Name,13,Dim));
                    var entry=app;
                    Add(row,Link("停止跟踪",()=>{
                        Store.Save("tracked",Store.Read("tracked").Where(x=>!x.StartsWith(entry.Key+"\t",StringComparison.Ordinal)));
                        results.Remove(6);Render();
                    }),1).IsEnabled=!busy;
                }
            }
            if(records.Length==0){Empty(root,"暂无操作记录","完成扫描或清理后，可在这里查看结果摘要。");return;}
            var lines=Stack();Add(root,Card(lines,18));
            foreach(var record in records){
                var parts=record.Split('\t');if(parts.Length<2)continue;
                var row=Add(lines,Pad(GridOf(171,-1),0,11,0,11));
                Add(row,Txt(parts[0],13,Muted));Add(row,Wrap(parts[1],13,Ink),1);
                Add(lines,Rule());
            }
        }
        [STAThread] public static int Main(string[] args)
        {
            try{
                var app=new Application();
#if TESTING
                return Test(app,args);
#else
                bool owner;
                using(var mutex=new Mutex(true,@"Local\QingZhouCleaner2.Main",out owner)){
                    if(!owner){MessageBox.Show("青舟清理 2 已在运行，请从任务栏切回已有窗口。","青舟清理 2");return 0;}
                    app.DispatcherUnhandledException+=(s,e)=>{e.Handled=true;MessageBox.Show("操作没有完成。\n"+e.Exception.Message,"青舟清理 2",MessageBoxButton.OK,MessageBoxImage.Warning);};
                    app.Run(new Desk());
                }
                return 0;
#endif
            }catch(Exception ex){
#if TESTING
                Console.Error.WriteLine(ex.ToString());
#else
                MessageBox.Show("程序无法启动。\n"+ex.Message,"青舟清理 2");
#endif
                return 1;
            }
        }
    }
}

