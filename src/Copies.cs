using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace QingZhou
{
    // Never treat two NTFS names for the same file as independent copies.
    internal static class Copies
    {
        [StructLayout(LayoutKind.Sequential)]
        struct FileData {
            public uint Attributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME Created,Accessed,Written;
            public uint Volume,SizeHigh,SizeLow,Links,IndexHigh,IndexLow;
        }
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool GetFileInformationByHandle(SafeFileHandle file,out FileData data);

        static FileStream Open(Entry entry){
            var f=new FileInfo(entry.Path);
            if(!f.Exists || !Scan.Plain(f.DirectoryName) || !Scan.CanTouch(f) || !Scan.LargeAllowed(f) ||
               !Scan.Under(f.FullName,entry.Root) || f.Length!=entry.Size || f.LastWriteTimeUtc.Ticks!=entry.Stamp)
                throw new IOException("文件已变化。");
            var stream=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);
            try {
                FileData data;
                if(!GetFileInformationByHandle(stream.SafeFileHandle,out data)||data.Links!=1 || stream.Length!=entry.Size)
                    throw new IOException("文件存在多个链接或已变化。");
                return stream;
            } catch {stream.Dispose();throw;}
        }
        static string Compute(Stream stream,byte[] buffer,bool sample,Action pulse){
            using(var sha=SHA256.Create()){
                int read;
                while((read=stream.Read(buffer,0,sample?8192:buffer.Length))>0){
                    sha.TransformBlock(buffer,0,read,buffer,0);
                    if(pulse!=null)pulse();
                    if(sample)break;
                }
                sha.TransformFinalBlock(buffer,0,0);
                return Convert.ToBase64String(sha.Hash);
            }
        }
        public static string Hash(Entry entry,byte[] buffer,bool sample,Action pulse){
            using(var stream=Open(entry)) return Compute(stream,buffer,sample,pulse);
        }
        // The designated survivor stays read-locked until the recycle operation returns.
        public static FileStream LockKeeper(Entry keep){
            if(keep==null || keep.Kind!=Kind.Duplicate || keep.Keeper!=null || keep.Selected || String.IsNullOrEmpty(keep.Digest))
                throw new IOException("每组必须保留一个文件。");
            var stream=Open(keep);
            try {
                if(Compute(stream,new byte[131072],false,null)!=keep.Digest)throw new IOException("保留的文件已变化。");
                return stream;
            }catch{stream.Dispose();throw;}
        }
        public static bool Verify(Entry e){
            var k=e.Keeper;
            return k!=null && k.Keeper==null && !k.Selected && k.Kind==Kind.Duplicate &&
                !Scan.Same(k.Path,e.Path) && k.Size==e.Size && k.Digest==e.Digest &&
                Hash(e,new byte[131072],false,null)==k.Digest;
        }
        public static void Keep(Entry group,Entry keep){
            if(group.Kind!=Kind.Duplicate || !group.Items.Contains(keep))throw new ArgumentException();
            foreach(var row in group.Items)row.Keeper=row==keep?null:keep;
            keep.Selected=false;
        }
    }

    internal partial class Scan
    {
        public Result Duplicates(string root,long minimum){
            if(!Plain(root))throw new IOException("请选择可读的本地文件夹。");
            Data.Target=root;
            var sizes=new Dictionary<long,List<Entry>>();
            Walk(new DirectoryInfo(root),f=>{
                if(f.Length==0 || f.Length<minimum || !CanTouch(f) || !LargeAllowed(f))return;
                List<Entry> entries;
                if(!sizes.TryGetValue(f.Length,out entries))sizes[f.Length]=entries=new List<Entry>();
                entries.Add(Leaf(f,Kind.Duplicate,root));
            },false,0,true);
            var pending=sizes.Values.Where(g=>g.Count>1).OrderByDescending(g=>g[0].Size).ToList();
            sizes.Clear();
            var buffer=new byte[131072];
            int index=0;
            foreach(var sameSize in pending){
                Token.ThrowIfCancellationRequested();
                string step="比对第 "+(++index)+" / "+pending.Count+" 组相同大小的文件";
                var prefixes=ByHash(sameSize,true,buffer,step);
                foreach(var subset in prefixes)
                foreach(var match in ByHash(subset,false,buffer,step)){
                    var sorted=match.OrderBy(e=>e.Stamp).ThenBy(e=>e.Path,StringComparer.OrdinalIgnoreCase).ToList();
                    var group=new Entry{Kind=Kind.Duplicate,Name=sorted[0].Name,Items=sorted,Size=sorted[0].Size*(sorted.Count-1)};
                    Copies.Keep(group,sorted[0]);
                    Data.Rows.Add(group);
                }
                sameSize.Clear();
            }
            Data.Rows.Sort((a,b)=>b.Size.CompareTo(a.Size));
            return Data;
        }
        List<List<Entry>> ByHash(List<Entry> input,bool sample,byte[] buffer,string phase){
            var map=new Dictionary<string,List<Entry>>();
            foreach(var item in input){
                Token.ThrowIfCancellationRequested();
                try{
                    var digest=Copies.Hash(item,buffer,sample,()=>Pulse(phase));
                    if(!sample)item.Digest=digest;
                    List<Entry> group;
                    if(!map.TryGetValue(digest,out group))map[digest]=group=new List<Entry>();
                    group.Add(item);
                }catch(Exception ex){if(!FileError(ex))throw;Data.Skipped++;}
            }
            return map.Values.Where(v=>v.Count>1).ToList();
        }
    }
}
