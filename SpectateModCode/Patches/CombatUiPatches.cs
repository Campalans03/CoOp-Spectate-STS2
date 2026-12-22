using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace SpectateMod.SpectateModCode.Patches;

/// <summary>
/// Ties the mod's lifetime to the combat UI: it only exists while a combat screen does, and it always tears itself
/// down again, including when combat is left through an error path.
/// </summary>
[HarmonyPatch(typeof(NCombatUi))]
public static class CombatUiPatches
{
    [HarmonyPostfix]
    [HarmonyPatch(nameof(NCombatUi.Activate))]
    public static void AfterActivate(NCombatUi __instance, CombatState state)
    {
        try
        {
            SpectateController.AttachToCombat(state);
            SpectateView.Install(__instance, state);
            SpectateBoard.Install(state);
        }
        catch (Exception e)
        {
            MainFile.Logger.Error($"Failed to set up spectating for this combat: {e}");
            Teardown();
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(nameof(NCombatUi.Deactivate))]
    public static void AfterDeactivate()
    {
        Teardown();
    }

    [HarmonyPrefix]
    [HarmonyPatch("_ExitTree")]
    public static void BeforeExitTree(NCombatUi __instance)
    {
        Safe.Run("detach the exiting combat UI", () =>
        {
            if (SpectateView.IsAttachedTo(__instance))
            {
                Teardown(exiting: true);
            }
        });
    }

    /// <summary>
    /// Normally detaching ends an auto-picked spectate while the view is still listening.
    /// On tree exit the controls are gone, so unsubscribe before detaching can change the view.
    /// </summary>
    private static void Teardown(bool exiting = false)
    {
        if (exiting)
        {
            Safe.Run("release the exiting spectate view", () => SpectateView.Uninstall(exiting: true));
        }
        try
        {
            SpectateController.DetachFromCombat();
        }
        catch (Exception e)
        {
            MainFile.Logger.Error($"Failed to detach the spectate controller: {e}");
        }

        if (!exiting)
        {
            Safe.Run("tear down the spectate view", () => SpectateView.Uninstall());
        }

        try
        {
            SpectateBoard.Uninstall();
        }
        catch (Exception e)
        {
            MainFile.Logger.Error($"Failed to tear down the spectated board: {e}");
        }
    }
}
