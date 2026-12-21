using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;

namespace SpectateMod.SpectateModCode.Patches;

/// <summary>
/// What a copy of a teammate's screen in a mini window (<see cref="Ui.NSpectateScreenView" />) needs on top of
/// <see cref="MirrorScreenPatches" />: unlike the full screen one, it is up while we use a screen of our own.
/// <para>
/// An ancient's name goes away while something covers our own event, the map for one. That says nothing about whether
/// something covers theirs, so in a window it stays.
/// </para>
/// </summary>
[HarmonyPatch(typeof(NAncientEventLayout), nameof(NAncientEventLayout.UpdateBannerVisibility))]
public static class WindowMirrorPatches
{
    public static bool IsInWindow(Node node)
    {
        return node.IsInsideTree() && MirrorScreenPatches.IsMirror(node.GetViewport());
    }

    [HarmonyPrefix]
    public static bool BeforeBannerVisibility(NAncientEventLayout __instance)
    {
        if (!IsInWindow(__instance))
        {
            return true;
        }
        __instance.ShowNameBanner();
        return false;
    }
}

/// <summary>
/// The latest button to ask for a key or controller button gets it, so a copied Skip or Confirm in a mini window would
/// take it from ours. v0.115 has a second method by this name behind the first.
/// </summary>
[HarmonyPatch]
public static class WindowHotkeyPatches
{
    [HarmonyTargetMethods]
    public static IEnumerable<MethodBase> Targets()
    {
        return AccessTools.GetDeclaredMethods(typeof(NButton)).Where(m => m.Name == "RegisterHotkeys");
    }

    [HarmonyPrefix]
    public static bool BeforeRegister(NButton __instance)
    {
        return !WindowMirrorPatches.IsInWindow(__instance);
    }
}
