using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Controls.Primitives;

namespace Orbit;
public partial class Studio
{
    sealed class Sample
    {
        public List<string> Versions=new(){"今天 20:35   ·   自动备份","昨天 18:02   ·   手动备份","周三 14:27   ·   退出备份"};
        public int[] Paths={0,0,0,1,3};
        public List<int> Media=new(){0,1,2,3,1,0};
        public List<string> Tools=new(){"Frost Tools    1.4.2","旅途助手    2.1","探索模式    CT"};

    }
    Sample[] library;
    Sample Current=>library[game];
    string[] paths={@"Saved\SaveGames",@"Documents\Profiles",@"AppData\Roaming\Data",@"Saved\Profiles",@"OldDrive\Saves"};
    int progress=-1, generation, runningGame;
    bool failed;
    int failureGame;
    List<string> news;
    HashSet<string> read=new();
    void Reset()
    {
        generation++;progress=-1;game=0;offline=failed=false;queries.Clear();hidden.Clear();settings.Clear();fields.Clear();read.Clear();dismissed.Clear();picked.Clear();batch.Clear();
        Seed();Go(0);
    }
    void Seed()
    {
        library=games.Select(_=>new Sample()).ToArray();
        library[1].Versions.Clear();library[1].Paths[3]=0;
        news=new(){"今天 20:35 · 霜境远征 · 已完成 · 自动备份 · 信息","今天 19:00 · 星际边域 · 待处理 · 发现新路径 · 警告","昨天 18:12 · 青岚古寺 · 已完成 · 媒体归档 · 信息","上周 14:10 · 极限竞速 · 已取消 · 自动备份 · 提示","上月 12:00 · 星际边域 · 已完成 · 云端上传 · 信息"};
        inbox=new[]{0,0,0,0,0,1};
    }
    void Filters(string names)
    {
        int n=0;var row=Row();
        foreach(string label in names.Split()){int id=n++;row.Children.Add(B(label,()=>{sub=id;index=0;Draw();Enter(Body,140);},false,id==sub));}
        Add(row);
    }
    void Records(string title,string[] items,Func<int,UIElement> detail)
    {
        if(items.Length==0){Add(Box(T("暂无"+title,18),T("换一个筛选条件，或在预览控制台重置数据。",13,Hint)));return;}
        index=Math.Min(index,items.Length-1);
        var list=Stack(T(title+"    /    "+items.Length,16,null,true));
        for(int i=0;i<items.Length;i++){
            int n=i;
            list.Children.Add(B(items[n],()=>{index=n;Draw();Enter(Body.Children[Body.Children.Count-1] as FrameworkElement,120);},false,n==index));
        }
        Split(Box(list),detail(index));
    }
    void Hero(bool big)
    {
        var banner=new Grid{Height=big?202:130,Margin=new Thickness(2,4,4,8)};
        banner.Children.Add(new Border{CornerRadius=new CornerRadius(14),Background=new ImageBrush(pictures[game]){Stretch=Stretch.UniformToFill}});
        int count=Current.Versions.Count;
        var text=Stack(T(games[game],big?29:21,Brushes.White,true),
            T(count==0?"尚无历史版本":count+" 个版本    /    最近："+Current.Versions[0],13,Brushes.White),
            Row(B("立即备份",Backup,true),B("存档路径",()=>Go(1,1))));
        if(big)text.Children.Insert(0,T(count>0?"●   本地版本可用":"○   等待首次备份",13,Hex("93F6D9"),true));
        banner.Children.Add(new Border{CornerRadius=new CornerRadius(14),Background=new LinearGradientBrush(Color.FromArgb(246,16,23,43),Colors.Transparent,0),
            Padding=new Thickness(22,4,10,4),Child=text});text.VerticalAlignment=VerticalAlignment.Center;Add(banner);
    }
    void Home()
    {
        if(active[0]==1){Messages(true);return;}
        if(active[0]==2){Records("游戏保护",games.Select((g,i)=>g+"     ·     "+library[i].Versions.Count+" 个版本").ToArray(),
            i=>Box(Pic(i,135),T(games[i],18),B("管理策略",()=>{game=i;Go(1,2);},true)));return;}
        if(active[0]==3){Add(Box(T("需检查的项目",19),B("未确认路径    ·    "+Current.Paths.Count(x=>x==0),()=>Go(1,1)),
            B("查看环境诊断",()=>Go(6))));return;}
        Hero(true);
        var stats=new UniformGrid{Columns=compact?2:4};
        void Stat(string label,int value,Action action)=>stats.Children.Add(B(label,action,false,false,Stack(T(label,12,Hint),T(value.ToString("00"),22,null,true))));
        Stat("已备份游戏",library.Count(x=>x.Versions.Any()),()=>Go(0,2));Stat("当前历史版本",Current.Versions.Count,()=>Go(1));
        Stat("当前媒体",Current.Media.Count,()=>Go(3));Stat("待确认路径",Current.Paths.Count(x=>x==0),()=>Go(1,1));
        Add(stats,T("最近游玩",18,null,true));var cards=new UniformGrid{Columns=compact?2:4};
        for(int i=0;i<4;i++){
            int n=i;var card=B(games[i],()=>{game=n;Go(1);},false,false,Stack(Pic(i,104),T("  "+games[i],14,Ink,true)));
            card.Padding=new Thickness(3);card.HorizontalContentAlignment=HorizontalAlignment.Stretch;cards.Children.Add(card);
        }
        Add(cards,Box(T("最近活动",16,null,true),B(news[0]+"     ›",()=>Go(5))));
    }
    void Backup()
    {
        if(progress>=0){Go(4);return;}
        if(!Current.Paths.Contains(1)){Show("先确认一条存档路径",B("查看候选",()=>Go(1,1),true));return;}
        Show("备份预览",T(games[game],18),T(string.Join("\n",paths.Where((_,i)=>Current.Paths[i]==1)),14,Hint),
            T("仅演示   ·   不会读取或写入磁盘"),B("创建模拟版本",()=>{Close();StartBackup();},true));
    }
    async void StartBackup()
    {
        int id=++generation;runningGame=game;progress=0;Go(4);
        for(int i=1;i<=20;i++){
            await Task.Delay(145);if(id!=generation)return;
            progress=i*5;if(page==4)Draw();
        }
        progress=-1;library[runningGame].Versions.Insert(0,"今天 "+DateTime.Now.ToString("HH:mm:ss")+"   ·   手动备份");
        failed=offline;failureGame=runningGame;
        news.Insert(0,"今天 "+DateTime.Now.ToString("HH:mm:ss")+" · "+games[runningGame]+(failed?" · 已失败 · 云端上传 · 错误 · 本地完成":" · 已完成 · 手动备份 · 信息"));
        Draw();Say(news[0]);
    }
    void Saves()
    {
        Hero(false);
        switch(active[1]){
            case 0:
                Filters("历史版本 时间线 日历");
                if(sub==2){Add(new Calendar{HorizontalAlignment=HorizontalAlignment.Left,Style=null});}
                var versions=Refine("历史存档",Current.Versions.ToArray(),TimeFilter,"类型 自动备份 手动备份 退出备份").Select(id=>Current.Versions[id]).ToArray();
                Records("备份记录",versions.Select(x=>(sub==1?"◉  ──   ":"")+x).ToArray(),i=>
                    Box(Pic(game,120),T(versions[i],16,null,true),T("128 MB    ·    12 个文件    ·    本地可用",13,Good),
                    Row(B("版本对比",()=>Go(1,3)),B("恢复预览",()=>Show("恢复预览",T(versions[i]),T("12 个模拟文件将被替换"),
                        B("继续确认",()=>Show("确认模拟恢复",T("仅演示动画，无文件操作"),B("确认恢复",()=>{Close();Say("演示恢复完成");},true)),true)),true))));
                break;
            case 1:
                Filters("待确认 已启用 已忽略 已失效");
                Add(Row(B("重新扫描",()=>{Draw();Say("扫描完成 · 保留已做出的决定");}),B("校验路径",()=>Say("检查完成 · 1 条失效路径"))));
                var ids=Enumerable.Range(0,paths.Length).Where(i=>Current.Paths[i]==sub).ToArray();
                Records("存档路径",ids.Select(i=>paths[i]).ToArray(),i=>{
                    int key=ids[i];
                    void Set(int status){Current.Paths[key]=status;index=0;Draw();Say(status==1?"已启用 · 可创建首次备份":"状态已更新");}
                    return Box(T(paths[key],16,null,true),T(sub==3?"目录已失效":"游戏运行期间检测到变化",13,Hint),
                        T("slot01.sav     512 KB\nslot02.sav     512 KB\nprofile.dat      224 KB"),
                        sub==0?Row(B("确认并启用",()=>Set(1),true),B("忽略",()=>Set(2))):Row(B(sub==2?"撤销忽略":sub==1?"停用":"重新定位",()=>Set(0))));
                });break;
            case 2:
                Options("自动保护 退出游戏时备份 游玩期间备份 备份后上传 备份间隔");
                var targets=Refine("策略模板目标",games);
                Add(Box(T("批量套用当前保护策略",16),T(string.Join("、",targets.Select(i=>games[i])),13,Hint),
                    B("预览批量应用",()=>Show("确认应用到 "+targets.Length+" 款游戏",T("仅复制本次演示设置"),
                        B("应用策略",()=>{
                            string prefix="1/保护策略/"+game;
                            foreach(int id in targets){
                                foreach(string key in settings.Keys.Where(x=>x.StartsWith(prefix)).ToArray())settings[key.Replace(prefix,"1/保护策略/"+id)]=settings[key];
                                foreach(string key in fields.Keys.Where(x=>x.StartsWith(prefix)).ToArray())fields[key.Replace(prefix,"1/保护策略/"+id)]=fields[key];
                            }
                            Close();Say("已应用到 "+targets.Length+" 款游戏");
                        },true)))));break;
            case 3:
                string[] diff={"slot01.sav     修改    +128 KB","profile.dat      未变化","slot02.sav     新增","legacy.sav     删除"};
                var results=Refine("差异路径",diff,"变更 修改 新增 删除 未变化");
                Add(Box(T("版本比较",18),T(string.Join("\n",results.Select(i=>diff[i]))),B("预览保留策略",()=>Go(6,6))));break;
            case 4:Gallery();break;
            case 5:Add(Box(T(failed&&failureGame==game?"上传失败":"云端队列空闲",18),B("查看云端队列",()=>Go(6,3))));break;
            case 6:Records("游玩记录",new[]{"今天 18:05 — 20:35","昨天 16:10 — 18:02"},i=>Box(Pic(i,132),B("查看会话媒体",()=>Go(3))));break;
            case 7:Add(Box(T("路径与校验",18),T("有效目录   "+Current.Paths.Count(x=>x==1)),B("查看问题列表",()=>Go(6,1))));break;
        }
    }
}
