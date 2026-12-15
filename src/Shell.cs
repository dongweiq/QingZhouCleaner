using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Text;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace QingZhou
{
    internal static class Store
    {
        public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"QingZhouCleaner2");
        static string FileAt(string name){return Path.Combine(Dir,name+".txt");}
        public static string[] Read(string name){
            try {return File.ReadAllLines(FileAt(name),Encoding.UTF8);}catch{return new string[0];}
        }
        public static void Save(string name,IEnumerable<string> lines){
            Directory.CreateDirectory(Dir);File.WriteAllLines(FileAt(name),lines,Encoding.UTF8);
        }
        public static int Days {
            get {int d;return Int32.TryParse(Read("days").FirstOrDefault(),out d)&&new[]{1,7,14,30,90}.Contains(d)?d:7;}
            set {Save("days",new[]{value.ToString()});}
        }
        public static void Log(string message){
            try {Save("history",new[]{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"\t"+Clean(message)}.Concat(Read("history")).Take(200));}
            catch{}
        }
        static string Clean(string s){return (s??"").Replace("\r"," ").Replace("\n"," ").Replace("\t"," ");}
        public static List<Entry> Tracked(){
            return Read("tracked").Select(l=>l.Split('\t')).Where(t=>t.Length==3).Select(t=>new Entry{Key=t[0],Name=t[1],Path=t[2]}).ToList();
        }
        public static void Track(Entry e){
            Save("tracked",new[]{e}.Concat(Tracked().Where(t=>t.Key!=e.Key)).Take(200)
                .Select(t=>Clean(t.Key)+"\t"+Clean(t.Name)+"\t"+Clean(t.Path)));
        }
        public static Dictionary<string,string> Custom(){
            var map=new Dictionary<string,string>();
            foreach(string l in Read("folders")) {
                var pair=l.Split('\t');
                if(pair.Length==2 && new[]{"微信","企业微信","飞书"}.Contains(pair[0]) && Scan.FixedPath(pair[1]))map[pair[0]]=pair[1];
            }return map;
        }
        public static void SetCustom(string app,string path){
            var map=Custom(); if(path==null)map.Remove(app);else map[app]=path;
            Save("folders",map.Select(k=>k.Key+"\t"+k.Value));
        }
    }
    internal class Outcome{
        public int Done,Skipped; public long Bytes;
    }
    internal static partial class Shell
    {
        // On x64 SHQUERYRBINFO has four padding bytes before the two 64-bit counters.
        [StructLayout(LayoutKind.Sequential)]
        struct BinInfo {public uint cbSize;public long Bytes,Count;}
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern int SHQueryRecycleBin(string root,ref BinInfo info);
        public static long BinSize(){
            try {var data=new BinInfo{cbSize=(uint)Marshal.SizeOf(typeof(BinInfo))};
                if(SHQueryRecycleBin(null,ref data)==0)return data.Bytes;}catch{}
            return 0;
        }
        static void Run(string exe,string args) {
            Process.Start(new ProcessStartInfo(exe,args){UseShellExecute=true,WorkingDirectory=Environment.SystemDirectory});
        }
        public static void Settings(){Run("ms-settings:appsfeatures","");}
        public static void Cleanup(){
            var path=Path.Combine(Environment.SystemDirectory,"cleanmgr.exe");
            if(File.Exists(path))Run(path,"/d "+Path.GetPathRoot(Scan.Win).Substring(0,1));
            else Run("ms-settings:storagesense","");
        }
        public static void Bin(){Run(Path.Combine(Scan.Win,"explorer.exe"),"shell:RecycleBinFolder");}
        public static void Locate(string path){
            if(!Directory.Exists(path)&&!File.Exists(path))throw new IOException("该路径已不存在，请重新扫描。");
            Run(Path.Combine(Scan.Win,"explorer.exe"),"/select,\""+path+"\"");
        }
        public static void Uninstall(Entry app)
        {
            var fresh=Installed().FirstOrDefault(x=>x.Key==app.Key && x.Name==app.Name && x.Action==app.Action);
            if(fresh==null)throw new IOException("安装信息已变化，请刷新列表。");
            Store.Track(fresh);
            if(Scan.FixedPath(fresh.Action)){
                Process.Start(new ProcessStartInfo(fresh.Action){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(fresh.Action)});
            }
            else if(app.Action!=null) Run(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),"/x "+fresh.Action);
            else Settings();
            Store.Log("已打开卸载界面  ·  "+app.Name);
        }
        // Only offer a plain, interactive uninstaller. Do not parse arbitrary shell or silent arguments.
        internal static string UninstallPath(string command,string location){
            string p=command.Trim().Trim('"');
            if(!Scan.FixedPath(p) || p.IndexOf('"')!=-1 || p.IndexOf(':',2)>=0 || !File.Exists(p))return null;
            if(!Regex.IsMatch(Path.GetFileName(p),@"^(?:unins\d+|uninstall(?:er)?|uninst|uninstall [^\\/:*?""<>|]+)\.exe$",RegexOptions.IgnoreCase))return null;
            string parent=Path.GetDirectoryName(p);
            if(!Scan.Same(p,Path.GetFullPath(p))||!Scan.Plain(parent) || (File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return null;
            if(Scan.Under(p,Scan.Win) || Scan.Under(p,Path.GetTempPath()))return null;
            if(!new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Path.Combine(Scan.Local,"Programs")}.Any(baseDir=>Scan.Under(p,baseDir) && !Scan.Same(baseDir,parent))
                && (!Scan.FixedPath(location) || !Scan.Same(location,parent) || Directory.GetParent(parent)==null))return null;
            return p;
        }
        static string Field(RegistryKey k,string name){return Convert.ToString(k.GetValue(name,"")).Trim();}
        public static List<Entry> Installed(){
            const string uninstall=@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
            var rows=new List<Entry>();
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var hive in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})
            foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})try{
                using(var parent=RegistryKey.OpenBaseKey(hive,view))
                using(var key=parent.OpenSubKey(uninstall)){
                    if(key==null)continue;
                    foreach(string sub in key.GetSubKeyNames())try{
                        using(var k=key.OpenSubKey(sub)){
                            if(k==null)continue;
                            string name=Field(k,"DisplayName"), publisher=Field(k,"Publisher");
                            string command=Field(k,"UninstallString");
                            bool msi=Field(k,"WindowsInstaller")=="1" && Regex.IsMatch(sub,@"^\{[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}\}$");
                            if(name=="" || (!msi&&command=="") || Field(k,"SystemComponent")=="1" || Field(k,"NoRemove")=="1"
                               || Field(k,"ParentKeyName")!="" || Regex.IsMatch(Field(k,"ReleaseType"),"Update|Hotfix",RegexOptions.IgnoreCase))continue;
                            string location=Field(k,"InstallLocation").Trim('"').TrimEnd('\\');
                            long kb; if(!long.TryParse(Field(k,"EstimatedSize"),out kb)||kb<0||kb>Int32.MaxValue)kb=0;
                            var version=Field(k,"DisplayVersion");
                            DateTime date;
                            string reported=DateTime.TryParseExact(Field(k,"InstallDate"),"yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out date)?"安装于 "+date.ToString("yyyy-MM-dd"):"";
                            string direct=msi?sub:UninstallPath(command,location);
                            if(location=="" && Scan.FixedPath(direct))location=Path.GetDirectoryName(direct);
                            if(!seen.Add(name+"|"+version+"|"+publisher))continue;
                            rows.Add(new Entry{Kind=Kind.App,Name=name,Key=hive+"|"+sub,Note=String.Join("   ·   ",new[]{publisher,version,reported}.Where(s=>s!="")),
                                Action=direct,Path=location,Size=kb*1024});
                        }
                    }catch{}
                }
            }catch{}
            return rows.OrderByDescending(e=>e.Size).ThenBy(e=>e.Name).ToList();
        }
        static string Stem(string name){return Regex.Replace(name.ToLowerInvariant(),@"[^\p{L}\p{Nd}]","");}
        internal static bool SpecificName(string name){
            string stem=Stem(name);
            return name.Length<=100 && stem.Length>=3 && name.IndexOfAny(Path.GetInvalidFileNameChars())<0 && !name.EndsWith(".")
                && !new[]{"windows","microsoft","google","tencent","commonfiles","temp","programs","packages","adobe","apple","intel","nvidia","amd","cache","logs","system","system32","windowsapps","packagecache","appdata","applicationdata","data","fonts","shared","common","microsoftshared","internetexplorer","windowsdefender","users","documents","downloads"}.Contains(stem);
        }
        public static IEnumerable<string> Candidates(Entry app,List<Entry> installed){
            var dirs=new List<string>();
            string name=app.Name.Trim();
            if(!SpecificName(name))yield break;
            string stem=Stem(name);
            foreach(var baseDir in new[]{Scan.Local,Scan.Roam,Path.Combine(Scan.Local,"Programs"),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)}){
                dirs.Add(Path.Combine(baseDir,name));
                if(Scan.FixedPath(app.Path) && Scan.Under(app.Path,baseDir) && Stem(Path.GetFileName(app.Path))==stem)dirs.Add(app.Path);
            }
            foreach(string p in dirs.Distinct(StringComparer.OrdinalIgnoreCase)){
                if(!Scan.Plain(p) || !Scan.Same(Scan.Normal(p),p) || Scan.Under(Scan.Base,p) || Scan.Under(p,Store.Dir))continue;
                if(installed.Any(x=> (Scan.FixedPath(x.Path)&&(Scan.Under(x.Path,p)||Scan.Under(p,x.Path))) || Stem(x.Name).StartsWith(stem)))continue;
                yield return p;
            }
        }
        // Use the Windows Shell on an STA thread. No permanent delete fallback for personal data.
        [ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileOperation{
            void Advise(IntPtr sink,out uint cookie);
            void Unadvise(uint cookie);
            void SetOperationFlags(uint flags);
            void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)]string msg);
            void SetProgressDialog(IntPtr dlg);
            void SetProperties(IntPtr array);
            void SetOwnerWindow(IntPtr owner);
            void ApplyPropertiesToItem(IntPtr item);
            void ApplyPropertiesToItems(IntPtr items);
            void RenameItem(IntPtr item,IntPtr name,IntPtr sink);
            void RenameItems(IntPtr items,IntPtr name);
            void MoveItem(IntPtr item,IntPtr dst,IntPtr name,IntPtr sink);
            void MoveItems(IntPtr items,IntPtr dst);
            void CopyItem(IntPtr item,IntPtr dst,IntPtr name,IntPtr sink);
            void CopyItems(IntPtr items,IntPtr dst);
            void DeleteItem(IntPtr item,IntPtr sink);
            void DeleteItems(IntPtr items);
            void NewItem(IntPtr dst,uint attr,IntPtr name,IntPtr template,IntPtr sink);
            void PerformOperations();
            [return:MarshalAs(UnmanagedType.Bool)] bool GetAnyOperationsAborted();
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
        static extern void SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,out IntPtr item);
        static bool Recycle(List<Entry> files,IntPtr owner,bool queueOnly=false)
        {
            var op=(IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3ad05575-8857-4850-9277-11b85bdb8e09")));
            try{
                Guid iid=new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
                op.SetOwnerWindow(owner);
                // RECYCLEONDELETE, ADDUNDORECORD, WANTNUKEWARNING, ALLOWUNDO, SILENT, NOERRORUI.
                op.SetOperationFlags(0x00080000|0x20000000|0x4000|0x40|0x4|0x400);
                int queued=0;
                foreach(var f in files){
                    IntPtr item=IntPtr.Zero;
                    try{SHCreateItemFromParsingName(f.Path,IntPtr.Zero,ref iid,out item);op.DeleteItem(item,IntPtr.Zero);queued++;}
                    catch(COMException){}finally{if(item!=IntPtr.Zero)Marshal.Release(item);}
                }
                if(queueOnly)return queued==files.Count;
                if(queued==0)return false;
                op.PerformOperations();
                return !op.GetAnyOperationsAborted();
            }finally{Marshal.FinalReleaseComObject(op);}
        }
#if TESTING
        internal static bool QueueTest(Entry f){return Recycle(new List<Entry>{f},IntPtr.Zero,true);}
#endif
        internal static bool Valid(Entry file,bool permanent)
        {
            if(!file.Selectable || file.Items!=null || (permanent&&file.Kind!=Kind.Cache))return false;
            var f=new FileInfo(file.Path);
            if(!f.Exists|| f.Length!=file.Size || f.LastWriteTimeUtc.Ticks!=file.Stamp || !Scan.CanTouch(f)
               || !Scan.Plain(f.DirectoryName) || !Scan.Under(f.FullName,file.Root))return false;
            if((file.Kind==Kind.Large || file.Kind==Kind.Duplicate) && !Scan.LargeAllowed(f))return false;
            if(file.Kind==Kind.Duplicate && !Copies.Verify(file))return false;
            return true;
        }
        static bool FileFailure(Exception e){
            return e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException
                || e is ArgumentException || e is NotSupportedException;
        }
        public static bool Destination(string dir){
            return !String.IsNullOrWhiteSpace(dir) && Directory.Exists(dir) && Scan.Plain(dir)
                && !Scan.Protected(Scan.Normal(dir)+"\\");
        }
        public static Outcome Move(List<Entry> selected,string dir,Action<string> progress){
            if(!Destination(dir))throw new IOException("请选择普通本地文件夹，避开系统目录和链接。");
            var result=new Outcome();int i=0;
            foreach(var e in selected){
                progress("移动文件  "+(++i)+" / "+selected.Count+"    "+e.Name);
                try{
                    if(e.Kind!=Kind.Large || !Valid(e,false) || !Destination(dir))continue;
                    var to=Path.Combine(dir,Path.GetFileName(e.Path));
                    if(File.Exists(to)||Directory.Exists(to))continue;
                    // File.Move never replaces an existing target, including one created after the check.
                    File.Move(e.Path,to);
                    if(!File.Exists(e.Path)&&new FileInfo(to).Length==e.Size){result.Done++;result.Bytes+=e.Size;}
                }catch(Exception ex){if(!FileFailure(ex))throw;}
            }
            result.Skipped=selected.Count-result.Done;
            return result;
        }

        public static Outcome Remove(List<Entry> selected,bool permanent,IntPtr owner,Action<string> progress){
            var result=new Outcome();
            var timer=Stopwatch.StartNew();
            bool go=true;
            var targets=new HashSet<string>(selected.Select(e=>e.Path),StringComparer.OrdinalIgnoreCase);
            if(selected.Any(e=>e.Keeper!=null && targets.Contains(e.Keeper.Path)))
                throw new IOException("保留的副本不能加入删除队列。");
            for(int i=0;i<selected.Count&&go;i+=256){
                var batch=new List<Entry>();
                var locks=new Dictionary<Entry,FileStream>();
                try{
                    for(int j=i;j<Math.Min(i+256,selected.Count);j++)try{
                        var e=selected[j];
                        if(e.Kind==Kind.Duplicate){
                            if(permanent || e.Keeper==null)continue;
                            if(!locks.ContainsKey(e.Keeper)){
                                progress("重新核对保留文件    "+e.Keeper.Name);
                                locks[e.Keeper]=Copies.LockKeeper(e.Keeper);
                            }
                        }
                        if(!Valid(e,permanent))continue;
                        if(permanent){File.Delete(e.Path);result.Done++;result.Bytes+=e.Size;}
                        else batch.Add(e);
                    }catch(Exception ex){if(!FileFailure(ex))throw;}
                    if(batch.Count>0){
                        try{go=Recycle(batch,owner);}catch(COMException){go=false;}
                        foreach(var e in batch)if(!File.Exists(e.Path)){result.Done++;result.Bytes+=e.Size;}
                    }
                }finally{foreach(var handle in locks.Values)handle.Dispose();}
                if(timer.ElapsedMilliseconds>120){progress("正在处理   "+Math.Min(i+256,selected.Count).ToString("N0")+" / "+selected.Count.ToString("N0"));timer.Restart();}
            }
            result.Skipped=selected.Count-result.Done;return result;
        }
    }
    internal class SystemStats
    {
        [StructLayout(LayoutKind.Sequential)]struct Memory{
            public uint Length,Load;
            public ulong Total,Available,Page,FreePage,Virtual,FreeVirtual,Extended;
        }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory data);
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out ulong idle,out ulong kernel,out ulong user);
        ulong idle,total;
        public double Cpu=-1,Ram=-1;
        public long Total,Used;
        public void Sample(){
            ulong i,k,u;
            if(GetSystemTimes(out i,out k,out u)){
                if(total>0 && k+u>total)Cpu=Math.Max(0,Math.Min(100,100.0*(1.0-(double)(i-idle)/(k+u-total))));
                idle=i;total=k+u;
            }
            Memory m=new Memory{Length=(uint)Marshal.SizeOf(typeof(Memory))};
            if(GlobalMemoryStatusEx(ref m)&&m.Total>0){Total=(long)m.Total;Used=Total-(long)m.Available;Ram=100.0*Used/Total;}
        }
    }
}

