using System.Runtime.InteropServices;
namespace Rotation;

// Decode on a worker with the Windows Media Foundation source reader. Only
// video is selected. All timestamps below are from samples, never frame / FPS.
internal static class BattleVideoReader {
 const uint VideoStream=0xfffffffc,AllStreams=0xfffffffe;
 static readonly Guid Processing=new("fb394f3d-ccf1-42ee-bbb3-f9b845d5681d"),Major=new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"),
  Video=new("73646976-0000-0010-8000-00aa00389b71"),Subtype=new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),
  Nv12=new("3231564e-0000-0010-8000-00aa00389b71"),Rgb32=new("00000016-0000-0010-8000-00aa00389b71"),
  MinimumAperture=new("d7388766-18fe-48c6-a177-ee894867c8c4"),GeometricAperture=new("66758743-7e5f-400d-980a-aa8596c85696"),
  Size=new("1652c33d-d6b2-4012-b834-72030849a37d"),
  Stride=new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
 [DllImport("mfplat.dll",ExactSpelling=true)] static extern int MFStartup(uint version,uint flags);
 [DllImport("mfplat.dll",ExactSpelling=true)] static extern int MFShutdown();
 [DllImport("ole32.dll",ExactSpelling=true)] static extern int PropVariantClear(ref Value value);
 static readonly Guid Duration=new("6c990d33-bb8e-477a-8598-0d5d96fcd88a");
 [DllImport("mfplat.dll",ExactSpelling=true)] static extern int MFCreateAttributes(out IProperties attrs,int count);
 [DllImport("mfplat.dll",ExactSpelling=true)] static extern int MFCreateMediaType(out IType media);
 [DllImport("mfreadwrite.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]
 static extern int MFCreateSourceReaderFromURL(string file,IProperties attributes,out IReader source);

 // Unused members reserve COM slots in the Windows SDK declaration order.
 [ComImport,Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IProperties {
  void GetItem();void GetItemType();void CompareItem();void Compare();
  [PreserveSig] int GetUInt32(in Guid key,out int value);
  void GetUInt64(in Guid key,out ulong value);
  void GetDouble();void GetGuid(in Guid key,out Guid value);
  void GetStringLength();void GetString();void GetAllocatedString();void GetBlobSize();
  [PreserveSig] int GetBlob(in Guid key,out VideoArea area,int size,out int written);
  void GetAllocatedBlob();void GetUnknown();void SetItem();void DeleteItem();void DeleteAllItems();
  void SetUInt32(in Guid key,uint value);void SetUInt64();void SetDouble();void SetGuid(in Guid key,in Guid value);
 }
 [ComImport,Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IType {}
 // MFVideoArea (mfobjects.h). Each MFOffset stores the fractional word first.
 [StructLayout(LayoutKind.Sequential)]
 struct VideoArea {public ushort XFraction;public short X;public ushort YFraction;public short Y;public int Width,Height;}
 [StructLayout(LayoutKind.Explicit,Size=24)]
 struct Value { [FieldOffset(0)] public ushort Type;[FieldOffset(8)]public long Number; }
 [ComImport,Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IReader {
  void GetStreamSelection();void SetStreamSelection(uint stream,int selected);void GetNativeMediaType();
  void GetCurrentMediaType(uint stream,out IType media);
  void SetCurrentMediaType(uint stream,IntPtr reserved,IType media);
  void SetCurrentPosition(in Guid unit,in Value time);
  void ReadSample(uint stream,uint flags,out uint actual,out uint status,out long time,out ISample sample);
  void Flush();void GetServiceForStream();
  [PreserveSig] int GetPresentationAttribute(uint stream,in Guid key,out Value result);
 }
 [ComImport,Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ISample {
  // IMFAttributes (30 methods)
  void GetItem();void GetItemType();void CompareItem();void Compare();void GetUInt32();void GetUInt64();
  void GetDouble();void GetGuid();void GetStringLength();void GetString();void GetAllocatedString();
  void GetBlobSize();void GetBlob();void GetAllocatedBlob();void GetUnknown();void SetItem();void DeleteItem();
  void DeleteAllItems();void SetUInt32();void SetUInt64();void SetDouble();void SetGuid();void SetString();
  void SetBlob();void SetUnknown();void LockStore();void UnlockStore();void GetCount();void GetItemByIndex();void CopyAllItems();
  void GetSampleFlags();void SetSampleFlags();void GetSampleTime();void SetSampleTime();void GetSampleDuration();void SetSampleDuration();
  void GetBufferCount();void GetBufferByIndex();void ConvertToContiguousBuffer(out IBuffer buffer);
 }
 [ComImport,Guid("045fa593-8799-42b8-bc8d-8968c6453507"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IBuffer {
  void Lock(out IntPtr data,out uint capacity,out uint length);
  void Unlock();
 }
 internal sealed class Frame {
  internal int Width,Height,StrideBytes,Ms;
  internal byte[] Pixels;
  internal bool Planar;
  int left,top,planeHeight;
  internal void Format(int width,int height,int stride,bool planar=false){
   if(width<64||height<64||width>8192||height>4320||stride==int.MinValue||Math.Abs(stride)<width*(planar?1:4)||Math.Abs(stride)>65536||
      planar&&(stride<0||(width|height|stride)%2!=0))
    throw new InvalidDataException("暂不支持此分辨率或行跨度。");
   Width=width;Height=planeHeight=height;StrideBytes=stride;Planar=planar;left=top=0;
   int bytes=checked(Math.Abs(stride)*(planar?height+height/2:height));
   if(Pixels?.Length!=bytes)Pixels=new byte[bytes];
  }
  // The decoder may pad a picture (e.g. 1080 lines stored in 1088).
  // Crop only the visible view, never shift the UV plane or change the buffer size.
  internal bool Display(int x,int y,int width,int height){
   if(x<0||y<0||width<64||height<64||width>Width-x||height>Height-y)return false;
   left+=x;top+=y;Width=width;Height=height;
   return true;
  }
  internal int LumaRow(int y)=>(top+y)*StrideBytes+left;
  internal int ChromaRow(int y)=>(planeHeight+(top+y)/2)*StrideBytes+(left&~1);
  // A borrowed view is only valid during the current sample callback.
  // Chroma and bottom-up RGB still use the ORIGINAL frame's geometry.
  internal void Center(Frame raw,int x,int y){
   if(raw==this||x<0||y<0||x>(raw.Width-64)/2||y>(raw.Height-64)/2)
    throw new ArgumentOutOfRangeException(nameof(x));
   Width=raw.Width-2*x;Height=raw.Height-2*y;Ms=raw.Ms;
   left=raw.left+x;top=raw.top+y;planeHeight=raw.planeHeight;
   StrideBytes=raw.StrideBytes;Planar=raw.Planar;Pixels=raw.Pixels;
  }
  internal (int R,int G,int B) Color(int x,int y){
   x+=left;y+=top;
   if(!Planar){
    int target=(StrideBytes>0?y:planeHeight-1-y)*Math.Abs(StrideBytes)+x*4;
    return(Pixels[target+2],Pixels[target+1],Pixels[target]);
   }
   int uv=(planeHeight+y/2)*StrideBytes+(x&~1);
   int yy=(Pixels[y*StrideBytes+x]-16)*298,u=Pixels[uv]-128,v=Pixels[uv+1]-128;
   static int Clip(int n)=>Math.Clamp((n+128)>>8,0,255);
   return(Clip(yy+459*v),Clip(yy-55*u-136*v),Clip(yy+541*u));
  }
 }
 static void Drop(object value){if(value!=null)Marshal.ReleaseComObject(value);}
 static void Format(IReader reader,Frame frame){
  reader.GetCurrentMediaType(VideoStream,out var current);
  try{
   var props=(IProperties)current;
   props.GetUInt64(Size,out var size);
   props.GetGuid(Subtype,out var format);
   if(format!=Rgb32&&format!=Nv12)throw new InvalidDataException("解码器未返回可读的画面。");
   int w=(int)(size>>32),h=(int)size;
   if(props.GetUInt32(Stride,out var stride)<0)stride=format==Nv12?w:-4*w;
   frame.Format(w,h,stride,format==Nv12);
   foreach(var key in new[]{MinimumAperture,GeometricAperture}){
    int bytes=Marshal.SizeOf<VideoArea>();
    if(props.GetBlob(key,out var area,bytes,out int written)>=0&&written==bytes&&area.XFraction==0&&area.YFraction==0&&
       frame.Display(area.X,area.Y,area.Width,area.Height))break;
   }
  }finally{Drop(current);}
 }
 internal static void Read(string file,int startMs,int endMs,int stepMs,Action<Frame> sample,CancellationToken token,
   Action<int> durationMs=null,int maxSamples=int.MaxValue){
  if(!Path.IsPathFullyQualified(file)||new Uri(file).IsUnc||!File.Exists(file))throw new InvalidDataException("请选择本机可读取的录像文件。");
  if(startMs<0||endMs<=startMs||endMs-startMs>600000||endMs>10800000||stepMs<1)throw new InvalidDataException("请截取 10 分钟以内的战斗区间。");
  token.ThrowIfCancellationRequested();
  Marshal.ThrowExceptionForHR(MFStartup(0x20070,0));
  IReader reader=null;IType media=null;IProperties attrs=null;
  try{
   Marshal.ThrowExceptionForHR(MFCreateAttributes(out attrs,1));
   attrs.SetUInt32(Processing,1);
   Marshal.ThrowExceptionForHR(MFCreateSourceReaderFromURL(file,attrs,out reader));
   if(durationMs!=null&&reader.GetPresentationAttribute(0xffffffff,Duration,out var duration)>=0){
    try{
     if(duration.Type==21&&duration.Number>0)durationMs((int)Math.Min(10800000L,Math.Ceiling(duration.Number/10000d)));
    }finally{PropVariantClear(ref duration);}
   }
   reader.SetStreamSelection(AllStreams,0);reader.SetStreamSelection(VideoStream,1);
   Marshal.ThrowExceptionForHR(MFCreateMediaType(out media));
   var p=(IProperties)media;p.SetGuid(Major,Video);p.SetGuid(Subtype,Nv12);
   try{reader.SetCurrentMediaType(VideoStream,IntPtr.Zero,media);}
   catch(COMException){p.SetGuid(Subtype,Rgb32);reader.SetCurrentMediaType(VideoStream,IntPtr.Zero,media);}
   var frame=new Frame();Format(reader,frame);
   if(startMs>0)reader.SetCurrentPosition(Guid.Empty,new Value{Type=20,Number=startMs*10000L});
   long next=startMs*10000L;
   int samples=0;
   for(;;){
    token.ThrowIfCancellationRequested();
    reader.ReadSample(VideoStream,0,out _,out var status,out var time,out var packet);
    try{
     if((status&1)!=0)throw new InvalidDataException("媒体解码器无法读取下一帧。");
     if((status&2)!=0||time>=endMs*10000L)break;
     if((status&0x30)!=0)Format(reader,frame);
     if(packet==null||time<next)continue;
     packet.ConvertToContiguousBuffer(out var buffer);
     try{
      buffer.Lock(out var data,out _,out var length);
      try{
       if(length<frame.Pixels.Length)throw new InvalidDataException("视频帧长度不足。");
       Marshal.Copy(data,frame.Pixels,0,frame.Pixels.Length);
      }finally{buffer.Unlock();}
     }finally{Drop(buffer);}
     frame.Ms=(int)((time+5000)/10000);
     sample(frame);samples++;
     if(samples>=maxSamples)break;
     long delta=stepMs*10000L;
     next+=((time-next)/delta+1)*delta;
    }finally{Drop(packet);}
   }
   if(samples==0)throw new InvalidDataException("此区间没有可读的视频画面，请检查起始时间。");
  }catch(COMException ex){
   throw new InvalidDataException("系统无法解码该录像。请检查视频编码，或改用 H.264 MP4。错误码 "+ex.HResult.ToString("X8"),ex);
  }finally{Drop(media);Drop(reader);Drop(attrs);MFShutdown();}
 }
}
