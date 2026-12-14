using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Automation;

namespace Orbit;
public partial class Studio
{
    sealed class TableState
    {
        public int Page, Sort=-1, Size=5;
        public bool Desc;
        public Dictionary<string,double> Width=new();
        public Dictionary<string,Dictionary<string,double>> Saved=new();
    }
    readonly Dictionary<string,TableState> grids=new();
    void GridView(string key,string headings,string[][] rows,Func<int,UIElement> inspector,params UIElement[] actions)
    {
        if(!grids.TryGetValue(key,out var state))grids[key]=state=new TableState();
        var labels=headings.Split();
        var order=Enumerable.Range(0,rows.Length).ToArray();
        if(state.Sort>=0)
        {
            string SortValue(int id)=>rows[id][state.Sort];
            order=state.Desc?order.OrderByDescending(SortValue).ToArray():order.OrderBy(SortValue).ToArray();
        }
        int last=Math.Max(0,(rows.Length-1)/state.Size);
        state.Page=Math.Min(last,state.Page);
        var visible=order.Skip(state.Page*state.Size).Take(state.Size).ToArray();
        var grid=new DataGrid{Style=null,Background=Card,Foreground=Ink,RowBackground=Card,AlternatingRowBackground=Tile,
            AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,CanUserReorderColumns=false,CanUserResizeRows=false,
            SelectionMode=DataGridSelectionMode.Single,HeadersVisibility=DataGridHeadersVisibility.Column,BorderThickness=new Thickness(0),
            GridLinesVisibility=DataGridGridLinesVisibility.None,RowHeight=Pref("数据表密度")=="紧凑"?32:42,
            ColumnHeaderHeight=36,MaxHeight=340,EnableRowVirtualization=true,EnableColumnVirtualization=true};
        AutomationProperties.SetName(grid,key);
        var cells=new Style(typeof(DataGridCell));
        cells.Setters.Add(new Setter(BorderThicknessProperty,new Thickness(0)));
        var selected=new Trigger{Property=DataGridCell.IsSelectedProperty,Value=true};
        selected.Setters.Add(new Setter(BackgroundProperty,Selected));
        selected.Setters.Add(new Setter(ForegroundProperty,Ink));
        cells.Triggers.Add(selected);grid.CellStyle=cells;
        grid.Resources[SystemColors.InactiveSelectionHighlightBrushKey]=Selected;
        grid.Resources[SystemColors.InactiveSelectionHighlightTextBrushKey]=Ink;
        var header=new Style(typeof(DataGridColumnHeader));
        header.Setters.Add(new Setter(BackgroundProperty,Tile));header.Setters.Add(new Setter(ForegroundProperty,Ink));
        header.Setters.Add(new Setter(PaddingProperty,new Thickness(8,0,0,0)));grid.ColumnHeaderStyle=header;
        var text=new Style(typeof(TextBlock));
        text.Setters.Add(new Setter(MarginProperty,new Thickness(8,0,4,0)));
        text.Setters.Add(new Setter(VerticalAlignmentProperty,VerticalAlignment.Center));
        text.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
        for(int i=0;i<labels.Length;i++)
        {
            string label=labels[i];
            if(state.Width.TryGetValue(label,out double width)&&width<0)continue;
            var column=new DataGridTextColumn{Header=label+(i==state.Sort?(state.Desc?" ↓":" ↑"):""),
                Binding=new Binding("["+i+"]"),SortMemberPath=i.ToString(),CanUserSort=true,
                Width=width>0?width:i==0?140:106,MinWidth=68,ElementStyle=text};
            grid.Columns.Add(column);
        }
        void Capture(){
            foreach(var c in grid.Columns)if(c.ActualWidth>0)state.Width[labels[int.Parse(c.SortMemberPath)]]=c.ActualWidth;
        }
        grid.AddHandler(Thumb.DragCompletedEvent,new DragCompletedEventHandler((_,_)=>Capture()),true);
        void Layout(){
            Capture();
            var toggles=Row();var layouts=Stack();var name=Input("视图名称","视图 "+(state.Saved.Count+1));
            foreach(var col in labels){
                bool off=state.Width.TryGetValue(col,out var width)&&width<0;
                toggles.Children.Add(B((off?"○ ":"✓ ")+col,()=>{
                    if(!off&&grid.Columns.Count<=1){Say("至少保留一列");return;}
                    state.Width[col]=off?110:-1;Close();Draw();
                },false,!off));
            }
            foreach(var saved in state.Saved)
                layouts.Children.Add(Row(B(saved.Key,()=>{state.Width=new(saved.Value);Close();Draw();},true),
                    B("删除",()=>{state.Saved.Remove(saved.Key);Layout();})));
            Show("表格视图   /   "+key,T("拖动表头边缘调宽，点击表头排序。",13,Hint),toggles,
                Row(name,B("保存当前布局",()=>{
                    if(name.Text.Trim()==""){Say("请输入名称");return;}
                    state.Saved[name.Text.Trim()]=new(state.Width);Layout();
                },true)),layouts,B("重置布局",()=>{state.Width.Clear();state.Sort=-1;Close();Draw();}));
        }
        grid.Sorting+=(_,e)=>{
            e.Handled=true;Capture();int col=int.Parse(e.Column.SortMemberPath);
            state.Desc=state.Sort==col&&!state.Desc;state.Sort=col;state.Page=0;Draw();
        };
        var bar=Body.Children.Count>0?Body.Children[Body.Children.Count-1] as WrapPanel:null;
        if(bar==null){bar=Row();Add(bar);}
        bar.Children.Add(B("表格视图  ⌄",Layout));foreach(var a in actions)bar.Children.Add(a);
        if(rows.Length==0){Add(Box(T("没有匹配的记录",17),T("清空筛选或更换日期后重试",13,Hint)));return;}
        if(!visible.Contains(index))index=visible[0];
        grid.ItemsSource=visible.Select(i=>rows[i]).ToArray();grid.SelectedIndex=Array.IndexOf(visible,index);
        var details=new ContentControl{Style=null,Content=inspector(index)};
        grid.SelectionChanged+=(_,_)=>{
            if(grid.SelectedIndex<0)return;
            index=visible[grid.SelectedIndex];details.Content=inspector(index);Enter(details,140);
        };
        void Turn(int n){Capture();state.Page=Math.Max(0,Math.Min(last,n));Draw();}
        var footer=Row(B("‹",()=>Turn(state.Page-1)),T($"  {state.Page+1} / {last+1}   ·   共 {rows.Length} 条  ",13,Hint),
            B("›",()=>Turn(state.Page+1)),B("每页 "+state.Size,()=>{state.Size=state.Size==5?10:state.Size==10?3:5;Turn(0);}));
        Split(Box(grid,footer),details);
    }
}
