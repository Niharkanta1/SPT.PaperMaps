using Xunit;

namespace PaperMaps.Tests;

public sealed class PersonTests
{
    [Theory]
    [InlineData("pmcBEAR", true, false, "Ivan", PersonKind.Enemy)]
    [InlineData("exUsec", true, false, "Rogue", PersonKind.Elite)]
    [InlineData("pmcBot", true, false, "Raider", PersonKind.Elite)]
    [InlineData("sectantWarrior", true, false, "Cultist", PersonKind.Elite)]
    [InlineData("blackDivision", true, false, "Black", PersonKind.Elite)]
    [InlineData("followerBully", true, false, "Guard", PersonKind.Elite)]
    [InlineData("assault", true, false, "Vasya", PersonKind.Scav)]
    [InlineData("marksman", true, false, "Vasya", PersonKind.Scav)]
    [InlineData("bossKilla", true, false, "Killa", PersonKind.Boss)]
    [InlineData("followerBigPipe", true, false, "Big Pipe", PersonKind.Boss)]
    [InlineData("shooterBTR", true, false, "BTR", null)]
    [InlineData("pmcUSEC", true, true, "Helper", PersonKind.Friend)]
    [InlineData(null, false, false, "Friend", PersonKind.Friend)]
    [InlineData(null, false, false, "headless_1", null)]
    [InlineData(null, true, false, null, PersonKind.Enemy)]
    public void Everybody_belongs_to_one_setting(string? role, bool bot, bool group, string? name, PersonKind? kind) =>
        Assert.Equal(kind, PersonKinds.Of(role, bot, group, name));

    [Theory]
    [InlineData("Gosha Shourum", "Shourum")]
    [InlineData("DeadWolf", "DeadWolf")]
    [InlineData(" Yulian  Ben ", "Ben")]
    [InlineData("", "")]
    public void Arrows_have_the_last_name(string name, string last) => Assert.Equal(last, PersonKinds.LastName(name));

    [Theory]
    [InlineData("pmcUSEC", false, 0x4a9cf0)]
    [InlineData("pmcBEAR", false, 0xe5534b)]
    [InlineData("pmcBEAR", true, 0x3fc77f)]
    [InlineData("assault", false, 0xe0b13a)]
    [InlineData("bossKilla", false, 0xb57bee)]
    [InlineData("followerBully", false, 0xb57bee)]
    [InlineData("sectantPriest", false, 0x2fc4c4)]
    [InlineData("sectantWarrior", false, 0x2fc4c4)]
    [InlineData("pmcBot", false, 0xf08fc0)]
    [InlineData("blackDivision", false, 0xf08fc0)]
    [InlineData("shooterBTR", false, 0xcfcfcf)]
    public void Colours_are_those_of_the_replay(string role, bool friend, int colour) =>
        Assert.Equal(colour, PersonKinds.ColourOf(PersonKinds.Of(role, !friend, friend, "A"), role));
}
