# Building this independent port

Requires .NET 11 SDK and a local extraction of [MeitouClient 0.53.0](https://github.com/VlcekM/MeitouClient/releases/tag/v0.53.0). Run from this directory (PowerShell):

```powershell
$meitou = 'C:\path\to\Meitou-0.53.0-win-x64'
dotnet build Source/PatientSelfAid/PatientSelfAid.csproj -c Release "-p:GameDir=$meitou" "-p:ReferenceDir=$meitou" -p:DebugType=None -p:DebugSymbols=false "-p:PathMap=$PWD=/src"
dotnet run --project Source/GenerateEmptyFcs/GenerateEmptyFcs.csproj -c Release "-p:GameDir=$meitou" -- PatientSelfAid-Meitou.mod Workshop-description.txt
```

Package the generated code-only FCS, compiled PatientSelfAid.Meitou.dll, meitou.json, own locale, README, provenance and source. Do not copy any original files, upstream DLLs, RE_Kenshi.json, game files or Meitou libraries. This port is standalone, no original Workshop files are needed. The verification harness takes a fixture root with Workshop/PatientSelfAid-Meitou and a locale; only the official Meitou 0.53 runtime is required.