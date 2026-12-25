using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Web.Script.Serialization;

namespace ZosBrowser {
 public sealed class Zosmf : ICatalog {
    readonly HttpClient http;
    readonly string root;
    readonly JavaScriptSerializer json=new JavaScriptSerializer {MaxJsonLength=16777216,RecursionLimit=24};
    public bool Writable {get;private set;}
    readonly Connection connection;
    internal Zosmf(string host,string port,string user,string password,bool write,Connection link)
       :this(host,port,user,password,write,link.Handler()) { connection=link; }
    internal Zosmf(string host,string port,string user,string password,bool write,HttpMessageHandler handler){
        root=Names.Endpoint(host,port);
        Names.Member(user);
        if(String.IsNullOrEmpty(password))throw new ArgumentException("Enter the password for your z/OS user ID.");
        Writable=write;
        http=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(60),MaxResponseContentBufferSize=16777216};
        var bytes=Encoding.UTF8.GetBytes(user+":"+password);
        http.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Basic",Convert.ToBase64String(bytes));
        Array.Clear(bytes,0,bytes.Length);
        http.DefaultRequestHeaders.Add("X-CSRF-ZOSMF-HEADER","zosmf");
        http.DefaultRequestHeaders.Add("X-IBM-Migrated-Recall","error");
    }
    static string Esc(string s){return Uri.EscapeDataString(s);}
    static string Path(Entry e){
        return "/"+Esc(Names.Dataset(e.Dsn))+(e.IsMember?"("+Esc(Names.Member(e.Mem))+")":"");
    }
    static string Reason(int code){
        switch(code){
            case 400:return "Check the name, request and storage rules.";
            case 401:return "Authentication failed. Check your user ID, password and site sign-in rules.";
            case 403:return "Access denied. Check your z/OSMF and data set permissions.";
            case 404:return "Resource missing. Check the data set name and the z/OSMF REST endpoint.";
            case 409:return "Resource conflict. Check for locks or an existing destination.";
            case 416:return "No records in this range.";
            case 500:return "Host operation failed. Check locks, allocation rules and z/OSMF service availability.";
            case 503:return "z/OSMF is unavailable. Check with your system team.";
            default:return "Unexpected response. Check that this is the z/OSMF HTTPS service.";
        }
    }
    async Task<string> Request(HttpMethod method,string suffix,object body=null,int offset=-1){
        if(method!=HttpMethod.Get && !Writable)throw new InvalidOperationException("Read-only session.");
        using(var req=new HttpRequestMessage(method,root+suffix)){
            if(body!=null)req.Content=new StringContent(json.Serialize(body),Encoding.UTF8,"application/json");
            else if(offset>=0){
                req.Headers.Add("X-IBM-Data-Type","text");
                req.Headers.Add("X-IBM-Record-Range",offset+",200");
            }else{
                req.Headers.Add("X-IBM-Attributes","base");
                req.Headers.Add("X-IBM-Max-Items","1001");
            }
            try{
                using(var resp=await http.SendAsync(req)){
                    int code=(int)resp.StatusCode;
                    if(code==416 && offset>=0)return "";
                    if(code!=(method==HttpMethod.Post?201:200) && !(code==206 && offset>=0))
                        throw new InvalidOperationException("HTTP "+code+" • "+Reason(code));
                    if(resp.Content==null)return "";
                    var type=resp.Content.Headers.ContentType;
                    if(type!=null && type.MediaType=="text/html")throw new InvalidOperationException("Received a web page. Check your z/OSMF endpoint and sign-in method.");
                    return await resp.Content.ReadAsStringAsync();
                }
            }catch(TaskCanceledException){throw new TimeoutException("The host did not respond within 60 seconds.");}
             catch(HttpRequestException ex){throw new Exception(connection==null?"HTTPS request failed.":connection.Explain(ex));}
        }
    }
    static string Field(Dictionary<string,object> row,string key){
        object v;return row.TryGetValue(key,out v)?Convert.ToString(v).Trim():"";
    }
    static int? Number(string value){int n;return Int32.TryParse(value,out n)?n:(int?)null;}
    public async Task<List<Entry>> List(string pattern,Entry library){
        string suffix=library==null?"?dslevel="+Esc(Names.Pattern(pattern)):Path(library)+"/member";
        var rows=new List<Entry>();
        string start="";
        while(rows.Count<10000){
            var page=await Fetch(suffix+(start==""?"":(library==null?"&":"?")+"start="+Esc(start)),library);
            rows.AddRange(page.Take(1000));
            if(page.Count<=1000 || rows.Count==10000)break;
            string next=page[1000].Name;
            if(next==start || String.IsNullOrEmpty(next))throw new Exception("The service did not advance the catalog page. Narrow the search.");
            start=next;
        }
        return rows;
    }
    async Task<List<Entry>> Fetch(string suffix,Entry library){
        string response=await Request(HttpMethod.Get,suffix);
        Dictionary<string,object> data;
        try {data=json.DeserializeObject(response) as Dictionary<string,object>;}
        catch(Exception){throw new Exception("The host did not return a valid z/OSMF catalog response.");}
        if(data==null || !data.ContainsKey("items") || !(data["items"] is object[]))
            throw new Exception("Missing catalog entries. Verify the service address and access.");
        var result=new List<Entry>();
        foreach(Dictionary<string,object> row in (object[])data["items"]){
            if(library==null){
                string org=Field(row,"dsorg");
                if(org=="PO" && Field(row,"dsntp")=="LIBRARY")org="PO-E";
                string vol=Field(row,"vol");
                if(vol=="")vol=Field(row,"volser");
                result.Add(new Entry{Dsn=Field(row,"dsname"),Org=org,Format=Field(row,"recfm"),
                    Length=Number(Field(row,"lrecl")),Volume=vol,Restricted=Field(row,"migr")=="YES"||Field(row,"mvol")=="Y"||vol=="MIGRAT"});
            }else{
                var m=library.With(library.Dsn,Field(row,"member"));
                if(!m.IsMember)throw new Exception("Invalid member listing.");
                m.Changed=Field(row,"m4date");m.Author=Field(row,"user");m.Records=Number(Field(row,"cnorc"));result.Add(m);
            }
        }
        return result;
    }
    public Task<string> Read(Entry source,int offset) {
        if(!source.Supported||source.Library||source.Format=="U"||offset<0)throw new ArgumentException("Only text data sets and members can be viewed.");
        return Request(HttpMethod.Get,Path(source),null,offset);
    }
    public async Task Apply(Change op){
        if(!Writable)throw new InvalidOperationException("Read-only session.");
        var a=op.Source;var b=op.Target;
        var from=new Dictionary<string,object>{{"dsn",a.Dsn}};
        if(a.IsMember)from["member"]=a.Mem;
        else if(op.Copy && a.Library){from["member"]="*";from["alias"]=true;}
        var request=new Dictionary<string,object>{{"request",op.Copy?"copy":"rename"},{"from-dataset",from}};
        if(op.Copy)request["replace"]=false;
        bool allocated=false;
        try{
            if(op.Copy && !a.IsMember){
                await Request(HttpMethod.Post,Path(b),new {like=a.Dsn});
                allocated=true;
            }
            await Request(HttpMethod.Put,Path(b),request);
        }catch(Exception ex){
            throw new Exception(ex.Message+"\n\n"+(allocated?"Allocated "+b.Dsn+". It may be empty or incomplete. ":"")+
                "Check source and destination on the host before retrying. No cleanup or retry was requested.");
        }
    }
    public void Dispose(){http.DefaultRequestHeaders.Authorization=null;http.Dispose();}
 }
}
