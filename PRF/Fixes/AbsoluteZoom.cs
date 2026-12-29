#if CLIENT
using System.Collections.Generic;
using System.Reflection.Emit;
using BepInEx.Configuration;
using HarmonyLib;
using Rewired;
using UnityEngine;

namespace PRF.Fixes;

[Fix]
[HarmonyPatch]
internal class AbsoluteZoom : ConfigurableFix
{
    private const string AxisName = "Zoom View";
    
    private static ConfigEntry<float> _cockpitSensitivity = null!;
    private static ConfigEntry<float> _orbitSensitivity = null!;
    private static ConfigEntry<float> _tvSensitivity = null!;
    private static ConfigEntry<bool> _useAbsolute = null!;
    private static ConfigEntry<bool> _useNegative = null!;
    private static ConfigEntry<bool> _invertAxis = null!;
    private static ConfigEntry<bool> _useScrollOnMap = null!;
    private static float? _currentMapZoom;
    
    public AbsoluteZoom(ConfigFile config) : base(config)
    {
        _useAbsolute = config.Bind(GetType().Name, "Use Absolute zoom", true,
            "Use absolute zoom. If this is unchecked, this will use the relative implementation.");
        
        _useNegative = config.Bind(GetType().Name, "Use Negative region", true,
            "Whether or not to use the negative region of the axis for the absolute bind. Note that the relative mode REQUIRES your device to have a negative portion.");
        
        _invertAxis = config.Bind(nameof(AbsoluteZoom), "Invert zoom axis", false,
            "Whether to invert the bound zoom axis' direction.");
        
        _cockpitSensitivity = config.Bind(GetType().Name, "Relative Cockpit zoom sensitivity", 5f,
            new ConfigDescription(
                "Sensitivity of the default RELATIVE zoom in cockpit view. Only works if this is set to relative mode.",
                new AcceptableValueRange<float>(0f, 30f)));
        
        _orbitSensitivity = config.Bind(GetType().Name, "Relative Orbit (cam 2) zoom sensitivity", 1f,
            new ConfigDescription(
                "Sensitivity of the default RELATIVE zoom in orbit view. Only works if this is set to relative mode.",
                new AcceptableValueRange<float>(0f, 30f)));
        
        _tvSensitivity = config.Bind(GetType().Name, "Relative Flyby (cam 3) zoom sensitivity", 1f,
            new ConfigDescription(
                "Sensitivity of the default RELATIVE zoom in flyby view. Only works if this is set to relative mode.",
                new AcceptableValueRange<float>(0f, 30f)));
        _useScrollOnMap = config.Bind(GetType().Name, "Use scroll on map", false,
            "Forces the use of the scroll wheel to zoom the map. When this is on, ONLY the scroll wheel zooms the map.\n" +
            "It's advised to debind the scroll wheel from the regular zoom view axis if you wanna use this.");
    }
    
    protected override string Description =>
        $"{base.Description}\n\"Zoom View\" bind will function as an absolute axis for camera.";
    
    protected override bool DefaultEnabled => false;
    
    public static float GetCockpitSensitivity() => _cockpitSensitivity.Value;
    
    public static float GetOrbitSensitivity() => _orbitSensitivity.Value;
    
    public static float GetTVSensitivity() => _tvSensitivity.Value;
    
    [HarmonyPatch(typeof(CameraCockpitState), nameof(CameraCockpitState.UpdateState))]
    [HarmonyPostfix]
    // ReSharper disable once InconsistentNaming
    public static void CockpitCamStateUpdatePostfix(CameraCockpitState __instance, ref CameraStateManager cam)
    {
        if (!_useAbsolute.Value || __instance.pilot.dead) return;
        var input = GetZoomInput();
        cam.mainCamera.fieldOfView = Mathf.Lerp(__instance.minFOV, __instance.maxFOV, input);
        cam.cockpitCamRender.fieldOfView = cam.mainCamera.fieldOfView;
    }
    
    /// <summary>
    /// Adds sensitivity to cockpit camera fov.
    /// </summary>
    /// <param name="instructions"></param>
    /// <returns></returns>
    [HarmonyPatch(typeof(CameraCockpitState), nameof(CameraCockpitState.UpdateState))]
    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> CockpitFovAdjFix(IEnumerable<CodeInstruction> instructions)
    {
        var matcher = new CodeMatcher(instructions)
            .MatchForward(
                false,
                new CodeMatch(
                    OpCodes.Ldfld,
                    AccessTools.Field(typeof(CameraCockpitState), nameof(CameraCockpitState.FOVAdjustment))
                ),
                new CodeMatch(OpCodes.Ldc_R4, 5f)
            );
        
        if (matcher.IsValid)
        {
            PRF.Logger.LogDebug("Found cockpit fov adjustment constant.");
            matcher.Advance(1);
            
            
            matcher.SetInstruction(
                new CodeInstruction(
                    OpCodes.Call,
                    AccessTools.Method(typeof(AbsoluteZoom), nameof(GetCockpitSensitivity))
                )
            );
        }
        else
            PRF.Logger.LogWarning("Failed to find cockpit fov adjustment constant.");
        
        return matcher.InstructionEnumeration();
    }
    
    [HarmonyPatch(typeof(CameraOrbitState), nameof(CameraOrbitState.Inputs))]
    [HarmonyPostfix]
    // ReSharper disable once InconsistentNaming
    public static void AbsoluteZoomInOrbit(CameraOrbitState __instance, ref CameraStateManager cam)
    {
        if (!_useAbsolute.Value) return;
        var input = GetZoomInput();
        __instance.viewDistAdjust = Mathf.Lerp(0.0f, 10.0f, input);
    }
    
    [HarmonyPatch(typeof(CameraOrbitState), nameof(CameraOrbitState.Inputs))]
    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> OrbitDistFix(IEnumerable<CodeInstruction> instructions)
    {
        var matcher = new CodeMatcher(instructions)
            .MatchForward(
                false,
                new CodeMatch(
                    OpCodes.Ldstr,
                    AxisName
                ),
                new CodeMatch(ci => ci.opcode == OpCodes.Call || ci.opcode == OpCodes.Callvirt)
            );
        
        if (matcher.IsValid)
        {
            PRF.Logger.LogDebug("Orbit zoom view thing found");
            matcher.Advance(2);
            matcher.InsertAndAdvance(
                new CodeInstruction(
                    OpCodes.Call,
                    AccessTools.Method(typeof(AbsoluteZoom), nameof(GetOrbitSensitivity))
                )
            );
            matcher.Insert(new CodeInstruction(OpCodes.Mul));
        }
        
        return matcher.InstructionEnumeration();
    }
    
    [HarmonyPatch(typeof(CameraTVState), nameof(CameraTVState.UpdateState))]
    [HarmonyPostfix]
    // ReSharper disable once InconsistentNaming
    public static void AbsoluteZoomTV(CameraTVState __instance, ref CameraStateManager cam)
    {
        if (!_useAbsolute.Value) return;
        var input = GetZoomInput();
        cam.mainCamera.fieldOfView = Mathf.Lerp(5.0f, 80.0f, input); // This is hardcoded in the game code smh...
    }
    
    [HarmonyPatch(typeof(CameraTVState), nameof(CameraTVState.UpdateState))]
    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> TVFovFix(IEnumerable<CodeInstruction> instructions)
    {
        var matcher = new CodeMatcher(instructions)
            .MatchForward(
                false,
                new CodeMatch(
                    OpCodes.Ldstr,
                    AxisName
                ),
                new CodeMatch(ci => ci.opcode == OpCodes.Call || ci.opcode == OpCodes.Callvirt)
            );
        
        if (matcher.IsValid)
        {
            PRF.Logger.LogDebug("TV zoom view thing found");
            matcher.Advance(2);
            matcher.InsertAndAdvance(
                new CodeInstruction(
                    OpCodes.Call,
                    AccessTools.Method(typeof(AbsoluteZoom), nameof(GetTVSensitivity))
                )
            );
            matcher.Insert(new CodeInstruction(OpCodes.Mul));
        }
        
        return matcher.InstructionEnumeration();
    }
    
    [HarmonyPatch(typeof(DynamicMap), nameof(DynamicMap.MapControls))]
    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> MapControlsTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var matcher = new CodeMatcher(instructions)
            .MatchForward(true,
                new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(DynamicMap), nameof(DynamicMap.SetZoomLevel)))
            );
        if (matcher.IsValid)
        {
            matcher.RemoveInstructionsInRange(0, matcher.Pos);
            matcher.Start();
            matcher.InsertAndAdvance(
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(AbsoluteZoom), nameof(AbsoluteZoom.HandleMapZoom)))
                );
        }
        else PRF.Logger.LogWarning("Failed to find DynamicMap.SetZoomLevel");

        return matcher.InstructionEnumeration();
    }
    
    private static void HandleMapZoom(DynamicMap map)
    {
        var temp = GetZoomForMap();
        var zoom = StandardToMapRange(temp);
        map.SetZoomLevel(zoom);
    }
    
    private static float GetZoomForMap()
    {
        if (!_useScrollOnMap.Value) return GetZoomInput();
        _currentMapZoom ??= GetZoomInput();
        var mouse = ReInput.controllers.Mouse;
        var scroll = mouse.GetAxisRaw(2); // index 0 = first axis (scroll wheel)
        _currentMapZoom += scroll * 0.02f;
        return _currentMapZoom!.Value;
    }
    
    private static float StandardToMapRange(float input)
    {
        return Mathf.Lerp(1f, 40f, input);
    }
    
    [HarmonyPatch(typeof(DynamicMap), nameof(DynamicMap.Minimize))]
    [HarmonyPostfix]
    public static void MinimizePostfix(DynamicMap __instance)
    {
        _currentMapZoom = null;
    }
    
    private static float GetZoomInput()
    {
        var input = GameManager.playerInput.GetAxis(AxisName);
        
        if (_useNegative.Value) input = (input + 1) / 2;
        
        if (_invertAxis.Value) input = 1f - input;
        
        return input;
    }
}
#endif