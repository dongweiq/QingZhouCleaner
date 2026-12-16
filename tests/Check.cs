using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace QingZhou
{
    internal partial class Desk
    {
        static void Assert(bool ok,string name){
            if(!ok)throw new Exception("FAIL "+name);
            Console.WriteLine("PASS "+name);
        }
        static Scan Probe(){return new Scan(CancellationToken.None,s=>{},7);}
        static void Snapshot(Desk w,string name){
            w.UpdateLayout();w.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
            var bmp=new RenderTargetBitmap((int)w.ActualWidth,(int)w.ActualHeight,96,96,PixelFormats.Pbgra32);
            bmp.Render(w);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(Path.Combine(Scan.Base,name+".png")))encoder.Save(f);
        }
        static void Fixture(){
            var sandbox=Directory.CreateDirectory(Path.Combine(Scan.Base,"fixture-"+Guid.NewGuid().ToString("N")));
            var sub=sandbox.CreateSubdirectory("资料");
            string a=Path.Combine(sub.FullName,"样例.txt"), b=Path.Combine(sandbox.FullName,"临时.tmp");
            File.WriteAllText(a,"aaa");File.WriteAllText(b,"temp");
            var r=Probe().Disk(sandbox.FullName,0);
            Assert(r.Bytes==7&&r.Count==2&&r.Rows.Count==2,"nested disk size");
            var files=Probe().Disk(sandbox.FullName,3);
            Assert(files.Rows.Count==2&&files.Rows[0].Size==4,"file threshold and ordering");
            var entry=Scan.Leaf(new FileInfo(a),Kind.Personal,sub.FullName);
            Assert(!Shell.Valid(entry,true)&&Shell.Valid(entry,false),"disallow permanent personal deletion");
            Assert(Shell.QueueTest(entry) && File.Exists(a),"prepare and discard Shell recycle operation");
            Assert(Shell.UninstallPath("uninstall.exe /S","")==null,"reject arbitrary uninstaller arguments");
            Assert(!Shell.SpecificName(@"..\Docs")&&!Shell.SpecificName("Microsoft")&&Shell.SpecificName("ExampleApp"),"guard remain search");
            File.AppendAllText(a,"extra");Assert(!Shell.Valid(entry,false),"skip updated file");
            entry=Scan.Leaf(new FileInfo(a),Kind.Cache,Scan.Win);Assert(!Shell.Valid(entry,true),"reject wrong parent");
            var demo=Scan.Leaf(new FileInfo(b),Kind.Cache,sandbox.FullName);
            var outcome=Shell.Remove(new List<Entry>{demo},true,IntPtr.Zero,s=>{});
            Assert(outcome.Done==1 && !File.Exists(b)&&File.Exists(a),"remove only chosen test file");
            Assert(Scan.Protected(Scan.Win)&&Scan.Protected(Scan.Roam),"protected directories");
            var c=new CancellationTokenSource();c.Cancel();bool stopped=false;
            try{new Scan(c.Token,s=>{},7).Disk(sandbox.FullName,0);}catch(OperationCanceledException){stopped=true;}
            Assert(stopped,"scan cancellation");
            var cache=sub.CreateSubdirectory("cache");
            var msgs=sub.CreateSubdirectory("msg");var docs=msgs.CreateSubdirectory("file");
            var sample=Path.Combine(cache.FullName,"old.tmp");
            var chat=Path.Combine(docs.FullName,"paper.pdf");
            var db=Path.Combine(cache.FullName,"data.db");
            var newCache=Path.Combine(cache.FullName,"new.tmp");
            foreach(var p in new[]{sample,chat,db,newCache}){File.WriteAllText(p,"x");if(p!=newCache)File.SetLastWriteTimeUtc(p,DateTime.UtcNow.AddDays(-30));}
            var appScan=Probe();appScan.AppRoot(sandbox.FullName,"微信",false);
            Assert(appScan.Data.Files.Count()==2&&appScan.Data.Files.Any(e=>e.Kind==Kind.Cache&&e.Path==sample)&&appScan.Data.Files.Any(e=>e.Kind==Kind.Personal&&e.Path==chat),"age filter, DB exclusion and attachment separation");
            var cacheScan=Probe();cacheScan.AppRoot(sandbox.FullName,"微信",true);
            Assert(cacheScan.Data.Files.Single().Path==sample,"home scan excludes attachments");
            foreach(var p in new[]{sample,chat,db,newCache,a})File.Delete(p);
            docs.Delete();msgs.Delete();cache.Delete();sub.Delete();sandbox.Delete();
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool CreateHardLink(string path,string target,IntPtr attrs);
        static void NewFeatures(){
            string root=Path.Combine(Scan.Base,"fixture-"+Guid.NewGuid().ToString("N"));
            var folder=Directory.CreateDirectory(root);
            var dst=folder.CreateSubdirectory("目标");
            var sub=folder.CreateSubdirectory("下载");
            string a=Path.Combine(root,"样例 A.mp4"),b=Path.Combine(sub.FullName,"样例 B.mp4"),c=Path.Combine(root,"样例 C.mp4");
            string d=Path.Combine(root,"相同开头但不同.mp4"),e=Path.Combine(root,"test.dll");
            string h=Path.Combine(root,"hardlink1.pdf"), link=Path.Combine(root,"hardlink2.pdf");
            string destA=Path.Combine(dst.FullName,Path.GetFileName(a)),destB=Path.Combine(dst.FullName,Path.GetFileName(b));
            var paths=new[]{a,b,c,d,e,h,link,destA,destB};
            try{
                byte[] data=new byte[256*1024+9];
                new Random(11).NextBytes(data);
                foreach(string path in new[]{a,b,c,e})File.WriteAllBytes(path,data);
                File.SetLastWriteTimeUtc(a,DateTime.UtcNow.AddDays(-10));
                data[data.Length-1]^=1;File.WriteAllBytes(d,data);
                File.WriteAllText(h,"this is a hardlink");
                bool linked=CreateHardLink(link,h,IntPtr.Zero);
                var fastRoot=folder.CreateSubdirectory("ProgramData");
                var protectedFile=Path.Combine(fastRoot.FullName,"受保护.mp4");
                try{
                    File.WriteAllText(protectedFile,"sample");
                    var fast=Probe().Disk(root,1,true);var full=Probe().Disk(root,1,false);
                    Assert(full.Rows.Any(x=>x.Path==protectedFile&&!x.Selectable) && !fast.Rows.Any(x=>x.Path==protectedFile)
                        && full.Rows.Count(x=>x.Selectable)==fast.Rows.Count(x=>x.Selectable),"fast scan skips protected subtrees only");
                }finally{File.Delete(protectedFile);fastRoot.Delete();}
                var scan=Probe().Duplicates(root,1);
                Assert(scan.Rows.Count==1 && scan.Bytes==data.Length*2,"size + prefix + full hash, exclude protected extensions");
                if(linked)Assert(scan.Skipped>=2,"hardlinks excluded");
                var group=scan.Rows.Single();var survivor=group.Items.Single(x=>x.Keeper==null);
                Assert(survivor.Path==a && !survivor.Selectable && group.Items.Count==3 && !scan.Files.Any(x=>x.Selected),"earliest copy retained; no implicit selection");
                var second=group.Items.Single(x=>x.Path==b);
                second.Selected=true;Copies.Keep(group,second);
                Assert(!second.Selectable && !second.Selected && survivor.Selectable && Shell.Valid(survivor,false),"switch keeper");
                Assert(!Shell.Valid(second,false)&&!Shell.Valid(survivor,true),"never delete keeper or permanently delete a copy");
                using(var handle=Copies.LockKeeper(second)){
                    bool locked=false;
                    try{using(var temp=File.OpenWrite(b)){} }catch(IOException){locked=true;}
                    Assert(locked,"keep file held through operation");
                }
                File.WriteAllBytes(b,data);File.SetLastWriteTimeUtc(b,new DateTime(second.Stamp,DateTimeKind.Utc));
                var kept=Shell.Remove(new List<Entry>{survivor},false,IntPtr.Zero,s=>{});
                Assert(kept.Skipped==1 && File.Exists(a),"skip when keeper content changed at same timestamp");
                Copies.Keep(group,survivor);
                Assert(!Shell.Valid(second,false),"recheck selected full contents");
                var top=Probe().Disk(root,0);
                Assert(top.Rows.Single(x=>x.Path==a).Selectable && !top.Rows.Single(x=>x.Path==e).Selectable,"disk file actions and component protection");
                var q=Probe().Disk(root,1);
                var pick=q.Rows.Where(x=>new[]{a,b,c,e}.Contains(x.Path)).ToList();
                File.WriteAllText(destB,"do not overwrite");File.AppendAllText(c,"extra");
                var move=Shell.Move(pick,dst.FullName,s=>{});
                Assert(move.Done==1 && move.Skipped==3 && File.Exists(destA) && !File.Exists(a) && File.Exists(c) && File.Exists(e),"move only valid chosen files");
                Assert(File.ReadAllText(destB)=="do not overwrite" && File.Exists(b),"destination conflicts skipped");
                Assert(!Shell.Destination(Scan.Win) && !Shell.Destination(Scan.Local),"reject system destinations");
                var changed=Shell.Remove(pick.Where(x=>x.Path==c||x.Path==e).ToList(),false,IntPtr.Zero,s=>{});
                Assert(changed.Done==0 && changed.Skipped==2 && File.Exists(c) && File.Exists(e),"refuse changed or protected batch");
                var stop=new CancellationTokenSource();stop.Cancel();bool canceled=false;
                try{new Scan(stop.Token,s=>{},7).Duplicates(root,1);}catch(OperationCanceledException){canceled=true;}
                Assert(canceled,"duplicate scan cancellation");
            }finally{
                foreach(var ownFile in paths)if(File.Exists(ownFile))File.Delete(ownFile);
                sub.Delete();dst.Delete();folder.Delete();
            }
        }
        static IEnumerable<T> Find<T>(DependencyObject parent) where T:DependencyObject{
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
                var child=VisualTreeHelper.GetChild(parent,i);
                if(child is T)yield return (T)child;
                foreach(var c in Find<T>(child))yield return c;
            }
        }
        static Button FindButton(DependencyObject scope,string label){
            return Find<Button>(scope).First(b=>Find<TextBlock>(b).Any(t=>t.Text==label));
        }
        static void IntroLayouts(Desk w){
            double originalWidth=w.Width;
            foreach(int width in new[]{1170,960}){
                w.Width=width;
                foreach(int n in new[]{1,2,5,6}){
                    // Render the initial card before Navigate can start loading the software list.
                    w.page=n;w.Navigation();w.Render();w.UpdateLayout();
                    var icon=Find<TextBlock>(w.body).First(t=>t.Text==icons[n]);
                    var desc=Find<TextBlock>(w.body).Single(t=>t.Text==intros[n]);
                    double iconRight=icon.TranslatePoint(new Point(icon.ActualWidth,0),w.body).X;
                    int maxLines=width==960?2:1;
                    Assert(desc.TranslatePoint(new Point(),w.body).X>iconRight && desc.ActualHeight<=maxLines*desc.LineHeight+2,
                        "intro layout "+titles[n]+" at "+width);
                }
            }
            w.Width=originalWidth;
        }
        static void Examples(Desk w){
            var root=@"C:\示例资料";
            w.largeRoot=root;
            var sample=new Result{Target=root,Count=1638,Time=new DateTime(2026,12,16,10,28,0)};
            string[] names={"海边旅行 · 原片.mp4","素材备份.zip","会议录像.mp4","照片归档.7z","产品演示.mov","课程资料.pdf"};
            int[] mb={4096,2600,1800,840,502,172};
            for(int i=0;i<names.Length;i++)
                sample.Rows.Add(new Entry{Kind=Kind.Large,Name=names[i],Path=Path.Combine(root,names[i]),Root=root,Size=mb[i]*1048576L});
            w.results[4]=sample;w.Navigate(4);w.UpdateLayout();
            var master=Find<CheckBox>(w.body).Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="全选匹配文件");
            master.IsChecked=true;master.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Assert(sample.Rows.All(t=>t.Selected),"multi-select rows");
            w.UpdateLayout();
            FindButton(w.tray,"清除选择").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!sample.Rows.Any(t=>t.Selected),"clear multi-select");
            sample.Rows[0].Selected=sample.Rows[2].Selected=true;w.refreshList();
            Snapshot(w,"demo-large");
            Assert(FindButton(w.tray,"移动到…").IsEnabled && FindButton(w.tray,"移入回收站").IsEnabled && FindButton(w.body,"删除").IsEnabled,"file actions are enabled");
            var dup=new Result{Target=root,Count=1638,Time=sample.Time};
            foreach(var item in sample.Rows.Take(3)){
                var group=new Entry{Kind=Kind.Duplicate,Name=item.Name,Items=new List<Entry>(),Size=item.Size};
                foreach(string dir in new[]{"归档","下载"}){
                    group.Items.Add(new Entry{Kind=Kind.Duplicate,Name=item.Name,Path=Path.Combine(root,dir,item.Name),
                        Size=item.Size,Stamp=new DateTime(2026,10,dir=="归档"?1:3,10,0,0,DateTimeKind.Utc).Ticks});
                }
                Copies.Keep(group,group.Items[0]);dup.Rows.Add(group);
            }
            w.duplicateRoot=root;w.results[9]=dup;w.Navigate(9);w.UpdateLayout();
            FindButton(w.body,"选中匹配组的多余副本").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(dup.Files.Count(x=>x.Selected)==3 && !dup.Files.Any(x=>!x.Selectable&&x.Selected),"select extras without selecting keepers");
            Snapshot(w,"demo-copies");
            w.Width=960;w.Height=610;w.Navigate(4);Snapshot(w,"compact");
        }
        // Explicitly opt in to exercising the current Windows account's Recycle Bin.
        static void RecycleSamples(){
            var dir=Directory.CreateDirectory(Path.Combine(Scan.Base,"fixture-"+Guid.NewGuid().ToString("N")));
            string[] paths=Enumerable.Range(1,3).Select(i=>Path.Combine(dir.FullName,"QingZhou-test-"+i+".txt")).ToArray();
            try{
                foreach(string path in paths)File.WriteAllText(path,new string('q',8192));
                var res=Probe().Duplicates(dir.FullName,1);
                var keep=res.Files.Single(x=>x.Keeper==null);
                var copies=res.Files.Where(x=>x.Selectable).ToList();
                var before=Shell.BinSize();
                var outcome=Shell.Remove(copies,false,IntPtr.Zero,s=>{});
                Assert(outcome.Done==2 && outcome.Skipped==0 && File.Exists(keep.Path),"batch recycle two test files and keep one");
                for(int n=0;n<20 && Shell.BinSize()<before+16384;n++)Thread.Sleep(100);
                Assert(Shell.BinSize()>=before+16384,"Windows reports the test bytes in the Recycle Bin");
            }finally{
                foreach(var path in paths)if(File.Exists(path))File.Delete(path);
                dir.Delete();
            }
        }
        static int Test(Application app,string[] args){
            if(args.Contains("profile")){
                var timer=System.Diagnostics.Stopwatch.StartNew();
                var stats=Probe().Disk(Path.GetPathRoot(Scan.Win),100L*1048576,!args.Contains("full"));
                var available=stats.Rows.Where(e=>e.Selectable).ToList();
                Console.WriteLine("Scan {0:F2} s / {1} files / {2} skipped / {3} large / {4} selectable ({5}) / {6} peak working set",
                    timer.Elapsed.TotalSeconds,stats.Count,stats.Skipped,stats.Rows.Count,available.Count,
                    Size(available.Sum(e=>e.Size)),Size(System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64));
                return 0;
            }
            Fixture();NewFeatures();
            if(args.Contains("recycle"))RecycleSamples();
            var w=new Desk{ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-4000,Top=-4000};
            w.Show();w.UpdateLayout();
            for(int i=0;i<3;i++){Thread.Sleep(180);w.Tick();}
            Assert(w.stats.Cpu>=0 && w.stats.Ram>0 && Scan.Drives().Any(),"live stats and drives");
            Snapshot(w,"dashboard");
            IntroLayouts(w);
            w.Navigate(1);Snapshot(w,"start");
            w.diskRoot=Directory.GetParent(Scan.Base).FullName;
            w.Navigate(3);w.StartScan();
            var timeout=DateTime.UtcNow.AddSeconds(30);
            while(w.busy&&DateTime.UtcNow<timeout){Thread.Sleep(40);w.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));}
            Assert(w.results.ContainsKey(3)&&w.results[3].Target==w.diskRoot,"async disk UI");
            Snapshot(w,"disk");
            w.Navigate(4);w.results[4]=Probe().Disk(Scan.Base,1);w.Render();Snapshot(w,"large");
            w.Navigate(8);Snapshot(w,"settings");
            var apps=Shell.Installed();Assert(apps.Count>0,"installed desktop programs "+apps.Count+" direct "+apps.Count(x=>x.Action!=null));
            w.results[5]=new Result{Rows=apps};w.Navigate(5);w.UpdateLayout();
            w.Navigate(6);w.UpdateLayout();w.Navigate(7);w.UpdateLayout();
            if(!args.Contains("quick")){
                var junk=Probe().Junk(false);
                Console.WriteLine("Junk: "+junk.Count+" checked, "+junk.Skipped+" skipped");
                foreach(var row in junk.Rows)Console.WriteLine(row.Name+" "+row.Items.Count+" files "+Size(row.Size));
                w.results[1]=junk;w.Navigate(1);Snapshot(w,"junk");
                var cache=Probe().AppCache();
                Console.WriteLine("Apps: "+cache.Count+" checked, "+cache.Skipped+" skipped");
                foreach(var row in cache.Rows)Console.WriteLine(row.Name+" "+row.Items.Count+" files "+Size(row.Size));
                w.results[2]=cache;w.Navigate(2);Snapshot(w,"apps");
                Assert(cache.Rows.All(x=>x.Items.All(f=>!f.Selected)),"no selection by default");
            }
            Examples(w);w.Close();return 0;
        }
    }
}

