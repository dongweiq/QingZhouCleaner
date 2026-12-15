using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace QingZhou
{
    internal enum Kind { Cache, Personal, Large, Leftover, System, Bin, Folder, File, App, Duplicate }
    internal class Entry
    {
        public string Path, Root, Name, Note, Action, Key;
        public Kind Kind;
        public long Size, Stamp;
        public bool Selected,Partial;
        public Entry Keeper;
        public string Digest;
        public List<Entry> Items;
        public bool Selectable { get { return Items != null ? Kind==Kind.Cache && Items.Count>0 : Kind==Kind.Cache || Kind==Kind.Personal || Kind==Kind.Large || Kind==Kind.Leftover || Kind==Kind.Duplicate && Keeper!=null; } }
    }
    internal class Result
    {
        public List<Entry> Rows = new List<Entry>();
        public int Skipped;
        public long Count;
        public string Target;
        public DateTime Time = DateTime.Now;
        public long Bytes { get { return Rows.Sum(e=>e.Size); } }
        public IEnumerable<Entry> Files { get { return Rows.SelectMany(e=>e.Items ?? new List<Entry>{e}); } }
    }
    internal partial class Scan
    {
        public CancellationToken Token;
        public Action<string> Report;
        public Result Data = new Result();
        private readonly Stopwatch watch = Stopwatch.StartNew();
        private readonly HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Roam = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Win = Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Base = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        public int Days;
        private long cutoff;
        public Scan(CancellationToken token, Action<string> report, int days)
        {
            Token=token; Report=report; Days=days;
            cutoff=DateTime.UtcNow.AddDays(-days).Ticks;
        }
        public static string At(string root,string sub) {return Path.Combine(root,sub);}
        public static string Normal(string path) {return Path.GetFullPath(path).TrimEnd('\\');}
        public static bool Same(string a,string b) {return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        public static bool Under(string path,string root)
        {
            if(String.IsNullOrWhiteSpace(root))return false;
            return Same(path.TrimEnd('\\'),root.TrimEnd('\\')) || path.StartsWith(root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
        }
        public static bool FixedPath(string path)
        {
            try {return path!=null && path.Length>=3 && path[1]==':' && path[2]=='\\' && new DriveInfo(path.Substring(0,3)).DriveType==DriveType.Fixed;}
            catch {return false;}
        }
        // Do not follow junctions, links or cloud placeholders, including those higher up the path.
        public static bool Plain(string path)
        {
            if(!FixedPath(path)) return false;
            try {
                for(DirectoryInfo p=new DirectoryInfo(path);p!=null;p=p.Parent)
                    if((p.Attributes & (FileAttributes.ReparsePoint|FileAttributes.Offline))!=0) return false;
                return true;
            } catch {return false;}
        }
        public static IEnumerable<string> Children(string path)
        {
            try { if(Plain(path))return Directory.GetDirectories(path).Where(Plain).ToArray(); }
            catch {}
            return new string[0];
        }
        public static IEnumerable<DriveInfo> Drives()
        {
            foreach(DriveInfo d in DriveInfo.GetDrives())if(d.DriveType==DriveType.Fixed && d.IsReady)yield return d;
        }
        public void Pulse(string path)
        {
            Token.ThrowIfCancellationRequested();
            if(watch.ElapsedMilliseconds>180){
                watch.Restart(); Report(String.Format("已检查 {0:N0} 个文件    ·    {1}",Data.Count,path));
            }
        }
        public static bool CanTouch(FileInfo f)
        {
            return (f.Attributes & (FileAttributes.ReparsePoint|FileAttributes.System|FileAttributes.ReadOnly|FileAttributes.Offline|FileAttributes.Hidden|FileAttributes.Encrypted))==0
                && !Same(f.FullName,ProcessPath) && !Under(f.FullName,Store.Dir)
                && !Ext(f.Name,".db .db3 .sqlite .sqlite3 .edb .vhd .vhdx .sys .drv .reg .pst .ost .kdbx .lnk .pfx .pem .key .wallet")
                && !f.Name.EndsWith("-wal",StringComparison.OrdinalIgnoreCase) && !f.Name.EndsWith("-shm",StringComparison.OrdinalIgnoreCase);
        }
        static readonly string ProcessPath=System.Reflection.Assembly.GetExecutingAssembly().Location;
        public static bool Ext(string name,string types)
        {
            string ext=Path.GetExtension(name);
            return ext.Length>1 && (" "+types+" ").IndexOf(" "+ext+" ",StringComparison.OrdinalIgnoreCase)>=0;
        }
        public const string Movies=".mp4 .mov .avi .wmv .mkv .m4v .flv .webm .3gp .ts .mpg .m2ts .rmvb";
        public const string Archives=".zip .7z .rar .gz .tar .bz2 .xz .iso .cab .tgz .dmg";
        public const string Documents=".pdf .doc .docx .ppt .pptx .xls .xlsx .csv .txt .wps .et .dps .psd .ai .epub .md";
        public const string Media=".jpeg .jpg .gif .png .webp .bmp .heic .raw .tif .tiff .dng .mp3 .wav .ogg .aac .m4a .flac .wma";
        static readonly string[] protectedRoots = new[]{Win,Common,Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Local,Roam,At(Home,@"AppData"), Store.Dir};
        public static bool Protected(string p)
        {
            return protectedRoots.Any(s=>Under(p,s)) || p.IndexOf(@"\$Recycle.Bin\",StringComparison.OrdinalIgnoreCase)>=0
                || p.IndexOf(@"\System Volume Information\",StringComparison.OrdinalIgnoreCase)>=0
                || p.IndexOf(@"\WindowsApps\",StringComparison.OrdinalIgnoreCase)>=0
                || p.IndexOf(@"\Program Files\",StringComparison.OrdinalIgnoreCase)>=0
                || p.IndexOf(@"\Program Files (x86)\",StringComparison.OrdinalIgnoreCase)>=0
                || p.IndexOf(@"\ProgramData\",StringComparison.OrdinalIgnoreCase)>=0
                || p.IndexOf(@"\AppData\",StringComparison.OrdinalIgnoreCase)>=0
                || p.IndexOf(@"\Windows\",StringComparison.OrdinalIgnoreCase)>=0;
        }
        public static bool LargeAllowed(FileInfo f) {
            if(Protected(f.FullName))return false;
            // User downloads commonly include large standalone installers.
            if(Ext(f.Name,".exe .msi .msix .appx"))
                return Under(f.FullName,At(Home,"Downloads")) || Under(f.FullName,Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory))
                    || f.FullName.IndexOf(@"\Downloads\",StringComparison.OrdinalIgnoreCase)>=0;
            return (!Same(f.DirectoryName,Path.GetPathRoot(f.FullName)) || Ext(f.Name,Movies+" "+Media+" "+Archives+" "+Documents))
                && !Ext(f.Name,".dll .com .dat .bin .msi .ocx .bat .ps1 .cmd .js .exe .ini .cfg .config .json .bak .mdf .dbf .dbx .vmdk .vdi .pak .lib .so .pdb .sav .manifest .xml .wim .esd .msp .lock .ldb .jar .class .idx .res .appx .msix");
        }
        internal static Entry FileRow(FileInfo f,string root) {
            var reason=!CanTouch(f)?"文件属性或格式受保护":Protected(f.FullName)?"系统或应用目录，请用专清或卸载功能":!LargeAllowed(f)?"程序组件或特殊格式":"";
            var e=Leaf(f,reason==""?Kind.Large:Kind.File,root);
            e.Note=reason;
            return e;
        }
        static bool IgnoreFolder(string s) {return Same(s,"$Recycle.Bin") || Same(s,"System Volume Information");}
        // Enumerate in the worker and aggregate as we go, without retaining a whole disk tree.
        long Walk(DirectoryInfo dir,Action<FileInfo> visit,bool breakdown=false,int depth=0,bool userFiles=false)
        {
            Pulse(dir.FullName); long total=0;
            if(depth>256){ Data.Skipped++;return 0;}
            try {
                foreach(var info in dir.EnumerateFileSystemInfos()){
                    Token.ThrowIfCancellationRequested();
                    try{
                        FileAttributes a=info.Attributes;
                        if((a & (FileAttributes.ReparsePoint|FileAttributes.Offline))!=0){Data.Skipped++;continue;}
                        var sub=info as DirectoryInfo;
                        long n;
                        if(sub!=null){
                            if(IgnoreFolder(sub.Name) || (userFiles && Protected(sub.FullName+"\\")))continue;
                            n=Walk(sub,visit,false,depth+1,userFiles);
                        }else{
                            FileInfo f=(FileInfo) info; n=f.Length;Data.Count++;
                            if((Data.Count & 511)==0) Pulse(dir.FullName);
                            if(visit!=null)visit(f);
                        }
                        total+=n;
                        if(breakdown)Data.Rows.Add(sub==null ? FileRow((FileInfo)info,Data.Target) : new Entry{Kind=Kind.Folder,Path=info.FullName,Name=info.Name,Size=n});
                    }
                    catch(OperationCanceledException){throw;}
                    catch(Exception ex){if(!FileError(ex))throw;Data.Skipped++;}
                }
            } catch(OperationCanceledException){throw;}
              catch(Exception ex){if(!FileError(ex))throw;Data.Skipped++;}
            return total;
        }
        static bool FileError(Exception ex) {return ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is ArgumentException || ex is NotSupportedException;}
        public static Entry Leaf(FileInfo f,Kind kind,string root)
        {
            return new Entry{Path=f.FullName,Name=f.Name,Size=f.Length,Stamp=f.LastWriteTimeUtc.Ticks,Root=root,Kind=kind};
        }
        public Result Disk(string root,long minimum,bool personalOnly=false)
        {
            if(!Plain(root))throw new IOException("目录无法读取，或位于链接、云端或非本地固定磁盘。");
            Data.Target=root;
            if(minimum<=0) Walk(new DirectoryInfo(root),null,true);
            else Walk(new DirectoryInfo(root),f=>{
                if(f.Length>=minimum)Data.Rows.Add(FileRow(f,root));
            },false,0,personalOnly);
            Data.Rows.Sort((a,b)=>b.Size.CompareTo(a.Size)); return Data;
        }
        void Group(string name,string tip,Kind kind,string path,Func<FileInfo,bool> filter=null)
        {
            if(String.IsNullOrEmpty(path) || !FixedPath(path))return;
            path=Normal(path);
            var group=Data.Rows.FirstOrDefault(e=>e.Name==name);
            if(kind==Kind.System && group==null){
                group=new Entry{Kind=kind,Name=name,Note=tip,Path=path,Items=new List<Entry>()};Data.Rows.Add(group);
            }
            try{
                if((File.GetAttributes(path)&FileAttributes.Directory)==0)return;
            }catch(FileNotFoundException){return;}catch(DirectoryNotFoundException){return;}
             catch(Exception ex){if(!FileError(ex))throw;Data.Skipped++;if(group!=null)group.Partial=true;return;}
            if(!Plain(path)){ Data.Skipped++;if(group!=null)group.Partial=true;return;}
            var entries=new List<Entry>();
            int before=Data.Skipped;
            long bytes=Walk(new DirectoryInfo(path),kind==Kind.System ? null : (Action<FileInfo>)(f=>{
                if(!CanTouch(f) || f.LastWriteTimeUtc.Ticks>cutoff && kind!=Kind.Leftover || (filter!=null && !filter(f))) return;
                if(kind==Kind.Cache && Ext(f.Name,Movies+" "+Media+" "+Archives+" "+Documents+" .exe .dll .msi .bat .cmd .ps1 .vbs .ocx .com .dwg .bak .asd .wbk .tmpdoc .rtf .odt .ods .odp .pages .numbers .keynote .eml .msg .vsdx .indd .svg .sql .mdf .save .sav .vcard .vcf .html .mhtml"))return;
                if(kind==Kind.Personal && !Ext(f.Name,Movies+" "+Media+" "+Archives+" "+Documents))return;
                if(seen.Add(f.FullName))entries.Add(Leaf(f,kind,path));
            }));
            if(group!=null && Data.Skipped>before)group.Partial=true;
            if(kind!=Kind.System) bytes=entries.Sum(e=>e.Size);
            if(bytes==0 && entries.Count==0)return;
            if(group==null){
                group=new Entry{Kind=kind,Name=name,Note=tip,Path=path,Items=new List<Entry>()}; Data.Rows.Add(group);
            }
            group.Items.AddRange(entries); group.Size+=bytes;
        }
        public Result Junk(bool includeApps)
        {
            string temp=Path.GetTempPath().TrimEnd('\\');
            Group("用户临时文件","应用运行时产生的临时文件",Kind.Cache,At(Local,"Temp"));
            if(!Same(temp,At(Local,"Temp")) && Same(Path.GetFileName(temp),"Temp") && !Same(temp,At(Win,"Temp")))
                Group("用户临时文件","应用运行时产生的临时文件",Kind.Cache,temp);
            Group("Windows 临时文件","系统临时目录中的旧文件",Kind.Cache,At(Win,"Temp"));
            Group("应用崩溃转储","用于诊断程序异常的转储",Kind.Cache,At(Local,"CrashDumps"),f=>Ext(f.Name,".dmp .mdmp .hdmp"));
            Group("图形着色器缓存","DirectX 会按需重建",Kind.Cache,At(Local,"D3DSCache"));
            foreach(string dir in new[]{Local,Common})foreach(string sub in new[]{"ReportArchive","ReportQueue","Temp"})
                Group("Windows 错误报告","系统的诊断记录",Kind.Cache,At(dir,@"Microsoft\Windows\WER\"+sub));
            foreach(var profile in Children(At(Local,@"Mozilla\Firefox\Profiles")))
                Group("Firefox 缓存","网页缓存，不含历史、书签和登录信息",Kind.Cache,At(profile,"cache2"));
            foreach(string browser in new[]{@"Microsoft\Edge",@"Google\Chrome",@"BraveSoftware\Brave-Browser"}){
                string label=browser.Contains("Edge")?"Microsoft Edge":browser.Contains("Brave")?"Brave":"Google Chrome";
                foreach(var profile in Children(At(Local,browser+@"\User Data")).Where(p=>Path.GetFileName(p)=="Default" || Path.GetFileName(p).StartsWith("Profile ")))
                    foreach(string sub in new[]{"Cache","Code Cache","GPUCache"})
                        Group(label+" 缓存","不含登录信息、书签和浏览历史",Kind.Cache,At(profile,sub));
            }
            Group("Windows 更新下载缓存","下载目录占用，实际可清理量由 Windows 判断",Kind.System,At(Win,@"SoftwareDistribution\Download"));
            Group("传递优化缓存","由 Windows 磁盘清理管理",Kind.System,At(Win,@"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache"));
            Group("传递优化缓存","由 Windows 磁盘清理管理",Kind.System,At(Common,@"Microsoft\Windows\DeliveryOptimization\Cache"));
            long bin=Shell.BinSize();
            if(bin>0)Data.Rows.Add(new Entry{Name="回收站",Kind=Kind.Bin,Note="可在回收站中还原或彻底删除",Size=bin,Items=new List<Entry>()});
            if(includeApps) AppCache(true);
            return Finish();
        }
        Result Finish(){
            foreach(var row in Data.Rows){
                if(row.Items!=null)row.Items.Sort((a,b)=>b.Size.CompareTo(a.Size));
                if(row.Kind==Kind.System && row.Partial)row.Note="部分目录受限，请在 Windows 中检查";
                else if(row.Kind==Kind.System && row.Size==0)row.Note="未发现下载文件，可通过 Windows 检查系统清理项";
            }
            Data.Rows=Data.Rows.OrderBy(e=>e.Kind).ThenByDescending(e=>e.Size).ToList();return Data;
        }
        public Result AppCache(bool cacheOnly=false)
        {
            foreach(string root in new[]{At(Roam,@"Tencent\WeChat"),At(Roam,@"Tencent\xwechat"),At(Local,@"Tencent\WeChat")}) {
                foreach(string name in new[]{"log",@"radium\cache",@"radium\WmpfCache","Cache","GPUCache"})
                    Group("微信 · 缓存和日志","程序日志与页面缓存",Kind.Cache,At(root,name));
            }
            foreach(string root in new[]{At(Roam,@"Tencent\WXWork"),At(Local,@"Tencent\WXWork"),At(Local,"WXWork")})
                CacheFolders(root,"企业微信");
            foreach(string shelf in new[]{Roam,Local})
                foreach(string sub in new[]{"Feishu","Lark","LarkShell",@"ByteDance\Feishu",@"ByteDance\LarkShell"}){
                    var dir=At(shelf,sub);
                    CacheFolders(dir,"飞书"); ProfileCache(At(dir,"User Data"),"飞书");
                    ProfileCache(At(dir,"sdk_storage"),"飞书");
                }
            var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase){Docs,Home};
            foreach(var d in Drives())roots.Add(d.Name);
            try{
                string configured=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Tencent\WeChat","FileSavePath","") as string;
                if(FixedPath(configured))roots.Add(configured);
            }catch{}
            foreach(string parent in roots){
                foreach(string sub in new[]{"xwechat_files","WeChat Files","WXWork","WeCom","WeChatWork","Feishu","飞书下载","企业微信"}){
                    string dir=Same(Path.GetFileName(parent),sub)?parent:At(parent,sub);
                    if(Directory.Exists(dir))AppRoot(dir,sub=="WXWork"||sub=="WeCom"||sub=="WeChatWork"||sub=="企业微信"?"企业微信":(sub=="Feishu"||sub=="飞书下载"?"飞书":"微信"),cacheOnly);
                }
            }
            foreach(var pair in Store.Custom()) AppRoot(pair.Value,pair.Key,cacheOnly);
            return Finish();
        }
        void CacheFolders(string root,string app)
        {
            if(!Directory.Exists(root))return;
            foreach(var sub in new[]{"Cache","Code Cache","GPUCache","log","logs","DawnCache","ShaderCache","Temp",@"Service Worker\CacheStorage"})
                Group(app+" · 缓存和日志","可重新生成的缓存及运行日志",Kind.Cache,At(root,sub));
        }
        void ProfileCache(string root,string app)
        {
            CacheFolders(root,app);
            foreach(var p in Children(root)) CacheFolders(p,app);
        }
        internal void AppRoot(string root,string app,bool cacheOnly)
        {
            if(!Plain(root))return;
            if(app=="飞书" && !cacheOnly && Same(Path.GetFileName(root),"飞书下载"))Group("飞书 · 下载文件","个人文件，请先备份",Kind.Personal,root);
            foreach(var p in Children(root).Where(p=>!new[]{"backup","backupfiles","db_storage","all_users","all users","msg","msgattach"}.Contains(Path.GetFileName(p).ToLowerInvariant())).Concat(new[]{root})){
                if(app=="微信"){
                    foreach(string sub in new[]{@"FileStorage\Cache",@"FileStorage\Temp","cache","temp"})
                        Group("微信 · 缓存和日志","缓存及临时数据，不含聊天数据库",Kind.Cache,At(p,sub));
                    if(!cacheOnly){
                        foreach(string sub in new[]{@"FileStorage\File",@"msg\file"})
                            Group("微信 · 聊天文件","原始附件可能无法再次下载",Kind.Personal,At(p,sub));
                        foreach(string sub in new[]{@"FileStorage\Video",@"FileStorage\Image",@"msg\video",@"msg\attach"})
                            Group("微信 · 图片与视频","聊天媒体可能无法再次下载",Kind.Personal,At(p,sub));
                    }
                }else{
                    CacheFolders(p,app);
                    if(!cacheOnly)foreach(string sub in new[]{"File","Files","Download","Downloads","Video","Image",@"FileStorage\File","FileCache"})
                        Group(app+" · 接收文件","原始附件可能无法再次下载",Kind.Personal,At(p,sub));
                }
            }
            if(app=="飞书") ProfileCache(At(root,"User Data"),app);
        }
        public Result Remains()
        {
            var apps=Shell.Installed();
            foreach(var app in Store.Tracked()){
                Pulse(app.Name);
                if(apps.Any(a=>a.Key==app.Key||Same(a.Name,app.Name)))continue;
                foreach(string dir in Shell.Candidates(app,apps))
                    Group(app.Name+" · 疑似残留","已不在已安装列表中，仍可能含设置或个人文件",Kind.Leftover,dir);
            }
            return Finish();
        }
    }
}

