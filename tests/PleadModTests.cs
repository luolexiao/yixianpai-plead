using Xunit;
using Yx.ModSdk.Testing;
using Yx.Shared;
using YxPlead;

public class PleadModTests
{
    const string Id = "com.lejiu.plead";

    [Fact]
    public void LoadsAndLogsVersions()
    {
        using (TestHost host = TestHost.Start(gameVersion: "9.9"))
        {
            PleadMod mod = host.Load<PleadMod>(Id, "0.6.1");
            Assert.NotNull(mod);
            Assert.Equal(ModStates.Running, host.Find(Id).State);
            Assert.Contains(host.Logs(Id), l => l.Msg.Contains("快捷慈念曲 mod 已加载") && l.Msg.Contains("游戏 9.9"));
        }
    }

    [Fact]
    public void HotkeysAreRegisteredAndDoNothingInCoreBuild()
    {
        using (TestHost host = TestHost.Start())
        {
            host.Load<PleadMod>(Id, "0.6.1");
            Assert.Equal(0, host.PressHotkey("F9"));
            Assert.Equal(1, host.PressHotkey("F10"));
            Assert.Contains(host.Logs(Id), l => l.Msg.Contains("纯 Core 构建"));
        }
    }

    [Fact]
    public void DisableIsClean()
    {
        using (TestHost host = TestHost.Start())
        {
            host.Load<PleadMod>(Id, "0.6.1");
            host.SoftDisable(Id);
            Assert.Equal(ModStates.Disabled, host.Find(Id).State);
        }
    }
}
