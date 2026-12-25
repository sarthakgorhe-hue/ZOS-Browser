using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.IO;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Web.Script.Serialization;

namespace ZosBrowser {
 class Stub : HttpMessageHandler {
    public string Body="{}";public int Code=200;
    public List<string> Requests=new List<string>();
    public bool failCopy;
    public bool paging;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken c) {
        if(req.RequestUri.Scheme!="https"||req.Headers.Authorization.Scheme!="Basic"||!req.Headers.Contains("X-CSRF-ZOSMF-HEADER"))
            throw new Exception("Incorrect headers");
        string body=req.Content==null?"":await req.Content.ReadAsStringAsync();
        Requests.Add(req.Method+" "+req.RequestUri.AbsoluteUri+" "+body);
        if(req.Headers.Contains("X-IBM-Record-Range"))Requests.Add(req.Headers.GetValues("X-IBM-Record-Range").Single());
        if(paging)Body=new JavaScriptSerializer().Serialize(new {items=Enumerable.Range(req.RequestUri.Query.Contains("start=")?1000:0,req.RequestUri.Query.Contains("start=")?2:1001).Select(n=>new {dsname="DEV.A"+n.ToString("0000"),dsorg="PS"}).ToArray()});
        return new HttpResponseMessage((HttpStatusCode)(req.Method==HttpMethod.Post?201:failCopy?500:Code)){Content=new StringContent(Body)};
    }
 }
 class Tests {
    static int n;
    static void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);n++;}
    static void Reject(Action a,string word){
        try{a();}catch(Exception ex){Check(ex.GetBaseException().Message.Contains(word),"reject "+word);return;}
        throw new Exception("Unexpected success "+word);
    }
    static void Render(Window w,string filename,bool save){
        w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-10000;w.Top=-10000;w.ShowInTaskbar=false;w.ShowActivated=false;
        w.Show();w.UpdateLayout();w.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
        var root=(FrameworkElement)w.Content;
        int width=(int)root.ActualWidth,height=(int)root.ActualHeight;
        Check(width>500&&height>350,filename+" layout");
        if(save){
            var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bmp.Render(root);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create("tests/"+filename+".png"))png.Save(f);
        }
    }
    [STAThread] static int Main(string[] args){
      try{
        bool images=args.Contains("--images");
        Check(Names.Dataset("dev.ab#-1")=="DEV.AB#-1","canonical DSN");
        Reject(()=>Names.Dataset("DEV.123"),"qualifier");
        Reject(()=>Names.Dataset("DEV.VERYLONG9"),"qualifier");
        Reject(()=>Names.Dataset("DEV.A/B"),"qualifier");
        Reject(()=>Names.Pattern("**"),"qualifier");
        Reject(()=>Names.Member("BAD-NAME"),"member");
        Reject(()=>Names.Endpoint("https://other/path","443"),"DNS");
        Reject(()=>new Connection(Connection.Lab,"623",""),"10443");
        Reject(()=>new Connection(Connection.Lab,Connection.LabPort,"FF"),"64 hexadecimal");
        Reject(()=>new Connection("other.example.org",Connection.LabPort,new string('A',64)),"64 hexadecimal");
        Reject(()=>new Connection(Connection.Lab,"443",""),"10443");
        var standard=new Connection("example.org","443","");
        Check(standard.Authority=="example.org:443","default HTTPS port always shown");
        var normal=new Connection(Connection.Lab,Connection.LabPort,"");
        Check(normal.Explain(new System.Net.Sockets.SocketException(10061)).Contains("204.90.115.200:10443"),"refusal shows lab port");
        var preview=new Connection("lab.example.org","10443","");
        using(var handler=normal.Handler()){
            Check(!handler.UseDefaultCredentials && !handler.AllowAutoRedirect && !handler.UseCookies,"probe transport defaults");
        }
        using(var key=RSA.Create()){
            key.KeySize=2048;
            var req=new CertificateRequest("CN=LocalOfflineTest",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            using(var cert=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddDays(1)))
            using(var labreq=new HttpRequestMessage(HttpMethod.Get,"https://204.90.115.200:10443/zosmf/info"))
            using(var otherreq=new HttpRequestMessage(HttpMethod.Get,"https://example.org:10443/zosmf/info"))
            using(var chain=new X509Chain()){
                chain.ChainPolicy.RevocationMode=X509RevocationMode.NoCheck;
                chain.Build(cert);
                var errors=SslPolicyErrors.RemoteCertificateNameMismatch|SslPolicyErrors.RemoteCertificateChainErrors;
                Check(!normal.Validate(labreq,cert,chain,errors),"self-signed certificate denied by default");
                Check(normal.Presented.SequenceEqual(cert.RawData),"public certificate available after failed validation");
                string file=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".cer");
                try{
                    CertificateView.Save(file,normal.Presented);
                    using(var saved=new X509Certificate2(file)){
                        Check(!saved.HasPrivateKey && saved.RawData.SequenceEqual(cert.RawData),"DER round trip without private key");
                        Check(Connection.Fingerprint(saved)==Connection.Fingerprint(cert),"saved fingerprint matches");
                    }
                    bool blocked=false;
                    try{CertificateView.Save(file,normal.Presented);}catch(IOException){blocked=true;}
                    Check(blocked,"export does not overwrite");
                }finally{if(File.Exists(file))File.Delete(file);}
                using(var testRequest=new HttpRequestMessage(HttpMethod.Get,"https://lab.example.org:10443/zosmf/info")){
                    preview.Validate(testRequest,cert,chain,errors);
                }
                var pin=new Connection(Connection.Lab,Connection.LabPort,Connection.Fingerprint(cert));
                Check(pin.Validate(labreq,cert,chain,errors),"independently supplied exact lab fingerprint");
                Check(!pin.Validate(otherreq,cert,chain,errors),"lab pin never used for another host");
                var wrong=new Connection(Connection.Lab,Connection.LabPort,new string('0',64));
                Check(!wrong.Validate(labreq,cert,chain,SslPolicyErrors.None),"mismatched fingerprint rejected even with Windows trust");
                Check(!normal.Validate(labreq,null,null,SslPolicyErrors.RemoteCertificateNotAvailable),"missing certificate rejected");
            }
        }
        var demo=new Demo();
        var rows=demo.List("DEMO.**",null).Result;
        Check(rows.Count==10,"demo catalog");
        var lib=rows.Single(x=>x.Name=="DEMO.CBL");
        var mem=demo.List("DEMO.**",lib).Result.First();
        Check(demo.Read(mem,0).Result.Contains("DIVISION"),"text preview");
        Reject(()=>new Change(lib,lib.Name,true),"different");
        Reject(()=>new Change(mem,"DEMO.JCL(X)",false),"same library");
        Reject(()=>demo.Apply(new Change(lib,"DEMO.JCL",true)).Wait(),"already exists");
        demo.Apply(new Change(lib,"DEMO.CLONE",true)).Wait();
        var clone=demo.List("DEMO.CLONE",null).Result.Single();
        Check(demo.List("DEMO.**",clone).Result.Count==5,"whole library copy");
        demo.Apply(new Change(clone,"DEMO.BAK.CLONE",false)).Wait();
        Check(demo.List("DEMO.CLONE",null).Result.Count==0 && demo.List("DEMO.BAK.CLONE",null).Result.Count==1,"move library");
        demo.Apply(new Change(mem,"DEMO.TEST.CBL(NEW)",true)).Wait();
        var dest=rows.Single(x=>x.Name=="DEMO.TEST.CBL");
        var copy=demo.List("DEMO.**",dest).Result.Single(x=>x.Mem=="NEW");
        Check(demo.Read(copy,0).Result==demo.Read(mem,0).Result,"member paste");
        demo.Apply(new Change(copy,"DEMO.TEST.CBL(RENAMED)",false)).Wait();
        Check(demo.List("DEMO.**",dest).Result.Any(x=>x.Mem=="RENAMED"),"member rename");
        var stub=new Stub();
        var api=new Zosmf("zos.example.org","443","DEV","temporary",true,stub);
        stub.Body="{\"items\":[{\"dsname\":\"DEV.A#\",\"dsorg\":\"PO\",\"lrecl\":\"80\",\"recfm\":\"FB\",\"vol\":\"P001\"}]}";
        var item=api.List("DEV.**",null).Result.Single();
        Check(item.Library&&item.Length==80 && item.Volume=="P001" && stub.Requests[0].Contains("dslevel=DEV."),"z/OSMF metadata");
        stub.Body="{\"items\":[{\"member\":\"CODE\",\"cnorc\":4}]}";
        var member=api.List("DEV.**",item).Result.Single();
        Check(member.Records==4 && stub.Requests.Last().Contains("DEV.A%23/member"),"encoded library path");
        stub.Body="records";Check(api.Read(member,200).Result=="records"&&stub.Requests.Last()=="200,200","range header");
        stub.Body="";api.Apply(new Change(member,"DEV.A#(COPY)",true)).Wait();
        Check(stub.Requests.Last().Contains("(COPY)") && stub.Requests.Last().Contains("\"replace\":false") && stub.Requests.Last().Contains("\"member\":\"CODE\""),"copy without replacement");
        api.Apply(new Change(item,"DEV.B",true)).Wait();
        Check(stub.Requests[stub.Requests.Count-2].Contains("{\"like\":\"DEV.A#\"}") && stub.Requests.Last().Contains("\"member\":\"*\""),"allocate then copy PDS");
        api.Apply(new Change(item,"DEV.NEW",false)).Wait();
        Check(stub.Requests.Last().Contains("PUT ")&&stub.Requests.Last().Contains("\"request\":\"rename\""),"move by rename");
        stub.failCopy=true;Reject(()=>api.Apply(new Change(item,"DEV.PARTIAL",true)).Wait(),"incomplete");
        Check(!stub.Requests.Any(x=>x.Contains("DELETE")),"no cleanup deletion");
        stub.failCopy=false;stub.Code=401;Reject(()=>api.List("DEV.**",null).Wait(),"Authentication");
        stub.Code=200;stub.paging=true;
        var big=api.List("DEV.**",null).Result;
        Check(big.Count==1002&&big.Last().Name=="DEV.A1001"&&big.Select(x=>x.Name).Distinct().Count()==1002,"catalog pagination");
        var locked=new Stub();
        var ro=new Zosmf("zos.example.org","443","DEV","temporary",false,locked);
        Reject(()=>ro.Apply(new Change(item,"DEV.B",true)).Wait(),"Read-only");
        Check(locked.Requests.Count==0,"read-only before HTTP");
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        app.Resources=(ResourceDictionary)Ui.Load("Theme");
        var login=(Window)Ui.Load("Login");
        Render(login,"Connect",images);Check(login.At<CheckBox>("Safe").IsChecked==true,"safe default");
        Program.ConfigureLabPort(login);
        login.Box("Host").Text=Connection.Lab;
        Check(login.Box("Port").Text=="10443","manual IBM IP changes default HTTPS port");
        login.Box("Host").Text="example.org";
        Check(login.Box("Port").Text=="443","other hosts retain standard port");
        login.Box("Port").Text="623";login.Box("Host").Text=Connection.Lab;
        Check(login.Box("Port").Text=="10443","terminal port corrected for lab");
        login.Box("Port").Text="8443";login.Box("Host").Text="example.org";
        Check(login.Box("Port").Text=="8443","custom ports preserved");
        var view=CertificateView.Create(login,preview,preview.Explain(new HttpRequestException()),true);
        Render(view,"Certificate",images);view.Close();login.Close();
        var fresh=new Demo();
        var exp=new Explorer(fresh,"DEMO","Local sample data","DEMO.**",fresh.List("DEMO.**",null).Result);
        Window w=exp.Window;Render(w,"Explorer",images);
        var table=w.At<DataGrid>("Table");
        w.Box("Filter").Text="JCL";Check(table.Items.Count==2,"UI filtering");
        w.Box("Filter").Clear();w.Btn("Open").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(table.Items.Count==5&&w.Btn("Back").IsEnabled,"open library");
        w.Btn("Copy").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(w.Btn("Paste").IsEnabled,"internal clipboard");
        w.Btn("Back").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Check(table.Items.Count==10,"back");
        w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{
            Window dialog=w.OwnedWindows.Cast<Window>().Single();
            var panel=(StackPanel)((ScrollViewer)dialog.Content).Content;
            panel.Children.OfType<TextBox>().Single().Text="DEMO.CBL(BACKUP)";
            var buttons=panel.Children.OfType<StackPanel>().Single();
            buttons.Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }));
        w.Btn("Paste").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(fresh.List("DEMO.**",lib).Result.Any(x=>x.Mem=="BACKUP"),"paste through dialog");
        table.SelectedItem=table.Items.Cast<Entry>().Single(x=>x.Name=="DEMO.REPORT.DAILY");
        bool pageRead=false;
        w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{
            Window dialog=w.OwnedWindows.Cast<Window>().Single();
            var panel=(DockPanel)dialog.Content;
            var nav=panel.Children.OfType<DockPanel>().Single();
            nav.Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            pageRead=panel.Children.OfType<TextBox>().Single().Text.StartsWith("Record 0201");
            dialog.Close();
        }));
        w.Btn("Open").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(pageRead,"viewer next page");
        w.Close();
        var lockedUi=new Explorer(ro,"DEV","zos.example.org","DEV.**",rows).Window;
        Check(!lockedUi.Btn("Move").IsEnabled&&!lockedUi.Btn("Rename").IsEnabled&&!lockedUi.Btn("Copy").IsEnabled,"locked UI");
        lockedUi.Close();app.Shutdown();
        Console.WriteLine(n+" checks passed");return 0;
      }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
 }
}
