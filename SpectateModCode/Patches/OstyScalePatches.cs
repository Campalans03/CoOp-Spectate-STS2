using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace SpectateMod.SpectateModCode.Patches;

/// <summary>
/// Kept apart from <see cref="BoardPatches" /> so a game update that renames or removes the method only costs this
/// feature, not every board patch. The method is OstyScaleToSize in the public game and ScaleAndPositionOsty in the
/// beta, so it is looked up by either name.
/// </summary>
[HarmonyPatch]
public static class OstyScalePatches
{
    private static readonly string[] Names = { "OstyScaleToSize", "ScaleAndPositionOsty" };

    private static MethodInfo? _target;

    /// <summary>Skips the patch quietly when the game has neither method.</summary>
    public static bool Prepare()
    {
        foreach (string name in Names)
        {
            _target = AccessTools.Method(typeof(NCreature), name);
            if (_target != null)
            {
                return true;
            }
        }
        MainFile.Logger.Warn("NCreature's Osty scaling method not found; Osty keeps the game's placement while spectating.");
        return false;
    }

    public static MethodBase TargetMethod() => _target!;

    /// <summary>
    /// A growing or shrinking Osty walks to stay in front of its owner only when the owner is local. Let it do that for
    /// whoever stands in our spot, and not for ours while we are at the back.
    /// </summary>
    [HarmonyPrefix]
    public static bool BeforeOstyScale(NCreature __instance, float ostyHealth, double duration)
    {
        if (_inOstyScale || !SpectateBoard.IsLayoutSwapped)
        {
            return true;
        }
        _inOstyScale = true;
        try
        {
            SpectateBoard.AsLayoutOwner(() => _target!.Invoke(__instance, new object[] { ostyHealth, duration }));
        }
        finally
        {
            _inOstyScale = false;
        }
        return false;
    }

    /// <summary>Set while the prefix above re-enters the method, so the second pass runs the game's code.</summary>
    private static bool _inOstyScale;
}
