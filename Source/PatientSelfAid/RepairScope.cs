using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.FirstAid;

namespace KenshiPorts.PatientSelfAid;

/// <summary>Preserves the explicit robot-self-aid order when organic wounds exist but the patient has only a robot kit.</summary>
public static class RepairScope
{
    const string SaveKey = "PatientSelfAid.robotOrder.v1";
    sealed class Intent { }
    static readonly ConditionalWeakTable<MedicalState, Intent> s_repairs = new();
    [ThreadStatic] static MedicalState? s_current;
    public static void Mark(MedicalState body) => s_repairs.GetValue(body, _ => new());
    public static bool Marked(MedicalState body) => s_repairs.TryGetValue(body, out _);
    public static void Clear(MedicalState body) => s_repairs.Remove(body);
    public static void Install(Harmony harmony)
    {
        var firstAid = typeof(FirstAidSystem);
        var medical = typeof(MedicalState);
        harmony.Patch(Require(firstAid, nameof(FirstAidSystem.Apply), typeof(World), typeof(Effect).MakeByRefType()),
            prefix: H(nameof(Begin)), finalizer: H(nameof(Finish)));
        harmony.Patch(Require(firstAid, "LetGo", typeof(CharacterCold)), postfix: H(nameof(End)));
        harmony.Patch(typeof(MedicalState).GetProperty(nameof(MedicalState.Wounds))!.GetMethod!, postfix: H(nameof(Wounds)));
        harmony.Patch(Require(medical, nameof(MedicalState.WriteSave), typeof(IDictionary<string, float>),
            typeof(IDictionary<string, bool>), typeof(IDictionary<string, string>), typeof(IDictionary<string, int>)),
            postfix: H(nameof(Write)));
        harmony.Patch(Require(medical, nameof(MedicalState.ReadSave), typeof(RaceData), typeof(IReadOnlyDictionary<string, float>),
            typeof(IReadOnlyDictionary<string, bool>), typeof(IReadOnlyDictionary<string, string>),
            typeof(Func<string, BodyPartTemplate>), typeof(IReadOnlyDictionary<string, int>)), postfix: H(nameof(Read)));
    }
    static MethodInfo Require(Type owner, string method, params Type[] arguments) =>
        AccessTools.DeclaredMethod(owner, method, arguments) ?? throw new MissingMethodException(owner.FullName, method);
    static HarmonyMethod H(string method) => new(typeof(RepairScope), method);
    public static void Begin(World world, in Effect effect, out MedicalState? __state)
    {
        __state = s_current;
        s_current = null;
        if (effect.Kind == FirstAidSystem.EffectTreat && effect.Source == effect.Target && effect.Source >= 0
            && effect.Source < world.Characters.HighWater && world.Characters.Cold(effect.Source) is { Medical: { } body } cold && Marked(body))
        {
            // Re-evaluate the kit at application time: an acquired organic kit or a completed repair invalidates the narrow bypass.
            if(!cold.TreatSplint && PatientSystem.ChooseKit(cold)==Meitou.Simulation.Items.ItemInfo.RobotKitFunction) s_current=body;
            else s_repairs.Remove(body);
        }
    }
    public static Exception? Finish(Exception? __exception, MedicalState? __state) { s_current = __state; return __exception; }
    public static void End(CharacterCold cold)
    {
        if (cold.Medical is { } body) s_repairs.Remove(body);
    }
    public static void Wounds(MedicalState __instance, ref IReadOnlyList<float> __result)
    {
        if (ReferenceEquals(__instance, s_current)) __result = Array.Empty<float>();
    }
    public static void Write(MedicalState __instance, IDictionary<string, bool> bools)
    {
        if (Marked(__instance)) bools[SaveKey] = true;
        else bools.Remove(SaveKey);
    }
    public static void Read(IReadOnlyDictionary<string, bool> bools, MedicalState __result)
    {
        if (bools.GetValueOrDefault(SaveKey)) Mark(__result);
    }
}
