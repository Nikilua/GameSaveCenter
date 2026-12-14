using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;

namespace Orbit;
public partial class Studio
{
    sealed class Query
    {
        public string Search="";
        public Dictionary<string,string> Values=new();
        public Dictionary<string,Query> Presets=new();
        public bool Reverse;
        public void Copy(Query q){
            Search=q.Search;Reverse=q.Reverse;Values=new Dictionary<string,string>(q.Values);
        }
        public bool Matches(string text,int age,string gameName)
        {
            if(text.IndexOf(Search,StringComparison.OrdinalIgnoreCase)<0)return false;
            foreach(var pair in Values){
                var value=pair.Value;
                if(pair.Key=="时间"){
                    if(value=="今天"&&age!=0||value=="昨天"&&age!=1||value=="近7天"&&age>=7||value=="近30天"&&age>=30)return false;
                }else if(pair.Key=="范围"){
                    if(value=="最近任务"&&age>=7)return false;
                }else if(pair.Key=="游戏"&&value=="当前游戏"){
                    if(!text.Contains(gameName))return false;
                }else if(!text.Contains(value))return false;
            }
            return true;
        }
    }
    readonly Dictionary<string,Query> queries=new();
    const string TimeFilter="时间 今天 昨天 近7天 近30天";
    string GameFilter=>"游戏 当前游戏 "+string.Join(" ",games);
    TextBox Input(string label,string value)
    {
        var input=new TextBox{Text=value,Width=165,Padding=new Thickness(8,6,8,6),Margin=new Thickness(2,4,6,4),
            Background=Base,Foreground=Ink,CaretBrush=Ink,BorderBrush=Selected,ToolTip=label};
        AutomationProperties.SetName(input,label);return input;
    }
    int[] Refine(string scope,string[] rows,params string[] groups)
    {
        if(!queries.TryGetValue(scope,out var q))queries[scope]=q=new Query();
        void Update(){index=0;Close();Draw();}
        var input=Input("搜索"+scope+" · 回车应用",q.Search);
        void Search(){q.Search=input.Text.Trim();Update();}
        input.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;Search();}};
        var bar=Row(input,B("搜索",Search));
        foreach(var spec in groups){
            var choices=spec.Split();var name=choices[0];
            bool has=q.Values.TryGetValue(name,out string selected);
            bar.Children.Add(B((has?selected:name)+"  ⌄",()=>{
                var options=Row(B("全部",()=>{q.Values.Remove(name);Update();}));
                foreach(var choice in choices.Skip(1))options.Children.Add(B(choice,()=>{q.Values[name]=choice;Update();},false,choice==selected));
                Show("筛选"+name,options);
            },false,has));
        }
        bar.Children.Add(B(q.Reverse?"↑ 升序":"↓ 降序",()=>{q.Reverse=!q.Reverse;Update();}));
        bar.Children.Add(B("筛选预设",()=>Presets(q)));
        bar.Children.Add(B("清空",()=>{q.Copy(new Query());Update();}));
        var ids=Enumerable.Range(0,rows.Length).Where(i=>q.Matches(rows[i],Age(rows[i]),games[game])).ToArray();
        if(q.Reverse)Array.Reverse(ids);
        bar.Children.Add(T("  "+ids.Length+" / "+rows.Length,12,Hint));Add(bar);
        return ids;
    }
    static int Age(string text)=>text.Contains("昨天")?1:text.Contains("周三")?3:text.Contains("上月")?35:text.Contains("上周")?8:0;
    void Presets(Query q)
    {
        var input=Input("预设名称","预设 "+(q.Presets.Count+1));
        var items=Stack();
        foreach(var entry in q.Presets){
            items.Children.Add(Row(B(entry.Key,()=>{q.Copy(entry.Value);index=0;Close();Draw();},true),
                B("重命名",()=>{string name=input.Text.Trim();if(name==""||q.Presets.ContainsKey(name)){Say("请输入未使用的名称");return;}
                    q.Presets.Remove(entry.Key);q.Presets[name]=entry.Value;Presets(q);}),
                B("删除",()=>{q.Presets.Remove(entry.Key);Presets(q);})));
        }
        Show("筛选预设",T("输入名称后保存或重命名，点击已有名称应用。",13,Hint),Row(input,B("保存当前条件",()=>{
            string name=input.Text.Trim();if(name==""||q.Presets.ContainsKey(name)){Say("请输入未使用的名称");return;}
            var copy=new Query();copy.Copy(q);q.Presets[name]=copy;Presets(q);},true)),items);
    }
    readonly HashSet<string> hidden=new();
    void Table(string title,string[] rows,Action<string> open)
    {
        string[] columns={"时间","游戏","状态"};
        void Layout(){
            var choices=Stack();
            foreach(string name in columns){
                string key=title+name;
                choices.Children.Add(B((hidden.Contains(key)?"○   ":"✓   ")+name,()=>{
                    if(!hidden.Remove(key))hidden.Add(key);Draw();Layout();}));
            }
            Show("显示列",choices,B("重置布局",()=>{foreach(var col in columns)hidden.Remove(title+col);Close();Draw();}));
        }
        Add(Row(B("显示列  ⌄",Layout),B("批量操作",()=>Show("批量操作",T("当前结果 "+rows.Length+" 项"),
            page==5?B("筛选结果全部已读",()=>{foreach(string x in rows)read.Add(x);Close();Draw();}):
            B("重试可恢复任务",()=>{Close();if(offline){Say("模拟离线中");return;}
                foreach(var x in rows.Where(x=>x.Contains("失败")))news[news.IndexOf(x)]=x.Replace("失败","完成");
                failed=news.Any(x=>x.Contains("失败"));Draw();Say("已重试可恢复项");})))));
        string Format(string x){
            var bits=x.Split('·');
            return string.Join("    ·    ",bits.Where((_,i)=>i>=3||!hidden.Contains(title+columns[i])));
        }
        Records(title,rows.Select(Format).ToArray(),i=>Box(T("执行详情",17,null,true),T(rows[i]),T("示例记录   /   仅本次会话",13,Hint),
            Row(B(page==5?"标为已读":rows[i].Contains("失败")?"重试上传":"查看活动",()=>open(rows[i]),true),
                B("关联游戏",()=>{var n=Array.FindIndex(games,g=>rows[i].Contains(g));if(n>=0)game=n;Go(1);}))));
    }
}
