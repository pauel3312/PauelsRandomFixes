#if CLIENT
using BepInEx.Configuration;
using HarmonyLib;
using NuclearOption.PhysicalHUD;
using NuclearOption.UIStyleSystem;
using UnityEngine;

namespace PRF.Fixes;

[Fix]
[HarmonyPatch]
internal class TargetDesignatorFix : ConfigurableFix
{
    private static ConfigEntry<bool> _alwaysShowIcon = null!;
    private static ConfigEntry<bool> _fadeWhenSafetyOn = null!;
    private static ConfigEntry<float> _opacitySafetyOn = null!;
    
    public TargetDesignatorFix(ConfigFile config) : base(config)
    {
        _alwaysShowIcon = config.Bind(GetType().Name, "Always Show Icon", true,
            "Always show Target Designator icon, even when the selected weapon's safety is on.");
        _fadeWhenSafetyOn = config.Bind(GetType().Name, "Fade Icon When Safety Is On", false,
            "Fade the Target Designator icon while weapon safety is on.");
        _opacitySafetyOn = config.Bind(GetType().Name, "Icon Opacity With Safety On", 0.25f,
            new ConfigDescription(
                "Target Designator icon opacity while weapon safety is on and FadeIconWhenSafetyOn is enabled.",
                new AcceptableValueRange<float>(0f, 1f)));
    }
    
    protected override string Description =>
        "When enabled, fixes Target Designator indicator on center of screen inconsistently showing depending on weapon" +
        " selected, and not properly updating on gear-up state until weapons are swapped.";
    
    [HarmonyPatch(typeof(CombatHUD), nameof(CombatHUD.LateUpdate))]
    [HarmonyPatch(typeof(CombatHUD), nameof(CombatHUD.UpdatePhysicalWeaponState))]
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(CombatHUD __instance)
    {
        var weaponState = __instance.weaponState;
        
        MeshRenderer? physicalDesignator;
        if (weaponState is PhysicalHUDWeaponState ws)
        {
            physicalDesignator = ws.targetDesignator;
        }
        else
        {
            PRF.Logger.LogWarning($"Weapon state {__instance.weaponState.GetType().Name} is not PhysicalHUDWeaponState");
            return;
        }
        if (physicalDesignator == null)
            return;
        var designator = physicalDesignator;
        // var startText =
        //     $"Got {(designator.enabled ? "enabled" : "disabled")} designator with color {designator.GetColor()}";
        
        var aircraft = __instance.aircraft;
        
        // Do not carry the previous aircraft's HUD state into spectating,
        // menus, or the next aircraft.
        if (aircraft == null)
        {
            designator.enabled = false;
            designator.SetColor(ThemeManager.Active.ColorTheme.AllClear);
            return;
        }
        
        // Landing gear full-up state (default vanilla check)
        var gearFullyRetracted = aircraft.gearState == LandingGear.GearState.LockedRetracted;
        
        // Weapon station's weapon safety on as primary check, in case something affects when safety is on or not
        var station = __instance.GetWeaponStation();
        
        // Use weapon safety as primary check and only fall-back to gear up check if that fails
        var safetyOn = station?.SafetyIsOn(aircraft) ?? !gearFullyRetracted;
        
        
        var shouldShowIcon = _alwaysShowIcon.Value || !safetyOn;
        
        designator.enabled = shouldShowIcon;

        // Additional optional fading out effect if _fadeWhenSafetyOn is on
        if (shouldShowIcon && _fadeWhenSafetyOn.Value && safetyOn)
            designator.SetColor(ThemeManager.Active.ColorTheme.AllClear.WithAlpha(_opacitySafetyOn.Value));
        designator.transform.localScale = Vector3.one;
        
        // PRF.Logger.LogDebug(startText + $"; now {(designator.enabled ? "enabled" : "disabled")} with color {designator.GetColor()}");
        
        ws.targetDesignator = designator;
    }
}
#endif