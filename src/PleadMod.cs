using Yx.ModSdk;

namespace YxPlead
{
    /// <summary>
    /// 入口：按热键给当前对局对手发一句求饶短语。
    /// </summary>
    public sealed class PleadMod : YxMod
    {
        ConfigEntry<string> _text;

#if YX_GAME
        Game.ChatDispatcher _dispatcher;
#endif

        public override void OnLoad(ModContext ctx)
        {
            _text = ctx.Config.Bind("general", "text", "111", "按热键发给当前对局对手的短语（最多 40 字）");

            if (!ctx.Input.RegisterHotkey("plead", "F10", Press))
            {
                ctx.Log.Warn(PleadMessages.LogPrefix + "热键 F10 已被占用，到管理器里给 plead 换一个键");
            }

#if YX_GAME
            _dispatcher = new Game.ChatDispatcher(ctx, _text);
            _dispatcher.Install();
#endif

            ctx.Log.Info(PleadMessages.ModName + " mod 已加载，SDK " + ctx.Versions.Sdk + "，游戏 " + ctx.Versions.Game);
        }

        public override void OnUpdate()
        {
#if YX_GAME
            if (_dispatcher != null)
            {
                _dispatcher.Tick();
            }
#endif
        }

        public override void OnDisable()
        {
#if YX_GAME
            _dispatcher = null;
#endif
        }

        void Press()
        {
#if YX_GAME
            if (_dispatcher == null)
            {
                Context.Log.Warn(PleadMessages.LogPrefix + "游戏侧没建起来，热键忽略");
                return;
            }
            _dispatcher.Press();
#else
            Context.Log.Warn(PleadMessages.LogPrefix + "这是纯 Core 构建，没有游戏绑定，热键不做事");
#endif
        }
    }
}
