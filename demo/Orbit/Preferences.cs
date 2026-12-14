using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace Orbit;
public partial class Studio
{
    // label=default or a list of choices. Paths are fictional, never resolved.
    readonly string[] groups={
        @"Worker路径=D:\Orbit\Worker.exe Ludusavi路径=D:\Orbit\Ludusavi.exe Rclone路径=D:\Orbit\Rclone.exe 存档目录=D:\Demo\Saves 媒体目录=D:\Demo\Media 第二本地镜像=关|开 镜像目录=E:\Mirror",
        "界面主题=深色|浅色 数据表密度=舒适|紧凑 界面动画=开|关 毛玻璃与环境光=开|关 毛玻璃强度=65 跟随当前游戏背景=开|关",
        "备份格式=Zip|Simple 压缩方式=Deflate|Zstd|不压缩 完整版本数=5 每组差异版本数=10 压缩等级=6 恢复前备份=开|关",
        "自动保护=开|关 默认备份间隔分钟=15 游戏退出时备份=开|关 最近保护窗口天数=30|7|90 会话路径侦测=开|关",
        "启用云端上传=开|关 暂停上传队列=关|开 云端目标=demo:Orbit 自动重试=开|关",
        "自动同步媒体=开|关 检测外部启动的游戏=开|关 进程轮询秒数=5 Steam媒体=开|关 Windows截图=开|关 Xbox游戏栏=开|关 平台相邻媒体=关|开 自定义来源=开|关",
        "允许自动启动=关|开 启动延迟秒数=5 工具退出策略=保留|关闭 已有实例=跳过|激活",
        "任务通知=开|关 通知级别=全部|警告|错误 免打扰时段=关|开 开始分钟=1320 结束分钟=420",
        "启动Worker=开|关 自动刷新首页=开|关 刷新间隔秒数=30 启用健康巡检=开|关 巡检间隔分钟=60 过期天数=7 安全模式=关|开"
    };
    Dictionary<string,string> preferences=new(), draft=new(), snapshot;
    string search="";
    DateTime muteUntil;
    string Pref(string label)=>preferences.TryGetValue(label,out var value)?value:"";
    static bool Valid(string name,string value)
    {
        if(string.IsNullOrWhiteSpace(value))return false;
        if(name.EndsWith("目录")||name.EndsWith("路径"))return value.Length>3&&value[1]==':'&&value[2]=='\\';
        int max=name=="毛玻璃强度"?100:name=="压缩等级"?9:name=="开始分钟"||name=="结束分钟"?1439:10000;
        if(name.EndsWith("分钟")||name.EndsWith("秒数")||name.EndsWith("版本数")||name.EndsWith("天数")||max!=10000)
            return int.TryParse(value,out var n)&&n>=0&&n<=max;
        return true;
    }
    void ApplyPreferences()
    {
        foreach(var item in draft)
            if(!Valid(item.Key,item.Value)){
                search=item.Key;Go(7,Array.FindIndex(groups,g=>g.Contains(item.Key+"=")));Say("检查输入 · "+item.Key);return;
            }
        foreach(var entry in draft)preferences[entry.Key]=entry.Value;
        if(draft.ContainsKey("界面主题"))light=Pref("界面主题")=="浅色";
        if(draft.ContainsKey("界面动画"))quiet=Pref("界面动画")=="关";
        draft.Clear();Close();Draw();Say("已保存至本次会话");
    }
    void Settings()
    {
        int group=active[7];
        if(group==10){Add(Box(T("◈   GameSaveCenter    /    Orbit",24,Accent,true),T("UI Preview    1.0    ·    WPF    /    Playnite"),T("此视图使用模拟数据，关闭后重置。",14,Good),B("预览控制台",ConsolePanel)));return;}
        if(group==9){
            Add(Box(T("设置快照",18,null,true),T("仅保留在内存中。导入后可以继续编辑，保存才应用。",13,Hint),
                Row(B("生成快照",()=>{snapshot=new(preferences);Draw();Say("已生成快照");},true),
                    B("预览导入",()=>{
                        if(snapshot==null){Say("请先生成快照");return;}
                        Show("迁移预览",T(string.Join("\n",snapshot.Keys.Union(preferences.Keys).Where(k=>!snapshot.ContainsKey(k)||snapshot[k]!=Pref(k)).Select(k=>k+"    "+Pref(k)+" → "+(snapshot.ContainsKey(k)?snapshot[k]:"默认")))),
                            B("载入草稿",()=>{
                                draft.Clear();
                                foreach(var field in groups.SelectMany(g=>g.Split())){
                                    var parts=field.Split('=');
                                    draft[parts[0]]=snapshot.TryGetValue(parts[0],out var v)?v:parts[1].Split('|')[0];
                                }
                                Go(7);
                            },true));
                    })),T(snapshot==null?"暂无快照":"当前快照包含 "+snapshot.Count+" 个自定义值",13,Hint)));return;
        }
        var input=Input("跨分类搜索设置",search);
        void Find(){search=input.Text.Trim();Draw();Viewer.ScrollToHome();}
        input.KeyDown+=(_,e)=>{if(e.Key==Key.Enter)Find();};
        Add(Row(SearchBox(input,"搜索全部设置…"),B("搜索设置",Find),B("清除",()=>{search="";Draw();}),
            B("保存设置",ApplyPreferences,true),B("放弃草稿",()=>{draft.Clear();Draw();}),
            B("恢复默认",()=>Show("选择恢复范围",T("恢复后仍需保存。"),
                B("当前分类",()=>Defaults(new[]{groups[group]})),B("全部分类",()=>Defaults(groups))))));
        void Defaults(IEnumerable<string> list){
            foreach(var spec in list.SelectMany(g=>g.Split())){
                var pair=spec.Split('=');draft[pair[0]]=pair[1].Split('|')[0];
            }
            Close();Draw();
        }
        if(group==7&&search==""){
            var mute=Row(T(muteUntil>DateTime.Now?"已静音至 "+muteUntil.ToString("HH:mm"):"临时静音"));
            foreach(int minutes in new[]{15,60,240,0})mute.Children.Add(B(minutes==0?"解除":minutes+" 分钟",()=>{muteUntil=DateTime.Now.AddMinutes(minutes);Draw();}));
            Add(mute);
        }
        int count=0;
        for(int g=0;g<groups.Length;g++){
            if(search==""&&g!=group)continue;
            var content=Stack(T(menus[7].Split()[g],17,null,true));
            foreach(var spec in groups[g].Split()){
                var parts=spec.Split('=');string label=parts[0];
                if(label.IndexOf(search,StringComparison.OrdinalIgnoreCase)<0)continue;
                count++;
                var options=parts[1].Split('|');
                string value=draft.TryGetValue(label,out var raw)?raw:preferences.TryGetValue(label,out var p)?p:options[0];
                var name=T(label,14);name.Width=compact?130:192;
                var row=Row(name);
                if(options.Length==1){
                    var edit=Input(label,value);
                    edit.Width=compact?165:235;
                    edit.TextChanged+=(_,_)=>{draft[label]=edit.Text;edit.BorderBrush=Valid(label,edit.Text)?Accent:Brushes.Coral;};
                    row.Children.Add(edit);
                    if(label.EndsWith("路径")||label.EndsWith("目录"))
                        row.Children.Add(B("校验",()=>Say(Valid(label,edit.Text)?"示例路径格式正确":"请输入盘符和完整路径")));
                }else foreach(var option in options)row.Children.Add(B(option,()=>{draft[label]=option;Draw();},false,value==option));
                row.Children.Add(B("重置",()=>Defaults(new[]{spec})));
                content.Children.Add(new Border{BorderBrush=Tile,BorderThickness=new Thickness(0,0,0,1),Padding=new Thickness(4,6,4,6),Child=row});
            }
            if(content.Children.Count>1)Add(Box(content));
        }
        Add(T(count==0?"没有匹配的设置":"共 "+count+" 项   ·   仅界面主题、密度和动画影响预览，其他选项用于演示。",13,Hint));
    }
}
