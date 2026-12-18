#if YX_GAME
using System;
using System.Globalization;
using Proto;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Yx.ModSdk;
using Yx.ModSdk.Unity;

namespace YxPlead.Game
{
    /// <summary>
    /// 游戏侧：把短语发给当前对局对手。
    ///
    /// 没有“给非好友私聊”的频道，所以不是好友时只能先发好友申请，等对方通过后再补发。
    /// 发送和加好友都走游戏自己的 UI 入口（聊天输入框的发送按钮、FriendPanel.AddFriend），
    /// 不直接调用网络接口，也不改战斗数据。
    /// </summary>
    internal sealed class ChatDispatcher
    {
        const double PollIntervalSeconds = 1.0;
        const float SendDelaySeconds = 1.0f;
        const double PendingTimeoutSeconds = 3600.0;

        readonly ModContext _ctx;
        readonly ConfigEntry<string> _text;
        readonly PleadGate _gate = new PleadGate();

        string _selfUid = "";
        string _opponentUid = "";
        string _opponentName = "";
        string _lastLoggedOpponentUid = "";
        bool _opponentIsAI;
        bool _sending;
        double _nextPollAt;
        int _warned;
        int _parseWarned;
        string _lastParseWarning = "";

        public ChatDispatcher(ModContext ctx, ConfigEntry<string> text)
        {
            _ctx = ctx;
            _text = text;
        }

        public void Install()
        {
            _ctx.Events.OnNetIn<Proto.GameStatus>(OnStatus);
            LoadGate();
        }

        void LoadGate()
        {
            try
            {
                string pendingUid = PleadStore.Load(_ctx, _gate, Now());
                if (!string.IsNullOrEmpty(pendingUid))
                {
                    Log("恢复上次没等到通过的好友申请：" + Show(_gate.PendingName) + "（uid=" + pendingUid + "），继续等");
                    _nextPollAt = Now() + PollIntervalSeconds;
                }
            }
            catch (Exception e)
            {
                Warn("读持久化状态失败", e);
            }
        }

        void SaveGate()
        {
            try
            {
                PleadStore.Save(_ctx, _gate);
            }
            catch (Exception e)
            {
                Warn("写持久化状态失败", e);
            }
        }

        void BeginPendingFriendRequest(string uid)
        {
            _gate.MarkPending(uid, _opponentName, Now());
            _nextPollAt = Now() + PollIntervalSeconds;
            SaveGate();
        }

        static double Now()
        {
            return (double)UnityEngine.Time.realtimeSinceStartup;
        }

        public void Tick()
        {
            if (_sending || string.IsNullOrEmpty(_gate.PendingUid))
            {
                return;
            }

            double now = Now();
            if (now < _nextPollAt)
            {
                return;
            }
            _nextPollAt = now + PollIntervalSeconds;

            bool isFriend;
            if (!TryIsFriend(_gate.PendingUid, out isFriend))
            {
                return;
            }

            string uid;
            string reason;
            if (_gate.PollPending(isFriend, now, PendingTimeoutSeconds, out uid, out reason))
            {
                Log("对方（uid=" + Show(uid) + "）已经通过好友申请，补发");
                _opponentUid = uid;
                SaveGate();
                string phrase;
                string error;
                if (PleadText.TryNormalize(CurrentText(), out phrase, out error))
                {
                    SendNow(phrase);
                }
                else
                {
                    Warn("补发时短语不可用：" + error);
                }
                return;
            }
            if (reason.Length > 0)
            {
                Warn(reason);
                SaveGate();
            }
        }

        public void Press()
        {
            PressCore();
        }

        void PressCore()
        {
            Log("按下热键");
            if (_sending)
            {
                return;
            }

            string phrase;
            string error;
            if (!PleadText.TryNormalize(CurrentText(), out phrase, out error))
            {
                Warn("短语不可用：" + error);
                return;
            }

            PleadAction action = _gate.Press(_opponentUid);
            if (action == PleadAction.NoTarget)
            {
                return;
            }
            if (action == PleadAction.AlreadyPending)
            {
                return;
            }
            Log("对手 uid=" + Show(_opponentUid) + "，昵称=" + Show(_opponentName)
                + "，是 AI=" + Yes(_opponentIsAI));

            if (_opponentIsAI)
            {
                Log("对手是 AI，什么都不做");
                Toast(PleadMessages.AiOpponent);
                return;
            }

            bool friend;
            if (!TryIsFriend(_opponentUid, out friend))
            {
                Warn("读好友数据失败，这次什么都不做");
                return;
            }
            Log("IsFriend(uid=" + Show(_opponentUid) + ") = " + Yes(friend));

            if (friend)
            {
                SendNow(phrase);
            }
            else
            {
                RequestFriend();
            }
        }

        /// <summary>
        /// 解析 GameStatus。自己遍历 battlePlayerDatas 找 nextOpponent，不依赖 GameStatusExtension，
        /// 少一个游戏静态类的 JIT 面；每个字段单独兜异常。
        /// </summary>
        void OnStatus(Proto.GameStatus status)
        {
            if (status == null)
            {
                return;
            }

            string error = "";
            string selfUid = "";

            // 优先用大厅已经保存的自己的 uid，避开频繁读 GameStatus.playerPrivateData 的抖动；
            // 取不到时再回退到协议字段。
            try
            {
                selfUid = GameClientUtil.uid == null ? "" : GameClientUtil.uid;
            }
            catch (Exception e)
            {
                error += " GameClientUtil.uid(" + Short(e) + ")";
            }

            if (string.IsNullOrEmpty(selfUid))
            {
                try
                {
                    if (status.playerPrivateData != null)
                    {
                        selfUid = status.playerPrivateData.uid;
                    }
                }
                catch (Exception e)
                {
                    error += " playerPrivateData(" + Short(e) + ")";
                }
            }

            if (string.IsNullOrEmpty(selfUid))
            {
                try
                {
                    if (status.playerPrivateDatas != null && status.playerPrivateDatas.Count == 1
                        && status.playerPrivateDatas[0] != null)
                    {
                        selfUid = status.playerPrivateDatas[0].uid;
                    }
                }
                catch (Exception e)
                {
                    error += " playerPrivateDatas(" + Short(e) + ")";
                }
            }
            if (!string.IsNullOrEmpty(selfUid))
            {
                _selfUid = selfUid;
            }
            if (string.IsNullOrEmpty(_selfUid))
            {
                ReportParseWarning(error.Length > 0 ? error : "拿不到自己 uid");
                return;
            }

            string next = null;
            try
            {
                if (status.battlePlayerDatas != null)
                {
                    for (int i = 0; i < status.battlePlayerDatas.Count; i++)
                    {
                        Proto.BattlePlayerData player = status.battlePlayerDatas[i];
                        if (player == null || player.uid != _selfUid)
                        {
                            continue;
                        }
                        next = player.nextOpponent;
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                ReportParseWarning("battlePlayerDatas 找自己(" + Short(e) + ")" + error);
                return;
            }

            if (next == null)
            {
                ReportParseWarning("battlePlayerDatas 里没找到自己" + error);
                return;
            }
            if (error.Length > 0)
            {
                ReportParseWarning(error);
            }
            else
            {
                _lastParseWarning = "";
            }

            if (string.IsNullOrEmpty(next))
            {
                _opponentUid = "";
                _opponentName = "";
                _opponentIsAI = false;
                return;
            }

            _opponentUid = next;
            _opponentName = "";
            _opponentIsAI = false;
            try
            {
                for (int i = 0; i < status.battlePlayerDatas.Count; i++)
                {
                    Proto.BattlePlayerData player = status.battlePlayerDatas[i];
                    if (player == null || player.uid != next)
                    {
                        continue;
                    }
                    _opponentName = player.username == null ? "" : player.username;
                    _opponentIsAI = player.isAI;
                    break;
                }
            }
            catch (Exception e)
            {
                ReportParseWarning("找对手记录(" + Short(e) + ")");
            }

            if (!string.Equals(_lastLoggedOpponentUid, _opponentUid, StringComparison.Ordinal))
            {
                _lastLoggedOpponentUid = _opponentUid;
                Log("当前对手：昵称=" + Show(_opponentName) + "，uid=" + Show(_opponentUid)
                    + "，是 AI=" + Yes(_opponentIsAI));
            }
        }

        void ReportParseWarning(string detail)
        {
            if (detail.Length == 0 || detail == _lastParseWarning || _parseWarned >= 3)
            {
                return;
            }
            _parseWarned++;
            _lastParseWarning = detail;
            _ctx.Log.Warn(PleadMessages.LogPrefix + "GameStatus 里有字段没读到（沿用上次缓存的值）：" + detail);
        }

        bool TryIsFriend(string uid, out bool isFriend)
        {
            isFriend = false;
            if (string.IsNullOrEmpty(uid))
            {
                return true;
            }
            try
            {
                Proto.FriendData data = FriendManager.data;
                if (data == null || data.friendMap == null)
                {
                    return false;
                }
                isFriend = ProtoClassExtension.IsFriend(data, uid);
                return true;
            }
            catch (Exception e)
            {
                Warn("判好友失败", e);
                return false;
            }
        }

        void SendNow(string phrase)
        {
            if (_sending)
            {
                Log("上一条还在发送流程，这次跳过");
                return;
            }

            string uid = _opponentUid;
            if (string.IsNullOrEmpty(uid))
            {
                return;
            }

            _sending = true;
            bool scheduled = false;
            try
            {
                ChatPanel chat = FindChatPanel();
                if (chat == null)
                {
                    Warn("找不到聊天面板");
                    return;
                }

                ChatContentBase content;
                try
                {
                    content = chat.GetChatContnent(ChatChannel.Friend);
                }
                catch (Exception e)
                {
                    Warn("GetChatContnent(Friend) 抛异常", e);
                    content = null;
                }
                if (content == null)
                {
                    return;
                }

                ChatFriend friend = content as ChatFriend;
                if (friend == null)
                {
                    Warn("Friend 频道内容不是 ChatFriend");
                    return;
                }

                friend.lastChatUid = uid;

                bool visible = false;
                try
                {
                    visible = friend.visible;
                }
                catch (Exception e)
                {
                    Warn("读 visible 失败", e);
                }
                if (visible)
                {
                    friend.Hide();
                }
                friend.Show();

                string phraseForSend = phrase;
                Log("已 Show 好友频道（原可见=" + Yes(visible) + "），等 1 秒后发送");
                _ctx.MainThread.Delay(SendDelaySeconds, () => Deliver(friend, uid, phraseForSend));
                scheduled = true;
            }
            catch (Exception e)
            {
                Warn("发送流程抛异常", e);
            }
            finally
            {
                if (!scheduled)
                {
                    _sending = false;
                }
            }
        }

        void Deliver(ChatFriend friend, string uid, string phrase)
        {
            try
            {
                TMP_InputField input = FindInput(friend);
                Button send = FindSendButton(friend);
                if (input == null)
                {
                    Warn("找不到 ChatInput，放弃发送");
                    return;
                }
                if (send == null)
                {
                    Warn("找不到 SendButton，放弃发送");
                    return;
                }

                friend.FillInput(phrase);
                string actual = input.text == null ? "" : input.text;
                if (actual != phrase)
                {
                    Warn("输入框回读不一致，放弃点击。期望「" + phrase + "」实际「" + Show(actual) + "」");
                    return;
                }

                send.onClick.Invoke();
                Log("已点发送按钮（uid=" + Show(uid) + "）");
                Toast(PleadMessages.SendSuccess);
            }
            catch (Exception e)
            {
                Warn("发送（延时到点）抛异常", e);
            }
            finally
            {
                _sending = false;
            }
        }

        void RequestFriend()
        {
            string uid = _opponentUid;
            bool requestAlreadySent = false;

            try
            {
                Proto.FriendData data = FriendManager.data;
                if (data == null || data.friendMap == null)
                {
                    Warn("好友数据还没下发，稍后再按");
                    return;
                }

                int count = data.friendMap.Count;
                int max = FriendManager.friendMaxCount;
                if (max > 0 && count >= max)
                {
                    Warn("好友数量已达上限");
                    Toast(PleadMessages.FriendListFull);
                    return;
                }

                requestAlreadySent = SettingsManager.HasSendAddFriendRequestInBattle(uid);
            }
            catch (Exception e)
            {
                Warn("发申请前的检查失败", e);
                return;
            }

            if (requestAlreadySent)
            {
                Log("游戏记着本局已给这个对手发过申请；挂上等待，等他通过后补发");
                BeginPendingFriendRequest(uid);
                Toast(PleadMessages.FriendRequestSent);
                return;
            }

            try
            {
                SettingsManager.AddFriendRequestInBattle(uid);
                if (string.IsNullOrEmpty(_opponentName))
                {
                    FriendPanel.AddFriend("", uid);
                }
                else
                {
                    FriendPanel.AddFriend(_opponentName);
                }
                BeginPendingFriendRequest(uid);
                Log("已发好友申请给 " + Show(_opponentName) + "（uid=" + Show(uid) + "），等他通过后补发");
                Toast(PleadMessages.FriendRequestSent);
            }
            catch (Exception e)
            {
                Warn("发好友申请失败", e);
            }
        }

        ChatPanel FindChatPanel()
        {
            try
            {
                FriendPanel friendPanel = ILRPanelBase.FindILRPanel<FriendPanel>();
                if (friendPanel == null)
                {
                    return null;
                }
                return friendPanel.FindILRSubPanel<ChatPanel>();
            }
            catch (Exception e)
            {
                Warn("找 ChatPanel 失败", e);
                return null;
            }
        }

        TMP_InputField FindInput(ChatContentBase content)
        {
            try
            {
                return content.FindComponent<TMP_InputField>("ChatInput", true);
            }
            catch (Exception e)
            {
                Warn("找 ChatInput 失败", e);
                return null;
            }
        }

        Button FindSendButton(ChatContentBase content)
        {
            try
            {
                return content.FindComponent<Button>("SendButton", true);
            }
            catch (Exception e)
            {
                Warn("找 SendButton 失败", e);
                return null;
            }
        }

        string CurrentText()
        {
            return _text == null ? null : _text.Value;
        }

        void Log(string message)
        {
            _ctx.Log.Info(PleadMessages.LogPrefix + message);
        }

        void Warn(string message)
        {
            _ctx.Log.Warn(PleadMessages.LogPrefix + message);
        }

        void Warn(string what, Exception e)
        {
            if (_warned >= 8)
            {
                return;
            }
            _warned++;
            _ctx.Log.Warn(PleadMessages.LogPrefix + what + "（第 " + F(_warned) + " 次）：" + Short(e));
        }

        static string Short(Exception e)
        {
            if (e == null)
            {
                return "null";
            }
            string text = e.GetType().Name + ": " + e.Message;
            if (e.InnerException != null)
            {
                text += " <- " + e.InnerException.GetType().Name + ": " + e.InnerException.Message;
            }
            return text;
        }

        static void Toast(string message)
        {
            try
            {
                Ui.Toast(message);
            }
            catch (Exception)
            {
            }
        }

        static string Yes(bool value)
        {
            return value ? "是" : "否";
        }

        static string Show(string value)
        {
            return string.IsNullOrEmpty(value) ? "<空>" : value;
        }

        static string F(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
#endif
