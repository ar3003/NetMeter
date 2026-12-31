using System;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Collections.Generic;
using System.Linq;
using System.IO;

namespace NetMeter {
public sealed class Row {
    public string Name, File;
    public string Reason;
    public bool Tcp, Udp;
    public string Protocol { get {return Tcp && Udp ? "TCP + UDP" : Tcp ? "TCP" : Udp ? "UDP" : ""; } }
    public long Down, Up;
    public long Total { get { return Down + Up; } }
    public Row Copy(){return (Row)MemberwiseClone();}
}

// Real-time ETW only. No packet contents, URLs or traffic logs are stored.
public sealed class Traffic : IDisposable {
    [StructLayout(LayoutKind.Sequential)]
    struct Properties {
        public uint Size,Provider;
        public ulong Context,Time;
        public Guid Guid;
        public uint Clock,Flags,BufferKB,Min,Max,MaxMB,Mode,Flush,Enable,Age;
        public uint Count,Free,Lost,Written,FileLoss,RealLoss;
        public IntPtr LoggerThread;
        public uint FileOffset,NameOffset;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct LogFile {
        public IntPtr File,Logger;
        public long Time;
        public uint Buffers,Mode;
        // EVENT_TRACE (including its alignment padding)
        [MarshalAs(UnmanagedType.ByValArray,SizeConst=11)] public ulong[] Current;
        // TRACE_LOGFILE_HEADER
        [MarshalAs(UnmanagedType.ByValArray,SizeConst=7)] public ulong[] Header;
        public IntPtr LoggerName,LogFileName;
        [MarshalAs(UnmanagedType.ByValArray,SizeConst=26)] public ulong[] ZoneAndTimes;
        public IntPtr BufferCallback;
        public uint Size,Filled,EventsLost;
        public IntPtr Callback;
        public uint Kernel;
        public IntPtr Context;
    }
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate void Record(IntPtr ptr);
    const string Lib="advapi32.dll";
    [DllImport(Lib, CharSet=CharSet.Unicode)] static extern uint StartTraceW(out ulong id,string name,IntPtr props);
    [DllImport(Lib, CharSet=CharSet.Unicode)] static extern uint ControlTraceW(ulong id,string name,IntPtr props,uint code);
    [DllImport(Lib)] static extern uint EnableTraceEx2(ulong id,ref Guid provider,uint code,byte level,ulong any,ulong all,uint timeout,IntPtr opt);
    [DllImport(Lib,SetLastError=true)] static extern ulong OpenTraceW(ref LogFile file);
    [DllImport(Lib)] static extern uint ProcessTrace([In] ulong[] ids,uint count,IntPtr begin,IntPtr end);
    [DllImport(Lib)] static extern uint CloseTrace(ulong id);
    static Guid provider=new Guid("7dd42a49-5329-4832-8dfd-43d979153a88");
    readonly string session="NetMeter-"+Guid.NewGuid().ToString("N");
    ulong id,reader=ulong.MaxValue;
    IntPtr props,name;
    Record callback;
    Thread worker;
    volatile bool running;
    public volatile string Error;
    public uint Lost;
    readonly Dictionary<string,Row> rows=new Dictionary<string,Row>(StringComparer.OrdinalIgnoreCase);
    class Cached {public Row Value; public long Until;}
    readonly Dictionary<int,Cached> processes=new Dictionary<int,Cached>();
    static void Check(uint code){if(code!=0)throw new Win32Exception((int)code);}
    public void Start(){
        try {
            int size=Marshal.SizeOf(typeof(Properties));
            props=Marshal.AllocHGlobal(size+2048);
            Marshal.Copy(new byte[size+2048],0,props,size+2048);
            var config=new Properties { Size=(uint)size+2048, Clock=1,Flags=0x20000,BufferKB=64,
                Mode=0x100,Flush=1,NameOffset=(uint)size };
            Marshal.StructureToPtr(config,props,false);
            Check(StartTraceW(out id,session,props));
            running=true;
            name=Marshal.StringToHGlobalUni(session);
            callback=OnRecord;
            var log=new LogFile{Logger=name,Mode=0x10000100,Callback=Marshal.GetFunctionPointerForDelegate(callback),
                Current=new ulong[11], Header=new ulong[7], ZoneAndTimes=new ulong[26]};
            reader=OpenTraceW(ref log);
            if(reader==ulong.MaxValue)throw new Win32Exception(Marshal.GetLastWin32Error());
            Check(EnableTraceEx2(id,ref provider,1,5,0x30,0,3000,IntPtr.Zero));
            worker=new Thread(Consume){IsBackground=true};
            worker.Start();
        } catch { Dispose(); throw; }
    }
    void Consume(){
        uint result=ProcessTrace(new ulong[]{reader},1,IntPtr.Zero,IntPtr.Zero);
        if(result!=0 && result!=1223)Error=new Win32Exception((int)result).Message;
        else if(running)Error="The Windows network session ended unexpectedly.";
    }
    static bool Public4(byte a,byte b,byte c){
        if(a==0||a==10||a==127||a>=224)return false;
        if(a==100 && b>=64 && b<128 || a==169 && b==254 || a==172 && b>=16 && b<=31)return false;
        if(a==192 && (b==168 || b==0 && (c==0||c==2)))return false;
        if(a==198 && (b==18||b==19||b==51&&c==100) || a==203&&b==0&&c==113)return false;
        return true;
    }
    static bool IsInternet(IntPtr p,int at,bool v6){
        int a=Marshal.ReadByte(p,at),b=Marshal.ReadByte(p,at+1);
        if(v6){
            if(a==0 && b==0 && Marshal.ReadInt64(p,at)==0 && Marshal.ReadInt16(p,at+8)==0 && Marshal.ReadInt16(p,at+10)==-1)
                return IsInternet(p,at+12,false);
            return (a&0xe0)==0x20 && !(a==32 && b==1 && Marshal.ReadByte(p,at+2)==13 && Marshal.ReadByte(p,at+3)==184)
                || a==0 && b==100 && Marshal.ReadInt16(p,at+2)==-258;
        }
        return Public4((byte)a,(byte)b,Marshal.ReadByte(p,at+2));
    }
    Row Resolve(int pid){
        Cached hit;
        long now=Stopwatch.GetTimestamp();
        if(processes.TryGetValue(pid,out hit) && now<hit.Until)return hit.Value;
        string label=pid==4?"System":null, path=null;
        string reason=pid<=0?"No process ID":"Name unavailable";
        if(pid>4)try{
            using(var process=Process.GetProcessById(pid)){
                var processName=process.ProcessName;
                if(!String.IsNullOrWhiteSpace(processName))label=processName+".exe";
                path=process.MainModule.FileName;
                if(!String.IsNullOrEmpty(path))label=Path.GetFileName(path);
            }
        } catch(ArgumentException){reason="Process ended";}
          catch(InvalidOperationException){reason="Process unavailable";}
          catch(Win32Exception ex){if(ex.NativeErrorCode==5)reason="Access denied";}
          catch(NotSupportedException){}
        if(label==null)label=pid>0?"Unknown · PID "+pid:"Unknown";
        else reason=null;
        Row row;
        lock(rows){
            if(!rows.TryGetValue(label,out row))rows.Add(label,row=new Row{Name=label,File=path,Reason=reason});
        }
        if(processes.Count>4096)processes.Clear();
        processes[pid]=new Cached{Value=row,Until=now+Stopwatch.Frequency*5};
        return row;
    }
    void OnRecord(IntPtr e){
        try{
            // EVENT_RECORD.EventHeader.EventDescriptor.Id and UserDataLength.
            int op=(ushort)Marshal.ReadInt16(e,40);
            if(op!=10 && op!=11 && op!=26 && op!=27 && op!=42 && op!=43 && op!=58 && op!=59)return;
            bool v6=(op&16)!=0,recv=(op&1)!=0;
            if((ushort)Marshal.ReadInt16(e,86)<(v6?44:20))return;
            IntPtr data=Marshal.ReadIntPtr(e,IntPtr.Size==8?96:92);
            if(data==IntPtr.Zero || (!IsInternet(data,8,v6) && !(recv && op>=42 && IsInternet(data,v6?24:12,v6))))return;
            long bytes=(uint)Marshal.ReadInt32(data,4);
            if(bytes==0)return;
            var r=Resolve(Marshal.ReadInt32(data));
            lock(rows){
                if(op>=42)r.Udp=true;else r.Tcp=true;
                if(recv)r.Down+=bytes;else r.Up+=bytes;
            }
        }catch(Exception x){Error=x.Message;}
    }
    public Row[] Snapshot(){lock(rows)return rows.Values.Select(r=>r.Copy()).OrderByDescending(r=>r.Total).ThenBy(r=>r.Name).ToArray();}
    public void Dispose(){
        if(running){
            running=false;
            uint code=ControlTraceW(id,null,props,1);
            if(code!=0 && code!=4201)Error=new Win32Exception((int)code).Message;
            var info=(Properties)Marshal.PtrToStructure(props,typeof(Properties));
            Lost=info.Lost+info.RealLoss;
        }
        if(worker!=null && worker.IsAlive)worker.Join(1800);
        if(reader!=ulong.MaxValue){ CloseTrace(reader); reader=ulong.MaxValue; }
        if(worker!=null && worker.IsAlive)worker.Join(1000);
        if(props!=IntPtr.Zero){Marshal.FreeHGlobal(props);props=IntPtr.Zero;}
        if(name!=IntPtr.Zero){Marshal.FreeHGlobal(name);name=IntPtr.Zero;}
        GC.KeepAlive(callback);
    }
}
}
