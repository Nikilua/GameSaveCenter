using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace Orbit;
public partial class Studio
{
    Dictionary<string,bool> settings=new();
    HashSet<int> picked=new();
    List<int> batch=new();
    int batchGame;
    int[] inbox;
    int toolIndex;
    string ToolKey(int id)=>"tool/"+game+"/"+Current.Tools[id]+"/";
    string ToolPath(int id)=>fields.TryGetValue(ToolKey(id)+"路径",out string path)?path:@"D:\Tools\Demo\Trainer.exe";
    void EditTool(int id)
    {
        string prefix=ToolKey(id);
        var form=Stack(T(Current.Tools[id],18,null,true));
        var edits=new Dictionary<string,TextBox>();
        foreach(string field in new[]{"名称","版本","路径","工作目录","启动参数","启动延迟"}){
            string initial=field=="名称"?Current.Tools[id]:field=="路径"?ToolPath(id):field=="启动延迟"?"0":field=="版本"?"1.0":"";
            var box=Input(field,fields.TryGetValue(prefix+field,out var value)?value:initial);box.Width=compact?210:320;
            edits[field]=box;
            var label=T(field);label.Width=112;form.Children.Add(Row(label,box));
        }
        var checks=new Dictionary<string,CheckBox>();
        foreach(string flag in new[]{"启用","随游戏启动","退出后关闭","管理员权限"}){
            var check=new CheckBox{Content=T(flag),IsChecked=settings.TryGetValue(prefix+flag,out var b)?b:flag=="启用",VerticalContentAlignment=VerticalAlignment.Center};
            checks[flag]=check;form.Children.Add(check);
        }
        form.Children.Add(Row(B("保存设置",()=>{
            if(!int.TryParse(edits["启动延迟"].Text,out int wait)||wait<0||edits["名称"].Text.Trim()==""||edits["路径"].Text.Trim()==""){Say("请填写名称、路径及有效的延迟秒数");return;}
            foreach(var pair in edits)fields[prefix+pair.Key]=pair.Value.Text;
            foreach(var pair in checks)settings[prefix+pair.Key]=pair.Value.IsChecked==true;
            Go(2);index=id;Draw();Say("已保存工具设置");
        },true),B("返回列表",()=>Go(2))));
        Add(Box(form));
    }
    void Tools()
    {
        var tools=Current.Tools;
        switch(active[2]){
            case 0:
                Add(Row(B("导入修改器",()=>Go(2,1)),B("导入目录",()=>Go(2,1)),B("导入 CT",()=>Go(2,1))));
                Records("当前游戏工具",tools.Select((name,id)=>fields.TryGetValue(ToolKey(id)+"名称",out var value)?value:name).ToArray(),i=>Box(T(tools[i],18,null,true),T(ToolPath(i),13,Hint),
                    T("模拟工具   ·   不启动真实程序"),Row(B("工具设置",()=>{toolIndex=i;Go(2,4);}),B("启动",()=>Say(settings.TryGetValue(ToolKey(i)+"启用",out bool enabled)&&!enabled?"请先启用工具":"模拟启动成功"),true),
                    B("重新定位",()=>{toolIndex=i;Go(2,4);}),B("打开目录",()=>Show("模拟目录",T(ToolPath(i))))),
                    B("解除绑定",()=>Show("解除模拟绑定",T(tools[i]),B("确认",()=>{tools.RemoveAt(i);Go(2);},true)))));break;
            case 1:Records("选择主程序",new[]{"Explorer.exe","Adventure.ct"},i=>Box(T("导入确认",18),T(games[game]+"    /    仅在内存中绑定"),
                B("确认导入",()=>{tools.Insert(0,i==0?"Explorer.exe":"Adventure.ct");Go(2);Say("已添加模拟工具");},true)));break;
            case 2:var hits=Refine("在线目录",games);Records("在线目录 · 离线示例",hits.Select(n=>games[n]).ToArray(),i=>Box(Pic(hits[i],120),T(games[hits[i]]),B("查看版本",()=>{game=hits[i];Go(2,3);},true)));break;
            case 3:Records("可下载版本",new[]{"v1.4.2    ·    12 MB","v1.3.0    ·    9 MB"},i=>Box(T(games[game],18),
                B("模拟下载",Download,true)));break;
            default:if(tools.Count==0)Add(B("导入工具",()=>Go(2,1)));else EditTool(Math.Min(toolIndex,tools.Count-1));break;
        }
    }
    async void Download()
    {
        var bar=new ProgressBar{Height=6,Maximum=10,Foreground=Accent};
        Show("模拟下载",bar);
        for(int i=1;i<=10;i++){
            await Task.Delay(160);if(!Dialog.Children.Contains(bar))return;bar.Value=i;
        }
        Show("下载完成",B("检查导入项",()=>Go(2,1),true));
    }
    bool listMode,partialFailure;
    int[] retryIds=Array.Empty<int>();
    int retryGame;
    void Gallery()
    {
        var list=Current.Media;
        var files=list.Select((_,i)=>"Capture_"+(35+i)+(i%3==2?".mp4":".png")+(i<2?" 今天":i<4?" 昨天":" 上周")).ToArray();
        var ids=Refine("媒体库",files,TimeFilter).Where(i=>page!=3||sub==0||sub==1&&i%3!=2||sub==2&&i%3==2||sub==3&&settings.ContainsKey("fav"+game+"-"+i)).ToList();
        Add(Row(B("缩略图",()=>{listMode=false;Draw();},false,!listMode),B("详细列表",()=>{listMode=true;Draw();},false,listMode),B("对比媒体",()=>Go(3,3))));
        if(ids.Count==0){Add(Box(T("没有匹配的媒体",18)));return;}
        var grid=new UniformGrid{Columns=compact?2:3};
        if(!ids.Contains(index))index=ids[0];
        foreach(int id in ids){
            var tile=B("预览 "+id,()=>{index=id;Draw();},false,index==id,Stack(Pic(list[id],105),T("  "+(id%3==2?"▷  视频":"截图")+"   20:"+ (35+id),12)));
            tile.Padding=new Thickness(4);tile.HorizontalContentAlignment=HorizontalAlignment.Stretch;grid.Children.Add(tile);
        }
        void Zoom(int n){
            int k=ids[(n+ids.Count)%ids.Count];
            Show("媒体预览",Pic(list[k],245),Row(B("上一张",()=>Zoom(n-1)),B("下一张",()=>Zoom(n+1))));
        }
        UIElement Detail(int id){
            string key="fav"+game+"-"+id;
            var note=Input("媒体备注",fields.TryGetValue(key,out var memo)?memo:"");
            return Box(T("媒体详情",17,null,true),Pic(list[id],155),T(games[game]),T(files[id],13,Hint),
                Row(B("放大预览",()=>Zoom(ids.IndexOf(id)),true),B(settings.ContainsKey(key)?"★ 已收藏":"☆ 收藏",()=>{
                    if(!settings.Remove(key))settings[key]=true;Draw();})),
                Row(note,B("保存备注",()=>{fields[key]=note.Text;Say("备注已保存");})),B("查看关联版本",()=>Go(1)));
        }
        if(listMode)GridView("媒体记录","文件 日期 类型 来源",ids.Select(i=>new[]{files[i].Split()[0],files[i].Split()[1],i%3==2?"录像":"截图","游戏会话"}).ToArray(),i=>Detail(ids[i]));
        else Split(grid,Detail(index));
    }
    void Media()
    {
        switch(active[3]){
            case 0:Filters("全部 截图 视频 收藏");Gallery();break;
            case 1:
                Filters("待归类 已忽略 批次历史");
                if(sub==2){
                    Add(Box(T(batch.Count+" 项可撤销"),B("撤销上次批次",()=>{
                        foreach(int id in batch)inbox[id]=0;
                        var m=library[batchGame].Media;m.RemoveRange(m.Count-batch.Count,batch.Count);batch.Clear();retryIds=Array.Empty<int>();Go(3,1);})));return;
                }
                var files=inbox.Select((_,i)=>"Capture_0"+i+".png   "+(i<2?"今天":i<4?"昨天":"上周")).ToArray();
                var shown=Refine("媒体收件箱",files,TimeFilter).Where(i=>inbox[i]==sub).ToArray();
                var rows=Stack(T("归类目标   /   "+games[game],16),
                    Row(B("选择当前结果",()=>{picked.UnionWith(shown);Draw();}),B("清空选择",()=>{picked.Clear();Draw();})));
                foreach(int id in shown){
                    var thumb=Pic(id,46);thumb.Width=78;
                    var check=B(files[id],()=>{if(!picked.Add(id))picked.Remove(id);index=id;Draw();},false,picked.Contains(id),
                        Row(thumb,T((picked.Contains(id)?"  ✓   ":"  ○   ")+files[id],13)));
                    rows.Children.Add(check);
                }
                if(!shown.Contains(index)&&shown.Length>0)index=shown[0];
                int[] selection=shown.Where(picked.Contains).ToArray();
                void Move(int mode){
                    if(selection.Length==0){Say("请先选择媒体");return;}
                    var accepted=selection;
                    if(mode==2){
                        retryIds=partialFailure&&selection.Length>1?selection.Take(1).ToArray():Array.Empty<int>();
                        retryGame=game;
                        accepted=selection.Except(retryIds).ToArray();
                        batch=accepted.ToList();batchGame=game;Current.Media.AddRange(accepted.Select(x=>x%4));
                    }
                    foreach(int id in accepted){inbox[id]=mode;picked.Remove(id);}
                    Close();Draw();Say("已处理 "+accepted.Length+" 项 · 失败 "+(selection.Length-accepted.Length)+" 项");
                }
                if(retryIds.Any()&&retryGame==game&&sub==0)Add(Box(T("部分失败 · 文件被占用   "+files[retryIds[0]]),
                    B("仅重试失败项",()=>{
                        foreach(int id in retryIds.Where(id=>inbox[id]==0)){
                            batch.Add(id);inbox[id]=2;picked.Remove(id);Current.Media.Add(id%4);
                        }
                        retryIds=Array.Empty<int>();Draw();Say("重试完成");
                    })));
                if(shown.Length==0){Add(Box(T("当前没有匹配的媒体")));return;}
                Split(Box(rows),Box(Pic(index,140),T("已选 "+selection.Length+" 项"),T("按拍摄时间匹配当前模拟会话",13,Hint)));
                Add(sub==0?Row(B("忽略所选",()=>Move(1)),B("生成归类建议",()=>Show("归类建议",T(games[game]+"   /   "+selection.Length+" 项"),B("应用建议",()=>Move(2),true))),
                    B("归类所选",()=>Show("确认归类",T(selection.Length+" 项 → "+games[game]),B("确认",()=>Move(2),true)),true)):Row(B("恢复到待归类",()=>Move(0),true)));break;
            case 2:case 3:
                Split(Box(Pic(0,190),T("原始截图   ·   3.7 MB")),Box(Pic(active[3]==2?0:1,190),T("候选截图   ·   2.9 MB")));
                Add(Row(B("标记保留",()=>Say("已标记保留")),B("稍后复核",()=>Say("已加入模拟复核"))));break;
            case 4:Options("自动归档 包含子目录 忽略重复截图 媒体目录");break;
        }
    }
    readonly List<string> todos=new();
    readonly HashSet<string> done=new();
    void Worklist()
    {
        var items=todos.Select(x=>(done.Contains(x)?"已完成":"待处理")+" · "+x).ToArray();
        var ids=Refine("人工待办",items,"状态 待处理 已完成");
        void Shift(int id,int delta){
            int target=id+delta;
            if(target<0||target>=todos.Count)return;
            var value=todos[id];todos.RemoveAt(id);todos.Insert(target,value);index=target;Draw();
        }
        Add(Row(B("导出预览",()=>Show("待办清单",T(string.Join("\n",ids.Select(i=>items[i]))))),
            B("添加当前游戏",()=>{var label=games[game]+" · 检查保护策略";if(!todos.Contains(label))todos.Add(label);Draw();})));
        Records("待办",ids.Select(i=>items[i]).ToArray(),i=>{
            int id=ids[i];string task=todos[id];
            return Box(T(task,16,null,true),
                Row(B("继续处理",()=>{
                    int target=Array.FindIndex(games,x=>task.Contains(x));if(target>=0)game=target;
                    if(task.Contains("媒体"))Go(3,1);else if(task.Contains("云端"))Go(6,3);else Go(1,task.Contains("策略")?2:1);
                },true),B(done.Contains(task)?"重新打开":"标记完成",()=>{if(!done.Add(task))done.Remove(task);Draw();})),
                Row(B("上移",()=>Shift(id,-1)),B("下移",()=>Shift(id,1)),B("移除",()=>{todos.RemoveAt(id);done.Remove(task);Draw();})));
        });
    }
    void Jobs()
    {
        if(active[4]==0)Filters("全部 运行中 已完成 已失败 已取消");
        if(active[4]==1){Worklist();return;}
        if(progress>=0&&active[4]==0&&sub<=1)
            Add(Box(taskText=T(games[runningGame]+"   /   正在备份    "+progress+"%",18),
                taskBar=new ProgressBar{Value=progress,Height=6,Foreground=Accent},B("取消任务",()=>{generation++;progress=-1;news.Insert(0,"今天 · "+games[runningGame]+" · 已取消 · 手动备份 · 提示");Draw();})));
        var labels="全部 运行中 已完成 已失败 已取消".Split();
        var source=news.Where(x=>sub==0||x.Contains(labels[sub])).ToArray();
        var items=Refine(tab,source,"类型 自动备份 手动备份 云端上传 媒体归档","范围 最近任务 全部历史",TimeFilter,GameFilter).Select(i=>source[i]).ToArray();
        if(items.Length==0&&progress>=0&&sub==1)return;
        Table("任务记录",items,x=>{
            if(!x.Contains("失败")){Go(0,1);return;}
            if(offline){Say("仍处于模拟离线状态");return;}
            news[news.IndexOf(x)]=x.Replace("失败","完成").Replace("错误","信息");failed=news.Any(a=>a.Contains("失败"));Draw();
        });
    }
    HashSet<string> dismissed=new();
    void Messages(bool all=false)
    {
        var source=news.Where(x=>all||!dismissed.Contains(x)).Where(x=>all||active[5]==0||active[5]==1&&!read.Contains(x)||active[5]==2&&read.Contains(x)||active[5]==3&&(x.Contains("失败")||x.Contains("路径"))).ToArray();
        var items=Refine("通知",source,"级别 信息 提示 警告 错误",TimeFilter,GameFilter).Select(i=>source[i]).ToArray();
        if(!all){
            Table("通知记录",items,x=>{read.Add(x);Draw();});
            Add(Row(B("打开所选来源",()=>{if(items.Length>0)Navigate(items[index]);}),
                B("清除已读记录",()=>{dismissed.UnionWith(read);Draw();})));return;
        }
        Records("活动记录",items,i=>Box(T(items[i],17),B("打开来源",()=>Navigate(items[i]),true)));
    }
    void Navigate(string item)
    {
        int n=Array.FindIndex(games,g=>item.Contains(g));if(n>=0)game=n;
        if(item.Contains("路径"))Go(1,1);else Go(4);
    }
    void Health()
    {
        string[][] rows={
            new[]{"环境检查","完整性自检","恢复巡检"},new[]{"云端连接超时","未匹配存档","待确认路径"},
            new[]{"Worker   ·   模拟","Ludusavi   ·   可用","媒体目录   ·   可访问"},
            new[]{offline?"上传暂停 · 离线":"云端已连接","最近传输    128 MB"},
            new[]{"桌面主机   ·   当前设备","掌机   ·   等待决策"},new[]{"存档   1.26 GB","媒体   2.34 GB","隔离区   128 MB"},
            new[]{"最近 24 小时全部保留","每日版本   30 天","每周版本   12 周"},
            new[]{"存档目录 → 新目录","媒体归档 → 新目录"},new[]{"导出元数据","恢复元数据","回滚最近恢复"},
            new[]{"Frost.exe   →   霜境远征","City.exe   →   星际边域"},
            new[]{"待恢复版本  #024","隔离文件  #012"},new[]{"发现的问题","审计记录","导出诊断包"}};
        Add(Box(T(offline?"●  云端连接异常   ·   本地可用":"●  模拟环境在线     /     暂无真实连接",14,offline?Accent:Good)));
        int area=active[6];
        if(area==0)Add(Row(B("刷新诊断",()=>{Draw();Say("检查完成");}),B("导出诊断包",()=>Go(6,11)),B("处理问题",()=>Go(6,1))));
        if(area==4)Add(Row(B("保留本地",()=>Say("已选择本地版本")),B("暂存远端",()=>Show("暂存远端版本",T("掌机 / 昨天 19:45 / 128 MB"),B("确认暂存",()=>{Close();Say("模拟暂存完成");})))));
        if(area==6)Add(Row(B("对比方案",()=>Show("保留策略对比",T("当前   12 份 / 1.26 GB"),T("精简   8 份 / 896 MB"),B("模拟应用",()=>{Close();Go(6,10);}))),B("查看隔离区",()=>Go(6,10))));
        if(area==7)Add(Row(Input("原路径",@"D:\Demo\Saves"),Input("新路径",@"E:\Archive")));
        if(area==1)Add(B("将所选问题加入待办",()=>{var item=games[game]+" · "+rows[area][index];if(!todos.Contains(item))todos.Add(item);Say("已加入人工待办");}));
        if(area==3){
            string[] queue={"今天 · "+games[game]+" · 桌面主机 · 存档 · "+(offline?"暂停":"完成"),"昨天 · 星际边域 · 掌机 · 媒体 · 失败"};
            rows[area]=Refine("云端队列",queue,"状态 暂停 完成 失败","类型 存档 媒体",GameFilter,"来源设备 掌机 桌面主机",TimeFilter).Select(i=>queue[i]).ToArray();
        }
        if(area==11)Filters("发现的问题 审计记录");
        if(area==11&&sub==1)rows[11]=news.ToArray();
        Records(tab,rows[area],i=>Box(T(rows[area][i],17,null,true),
            T(new[]{"检测示例目录与模拟组件状态","检查游戏匹配、规则和连接状态","本次检查范围仅限模拟设备","本地历史版本不受云端状态影响","两台设备的版本不同，等待手动选择","占用空间为示例统计","预计保留 12 个历史版本","预计迁移 12 个文件","最近快照   ·   今天 18:00","根据进程识别游戏会话","原始归档仍保留在隔离区","检查时间   ·   今天 20:35"}[area],14,Hint),
            B(area==1?"打开对应页面":"查看操作预览",()=>{
                if(area==1){if(i==0)Go(6,3);else Go(1,1);return;}
                Show(rows[area][i],T("仅模拟此操作，不会修改设备或数据。"),B("确认演示",()=>{Close();Say("模拟操作已完成");},true));},true)));
    }
    Dictionary<string,string> fields=new();
    void Options(string labels)
    {
        var body=Stack(T(tab,18,null,true));
        foreach(string label in labels.Split()){
            string key=page+"/"+tab+"/"+(page==7?0:game)+label;
            if(new[]{"目录","参数","间隔","延迟","目标","等级","版本数","路径"}.Any(x=>label.EndsWith(x))){
                var input=new TextBox{Text=fields.TryGetValue(key,out var v)?v:label.EndsWith("目录")?@"D:\Demo\Library":"15",MinWidth=184,Padding=new Thickness(6),Background=Base,Foreground=Ink,CaretBrush=Ink,BorderBrush=Tile};
                input.TextChanged+=(_,_)=>fields[key]=input.Text;body.Children.Add(Row(T(label+"     "),input));continue;
            }
            bool on=settings.TryGetValue(key,out bool value)&&value;
            body.Children.Add(B((on?"●    已开      ":"○    已关      ")+label,()=>{settings[key]=!on;Draw();},false,on));
        }
        body.Children.Add(Row(B("保存设置",()=>Say("已保留在当前预览会话"),true),B("恢复本组默认",()=>{
            string prefix=page+"/"+tab+"/"+(page==7?0:game);
            foreach(string k in settings.Keys.Concat(fields.Keys).Where(x=>x.StartsWith(prefix)).ToArray()){settings.Remove(k);fields.Remove(k);}Draw();})));
        Add(Box(body));
    }
}
