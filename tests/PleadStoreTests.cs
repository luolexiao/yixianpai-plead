using System.Collections.Generic;
using Xunit;
using Yx.ModSdk;
using Yx.ModSdk.Testing;
using YxPlead;

/// <summary>持久化测试：只依赖 ctx.Data，不碰游戏类型。</summary>
public class PleadStoreTests
{
    const string Id = "com.lejiu.plead";

    public sealed class CtxHolder : YxMod
    {
        public ModContext Ctx;
        public override void OnLoad(ModContext ctx) { Ctx = ctx; }
    }

    [Fact]
    public void SaveThenLoadRoundTripsPending()
    {
        using (TestHost host = TestHost.Start())
        {
            CtxHolder mod = host.Load<CtxHolder>(Id, "0.6.1");
            Assert.NotNull(mod);

            PleadGate gate = new PleadGate();
            gate.MarkPending("u1", "甲", 10.0);
            PleadStore.Save(mod.Ctx, gate);

            PleadGate restored = new PleadGate();
            string pending = PleadStore.Load(mod.Ctx, restored, 150.0);

            Assert.Equal("u1", pending);
            Assert.Equal("u1", restored.PendingUid);
            Assert.Equal("甲", restored.PendingName);
            Assert.Equal(150.0, restored.PendingSince);
        }
    }

    [Fact]
    public void LoadWithoutPendingReturnsEmpty()
    {
        using (TestHost host = TestHost.Start())
        {
            CtxHolder mod = host.Load<CtxHolder>(Id, "0.6.1");
            PleadGate gate = new PleadGate();
            Assert.Equal("", PleadStore.Load(mod.Ctx, gate, 10.0));
            Assert.Equal("", gate.PendingUid);
            Assert.Equal(-1.0, gate.PendingSince);
        }
    }

    [Fact]
    public void PendingSurvivesRestartThroughManagerData()
    {
        using (TestHost host = TestHost.Start())
        {
            CtxHolder mod = host.Load<CtxHolder>(Id, "0.6.1");
            PleadGate gate = new PleadGate();
            gate.MarkPending("u9", "乙", 0.0);
            PleadStore.Save(mod.Ctx, gate);

            Dictionary<string, object> data = new Dictionary<string, object>
            {
                [PleadStore.PendingUidKey] = "u9",
                [PleadStore.PendingNameKey] = "乙",
            };

            CtxHolder again = host.Reload<CtxHolder>(Id, "0.6.1", data: data);
            Assert.NotNull(again);

            PleadGate restored = new PleadGate();
            Assert.Equal("u9", PleadStore.Load(again.Ctx, restored, 20.0));
            Assert.Equal("乙", restored.PendingName);
            Assert.Equal(PleadAction.AlreadyPending, restored.Press("u9"));
        }
    }

    [Fact]
    public void LegacyLastSentKeysAreRemoved()
    {
        using (TestHost host = TestHost.Start())
        {
            CtxHolder mod = host.Load<CtxHolder>(Id, "0.6.1");
            mod.Ctx.Data.Set("gate.lastSentUid", "old-uid");
            mod.Ctx.Data.Set("gate.lastSentAt", 123.0);

            PleadGate gate = new PleadGate();
            PleadStore.Load(mod.Ctx, gate, 10.0);

            Assert.False(mod.Ctx.Data.Has("gate.lastSentUid"));
            Assert.False(mod.Ctx.Data.Has("gate.lastSentAt"));
        }
    }

    [Fact]
    public void NullArgumentsAreIgnored()
    {
        using (TestHost host = TestHost.Start())
        {
            CtxHolder mod = host.Load<CtxHolder>(Id, "0.6.1");
            PleadStore.Save(null, new PleadGate());
            PleadStore.Save(mod.Ctx, null);
            Assert.Equal("", PleadStore.Load(null, new PleadGate(), 1.0));
            Assert.Equal("", PleadStore.Load(mod.Ctx, null, 1.0));
        }
    }
}
