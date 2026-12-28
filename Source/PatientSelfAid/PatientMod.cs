using System.Globalization;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.FirstAid;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;

namespace KenshiPorts.PatientSelfAid;

/// <summary>Independent Meitou implementation of the documented Patient Self Aid v4/v5 behaviour.</summary>
public sealed class PatientMod : IMod
{
    public PatientSettings Settings { get; } = new();
    public void Initialize(ModContext context)
    {
        Settings.Read(Path.Combine(context.Folder, "PatientSelfAid.ini"));
        context.AddTranslations("patientselfaid");
        context.AddSettings(Settings);
        RepairScope.Install(context.Harmony);
        context.AddSystem("self-aid", _ => new PatientSystem(Settings,
            (patient, medic, attempt, kit) => context.Log(context.Tr(
                "Patient Self Aid: {1} helping alongside {2}; attempt {3}/3; kit function {4}.", patient, medic, attempt, kit))),
            SystemAnchor.End);
    }
}

public sealed class PatientSettings
{
    int _enabled = 1, _debug, _revision;
    public int Revision => Volatile.Read(ref _revision);
    [Setting("Enable self-aid", Hint = "A conscious standing player patient uses their own kit while another player medic treats them.")]
    public bool Enabled { get => Volatile.Read(ref _enabled) != 0; set => Set(ref _enabled, value); }
    [Setting("Detailed log", Hint = "Log issued self-treatment orders; disabled by default.")]
    public bool Debug { get => Volatile.Read(ref _debug) != 0; set => Volatile.Write(ref _debug, value ? 1 : 0); }
    void Set(ref int field, bool value)
    {
        int next = value ? 1 : 0;
        if (Interlocked.Exchange(ref field, next) != next) Interlocked.Increment(ref _revision);
    }
    public void Read(string path)
    {
        if (!File.Exists(path)) return;
        foreach (string line in File.ReadLines(path))
        {
            var pair = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || !int.TryParse(pair[1].Split(';')[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)) continue;
            if (pair[0].Equals("Enabled", StringComparison.OrdinalIgnoreCase)) Enabled = value != 0;
            if (pair[0].Equals("Debug", StringComparison.OrdinalIgnoreCase)) Debug = value != 0;
        }
    }
}

/// <summary>Orders are ordinary TreatOrder commands; rates, charges, skills and simultaneous medics remain the engine's.</summary>
public sealed class PatientSystem(PatientSettings settings, Action<CharacterId, CharacterId, int, int>? log = null) : ITickSystem, IStateHashed
{
    sealed class Attempt { public long Last = long.MinValue; public int Count; }
    readonly Dictionary<CharacterId, Attempt> _attempts = [];
    long _nextScan;
    World? _world;
    int _revision = settings.Revision;
    public PatientSettings Settings => settings;
    public int Attempts(CharacterId id) => _attempts.TryGetValue(id, out var a) ? a.Count : 0;

    public void SlowWorld(World world)
    {
        _world = world;
        if (_revision != settings.Revision)
        {
            _revision = settings.Revision;
            foreach(var id in _attempts.Keys) ClearInactive(world,id);
            _attempts.Clear();
            _nextScan = 0;
        }
        if (!settings.Enabled) return;
        if (world.Tick < _nextScan) return;
        _nextScan = world.Tick + Math.Max(1, (long)Math.Ceiling(.5 / world.TickSeconds));
        var table = world.Characters;
        Dictionary<CharacterId, CharacterId>? targets = null;
        List<CharacterId>? idleMarks=null;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            var id = table.IdOf(slot);
            if(table.Cold(slot) is { Medical: { } body } marked && RepairScope.Marked(body) && (marked.TreatTarget!=id || table.Next[slot].Task!=(byte)CharacterTask.Treat))
                (idleMarks ??= []).Add(id);
            if (!table.TryResolveNext(id, out _)
                || table.Cold(slot) is not { IsPlayer: true, InCombat: false, Medical: { Incapacitated: false } } c) continue;
            if (c.TreatSplint || !FirstAidSystem.AtTreatment(c, (CharacterTask)table.Next[slot].Task)) continue;
            var target = c.TreatTarget;
            if (target == id) continue;
            if (table.TryResolveNext(target, out int patient) && table.Cold(patient)?.IsPlayer == true) (targets ??= new()).TryAdd(target, id);
        }
        // Most scans have no external medic. Preserve stale-scope cleanup, avoid idle dictionary/LINQ allocations.
        if (targets is null)
        {
            foreach(var id in _attempts.Keys) ClearInactive(world,id);
            _attempts.Clear();
            if(idleMarks is not null)foreach(var id in idleMarks)ClearInactive(world,id);
            return;
        }
        PruneAttempts(world,targets);
        if(idleMarks is not null)foreach(var id in idleMarks)if(!targets.ContainsKey(id))ClearInactive(world,id);
        foreach (var (id, medic) in targets.OrderBy(p => p.Key.Slot))
        {
            if (!_attempts.TryGetValue(id, out var attempt)) _attempts[id] = attempt = new();
            if (!table.TryResolveNext(id, out int slot) || table.Cold(slot) is not { } c || !CanHelp(world, slot, c)) continue;
            if (attempt.Count >= 3 || attempt.Last != long.MinValue && world.Tick - attempt.Last < Math.Ceiling(2 / world.TickSeconds)) continue;
            int function = ChooseKit(c);
            if (function == 0) continue;
            if (function == ItemInfo.RobotKitFunction) RepairScope.Mark(c.Medical!);
            // Meitou 0.53 separates the native first-aid and robotics order flags.
            world.Commands.Enqueue(new TreatOrder([id], id) { Tick = world.Tick + 1, Robot = function == ItemInfo.RobotKitFunction });
            attempt.Last = world.Tick;
            attempt.Count++;
            if (settings.Debug) log?.Invoke(id, medic, attempt.Count, function);
        }
    }

    // Keep the active-treatment predicate closure out of the idle scan method.
    void PruneAttempts(World world,Dictionary<CharacterId,CharacterId> targets)
    {
        foreach (var id in _attempts.Keys.Where(id => !targets.ContainsKey(id)).ToArray())
        { ClearInactive(world,id); _attempts.Remove(id); }
    }
    static void ClearInactive(World world, CharacterId id)
    {
        var table=world.Characters;
        if(table.TryResolveNext(id,out int slot)&&table.Cold(slot) is { Medical: { } body } cold
            && (cold.TreatTarget!=id||table.Next[slot].Task!=(byte)CharacterTask.Treat)) RepairScope.Clear(body);
    }
    public static bool CanHelp(World world, int slot, CharacterCold c) => c is
        { IsPlayer: true, InCombat: false, Fleeing: false, Medical: { Incapacitated: false, Standing: true } }
        && c.CarriedBy.IsNone && c.InSomething == HeldState.None && c.OrderQueue.Count == 0
        && world.Characters.Next[slot].Task == (byte)CharacterTask.Idle;

    public static int ChooseKit(CharacterCold c)
    {
        if (c is not { Medical: { Dead: false } body, Race: { } race, Inventory: { } inventory }) return 0;
        bool Holds(int function) => inventory.Items.Concat(inventory.Backpack?.Contents?.Items ?? [])
            .Any(i => i.Type == Meitou.Data.Fcs.FcsRecordType.Item && i.ItemFunction == function && i.Charges > 0 && i.Charges < 99999 && i.Quantity > 0);
        if ((!race.IsRobot && body.Wounds.Count > 0 || body.NeedsAid(race, false)) && Holds(ItemInfo.FirstAidKitFunction)) return ItemInfo.FirstAidKitFunction;
        if (body.NeedsAid(race, true) && Holds(ItemInfo.RobotKitFunction)) return ItemInfo.RobotKitFunction;
        return 0;
    }

    public void Hash(ref StateHasher hash)
    {
        hash.Add(_nextScan);
        hash.Add(settings.Enabled);
        foreach (var (id, attempt) in _attempts.OrderBy(p => p.Key.Slot).ThenBy(p => p.Key.Generation))
        {
            hash.Add(id);
            hash.Add(attempt.Last);
            hash.Add(attempt.Count);
        }
        if (_world is { } world)
            for (int slot = 0; slot < world.Characters.HighWater; slot++)
                if (world.Characters.Cold(slot)?.Medical is { } body && RepairScope.Marked(body)) hash.Add(world.Characters.IdOf(slot));
    }
}
