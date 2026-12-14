#if STANDALONE
using System.Windows;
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
        System.IO.File.WriteAllText(System.IO.Path.Combine(output,"result.txt"),count+" layouts");
        return 0;
    }
}
#endif
