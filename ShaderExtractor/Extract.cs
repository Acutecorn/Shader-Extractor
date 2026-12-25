using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Runtime.InteropServices;
using CUE4Parse.UE4.IO;
using CUE4Parse.UE4.IO.Objects;
using CUE4Parse.UE4.Versions;
using CUE4Parse.Encryption.Aes;
if(args.Length>0 && args[0]=="--disassemble") {
 if(args.Length!=2) { Console.Error.WriteLine("Usage: app --disassemble <shader folder>"); return 2; }
 try {
 var files=Directory.GetFiles(args[1],"*.dxil");
 if(files.Length==0) throw new InvalidDataException("No DXIL files found");
 int errors=0;
 foreach(var file in files) { try { Dump(file,Path.Combine(AppContext.BaseDirectory,"dxc","dxc.exe")); Console.WriteLine("Disassembled "+file); } catch(Exception e) { errors++; Console.Error.WriteLine(file+": "+e.Message); } }
 return errors==0?0:1;
 } catch(Exception e) { Console.Error.WriteLine(e.Message); return 1; }
}
if(args.Length >= 4 && args[0] == "--decode") return Decode(args);
if(args.Length != 2) { Console.Error.WriteLine("Usage: extractor <utoc> <targets.json>"); return 2; }
Directory.CreateDirectory("output");
using var reader = new IoStoreReader(args[0], versions: new VersionContainer(EGame.GAME_UE5_4));
if(reader.IsEncrypted) { Console.Write("AES key (local only): "); reader.AesKey = new FAesKey(Console.ReadLine() ?? ""); }
using var doc = JsonDocument.Parse(File.ReadAllText(args[1]));
int failures=0;
foreach(var t in doc.RootElement.EnumerateArray()) {
 var group=t.GetProperty("group").GetInt32();
 try {
  var bytes=Convert.FromHexString(t.GetProperty("chunk").GetString()!);
  if(bytes.Length != Marshal.SizeOf<FIoChunkId>()) throw new Exception("Unexpected chunk ID layout");
  var id=MemoryMarshal.Read<FIoChunkId>(bytes);
  if(!reader.DoesChunkExist(id)) throw new Exception("Chunk not found");
  var data=reader.Read(id);
  if(data.Length != t.GetProperty("compressed").GetInt32() && data.Length != t.GetProperty("uncompressed").GetInt32()) throw new Exception($"Unexpected group length {data.Length}");
  File.WriteAllBytes($"output/group_{group}.bin",data);
  Console.WriteLine($"Group {group}: {data.Length} bytes");
 } catch(Exception e) { failures++; Console.Error.WriteLine($"Group {group}: {e.GetType().Name}: extraction failed; check key, game version and compression support."); }
}
return failures==0?0:1;

static int Decode(string[] args) {
 if(args.Length < 4 || args.Length > 5) { Console.Error.WriteLine("Usage: app --decode <groups folder> <targets.json> <Oodle DLL> [dxc.exe]"); return 2; }
 try {
 var lib=NativeLibrary.Load(Path.GetFullPath(args[3]));
 var decompress=Marshal.GetDelegateForFunctionPointer<OodleDecode>(NativeLibrary.GetExport(lib,"OodleLZ_Decompress"));
 using var doc=JsonDocument.Parse(File.ReadAllText(args[2]));
 Directory.CreateDirectory("shaders");
 int failures=0;
 foreach(var t in doc.RootElement.EnumerateArray()) {
 int shader=t.GetProperty("shader").GetInt32(), group=t.GetProperty("group").GetInt32();
 try {
 var input=File.ReadAllBytes(Path.Combine(args[1],$"group_{group}.bin"));
 int size=t.GetProperty("uncompressed").GetInt32(), offset=t.GetProperty("offset").GetInt32(), length=t.GetProperty("length").GetInt32();
 if(size<=0 || size>100_000_000 || offset<0 || length<=0 || (long)offset+length>size) throw new InvalidDataException("Invalid target bounds");
 byte[] data;
 if(input.Length==size) data=input;
 else {
 if(input.Length!=t.GetProperty("compressed").GetInt32()) throw new InvalidDataException("Group size mismatch");
 data=new byte[size];
 var n=decompress(input,input.LongLength,data,data.LongLength,1,0,0,IntPtr.Zero,0,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,0,3);
 if(n!=size) throw new InvalidDataException($"Oodle returned {n}, expected {size}");
 }
 var entry=data.AsSpan(offset,length).ToArray();
 int start=-1, total=0;
 for(int i=0;i<=entry.Length-32;i++) {
 if(entry[i]!=68 || entry[i+1]!=88 || entry[i+2]!=66 || entry[i+3]!=67) continue;
 int len=BitConverter.ToInt32(entry,i+24), count=BitConverter.ToInt32(entry,i+28);
 if(len<32 || len>entry.Length-i || count<=0 || count>(len-32)/4) continue;
 bool valid=true, dxil=false;
 for(int j=0;j<count;j++) {
 int p=BitConverter.ToInt32(entry,i+32+j*4);
 if(p<32+count*4 || p>len-8) { valid=false; break; }
 int chunkSize=BitConverter.ToInt32(entry,i+p+4);
 if(chunkSize<0 || chunkSize>len-p-8) { valid=false; break; }
 if(System.Text.Encoding.ASCII.GetString(entry,i+p,4)=="DXIL") dxil=true;
 }
 if(valid && dxil) { start=i; total=len; break; }
 }
 var stem=Path.Combine("shaders",$"shader_{shader}");
 File.WriteAllBytes(stem+".entry.bin",entry);
 if(start<0) throw new InvalidDataException("No structurally valid DXIL container in entry");
 File.WriteAllBytes(stem+".dxil",entry.AsSpan(start,total).ToArray());
 File.WriteAllText(stem+".json",JsonSerializer.Serialize(new {shader,group,offset,length,containerOffset=start,containerSize=total,archiveHash=t.GetProperty("hash").GetString(),entrySha1=Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(entry))}));
 var dxc=args.Length==5?args[4]:Path.Combine(AppContext.BaseDirectory,"dxc","dxc.exe");
 if(args.Length==5 || File.Exists(dxc)) Dump(stem+".dxil",dxc);
 Console.WriteLine($"Shader {shader}: validated DXIL, {total} bytes");
 } catch(Exception e) { failures++; Console.Error.WriteLine($"Shader {shader}: {e.Message}"); }
 }
 NativeLibrary.Free(lib); return failures==0?0:1;
 } catch(Exception e) { Console.Error.WriteLine(e.Message); return 1; }
}
static void Dump(string file,string dxc) {
 var stem=Path.ChangeExtension(file,null);
 var psi=new System.Diagnostics.ProcessStartInfo(Path.GetFullPath(dxc)) {UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true};
 psi.ArgumentList.Add("-dumpbin"); psi.ArgumentList.Add(Path.GetFullPath(file));
 using var proc=System.Diagnostics.Process.Start(psi)!;
 var stdout=proc.StandardOutput.ReadToEndAsync(); var stderr=proc.StandardError.ReadToEndAsync();
 if(!proc.WaitForExit(60000)) { proc.Kill(true); throw new TimeoutException("DXC timed out"); }
 var output=stdout.GetAwaiter().GetResult();
 File.WriteAllText(stem+".stderr.txt",stderr.GetAwaiter().GetResult());
 if(proc.ExitCode!=0 || !output.Contains("dx.op.")) throw new InvalidDataException("DXC did not produce expected shader IR; see stderr");
 File.WriteAllText(stem+".txt",output);
}
[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
delegate long OodleDecode([In] byte[] src,long srcLen,[Out] byte[] dst,long dstLen,int fuzzSafe,int checkCrc,int verbosity,IntPtr decBuf,long decBufSize,IntPtr callback,IntPtr callbackUser,IntPtr decoderMemory,long decoderMemorySize,int threadPhase);
