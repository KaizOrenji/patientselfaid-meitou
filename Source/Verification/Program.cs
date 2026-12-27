using System.Runtime.Loader;
string root=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(context,name)=>{
    string path=name.Name=="PatientSelfAid.Meitou"?Path.Combine(root,"Workshop","PatientSelfAid-Meitou","PatientSelfAid.Meitou.dll")
        :Path.Combine(Environment.GetEnvironmentVariable("MEITOU_GAME_DIR")!,name.Name+".dll");
    return File.Exists(path)?context.LoadFromAssemblyPath(path):null;
};
PatientChecks.Run(root, args.Length > 1 ? args[1] : "en_GB",Path.GetFullPath(args[2]));
