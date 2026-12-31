using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Security.Cryptography;

partial class AeroDock {
    readonly NameIndex fileIndex=new NameIndex();
    sealed class NameIndex : IDisposable {
        // Immutable directory blocks are replaced on changes, so searches never
        // have to hold the writer lock while matching names.
        struct Record {
            internal string Name;
            internal bool Folder;
            internal uint Triples;
            internal ulong Bits;
            internal Record(string name,bool folder){Name=name;Folder=folder;Bits=Signature(name,out Triples);}
        }
        sealed class Block {
            internal string Parent;
            internal Record[] Rows;
        }
        // A bit for each adjacent pair lets us skip most strings. Collisions
        // only add candidates; every result gets a literal substring check.
        static ulong Signature(string text,out uint triples){
            ulong bits=0;int previous=0,older=0;triples=0;
            for(int i=0;i<text.Length;i++){
                int c=text[i];
                if(c>127){triples=UInt32.MaxValue;return UInt64.MaxValue;}
                if(c>=97 && c<=122)c-=32;
                if(i!=0)bits|=1UL<<((previous*37+c*13) & 63);
                if(i>=2)triples|=1u<<((older*131+previous*23+c*7) & 31);
                older=previous;previous=c;
            }
            return bits;
        }
        static readonly StringComparer Ignore=StringComparer.OrdinalIgnoreCase;
        static Dictionary<string,Block> Empty(){return new Dictionary<string,Block>(Ignore);}
        readonly object gate=new object();
        Dictionary<string,Block> table=Empty();
        readonly HashSet<string> pending=new HashSet<string>(Ignore);
        readonly List<FileSystemWatcher> watchers=new List<FileSystemWatcher>();
        readonly ManualResetEvent stop=new ManualResetEvent(false);
        Thread worker;
        string cache;
        string[] volumes=new string[0];
        volatile bool requested=true;
        volatile bool quitting;
        volatile int count;
        Block[] snapshot;
        volatile int version;
        volatile string state="Starting index";
        volatile string warning="";
        bool noWatch,dirty;
        DateTime nextSave,nextRefresh;
        internal int Version{get{return version;}}
        internal int Count{get{return count;}}
        internal string Status{get{return state+"  ·  "+count.ToString("N0")+" items"+warning;}}
        internal void Start(bool preview){
            if(!preview)cache=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"names.idx");
            worker=new Thread(Work){IsBackground=true,Priority=ThreadPriority.BelowNormal,Name="AeroDock name index"};
            worker.Start();
        }
        internal void Rebuild(){requested=true;state="Rebuild queued";}
        public void Dispose(){
            quitting=true;stop.Set();
            if(worker!=null)worker.Join(1200);
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        static extern bool GetVolumeInformation(string root,IntPtr name,int length,out uint serial,out uint max,out uint flags,IntPtr system,int size);
        internal static bool LocalType(DriveType type){
            return type==DriveType.Fixed || type==DriveType.Removable || type==DriveType.Ram || type==DriveType.CDRom;
        }
        static string[] Volumes(){
            var result=new List<string>();
            foreach(var drive in DriveInfo.GetDrives()){
                try{
                    if(!LocalType(drive.DriveType) || !drive.IsReady)continue;
                    uint serial,max,flags;
                    if(GetVolumeInformation(drive.Name,IntPtr.Zero,0,out serial,out max,out flags,IntPtr.Zero,0))
                        result.Add(drive.Name+serial.ToString("X8"));
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            return result.ToArray();
        }
        void StopWatching(){
            foreach(var w in watchers)w.Dispose();
            watchers.Clear();
        }
        void Changed(string path){
            if(quitting || (cache!=null && (Ignore.Equals(path,cache) || Ignore.Equals(path,cache+".tmp"))))return;
            if(Ignore.Equals(path,shortcutDir) || path.StartsWith(shortcutPrefix,StringComparison.OrdinalIgnoreCase))return;
            int i=path.LastIndexOf('\\');
            if(i<2)return;
            lock(gate){
                if(pending.Count>=4096){requested=true;return;}
                pending.Add(path.Substring(0,i+1));
            }
        }
        void Watch(){
            StopWatching();noWatch=false;
            lock(gate)pending.Clear();
            foreach(var volume in volumes){
                try{
                    var w=new FileSystemWatcher(volume.Substring(0,3)){
                        IncludeSubdirectories=true,InternalBufferSize=65536,
                        NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName
                    };
                    watchers.Add(w);
                    w.Created+=(s,e)=>Changed(e.FullPath);
                    w.Deleted+=(s,e)=>Changed(e.FullPath);
                    w.Renamed+=(s,e)=>{Changed(e.OldFullPath);Changed(e.FullPath);};
                    w.Error+=(s,e)=>{if(!quitting)requested=true;};
                    w.EnableRaisingEvents=true;
                }catch(Exception){noWatch=true;}
            }
        }
        void Work(){
            bool first=true;
            DateTime poll=DateTime.MinValue;
            try{
                while(!quitting){
                    try{
                        if(DateTime.UtcNow>=poll){
                            var ready=Volumes();poll=DateTime.UtcNow.AddSeconds(4);
                            if(!ready.SequenceEqual(volumes)){
                                var retained=new HashSet<string>(volumes.Intersect(ready).Select(v=>v.Substring(0,3)));
                                volumes=ready;requested=true;
                                lock(gate){
                                    var remove=table.Keys.Where(k=>!retained.Contains(k.Substring(0,3))).ToArray();
                                    foreach(string k in remove){count-=table[k].Rows.Length;table.Remove(k);}
                                    snapshot=null;version++;
                                }
                            }
                        }
                        if(requested || DateTime.UtcNow>=nextRefresh){
                            requested=false;
                            Watch();
                            if(first){first=false;Load();}
                            Build();
                            if(quitting)break;
                            if(requested){stop.WaitOne(400);continue;}
                            ApplyChanges();
                            nextRefresh=DateTime.UtcNow.AddMinutes(noWatch?10:360);
                            Save();
                        }else{
                            ApplyChanges();
                            if(dirty && DateTime.UtcNow>=nextSave)Save();
                        }
                    }catch(Exception ex){
                        if(quitting)break;
                        state="Index retry pending";System.Diagnostics.Debug.WriteLine(ex.Message);
                        requested=true;stop.WaitOne(10000);
                    }
                    stop.WaitOne(400);
                }
            }finally{StopWatching();}
        }

        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Entry {
            public FileAttributes Attributes;
            public uint CreatedLow,CreatedHigh,AccessLow,AccessHigh,WriteLow,WriteHigh;
            public uint SizeHigh,SizeLow,Reserved0,Reserved1;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=14)] public string ShortName;
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern IntPtr FindFirstFileExW(string search,int level,out Entry data,int kind,IntPtr filter,int flags);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool FindNextFileW(IntPtr handle,out Entry data);
        [DllImport("kernel32.dll")]static extern bool FindClose(IntPtr handle);
        static readonly IntPtr Invalid=new IntPtr(-1);


        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        static extern FileAttributes GetFileAttributesW(string path);
        const FileAttributes Skip=FileAttributes.System|FileAttributes.ReparsePoint;
        Block Read(string parent){
            if(Ignore.Equals(parent,shortcutPrefix))return null;
            string path=@"\\?\"+parent;
            if(parent.Length>3 && (GetFileAttributesW(path.TrimEnd('\\'))&Skip)!=0)return null;
            Entry entry;
            IntPtr h=FindFirstFileExW(path+"*",1,out entry,0,IntPtr.Zero,2);
            if(h==Invalid && Marshal.GetLastWin32Error()==87)
                h=FindFirstFileExW(path+"*",1,out entry,0,IntPtr.Zero,0);
            if(h==Invalid){
                if(Marshal.GetLastWin32Error()==2)return new Block{Parent=parent,Rows=new Record[0]};
                return null;
            }
            var rows=new List<Record>();
            bool themeFiles=Ignore.Equals(parent,themePrefix);
            try{
                do{
                    var name=entry.Name;
                    if(name=="." || name==".." || String.IsNullOrEmpty(name) || (entry.Attributes&Skip)!=0)continue;
                    if(Ignore.Equals(name,"PinnedShortcuts") && Ignore.Equals(parent+name,shortcutDir))continue;
                    if(themeFiles && name.StartsWith("Previous",StringComparison.OrdinalIgnoreCase))continue;
                    if(cache!=null && name.StartsWith("names.idx",StringComparison.OrdinalIgnoreCase) &&
                        (Ignore.Equals(parent+name,cache) || Ignore.Equals(parent+name,cache+".tmp")))continue;
                    rows.Add(new Record(name,(entry.Attributes&FileAttributes.Directory)!=0));
                }while(!quitting && FindNextFileW(h,out entry));
            }finally{FindClose(h);}
            return new Block{Parent=parent,Rows=rows.ToArray()};
        }
        static IEnumerable<string> Children(Block block){
            if(block!=null)foreach(var row in block.Rows)if(row.Folder)yield return block.Parent+row.Name+"\\";
        }
        void Merge(IEnumerable<Block> blocks){
            lock(gate){
                foreach(var b in blocks){
                    Block prior;
                    if(table.TryGetValue(b.Parent,out prior))count-=prior.Rows.Length;
                    table[b.Parent]=b;count+=b.Rows.Length;
                }
                snapshot=null;version++;dirty=true;
            }
        }
        Dictionary<string,Block> Scan(IEnumerable<string> roots,bool publish){
            var result=Empty();
            var queue=new Queue<string>(roots);
            var batch=new List<Block>();
            var next=DateTime.UtcNow.AddMilliseconds(500);
            while(queue.Count>0 && !quitting){
                var b=Read(queue.Dequeue());
                if(b==null)continue;
                result[b.Parent]=b;
                foreach(var child in Children(b))queue.Enqueue(child);
                if(publish){
                    batch.Add(b);
                    if(DateTime.UtcNow>=next){
                        Merge(batch);batch.Clear();next=DateTime.UtcNow.AddMilliseconds(500);
                    }
                }
            }
            return result;
        }
        void Build(){
            state=count==0?"Indexing":"Refreshing index";
            var fresh=Scan(volumes.Select(v=>v.Substring(0,3)),count==0);
            if(quitting)return;
            if(!Volumes().SequenceEqual(volumes)){requested=true;return;}
            int total=fresh.Values.Sum(b=>b.Rows.Length);
            lock(gate){table=fresh;count=total;snapshot=null;version++;dirty=true;}
            state=volumes.Length==0?"No local drives":"Indexed";
            warning=noWatch?"  ·  Periodic refresh":"";
        }
        void RemoveTree(string root){
            var queue=new Queue<string>();queue.Enqueue(root);
            while(queue.Count>0){
                string path=queue.Dequeue();Block b;
                if(!table.TryGetValue(path,out b))continue;
                foreach(var child in Children(b))queue.Enqueue(child);
                table.Remove(path);count-=b.Rows.Length;
            }
        }
        void ApplyChanges(){
            string[] changes;
            lock(gate){
                if(pending.Count==0)return;
                changes=pending.OrderBy(p=>p.Length).ToArray();pending.Clear();
            }
            foreach(string path in changes){
                if(quitting)return;
                Block prior;
                if(!table.TryGetValue(path,out prior))continue;
                var current=Read(path);
                if(current==null)continue;
                var before=new HashSet<string>(Children(prior),StringComparer.Ordinal);
                var after=new HashSet<string>(Children(current),StringComparer.Ordinal);
                var added=Scan(after.Except(before),false);
                added[path]=current;
                lock(gate){
                    foreach(string removed in before.Except(after))RemoveTree(removed);
                    Merge(added.Values);
                }
            }
        }
        void Save(){
            nextSave=DateTime.UtcNow.AddMinutes(5);
            if(cache==null || quitting || requested)return;
            try{
                using(var memory=new MemoryStream()){
                    using(var stream=new System.IO.Compression.DeflateStream(memory,System.IO.Compression.CompressionMode.Compress,true))
                    using(var writer=new BinaryWriter(stream)){
                        writer.Write("AeroDock1");writer.Write(String.Join("|",volumes));
                        writer.Write(table.Count);
                        foreach(var block in table.Values){
                            if(quitting)return;
                            writer.Write(block.Parent);writer.Write(block.Rows.Length);
                            foreach(var row in block.Rows){writer.Write(row.Name);writer.Write(row.Folder);}
                        }
                    }
                    var encrypted=ProtectedData.Protect(memory.ToArray(),null,DataProtectionScope.CurrentUser);
                    File.WriteAllBytes(cache+".tmp",encrypted);
                    if(File.Exists(cache))File.Replace(cache+".tmp",cache,null);
                    else File.Move(cache+".tmp",cache);
                    dirty=false;
                }
            }catch(Exception){warning="  ·  Cache unavailable";}
        }
        void Load(){
            if(cache==null || !File.Exists(cache))return;
            state="Loading index";
            try{
                var bytes=ProtectedData.Unprotect(File.ReadAllBytes(cache),null,DataProtectionScope.CurrentUser);
                using(var memory=new MemoryStream(bytes))
                using(var stream=new System.IO.Compression.DeflateStream(memory,System.IO.Compression.CompressionMode.Decompress))
                using(var reader=new BinaryReader(stream)){
                    if(reader.ReadString()!="AeroDock1")return;
                    var roots=reader.ReadString().Split('|').Intersect(volumes).Select(v=>v.Substring(0,3)).ToArray();
                    var loaded=Empty();
                    int n=reader.ReadInt32();
                    for(int i=0;i<n && !quitting;i++){
                        string path=reader.ReadString();
                        int size=reader.ReadInt32();
                        if(size<0 || size>10000000)return;
                        var rows=new Record[size];
                        for(int j=0;j<size;j++)rows[j]=new Record(reader.ReadString(),reader.ReadBoolean());
                        if(path.Length>=3 && roots.Contains(path.Substring(0,3)))
                            loaded[path]=new Block{Parent=path,Rows=rows};
                    }
                    Merge(loaded.Values);
                }
            }catch(Exception){/* Missing or unreadable cache is rebuilt from disk. */}
        }
        sealed class Hit : IComparable<Hit>{
            internal int Rank;
            internal Item Value;
            public int CompareTo(Hit other){
                int c=Rank.CompareTo(other.Rank);
                if(c==0)c=Value.Name.Length.CompareTo(other.Value.Name.Length);
                if(c==0)c=Ignore.Compare(Value.Name,other.Value.Name);
                return c==0?String.CompareOrdinal(Value.Id,other.Value.Id):c;
            }
        }
        internal List<Item> Search(string phrase,int scope,CancellationToken token,string extension=null){
            var words=phrase.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries).OrderByDescending(w=>w.Length).ToArray();
            ulong mask=0;
            uint required=0,part;
            foreach(var word in words){mask|=Signature(word,out part);required|=part;}
            if(extension!=null){mask|=Signature(extension,out part);required|=part;}
            Block[] blocks;
            lock(gate)blocks=snapshot??(snapshot=table.Values.Where(block=>block.Rows.Length!=0).ToArray());
            var best=new SortedSet<Hit>();
            Hit worst=null;
            foreach(var b in blocks){
                token.ThrowIfCancellationRequested();
                foreach(var row in b.Rows){
                    if((row.Bits&mask)!=mask || (row.Triples&required)!=required || (row.Folder?scope==3:scope==4))continue;
                    string name=row.Name;
                    if(extension!=null && (row.Folder || !name.EndsWith(extension,StringComparison.OrdinalIgnoreCase)))continue;
                    bool match=true;
                    foreach(var word in words)if(name.IndexOf(word,StringComparison.OrdinalIgnoreCase)<0){match=false;break;}
                    if(!match)continue;
                    int rank=!name.StartsWith(phrase,StringComparison.OrdinalIgnoreCase)?3:
                        name.Length==phrase.Length?0:!row.Folder && name.LastIndexOf('.')==phrase.Length?1:2;
                    if(worst!=null && (rank>worst.Rank || (rank==worst.Rank && name.Length>worst.Value.Name.Length)))continue;
                    best.Add(new Hit{Rank=rank,Value=new Item{Name=name,Id=b.Parent+name,Local=true,Folder=row.Folder}});
                    if(best.Count>60)best.Remove(best.Max);
                    if(best.Count==60)worst=best.Max;
                }
            }
            return best.Select(h=>h.Value).ToList();
        }
    }
}
