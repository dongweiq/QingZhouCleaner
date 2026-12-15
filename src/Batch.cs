using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace QingZhou
{
    internal partial class Desk
    {
        void SelectionBar(List<Entry> all,int n){
            var chosen=all.Where(e=>e.Selected && (e.Selectable||n==5)).ToList();
            bool canMove=n==3||n==4,apps=n==5;
            var row=GridOf(-1,0,0,0);
            var title=Add(row,Stack());
            var text="已选 "+chosen.Count.ToString("N0")+(apps?" 个软件":" 个文件")+"   ·   "+Size(chosen.Sum(e=>e.Size));
            Add(title,Txt(text,15,Ink,true)).ToolTip=text;
            string help=canMove?"删除前可核对全部已选文件，含其他页和筛选外的文件。":
                apps?"按顺序打开卸载向导，完成后检查残留。":
                n==9?"每组保留一份，删除前重新校验内容。":
                n==6?"请核对个人文件及应用设置。":"可批量选择缓存，个人文件请在明细中勾选。";
            Add(title,Pad(Txt(help,12,Dim),0,4)).ToolTip=help;
            Add(row,Link("清除选择",()=>{foreach(var f in all)f.Selected=false;refreshList();}),1).IsEnabled=chosen.Count>0;
            if(canMove)Add(row,Pad(Btn("移动到…",()=>MoveFiles(chosen),false,"\uE8DE",38),8),2).IsEnabled=chosen.Count>0&&!busy;
            var run=Btn(apps?"批量卸载":canMove||n==9?"移入回收站":"核对并清理",
                ()=>{if(apps)UninstallQueue(chosen);else Review(chosen);},true,apps?"\uE71D":"\uE74D",38);
            Add(row,Pad(run,9),3).IsEnabled=chosen.Count>0&&!busy;
            tray.Content=Pad(Card(row,14),0,7);
        }
        // Keep the other results on the large files page after a single operation.
        void AfterFiles(List<Entry> items){
            Result data;
            if((jobPage==4||jobPage==3)&&results.TryGetValue(jobPage,out data)){
                var removed=new HashSet<Entry>(items.Where(e=>!File.Exists(e.Path)));
                data.Rows.RemoveAll(removed.Contains);
                foreach(var e in items)e.Selected=false;
                results.Clear();results[jobPage]=data;
            }else results.Clear();
        }
        void MoveFiles(List<Entry> chosen){
            if(busy || chosen.Count==0)return;
            string destination=ChooseDir(Scan.Docs,true);
            if(destination==null)return;
            if(!Shell.Destination(destination))throw new IOException("请选择普通的本地文件夹，避开系统目录和程序目录。");
            if(!FileList("核对移动清单",chosen,true,destination))return;
            Work<Outcome>("正在移动文件",true,(token,post)=>Shell.Move(chosen,destination,post),outcome=>{
                AfterFiles(chosen);
                string message="已移动 "+outcome.Done+" 个文件，共 "+Size(outcome.Bytes)+"。\n跳过 "+outcome.Skipped+" 个文件（重名、文件变化、空间或权限不足）。";
                Store.Log(message);MessageBox.Show(this,message,"移动结果",MessageBoxButton.OK,MessageBoxImage.Information);
            });
        }
        void DuplicateRows(StackPanel root,Result result){
            var actions=Add(root,Pad(GridOf(-1,0),0,0,0,12));
            var query=Search(actions,"搜索文件名或路径，显示所在的整组文件");
            var table=Add(root,Stack());
            int start=0;const int limit=8;
            var all=result.Files.ToList();
            var from=new Dictionary<Entry,int>();
            Func<List<Entry>> matches=()=>result.Rows.Where(g=>g.Items.Any(x=>Match(x,query.Text))).ToList();
            Action redraw=null;
            Add(actions,Pad(Btn("选中匹配组的多余副本",()=>{
                foreach(var group in matches())foreach(var f in group.Items)f.Selected=f.Selectable;
                redraw();
            }),10),1);
            redraw=()=>{
                var groups=matches();
                table.Children.Clear();
                if(groups.Count==0)Add(table,Note("没有匹配的文件。"));
                int index=start;
                foreach(var g in groups.Skip(start).Take(limit)){
                    var group=g;index++;
                    if(!from.ContainsKey(g))from[g]=0;
                    var stack=Stack();Add(table,Pad(Card(stack,14),0,0,0,12));
                    var header=Add(stack,Pad(GridOf(-1,0,0),0,0,0,6));
                    Add(header,Txt("第 "+index+" 组   ·   "+g.Items.Count+" 份   ·   每份 "+Size(g.Items[0].Size),14,Ink,true));
                    Add(header,Txt("多余 "+Size(g.Size),13,Teal,true),1);
                    Add(header,Pad(Link("选择副本",()=>{
                        foreach(var e in group.Items)e.Selected=e.Selectable;
                        redraw();
                    }),9),2);
                    foreach(var item in g.Items.Skip(from[g]).Take(12)){
                        var copy=item;Add(stack,Rule());
                        var row=Add(stack,Pad(GridOf(32,-1,106,84,50),0,9,0,9));
                        if(copy.Selectable)Add(row,Check(copy.Selected,v=>{copy.Selected=v;SelectionBar(all,9);}));
                        else Add(row,Glyph("\uE73E",16,Teal));
                        var text=Add(row,Stack(),1);
                        Add(text,Txt(copy.Name,14,Ink,true)).ToolTip=copy.Name;
                        Add(text,Pad(Txt(copy.Path,12,Dim),0,4)).ToolTip=copy.Path;
                        Add(row,Txt(When(copy).Substring(0,10),12,Dim),2);
                        if(copy.Selectable)Add(row,Link("保留这份",()=>{Copies.Keep(group,copy);redraw();}),3);
                        else Add(row,Txt("已保留",13,Teal,true),3).HorizontalAlignment=HorizontalAlignment.Center;
                        Add(row,Link("定位",()=>Shell.Locate(copy.Path)),4);
                    }
                    Paginate(stack,g.Items.Count,from[g],12,i=>{from[group]=i;redraw();});
                }
                Paginate(table,groups.Count,start,limit,i=>{start=i;redraw();body.ScrollToTop();});
                SelectionBar(all,9);
            };
            refreshList=redraw;
            query.TextChanged+=(s,e)=>{start=0;redraw();};
            redraw();
        }

        void UninstallQueue(List<Entry> apps){
            if(busy||apps.Count==0)return;
            var win=Dialog("批量卸载",745,560);
            var grid=Pad(GridOf(-1),22,18,22,18);Heights(grid,0,0,-1,0);win.Content=grid;
            var title=Add(grid,Pad(Txt("",20,Ink,true),0,0,0,12));
            Add(grid,Note("每次启动一个卸载向导，完成后点「检查进度」。没有可直接启动的向导时，请在 Windows 设置中按名称卸载。"),0,1);
            var rows=Stack();rows.VerticalAlignment=VerticalAlignment.Top;
            Add(grid,Scroll(rows),0,2);
            var bottom=Add(grid,Pad(GridOf(-1,0,0),0,12),0,3);
            bool remains=false;
            var skipped=new HashSet<string>();
            var opened=new HashSet<string>();
            Action draw=null;
            draw=()=>{
                var list=Shell.Installed();
                var active=apps.Where(x=>list.Any(y=>x.Key==y.Key && x.Name==y.Name)).ToList();
                var current=active.FirstOrDefault(x=>!skipped.Contains(x.Key));
                title.Text="卸载队列   ·   仍在列表中 "+active.Count+" / "+apps.Count;
                rows.Children.Clear();
                foreach(var item in apps){
                    var row=Add(rows,Pad(GridOf(-1,105),4,12,4,12));
                    var labels=Add(row,Stack());
                    Add(labels,Txt(item.Name,15,Ink,true)).ToolTip=item.Name;
                    Add(labels,Pad(Txt(Detail(item),12,Dim),0,4)).ToolTip=Detail(item);
                    string state=!active.Contains(item)?"已不在列表":skipped.Contains(item.Key)?"已跳过":opened.Contains(item.Key)?"已打开向导":current==item?"下一项":"等待中";
                    Add(row,Txt(state,13,current==item?Blue:Dim,true),1).HorizontalAlignment=HorizontalAlignment.Right;
                    Add(rows,Rule());
                }
                bottom.Children.Clear();
                var controls=Add(bottom,Stack(true));
                Add(controls,Link("检查进度",draw,Blue,"\uE72C"));
                if(current!=null)Add(controls,Link("跳过这项",()=>{skipped.Add(current.Key);draw();},Dim));
                Add(bottom,Pad(Btn("关闭",()=>win.DialogResult=false),0,0,8),1).IsCancel=true;
                if(current==null)Add(bottom,Btn("检查卸载残留",()=>{remains=true;win.DialogResult=true;},true),2);
                else Add(bottom,Btn(opened.Contains(current.Key)?"重新打开向导":"卸载下一项",()=>{
                    string how=current.Action==null?"打开系统设置":Scan.FixedPath(current.Action)?current.Action:"Windows Installer";
                    if(MessageBox.Show(win,current.Name+"\n"+current.Note+"\n\n"+how,"确认启动卸载",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
                    Shell.Uninstall(current);opened.Add(current.Key);draw();
                },true),2);
            };
            draw();win.ShowDialog();
            results.Remove(5);results.Remove(6);
            if(remains)Navigate(6);
            StartScan();
        }
    }
}
