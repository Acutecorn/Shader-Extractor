# Targeted shader group extractor — experimental
Requires Windows, .NET SDK, internet for NuGet restore. Uses CUE4Parse. No game files are modified. Run PowerShell in this folder:

```
powershell -ExecutionPolicy Bypass -File build.ps1
powershell -ExecutionPolicy Bypass -File extract.ps1 -Utoc 'D:\Game\M1-Windows.utoc'
```

If encrypted, enter the same key used locally in FModel. Do not share it. If extraction fails, send the error (redact any keys). CUE4Parse may require Oodle setup or the correct game version. UE5.4 is a provisional default, not verified for M1. The package API and compilation have not been tested in this environment. Output contains compressed shader groups, not yet individual DXIL shaders. Zip only the output folder and send it for further analysis. Do not upload game containers. The targets manifest includes offsets and lengths for the next stage.

## Bundled DXC
Windows CI packages DXC v1.8.2505.1 and tests compilation and disassembly of a synthetic pixel shader. Run `app.exe --disassemble shaders` on existing DXIL files; no game or Oodle DLL needed. Outputs adjacent .txt and .stderr.txt files. Decode mode automatically uses bundled DXC when present. All five real M1 shader entries were previously extracted and structurally validated; actual DXC disassembly of these files remains to be tested. Never commit game shaders or keys to the public repository.
