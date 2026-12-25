using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Threading.Tasks;

namespace ZosBrowser {
 public class Explorer {
    public readonly Window Window;
    readonly ICatalog session;
    readonly DataGrid table;
    readonly string home,server;
    readonly List<string> history=new List<string>();
    class Location {
        public string Mask;public Entry Library;
        public string Title{get{return Library==null?Mask:Library.Dsn;}}
        public string Key{get{return (Library==null?"Catalog ":"Members ")+Title;}}
    }
    Location here;
    Stack<Location> back=new Stack<Location>();
    List<Location> pins=new List<Location>();
    List<Entry> all;
    Entry clip;
    bool busy;
    Entry Selected {get{return table.SelectedItem as Entry;}}
    public Explorer(ICatalog session,string user,string host,string pattern,List<Entry> rows){
        this.session=session;home=pattern;server=host;
        Window=(Window)Ui.Load("Explorer");
        table=Window.At<DataGrid>("Table");
        Window.Title="ZOS Browser   •   "+user+"   /   "+host;
        Window.Label("Server").Text=host;Window.Label("Server").ToolTip=host;
        Window.Label("Session").Text=user;
        Window.Label("Mode").Text=session is Demo?"Offline demo":session.Writable?"Writes enabled":"Read only";
        if(session is Demo || session.Writable){
            Window.At<Border>("ModeBox").Background=Ui.Brush("#FFF0D1");
            Window.Label("Mode").Foreground=Ui.Brush("#875200");
            if(session is Demo)Window.At<System.Windows.Shapes.Ellipse>("Dot").Fill=Ui.Brush("#FFC467");
        }
        Window.Btn("Exit").Click+=delegate{Window.Close();};
        Window.Closing+=(s,e)=>{if(busy)e.Cancel=true;};
        Window.Btn("Help").Click+=delegate{Ui.View(Window,"Quick guide",
          "CATALOG\n\nType a filter like "+user+".** and press Enter.\nDouble-click a library to list members or open a text record viewer.\nClick a column to sort. Pin a view to revisit it in this session.\n\nKEYS\n\nCtrl+F       Filter this list or search the viewer page\nAlt+Left     Back\nF5           Refresh\nEnter        Open selected row\nF2           Rename\nCtrl+C       Stage a copy in the app\nCtrl+V       Choose a new name and confirm the copy\nCtrl+M       Move a data set by changing its qualified name\n\nDATA SAFETY\n\nRead-only sessions cannot write. Disconnect to change mode.\nLibrary copies include all members. Member copies need an existing library.\nMove stays on the same system. References to old names are not updated.\nThe demo resets on disconnect. Pins and activity are session-only.");};
        Window.Btn("Activity").Click+=delegate{Ui.View(Window,"Session activity",String.Join("\n",history.AsEnumerable().Reverse()));};
        Window.Btn("Pin").Click+=delegate{
            var found=pins.FirstOrDefault(x=>x.Key==here.Key);
            if(found!=null)pins.Remove(found);else pins.Add(here);DrawPins();
        };
        Window.Btn("Home").Click+=async delegate{await Navigate(new Location{Mask=home});};
        Window.Btn("Go").Click+=async delegate{await Navigate(new Location{Mask=Window.Box("Address").Text});};
        Window.Btn("Refresh").Click+=async delegate{await Navigate(here);};
        Window.Btn("Back").Click+=async delegate{if(back.Count>0)await Navigate(back.Peek(),true);};
        Window.Box("Address").KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;Click("Go");}};
        Window.Box("Filter").TextChanged+=delegate{Filter();};
        table.SelectionChanged+=delegate{Controls();};
        table.MouseDoubleClick+=(s,e)=>{if(ItemsControl.ContainerFromElement(table,e.OriginalSource as DependencyObject) is DataGridRow)Click("Open");};
        Window.Btn("Open").Click+=async delegate{await Open();};
        Window.Btn("Copy").Click+=delegate{
            clip=Selected;Window.Label("Clip").Text="Copy   /   "+clip.Full;Window.Label("Clip").ToolTip=clip.Full;
            Log("Choose Paste to set the destination.");Controls();
        };
        foreach(string action in new[]{"Paste","Rename","Move"}){
            string a=action;Window.Btn(a).Click+=async delegate{await Edit(a);};
        }
        Window.PreviewKeyDown+=Keys;
        Show(new Location{Mask=pattern},rows);
        Log(session is Demo?"Offline sample data. Changes reset on disconnect.":"Connected. Double-click a row to open it.");
    }
    void Click(string name){
        Button b=Window.Btn(name);
        if(!busy && b.IsEnabled)b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    void Keys(object sender,KeyEventArgs e){
        if(busy)return;
        if(e.Key==Key.F5)Click("Refresh");
        else if(e.SystemKey==Key.Left && Keyboard.Modifiers==ModifierKeys.Alt)Click("Back");
        else if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control){Window.Box("Filter").Focus();Window.Box("Filter").SelectAll();}
        else if(Keyboard.FocusedElement is TextBox)return;
        else if(e.Key==Key.F2)Click("Rename");
        else if(e.Key==Key.Enter && table.IsKeyboardFocusWithin)Click("Open");
        else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.C)Click("Copy");
        else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.V)Click("Paste");
        else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.M)Click("Move");
        else return;
        e.Handled=true;
    }
    void Log(string message){
        history.Add(DateTime.Now.ToString("HH:mm:ss")+"   "+message);
        Window.Label("Status").Text=message;Window.Label("Status").ToolTip=message;
    }
    void DrawPins(){
        var list=Window.At<StackPanel>("Pins");list.Children.Clear();
        if(pins.Count==0)list.Children.Add(new TextBlock{Text="Pin a filter or library for quick access.",Foreground=Ui.Brush("#A3BBD6"),Margin=new Thickness(10,0,8,0),TextWrapping=TextWrapping.Wrap,FontSize=13});
        foreach(var p in pins){
            Location loc=p;
            var b=new Button{Style=(Style)Application.Current.FindResource("Side"),Content=new TextBlock{Text=p.Title,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=150,FontFamily=new FontFamily("Consolas")},ToolTip=p.Key};
            b.Click+=async delegate{await Navigate(loc);};list.Children.Add(b);
        }
        var content=(StackPanel)Window.Btn("Pin").Content;
        ((TextBlock)content.Children[1]).Text=pins.Any(x=>x.Key==here.Key)?"Unpin":"Pin";
    }
    void Controls(){
        var row=Selected;
        bool enabled=row!=null && row.Supported;
        Window.Btn("Open").IsEnabled=enabled && (row.Library||row.Format!="U");
        Window.Btn("Copy").IsEnabled=Window.Btn("Rename").IsEnabled=enabled&&session.Writable;
        Window.Btn("Move").IsEnabled=enabled&&session.Writable&&!row.IsMember;
        Window.Btn("Paste").IsEnabled=clip!=null&&session.Writable;
        Window.Btn("Back").IsEnabled=back.Count>0;
        var label=Window.Label("Detail");
        label.Text=row==null?"Select a row":row.Full+(!enabled?"    /    Metadata only":"");label.ToolTip=label.Text;
    }
    void Filter(){
        if(all==null)return;
        string f=Window.Box("Filter").Text.Trim();
        Window.Label("Placeholder").Visibility=Window.Box("Filter").Text==""?Visibility.Visible:Visibility.Collapsed;
        var rows=all.Where(x=>x.Name.IndexOf(f,StringComparison.OrdinalIgnoreCase)>=0).ToList();
        table.ItemsSource=rows;
        if(rows.Count>0)table.SelectedIndex=0;
        Window.Label("Count").Text=rows.Count+" of "+all.Count+(here.Library==null?" data sets":" members")+(all.Count>=10000?"  •  limit reached":"");
        Window.Label("Empty").Text=rows.Count>0?"":f!=""?"No matching names. Clear the filter.":"No entries found.";
        Controls();
    }
    void Show(Location loc,List<Entry> rows){
        here=loc;all=rows;
        bool members=loc.Library!=null;
        Window.Box("Address").Text=loc.Mask;
        Window.Label("Scope").Text=members?"DATA SETS    /    MEMBERS":"WORKSPACE    /    CATALOG";
        Window.Label("TitleText").Text=members?loc.Title:"Data sets";
        Window.Label("TitleText").ToolTip=loc.Title;
        for(int i=1;i<table.Columns.Count;i++){
            table.Columns[i].Visibility=(members==(i>=5))?Visibility.Visible:Visibility.Collapsed;
        }
        foreach(var col in table.Columns)col.SortDirection=null;
        Window.Box("Filter").Clear();Filter();DrawPins();
    }
    async Task Run(string progress,Func<Task> task){
        if(busy)return;busy=true;
        var content=(Grid)Window.Content;content.IsEnabled=false;Window.Cursor=Cursors.Wait;
        Window.Label("Status").Text=progress;
        try{await task();}
        catch(Exception ex){Log("Failed   /   "+ex.Message);Ui.Warn(Window,ex.Message);}
        finally{busy=false;content.IsEnabled=true;Window.Cursor=null;}
    }
    async Task Navigate(Location loc,bool returning=false){
        await Run("Loading catalog…",async delegate{
            loc.Mask=Names.Pattern(loc.Mask);
            var rows=await session.List(loc.Mask,loc.Library);
            if(returning)back.Pop();else if(here.Key!=loc.Key)back.Push(here);
            Show(loc,rows);Log("Loaded   /   "+loc.Key);
        });
    }
    async Task Open(){
        var row=Selected;if(row==null)return;
        if(row.Library){await Navigate(new Location{Mask=here.Mask,Library=row});return;}
        string data=null;
        await Run("Reading records…",async delegate{data=await session.Read(row,0);Log("Viewed   /   "+row.Full);});
        if(data!=null)Ui.View(Window,row.Full,data,session,row);
    }
    async Task Edit(string action){
        bool copy=action=="Paste";
        var row=copy?clip:Selected;
        if(!session.Writable||row==null)return;
        string target=row.Full;
        if(copy && row.IsMember && here.Library!=null)target=here.Library.Dsn+"("+row.Mem+")";
        var op=Ui.Ask(Window,copy?"Paste copy":action,row,target,server);
        if(op==null)return;
        await Run("Waiting for z/OS…",async delegate{
            await session.Apply(op);
            string summary=action+"   /   "+row.Full+"  →  "+op.Target.Full;
            Log(summary);
            if(!copy && clip!=null && clip.Dsn==row.Dsn){clip=null;Window.Label("Clip").Text="";}
            try{
                Show(here,await session.List(here.Mask,here.Library));
                var targetRow=all.FirstOrDefault(x=>x.Full==op.Target.Full);
                if(targetRow!=null){table.SelectedItem=targetRow;table.ScrollIntoView(targetRow);}
                else Window.Label("Status").Text=summary+"   •   Outside this view";
            }catch(Exception ex){
                Show(here,new List<Entry>());Log("Change succeeded. Refresh failed. "+ex.Message);
                Ui.Warn(Window,"The change succeeded. Do not repeat it. Refresh failed.\n"+ex.Message);
            }
        });
    }
 }
}
