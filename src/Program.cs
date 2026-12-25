using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Input;
using System.Reflection;
using System.Threading.Tasks;
using System.Net;

[assembly: AssemblyTitle("ZOS Browser")]
[assembly: AssemblyDescription("Desktop explorer for z/OSMF data sets")]
[assembly: AssemblyProduct("ZOS Browser")]
[assembly: AssemblyVersion("1.2.1.0")]
namespace ZosBrowser {
 public static class Ui {
    public static object Load(string key) {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(key+".xaml"))
            return XamlReader.Load(stream);
    }
    public static T At<T>(this Window w,string name) where T:class{return (T)w.FindName(name);}
    public static Button Btn(this Window w,string name){return w.At<Button>(name);}
    public static TextBox Box(this Window w,string name){return w.At<TextBox>(name);}
    public static TextBlock Label(this Window w,string name){return w.At<TextBlock>(name);}
    public static Brush Brush(string c){return (Brush)new BrushConverter().ConvertFromString(c);}
    public static void Warn(Window w,string text){MessageBox.Show(w,text,"ZOS Browser",MessageBoxButton.OK,MessageBoxImage.Warning);}
    public static Window Dialog(Window parent,string title,double width,double height) {
        return new Window{Owner=parent,Title=title,Width=width,Height=height,MinWidth=Math.Min(540,width),MinHeight=Math.Min(360,height),
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Brush("#F5F8FC")};
    }
    public static Button Button(string title,bool primary=false) {
        var b=new Button{Content=title,Margin=new Thickness(6,0,0,0)};
        if(primary)b.Style=(Style)Application.Current.FindResource("Primary");return b;
    }
    public static TextBlock Text(string s,double size=14){
        return new TextBlock{Text=s,FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)};
    }
    public static Change Ask(Window parent,string action,Entry source,string target,string host){
        Window w=Dialog(parent,action,600,415);
        var root=new StackPanel{Margin=new Thickness(25)};
        w.Content=new ScrollViewer{Content=root,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var heading=Text(action,23);heading.FontWeight=FontWeights.SemiBold;root.Children.Add(heading);
        root.Children.Add(Text("Source on "+host,13));
        var src=Text(source.Full,16);src.FontFamily=new FontFamily("Consolas");root.Children.Add(src);
        root.Children.Add(Text(source.IsMember?"Destination library and member":"New fully qualified data set name",13));
        var input=new TextBox{Text=target,CharacterCasing=CharacterCasing.Upper,FontFamily=new FontFamily("Consolas"),MaxLength=54};
        root.Children.Add(input);
        bool copy=action=="Paste copy";
        string explanation=copy?(source.IsMember?"Use an existing library and a new member name.":"Allocate a new data set like the source, then copy "+(source.Library?"all members.":"the records.")):
            source.IsMember?"Rename this member inside its current library.":"Rename the catalog entry on this system. The old name will stop working. Storage volumes do not change.";
        var note=Text(explanation+" Existing targets are not intended to be replaced.",13);
        note.Margin=new Thickness(0,14,0,14);note.Foreground=Brush("#485D79");root.Children.Add(note);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        var cancel=Button("Cancel");cancel.IsCancel=true;actions.Children.Add(cancel);
        var ok=Button(copy?"Create copy":action,true);actions.Children.Add(ok);root.Children.Add(actions);
        Change result=null;
        ok.Click+=delegate{
            try{result=new Change(source,input.Text,copy);w.DialogResult=true;}
            catch(Exception ex){Warn(w,ex.Message);}
        };
        w.Loaded+=delegate{input.Focus();input.SelectAll();};w.ShowDialog();return result;
    }
    public static void View(Window parent,string title,string content,ICatalog catalog=null,Entry entry=null) {
        Window w=Dialog(parent,title,900,600);
        var panel=new DockPanel{Margin=new Thickness(18)};w.Content=panel;
        var head=Text(title,18);head.FontWeight=FontWeights.SemiBold;DockPanel.SetDock(head,Dock.Top);panel.Children.Add(head);
        var bar=new DockPanel{Margin=new Thickness(0,0,0,12)};DockPanel.SetDock(bar,Dock.Top);panel.Children.Add(bar);
        var next=Button("Next 200");var prev=Button("Previous");var find=Button("Find next",true);
        foreach(var b in new[]{next,prev,find}){DockPanel.SetDock(b,Dock.Right);bar.Children.Add(b);}
        var phrase=new TextBox{ToolTip="Search this page"};bar.Children.Add(phrase);
        var status=Text("",13);status.Margin=new Thickness(0,10,0,0);DockPanel.SetDock(status,Dock.Bottom);panel.Children.Add(status);
        var body=new TextBox{IsReadOnly=true,FontFamily=new FontFamily("Consolas"),FontSize=15,AcceptsReturn=true,
           Background=Brush("#10243C"),Foreground=Brush("#EBF4FF"),CaretBrush=Brush("#FFFFFF"),Padding=new Thickness(14),
           HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        panel.Children.Add(body);
        int offset=0;bool loading=false;
        Action<string> show=delegate(string data){
            body.Text=data.Replace("\r\n","\n").Replace("\n","\r\n");body.ScrollToHome();
            int n=data==""?0:data.TrimEndOne().Split('\n').Length;
            prev.IsEnabled=offset>0;next.IsEnabled=n>=200;
            status.Text=catalog==null?"Read only":n==0?"No records in this range.":"Records "+(offset+1)+" – "+(offset+n)+"    •    Text view    •    Read only";
        };
        if(catalog==null)prev.Visibility=next.Visibility=Visibility.Collapsed;
        show(content);
        find.Click+=delegate{
            if(phrase.Text==""){phrase.Focus();return;}
            int start=Math.Min(body.Text.Length,body.SelectionStart+body.SelectionLength);
            int pos=body.Text.IndexOf(phrase.Text,start,StringComparison.OrdinalIgnoreCase);
            if(pos<0)pos=body.Text.IndexOf(phrase.Text,StringComparison.OrdinalIgnoreCase);
            if(pos<0){MessageBox.Show(w,"No match on this page.");return;}
            body.Focus();body.Select(pos,phrase.Text.Length);body.ScrollToLine(body.GetLineIndexFromCharacterIndex(pos));
        };
        find.IsDefault=true;
        Func<int,Task> page=async delegate(int delta){
            if(loading)return;loading=true;bar.IsEnabled=false;
            try{string data=await catalog.Read(entry,offset+delta);offset+=delta;show(data);}
            catch(Exception ex){Warn(w,ex.Message);}
            finally{loading=false;bar.IsEnabled=true;}
        };
        prev.Click+=async delegate{await page(-200);};next.Click+=async delegate{await page(200);};
        w.Closing+=(s,e)=>{e.Cancel=loading;};
        w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)w.Close();else if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control){phrase.Focus();phrase.SelectAll();e.Handled=true;}};
        w.ShowDialog();
    }
    static string TrimEndOne(this string text){return text.EndsWith("\n")?text.Substring(0,text.Length-1):text;}
 }
 public static class Program {
    internal static void ConfigureLabPort(Window login){
        var host=login.Box("Host");
        var port=login.Box("Port");
        bool automatic=false;
        port.TextChanged+=delegate{automatic=false;};
        host.TextChanged+=delegate{
            if(host.Text.Trim()==Connection.Lab){
                if(port.Text=="443" || port.Text=="623" || String.IsNullOrWhiteSpace(port.Text)){
                    port.Text=Connection.LabPort;
                    automatic=true;
                }
            }else if(automatic){
                port.Text="443";
                automatic=false;
            }
        };
    }
    [STAThread] public static void Main(){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
        try {
            app.Resources=(ResourceDictionary)Ui.Load("Theme");
            Window login=(Window)Ui.Load("Login");
            app.MainWindow=login;
            var secret=login.At<PasswordBox>("Secret");
            var safe=login.At<CheckBox>("Safe");
            bool busy=false;
            var fingerprint=login.Box("Fingerprint");
            var trust=login.At<Expander>("Trust");
            var address=login.Box("Host");var https=login.Box("Port");
            TextChangedEventHandler changed=delegate{
                secret.Clear();fingerprint.Clear();safe.IsChecked=true;trust.IsExpanded=false;
                trust.Visibility=Connection.IsLab(address.Text,https.Text)?Visibility.Visible:Visibility.Collapsed;
            };
            address.TextChanged+=changed;https.TextChanged+=changed;ConfigureLabPort(login);
            login.Btn("Lab").Click+=delegate{
                secret.Clear();fingerprint.Clear();safe.IsChecked=true;address.Text=Connection.Lab;https.Text=Connection.LabPort;
                login.Box("Pattern").Clear();login.Box("User").Clear();login.Btn("Check").Focus();
            };
            login.Btn("Check").Click+=async delegate{
                if(busy)return;busy=true;
                login.IsEnabled=false;login.Cursor=Cursors.Wait;
                try{
                    var link=new Connection(address.Text,https.Text,fingerprint.Text);
                    string result;bool failed=false;
                    try{result=await link.Test();}
                    catch(Exception ex){result=ex.Message;failed=true;}
                    login.IsEnabled=true;login.Cursor=null;
                    if(link.Presented!=null) CertificateView.Create(login,link,result,failed).ShowDialog();
                    else if(failed)Ui.Warn(login,result+"\n\nNo user ID or password was sent.");
                    else MessageBox.Show(login,result+"\n\nNo user ID or password was sent.","Connection test",MessageBoxButton.OK,MessageBoxImage.Information);
                }catch(Exception ex){Ui.Warn(login,ex.Message+"\n\nNo user ID or password was sent.");}
                finally{login.IsEnabled=true;login.Cursor=null;busy=false;}
            };
            login.Closing+=(s,e)=>{if(busy)e.Cancel=true;};
            safe.Unchecked+=delegate{login.Label("Hint").Text="Writes enabled. Review the host and names before committing.";};
            safe.Checked+=delegate{login.Label("Hint").Text="Your password stays in memory for this session.";};
            Func<bool,Task> start=async delegate(bool demo){
                if(busy)return;busy=true;
                login.IsEnabled=false;login.Cursor=Cursors.Wait;
                ICatalog session=null;
                try{
                    string host=login.Box("Host").Text.Trim(),port=login.Box("Port").Text.Trim();
                    var link=demo?null:new Connection(host,port,fingerprint.Text);
                    string user=demo?"DEMO":Names.Member(login.Box("User").Text);
                    string pattern=demo?"DEMO.**":Names.Pattern(String.IsNullOrWhiteSpace(login.Box("Pattern").Text)?user+".**":login.Box("Pattern").Text);
                    session=demo?(ICatalog)new Demo():new Zosmf(host,port,user,secret.Password,safe.IsChecked!=true,link);
                    secret.Clear();
                    var rows=await session.List(pattern,null);
                    var explorer=new Explorer(session,user,demo?"Local sample data":host+":"+port,pattern,rows);
                    login.Hide();explorer.Window.ShowDialog();
                }catch(Exception ex){Ui.Warn(login,ex.Message);}
                finally{
                    if(session!=null)session.Dispose();
                    if(!login.IsVisible)fingerprint.Clear();
                    secret.Clear();safe.IsChecked=true;
                    busy=false;login.IsEnabled=true;login.Cursor=null;
                    if(!login.IsVisible)login.Show();
                }
            };
            login.Btn("Connect").Click+=async delegate{await start(false);};
            login.Btn("Demo").Click+=async delegate{await start(true);};
            login.Loaded+=delegate{login.Box("Host").Focus();};
            app.Run(login);
        }catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"ZOS Browser");}
    }
 }
}
