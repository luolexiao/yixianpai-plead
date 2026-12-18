# 快捷慈念曲（com.lejiu.plead）

按热键给当前对局对手发一句求饶短语。

## 行为

- 好友：走游戏自己的好友聊天界面，填短语并点发送。
- 非好友：没有“给非好友私聊”的频道，所以先通过游戏界面发好友申请；
  发完后每 1 秒检查一次好友关系（第一次检查也在 1 秒后），对方通过就自动补发短语。
- 等待对方通过好友申请的硬编码超时是 3600 秒（旧版配置项已删除）。
- 对手是 AI 时提示 `人机玩家无法求饶`；没有对手、短语为空或超过 40 字时静默跳过。
- 游戏内提示只保留四条：`发送成功`、`人机玩家无法求饶`、`你的好友已满`、`已发送好友申请`；其余提示已删除，只保留静默判断和日志。
- 不记录“这个对手已经发过”：按一次发一次；被游戏拒绝后再按也会重新尝试。
- 只改本地操作，不直接发包，也不改战斗数据；发送和加好友都点游戏自己的 UI 入口。

## 配置

现在只保留两项，旧版的附加配置键会被管理器忽略：

| 键 | 默认 | 说明 |
|---|---|---|
| `general.text` | `111` | 短语，最多 40 字 |
| `hotkeys.plead` | `F10` | 主热键；你配置里改过的 `9` 继续生效 |

写死的内部值：

- 点发送前等待 1 秒（等好友用户信息异步同步回来）
- 好友申请检查间隔 1 秒
- 等待好友通过的超时 3600 秒
- 不额外调 `ChatPanel.ShowContent` 打开聊天窗口

## 0.6.1

- 默认主热键从 `F9` 改为 `F10`，避开「换牌概率推演」的默认键
- 补上仓库源码与独立构建配置（与官方 SDK 仓库同级即可编译）

## 0.6.0 代码检查后的调整

- 日志前缀从 `求饶：` 统一改为 `快捷慈念曲：`
- 四条游戏内提示集中到 `PleadMessages` 常量，避免多处副本改漏
- 自己 uid 优先从 `GameClientUtil.uid` 取，减少读 GameStatus 字段抖动
- 好友数据改用当前版本常用的 `FriendManager.data`
- GameStatus 解析抖动日志最多记 3 次，避免管理器日志刷屏
- 好友申请等待状态的写入合并成一个方法

## 0.4.0 相对 0.3.0 的改动

- 游戏内 Toast 精简为四条：`发送成功`、`人机玩家无法求饶`、`你的好友已满`、`已发送好友申请`
- 原“已发好友申请 / 申请已经发过了”两条提示统一成 `已发送好友申请`
- 其余 Toast 文案和对应提示删除；管理器运行日志仍保留，不属于游戏内提示

## 0.3.0 相对 0.2.0 的改动

- 删除配置：`general.dryRun`、`general.openPanel`、`general.sendDelay`、
  `general.allowResend`、`general.pendingTimeoutSeconds`
- 删除第二个热键 `hotkeys.pleadForce`（强制发送）
- 删除“只写日志不发送”的 dryRun 模式和“这个对手已经发过”的拦截
- 发送等待固定 1 秒，好友申请检查间隔固定 1 秒
- 普通运行日志继续写到管理器日志页，方便排查

## 目录

- `src/PleadMod.cs` —— 入口、配置、热键
- `src/PleadRules.cs` —— 纯逻辑：短语规范化、等待好友通过/超时
- `src/PleadStore.cs` —— 只持久化等待好友通过的状态
- `src/Game/ChatDispatcher.cs` —— `#if YX_GAME` 游戏侧：解析 GameStatus、找对手、走游戏 UI 发送/发好友申请
- `PLAYER_TEXT.md` —— 游戏内可见文案清单
- `tests/` —— net8 TestHost 测试

## 编 / 测 / 校验

本仓库是完整源码；构建时把官方 SDK 仓库放在同级目录（默认 `..\yixianpai-mod-sdk`，
也可以用 `YX_SDK_DIR` / `YX_REFS` 指定），并按 SDK README 生成一次 `refs\`：

```bash
dotnet build Plead.csproj -c Release
dotnet test  tests\Plead.Tests.csproj
..\yixianpai-mod-sdk\tools\yx-patch.exe check plugins\Plead.dll
..\yixianpai-mod-sdk\tools\yx-patch.exe pack .
```
