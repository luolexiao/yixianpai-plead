using System.Globalization;
using System.Text;

namespace YxPlead
{
    /// <summary>按下热键时该做什么。</summary>
    public enum PleadAction
    {
        NoTarget = 0,
        SendNow = 1,
        AlreadyPending = 2
    }

    /// <summary>游戏内提示和日志前缀的唯一来源。</summary>
    public static class PleadMessages
    {
        public const string ModName = "快捷慈念曲";
        public const string LogPrefix = ModName + "：";
        public const string SendSuccess = "发送成功";
        public const string AiOpponent = "人机玩家无法求饶";
        public const string FriendListFull = "你的好友已满";
        public const string FriendRequestSent = "已发送好友申请";
    }

    /// <summary>短语规范化。不碰游戏类型，测试工程能直接编进 net8 里跑。</summary>
    public static class PleadText
    {
        /// <summary>聊天输入框上限。过长不做静默截断，直接拒绝并说明原因。</summary>
        public const int MaxLength = 40;

        public static bool TryNormalize(string raw, out string text, out string error)
        {
            text = "";
            error = "";
            if (raw == null)
            {
                error = "短语是空的";
                return false;
            }

            StringBuilder sb = new StringBuilder(raw.Length);
            bool lastWasSpace = false;
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == '\n' || c == '\r' || c == '\t' || c == ' ')
                {
                    if (!lastWasSpace && sb.Length > 0)
                    {
                        sb.Append(' ');
                        lastWasSpace = true;
                    }
                    continue;
                }
                if (c < ' ')
                {
                    continue;
                }
                sb.Append(c);
                lastWasSpace = false;
            }

            string normalized = sb.ToString().Trim();
            if (normalized.Length == 0)
            {
                error = "短语去掉空白后是空的";
                return false;
            }
            if (normalized.Length > MaxLength)
            {
                error = "短语太长（" + normalized.Length.ToString(CultureInfo.InvariantCulture)
                    + " 字，上限 " + MaxLength.ToString(CultureInfo.InvariantCulture) + " 字）";
                return false;
            }

            text = normalized;
            return true;
        }
    }

    /// <summary>
    /// 发过好友申请后挂着等对方通过再补发。
    /// 等待用真实秒数计时，不依赖帧率；超时上限 0 表示本次会话一直等。
    /// </summary>
    public sealed class PleadGate
    {
        public string PendingUid = "";
        public string PendingName = "";
        /// <summary>发申请时的时间戳（秒）；-1 表示没有挂着。</summary>
        public double PendingSince = -1.0;

        public PleadAction Press(string uid)
        {
            if (string.IsNullOrEmpty(uid))
            {
                return PleadAction.NoTarget;
            }
            if (uid == PendingUid)
            {
                return PleadAction.AlreadyPending;
            }
            return PleadAction.SendNow;
        }

        public void MarkPending(string uid, string name, double nowSeconds)
        {
            PendingUid = uid == null ? "" : uid;
            PendingName = name == null ? "" : name;
            PendingSince = string.IsNullOrEmpty(PendingUid) ? -1.0 : nowSeconds;
        }

        public void ClearPending()
        {
            PendingUid = "";
            PendingName = "";
            PendingSince = -1.0;
        }

        /// <summary>
        /// 从持久化数据恢复挂着的好友申请；等待计时从当前时间重新开始，不会一上线就被判超时。
        /// </summary>
        public void Restore(string pendingUid, string pendingName, double nowSeconds)
        {
            PendingUid = pendingUid == null ? "" : pendingUid;
            PendingName = pendingName == null ? "" : pendingName;
            PendingSince = string.IsNullOrEmpty(PendingUid) ? -1.0 : nowSeconds;
        }

        /// <summary>
        /// 等对方通过好友申请：<paramref name="canChat"/> 变真就算通过了，返回 true 并交出 uid；
        /// 超过 <paramref name="timeoutSeconds"/> 秒（0 = 不限时）还没通过就放弃并写入 reason。
        /// </summary>
        public bool PollPending(bool canChat, double nowSeconds, double timeoutSeconds, out string uid, out string reason)
        {
            uid = "";
            reason = "";
            if (string.IsNullOrEmpty(PendingUid))
            {
                return false;
            }
            if (canChat)
            {
                uid = PendingUid;
                ClearPending();
                return true;
            }
            if (timeoutSeconds > 0.0 && PendingSince >= 0.0 && nowSeconds > PendingSince)
            {
                double elapsed = nowSeconds - PendingSince;
                if (elapsed > timeoutSeconds)
                {
                    int seconds = (int)elapsed;
                    reason = "等了约 " + seconds.ToString(CultureInfo.InvariantCulture)
                        + " 秒对方还没通过好友申请，不等了";
                    ClearPending();
                }
            }
            return false;
        }
    }
}
