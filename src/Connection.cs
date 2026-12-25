using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ZosBrowser {
 internal sealed class Connection {
    public const string Lab="204.90.115.200";
    public const string LabPort="10443";
    readonly string expected;
    readonly Uri endpoint;
    string issue;
    internal byte[] Presented {get;private set;}
    internal string Authority {get{return endpoint.Host+":"+endpoint.Port;}}
    internal string Policy {get;private set;}
    internal static bool IsLab(string host,string port) {return host.Trim()==Lab && port.Trim()==LabPort;}
    public Connection(string host,string port,string fingerprint) {
        endpoint=new Uri(Names.Endpoint(host,port));
        if(endpoint.Host==Lab && endpoint.Port==443)
            throw new ArgumentException("IBM Z Xplore uses HTTPS port 10443. Change 443 to 10443 and click Test connection. No network request was made.");
        if(endpoint.Host==Lab && endpoint.Port==623)
            throw new ArgumentException("IBM Z Xplore uses port 623 for the TN3270 terminal. Select IBM Z Xplore or enter HTTPS port 10443 for z/OSMF. No credentials were sent.");
        expected=Regex.Replace(fingerprint??"",@"[\s:-]","").ToUpperInvariant();
        if(expected!="" && (!IsLab(host,port) || !Regex.IsMatch(expected,@"\A[A-F0-9]{64}\z")))
            throw new ArgumentException("Enter the 64 hexadecimal digits of the SHA-256 certificate fingerprint confirmed by IBM Z Xplore, or leave it blank for Windows trust.");
    }
    internal static string Fingerprint(X509Certificate2 cert) {
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(cert.RawData)).Replace("-",":");
    }
    internal bool Validate(HttpRequestMessage request,X509Certificate2 cert,X509Chain chain,SslPolicyErrors errors) {
        issue=null;Presented=null;Policy=null;
        if(request==null || request.RequestUri==null || request.RequestUri.Scheme!="https" || request.RequestUri.Host!=endpoint.Host ||
           request.RequestUri.Port!=endpoint.Port || cert==null){
            issue="TLS could not verify the selected server.";return false;
        }
        // Keep only the public leaf DER while the callback certificate is valid.
        Presented=cert.RawData;
        Policy=errors.ToString();
        if(expected=="" && errors==SslPolicyErrors.None)return true;
        string actual=Fingerprint(cert);
        string detail="\n\nPresented SHA-256 fingerprint\n"+actual+"\n\nValid through "+cert.NotAfter.ToString("yyyy-MM-dd HH:mm")+" (local time).";
        if(DateTime.Now<cert.NotBefore || DateTime.Now>cert.NotAfter) {
            issue="The certificate is outside its validity period. Check your clock and contact the service operator."+detail;return false;
        }
        if(expected!=""){
            if(expected!=actual.Replace(":","")){
                issue="The certificate differs from your verified IBM Z Xplore fingerprint. Stop and confirm the current fingerprint with IBM."+detail;
                return false;
            }
            // Only the exact, independently verified lab certificate may replace name and root trust.
            if((errors & SslPolicyErrors.RemoteCertificateNotAvailable)!=0 || ((errors & SslPolicyErrors.RemoteCertificateChainErrors)!=0 &&
                (chain==null || chain.ChainStatus.Length==0 || chain.ChainStatus.Any(s=>(s.Status & ~(X509ChainStatusFlags.UntrustedRoot|X509ChainStatusFlags.PartialChain))!=0)))){
                issue="Certificate chain validation failed beyond lab root trust. Contact IBM Z Xplore support."+detail;return false;
            }
            return true;
        }
        issue="Windows could not verify the server certificate ("+errors+")."+
            (endpoint.Host==Lab && endpoint.Port==10443?"\n\nAsk IBM Z Xplore support to confirm the SHA-256 certificate fingerprint independently. Use the verified value in the certificate field only after it matches. Do not trust the displayed value alone.":" Verify the DNS name and approved CA chain with your system team.")+detail;
        return false;
    }
    public HttpClientHandler Handler(){
        var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false};
        handler.ServerCertificateCustomValidationCallback=Validate;
        return handler;
    }
    internal string Explain(Exception ex){
        if(issue!=null)return issue;
        for(var e=ex;e!=null;e=e.InnerException){
            var se=e as SocketException;
            if(se!=null && se.SocketErrorCode==SocketError.ConnectionRefused)
                return "Connection refused at "+Authority+". No certificate was received. Check the HTTPS port and whether the service is reachable from this network.";
            if(se!=null)return "Network error reaching "+Authority+" ("+se.SocketErrorCode+"). Verify the host, port, VPN and firewall.";
            var we=e as WebException;
            if(we!=null && (we.Status==WebExceptionStatus.SecureChannelFailure || we.Status==WebExceptionStatus.TrustFailure))
                return "TLS negotiation failed. Verify that "+Authority+" serves z/OSMF over HTTPS and check the certificate.";
            if(we!=null && we.InnerException==null)return "Network error at "+Authority+" ("+we.Status+"). Check the host, port and network.";
        }
        return "HTTPS request failed at "+Authority+". Check the endpoint, TLS and network. Use Test connection before signing in.";
    }
    public async Task<string> Test(){
        Presented=null;Policy=null;issue=null;
        using(var client=new HttpClient(Handler()){Timeout=TimeSpan.FromSeconds(15),MaxResponseContentBufferSize=1048576}){
            client.DefaultRequestHeaders.Add("X-CSRF-ZOSMF-HEADER","zosmf");
            try {
                using(var response=await client.GetAsync(new Uri(endpoint,"/zosmf/info"))){
                    int code=(int)response.StatusCode;
                    string prefix="HTTPS verified at "+Authority+". HTTP "+code+".\n\n";
                    if(code==401||code==403)return prefix+"The service requires access to /zosmf/info. Your sign-in and data set permissions have not been tested.";
                    if(code==200 && response.Content!=null){
                        string body=await response.Content.ReadAsStringAsync();
                        if(body.TrimStart().StartsWith("{") && body.IndexOf("zosmf",StringComparison.OrdinalIgnoreCase)>=0)
                            return prefix+"z/OSMF information received. You can now try a read-only sign-in.";
                    }
                    return prefix+"Could not confirm z/OSMF at /zosmf/info. Check the direct service address with your administrator.";
                }
            }catch(TaskCanceledException){throw new Exception("No reply within 15 seconds. Check your network and HTTPS port.");}
             catch(HttpRequestException ex){throw new Exception(Explain(ex));}
        }
    }
 }
}
