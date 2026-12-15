using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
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
        static int Test(Application app,string[] args){
            Fixture();
            var w=new Desk{ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-4000,Top=-4000};
            w.Show();w.UpdateLayout();
            for(int i=0;i<3;i++){Thread.Sleep(180);w.Tick();}
            Assert(w.stats.Cpu>=0 && w.stats.Ram>0 && Scan.Drives().Any(),"live stats and drives");
            Snapshot(w,"dashboard");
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
            w.Close();return 0;
        }
    }
}

