using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Automation;

namespace Orbit;
public partial class Studio : UserControl
{
    readonly string[] sections = "首页 存档中心 修改器中心 媒体中心 任务中心 通知收件箱 维护中心 设置".Split();
    readonly string[] menus = {
        "总览 最近活动 游戏保护 风险与提醒",
        "历史存档 存档路径 保护策略 比较与保留 进度画廊 云端状态 游戏会话 游戏诊断",
        "已绑定工具 导入确认 FLiNG在线库 可下载版本 工具设置",
        "媒体库 媒体收件箱 重复媒体 媒体对比 媒体来源",
        "任务队列 人工待办 任务历史",
        "全部通知 未读 已读 需要处理",
        "诊断概览 问题列表 环境健康 云端队列 设备状态 存储分析 保留策略 数据迁移 元数据灾备 进程映射 隔离与恢复 异常与审计",
        "常规与目录 外观与可访问性 备份与恢复 自动保护 云端同步 自动化与媒体 修改器 通知 高级设置 设置迁移 关于"
    };
    readonly string[] games={"霜境远征","星际边域","青岚古寺","极限竞速"};
    readonly BitmapSource[] pictures = new BitmapSource[4];
    readonly int[] active=new int[8];
    int page, game, index, sub, toastId;
    bool contrast,light, quiet, narrow, compact, offline;
    double speed=1;
    string tab => menus[page].Split()[active[page]];
    static Brush Hex(string value) => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+value));
    Brush Ink=>contrast?Hex("FFFFFF"):Hex(light?"192035":"EEF1FC");
    Brush Hint=>contrast?Hex("F4F4F4"):Hex(light?"515C76":"A8B3CC");
    Brush Card=>contrast?Hex("080808"):Hex(light?"FFFFFF":"202637");
    Brush Tile=>contrast?Hex("242424"):Hex(light?"E7ECF8":"2B3349");
    Brush Accent=>contrast?Hex("FFE866"):Hex(light?"5048C6":"AAA8FF");
    Brush Selected=>contrast?Hex("243B6D"):Hex(light?"DADFFF":"3B4369");
    Brush Good=>contrast?Hex("82FFCE"):Hex(light?"087056":"79E6C0");
    Brush Base=>contrast?Hex("000000"):Hex(light?"F1F4FB":"121725");
    public Studio(int start=0)
    {
        InitializeComponent();
        var source=new BitmapImage(new Uri("pack://application:,,,/OrbitPreview;component/Worlds.png"));
        int w=source.PixelWidth/2,h=source.PixelHeight/2;
        for(int i=0;i<4;i++) pictures[i]=new CroppedBitmap(source,new Int32Rect(i%2*w,i/2*h,w-1,h-1));
        SizeChanged+=(_,e)=>{
            if(narrow!=(ActualWidth<990)||compact!=(ActualWidth<760)){
                narrow=ActualWidth<990;compact=ActualWidth<760;Draw();
            }
        };
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape&&Shade.IsVisible){Close();e.Handled=true;}};
        Seed();page=start;Draw();
    }
    TextBlock T(string text,double size=14,Brush color=null,bool bold=false)=>new TextBlock{
        Text=text,TextWrapping=TextWrapping.Wrap,FontSize=size,Foreground=color??Ink,
        FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(2,4,2,4)};
    FrameworkElement SearchBox(TextBox input,string hint)
    {
        var holder=new Grid();
        holder.Children.Add(input);
        var caption=T(hint,12,Hint);
        caption.IsHitTestVisible=false;caption.VerticalAlignment=VerticalAlignment.Center;
        caption.Margin=new Thickness(12,0,0,0);
        holder.Children.Add(caption);
        void Sync()=>caption.Visibility=input.Text.Length==0&&!input.IsKeyboardFocused?Visibility.Visible:Visibility.Collapsed;
        input.TextChanged+=(_,_)=>Sync();input.IsKeyboardFocusedChanged+=(_,_)=>Sync();Sync();
        return holder;
    }
    Button B(string label,Action click,bool primary=false,bool selected=false,FrameworkElement content=null)
    {
        var b=new Button{Style=(Style)Resources["Tap"],Content=content??T(label,13,primary?(light&&!contrast?Brushes.White:Base):selected?Accent:Ink,primary||selected),
            Background=primary?Accent:selected?Selected:Tile,Padding=new Thickness(11,5,11,5),Margin=new Thickness(2,3,4,3),
            RenderTransformOrigin=new Point(.5,.5),RenderTransform=new ScaleTransform()};
        AutomationProperties.SetName(b,label);
        b.Click+=(_,_)=>click();
        b.PreviewMouseLeftButtonDown+=(_,_)=>{
            var scale=(ScaleTransform)b.RenderTransform;
            if(Motion)foreach(var p in new[]{ScaleTransform.ScaleXProperty,ScaleTransform.ScaleYProperty})
                scale.BeginAnimation(p,new DoubleAnimation(1,.97,TimeSpan.FromMilliseconds(85/speed)){AutoReverse=true});
        };
        return b;
    }
    static StackPanel Stack(params UIElement[] nodes){var s=new StackPanel();foreach(var n in nodes)s.Children.Add(n);return s;}
    static WrapPanel Row(params UIElement[] nodes){var s=new WrapPanel();foreach(var n in nodes)s.Children.Add(n);return s;}
    Border Box(params UIElement[] nodes)=>new Border{Background=Card,CornerRadius=new CornerRadius(12),Padding=new Thickness(14),Margin=new Thickness(2,5,4,6),Child=Stack(nodes)};
    void Add(params UIElement[] nodes){foreach(var n in nodes) Body.Children.Add(n);}
    Image Pic(int id,double height)=>new Image{Source=pictures[id%4],Stretch=Stretch.UniformToFill,Height=height,ClipToBounds=true};
    void Split(UIElement a,UIElement b)
    {
        if(narrow){Add(a,b);return;}
        var g=new Grid();g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.55,GridUnitType.Star)});
        g.ColumnDefinitions.Add(new ColumnDefinition());Grid.SetColumn(b,1);g.Children.Add(a);g.Children.Add(b);Add(g);
    }
    bool Motion=>!quiet&&SystemParameters.ClientAreaAnimation;
    void Enter(FrameworkElement element,int ms=180)
    {
        var offset=new TranslateTransform();element.RenderTransform=offset;
        element.BeginAnimation(OpacityProperty,null);
        if(!Motion)return;
        var duration=TimeSpan.FromMilliseconds(ms/speed);
        element.BeginAnimation(OpacityProperty,new DoubleAnimation(.35,1,duration));
        offset.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(8,0,duration){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
    }
    IInputElement focus;
    void Close(){Shade.Visibility=Visibility.Collapsed;Frame.IsEnabled=true;Dialog.Children.Clear();focus?.Focus();}
    void Show(string title,params UIElement[] nodes)
    {
        if(!Shade.IsVisible)focus=Keyboard.FocusedElement;
        Frame.IsEnabled=false;Shade.Visibility=Visibility.Visible;Sheet.Background=Card;
        Dialog.Children.Clear();Dialog.Children.Add(T(title,21,null,true));
        foreach(var n in nodes)Dialog.Children.Add(n);
        var close=B("关闭   Esc",Close);Dialog.Children.Add(close);close.Focus();Enter(Sheet);
    }
    async void Say(string text)
    {
        int id=++toastId;Toast.Child=T(text,14,Base,true);Toast.Background=Ink;Toast.Visibility=Visibility.Visible;Enter(Toast);
        await Task.Delay(2100);if(id==toastId)Toast.Visibility=Visibility.Collapsed;
    }
    void Go(int target,int item=0)
    {
        if(page==7&&target==7&&active[7]!=item)search="";
        int previous=page, previousTab=active[page];
        Close();page=target;active[page]=item;index=sub=0;Viewer.ScrollToHome();Draw();Enter(Body);
        if(previous==page&&previousTab!=item&&Motion){
            var selected=(FrameworkElement)Tabs.Children[item];
            var slide=new TranslateTransform();
            selected.RenderTransform=slide;
            slide.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(Math.Sign(previousTab-item)*12,0,
                TimeSpan.FromMilliseconds(160/speed)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
        }
    }
    static UIElement Detach(Button button, UIElement content){button.Content=null;return content;}
    void Draw()
    {
        Root.Background=Base;Rail.Background=Card;Frame.ColumnDefinitions[0].Width=new GridLength(narrow?64:186);
        Rail.Children.Clear();Bar.Children.Clear();Tabs.Children.Clear();Body.Children.Clear();
        var logo=T(narrow?"  ◈":"  ◈  GameSaveCenter",narrow?24:16,Accent,true);
        logo.Margin=new Thickness(6,16,0,22);DockPanel.SetDock(logo,Dock.Top);Rail.LastChildFill=true;Rail.Children.Add(logo);
        var nav=Stack();
        for(int i=0;i<sections.Length;i++){
            int n=i;
            var icon=T(new[]{"\uE80F","\uE74E","\uE90F","\uEB9F","\uE9D5","\uE715","\uEA18","\uE713"}[i],17,i==page?Accent:Hint);
            icon.FontFamily=new FontFamily("Segoe MDL2 Assets");
            var line=new StackPanel{Orientation=Orientation.Horizontal};line.Children.Add(icon);
            if(!narrow)line.Children.Add(T("   "+sections[i],14,Ink,i==page));
            var button=B(sections[i],()=>Go(n,active[n]),false,i==page,line);
            button.Margin=new Thickness(7,2,7,2);button.ToolTip=sections[i];if(i!=page)button.Background=Brushes.Transparent;
            else button.Content= new Border{Child=Detach(button,line),BorderThickness=new Thickness(3,0,0,0),BorderBrush=Accent,Padding=new Thickness(narrow?1:4,0,0,0)};
            nav.Children.Add(button);
        }
        Rail.Children.Add(new ScrollViewer{Style=null,Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        Bar.Children.Add(T(sections[page]+"   ",22,null,true));
        Bar.Children.Add(B(games[game]+"   ⌄",()=>Show("切换示例游戏",games.Select((name,i)=>(UIElement)B(name,()=>{game=i;Go(page,active[page]);},false,i==game)).ToArray())));
        Bar.Children.Add(B(light?"深色":"浅色",()=>{contrast=false;light=!light;preferences["界面主题"]=light?"浅色":"深色";Draw();}));
        Bar.Children.Add(B("预览控制台",ConsolePanel));
        Bar.Children.Add(T(offline?"  ●  模拟离线":"  ●  DEMO",12,Good,true));
        var labels=menus[page].Split(); for(int k=0;k<labels.Length;k++){ int current=k;
            bool on=current==active[page];
            var btn=B(labels[current],()=>Go(page,current),false,on);if(!on)btn.Background=Brushes.Transparent;Tabs.Children.Add(btn);
        }
        switch(page){
            case 0:Home();break;case 1:Saves();break;case 2:Tools();break;case 3:Media();break;
            case 4:Jobs();break;case 5:Messages();break;case 6:Health();break;case 7:Settings();break;
        }
    }
    void ConsolePanel()=>Show("设计预览   /   仅内存",
        T("动画速度",14,Hint),Row(new[]{.25,.5,1,2}.Select(v=>B(v+" ×",()=>{speed=v;Close();Enter(Body);},false,speed==v)).ToArray()),
        B(quiet?"开启动画":"减少动画",()=>{quiet=!quiet;preferences["界面动画"]=quiet?"关":"开";Close();}),
        B(contrast?"退出高对比预览":"高对比预览",()=>{contrast=!contrast;Close();Draw();}),
        B("生成 1 万条历史版本",()=>{
            Current.Versions=Enumerable.Range(1,10000).Select(i=>"今天  #"+i.ToString("D5")+"  ·  自动备份").ToList();
            day=null;onlyStars=false;queries.Remove("历史存档");grids.Remove("历史版本");Go(1);
        }),
        B("模拟空历史",()=>{Current.Versions.Clear();Go(1);}),
        B(offline?"恢复在线":"模拟上传失败",()=>{offline=!offline;Close();Draw();}),
        B(partialFailure?"关闭部分失败":"模拟媒体批量归类部分失败",()=>{partialFailure=!partialFailure;Close();}),
        B("重播入场动画",()=>{Close();Enter(Body);}),
        B("重置演示数据",Reset));
}
