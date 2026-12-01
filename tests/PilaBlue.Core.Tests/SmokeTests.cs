namespace PilaBlue.Core.Tests;

public class SmokeTests
{
    [Fact]
    public void CoreAssembly_Loads()
        => Assert.NotNull(typeof(PilaBlue.Core.AppPaths).Assembly);
}
