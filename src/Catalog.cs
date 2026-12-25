using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ZosBrowser {
 public static class Names {
    const string Q = "[A-Z@#$][A-Z0-9@#$-]{0,7}";
    public static string Dataset(string name) {
        string s = name.Trim().ToUpperInvariant();
        if (s.Length>44 || !Regex.IsMatch(s, @"\A"+Q+@"(\."+Q+@")*\z"))
            throw new ArgumentException("Use a fully qualified name of up to 44 characters. Each qualifier must start with a letter, @, # or $ and have 1–8 characters.");
        return s;
    }
    public static string Member(string name) {
        string s = name.Trim().ToUpperInvariant();
        if (!Regex.IsMatch(s,@"\A[A-Z@#$][A-Z@#$0-9]{0,7}\z"))
            throw new ArgumentException("Use a member name of 1–8 characters. Start with a letter, @, # or $.");
        return s;
    }
    public static string Pattern(string value) {
        string s = value.Trim().ToUpperInvariant();
        var parts=s.Split('.');
        Dataset(parts[0]);
        if (s.Length>44 || parts.Skip(1).Any(x=>!Regex.IsMatch(x,@"\A[A-Z0-9@#$*%-]{1,8}\z")))
            throw new ArgumentException("Enter a high-level qualifier followed by a filter, for example DEMO.** or DEMO.JCL.");
        return s;
    }
    public static string Endpoint(string host,string port) {
        host=host.Trim();
        int p;
        if (!Regex.IsMatch(host,@"\A[A-Za-z0-9.-]+\z") || Uri.CheckHostName(host)==UriHostNameType.Unknown ||
            !Int32.TryParse(port,out p) || p<1 || p>65535)
            throw new ArgumentException("Enter a DNS name or IPv4 address without https:// or a path, and a port from 1 to 65535.");
        return "https://"+host+":"+p+"/zosmf/restfiles/ds";
    }
 }
 public class Entry {
    public string Dsn {get;set;}
    public string Mem {get;set;}
    public string Org {get;set;}
    public string Format {get;set;}
    public int? Length {get;set;}
    public string Volume {get;set;}
    public string Changed {get;set;}
    public string Author {get;set;}
    public int? Records {get;set;}
    public bool Restricted;
    public bool IsMember {get{return !String.IsNullOrEmpty(Mem);}}
    public bool Library {get{return !IsMember && (Org=="PO"||Org=="PO-E"||Org=="PDSE"||Org=="PDS");}}
    public bool Supported {get{return !Restricted && (IsMember || Library || Org=="PS");}}
    public string Name {get{return IsMember?Mem:Dsn;}}
    public string Full {get{return IsMember?Dsn+"("+Mem+")":Dsn;}}
    public string Kind {get{return IsMember?"Member":Library?(Org=="PO-E"||Org=="PDSE"?"PDSE":"PDS"):Org=="PS"?"Sequential":String.IsNullOrEmpty(Org)?"Other":Org;}}
    public string Symbol {get{return Library?"M0,3 Q0,1 2,1 H7 L10,4 H18 Q20,4 20,6 V15 Q20,17 18,17 H2 Q0,17 0,15 Z M2,6 H18 V7 H2 Z":"M2,0 H12 L18,6 V20 H2 Z M11,2 V7 H16 Z M5,10 H15 V11.5 H5 Z M5,14 H13 V15.5 H5 Z";}}
    public string Tint {get{return Library?"#335FCB":"#008477";}}
    public Entry With(string dsn,string mem) {
        Entry x=(Entry)MemberwiseClone(); x.Dsn=dsn;x.Mem=mem;return x;
    }
 }
 public class Change {
    public readonly Entry Source, Target;
    public readonly bool Copy;
    public Change(Entry from,string destination,bool copy) {
        if(from==null || !from.Supported) throw new ArgumentException("This item is available for inspection only.");
        Names.Dataset(from.Dsn);
        if(from.IsMember) Names.Member(from.Mem);
        Source=from;Copy=copy;
        if (from.IsMember) {
            Match m=Regex.Match(destination.Trim(),@"\A([^()]+)\(([^()]+)\)\z");
            if (!m.Success) throw new ArgumentException("Use LIBRARY(MEMBER), for example DEMO.JCL(BACKUP).");
            Target=from.With(Names.Dataset(m.Groups[1].Value),Names.Member(m.Groups[2].Value));
            if (!copy && Target.Dsn!=from.Dsn) throw new ArgumentException("Member rename must stay in the same library. Use Copy to transfer across libraries.");
        } else Target=from.With(Names.Dataset(destination),null);
        if(Target.Full==from.Full)throw new ArgumentException("The destination must be different from the source.");
    }
 }
 public interface ICatalog : IDisposable {
    bool Writable {get;}
    Task<List<Entry>> List(string pattern,Entry library);
    Task<string> Read(Entry source,int offset);
    Task Apply(Change operation);
 }
 public class Demo : ICatalog {
    public bool Writable {get{return true;}}
    Dictionary<string,Entry> items=new Dictionary<string,Entry>();
    Dictionary<string,string> files=new Dictionary<string,string>();
    public Demo() {
        Library("CBL","PO-E","ACCTSUM","BALANCE","PAYMENT","RECON","VALIDATE");
        Library("COPYLIB","PO","ACCTREC","PAYREC");
        Library("JCL","PO","COMPILE","DAILY","RECON","SORTSTEP");
        Library("PROCLIB","PO-E","CBLBUILD","LOADDATA");
        Library("TEST.CBL","PO-E","SAMPLE");
        Library("TEST.JCL","PO","SAMPLE");
        Sequential("DATA.INPUT","FB",80,"ACCOUNT   CURRENCY    AMOUNT\n10001234  MYR        1250.00\n10002225  INR        3600.00");
        Sequential("DATA.OUTPUT","FB",133,"RECONCILIATION REPORT\nRECORDS READ     2\nRECORDS WRITTEN  2");
        Sequential("REPORT.DAILY","VB",256,String.Join("\n",Enumerable.Range(1,412).Select(i=>"Record "+i.ToString("D4")+"    Batch reconciliation    OK")));
        Sequential("SYSIN","FB",80," SORT FIELDS=(1,8,CH,A)\n SUM FIELDS=NONE");
    }
    void Library(string suffix,string org,params string[] members) {
        var e=new Entry{Dsn="DEMO."+suffix, Org=org,Format="FB",Length=80,Volume=org=="PO"?"DEV002":"DEV001"};
        items.Add(e.Full,e);
        foreach(string name in members) {
            Entry m=e.With(e.Dsn,name);
            string body=suffix.EndsWith("CBL")?"       IDENTIFICATION DIVISION.\n       PROGRAM-ID. "+name+".\n       PROCEDURE DIVISION.\n           DISPLAY 'OFFLINE SAMPLE'.\n           GOBACK.":
                suffix.EndsWith("JCL")?"//"+name.PadRight(8)+" JOB CLASS=A,MSGCLASS=X\n//* OFFLINE SAMPLE\n//STEP01   EXEC PGM=IEFBR14":
                suffix=="COPYLIB"?"       01  "+name+".\n           05  ACCOUNT-ID    PIC X(8).\n           05  AMOUNT        PIC 9(7)V99.":"//"+name+" PROC\n//STEP1 EXEC PGM=IEFBR14\n// PEND";
            m.Changed="2026/12/"+(10+items.Count%10);m.Author="DEMO";m.Records=body.Split('\n').Length;
            items.Add(m.Full,m);files[m.Full]=body;
        }
    }
    void Sequential(string suffix,string fmt,int len,string body) {
        var e=new Entry{Dsn="DEMO."+suffix,Org="PS",Format=fmt,Length=len,Volume="DATA01"};
        items[e.Full]=e; files[e.Full]=body;
    }
    public Task<List<Entry>> List(string pattern,Entry library) {
        string mask=Names.Pattern(pattern);
        string rx="^"+Regex.Escape(mask).Replace(@"\*\*",".*").Replace(@"\*","[^.]*").Replace("%","[^.]")+"$";
        return Task.FromResult(items.Values.Where(x=>library==null?
            !x.IsMember && (Regex.IsMatch(x.Dsn,rx)||x.Dsn.StartsWith(mask+".")):
            x.IsMember && x.Dsn==library.Dsn).OrderBy(x=>x.Name).ToList());
    }
    public Task<string> Read(Entry source,int offset) {
        return Task.FromResult(String.Join("\n",files[source.Full].Split('\n').Skip(offset).Take(200)));
    }
    public Task Apply(Change op) {
        var a=op.Source;var b=op.Target;
        if(!items.ContainsKey(a.Full))throw new Exception("Source no longer exists. Refresh the list.");
        if(items.ContainsKey(b.Full))throw new Exception("Destination already exists. Choose a new name.");
        if(b.IsMember && (!items.ContainsKey(b.Dsn)||!items[b.Dsn].Library))throw new Exception("Choose an existing destination library.");
        foreach(Entry old in items.Values.Where(x=>x.Full==a.Full || (a.Library && x.Dsn==a.Dsn)).ToArray()){
            Entry next=old.With(b.Dsn,a.IsMember?b.Mem:old.Mem);
            items.Add(next.Full,next);
            if(files.ContainsKey(old.Full))files[next.Full]=files[old.Full];
            if(!op.Copy){items.Remove(old.Full);files.Remove(old.Full);}
        }
        return Task.FromResult(0);
    }
    public void Dispose(){items.Clear();files.Clear();}
 }
}
