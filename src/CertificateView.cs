using System;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace ZosBrowser {
 internal static class CertificateView {
    internal static void Save(string file,byte[] der){
        if(!String.Equals(Path.GetExtension(file),".cer",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a .cer file.");
        using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            stream.Write(der,0,der.Length);
        }
    }
    static void Row(Panel panel,string label,string value){
        var caption=Ui.Text(label,12);caption.Foreground=Ui.Brush("#546782");
        caption.FontWeight=FontWeights.SemiBold;caption.Margin=new Thickness(0,6,0,2);
        panel.Children.Add(caption);panel.Children.Add(Ui.Text(value,14));
    }
    public static Window Create(Window owner,Connection link,string message,bool failed){
        byte[] der=(byte[])link.Presented.Clone();
        var window=Ui.Dialog(owner,"ZOS Browser  /  Connection test",685,665);
        var root=new DockPanel();
        window.Content=new Border{Background=Ui.Brush("#F5F8FC"),Padding=new Thickness(22),Child=root};
        var footer=new DockPanel{Margin=new Thickness(0,14,0,0)};
        DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        var close=Ui.Button("Close");close.IsCancel=true;DockPanel.SetDock(close,Dock.Right);footer.Children.Add(close);
        var save=Ui.Button("Save certificate (.cer)",true);DockPanel.SetDock(save,Dock.Right);footer.Children.Add(save);
        var info=Ui.Text("No user ID or password was sent.",12);info.VerticalAlignment=VerticalAlignment.Center;info.Margin=new Thickness(0,0,5,0);
        footer.Children.Add(info);
        var body=new StackPanel{Margin=new Thickness(0,0,8,0)};
        root.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var title=Ui.Text("Server certificate",23);title.FontWeight=FontWeights.SemiBold;body.Children.Add(title);
        var addr=Ui.Text("HTTPS   /   "+link.Authority,15);addr.FontFamily=new FontFamily("Consolas");body.Children.Add(addr);
        string summary=message.Split(new[]{"\n\nPresented SHA-256 fingerprint"},StringSplitOptions.None)[0];
        if(failed && summary.StartsWith("Windows could not verify"))summary="Windows could not verify this certificate. Check its SHA-256 fingerprint with the service operator through an independent, trusted channel before signing in.";
        var banner=Ui.Text(summary,14);banner.Margin=new Thickness(12);banner.Foreground=Ui.Brush(failed?"#804500":"#104874");
        body.Children.Add(new Border{Background=Ui.Brush(failed?"#FFF0D3":"#E1EDFF"),CornerRadius=new CornerRadius(6),Child=banner,Margin=new Thickness(0,2,0,7)});
        using(var cert=new X509Certificate2(der)){
            Row(body,"Subject",cert.Subject);
            Row(body,"Issuer",cert.Issuer);
            Row(body,"Validity (UTC)",cert.NotBefore.ToUniversalTime().ToString("yyyy-MM-dd HH:mm")+"  to  "+cert.NotAfter.ToUniversalTime().ToString("yyyy-MM-dd HH:mm"));
            Row(body,"Windows certificate checks",link.Policy);
            var label=Ui.Text("SHA-256 fingerprint of the presented certificate",12);label.FontWeight=FontWeights.SemiBold;
            body.Children.Add(label);
            var hex=new TextBox{Text=Connection.Fingerprint(cert),FontFamily=new FontFamily("Consolas"),TextWrapping=TextWrapping.Wrap,IsReadOnly=true,FontSize=15};
            body.Children.Add(hex);
        }
        var note=Ui.Text("Saving exports only the public certificate. It does not install it, trust it or fill the sign-in fingerprint field.",13);
        note.Margin=new Thickness(0,12,0,0);note.Foreground=Ui.Brush("#425C78");body.Children.Add(note);
        save.Click+=delegate{
            var dlg=new SaveFileDialog{Title="Save the presented public certificate",DefaultExt=".cer",Filter="DER certificate (*.cer)|*.cer",
                FileName="zosmf-"+link.Authority.Replace(":","-")+"-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".cer",OverwritePrompt=true};
            if(dlg.ShowDialog(window)!=true)return;
            try{Save(dlg.FileName,der);info.Text="Saved "+Path.GetFileName(dlg.FileName);info.ToolTip=dlg.FileName;}
            catch(IOException ex){Ui.Warn(window,"Choose a new file name in a writable folder.\n"+ex.Message);}
            catch(Exception ex){Ui.Warn(window,ex.Message);}
        };
        return window;
    }
 }
}
