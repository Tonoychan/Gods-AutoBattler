using BattleSim;
using Xunit;

namespace BattleSim.Tests;

public class SignatureLevelTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 1)]
    [InlineData(6, 2)]
    [InlineData(10, 2)]   // Common cap
    [InlineData(30, 6)]   // Rare cap
    [InlineData(60, 11)]  // Mythic cap
    [InlineData(99, 11)]
    public void Signature_level_grows_with_hero_level(int heroLevel, int expected) =>
        Assert.Equal(expected, Progression.SignatureLevel(heroLevel));
}
