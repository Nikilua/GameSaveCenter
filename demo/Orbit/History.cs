using System.Windows;
using System.Windows.Controls;
namespace Orbit;
public partial class Studio
{
    DateTime? day;
    bool onlyStars;
    ProgressBar taskBar;
    TextBlock taskText;
    void History()
    {
        string Note(string version)=>Current.Notes.TryGetValue(version,out string n)?n:"";
        bool Star(string version)=>Current.Stars.Contains(version);
        if(sub==2){
            var cal=new Calendar{Style=null,SelectedDate=day,DisplayDate=day??DateTime.Today};
            cal.SelectedDatesChanged+=(_,_)=>{day=cal.SelectedDate;index=0;Draw();};
            Split(Box(cal),Box(T(day?.ToString("yyyy 年 M 月 d 日")??"选择日期",18),T("按本地日期查看版本。没有记录时可以清除日期。",13,Hint),
                B("清除日期",()=>{day=null;Draw();})));
        }
        var matches=Refine("历史存档",Current.Versions.Select(x=>x+" "+Note(x)).ToArray(),TimeFilter,"类型 自动备份 手动备份 退出备份");
        var versions=matches.Select(i=>Current.Versions[i]).Where(x=>
            (!onlyStars||Star(x))&&(sub!=2||!day.HasValue||day.Value.Date==DateTime.Today.AddDays(-Age(x)))).ToArray();
        ((WrapPanel)Body.Children[Body.Children.Count-1]).Children.Add(B(onlyStars?"★ 仅收藏":"☆ 仅收藏",()=>{onlyStars=!onlyStars;index=0;Draw();},false,onlyStars));
        UIElement Details(int i)
        {
            string v=versions[i];int id=Current.Versions.IndexOf(v);
            var note=Input("版本备注",Note(v));
            return Box(Pic(Current.Covers.TryGetValue(v,out int cover)?cover:game,138),T(v,16,null,true),T((128+id)+" MB    ·    12 个文件    ·    本地可用",13,Good),
                Row(note,B("保存备注",()=>{Current.Notes[v]=note.Text;Draw();Say("备注已保存");})),
                Row(B("更换封面",()=>Show("选择版本封面",Row(Enumerable.Range(0,4).Select(n=>B(games[n],()=>{Current.Covers[v]=n;Close();Draw();},false,false,new Image{Source=pictures[n],Width=150})).ToArray()))),B(Star(v)?"★ 取消收藏":"☆ 收藏",()=>{if(!Current.Stars.Remove(v))Current.Stars.Add(v);Draw();}),
                    B("恢复预览",()=>Show("恢复预览",T(v),T("12 个模拟文件将被替换"),
                        B("继续确认",()=>Show("确认模拟恢复",T("仅演示动画，无文件操作"),B("确认恢复",()=>{Close();Say("演示恢复完成");},true)),true)),true)));
        }
        if(sub==1){Records("时间线",versions.Select(v=>"◉   "+v+"   "+Note(v)).ToArray(),Details);return;}
        var data=versions.Select(v=>{
            var bits=v.Split('·');int id=Current.Versions.IndexOf(v);
            return new[]{bits[0].Trim(),bits[1].Trim(),(128+id)+" MB","本地可用",(Star(v)?"★ ":"")+Note(v)};
        }).ToArray();
        GridView("历史版本","备份时间 类型 大小 状态 备注",data,Details);
    }
}
