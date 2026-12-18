using Yx.ModSdk;

namespace YxPlead
{
    /// <summary>
    /// 只持久化“正在等对方通过好友申请”这件事，走 <c>ctx.Data</c>。
    /// 不再记录“同一个对手已经发过”，所以按一次发一次。
    /// </summary>
    public static class PleadStore
    {
        public const string PendingUidKey = "gate.pendingUid";
        public const string PendingNameKey = "gate.pendingName";
        const string LegacyLastSentUidKey = "gate.lastSentUid";
        const string LegacyLastSentAtKey = "gate.lastSentAt";

        public static void Save(ModContext ctx, PleadGate gate)
        {
            if (ctx == null || gate == null)
            {
                return;
            }
            ctx.Data.Set(PendingUidKey, gate.PendingUid ?? "");
            ctx.Data.Set(PendingNameKey, gate.PendingName ?? "");
        }

        public static string Load(ModContext ctx, PleadGate gate, double nowSeconds)
        {
            if (ctx == null || gate == null)
            {
                return "";
            }

            string pendingUid = ctx.Data.Get<string>(PendingUidKey, "");
            string pendingName = ctx.Data.Get<string>(PendingNameKey, "");

            // 旧版把“本次进程已发送”也落盘了，会跨进程误拦；顺手清掉。
            RemoveIfPresent(ctx, LegacyLastSentUidKey);
            RemoveIfPresent(ctx, LegacyLastSentAtKey);

            gate.Restore(pendingUid, pendingName, nowSeconds);
            return string.IsNullOrEmpty(pendingUid) ? "" : pendingUid;
        }

        static void RemoveIfPresent(ModContext ctx, string key)
        {
            try
            {
                if (ctx.Data.Has(key))
                {
                    ctx.Data.Remove(key);
                }
            }
            catch (System.Exception)
            {
            }
        }
    }
}
