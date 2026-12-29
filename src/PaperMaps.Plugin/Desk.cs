using UnityEngine;

namespace PaperMaps;

internal enum Tool
{
    Move,
    Line,
    Cross,
    Danger,
    Loot,
    Meet,
    Watch,
    Erase,
}

internal enum Press
{
    Tool,
    Colour,
    Keep,
    Undo,
    Centre,
    Closer,
    Farther,
}

/// <param name="Value">The tool or the colour that it chooses.</param>
internal sealed record DeskButton(Press Press, int Value, string Text, float Width, float X = 0);

/// <summary>What you hold in your hand while the map fills the screen, and the row of buttons below the map.</summary>
internal sealed class Desk
{
    public const float Height = 40;
    private const float Gap = 6;

    /// <summary>Red, blue, black and green ink.</summary>
    public static readonly Color[] Inks = [new(.72f, .1f, .08f, 1), new(.1f, .25f, .62f, 1), new(.12f, .1f, .09f, 1), new(.1f, .42f, .18f, 1)];

    public Desk()
    {
        DeskButton[] all =
        [
            new(Press.Tool, (int)Tool.Move, "Move", 70), new(Press.Tool, (int)Tool.Line, "Draw", 70), new(Press.Tool, (int)Tool.Cross, "", 44), new(Press.Tool, (int)Tool.Danger, "", 44),
            new(Press.Tool, (int)Tool.Loot, "", 44), new(Press.Tool, (int)Tool.Meet, "", 44), new(Press.Tool, (int)Tool.Watch, "", 44), new(Press.Tool, (int)Tool.Erase, "Erase", 72), new(Press.Undo, 0, "Undo", 70),
            new(Press.Colour, 0, "", 34), new(Press.Colour, 1, "", 34), new(Press.Colour, 2, "", 34), new(Press.Colour, 3, "", 34),
            new(Press.Keep, 0, "", 132), new(Press.Centre, 0, "Find me", 88), new(Press.Farther, 0, "-", 40), new(Press.Closer, 0, "+", 40),
        ];
        float left = -(all.Sum(button => button.Width) + Gap * (all.Length - 1)) / 2;
        Buttons = [.. all.Select(button =>
        {
            DeskButton placed = button with { X = left + button.Width / 2 };
            left += button.Width + Gap;
            return placed;
        })];
    }

    public IReadOnlyList<DeskButton> Buttons { get; }

    public Tool Tool { get; set; } = Tool.Move;

    public int Colour { get; set; }

    public bool Keep { get; set; }

    public bool IsOn(DeskButton button) => button.Press switch
    {
        Press.Tool => button.Value == (int)Tool,
        Press.Colour => button.Value == Colour,
        Press.Keep => Keep,
        _ => false,
    };

    public static IconKind? IconOf(DeskButton button) => button.Press == Press.Tool && button.Text.Length == 0 ? Enum.Parse<IconKind>(((Tool)button.Value).ToString()) : null;

    public static MarkKind KindOf(Tool tool) => Enum.Parse<MarkKind>(tool.ToString());
}
