using Xunit;
using YxPlead;

public class PleadRulesTests
{
    [Fact]
    public void Normalize_RejectsEmptyAndBlank()
    {
        string text;
        string error;
        Assert.False(PleadText.TryNormalize(null, out text, out error));
        Assert.False(PleadText.TryNormalize("   ", out text, out error));
        Assert.False(PleadText.TryNormalize("\n\t \r\n", out text, out error));
        Assert.Contains("空", error);
    }

    [Fact]
    public void Normalize_TrimsAndCollapsesWhitespace()
    {
        string text;
        string error;
        Assert.True(PleadText.TryNormalize("  大佬   饶命 \n 这把让让我  ", out text, out error));
        Assert.Equal("大佬 饶命 这把让让我", text);
        Assert.Equal("", error);
    }

    [Fact]
    public void Normalize_DropsOtherControlChars()
    {
        string text;
        string error;
        Assert.True(PleadText.TryNormalize("饶命" + (char)7 + "了", out text, out error));
        Assert.Equal("饶命了", text);
    }

    [Fact]
    public void Normalize_RejectsTooLong()
    {
        string text;
        string error;
        Assert.False(PleadText.TryNormalize(new string('好', PleadText.MaxLength + 1), out text, out error));
        Assert.Contains("太长", error);

        Assert.True(PleadText.TryNormalize(new string('好', PleadText.MaxLength), out text, out error));
        Assert.Equal(PleadText.MaxLength, text.Length);
    }

    [Fact]
    public void GameMessagesMatchConfiguredCopy()
    {
        Assert.Equal("快捷慈念曲", PleadMessages.ModName);
        Assert.Equal("快捷慈念曲：", PleadMessages.LogPrefix);
        Assert.Equal("发送成功", PleadMessages.SendSuccess);
        Assert.Equal("人机玩家无法求饶", PleadMessages.AiOpponent);
        Assert.Equal("你的好友已满", PleadMessages.FriendListFull);
        Assert.Equal("已发送好友申请", PleadMessages.FriendRequestSent);
    }

    [Fact]
    public void Gate_NoTargetWhenUidMissing()
    {
        PleadGate gate = new PleadGate();
        Assert.Equal(PleadAction.NoTarget, gate.Press(""));
        Assert.Equal(PleadAction.NoTarget, gate.Press(null));
    }

    [Fact]
    public void Gate_PendingBlocksRepeatUntilCleared()
    {
        PleadGate gate = new PleadGate();
        gate.MarkPending("u1", "甲", 10.0);
        Assert.Equal(PleadAction.AlreadyPending, gate.Press("u1"));
        gate.ClearPending();
        Assert.Equal(PleadAction.SendNow, gate.Press("u1"));
    }

    [Fact]
    public void Poll_DoesNothingWithoutPending()
    {
        PleadGate gate = new PleadGate();
        string uid;
        string reason;
        Assert.False(gate.PollPending(true, 100.0, 1000.0, out uid, out reason));
        Assert.Equal("", uid);
        Assert.Equal("", reason);
    }

    [Fact]
    public void Poll_WaitsThenFiresOnceFriendAccepted()
    {
        PleadGate gate = new PleadGate();
        gate.MarkPending("u1", "甲", 10.0);

        string uid;
        string reason;
        Assert.False(gate.PollPending(false, 130.0, 1000.0, out uid, out reason));
        Assert.Equal("u1", gate.PendingUid);

        Assert.True(gate.PollPending(true, 250.0, 1000.0, out uid, out reason));
        Assert.Equal("u1", uid);
        Assert.Equal("", gate.PendingUid);
        Assert.Equal(-1.0, gate.PendingSince);

        Assert.False(gate.PollPending(true, 370.0, 1000.0, out uid, out reason));
    }

    [Fact]
    public void Poll_GivesUpAfterTimeout()
    {
        PleadGate gate = new PleadGate();
        gate.MarkPending("u1", "甲", 10.0);

        string uid;
        string reason;
        Assert.False(gate.PollPending(false, 2000.0, 1000.0, out uid, out reason));
        Assert.Contains("不等了", reason);
        Assert.Equal("", gate.PendingUid);
    }

    [Fact]
    public void Poll_ZeroTimeoutWaitsForever()
    {
        PleadGate gate = new PleadGate();
        gate.MarkPending("u1", "甲", 10.0);

        string uid;
        string reason;
        Assert.False(gate.PollPending(false, 99999999.0, 0.0, out uid, out reason));
        Assert.Equal("u1", gate.PendingUid);
        Assert.Equal("", reason);
    }

    [Fact]
    public void Poll_IgnoresCanChatRightAfterMarkPending()
    {
        PleadGate gate = new PleadGate();
        gate.MarkPending("u1", "甲", 10.0);
        string uid;
        string reason;
        Assert.False(gate.PollPending(false, 10.0, 1000.0, out uid, out reason));
        Assert.Equal("", reason);
    }

    [Fact]
    public void Restore_KeepsPendingAndRestartsTimeout()
    {
        PleadGate gate = new PleadGate();
        gate.Restore("u1", "甲", 500.0);

        Assert.Equal("u1", gate.PendingUid);
        Assert.Equal("甲", gate.PendingName);
        Assert.Equal(500.0, gate.PendingSince);

        string uid;
        string reason;
        Assert.False(gate.PollPending(false, 600.0, 1000.0, out uid, out reason));
        Assert.Equal("", reason);
        Assert.Equal("u1", gate.PendingUid);
        Assert.Equal(PleadAction.AlreadyPending, gate.Press("u1"));
    }

    [Fact]
    public void Restore_WithoutPendingLeavesNoTimeout()
    {
        PleadGate gate = new PleadGate();
        gate.Restore("", "", 0.0);
        Assert.Equal("", gate.PendingUid);
        Assert.Equal(-1.0, gate.PendingSince);

        string uid;
        string reason;
        Assert.False(gate.PollPending(true, 999999.0, 1000.0, out uid, out reason));
        Assert.Equal("", uid);
    }

    [Fact]
    public void Restore_NullInputsAreTreatedAsEmpty()
    {
        PleadGate gate = new PleadGate();
        gate.Restore(null, null, 10.0);
        Assert.Equal("", gate.PendingUid);
        Assert.Equal("", gate.PendingName);
        Assert.Equal(-1.0, gate.PendingSince);
        Assert.Equal(PleadAction.NoTarget, gate.Press(""));
        Assert.Equal(PleadAction.SendNow, gate.Press("u1"));
    }
}
