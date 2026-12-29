using EFT;
using EFT.InputSystem;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace PaperMaps;

/// <summary>While the map fills the screen, the mouse belongs to it: you cannot turn, aim or shoot, but you can still walk.</summary>
internal static class Controls
{
    /// <summary>Everything else waits until the map is small again. The ends of actions always pass, so that nothing goes on for ever.</summary>
    private static readonly HashSet<ECommand> StillWork =
    [
        ECommand.Jump, ECommand.ToggleDuck, ECommand.PressSprinting, ECommand.ToggleSprinting, ECommand.ToggleProne, ECommand.ToggleWalk, ECommand.RestorePose,
        ECommand.ReturnFromLeftStep, ECommand.ReturnFromRightStep, ECommand.BlindShootEnd, ECommand.MumbleEnd, ECommand.ToggleTalk, ECommand.StopTalk, ECommand.ToggleVoip,
        ECommand.Vaulting, ECommand.VaultingEnd, ECommand.ToggleInventory, ECommand.ReleaseTactical, ECommand.FinishHighThrow, ECommand.FinishLowThrow, ECommand.MakeScreenshot,
    ];

    /// <summary>Without its two patches the mouse would also turn you, so then the map leaves it alone.</summary>
    public static bool Ready { get; set; }

    /// <summary>The map has the mouse.</summary>
    public static bool Held { get; set; }

    /// <summary>Escape was pressed while the map had the mouse.</summary>
    public static bool Escaped { get; set; }

    public static void Install(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(EftGamePlayerOwner), nameof(EftGamePlayerOwner.TranslateCommand)), new HarmonyMethod(typeof(Controls), nameof(BeforeCommand)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(GamePlayerOwner), nameof(GamePlayerOwner.TranslateAxes)), new HarmonyMethod(typeof(Controls), nameof(BeforeAxes)));
    }

    public static bool Passes(ECommand command) => StillWork.Contains(command) || command.ToString().StartsWith("End", StringComparison.Ordinal);

    private static bool BeforeCommand(ECommand command, ref InputNode.ETranslateResult __result)
    {
        if (!Held || Passes(command))
        {
            return true;
        }

        Escaped |= command == ECommand.Escape;
        __result = InputNode.ETranslateResult.Block;
        return false;
    }

    private static void BeforeAxes(ref Il2CppStructArray<float> axes)
    {
        if (!Held || axes is null)
        {
            return;
        }

        for (int i = (int)EAxis.TurnX; i <= (int)EAxis.LookY && i < axes.Length; i++)
        {
            axes[i] = 0;
        }
    }
}
