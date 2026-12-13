namespace StackAttack.Game.Rules.Tests;

// Placeholder so the rules test project runs from day one. Real rules tests arrive in Stage 1.
public class SmokeTests
{
    [Fact]
    public void Rules_assembly_loads() =>
        Assert.Equal("Game.Rules", typeof(AssemblyMarker).Assembly.GetName().Name);
}
