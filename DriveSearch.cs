using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

partial class AeroDock {
    // Each query has its own bounded result set. Nothing is cached on disk.
    sealed class DriveQuery {
        internal readonly string[] Roots;
        readonly string phrase;
        readonly string[] words;
        readonly int scope;
        readonly CancellationToken token;
        readonly object gate=new object();
        readonly Dictionary<string,Item> hits=new Dictionary<string,Item>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> active=new HashSet<string>();
        int version;
        internal int Unavailable;
        internal long Checked;
        internal bool Truncated;
        static readonly SemaphoreSlim readers=new SemaphoreSlim(2);
        static readonly SemaphoreSlim indexReaders=new SemaphoreSlim(2);

        internal static bool LocalType(DriveType type){
            return type==DriveType.Fixed || type==DriveType.Removable || type==DriveType.Ram ||
                   type==DriveType.CDRom;
        }
        internal static string[] LocalRoots(){
            var roots=new List<string>();
            foreach(var drive in DriveInfo.GetDrives()){
                try{
                    if(LocalType(drive.DriveType) && drive.IsReady)roots.Add(drive.Name);
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            return roots.ToArray();
        }
        internal DriveQuery(string query,int filter,string[] roots,CancellationToken cancel){
            phrase=query;scope=filter;Roots=roots;token=cancel;
            words=query.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries)
                .OrderByDescending(w=>w.Length).ToArray();
            foreach(string root in roots)active.Add(root);
        }
        bool Match(string name,bool folder){
            if(folder?scope==3:scope==4)return false;
            foreach(var word in words)if(name.IndexOf(word,StringComparison.OrdinalIgnoreCase)<0)return false;
            return true;
        }
        int Rank(Item a){
            if(String.Equals(a.Name,phrase,StringComparison.OrdinalIgnoreCase))return 0;
            if(!a.Folder && String.Equals(Path.GetFileNameWithoutExtension(a.Name),phrase,StringComparison.OrdinalIgnoreCase))return 1;
            return a.Name.StartsWith(phrase,StringComparison.OrdinalIgnoreCase)?2:3;
        }
        List<Item> Best(){
            return hits.Values.OrderBy(Rank).ThenBy(a=>a.Name.Length).ThenBy(a=>a.Name,StringComparer.OrdinalIgnoreCase)
                .ThenBy(a=>a.Id.Length).ThenBy(a=>a.Id,StringComparer.OrdinalIgnoreCase).Take(60).ToList();
        }
        void Add(string path,string name,bool folder){
            lock(gate){
                if(hits.ContainsKey(path))return;
                hits[path]=new Item{Id=path,Name=name,Folder=folder,Local=true};
                version++;
                if(hits.Count>60)Truncated=true;
                if(hits.Count>=320){
                    var best=Best();
                    hits.Clear();foreach(var item in best)hits[item.Id]=item;
                }
            }
        }
        internal List<Item> Snapshot(ref int last,out string progress){
            lock(gate){
                progress=String.Join(", ",active.Select(x=>x.TrimEnd('\\')));
                if(last==version)return null;
                last=version;
                return Best();
            }
        }

        // Use Windows Search for early results, restricted to local drive letters.
        // The direct scan always runs, including when the index is empty or offline.
        void ReadIndex(){
            var terms=phrase.Split(new[]{' ','\t','%','_','[',']','*','?'},StringSplitOptions.RemoveEmptyEntries)
                .OrderByDescending(t=>t.Length).Take(5).ToArray();
            if(terms.Length==0 || Roots.Length==0)return;
            try{
                using(var db=new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';")){
                    db.Open();
                    foreach(bool folder in new[]{true,false}){
                        token.ThrowIfCancellationRequested();
                        if(folder?scope==3:scope==4)continue;
                        string sql="SELECT TOP 100 System.ItemPathDisplay FROM SYSTEMINDEX WHERE ("+
                            String.Join(" OR ",Roots.Select(r=>"SCOPE='file:"+r.Substring(0,2)+"/'"))+
                            ") AND System.ItemType "+(folder?"=":"<>")+" 'Directory' AND "+
                            String.Join(" AND ",terms.Select(w=>"System.FileName LIKE '%"+w.Replace("'","''")+"%'"))+
                            " ORDER BY System.DateModified DESC";
                        using(var cmd=new OleDbCommand(sql,db)){
                            cmd.CommandTimeout=3;
                            using(var reader=cmd.ExecuteReader()){
                                while(reader.Read()){
                                    token.ThrowIfCancellationRequested();
                                    var path=reader[0] as string;
                                    if(path==null || path.Length<4 || !Roots.Contains(path.Substring(0,3),StringComparer.OrdinalIgnoreCase))continue;
                                    string name=Path.GetFileName(path);
                                    if(!Match(name,folder))continue;
                                    try{
                                        var attr=File.GetAttributes(path);
                                        if((attr&(FileAttributes.System|FileAttributes.ReparsePoint))==0 &&
                                           ((attr&FileAttributes.Directory)!=0)==folder)Add(path,name,folder);
                                    }catch(IOException){}catch(UnauthorizedAccessException){}
                                }
                            }
                        }
                    }
                }
            }catch(OperationCanceledException){throw;}catch(Exception ex){Debug.WriteLine(ex.Message);}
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

        void Walk(string root){
            var pending=new Queue<string>();
            pending.Enqueue(root);
            long count=0;
            try{
                while(pending.Count>0){
                    token.ThrowIfCancellationRequested();
                    string parent=pending.Dequeue();
                    Entry entry;
                    string pattern=@"\\?\"+parent+"*";
                    IntPtr handle=FindFirstFileExW(pattern,1,out entry,0,IntPtr.Zero,2);
                    if(handle==Invalid && Marshal.GetLastWin32Error()==87)
                        handle=FindFirstFileExW(pattern,1,out entry,0,IntPtr.Zero,0);
                    if(handle==Invalid){
                        if(parent==root){Interlocked.Increment(ref Unavailable);break;}
                        continue;
                    }
                    try{
                        do{
                            token.ThrowIfCancellationRequested();
                            string name=entry.Name;
                            if(name=="." || name==".." || String.IsNullOrEmpty(name))continue;
                            // Do not cross junctions or symbolic links into other volumes or shares.
                            if((entry.Attributes&(FileAttributes.System|FileAttributes.ReparsePoint))!=0)continue;
                            bool folder=(entry.Attributes&FileAttributes.Directory)!=0;
                            if(folder)pending.Enqueue(parent+name+"\\");
                            if(Match(name,folder))Add(parent+name,name,folder);
                            if(++count==2048){Interlocked.Add(ref Checked,count);count=0;}
                        }while(FindNextFileW(handle,out entry));
                    }finally{FindClose(handle);}
                }
            }finally{
                Interlocked.Add(ref Checked,count);
                lock(gate){active.Remove(root);}
            }
        }
        async Task RunWorker(SemaphoreSlim limit,Action action){
            await limit.WaitAsync(token).ConfigureAwait(false);
            try{await Task.Run(action,token).ConfigureAwait(false);}
            finally{limit.Release();}
        }
        internal async Task Run(){
            var fast=RunWorker(indexReaders,ReadIndex);
            var scans=ScanDrives();
            await Task.WhenAll(fast,scans).ConfigureAwait(false);
        }
        internal async Task ScanDrives(){
            // Avoid touching every disk for each keystroke.
            await Task.Delay(400,token).ConfigureAwait(false);
            await Task.WhenAll(Roots.Select(root=>RunWorker(readers,()=>Walk(root)))).ConfigureAwait(false);
        }
    }
}
