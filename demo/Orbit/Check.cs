#if STANDALONE
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Orbit;
public partial class Studio
{
    internal int Check(string output)
    {
        quiet=true;
        int count=0;
        foreach(bool small in new[]{false,true}){
            light=small;
            var size=small?new Size(680,540):new Size(1280,820);
            for(int p=0;p<menus.Length;p++)
                for(int i=0;i<menus[p].Split().Length;i++){
                    Go(p,i);
                    Measure(size);Arrange(new Rect(size));UpdateLayout();
                    if(Body.Children.Count==0||Rail.Children[1].RenderSize.Width<48)throw new InvalidOperationException(tab);
                    count++;
                    if(i==0&&!small){
                        var image=new RenderTargetBitmap(1280,820,96,96,PixelFormats.Pbgra32);
                        image.Render(this);
                        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
                        using var stream=System.IO.File.Create(System.IO.Path.Combine(output,p+".png"));png.Save(stream);
                    }
                }
        }
        var q=new Query{Search="备份",Values={{"时间","今天"},{"游戏","当前游戏"}}};
        if(news.Count(x=>q.Matches(x,Age(x),games[0]))!=1)throw new Exception("combined filter");
        var saved=new Query();saved.Copy(q);q.Values["时间"]="昨天";
        if(news.Any(x=>q.Matches(x,Age(x),games[0])))throw new Exception("empty");
        q.Copy(saved);
        if(q.Values["时间"]!="今天")throw new Exception("preset");
        foreach(var pair in new[]{new[]{1,0,3},new[]{1,1,4},new[]{3,0,4},new[]{3,1,3},new[]{4,0,5},new[]{6,11,2}}){
            Go(pair[0],pair[1]);
            for(sub=0;sub<pair[2];sub++){Draw();UpdateLayout();}
        }
        IEnumerable<DependencyObject> Children(DependencyObject root){
            yield return root;
            foreach(var node in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
                foreach(var descendant in Children(node))yield return descendant;
        }
        void Click(string label){
            var btn=Children(Shade.Visibility==Visibility.Visible?Dialog:Body).OfType<Button>()
                .FirstOrDefault(b=>AutomationProperties.GetName(b)==label)??throw new Exception("Missing "+label);
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));UpdateLayout();
        }
        Go(1);Click("☆ 收藏");
        if(!Current.Stars.Contains(Current.Versions[0]))throw new Exception("favorite");
        Click("表格视图  ⌄");Click("保存当前布局");Click("✓ 备注");
        if(grids["历史版本"].Width["备注"]!=-1)throw new Exception("hidden");
        Click("表格视图  ⌄");Click("视图 1");
        if(grids["历史版本"].Width.Values.Any(x=>x<0))throw new Exception("restore");
        Click("日历");var calendar=Children(Body).OfType<Calendar>().First();
        calendar.SelectedDate=DateTime.Today.AddDays(-1);
        if(Children(Body).OfType<DataGrid>().First().Items.Count!=1)throw new Exception("day");
        Go(3,1);partialFailure=true;
        int before=Current.Media.Count;
        Click("选择当前结果");Click("归类所选");Click("确认");
        if(retryIds.Length!=1||Current.Media.Count!=before+4)throw new Exception("partial");
        Click("仅重试失败项");Click("批次历史");Click("撤销上次批次");
        if(Current.Media.Count!=before||inbox.Count(x=>x==0)!=5)throw new Exception("undo");
        Go(7,1);Click("紧凑");Click("保存设置");
        if(Pref("数据表密度")!="紧凑"||Valid("开始分钟","1500"))throw new Exception("settings");
        Go(7,9);Click("生成快照");Click("预览导入");Click("载入草稿");
        if(draft.Count<40)throw new Exception("migration");
        Go(4,1);Click("标记完成");
        if(done.Count!=1)throw new Exception("worklist");
        ConsolePanel();Click("生成 1 万条历史版本");Click("›");
        if(grids["历史版本"].Page!=1||Children(Body).OfType<DataGrid>().First().Items.Count!=5)throw new Exception("page");
        ConsolePanel();Click("模拟空历史");
        if(Current.Versions.Count!=0)throw new Exception("empty history");
        Reset();
        System.IO.File.WriteAllText(System.IO.Path.Combine(output,"result.txt"),count+" layouts + interaction checks");
        return 0;
    }
}
#endif
