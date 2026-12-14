using System.Windows;
using System.Windows.Controls;
#if !STANDALONE
using Playnite.SDK;
using Playnite.SDK.Plugins;
#endif
namespace Orbit;
#if STANDALONE
static class Entry
{
    [STAThread]
    static int Main(string[] args)
    {
        var app = new Application();
        var view = new Studio();
        if (args.Length > 0){
            try{return view.Check(args[0]);}
            catch(Exception error){System.IO.File.WriteAllText(System.IO.Path.Combine(args[0],"result.txt"),error.ToString());return 1;}
        }
        return app.Run(new Window { Title="GameSaveCenter   /   UI Preview", Width=1280, Height=820,
            MinWidth=620, MinHeight=500, WindowStartupLocation=WindowStartupLocation.CenterScreen, Content=view });
    }
}
#else
public sealed class Preview : GenericPlugin
{
    public override Guid Id {get;} = new Guid("8b63abcd-03bf-4f83-9d64-63d6af63a85b");
    public Preview(IPlayniteAPI api) : base(api) { Properties = new GenericPluginProperties { HasSettings=true }; }
    public override IEnumerable<SidebarItem> GetSidebarItems()
    {
        yield return new SidebarItem { Title="GameSaveCenter · UI Demo", Type=SiderbarItemType.View,
            Icon=new TextBlock {Text="◈",FontSize=26,Foreground=System.Windows.Media.Brushes.MediumSlateBlue},
            Opened=()=>new Studio() };
    }
    public override UserControl GetSettingsView(bool firstRunSettings) => new Studio(7);
}
#endif
