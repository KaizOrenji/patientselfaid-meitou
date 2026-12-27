using System.Numerics;
using System.Reflection;
using KenshiPorts.PatientSelfAid;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Modding;
using Meitou.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.FirstAid;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;

static class PatientChecks
{
    static int s_passed;
    static ModHost s_host=null!;
    static GameDatabase s_db=null!;
    static PopulationData s_population=null!;
    static void Check(bool okay,string message){if(!okay)throw new Exception("FAIL: "+message);Console.WriteLine("PASS: "+message);s_passed++;}
    public static void Run(string root, string locale, string original)
    {
        string installRoot = Path.Combine(root, "Build", "locale-fixture", locale);
        Directory.CreateDirectory(Path.Combine(installRoot, "data"));
        File.WriteAllText(Path.Combine(installRoot, "data", "gamedata.base"), "");
        File.WriteAllText(Path.Combine(installRoot, "settings.cfg"), locale switch
        {
            "fr_FR-steam" => "language=en_GB\nsteam_language=english\n",
            "en_GB" => "",
            _ => $"language={locale}\n",
        });
        GameLanguage.SteamClientLanguage = locale == "fr_FR-steam" ? "french" : null;
        var selected = GameLanguage.Detect(GameInstall.Open(installRoot), []);
        Loc.Use(selected);
        Check(selected.Code == (locale == "fr_FR-steam" ? "fr_FR" : locale), $"{locale}: language detected by Meitou");
        s_db=new();
        var data=new FcsFile();
        foreach(var (id,function) in new[]{("kit",1),("robot-kit",12)})
        {
            var record=new FcsRecord{Type=(int)FcsRecordType.Item,StringId=id,Name=id};
            record.Ints["item function"]=function;record.Floats["charges"]=1000;record.Floats["quality"]=100;
            data.Records.Add(record);
        }
        s_db.Apply(data,"fixtures.mod");
        string path=Path.Combine(root,"Workshop","PatientSelfAid-Meitou","PatientSelfAid-Meitou.mod");
        var originalData=FcsReader.ReadFile(original);
        s_db.Apply(originalData,"PatientSelfAid.mod");
        var ownData=FcsReader.ReadFile(path);
        Check(originalData.Records.Count==0&&ownData.Records.Count==0&&ownData.Dependencies.Contains("PatientSelfAid.mod"),"Original and independent empty data contain no duplicate records");
        s_db.Apply(ownData,"PatientSelfAid-Meitou.mod");
        s_population=new PopulationData{Db=s_db,Sites=[],Factions=[]};
        var version = typeof(ModHost).Assembly.GetName().Version!;
        Check(version is { Major: 0, Minor: 53, Build: 0 }, "Official 0.53.0 libraries are loaded");
        s_host = ModHost.Load(new ModHostOptions([new("PatientSelfAid", original, ModSource.Local),new("PatientSelfAid-Meitou", path, ModSource.Local)], s_db, s_population,
            () => null, GameVersion: new CodeModVersion(version.Major, version.Minor, version.Build)));
        foreach(var note in s_host.Notices)Console.WriteLine(note);
        Check(s_host.Mods.Count==1&&s_host.Mods[0].Assemblies.Single().GetName().Name=="PatientSelfAid.Meitou","Real 0.53.0 loader accepts PatientSelfAid and installs its exact patches");
        CheckSettings(selected.Code);
        string? specific=Environment.GetEnvironmentVariable("PATIENT_REGRESSION_CASE");
        if(specific is null){Choices(); Integration(false); Integration(true); NoNearbyTreatment(); BoundedRetries(); Persistence();}
        if(specific is null or "splint") SplintExclusion();
        if(specific is null or "cancel") CancelScope();
        if(specific is null or "medkit") NewOrganicKit();
        if(specific is null or "pending") RejectedIntent();
        Console.WriteLine($"ALL {s_passed} PATIENT SELF AID CHECKS PASSED; fixtures, not a full play session.");
    }
    static void CheckSettings(string locale)
    {
        var group = s_host.Settings.Single();
        var shown = group.GetType().GetMethod("Shown", BindingFlags.Instance | BindingFlags.NonPublic)!;
        string Show(string text) => (string)shown.Invoke(group, [text])!;
        var enabled = group.Settings.Single(s => s.Key == "Enabled");
        var debug = group.Settings.Single(s => s.Key == "Debug");
        bool french = locale == "fr_FR";
        Check(Show(enabled.Label) == (french ? "Activer les soins sur soi" : enabled.Label) &&
            Show(debug.Label) == (french ? "Journal détaillé" : debug.Label), $"{locale}: both settings labels");
        Check((Show(enabled.Hint) != enabled.Hint) == french && (Show(debug.Hint) != debug.Hint) == french,
            $"{locale}: both settings hints and English fallback");
    }
    static ITickSystem Mod()
    {
        var system=s_host.Simulation!.Systems.Single(s=>s.Owner.Contains("patientselfaid")).Create(new SystemBuildContext(s_population,[]))!;
        var settings=system.GetType().GetProperty("Settings")!.GetValue(system)!;
        settings.GetType().GetProperty("Enabled")!.SetValue(settings,true);
        return system;
    }
    static CharacterCold Cold(bool hurt=true,bool robotPart=false,bool organicKit=true,bool robotKit=false)
    {
        var parts=new List<HealthPart>{new(new BodyPartTemplate{StringId="chest"},100,100){Flesh=hurt?30:100}};
        if(robotPart)parts.Add(new(new BodyPartTemplate{StringId="arm"},100,100){Flesh=30,Limb=LimbState.Replaced});
        var inventory=new Inventory();
        if(organicKit)inventory.Items.Add(new ItemInstance{Record="kit",Type=FcsRecordType.Item,ItemFunction=1,Charges=1000,MaxCharges=1000,Section="main",Quantity=1,Width=1,Height=1});
        if(robotKit)inventory.Items.Add(new ItemInstance{Record="robot-kit",Type=FcsRecordType.Item,ItemFunction=12,Charges=1000,MaxCharges=1000,Section="main",Quantity=1,Width=1,Height=1});
        var stats=new CharacterStats();stats[StatsEnumerated.Medic]=50;stats[StatsEnumerated.Robotics]=50;
        return new CharacterCold{IsPlayer=true,Race=new RaceData(),Stats=stats,Medical=new MedicalState(parts){Blood=100},Inventory=inventory};
    }
    static void Choices()
    {
        var c=Cold(robotPart:true,robotKit:true);
        Check(PatientSystem.ChooseKit(c)==1,"Organic wounds with an owned medkit take priority over damaged prosthetics");
        c.Inventory!.Items.RemoveAll(i=>i.ItemFunction==1);
        Check(PatientSystem.ChooseKit(c)==12,"A biological patient with damaged prosthetics can choose their own robot kit");
        c.Medical!.Parts[0].Flesh=100;c.Medical.Parts[1].Wear=50;c.Medical.Parts[1].Flesh=50;
        Check(PatientSystem.ChooseKit(c)==0,"Wear requiring a repair bed does not trigger pointless kit treatment");
        var healthy=Cold(false);
        Check(PatientSystem.ChooseKit(healthy)==0,"No untreated wound means no self-treatment order");
        healthy.Medical!.Parts[0].Flesh=40;healthy.Inventory!.Items[0].Charges=0;
        Check(PatientSystem.ChooseKit(healthy)==0,"An empty owned kit does not qualify");
    }
    static void Integration(bool robotic)
    {
        var system=Mod();
        var firstAid=new FirstAidSystem(GameConstants.From(null),new BodyOptions(),new ItemFactory(s_db,GameConstants.From(null)),new FirstAidSettings{AutoNpcs=false});
        using var world=new World(new WorldSettings{PublishSnapshots=false},new Flat(),[firstAid,system]);
        var patient=Cold(robotPart:robotic,organicKit:!robotic,robotKit:robotic);
        var doctor=Cold(false,organicKit:true,robotKit:true);
        if (robotic)
        {
            doctor.Stats![StatsEnumerated.Medic]=1;
            patient.Medical!.ApplyHit(0, new HitDamage(15, 0, 0), new MedicalContext(GameConstants.From(null), new BodyOptions(), patient.Race!));
        }
        float organicFlesh = patient.Medical!.Parts[0].Flesh;
        var pid=world.Characters.Spawn(new CharacterHot{Alive=true},patient,0);
        var did=world.Characters.Spawn(new CharacterHot{Alive=true,Position=new Vector3(1,0,0)},doctor,0);
        world.Commands.Enqueue(new TreatOrder([did],pid){Tick=0});
        bool repairedWhileWoundOpen = false;
        for(int tick=0;tick<70;tick++)
        {
            world.RunTick();
            repairedWhileWoundOpen |= patient.Medical.Wounds.Count > 0 && patient.Medical.Parts.Count > 1 && patient.Medical.Parts[1].Bandage > 0;
        }
        Check(patient.Inventory!.Items.Any(i=>i.Charges<1000),robotic
            ?"Real self-treatment consumes the biological patient's robot kit while another player medic treats them"
            :"Real self-treatment consumes the patient's own medkit alongside the other medic");
        Check(doctor.Inventory!.Items.Any(i=>i.Charges<1000),"The external doctor continues their normal engine treatment");
        if(robotic)
        {
            Check(repairedWhileWoundOpen,"Robot self-aid repairs the prosthetic while an open organic wound still exists and no own organic kit exists");
            Check(patient.Medical.Parts[0].Flesh==organicFlesh,"The helper does not invent flesh healing or multiply body recovery");
        }
        else Check(patient.Medical!.Parts[0].Bandage>0&&patient.TreatTarget==pid,"The patient receives a genuine engine TreatOrder targeted at themselves");
        var settings=system.GetType().GetProperty("Settings")!.GetValue(system)!;
        settings.GetType().GetProperty("Enabled")!.SetValue(settings,false);
        world.RunTick();
        Check((int)system.GetType().GetMethod("Attempts")!.Invoke(system,[pid])! ==0,"Live disabling resets attempt state immediately in the next serial step");
    }
    static void BoundedRetries()
    {
        var system=Mod();
        using var world=new World(new WorldSettings{PublishSnapshots=false},new Flat(),[system]);
        var patient=Cold();
        var pid=world.Characters.Spawn(new CharacterHot{Alive=true},patient,0);
        var doctor=Cold(false);doctor.TreatTarget=pid;doctor.TreatKneels=true;
        world.Characters.Spawn(new CharacterHot{Alive=true,Task=(byte)CharacterTask.Treat},doctor,0);
        var settings=system.GetType().GetProperty("Settings")!.GetValue(system)!;
        settings.GetType().GetProperty("Enabled")!.SetValue(settings,true);
        for(int tick=0;tick<190;tick++)world.RunTick();
        Check((int)system.GetType().GetMethod("Attempts")!.Invoke(system,[pid])! ==3,"Rejected orders stop after three attempts in one continuous treatment");
        var busy=Cold();busy.InCombat=true;
        var busyId=world.Characters.Spawn(new CharacterHot{Alive=true},busy,0);
        Check(!PatientSystem.CanHelp(world,busyId.Slot,busy),"A fighting patient is left alone");
        busy.InCombat=false;busy.Medical!.KnockOut(10);
        Check(!PatientSystem.CanHelp(world,busyId.Slot,busy),"An unconscious or down patient is left alone");
        using var newWorld=new World(new WorldSettings{PublishSnapshots=false},new Flat(),[Mod()]);
        Check(newWorld.Systems[0].GetType().GetMethod("Attempts")!.Invoke(newWorld.Systems[0],[pid]) is 0,"A new world has no attempts inherited from the previous save");
    }
    static void NoNearbyTreatment()
    {
        var system = Mod();
        using var world = new World(new WorldSettings { PublishSnapshots = false }, new Flat(), [system]);
        var patient = Cold();
        var other = Cold();
        var pid = world.Characters.Spawn(new CharacterHot { Alive = true }, patient, 0);
        var oid = world.Characters.Spawn(new CharacterHot { Alive = true }, other, 0);
        var medic = Cold(false);
        medic.TreatTarget = pid;
        world.Characters.Spawn(new CharacterHot { Alive = true, Task = (byte)CharacterTask.Treat }, medic, 0);
        world.RunTick();
        int Attempts(CharacterId id) => (int)system.GetType().GetMethod("Attempts")!.Invoke(system, [id])!;
        Check(Attempts(pid) == 0, "The patient waits until the medic reaches actual treatment");
        medic.TreatKneels = true;
        for (int tick = 0; tick < 40; tick++) world.RunTick();
        Check(Attempts(pid) > 0 && Attempts(oid) == 0, "Only the medic's actual target can self-treat");
    }
    static Type Scope()=>s_host.Mods[0].Assemblies.Single(a=>a.GetName().Name=="PatientSelfAid.Meitou").GetType("KenshiPorts.PatientSelfAid.RepairScope")!;
    static void SetMark(MedicalState body)=>Scope().GetMethod("Mark")!.Invoke(null,[body]);
    static bool IsMarked(MedicalState body)=>(bool)Scope().GetMethod("Marked")!.Invoke(null,[body])!;
    static void SplintExclusion()
    {
        var system=Mod();using var world=new World(new WorldSettings{PublishSnapshots=false},new Flat(),[system]);
        var patient=Cold();var pid=world.Characters.Spawn(new CharacterHot{Alive=true},patient,0);
        var doctor=Cold(false);doctor.TreatTarget=pid;doctor.TreatKneels=true;doctor.TreatSplint=true;
        world.Characters.Spawn(new CharacterHot{Alive=true,Task=(byte)CharacterTask.Treat},doctor,0);
        for(int i=0;i<40;i++)world.RunTick();
        Check((int)system.GetType().GetMethod("Attempts")!.Invoke(system,[pid])! ==0,"Splinting alone does not trigger a new self-bandaging order");
    }
    static void CancelScope()
    {
        var patient=Cold(robotPart:true,organicKit:false,robotKit:true);
        SetMark(patient.Medical!);
        var native=typeof(FirstAidSystem).GetMethod("LetGo",BindingFlags.NonPublic|BindingFlags.Static)!;
        native.Invoke(null,[patient]);
        Check(!IsMarked(patient.Medical!),"Native treatment cancellation/transition clears the temporary robot-only scope, not only normal completion");
    }
    static void NewOrganicKit()
    {
        using var world=new World(new WorldSettings{PublishSnapshots=false},new Flat(),[]);
        var patient=Cold(robotPart:true,organicKit:false,robotKit:true);
        patient.Medical!.ApplyHit(0,new HitDamage(15,0,0),new MedicalContext(GameConstants.From(null),new BodyOptions(),patient.Race!));
        Check(patient.Medical.Wounds.Count>0,"Fixture has a real open organic wound");
        SetMark(patient.Medical);
        patient.Inventory!.Items.Add(new ItemInstance{Record="kit",Type=FcsRecordType.Item,ItemFunction=1,Charges=1000,MaxCharges=1000,Section="main",Quantity=1,Width=1,Height=1});
        var pid=world.Characters.Spawn(new CharacterHot{Alive=true},patient,0);
        var scope=Scope();object?[] args=[world,new Effect{Kind=FirstAidSystem.EffectTreat,Source=pid.Slot,Target=pid.Slot},null];
        scope.GetMethod("Begin")!.Invoke(null,args);
        try{Check(patient.Medical.Wounds.Count>0,"Acquiring an organic kit after a repair intent never hides organic wounds from native treatment");}
        finally{scope.GetMethod("Finish")!.Invoke(null,[null,args[2]]);}
    }
    static void RejectedIntent()
    {
        var system=Mod();using var world=new World(new WorldSettings{PublishSnapshots=false},new Flat(),[system]);
        var patient=Cold(robotPart:true,organicKit:false,robotKit:true);var pid=world.Characters.Spawn(new CharacterHot{Alive=true},patient,0);
        var doctor=Cold(false);doctor.TreatTarget=pid;doctor.TreatKneels=true;world.Characters.Spawn(new CharacterHot{Alive=true,Task=(byte)CharacterTask.Treat},doctor,0);
        for(int i=0;i<40;i++)world.RunTick();
        Check(IsMarked(patient.Medical!),"Rejected-order fixture records a pending robot intent");
        doctor.TreatKneels=false;
        for(int i=0;i<40;i++)world.RunTick();
        Check(!IsMarked(patient.Medical!),"Rejected robot order cannot retain an intent after external treatment ends");
    }
    static void Persistence()
    {
        var c=Cold(robotPart:true,organicKit:false,robotKit:true);
        var scope=s_host.Mods[0].Assemblies.Single(a=>a.GetName().Name=="PatientSelfAid.Meitou").GetType("KenshiPorts.PatientSelfAid.RepairScope")!;
        scope.GetMethod("Mark")!.Invoke(null,[c.Medical]);
        var floats=new Dictionary<string,float>();var bools=new Dictionary<string,bool>();var strings=new Dictionary<string,string>();
        c.Medical!.WriteSave(floats,bools,strings);
        var loaded=MedicalState.ReadSave(c.Race!,floats,bools,strings,id=>new BodyPartTemplate{StringId=id});
        Check((bool)scope.GetMethod("Marked")!.Invoke(null,[loaded])!,"The explicit robot-order choice survives the real medical save/read pipeline");
        var untouched=Cold().Medical!;
        Check(!(bool)scope.GetMethod("Marked")!.Invoke(null,[untouched])!,"A different/new medical state never inherits another patient's repair intent");
    }
    sealed class Flat:IWalkability{public float GroundHeight(float x,float z)=>0;public bool IsWalkable(float x,float z)=>true;public PathResult FindPath(Vector3 from,Vector3 to)=>new([from,to]);}
}



