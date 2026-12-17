using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace KeyboardMouse;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public class KeyboardMousePlugin : BasePlugin
{
    public const string PluginGuid = "com.custom.android.kbm";
    public const string PluginName = "Keyboard & Mouse";
    public const string PluginVersion = "1.0.0";

    private Harmony _harmony;

    public override void Load()
    {
        _harmony = new Harmony(PluginGuid);
        _harmony.PatchAll();
        Log.LogInfo($"{PluginName} {PluginVersion} loaded.");
    }

    internal static bool IsTyping()
    {
        if (DestroyableSingleton<HudManager>.InstanceExists)
        {
            var chat = DestroyableSingleton<HudManager>.Instance.Chat;
            if (chat != null && chat.IsOpenOrOpening)
                return true;
        }
        return false;
    }

    internal static bool IsMinigameOpen()
    {
        return Minigame.Instance != null;
    }

    internal static void TryClick(ActionButton btn)
    {
        if (btn != null && btn.isActiveAndEnabled && btn.CanInteract())
            btn.DoClick();
    }
}

[HarmonyPatch(typeof(HudManager), nameof(HudManager.SetTouchType))]
internal static class HudManagerSetTouchTypePatch
{
    private static void Prefix(ref ControlTypes type)
    {
        // Keep VirtualJoystick active under the hood so our movement patch always runs,
        // while hiding its on-screen touch graphics below.
        if (type == ControlTypes.ScreenJoystick)
            type = ControlTypes.VirtualJoystick;
    }
}

[HarmonyPatch(typeof(VirtualJoystick), nameof(VirtualJoystick.UpdateJoystick))]
internal static class VirtualJoystickPatch
{
    private static void Postfix(VirtualJoystick __instance)
    {
        if (__instance == null || __instance.IsRightJoystick)
            return;

        // Hide on-screen touch joystick visuals
        __instance.ToggleVisuals(false);

        if (KeyboardMousePlugin.IsTyping() || KeyboardMousePlugin.IsMinigameOpen())
        {
            __instance.DeltaL = Vector2.zero;
            return;
        }

        float x = 0f;
        float y = 0f;

        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))  x -= 1f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))    y += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))  y -= 1f;

        var dir = new Vector2(x, y);
        if (dir.sqrMagnitude > 1f)
            dir = dir.normalized;

        __instance.DeltaL = dir;
    }
}

[HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
internal static class HudManagerHotkeysPatch
{
    private static void Postfix(HudManager __instance)
    {
        if (__instance == null || PlayerControl.LocalPlayer == null)
            return;

        // Escape: close chat, minigame, or map
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (__instance.Chat != null && __instance.Chat.IsOpenOrOpening)
            {
                __instance.Chat.ForceClosed();
                return;
            }
            if (Minigame.Instance != null)
            {
                Minigame.Instance.Close();
                return;
            }
            if (MapBehaviour.Instance != null && MapBehaviour.Instance.IsOpen)
            {
                MapBehaviour.Instance.Close();
                return;
            }
        }

        // Never hijack keys while typing in Free Chat
        if (KeyboardMousePlugin.IsTyping())
            return;

        // Tab: toggle map
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            if (MapBehaviour.Instance != null && MapBehaviour.Instance.IsOpen)
                MapBehaviour.Instance.Close();
            else if (__instance.MapButton != null && __instance.MapButton.isActiveAndEnabled)
                __instance.MapButton.OnClick.Invoke();
            return;
        }

        // Block gameplay hotkeys while a task/minigame is open
        if (KeyboardMousePlugin.IsMinigameOpen())
            return;

        // T: open chat
        if (Input.GetKeyDown(KeyCode.T) && __instance.Chat != null && __instance.Chat.isActiveAndEnabled)
        {
            __instance.Chat.Toggle();
            return;
        }

        // E or Space: Use (falls back to Pet if Use isn't active)
        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space))
        {
            if (__instance.UseButton != null && __instance.UseButton.isActiveAndEnabled && __instance.UseButton.CanInteract())
                __instance.UseButton.DoClick();
            else
                KeyboardMousePlugin.TryClick(__instance.PetButton);
        }

        // Q: Kill
        if (Input.GetKeyDown(KeyCode.Q))
            KeyboardMousePlugin.TryClick(__instance.KillButton);

        // R: Report
        if (Input.GetKeyDown(KeyCode.R))
            KeyboardMousePlugin.TryClick(__instance.ReportButton);

        // V: Vent
        if (Input.GetKeyDown(KeyCode.V))
            KeyboardMousePlugin.TryClick(__instance.ImpostorVentButton);

        // F: Role Ability
        if (Input.GetKeyDown(KeyCode.F))
            KeyboardMousePlugin.TryClick(__instance.AbilityButton);

        // C: Sabotage
        if (Input.GetKeyDown(KeyCode.C))
            KeyboardMousePlugin.TryClick(__instance.SabotageButton);
    }
}
