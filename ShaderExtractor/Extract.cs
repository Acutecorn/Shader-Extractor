using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Runtime.InteropServices;
using CUE4Parse.UE4.IO;
using CUE4Parse.UE4.IO.Objects;
using CUE4Parse.UE4.Versions;
using CUE4Parse.Encryption.Aes;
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
