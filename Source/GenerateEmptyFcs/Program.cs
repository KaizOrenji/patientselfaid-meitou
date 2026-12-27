using Meitou.Data.Fcs;
using System.Text.Json;
if(args.Length!=2)throw new ArgumentException("Output .mod and UTF-8 description file required.");
var description=File.ReadAllText(args[1]).Trim();
FcsWriter.WriteFile(new FcsFile{Author="KaizOrenji",Description=description},args[0]);
var read=FcsReader.ReadFile(args[0]);
if(read.Records.Count!=0||read.Dependencies.Count!=0||read.References.Count!=0||read.Author!="KaizOrenji"||read.Description!=description)throw new InvalidDataException("Standalone empty FCS round-trip failed");
Console.WriteLine(JsonSerializer.Serialize(new{read.Author,read.Description,Dependencies=read.Dependencies.ToArray(),References=read.References.ToArray(),Records=read.Records.Count}));
