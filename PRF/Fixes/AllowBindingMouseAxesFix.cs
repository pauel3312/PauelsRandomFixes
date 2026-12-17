#if CLIENT
using BepInEx.Configuration;
using HarmonyLib;
using Rewired.UI.ControlMapper;

namespace PRF.Fixes;

[Fix]
[HarmonyPatch(typeof(ControlMapper))]
internal class AllowBindingMouseAxesFix : ConfigurableFix
{
    public AllowBindingMouseAxesFix(ConfigFile config) : base(config)
    {
        EnabledChanged += ChangeStatus;
    }
    
    protected override string Description =>
        $"{base.Description}\nAdds ability to rebind axes to mouse by moving mouse during assignment.";
    
    [HarmonyPatch(typeof(ControlMapper), nameof(ControlMapper.Awake))]
    [HarmonyPostfix]
    // ReSharper disable once InconsistentNaming
    internal static void ControlMapperAwakePostFix(ControlMapper __instance)
    {
        __instance.ignoreMouseXAxisAssignment = false;
        __instance.ignoreMouseYAxisAssignment = false;
    }
    
    private static void ChangeStatus(bool enabled)
    {
        var mapper = ControlMapper.Instance;
        if (mapper == null) return;
        mapper.ignoreMouseXAxisAssignment = !enabled;
        mapper.ignoreMouseYAxisAssignment = !enabled;
    }
    
}
#endif