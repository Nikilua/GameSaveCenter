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
    void Tools()
    {
        var tools=Current.Tools;
        switch(active[2]){
            case 0:
                Add(Row(B("导入修改器",()=>Go(2,1)),B("导入目录",()=>Go(2,1)),B("导入 CT",()=>Go(2,1))));
                Records("当前游戏工具",tools.ToArray(),i=>Box(T(tools[i],18,null,true),T(@"D:\Tools\Demo\Trainer.exe",13,Hint),
                    T("模拟工具   ·   不启动真实程序"),Row(B("工具设置",()=>Go(2,4)),B("启动",()=>Say("模拟启动成功"),true)),
                    B("解除绑定",()=>Show("解除模拟绑定",T(tools[i]),B("确认",()=>{tools.RemoveAt(i);Go(2);},true)))));break;
            case 1:Records("选择主程序",new[]{"Explorer.exe","Adventure.ct"},i=>Box(T("导入确认",18),T(games[game]+"    /    仅在内存中绑定"),
                B("确认导入",()=>{tools.Insert(0,i==0?"Explorer.exe":"Adventure.ct");Go(2);Say("已添加模拟工具");},true)));break;
            case 2:var hits=Refine("在线目录",games);Records("在线目录 · 离线示例",hits.Select(n=>games[n]).ToArray(),i=>Box(Pic(hits[i],120),T(games[hits[i]]),B("查看版本",()=>{game=hits[i];Go(2,3);},true)));break;
            case 3:Records("可下载版本",new[]{"v1.4.2    ·    12 MB","v1.3.0    ·    9 MB"},i=>Box(T(games[game],18),
                B("模拟下载",Download,true)));break;
            default:Options("启用 随游戏启动 退出后关闭 管理员权限 启动延迟 启动参数 工作目录");break;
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
    void Gallery()
    {
        var list=Current.Media;
        var files=list.Select((_,i)=>"Capture_"+(35+i)+(i%3==2?".mp4":".png")+(i<2?" 今天":i<4?" 昨天":" 上周")).ToArray();
        var ids=Refine("媒体库",files,TimeFilter).Where(i=>page!=3||sub==0||sub==1&&i%3!=2||sub==2&&i%3==2||sub==3&&settings.ContainsKey("fav"+game+"-"+i)).ToList();
        if(ids.Count==0){Add(Box(T("这里还没有收藏",18)));return;}
        var grid=new UniformGrid{Columns=compact?2:3};
        if(!ids.Contains(index))index=ids[0];
        foreach(int id in ids){
            var tile=B("预览 "+id,()=>{index=id;Draw();},false,index==id,Stack(Pic(list[id],105),T("  "+(id%3==2?"▷  视频":"截图")+"   20:"+ (35+id),12)));
            tile.Padding=new Thickness(4);tile.HorizontalContentAlignment=HorizontalAlignment.Stretch;grid.Children.Add(tile);
        }
        string key="fav"+game+"-"+index;
        void Zoom(int n){
            int k=ids[(n+ids.Count)%ids.Count];
            Show("媒体预览",Pic(list[k],245),Row(B("上一张",()=>Zoom(n-1)),B("下一张",()=>Zoom(n+1))));
        }
        Split(grid,Box(T("媒体详情",17,null,true),Pic(list[index],155),T(games[game]),T("20:"+(35+index)+"    /    "+(index%3==2?"MP4":"PNG"),13,Hint),
            Row(B("放大预览",()=>Zoom(ids.IndexOf(index)),true),B(settings.ContainsKey(key)?"★ 已收藏":"☆ 收藏",()=>{
                if(!settings.Remove(key))settings[key]=true;Draw();})),B("查看关联版本",()=>Go(1))));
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
                        var m=library[batchGame].Media;m.RemoveRange(m.Count-batch.Count,batch.Count);batch.Clear();Go(3,1);})));return;
                }
                var rows=Stack(T("归类目标   /   "+games[game],16));
                foreach(int id in Enumerable.Range(0,inbox.Length).Where(i=>inbox[i]==sub)){
                    var check=new CheckBox{Content=T("  Capture_0"+id+".png    ·    未匹配到游戏",13),IsChecked=picked.Contains(id),VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(5)};
                    check.Click+=(_,_)=>{if(!picked.Add(id))picked.Remove(id);index=id;Draw();};rows.Children.Add(check);
                }
                int[] selection=picked.Where(i=>inbox[i]==sub).ToArray();
                void Move(int mode){
                    if(selection.Length==0){Say("请先选择媒体");return;}
                    if(mode==2){batch=selection.ToList();batchGame=game;Current.Media.AddRange(selection.Select(x=>x%4));}
                    foreach(int id in selection)inbox[id]=mode;
                    picked.Clear();Close();Draw();Say("已处理 "+selection.Length+" 项");
                }
                Split(Box(rows),Box(Pic(index,140),T("已选 "+selection.Length+" 项"),T("按拍摄时间匹配当前模拟会话",13,Hint)));
                Add(sub==0?Row(B("忽略所选",()=>Move(1)),B("生成归类建议",()=>Show("归类建议",T(games[game]+"   /   "+selection.Length+" 项"),B("应用建议",()=>Move(2),true))),
                    B("归类所选",()=>Move(2),true)):Row(B("恢复到待归类",()=>Move(0),true)));break;
            case 2:case 3:
                Split(Box(Pic(0,190),T("原始截图   ·   3.7 MB")),Box(Pic(active[3]==2?0:1,190),T("候选截图   ·   2.9 MB")));
                Add(Row(B("标记保留",()=>Say("已标记保留")),B("稍后复核",()=>Say("已加入模拟复核"))));break;
            case 4:Options("自动归档 包含子目录 忽略重复截图 媒体目录");break;
        }
    }
    void Jobs()
    {
        if(active[4]==0)Filters("全部 运行中 已完成 已失败 已取消");
        if(active[4]==1){
            string[] tasks={"检查存档路径","复核媒体归类","检查云端连接"};
            var ids=Refine("人工待办",tasks);
            if(ids.Length>0)Options(string.Join(" ",ids.Select(i=>tasks[i])));else Add(T("没有匹配的待办"));return;
        }
        if(progress>=0&&active[4]==0&&sub<=1)
            Add(Box(T(games[runningGame]+"   /   正在备份    "+progress+"%",18),
                new ProgressBar{Value=progress,Height=6,Foreground=Accent},B("取消任务",()=>{generation++;progress=-1;news.Insert(0,"今天 · "+games[runningGame]+" · 已取消 · 手动备份 · 提示");Draw();})));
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
    void Settings()
    {
        if(active[7]==10){Add(Box(T("◈   GameSaveCenter   /   Orbit",22),T("UI Preview   1.0     ·     WPF / Playnite"),T("所有操作均使用内存数据。关闭预览后重置。",14,Good)));return;}
        if(active[7]==1)Add(Row(B("浅色",()=>{light=true;Draw();},false,light),B("深色",()=>{light=false;Draw();},false,!light),
            B(quiet?"开启动画":"减少动画",()=>{quiet=!quiet;Draw();})));
        if(active[7]==9){Add(Box(T("设置迁移",18),B("预览导入",()=>Show("迁移预览",T("5 组设置   ·   12 项变化"),B("模拟导入",()=>{Close();Say("模拟导入完成");}))),B("模拟导出",()=>Say("已生成模拟快照"))));return;}
        Options(new[]{"核心工具路径 存档目录 媒体目录 启用第二本地镜像 镜像目录","紧凑表格 跟随游戏背景 环境光效果","压缩备份 压缩等级 完整版本数 恢复前自动备份","自动保护 备份间隔 游戏退出时备份","云端上传 云端目标 自动重试","检测外部游戏 自动同步媒体 自动归类","允许自动启动 启动延迟","任务完成提醒 显示失败通知 仅关键通知","安全模式 诊断日志 启动检查"}[active[7]]);
    }
}
