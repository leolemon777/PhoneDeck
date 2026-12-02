# PhoneDeck 项目交接说明

## 2026-12-01：修复 Mac 后台内存暴涨至 5.8 GB / CPU 97%（launchd 根目录 FSEvents 监听）
- **根因定位**：系统诊断报告 `PhoneDeck.Receiver_2026-12-01-224938_wanglizoudeMacBook-Air.cpu_resource.diag` 经同 UUID（`D212BF45-7F38-3529-AE48-D473D5A72B9E`）`.dSYM` `atos` 符号化确认，96% CPU 样本卡在 `FSEventsClientProcessMessageCallback → FileSystemWatcher.ProcessEvents → PhysicalFilesWatcher.OnRenamed → FileSystemEnumerator → __opendir2`。原因是 `~/Library/LaunchAgents/com.phonedeck.receiver.plist` 未设置 `WorkingDirectory`（launchd 默认从根目录 `/` 启动），而 `WebApplication.CreateBuilder(args)` 默认对 `ContentRootPath`（即 `/`）开启 `appsettings.json` 的 `reloadOnChange=true`，导致递归监控整个文件系统并触发全盘目录枚举与内存暴涨（最高 5.8 GB，随后被 `Killed: 9`）。
- **本机已实机修复并验证（无需重编译、不破坏辅助功能签名）**：
  - 更新 `~/Library/LaunchAgents/com.phonedeck.receiver.plist`，补充 `WorkingDirectory`（`/Users/wanglizou/Applications/言渡接收端.app/Contents/MacOS`）与 `EnvironmentVariables`（`DOTNET_hostBuilder__reloadConfigOnChange=false`、`DOTNET_CONTENTROOT`），通过 `launchctl bootout/bootstrap` 重启接收端。
  - 实机复测（共享音频流 `audio.streaming=true` 运行中）：`vmmap` 物理内存降至 **~22 MB**，`top` CPU **~1.1%**，线程 19，`cwd` 为 App 内 `Contents/MacOS`，`sample` 确认无 `FSEvents` / `FileSystemWatcher` 线程，`/api/health` 报告 `accessibilityTrusted=true`、`audio.available=true`。
- **源码永久防复发加固（代码已通过构建与测试）**：
  - 新增共用 `work/phone-deck/shared/Receiver/ReceiverHostBuilder.cs`（由 `Receiver.Core.props` 引入，macOS 与 Windows `Program.cs` 统一调用）：在 `WebApplication.CreateBuilder` 前强制设置 `DOTNET_hostBuilder__reloadConfigOnChange=false` 与 `ASPNETCORE_hostBuilder__reloadConfigOnChange=false`、显式固定 `ContentRootPath = AppContext.BaseDirectory`，并清零全部 `FileConfigurationSource.ReloadOnChange`。
  - `work/phone-deck/macos/PhoneDeck.Receiver/MacDesktopConfiguration.cs`：`MacAutoStart.Plist` 写入 `WorkingDirectory` 与 `DOTNET_hostBuilder__reloadConfigOnChange=false`，并新增 `MacAutoStart.EnsureSafePlist()` 在启动时静默自愈旧版 plist。
  - 双端回归测试：`MacManagedSettingsTests.cs` 与新增 `windows/PhoneDeck.Server.Tests/ReceiverHostBuilderTests.cs` 断言 `ContentRootPath` 与零 `ReloadOnChange`、`EnsureSafePlist` 自愈逻辑；`AGENTS.md`「不可破坏的行为」已加入长期约束。
  - **自动化验证**：清理 `work/tools` 前已用本机 `.NET 10.0.400` 验证 `PhoneDeck.Receiver.Tests` **51/51 通过**，`PhoneDeck.Server` 与 `PhoneDeck.Server.Tests` 交叉编译 **0 error**，`contracts/tools/validate.py` C1–C7 全部通过（Windows 单元测试仍需在 Windows/CI 运行）。
- **待办**：如需让新编译的二进制也内置上述修复，可在 CI 或带 `.NET 10 SDK` 的环境重新构建部署（注意 Mac 换二进制后需重新在系统设置中授权辅助功能）；Typeless 当前仍报告选中 `MacBook Air麦克风 / Recommended`（未选中 BlackHole），需实机检查。

## 2026-11-09：Mac 接收端名称与图标
- 本轮仅处理当前个人共享麦克风版本的 macOS 显示身份：显示名改为「言渡接收端」，图标由 Android 的 `yandu-app-icon-1024.png` 生成 `.icns`；Bundle ID 和可执行文件名保持兼容。
- 本机安装包保留 `86af070` 的现有可执行程序，更新 plist 和图标并重新 ad-hoc 签名；启动服务正常，健康接口报告 BlackHole 可用且共享流正在运行。电脑身份、客户端凭据、两份证书及 server-settings 修改前后 SHA-256 一致，USB watchdog 仍关闭。原包备份位于用户数据目录 backups 的 `PhoneDeck-Receiver-20261108-235750-pre-yandu.zip`。
- 构建脚本用已有可执行程序模拟 publish 验证了图标生成、资源打包和签名；plist、zsh 语法与签名检查通过。当前环境缺少 .NET SDK，未重新编译或运行单元测试；安装包中的权限错误提示仍是旧文案，下次正常构建才会更新。
- 11 月 9 日补充：系统设置此前缓存了失效条目且文件选择器误指向隐藏旧备份；旧条目移除、备份移出应用目录并刷新 Launch Services 后，本机应用改名为 `~/Applications/言渡接收端.app`，launchd 路径同步更新。重新添加后系统设置已实际显示言渡名称与话筒图标，开关为开；重启后 health 的 `accessibilityTrusted` 与 `input.available` 均为 true。真实输入仍待验证。构建脚本产物名仍为 `PhoneDeck Receiver.app`，手动安装到这台 Mac 更新时应继续使用现有言渡路径，避免产生第二份安装或破坏启动项。
- 待办：Typeless 当前报告使用系统默认麦克风、未确认选中 BlackHole，需实机检查。不要将共享流状态视为识别成功。

## 2026-11-08 手机端精简优化 + 全览仪表盘 UI/UX 重构已装机，电脑端构建通过

- **手机端全览仪表盘与极简 UI/UX 重构（已在真实设备 `SM-G9880` 验证并 `adb install -r` 覆盖安装）**：
  - **三台电脑同屏极简仪表盘**：将对话白首页原先只能看单张、需左右滑动的 `CardPager` 轮播替换为纵向全览仪表盘（`buildComputerStatusCard`），三台配对电脑同屏并列显示。仅当前选中的键盘目标卡片使用 `2dp` 主色边框与浅底色高亮，其余卡片采用无边框扁平卡片；去除重复的 `设为目标` 胶囊，右侧仅保留一个可点击的共享状态胶囊（`🎙 供音中` / `✓ 共享` / `＋ 共享`）；自动清洗主机名前缀/后缀（如 `wanglizoudeMacBook-Air` → `MacBook Air`）并过滤 Windows 系统噪音窗口（如 `dwm`、`explorer`）。
  - **每台电脑实时遥测展示**：扩展 `LanTargetStatus` 与 USB 健康解析（新增 `engineCapturing`、`audioStreaming`、`supports16k`），每张电脑卡片一行紧凑展示在线通道、采样率、Typeless 听写/虚拟声卡状态与有效前台应用窗口。
  - **填满中部空白的 4×3 对称无边框网格**：将用户高频的 8 个常规快捷指令与 4 个核心斜杠指令（`/plan`、`/goal`、`/compact`、`/clear`）合并为完整的 12 格（4 列 × 3 行）对称大按键网格，并使用 `weight=1` 纵向居中铺满屏幕中部区域；常规态隐藏孤立的第 9 格 `＋ 添加指令` 占位框（仅在点 `编辑` 时显示）；`ShortcutKeyView` 在紧凑模式下移除外层描边与副标题内部胶囊框，改为极简无边框圆角块。
  - **顶栏与底部拇指区极简化**：顶栏精简为左侧 `言渡` + 右侧可点刷新的 `● x/y 在线` 胶囊与 `⋯` 菜单；底部移除繁琐的外层大框、冗余说明文案与截断的横向滚动条，改为三等分拇指编辑栏（`/ 指令`、`⌫ 退格`、`↵ 回车`）紧贴全宽 `开启共享麦克风` 主按钮。
- **手机端部署与恢复验证（已在真实设备验证）**：
  - 设备：Samsung `SM-G9880`（`R5CN404KQZR`，新 `UID 10853`），已安装本机编译的精简优化版 `outputs/personal-slim-20261107/Yandu-1.6.0-dev.22-optimized.apk`（装机版 SHA-256：`83baf9958298471055181837acc05bff830fda06d4beafde9b2fb26322401aa7`，清理遗留主题代码后最新产物 SHA-256：`c7d080f883c71ae749b89844052f3cc30b75dde232b55aa9f41f9171eb5d2f93`，证书 SHA-256：`653884d083fef50df1a57d74ca85b1d66904b43e8886bb2cf1f35933224847ef`）。
  - 安装前使用 `Invoke-PairingMigration.ps1 -Mode Export` 与 `-Mode Verify` 导出并核对 3 台配对电脑、3 台共享组成员与默认目标（保存在本机忽略目录 `outputs/personal-slim-20261107/migration-source/`，同时备份旧 APK `installed-phone-before.apk` 及用户配置）。
  - 安装后执行 `Invoke-PairingMigration.ps1 -Mode Import`、`Restore-EmulatorSettings.ps1` 与 `-Mode Verify`：`DeviceCount=3`、`SharedGroupCount=3`、`ActiveComputerPresent=true`、`DeviceVerified=true`；冷启动后核对 `files/shortcut-config.json`（SHA-256 `3bdad9ee94cdc5eeabb29f3fc5cf158874ccb3f4adff13c81c6727f45a621be5`）与 `shared_prefs/PhoneDeckSettings.xml`（SHA-256 `9352412c59ae48b8c1bf9ba706e3eed7971d70e971397d7eaa6b5c6131458c8b`）逐字节一致，已授予 `RECORD_AUDIO` 权限并正常启动进入主界面。
- **电脑接收端与语音链路（Windows + macOS + Shared Audio，代码通过构建与测试，本机 Windows 控制台已热更新）**：
  - **本机后台极简化为唯一单进程（`PhoneDeck.Server.exe`）**：将 `PhoneDeck.Server.csproj` 设为 `WinExe` 无窗口后台进程，`PhoneDeckDataDirectory.Get()` 在未设置环境变量时自动优先识别程序同目录 `data\`，使 `PhoneDeck.Server.exe` 无需 `PhoneDeck.ControlCenter.exe` 包装进程即可独立无黑框常驻运行（开机自启已直接指向 `PhoneDeck.Server.exe`）；关闭纯 Wi-Fi 下的 `usbWatchdog`（同时为 Windows/macOS 的 `UsbWatchdog` 增加无 USB 设备时的 15s 退避），彻底消除了后台 `PhoneDeck.ControlCenter.exe` 与 `adb.exe` 进程。现在整台电脑后台仅运行 **1 个 `PhoneDeck.Server.exe` 进程**，私有内存降至 **`15.6 MB`**（工作集 `58.5 MB`，相比原先 3 进程合计 `~100 MB` 私有内存 / `210 MB` 工作集降低 84%）。
  - **修复“手机显示已连接但电脑无语音输入”（TCP 半开/僵尸流与重连 409 冲突）**：
    - `PhoneAudioService.probeReceivers()` 与 `SharedAudioBroadcaster.reconnectIfReceiverStalled()`：原先 `HttpURLConnection` 写入 Android 内核 `SO_SNDBUF`（256–512 KB）在 Wi-Fi 半开断流后仍能继续无阻塞写入 5–16 秒，导致手机误以为“正在供音”而电脑端实际已断流。现由每 2 秒一次的 `/api/health` 交叉核对电脑端 `audio.streaming`、`audio.hasReceivedPcm` 与 `audio.lastPcmAgeMs`（Mac 端同步补齐这两个字段）；一旦发现流已建立满 1.5 秒而电脑端未收到音频或超过 3 秒无新 PCM，立即中断半开连接并自动重连。
    - `PhoneAudioBridge.TrySupersede` 与 `MacPhoneAudioBridge.TrySupersedeLocked`：允许同一已认证手机（相同 `ownerId`）在新开共享会话时直接接管残留的旧共享流，并允许同一 `sessionId` 在 USB 与 Wi-Fi 间平滑切换，避免重连时被旧流阻塞返回 `409 Conflict`；断流超时（`stalled`）退出时跳过 480 ms 尾音等待，立即释放 `streamGate`。
  - **常驻输出热路径与轮询进一步减负**：`TypelessSettingsReader.Read` 按配置文件的 `LastWriteTimeUtc` + `Length` 缓存解析结果与虚拟声卡校验（30s TTL），消除每 10 秒重复磁盘读取与 COM 枚举；`PhoneAudioBridge.FindVirtualCable` 在常驻 WASAPI 输出健康时直接返回缓存设备名，不再每 10 秒枚举全部音频端点；`ReceiverTray` 后台轮询周期放宽至 3 秒。
  - **常驻虚拟声卡空闲休眠修复**：Windows 与 macOS 的 `NoteHealthActivity` 原先将不带 `X-PhoneDeck-Foreground` 的 `127.0.0.1:8765/api/health` 请求一律视作旧版手机前台活动，导致 Windows 托盘状态窗口（每 2.5 s）或本机状态页 `/admin/pairing`（每 1.5 s）轮询持续重置 `lastPhoneActivity`，使 WASAPI / Core Audio AUHAL 常驻输出永不进入 90 s 空闲休眠。现改为与 `PhonePresence.Observe` 一致：8765 回环入口仅在携带 `X-PhoneDeck-Foreground` 或 `Dalvik/` User-Agent 时计为手机活动。
  - **macOS 实时音频热路径零堆分配与奇数字节对齐**：`Pcm16MonoToStereoConverter` 新增复用缓冲的 `ConvertSpan(ReadOnlySpan<byte>)`，消除 `MacPhoneAudioBridge.ActiveSession.WriteLive` 每 20 ms 一次的 `byte[]` 堆分配；`MacPhoneAudioBridge.StreamAsync` 补齐与 Windows 一致的 1 字节 `carry` 样本对齐，防止 48 kHz 流在 TCP 奇数字节分片时导致 `PcmSilenceCatchUp.Filter` 按错位样本判定静音。
  - **Windows 共享音频免分配 LOH Pre-Roll**：`PhoneAudioBridge.StreamAsync` 在 `AudioStreamMode.Shared` 下不再分配 144 KB（直接进入大对象堆 LOH）的 `PreRollBuffer`，流启动即标为 `PlaybackReleased = true`。
  - **Windows 进程句柄泄漏修复**：`KeyboardInput.ForegroundAppName()` 对 `Process.GetProcessById` 加 `using` 释放内核句柄。
  - **macOS Typeless 配置缓存统一**：`Program.cs` 与 `MacVoiceEngines` 共用同一 `MacReceiverSettings` 实例并在连接设置变更时同步，消除双份 `LoadOrCreate` 与双份缓存；`MacTypelessConfiguration` 缓存 TTL 由 1 s 提升至 5 s 并复用已解析路径。
  - **16 kHz → 48 kHz 升采样与静音检测加速**：`Pcm16kTo48kStream.DesignPhases` 预反转多相滤波器系数，使 `Push` 内层循环变为同向顺序 `ReadOnlySpan<float>` 点积（消除边界检查与下标减法）；`PcmLatency.IsSilent` 与 Android `SharedAudioPolicies.isSilent` 改用 64 位整数平方和比较，省去每 10 ms 块的浮点累加与 `Sqrt`。
- **Android 端（已装机）**：
  - **熄屏 / 后台零无效轮询与零 UI 重绘**：`MainActivity.onPause()` 停止 `periodicHealthCheck`、`pendingLanCheck`、注销 `PhoneAudioService` 进程内监听并释放界面级 `wifiLock`（共享供音期间由 `PhoneAudioService` 自身持有 `wifiLock` + `screenOffWifiLock`）；熄屏供音时 `SharedAudioBroadcaster` 跳过每 100 ms 的 `calculateLevel` 计算、`PhoneAudioService` 不再每 100 ms 向主线程投递回调与分配 `Snapshot`。
  - **音频抽取与发包零冗余拷贝**：`Pcm16kDownsampler.process` 按精确样本数 `(samples + phase) / FACTOR * 2` 分配输出数组，消除每秒 50 次的 `Arrays.copyOf` 二次拷贝；`SharedAudioBroadcaster` 仅在存在 48 kHz 目标时才拷贝 48 kHz 帧；`setChunkedStreamingMode` 按单帧字节数的 2 倍设置分块大小，使两帧合包真正作为单个 HTTP chunk 刷出。
  - **无线共享跳过多余 USB 探测**：`PhoneAudioService.probeReceivers()` 在共享组全部通过 Wi-Fi 探测成功且此前无 USB 目标时，跳过 `127.0.0.1:8765` 的回环健康请求。
  - **死代码与遗留首页样式彻底清理**：删除已废弃的 `CardPager.java`、`HomeStyle.java`、`HomeStylePicker.java`，并移除 `MainActivity` 中约 440 行非全览仪表盘的旧主题分支（`voiceDock`、`targetDockRow`、`targetDeviceRow`、`voiceEditButton`、`triggerConfiguredGoal`）、受管听写遗留且始终隐藏的 `recentList` / `RECENT_ACTIONS`（此前每次按键与切换电脑仍序列化 JSON 写入 `SharedPreferences`）、未使用的 `remoteUpdates`、`ComputerRejectedException`、已废弃的 `/api/dictation/` 超时分支，以及 `SettingsActivity` 未使用的 `option` 方法。
- **验证**：
  - Windows：`PhoneDeck.Server`、`PhoneDeck.ControlCenter` Release 构建 0 error；`PhoneDeck.Server.Tests` 135/135 通过。
  - macOS：`PhoneDeck.Receiver` Release 构建 0 error；`PhoneDeck.Receiver.Tests` 49/49 通过（新增奇数字节分片对齐测试）。
  - Android：`testDebugUnitTest`（80/80）、`assembleDebug`、`lintDebug` 全部通过（0 error），已装入 `SM-G9880` 并完成配对与设置校验。
  - 契约：`python contracts/tools/validate.py` C1–C7 全部通过。
- **待办**：更新本机及另一台 Windows / Mac 接收端可执行文件，实机验证三台电脑 Wi-Fi 16 kHz 共享供音、Typeless 识别准确率及空闲后虚拟声卡自动休眠。

## 2026-11-06 Mac 接收端已换成新版（625a7bc），其余设备待装

- **已完成（本 Mac）**：`~/Applications/PhoneDeck Receiver.app` 替换为 625a7bc 的 AOT 精简包，主程序 SHA-256 `e7171f83…`；旧包（`8bc17818…`，f29f03d）
  已压成 `~/Library/Application Support/PhoneDeck/backups/receiver-app-8bc17818-20261106.zip`，解压后核对哈希一致。launchd 服务 running，
  首次启动没有被 `OS_REASON_CODESIGNING` 拒绝。`/api/health` 的 capabilities 含 `sharedPcm16kV1`、不含 `managedDictation`/`phoneStopV1`/`healthEventsV1`，
  `/api/admin/presence` 显示手机（SM-G9880）通过 USB 与 Wi-Fi 两条通道都已连上新接收端。
- **待用户**：辅助功能因换 ad-hoc 签名变为“未授权”（`accessibilityTrusted=false`），在系统设置里删除旧条目、用「+」重新添加 `~/Applications` 下的 App，
  再 `launchctl kickstart -k gui/$UID/com.phonedeck.receiver`；授权前 Mac 上的按键注入不工作。
- **未完成**：两台 Windows 接收端（包在 `outputs/personal-slim-20261106/`）、手机 APK（本 Mac 的签名 `ba44191d…` ≠ 手机已装 `df327953…`，
  不能覆盖安装，禁止卸载规避）、三台电脑 40 分钟实测与 CPU 对比。详见 `docs/guides/INSTALL_PERSONAL.md`。
- 手机此刻仍是旧 APK（1.6.0-dev.22，含 f29f03d 的发包改动），所以仍发 48 kHz；Mac 侧 16 kHz 路径要等手机更新后才会启用。

## 2026-11-05 连接日志、放慢后台检查、屏幕常亮可选（源码，未部署）

- **手机连接日志**：`ConnectionDiagnostics` 在 logcat 标签 `PhoneDeckNet` 里记录每台电脑共享连接的“开始供音（耗时）/看门狗判定卡住（阶段、无进展时长）/
  连接中断将重试（阶段、异常类与消息、已连时长）/等待重连毫秒数”，并附当时 Wi-Fi 的 RSSI、链路速率与频段（2.4/5/6 GHz）。
  电脑日志再出现“5000ms 未收到手机音频”时，用 `adb logcat -s PhoneDeckNet` 对时间即可判断断在哪个阶段、信号是否太弱。
- **放慢后台检查**：手机共享服务在所有共享目标都已成功写入音频时，连接检查由 2 s 放慢到 6 s（任何一台未连上立即回 2 s）；
  主界面在共享全部正常时同样 6 s。Windows 后台诊断 3 s → 10 s，`StaleAfterMs` 6 s → 25 s（须大于刷新间隔，否则手机会把设备状态当“未知”）。
- **屏幕常亮改为设置项**（设置页，默认关）：以前打开言渡就强制常亮，共享麦克风在前台服务里运行，熄屏不影响供音。
- **未做，原因**：
  - Windows 原生编译（AOT）：.NET 不能从 macOS 交叉编译 Windows 原生程序；`Program.cs` 约 40 处匿名对象 JSON 须改成 `JsonObject`
    （Mac 已这样做）；NAudio 2.2.1 的 WASAPI 依赖 COM 互操作，原生编译需换成手写 `LibraryImport`/`GeneratedComInterface`；托盘是 WinForms，不能原生编译。
    只能在 Windows 电脑上做并跑测试。
  - Windows `PhoneAudioBridge` / `PreRollBuffer` 里受管模式的启动缓存分支与契约中的听写样本：不会再运行，没有运行开销；
    改动牵涉只能在 Windows 上跑的测试，先不删（contracts/README 已加说明）。
- 验证：见本条之后的构建记录；均为“代码通过构建”，未在设备上验证。

## 2026-11-05 只保留共享麦克风（源码，未部署）

- 用户决定只用共享模式，删除点击 / 按住的受管听写（详见规格 2026-11-05“只保留共享麦克风”）。
- 手机：`MainActivity` 5 423 → 约 4 000 行；删除 6 个类（AudioStreamer、RemoteStopPolicy、RemoteVoiceState、VoiceModeSwitch、
  TranscriptRelay、TranscriptSyncActivity）与 4 个线程池；主按钮只开关共享；设置页去掉手机控制听写与点击/按住选项。
- 电脑端：两端删除听写会话管理、听写接口、`/api/events`；健康检查与 Windows 诊断不再探测 Typeless 采集状态；
  Windows 删除常驻 Core Audio 会话监听线程；Mac 音频桥删除启动缓存；共享代码删除 `HealthEvents`、`SessionLeaseRegistry`。
  受管模式音频流一律 400。健康字段 `dictation`、`voiceEngine.capturing` 保留为常量，契约不变。
- 验证：Android assembleDebug、单元测试 71/71、lint 0 error / 39 warning；Mac 测试 48/48；Windows Server、测试项目、托盘交叉编译 0 error
  （Windows 测试需 CI）。均为“代码通过构建”，CPU / 内存降幅未在设备上实测。
- 待办：装机后对比 Mac `top` 与 Windows 任务管理器中接收端 CPU（之前记录 Mac shared 约 1.2–3.6%、Windows 约 4.5%）；
  Windows `PhoneAudioBridge` / `PreRollBuffer` 的受管分支待在 Windows 上跑测试后删除。

## 2026-11-05 精简为作者自用、只用 Typeless（源码，未部署）

- 用户决定只为自己设计、只用 Typeless，删除四类内容（详见规格 2026-11-05“收窄范围”）：多引擎档案、统一更新与发布流程、
  Desktop 2.0 实验 + iPhone 网页、蓝牙通道。配对、USB、Wi-Fi、共享麦克风与受管听写保留。
- 删除量：`desktop/` 整个实验项目（约 13 MB）、Windows 蓝牙/统一更新约 900 行、Android 蓝牙/统一更新/Desktop 设置约 1 300 行、
  Mac/Windows 非 Typeless 档案与扩展加载、`scripts/release`、CI `b03_release_tests` 与 `desktop-preview.yml`、10 份过时文档。
- 契约保留：只去掉 `fleetUpdatesV1`；`validate.py` 全部通过。一致性测试（`ContractsConformanceTests`）继续检查手机与电脑协议。
- 版本：Windows 版本常量从 `FleetUpdates.cs` 移到 `ReceiverVersion.cs`，`Assert-ReleaseVersions.ps1` 与其测试夹具同步改名。
  `Test-ReleaseVersions.puredata.ps1` 在本 Mac 上原版就报同样的参数为空错误（与本次无关），以 CI（Linux）结果为准。
- 手机端注意：旧版手机的“设备更新”入口与蓝牙连接在新版中消失；Desktop 2.0 的 `.desktoppreview` 安装包不再构建。
- 验证：Mac 测试 64/64、Native AOT 发布成功；Windows Server/测试/托盘交叉编译 0 error（Windows 测试由 CI 运行）；
  Android assembleDebug 成功、单元测试 78/78、lint 0 error。均为“代码通过构建”，未在设备上验证。

## 2026-11-05 收回 f29f03d 引入的多电脑断连与断续回归（最新源码候选，未部署）

- 用户反馈：3 台电脑同一 Wi-Fi，常有 1–2 台连不上、过会儿自己连上；第一次发语音没输入、之后又正常；断断续续。
- **证据（作者 Mac `receiver.log` 逐会话摘要）**：Wi-Fi shared 长会话断续在 10-29～11-03 多为 2–10 次/分；
  11-04 09:38 装上 f29f03d 接收端后升到 23–135 次/分（断续占时 5–31%），静音追赶从约 0 变成每会话数十秒。
  手机 11-05 10:57（CST）装上 f29f03d APK 后同样偏高；同时段 USB 会话仅约 5 次/分、最大积压 ≤240 ms，问题集中在 Wi-Fi。
  “5 s 未收到手机音频”断流在旧版本也有，不是本次新增，但仍会让单台电脑掉线后重连。
- **接收端（Mac + Windows，shared/Audio 共用）**：
  - `PcmLatency.SilenceRms` 250 → 130，删除“自适应底噪”判定（≤480 RMS 且有过零就当静音，会把轻声字跳过），删除 120 ms shared hangover。
  - `SharedTargetMs` 60 → 120、`SharedQueueMs` 220 → 240（Mac `MacPhoneAudioBridge` 与 Windows `PhonePcmBuffer`）。
    60 ms 目标让静音追赶把缓冲压到 60 ms，Wi-Fi 抖动超过 60 ms 就播空。
  - 保留 f29f03d 中无害部分：输出尾音 480 ms、managed 停止 800 ms EOF 宽限、`/api/input` 停止前 260 ms 等待、TXT 非 ASCII 编码。
- **Android**：
  - `SharedAudioBroadcaster.BATCH_WAIT_MS` 0 → 25：恢复两帧合包，每台电脑每秒发送 50 → 25 次（TLS 记录与无线唤醒减半，TCP 数据包约少四分之一）；`SILENCE_RMS` 250 → 130 与接收端一致。
  - `MainActivity.applyStoredTarget` 不再在当前电脑短暂离线时静默改选另一台在线电脑（违反“切换必须经新电脑确认”，
    多电脑抖动时默认目标来回跳，手机语音键把听写发到别的电脑）；只在根本没有默认电脑时自动选一台。
  - `LanDiscoveryClient.discover`：UDP 应答地址优先，mDNS 只补 UDP 没找到的电脑；mDNS 地址必须与手机某个 IPv4 网段相同（按真实前缀）。
    原先 mDNS `putAll` 覆盖 UDP 结果，而 f29f03d 修好 Windows 中文名 mDNS 后，Android 12 NSD 只返回一个 A 记录，可能是虚拟网卡地址。
  - 64f64c2 的逐台单播扫描（每轮约 250 个单播 → 每个未知地址一次 ARP 广播）改为广播发出 300 ms 内无任何 UDP 应答才执行；
    已核对手机现装 APK 含该扫描。普通路由器广播可达时不再扫描，随身 Wi-Fi / 热点丢广播时仍保留该回退。
  - `PhoneDeckLanClient.probe`：有上次可用地址时先只探测它（keep-alive 下几十毫秒应答），失败或 0.6 s 无应答才并行探测其余历史地址。
    原先每 2 s 对每台电脑最多 6 个地址同时发连接，同网段失效地址每轮都触发 ARP 广播。
  - `ReconnectBackoff.MAX_DELAY_MS` 30 s → 5 s：短暂断网后，探测已显示在线的电脑不再在退避睡眠里继续半分钟没声音。
- **Wi-Fi 共享改发 16 kHz（用户选择，见规格 2026-11-05）**：接收端 health 新增 `sharedPcm16kV1`，
  `shared/Audio/PhoneAudioFormat.cs` 解析 `X-PhoneDeck-Audio-Rate`（缺省 48000，其他值 400，16 kHz 仅 shared），
  `Pcm16kTo48kStream` 在进入播放缓冲前 144 抽头多相升采样回 48 kHz，Mac 与 Windows 共用。手机 `Pcm16kDownsampler`
  对 48 kHz 采集做 144 抽头抗混叠抽取，只给声明该能力的 Wi-Fi 目标（`SharedAudioPolicies.wifiUploadRate`），
  USB 目标、受管听写与旧接收端仍为 48 kHz；`Target.sameEndpoint` 含采样率，接收端升级后会重建该路连接。
  契约同步（capabilityName、downgradeMatrix `send-48k`、audio-stream 头/条件约束、audio-budgets、合法与非法样本），`validate.py` 全部通过。
- **熄屏 Wi-Fi 省电**：共享服务原只持有 LOW_LATENCY 锁，Android 10+ 仅在前台亮屏生效；现另持 HIGH_PERF 锁，
  Android 10–13 熄屏也关闭 Wi-Fi 省电（减少 ACK 被攒到 DTIM 造成的成串到达），Android 14+ 系统自动按 LOW_LATENCY 处理。
  代价是共享期间耗电增加，停止共享即释放。
- **手机 Wi-Fi 流量预算（3 台电脑共享供音）**：音频 16 kHz 时每台 256 kbps、3 台约 0.8 Mbps 上行（48 kHz 旧接收端每台 768 kbps），
  每次发送 1280 字节约 1 个 TCP 段，每台约 25 个数据包/秒；健康探测每台每 2 s 一次小 HTTPS 请求（复用 keep-alive，约几 KB/s）；首页前台每 15 s 一次附近发现
  （2 个 UDP 广播 + mDNS 查询）；缺失电脑时的发现至少间隔 10 s；单播扫描只在广播无应答时。电脑端只应答、不定时发包。
  普通 802.11n/ac 远高于此；真正伤 Wi-Fi 的是广播/ARP 风暴和过多小包，已分别处理。
- **验证**：Mac Receiver Release build 0 error，Mac 测试 65/65（新增 16 kHz 解析、模式限制、直流、1 kHz 幅度、逐字节读取），
  Mac Native AOT 发布成功（既有 IL2026/IL3050 警告与本次无关）；Windows Server 与测试项目在 Mac 交叉编译 0 error（Windows 测试需在 Windows/CI 运行，本机无法加载 Windows 程序集）；
  Android assembleDebug 成功，单元测试 80/80（新增抽取幅度、12 kHz 混叠抑制、跨帧连续、能力协商、探测顺序），lint 0 error / 42 warning；
  `contracts/tools/validate.py` 全部通过。Windows Server 的 1 个 CA1416 警告来自 64f64c2 的 `TypelessSettingsReader.cs`。
- **未部署 / 未验证**：本 Mac 构建的 APK 证书（`ba44191d…`）与手机已装版（`df327953…`）不同，不能覆盖安装，须在持有固定签名的电脑上构建安装；
  Mac 与两台 Windows 接收端均未替换。修复效果需三台电脑同 Wi-Fi shared 实测：看各端 `audio.quality` 断续次数、断流次数与手机端目标是否保持不变。
  16 kHz 需实测 Typeless / 微信 / 豆包 / 千问识别准确率与听感；电脑端须先升级才会收到 16 kHz（手机按能力自动选择）。
- 取舍：恢复 120/240 ms 后，用电脑按键（如 Mac Fn）结束 shared 听写时，最后约 0.1–0.2 s 仍可能没送到输入法（f29f03d 想解决的尾字问题）。
  若需要改善，应在不压缩抖动缓冲的前提下单独处理（例如电脑端检测到引擎停止时先排空缓冲），不要再降低目标积压。

## 2026-10-30 Mac 接收端与手机共享供音的 CPU 优化（最新源码候选）

- 分支 `agent/mac-receiver-perf`，基于 PR 57（`agent/connection-mic-stability-audit`）。
- **Mac 热点证据**：作者 Apple Silicon Mac 上已装 `2.0.0-dev.4` 在 shared 供音中，`top` 1 秒采样约 1.6–6.9%（均值约 3.5%），
  物理内存占用 29.5 MB，23 线程。`sample` 5 秒显示可计 CPU 基本都在 `/api/health → BuildHealth → CachedCapturing →
  MacVoiceEngineStateProbe.IsCapturing`：每次用 `Process.GetProcesses()` 枚举全部约 760 个进程并逐个读进程名。
- **采集探测**：改为读取 Core Audio 音频进程列表（`prs#`，约 30 个对象），按对象 ID 缓存“是否属于当前引擎”，
  只对匹配对象读 `piri`。读不到名称的 root/系统服务按不匹配缓存；PID 不可读的不缓存；列表不可读时退回原全量枚举。
  本机实测与旧路径结果一致，单次 8.5 ms → 0.2–0.3 ms；Typeless 主进程与 `Typeless Helper` 均被正确匹配。
- **长轮询**：Mac `/api/events` 改用共享 `HealthEvents` 的 typed 重载，等待期间每 50 ms 只比较 8 个标量，
  完整 health JSON 只在应答时构造；字段取值、owner 过滤与 hash 不变，前台活动只在进入时记录一次。
- **手机通知**：logcat 显示共享中前台通知 1701 约每秒重发一次（SystemUI/Launcher/ApplicationPolicy 每分钟约 120 行）。
  `updateNotification` 现在只在“x/y 台电脑正在接收”文字变化时 `notify`。
- **手机界面**：共享中 MainActivity 在前台静止时实测约 21 帧/秒持续重绘（19% 卡顿帧），进程约 20% 单核，
  其中 RenderThread 6%、主线程 4.6%。原因是 100 ms 一次的电平回调每次都调用 `updateVoiceControls()`，
  重建电脑卡片、模式按钮、最近列表和按钮背景。现在电平只更新音量条和说明文字（文字不变不重设），
  running/connected/total、详情或接收端状态变化才刷新控件；`VoiceLevelView` 仅在点亮格数或状态变化时重绘。
- 验证：Mac Receiver Release build 0 error（1 个既有 SYSLIB0057），Mac 测试 50/50；Native AOT lite 包构建成功，
  位于 ignored `work/phone-deck/dist/macos/osx-arm64/`。Android assembleDebug 成功，单元测试 66/66，lint 0 error / 42 warning；
  本 Mac 调试签名 APK 仅用于编译验证，不能安装到固定签名手机。
- **Mac 实机对比**（同一 shared 供音会话，30 秒 CPU 时间）：旧已装版 1.07 s（约 3.6%）→ 新 AOT 包 0.37 s（约 1.2%），
  采样中 `__proc_info` 消失，物理内存 24.9 MB（新进程刚启动，不作内存结论）。测试时暂停 launchd 服务从 dist 临时运行，
  测完已 kickstart 恢复原 App（辅助功能仍为 trusted、共享流已重连）；未替换 `~/Applications` 中的 App。
- 观察：接收端收到 SIGTERM 后约 10 秒才退出（新旧一致），疑似在等长连接收尾，未改动。
- **语音失效修复**：Mac 启动听写未在 2 秒内确认采集时，`ResetEngine` 原先无条件再按一次切换键；
  若引擎漏掉了首键，这一键反而让 Typeless 开始无人控制的录音，此后每次开始都因“已在采集”被拒。
  现与 Windows `TryStopEngine` 一致：先读真实状态，已停止只释放按住的键。新增回归测试，Mac 测试 51/51。
- **可靠性与音质（同分支后续提交）**：
  - Mac 日志：控制台输出同时写入 `~/Library/Logs/PhoneDeck/receiver.log` / `receiver-error.log`，逐行时间戳，
    2 MB 轮换一份；仅主实例写入，写失败只停用文件。已核对控制台输出不含令牌、密码或配对码。
  - Mac 音质计数：`/api/diagnostics` 的 `audio.quality.current/last` 新增可选字段（断续次数/时长、溢出丢弃、
    静音追赶、最大积压、当前积压、全零输入），每个会话结束写一行摘要；全零占比 ≥90% 时写错误日志提示手机麦克风被占用。
    不改 health/events 字段与 hash。
  - Mac 抖动缓冲：开始播放或播空后先攒 40 ms 再继续；排空尾音时不等待。同一 Wi-Fi shared 会话实测
    改前 60 s 5 次/115 ms 断续，改后 150 s 共 3 次/58 ms（约 5/min → 1.2/min），最大积压 ≤190 ms。
  - Mac 退出：音频长流与 `/api/events` 关联 ApplicationStopping，HostOptions.ShutdownTimeout 5 s 兜底；
    SIGTERM 后 shared 流 0.5 s 内排空结束，整体退出 31 s → 5.25 s（剩余为手机另一条 8766 连接等待兜底）。
  - Android 共享麦克风：读取出错时只重建 AudioRecord（0.3/0.6/1.2/2/3/3 s 退避，稳定 5 s 清零），
    期间向各接收端送 20 ms 静音保持长流；权限撤销或超过 6 次才停止。界面与通知显示“麦克风恢复中”。
  - Android 静默采集检测：`MicSilenceMonitor` 在 API 29+ 每秒读 `isClientSilenced`，所有版本兜底检测连续 3 秒全零；
    共享模式更新状态与通知，听写模式在界面红色提示。
  - 验证：Mac 测试 57/57，AOT 包构建成功；Android assembleDebug 成功，单元测试 71/71，lint 0 error / 42 warning。
    Mac 新包只在 dist 临时运行实测，已恢复原安装 App（辅助功能 trusted、shared 已重连），未替换 `~/Applications`。
  - 未验证：Android 新 APK 未装机（无固定签名），麦克风恢复与占用提示需在实机用来电/微信语音复测；
    managed 听写的抖动缓冲尾音与 Typeless `capturing=true` 新探测路径需一次真实听写确认；Windows 未做同类改动。
  - **已安装到作者 Mac**（2026-10-30）：`~/Applications/PhoneDeck Receiver.app` 替换为本分支 AOT lite 包，
    主程序 SHA-256 `c7e99467eadb6208389d2283d243061261a0ac507fa1c3f1aa148eeb38388e95`；旧 dev.4 包（`7cfef843…b890b`）备份在
    `~/Library/Application Support/PhoneDeck/backups/receiver-app-2.0.0-dev.4-20261030/`。首次 kickstart 被
    `OS_REASON_CODESIGNING` 拒绝一次，重试即启动；shared 供音自动重连、日志正常。新 ad-hoc 签名使辅助功能失效，需用户在列表中删除后重新添加。
- **移植到 Windows（同分支）**：`ReceiverLog`、`AudioGapCounter`、`JitterPrefill` 移入 shared（Receiver.Core.props 引入），
  Mac 按双声道、Windows 按单声道换算阈值，Mac 行为不变（测试 57/57）。Windows：
  - 日志写入 `<数据目录>\logs\receiver.log` / `receiver-error.log`（托盘隐藏启动时 stdout 原先全部丢弃）；已核对控制台输出不含敏感信息。
  - `PhonePcmBuffer` 加 40 ms 抖动缓冲与断续计数（ReadFully 补零前先记真实可读量），排空前 `Flush`；统计全零输入与最大积压。
  - 每个会话结束（含出错路径）写一行质量摘要；`/api/diagnostics` 的 `audio.quality.current/last` 不带会话 ID（会话 ID 仍只按所属手机过滤）。
  - 音频长流与 `/api/events` 关联 ApplicationStopping，ShutdownTimeout 5 s 兜底。
  - 验证：Server Release build 0 warning / 0 error，测试项目编译通过（新增 4 个 PhonePcmBuffer 测试）；本机为 macOS，Windows 测试与
    ControlCenter 由 CI 运行；未在 Windows 实机部署，抖动缓冲效果与退出耗时需在 Windows 上复测。
- **Mac 共享延迟上限**：新日志 95 分钟 37 个 shared 会话中 18 个最大积压超过 1 秒、9 个顶到环形缓冲 2 秒上限，
  溢出丢弃合计 19.1 秒，静音追赶 0 ms（手机底噪高于静音阈值，从不触发），即 Typeless 经常晚 1–2 秒听到声音。
  Windows 早有 `SharedQueueMs = 240` 硬上限，Mac 缺失。现在 `MacAudioRingBuffer.LatencyCapBytes` 在读取端跳到最新 240 ms
  （只由实时线程移动读位置，无锁），shared 会话开始设上限、managed 设 0 以保留 pre-roll。Mac 测试 59/59。
  已安装到作者 Mac（主程序 SHA-256 `c3ab420d1f14b93c318aa4a0ec3a0de5afc75be134924e09ba67945097115195`），
  同一 Wi-Fi shared 3 分钟：延迟稳定约 230 ms、写入侧最大 296 ms，丢弃 194 ms。重装后辅助功能需删除重加并重启接收端。
- **f29f03d 已安装到作者 Mac**（2026-11-04）：LAN 发现稳定、句末尾音保护（静音阈值 250、自适应底噪、shared 120 ms hangover、
  尾音 480 ms）。Mac 测试 59/59，AOT lite 包主程序 SHA-256 `8bc178187e79af84302822133fa266a842fb66d5301c4dd5c9de6845c9e96940`；
  旧 `c3ab420…` 包备份为 `~/Library/Application Support/PhoneDeck/backups/receiver-app-latency-cap-c3ab420-20261104.zip`
  （备份不要留成同 Bundle ID 的 .app 目录，避免辅助功能列表解析到错误副本）。首次 kickstart 仍被 `OS_REASON_CODESIGNING`
  拒绝一次，重试启动。从 Finder 拖入辅助功能列表两次均未生效（cdhash `a8236e9d…` 与磁盘一致，原因未确认）；
  改用列表「+」→ ⌘⇧G 输入 `~/Applications` 选 App 后，09:38 重启显示已授权。真实听写与 LAN 发现未复测。
- 作者用“共享 + Mac 按 Fn”方式听写，手机受控听写（managed）尚未经过新版，`capturing=true` 新探测与 managed 尾音仍待一次实测。
- 未验证：Android 新 APK 未安装到手机（本 Mac 无固定签名私钥，不能同签名覆盖，禁止卸载规避），
  手机 CPU/帧率降幅、Typeless 采集中 `capturing=true` 的新路径、Windows 构建均待实机复测。

## 2026-10-29 Windows CPU / 内存优化（最新源码候选）

- 用户希望进一步降低资源占用。按此前要求未运行单元/功能/音频测试，没有替换正在运行的接收端或改动手机配置。
  仅对旧进程做了 CPU/内存只读采样和一次托管栈读取；没有录音或完整进程内存转储。
- **热点证据**：旧 `1.6.0-dev.17+a5e1c61` 的 shared 会话中，接收端整机 CPU 为 4.54–4.63%（20 逻辑处理器），
  私有提交约 47.7–48.2 MiB、工作集约 108.9–109.4 MiB；托盘 CPU 约 0%、私有提交 28.3 MiB、工作集 86 MiB。
  热线程 `38896/0x97F0` 的栈为 `PropertyStore.get_Item → MMDevice.FriendlyName → SelectDevice → FindVirtualCable → DiagnosticsMonitor.Run`；
  WASAPI 播放线程位于正常 WaitMultiple。样本在 ignored `outputs/windows-resource-optimization-20261029/old-receiver-managed-stacks.txt`，
  前一轮资源 JSON 在 `outputs/windows-receiver-optimization-20261029/current-old-receiver-usage-*.json`。
- **诊断 CPU / 分配**：共享不再触发 250 ms 的引擎扫描，回到 3 秒兜底，managed 及状态事件的快速反馈保持；
  每个 Typeless 快照最多一次配置文件读取；同一次捕获探针每个 PID 最多一次进程名查询。
- **声卡属性热点**：新增 `AudioDeviceNames`，属性 Count 一次读取，最多缓存 64 个设备的索引提示；每次仍验证属性 key、
  读取实时值并在 finally 释放 PROPVARIANT。设备选择单次读取名称并可在首个优先候选处结束，避免 Contains、排序和返回值的重复 COM 遍历。
  只有索引被缓存，设备可用性与名称不会被长期缓存；异常仍进入诊断 stale/unknown 路径。
  原生资源释放遵循 [PropVariantClear](https://learn.microsoft.com/en-us/windows/win32/api/propidl/nf-propidl-propvariantclear)；
  API 与结构布局已与本地 NAudio 2.2.1 实际 IL 对照。
- **长轮询**：Windows `/api/events` 每 50 ms 只比较 8 个 scalar，完整 health JSON 仅在实际应答时创建。
  默认 8 秒无变化请求不再重复构造约 160 份完整快照；owner 过滤、hash 算法、取消/超时返回保持，Mac 旧重载保持原行为。
- **音频缓冲**：shared 队列容量 259,200 → 23,040 字节，原本就执行的 240 ms 丢旧规则不变；
  未写入 pre-roll 时不分配 144,000 字节，未丢弃 backlog 时不分配 23,040 字节 scratch，通常少预分配约 394 KiB/共享会话。
  该数字不代表整个程序内存下降 90%；输入格式、managed 容量与音质保持不变。
- **长期内存**：过期或断开的 Core Audio 监听对象按需异步回收，活动+待清理+清理中的对象总限额 256；
  不在 COM 回调里注销，不新增常驻清理线程。播放源指针使用原子切换，旧 detach 不能清掉新 source。
- Windows 统一 `build.ps1 -Platform Windows -Configuration Release -SkipTests` 已完成 Server/ControlCenter 构建与自包含发布，
  均为 0 warning / 0 error；run 为 `outputs/windows-resource-optimization-20261029/builds/20261030T020421Z-f4ed5365/`。
  Server SHA-256 `594970baaf13f756f07f3fe1f8cf4c1bfa421babc51cb84e49c66a56b808491a`；
  ControlCenter SHA-256 `1a03517e28982c15fd97240936253cc1d2bf8f05b8eda9a7c605812efb0c4548`。
  共享 HealthEvents 的 Mac Release 跨平台编译也通过（0 error，1 个既有 LanIdentity.cs:108 SYSLIB0057 证书构造弃用警告）；
  首次 --no-restore 因本地缺少 assets 失败，锁定还原后成功，依赖锁文件未修改。未运行测试，manifest 保持 `unverified`。
  当前运行程序仍是旧版，未声称新候选 CPU 百分比、内存峰值或长期行为已实测。

## 2026-10-29 Windows 接收、诊断与 USB 恢复优化（最新源码状态）

- 用户继续关注电脑端；本轮按“只优化，不需要测试”执行源码修改、静态复核与候选编译，不运行单元测试、设备测试或音频实测。
  运行中的 Windows 接收端未替换，手机保持下方部署记录的优化 APK；没有改动个人配对、快捷键、系统音频输入或 Typeless 设置。
- **USB 恢复**：看门狗 Start/Dispose 串行，异常 worker 可重建，设置切换立即唤醒。
  ADB 标准输出/错误并行读取，命令超时后结束子进程，避免管道阻塞拖住恢复；正常路径每轮仍只查一次 reverse。
  修复端口后先检查手机应用进程，已经运行时不重复 am start 抢前台。
- **共享音频输出**：健康请求使用快速预热标记，不再等待可能阻塞的 WASAPI/COM 锁；合并后台预热，失败至少间隔 2 秒重试。
  初始化放入音频闸门的 try/finally 范围，输出释放幂等且设备清理放在 finally；坏设备、重复停止或取消竞争不遗留永久占用。
- **可信状态**：音频 owner/session/PCM 状态从同一锁内快照返回，听写 owner/session 以不可变对象一次发布，避免会话切换时字段串线。
  health/diagnostics 增加可选 PCM 字节数、首次接收标记、最后收包年龄、通用运行错误和运行态采样时间；仅 owner 获得流的私有细节。
  PCM 包含静音，不能作为播放/识别确认；Android 尚未消费这些字段，healthEvents 指纹不跟随计数和年龄变化。
- **诊断容错**：错误保留原采样时间并标 stale；过期/失败的引擎观察作为 unknown。
  超时不会释放仍在读取的 gate，且使用快照引用比对，避免迟到的超时覆盖新结果；关闭后不再发布或回调。
- 统一入口 `scripts/build.ps1 -Platform Windows -Configuration Release -SkipTests` 已完成；Server 和 ControlCenter
  Release build 均为 0 warning / 0 error，自包含单文件 publish 成功。按用户要求跳过测试，因此 manifest 为 `unverified`，不是设备验收通过。
  产物目录为 `outputs/windows-receiver-optimization-20261029/20261030T005941Z-5d07f23e/`，不创建正式 Release。
  Server SHA-256：`6404c71fc34d49c081189cc77b5be9b9468f95083973519142a99ac73188d7af`；
  ControlCenter SHA-256：`06b9e2ab5ec62fda739468e9f1661cea6569f1da26ff1c9656703a7ee24ac6ee`。
- 待办仍包括手机消费接收端 PCM 证据、实际通道诊断界面、Wi-Fi Network 绑定以及未来获准后的设备验收；
  此次可选字段只是接收证据，不构成远端逐帧确认协议。

## 2026-10-29 优化版已同签名覆盖安装（最新部署状态）

- 用户随后连接手机，已将源码 `cdb153f` 对应的优化 APK 通过 `adb install -r` 覆盖安装到 Samsung `SM-G9880`，未卸载或清数据。
  安装后的 APK SHA-256 为 `36aaffcd095ca789ef9c3b8625b357344be4fd9caa3ed239e5611ef66ecf5151`，与本地优化包一致；UID 保持 `10852`。
- 安装前归档当前私有文件；安装后、首次启动前，配对密文、快捷键、`rList`、设置四个文件的 SHA-256 全部不变。
  冷启动成功后再次核对快捷键与设置三个文件，仍全部不变：37 项快捷键，6 自定义，22 隐藏。
- 言渡已打开，共享麦克风服务未开启。继续遵守用户“不需要测试”的要求，没有连接/音频功能实测；Windows 运行中的接收端仍未替换。
- 本机忽略目录 `outputs/connection-audio-optimization-20261029/phone-install/` 保存安装前备份、安装报告及启动后核对结果，
  `build-manifest.json` 已更新实体安装状态。下方“源码优化阶段未部署”的记录描述该阶段结束时的状态，以本节部署结果为准。

## 2026-10-29 继续优化连接与供音恢复（最新源码状态）

- 用户明确要求“只优化，不需要测试”。本轮不操作手机、不切网络、不运行测试；只做源码复核与编译。
  下方实体迁移、35 秒 Wi-Fi 电平等证据属于上一批已安装 APK，不能作为本轮新源码的实测结果。
- **共享目标保留**：健康请求超时、短时不可达不再直接拆除已接受的音频目标；凭据仍一致且音频持续写入时保留连接，
  无写入进度后按最多 4 次失败/15 秒窗口等待恢复。移出共享组、明确鉴权拒绝、凭据变更或明确配置失效仍移除。
  所有音频目标无有效连接时仍受 15 秒停采窗口约束，不因候选端点存在而无限开麦。
- **发送阻塞恢复**：每个共享目标的连接尝试有独立身份与进度期限，建立/首批发送/后续无进度预算为 5 秒；
  仅中断问题目标并按原退避重试。完成首批 PCM 写入及 flush 后才计入连接数，仍不等同于远端确认播放。
  共享收尾预算为 2 秒，平台 disconnect 清理与手机控制线程分开；迟到清理只能处理原连接。
  同一电脑在整个进程中只允许一个发送 worker；旧 worker 及其清理线程均退出后才释放占用，全局也有限额，避免反复启停累积残留线程。
- **Windows 输出故障**：监视与当前音频源配套的 WASAPI 输出，故障时取消所属上传、跳过无效排空并返回已有错误路径；
  下次请求重建故障输出。旧会话的故障不会取消新会话，正常主动停止不会误判为设备故障。
  释放输出或取消回调抛异常也继续清理会话、唤醒结束等待者及释放音频闸门，避免后续连接永久冲突。
- **探测资源保护**：线程池饱和不再在调用线程、尤其 monitor 锁内执行网络 I/O；未取得执行资源不写入离线缓存。
  多地址探测在全部完成失败时立即结束，首个成功或结束后取消剩余任务，避免无效等待与重复工作。
- 现有 UI、配对与快捷键数据格式、协议版本、48 kHz / PCM16 / mono 保持不变。新源码未部署到手机或正在运行的电脑接收端。
  构建结果与候选字节记录在本机忽略目录 `outputs/connection-audio-optimization-20261029/`。
- 最终 Android `assembleDebug --offline` 成功；Windows Server Release build 成功，0 warning / 0 error。
  未运行本轮测试或 lint。APK `Yandu-connection-audio-optimized.apk` 的 SHA-256 为
  `36aaffcd095ca789ef9c3b8625b357344be4fd9caa3ed239e5611ef66ecf5151`，安装证书仍为
  `df32795309ee01996ccfb21804a37f558a8a095c901d850f991d0d52ea6b1d9f`，与上批已迁移手机相同。
- 仍待后续实施：远端 PCM 接收/播放确认、按 Android Wi-Fi Network 绑定局域网请求及实际通道诊断界面。
  平台 socket 若同时不响应 interrupt/disconnect，不能保证该底层调用在期限内退出；新逻辑限制其对其他目标和停止流程的影响。

## 2026-10-29 固定签名实体机迁移与 Wi-Fi/共享验收（最新状态）

- **实体迁移已完成**：用户已明确批准卸载旧签名包、安装固定签名候选并按已验证备份恢复。Samsung
  `SM-G9880` 当前 `com.codex.phonedeck` UID 为 `10852`；安装候选为
  `outputs/ui-stability-device-20261029/candidate/Yandu-ui-stability-fixed-signature-candidate.apk`，
  SHA-256 为 `6053c39aaa64be734052c7e3def7e51e875aabfcc4f2c12a8a817e5b0097b763`。
- **恢复核对通过**：导入后完整 Verify 通过，候选冷启动后稳定字段无变化；仅一条记录的 `lastSeenAt`
  发生正常时间更新。原 3 台配对、共享组中的 3 台电脑、默认电脑和 37 个快捷键（6 个自定义、22 个隐藏）均保留。
  最新只读证据在 `outputs/ui-stability-device-20261029/phone-install-20261029/`；该目录及备份不提交 Git。
- **无 USB 的 Wi-Fi 证据**：手机与电脑恢复到同一网络（PC `192.168.0.193`、手机 `192.168.0.195`）后物理拔除 USB，
  ADB 已无设备；手机到电脑 TCP 8766 已建立。`wifi-unplugged-levels.txt` 共 35 条逐秒记录、0 条零信号，
  最终时长 35.1 秒且每条均有非零 `CABLE Output` 电平，证明当前候选在无 USB 时有持续音频输出路径。
- **后台共享边界**：30 秒供音测量窗口中途执行 `KEYCODE_HOME` 回到手机桌面后仍持续有信号；该轮仍同时保留 USB 与 Wi-Fi，
  不能单独作为 Wi-Fi-only 锁屏/Doze 长时验收。没有把电平证据等同于 Typeless 已实际听写。
- **仍未闭环**：Windows 仍运行旧 dev.17 接收端，连接稳定性分支修复尚未部署到该实机；Typeless 仍为
  AutoDetect，当前选中物理麦克风而非 `CABLE Output`，因此不宣称听写端到端通过。多电脑同时共享、锁屏/Doze、
  长时间运行、切网后完整恢复和新 Windows 候选部署后的回归仍待执行。
- **安全门禁保留**：物理 Import 必须提供与 `-Serial` 完全匹配的 `-ApprovedPhysicalSerial` 及 64 位
  `-ExpectedApkSha256`；缺失、错配、目标为模拟器、应用未停止、已安装 APK 拉取后的摘要不匹配或状态不确定都会拒绝，
  不会自动选择或触碰其他 ADB 设备。流程与回退限制见 [固定签名迁移准备](guides/SIGNING_MIGRATION.md)。

## 2026-10-29 固定签名迁移准备与隔离恢复验证（历史准备记录）

- **历史授权边界（已结束）**：用户当时选择“先准备迁移，验证后再确认安装”，所以准备阶段没有卸载、清数据或替换
  Samsung 上的应用；随后已在上方记录中完成用户批准的实体迁移。新候选最初仅安装在电脑上独立、断网的 Android 12/API 31 模拟器中。
- **原签名仍未找回，但配对可导出**：原 helper 加载失败的原因之一是传输字节变化；改为推送非敏感 DEX helper 后校验 SHA-256，
  再以应用 UID 注册本进程 AndroidKeyStore provider。成功从真实手机 UID 10851 只读解密 3 台电脑、3 个共享成员及有效默认目标，
  不导出系统密钥。手机配对及设置未改写，临时 helper 用后删除并检查不存在；没有改系统安全策略、签名验证或网络配置。
- **可恢复材料**：新完整文件快照及有效 DPAPI 备份保存在 ignored 的 `outputs/ui-stability-device-20261029/migration-source/`，
  有效配对备份文件为 `pairings-final.current-user.dpapi`；备份只允许当前 Windows SID 访问，并从磁盘回读解密核对完整字节。
  原快捷键仍为 37 项、6 自定义、22 隐藏；旧加密 XML 仅作原始归档，不能直接还原到新密钥环境。
- **隔离恢复通过**：固定签名候选安装到全新 emulator 应用 UID 10105；用该环境自己的 KeyStore 重新加密，导入后独立 Verify 通过。
  候选冷启动进入实际首页（59 个应用 UI 节点，指令库与共享控件可见），模拟器恢复了原应用已有的录音/蓝牙运行权限，
  未自动启动麦克风服务。再次停止后 Verify 仍逐字段匹配全部 3 台记录、顺序、默认目标及共享组；只接受加密记录，无明文回退。
  快捷键、`rList`、设置三个文件在启动后 SHA-256 仍与手机快照完全一致。模拟器测试不等于 Samsung 安装或网络/音频实测。
- **安全写入与回归**：工具使用 DEX、明确序列号、停止状态检查、Base64 stdin、完整帧及字段校验；DPAPI 默认拒绝覆盖。
  新配对 XML 用 `CREATE_NEW` 独占创建，写入/刷新后再次解密核对，不能覆盖已有配对；本 API 31 环境拒绝 hard-link，
  因此不宣称文件发布具有完整原子性。中途失败保留新 key/可能的部分目标并报告 recovery_required，停止后续启动，依靠验证过的备份恢复。
  本机合成回归覆盖 DPAPI/ACL、已有备份拒绝且摘要不变、损坏备份拒绝、物理手机 Import 门禁及脚本语法，全部通过。
  模拟器重复 Import 被拒绝，已有配对密文 SHA-256 不变；用户文件目录只剩原有文件及预期的新配对 XML，无临时 helper 残留。
- **工具范围（准备阶段）**：`scripts/android/migration/` 为仓库维护工具，不进入生产 APK；当时 Import 只允许显式的真正模拟器，
  不安装或卸载应用。现在的物理 Import 另有明确 serial/APK hash 门禁，当前结果见上方及指南。生产源码/候选 APK 未再改动，沿用 66 项应用测试。
- **手机保留核验（准备阶段）**：结束只读检查后、重新打开原应用前，四份用户文件与本轮快照一致，原机 Verify 与模拟器 Verify 均通过。
  原应用随后被重新打开；该准备阶段已结束，实体安装及后续 Wi-Fi 证据见上方最新记录。

## 2026-10-29 现有界面集成与保留配置的安装准备（历史准备记录）

- **用户要求**：合入现有手机界面，解决签名后安装实测，保留现有配对及快捷键。已把 UI 分支
  `agent/shortcut-panel-common-keys`（cd1deba，PR #55）合入本稳定性分支（合并提交 3012420）；
  四套外观、指令库、快捷键编辑/拖动/隐藏/撤销与网络生命周期、共享会话隔离修复同时保留。
- **配置迁移修复**：ee14b87 只删除标记为内置的退役按钮，保留同 ID 的自定义按钮；追加默认项受 100 项容量限制，
  防止接近上限的配置因追加溢出而回退默认布局。四个回归用例覆盖满容量、有限余量、退役内置项释放容量和同 ID 自定义项。
- **最终源码验证**：JDK 17 / Android SDK 35，`assembleDebug`、`testDebugUnitTest`、`lintDebug` 全部通过，
  **66/66 tests，0 failure/error；lint 0 error / 43 warning**。Windows 源码未随本次 UI 集成改变，沿用前述 188/188 结果。
  这是源码及构建验证，新候选尚未装入手机，不能记作新版本实机验收。
- **备份与完整性**：停用应用后归档私有 `files/` 和 `shared_prefs/` 及现装 APK，保存在 ignored 的
  `outputs/ui-stability-device-20261029/before-081120/`。快捷键有 1 个配置、37 项（6 自定义、22 隐藏）；
  配对仅有 AndroidKeyStore 加密记录、无明文回退。检查结束后、重新打开现装应用前，四份原始文件 SHA-256
  与备份一致；临时只读导出 helper 已移除。原应用已重新打开，没有开启麦克风服务。
- **签名阻点仍在**：手机现装证书 SHA-256 `653884d083fef50df1a57d74ca85b1d66904b43e8886bb2cf1f35933224847ef`，
  项目固定签名为 `df32795309ee01996ccfb21804a37f558a8a095c901d850f991d0d52ea6b1d9f`，Windows 默认 debug 为 `625fd2…`。
  已检查项目及签名备份、Android/Gradle 缓存和用户 `.android` 等已知位置，未找到匹配的私钥；Mac 只读 SSH 连接未成功，
  因此没有得到 Mac 上签名存在或缺失的结论。需要原构建机对应签名才能同包覆盖，APK 中的公开证书不能替代私钥。
- **迁移不能视为可恢复（当时阻点，现已解除）**：准备阶段额外尝试在现装应用 UID 下只读解密配对，
  但当时导出未返回有效载荷；随后独立 helper、DPAPI 备份与模拟器恢复验证闭环，并在上方完成了用户批准的实体迁移。
  AndroidKeyStore 密钥仍不能随文件归档导出，实体恢复依赖新 UID 内重新加密，不能直接还原旧密文。
- **历史安装限制**：当时未卸载、未清数据、未覆盖安装，也未更换系统签名或绕过校验；这些限制已由用户明确授权的
  固定签名迁移流程替代。当前实体安装、Verify 和无 USB Wi-Fi 证据以本文件最上方记录为准。
- **候选产物（准备阶段记录）**：`outputs/ui-stability-device-20261029/candidate/Yandu-ui-stability-fixed-signature-candidate.apk`，
  源码 ee14b87，dev.22/code28，使用项目固定签名；SHA-256
  `6053c39aaa64be734052c7e3def7e51e875aabfcc4f2c12a8a817e5b0097b763`。当时不能覆盖旧签名包；该候选已按上方流程卸载重装，
  目前仍不是公开发布包。

## 2026-10-29 自动切换 Wi-Fi 后的生命周期恢复（最新状态）

- **触发证据**：用户确认没有主动切网；手机系统日志显示断开后由自动选网器选中另一已保存网络。
  本轮修复应用对该事件的响应，不修改手机系统自动连接偏好，也不能让本来不可达的两个子网互通。
- **网络监听**：新增进程内共用 `WifiLinkObserver`，首页和正在运行的共享服务各自持有注册；最后一个 owner 离开后注销。
  仅监听 Wi-Fi，处理 Network 可用/丢失及 LinkProperties 中 IP、前缀、接口和路由变化；不要求该 Wi-Fi 具备互联网能力。
  相同链路属性去重，旧 Wi-Fi 的 capabilities/link-properties/lost 回调不夺回新网络；回调注册代次和全局单调递增代次隔离旧事件。
- **调度**：首页把在途探测或 1 秒最小间隔内的刷新请求合并保留，结束后补发，不再直接丢弃；延后执行不重复 reset。
  纯 Wi-Fi 回调不额外发起首页 USB 健康检查；回前台/凭据更新仍保留原 USB 检查。共享服务在后台自行响应 Wi-Fi 事件，
  旧探测失效后补发新一轮；网络回调不主动开麦、扩大共享组或清除配对。
- **会话隔离**：共享探测同时携带网络代次、service session revision 与实际音频 sessionId；start/stop/finish/destroy 会使旧会话失效。
  target 更新仍在后台执行并在 broadcaster 内再次校验会话；连接、音量和停止通知在主线程应用，并校验事件所属的真实音频会话。
  每个发送 worker 的请求头及连接通知固定使用创建时的 sessionId，旧 worker 不会被重新标记为新会话。
  迟到的上一轮 stop 不能结束新会话，已销毁 Service 的回调不能重新发布状态。探测批次提交后合并当前连接快照，避免把正在供音覆盖成连接中。
- **范围**：本轮不改变协议、版本组、签名、现装程序或系统网络设置。普通健康检查失败仍可能删除已有 sink，
  socket 写入看门狗、按 Wi-Fi Network 绑定连接、远端音频接收确认和实际通道 UI 仍是后续项；不把本轮称为全部断线问题已解决。
  新代码尚未真机部署，保留下方安装签名及现装 UI 来源的限制；先前短时 USB 电平结果仅属于现装版本。
- **验证**：最终源码执行 Android `assembleDebug`、`testDebugUnitTest`、`lintDebug` 全部通过；**62/62** 测试，
  lint **0 error / 43 warning**。新增覆盖旧网络迟到事件、重复链路通知、刷新合并与清除、会话代次以及排队的旧 stop 通知。
  未改 Windows/macOS 源码，本轮未重复运行其硬件或构建测试；云端检查按新提交另计。

## 2026-10-29 手机接入后的现装版本基线实测（最新状态）

- **设备与范围**：Samsung SM-G9880 / Android 12（API 31），现装 `com.codex.phonedeck` 为 dev.22/code28；
  Windows 仍运行 `control-center-publish` 中的 dev.17+a5e1c61。本轮没有覆盖安装、卸载、清数据、修改防火墙或触发听写。
  以下结果属于这两个现装版本，不能作为本分支新补丁已部署的证据。
- **USB 共享基线**：短时开启后约 4 秒观察到 Windows `streaming=true/mode=shared`，关闭后约 1 秒为 false，
  手机 `PhoneAudioService` 退出。第二轮以只在内存采集的 NAudio 探针读取明确指定的 CABLE Output，关闭时 5 秒静音；
  开启后约 3 秒出现非零电平，25 秒采样窗口内持续存在（稳定 RMS 约 0.008，peak 约 0.03–0.04），
  期间切到手机桌面后仍有电平；关闭后的首秒有少量残留样本，随后 4 秒全部静音，服务和接收端会话均退出。
  仅保存每秒电平/采样计数，不保存音频；没有改变默认音频设备。短时后台测试不等于锁屏/Doze 或长时间验收。
- **实际传输与切网**：初始手机、PC 同为一个 /24 子网；后续手机 Wi-Fi 地址变为另一 /24 子网，PC 地址未变。
  手机 `nc` 到 PC HTTPS 8766 的连接建立超时，而 USB `127.0.0.1:8765` 成功；供音时 Windows 只观察到
  8765 回环连接，未观察到 8766 已建立连接。手机显示 1/3 台供音，其余两台离线；只有当前 Windows 的电平独立验证。
  不能由不同网段或一次超时认定必然是防火墙，也没有证明另外两台电脑故障。
  用户随后确认未主动切网；系统 Wi-Fi 日志记录手机本地时间 17:40:45 断开、17:40:46 自动选网器选择另一个已保存网络、
  17:40:47 重新连上。日志确认自动重连经过，但最初断开的具体原因未定位；没有更改系统自动连接设置。
- **诊断缺口**：健康接口仍持续返回约 6–13 秒的过期诊断。`audio.streaming` 仅代表接收端持有会话，
  不是 PCM 持续到达或 VB-CABLE 有声的证据；本轮用独立电平对照补足了 USB 输出段验证。
  Android 的共享状态回调目前丢失 endpoint 通道信息，应显示 USB/Wi-Fi、控制可达性与音频数据进度，不能仅显示绿色“正在共享”。
  单独一轮只读 Core Audio 分段计时总计约 173 ms，未复现慢诊断，尚不能定位到枚举本身；gate、配置读取等仍待查。
  后续最新采样中 Typeless 报告 Auto-detect/系统默认麦克风、`virtualCableSelected=false`，其物理麦克风阵列会话 active、
  CABLE Output 会话 inactive，与初始读到的配置不同。本轮未修改其设置；实际听写输入源必须另行确认，不能由 VB-CABLE 有声推断听写已使用手机。
- **安装阻点**：现装 APK SHA-256 为 `1567bf6eb95e7c96835ee43498537dd4015a99ab4f420e043e014a21f1cf6c03`，
  安装证书为 `653884d083fef50df1a57d74ca85b1d66904b43e8886bb2cf1f35933224847ef`；当前固定签名 `df3279…`
  及 Windows 默认 debug 签名 `625fd2…` 均不匹配，已知本地签名目录未找到匹配私钥。不得卸载或清数据绕过。
  手机的指令库/快捷键 UI 与 [PR #55](https://github.com/leolemon777/PhoneDeck/pull/55) 一致，但 APK 无提交标识，
  不能证明精确构建提交或构建机器。新候选应先保留该 UI 分支改动并集成本轮连接修复，再使用同渠道签名构建、读回核对。
- **产物与待办**：忽略目录 `outputs/connection-audio-device-20261029/` 保存现装 APK、UI 快照、三组电平统计及临时探针；
  已构建但未部署 Windows 候选（源码 2816e23）。先恢复同网段后独立验收无 USB 的 Wi-Fi，再做多电脑/锁屏/重连矩阵。
  [PR #57](https://github.com/leolemon777/PhoneDeck/pull/57) 的代码提交 2816e23 云端检查已通过；后续仅补充本轮基线证据。

## 2026-10-29 连接与共享麦克风稳定性审计及基础修复（最新状态）

- **范围**：用户反馈发现、配对后断线、假在线无声、多电脑切换、锁屏/切网均有问题，要求整体优化评估。
  完整分析、后续分期和验收矩阵保存于 [连接与共享麦克风稳定性改造方案](design/CONNECTION_AUDIO_RELIABILITY.md)。
  本轮只落地已定位且可自动化验证的基础修复；版本组、协议、音频格式、配对身份和运行安装保持原样。
- **实际运行检查**：Windows 正在运行 `control-center-publish/PhoneDeck.Server.exe`，版本 `1.6.0-dev.17+a5e1c61`，
  已有 10 月 9 日的半开流修复。外层根目录另有旧 EXE。只读健康采样中 6 次诊断全部 stale（年龄约 6.6–12.9 秒），
  HTTP 请求本身 3–136 ms；当时已有 shared 流，不能把过期的 capturing=false 当成实际录音结论。
  已检测 VB-CABLE 和 CABLE Output 配置；当前网络为 Public，当前 EXE 的 Private 阻止规则属于切换网络类型后的隐患。
- **Android 连接**：`ConnectionMonitor` 为网络 reset 与每个独立探测分配代次；超时/中断时释放 waiter，最后等待者离开才取消旧 Future。
  同 Future 的成功结果可同时被首页/服务使用，超时的旧等待者不能覆盖新成功；慢发现也不能倒写新一轮结果。输入 computerId 去重。
  失效批次显式标记 invalidated，首页与共享服务直接丢弃，避免把切网期间的无效空结果当作全部离线并拆掉现有音频流。
- **Android 共享**：重连退避从首个实际写入开始计算，连续写入满 5 秒才复位；间隔超过 1 秒重新计时。
  只取得 OutputStream 不再复位退避。通知和状态分母只统计显式共享组内的现存电脑。
- **Windows 诊断**：`DiagnosticsMonitor.RefreshAsync` 超时不再提前释放互斥 gate；真实 reader 退出后再释放，并处理 Dispose 竞态。
  `VoiceEngineStateProbe` 超过 250 ms 协作预算、扫描不完整或异常时返回 unknown，避免错误生成手机停止凭据。
  同步 COM 仍不能硬取消；保留采样开始时刻，未用改时间戳掩盖慢诊断。
- **验证**：Windows 使用工作区 `.tools/dotnet` SDK 10.0.400，Release build 0 warning/0 error，Server Tests **188/188**。
  Android 使用 JDK 17 和现有 SDK，`assembleDebug`、`testDebugUnitTest`、`lintDebug` 通过，**55/55** 测试，lint **0 error/43 warning**。
  回归覆盖超时释放、共享探测两个成功消费者、单等待者退出、reset、慢发现迟到、重复设备、稳定写入退避、诊断串行与 unknown。
  Windows TRX 保存于 ignored 的 `outputs/connection-audio-stability/windows/`；Android 报告在标准 build 目录。
- **未完成及下一步**：普通健康探测失败仍可能删除 shared sink；取得 OutputStream 仍不等于接收端确认；手机侧写入看门狗、
  输出设备故障上报、15 秒退避/零目标停采协调、统一网络生命周期、分段自检和单一部署入口进入后续实施。
  审计开始时无 ADB 设备，未覆盖安装 APK/EXE，未修改防火墙；之后接入手机的现装版本基线见上方记录，新补丁仍未真机部署。
  先完成上述状态与恢复改造，再执行 20 轮开始/停止、1/2/3 电脑共享、2 小时锁屏及 8 小时运行矩阵。
- **分支**：`agent/connection-mic-stability-audit` 基于 `agent/mac-audio-stall-timeout`（a5e1c61，现有 PR #53 尚未合入 main），
  保留既有半开流修复；后续草稿 PR 以该分支为 base，避免把旧补丁重复列为本轮修改。

## 2026-10-19 上传当前 Android 界面与快捷指令更新（最新状态）

- **范围**：整理 `PhoneDeck手机键盘项目` 中既有的 11 个 Android 文件改动，沿用 `agent/shortcut-panel-common-keys` 分支；不包含其他工作区的未提交修改。
- **行为**：四套浅深外观及旧主题迁移；首页最多八个常用指令、底部斜杠指令栏、统一编辑状态；图标拖动改为插入调序，新增/编辑/隐藏或删除与短时撤销；编辑器增加快捷键和斜杠预设；设置及编辑页支持边缘右滑返回，浮层支持系统背景模糊。
- **配置**：新增默认斜杠指令 `slashPlan/slashGoal/slashCompact/slashClear` 并迁移已有配置；旧 agent ID 继续停用，配置 schemaVersion 与主线版本号保持不变。README 中英文与规格顶部已同步当前状态。
- **验证**：本机 JDK 17 / Android SDK：`:app:assembleDebug`、`:app:testDebugUnitTest`（46/46）、`:app:lintDebug` 通过（43 项警告）；Windows 接收端 Release 构建及测试（183/183）、macOS 接收端在 Windows 上跨平台构建及测试（50/50）通过。本次未安装或操作真实手机/Mac，10 月 18 日的旧验证不能代替今天 UI 改动的设备验收。
- **GitHub**：源码提交 `6e034b4` 已推送，[PR #55](https://github.com/leolemon777/PhoneDeck/pull/55) 面向 main，包含尚未合入的快捷键改动与 #53 音频流回收修复。按用户要求删除 beta.1、beta.2 的 5 个旧 APK/ZIP；回读确认旧包已移除、beta.3 的 5 个资产及独立 Desktop 草稿的 20 个资产 ID/大小/摘要均未变。Release 说明、标签和校验记录保留；操作前后元数据存于 ignored 的 `outputs/github-old-installers-20261019/`。
- **待办**：真机检查首页/面板/指令栏拖动、编辑退出、隐藏删除与撤销、预设保存、旧主题迁移、边缘返回和浮层；公开 APK 需另行升版、确认签名并完成发布验收。

## 2026-10-18 默认快捷键面板改为通用编辑键（最新状态）

- **需求**：用户要求把默认面板顶部的 Agent 按钮（打断、接受全部等）换成复制、粘贴、delete、backspace 这类通用编辑键；
  随后因「方向键一次挪一位太慢」追加快速导航组。
- **源码**（仅 Android，分支 `agent/shortcut-panel-common-keys`）：`ShortcutConfigRepository.defaults()` 移除 7 个 agent 默认按钮，
  新增「删除」（DELETE）与 8 个快速编辑键：按词左移/右移（CTRL+LEFT/RIGHT）、行首/行尾（HOME/END）、文首/文末（CTRL+HOME/END）、
  删前词/删后词（CTRL+BACKSPACE/DELETE）；`mergeAgentDefaults` 替换为 `migrateBuiltinButtons`：
  加载旧配置时移除已停用的 agent 按钮 ID（不再自动补回），并把新引入的内置按钮合并进已有配置，
  用户手动删过的其他默认按钮不会被强行加回。`isRepeatableKey` 放开按词移动/删词组合键的长按连发（`REPEATABLE_CHORDS`，
  仅协议 v2 的 keyChord 路径；v1 旧协议连发仍只支持单键）。`MainActivity.triggerConfiguredGoal` 在配置中找不到 `agentGoal` 时
  退回内置 `/goal` 文本动作（`GOAL_FALLBACK`），语音区 Goal 按钮不再依赖面板配置。
- **拖拽调位免进编辑模式**（同分支追加）：网格按钮不再依赖系统长按（真机微动即取消、手势退化为滚动），
  改为 `TouchFeedback.installHoldable` 自管按住计时——按满长按时长即浮起拖动（容忍手指微动），
  连发键按住连发中滑出按钮自动停止连发转为拖动，退格按住仍是全部删除；水平为主的移动预先阻止父容器
  （ScrollView）拦截，竖向移动保持面板正常滚动；未按住即松手仍为点按发送。落点换位沿用既有
  `handleGridDrag`/`swapGridButtons`，编辑模式行为不变；另加 adb 调试入口
  `am start --ez open_shortcut_panel true` 直开面板。
- **「快捷键与布局」成为集中管理入口**（同分支追加）：用户要求在该界面直接长按拖动、右滑删除并把全部自定义操作集中到一处。
  `ShortcutSettingsActivity` 卡片行改用 `TouchFeedback.installHoldable`（与面板同款抗微动手势，长按浮起拖动、
  插入式换位沿用 `moveBefore`）；左侧 ☰ 改为 `installDragHandle` 拖动把手（按下即锁定事件流，滑动或按满即拖，
  点按仍保留上移/下移对话框作精确/无障碍后备）；点卡片主体直接进编辑器（原文字区点击归并到行）；新增
  「导出配置 / 导入配置」（与 SettingsActivity 同款 SAF 逻辑，导入成功即刷新）；**右滑卡片**：内置按钮隐藏、
  自定义按钮删除，卡片跟手平移超过 88dp 提交，底部悬浮撤销条 4.5 秒内可整份还原快照；编辑器文本指令标签由
  「AI Agent 文本指令」改为「文本指令（以 / 开头会进入首页指令栏）」。MainActivity 调试入口增加
  `open_shortcut_settings` extra。
- **验证**：本机（Windows，`E:\Android` 的 JDK17/SDK）`:app:assembleDebug`、`:app:testDebugUnitTest` 46/46、
  `:app:lintDebug` 全部通过。**已装到作者 Samsung 真机**：因旧版为 Mac 调试签名，卸载前用 `run-as` 备份应用数据
  （留档 `工作区/artifacts/phonedeck-backup-2026-10-18.tgz`），重装（本机签名）后恢复，配对保留并完成「升级为独立凭据」；
  补授附近设备与麦克风权限；旧配置迁移后真机读回验证：19 按钮（无 agent、含删除）。第二版覆盖安装后真机读回验证：
  27 按钮（8 个快速编辑键已合并）。**拖拽已真机自动化验证**（logcat + 配置读回）：面板按住后拖动换位、一气呵成横扫
  中途浮起拖动、连发滑出转拖动、竖向滚动不破坏、单击发送不破坏、退格按住全删且滑动不误拖，共 6 项全过；
  设置页卡片长按拖动插入换位、☰ 一次滑动即拖、点卡片打开编辑器、底部导入导出按钮存在、右滑内置按钮隐藏并可撤销、
  右滑后拖动仍正常，共 7 项全过（测试期间向电脑发送过少量真实按键：Ctrl+S/Ctrl+X/DELETE/一次全删；测试弄乱的
  按钮顺序与误隐藏的复制已还原）。**未在真机验证**：Goal 回退发送路径、人手指感（抖动/边缘情形）、
  设置页导入导出的实际文件往返、自定义按钮右滑删除（逻辑与内置隐藏同路径）。
- **待办**：真机走查长按连发与 Goal 回退；版本号未动（Android 仍 dev.22/code28），正式发布前需按
  `release-versions.json` + `Assert-ReleaseVersions.ps1 -Sync` 升版并走发布流程；注意真机现为本机签名，
  后续安装 Mac 签名的官方包需再次备份恢复或统一签名。

## 2026-10-09 半开音频长流占用接收端导致听写全部失败（最新状态）

- **现象**：作者 Samsung + Apple Silicon Mac，连接与状态全部正常，但每次点语音都无字；手机日志为
  `/api/dictation/start rejected via Wi-Fi +3.4s: HTTP 409 音频会话不存在或已断开`。
- **根因**：共享麦克风长流在手机休眠/断网/进程重启后成为半开连接（FIN 未到达电脑），Mac `/api/diagnostics` 仍显示
  `streaming: true, mode: shared`，但该 TCP 连接已无新增字节，手机侧也已无此套接字。接收端只有一个音频槽且读取无超时，
  新的受管流被立即以冲突拒绝，`dictation/start` 等待 3 s 后 409。Kestrel 默认请求体速率限制没有回收该连接。
- **修复**：Mac 与 Windows 音频桥每次读取重新计时，连续 5 s（`DefaultStallTimeoutMs`）无任何字节即判定断流：
  排空已收到的 PCM、释放会话，端点抛 `AudioStreamStalledException` 后中止连接。手机端供音期间至少每 100 ms 写入一次
  （暂停时写静音保活），正常会话不会触发。协议与手机端未改。
- **验证**：Mac Release 构建与测试 50/50（含新增停滞释放、持续供音不误判两项）；Windows Server 在 Mac 上交叉构建 0 错误，
  Windows 测试因 `win-x64` 运行时标识无法在 Mac 加载，以 PR CI 为准。真机：重启旧接收端清除幽灵会话后听写恢复并出字；
  作者 Mac 已安装本分支构建的 2.0.0-dev.4 lite（ad-hoc 重签后需删掉并重新添加辅助功能项），听写出字已确认。
  旧安装备份在 `~/Library/Application Support/PhoneDeck/backups/`。
- **未验证**：真机上“共享麦克风中途锁屏/断网后 5 s 内自动恢复”尚未复现验证；Windows 修复未在 Windows 实机运行。
- **待办**：真机复现休眠/断网场景确认自动恢复；Windows 实机验证。

## 2026-10-07 GitHub Release 中英双语（最新状态）

- **范围**：用户要求仅补齐 GitHub 中英文。`README.md` 与 `README.en.md` 已提供两种语言；本次为
  `v1.6.0-beta.3` Release 补充完整英文说明并采用中英标题。发布说明留档于 [V1_6_0_BETA_3.md](release/V1_6_0_BETA_3.md)。
- **内容**：保留原中文正文，英文对应项目初衷、更新、下载/安装、签名渠道、验证和未验证范围；技术预览状态继续保留。
- **验证**：通过 GitHub API 回读，发布标题与正文和本地留档一致；Release ID、标签、目标、首次发布时间与 Pre-release 状态一致。
  五个下载资产的 ID、文件名、大小、SHA-256 与更新时间均未变化。暂存文档通过 `git diff --cached --check`。
  本次仅修改发布文字与文档，没有重新构建或替换公开下载包，也没有新增真机验收；PR 自动化检查另计。
- **CI 补充**：[首轮 PR CI](https://github.com/leolemon777/PhoneDeck/actions/runs/37609907482) 的 Mac 测试
  `SharedReconnectTakesOverButManagedStillConflicts` 在 `Assert.IsTrue(first.IsCompleted)` 失败（47/48）；
  测试未等待旧流任务完成就断言，存在时序敏感性。音频源码和测试未改；后续检查结果以 [PR #51](https://github.com/leolemon777/PhoneDeck/pull/51) 为准。
- **待办**：单独修正共享重连测试的任务同步；继续执行下方开源收尾记录中的外部干净安装、多电脑同时共享、长时间异常恢复、输入法/机型矩阵与正式签名等验证。

## 2026-10-07 开源收尾与 v1.6.0-beta.3（最新状态）

- **源码**：#49 横屏系统栏/挖孔留白与走查记录已合入 main。当前批次为 Android dev.22/code28、Windows dev.17/sequence29、Mac dev.4/bundle3；
  用版本描述 + `Assert-ReleaseVersions.ps1 -Sync` 同步所有主线字段。独立 Desktop alpha/code4 保持原路线；UI 预览为 dev.22-ui-preview.1/code29。
- **文档**：中英文 README 增加节省麦克风/耳机硬件费用的初衷与 LINUX DO 社区链接；支持矩阵、AGENTS、架构、构建说明与引擎设置指南
  统一到附近确认、逐手机撤销、.NET 10、Mac 精简版和已有真机记录。保留日期式历史，旧缺口不再当作当前状态。
- **依赖/声明**：删除 WinForms 托盘已无调用的 QRCoder 引用并更新锁；Windows Server 与 Mac full 的网页依赖继续保留。
  更新直接/传递依赖清单，附上上游许可证文本与来源哈希；发布包保留 .NET 运行时自身的许可/第三方声明。
- **验证**：本机 Android assembleDebug、testDebugUnitTest（46/46）、lintDebug 通过；Mac Release 测试 48/48；
  版本一致性与 60 项纯数据检查、契约 C1–C7（106 个 JSON、36 有效/47 无效样本）全部通过。版本纯数据脚本在 Mac 需显式 TEMP 与 pwsh PATH；
  首次缺少 TEMP 的环境错误已在隔离目录重跑通过。Windows 特有测试与 B03 等以本批 PR 的实际 CI job 为准，不能使用 Mac 上已知的平台差异失败代替 Windows 结果。
- **分发**：[v1.6.0-beta.3](https://github.com/leolemon777/PhoneDeck/releases/tag/v1.6.0-beta.3) 使用新的技术预览标签；
  APK 沿用 beta.2 的开发机调试证书，Windows 为自包含双 EXE ZIP，Mac 为 arm64 lite/ad-hoc ZIP。最终源码提交、版本、证书、测试与哈希
  记录在该批 Release 的 `BUILD_PROVENANCE.json` / `SHA256SUMS.txt`；原 beta.2 资产不替换，本批不进入签名统一更新渠道，也不自动安装到作者设备。
- **旧 PR**：#2 的整套旧首页/Agent 同步已被后续决策取代，不整体合并。当前实现已有安全 SendInput、断流清理和按需预热；
  旧诊断日志落盘、设备 ID 缓存与额外标点热键别名尚未迁入，保留分支差异供以后单独评估，不声明全部旧提交已合并。7 个 Dependabot 大版本升级继续独立审查。
- **待办**：外部用户干净安装/升级/卸载；同一手机多电脑同时共享与长时间异常恢复；翻译/问答、其他输入法/机型、Intel、字体缩放/读屏、
  Windows 高 DPI/开机启动；长期正式签名、Mac 公证与 Windows 精简编译。以前的设备走查不等于本批字节的新安装验收。

## 2026-10-07 v1.6.0-beta.2 发布与真机走查（最新状态）

- **发布**：[v1.6.0-beta.2](https://github.com/leolemon777/PhoneDeck/releases/tag/v1.6.0-beta.2)（Pre-release，标签指向 b03a828）：
  调试签名 APK（`com.codex.phonedeck`，签名 SHA-256 `ba44…061f`）、Windows x64 zip（Server + ControlCenter 自包含单文件、
  防火墙脚本、`INSTALL.txt`）、macOS arm64 zip（原生精简版 ad-hoc 签名、`INSTALL.txt`）、`SHA256SUMS.txt`。匿名下载与校验已确认。
  构建产物在 ignored 的 `outputs/release-v1.6.0-beta.2/`。
- **走查**：深色待机/录音/共享正常（录音长条珊瑚红配深字）；关掉 Mac 接收端后滑到 Mac 卡片显示「这台电脑离线」、长条改浅底浅字、
  点按重试切回；横屏左栏卡片 + 右栏说话区正常。
- **修复**：横屏时三星把内容延伸到状态栏下，标题与状态栏重叠——根布局按系统栏/挖孔 inset 留白（竖屏为 0，已确认不变）；横屏长条上方加间距。
- **记录**：切到共享模式时电脑卡片多出「加入共享组」按钮，卡片变高、下方内容下移一点，未改。
- **待办**：翻译/问答逐项实测；其他品牌手机；正式签名与 Mac 公证；Windows 原生精简编译。

## 2026-10-07 真机状态：单一 App、三台电脑（最新状态）

- **“又不能说话”的原因**：手机同时装了正式包 `com.codex.phonedeck`（15:40 由 Windows 侧测试安装）与预览包
  `.dialoguepreview`。正式包开着共享麦克风常驻占用麦克风并向电脑推流，预览包发起听写时电脑报 409「手机音频会话不存在」。
  非代码回归；排查方法：`dumpsys activity services` 看 `PhoneAudioService` 属于哪个包、接收端 `audio.mode=shared`。
- **处理**：按用户要求卸载旧正式包（预览包同时被用户手动删除），从 main（be34085）装 Debug 包 `com.codex.phonedeck`（显示名「言渡」，
  本机 debug 签名）作为唯一 App；经附近连接重新配对 Mac 与 Windows，用户实测听写正常。
- **注意**：此 Debug 包与将来正式签名包签名不同，正式发布前需卸载重装；同时装多个包名会再次争用麦克风。
- **待办**：发布预览版（APK + Windows zip + Mac zip）；横屏/深色真机走查；离线电脑卡片文案实机确认。

## 2026-10-07 电脑卡片轮播：按页翻、停哪台是哪台（最新状态）

- 用户反馈卡片选择时跳动。录屏分析 PR #45（单步翻页 + 点按切换）后仍有两处：系统惯性先甩过头再被拉回；滑到别的卡片后
  中部仍是原电脑、要再点一次才切换。本分支在 #45 之上：新增 `CardPager`（自己按距离/速度决定一页，禁用惯性；焦点变化不自动滚动；
  重建后在布局阶段定位，避免闪回第一张；滑动动画结束才通知选中）。停稳即确认切换（目标仍须新电脑确认）；离线/没连上/附近卡片
  只改中部文案并禁用说话长条，不弹回；说话中锁住轮播。
- **验证**：Android 构建/单元测试/lint 通过；Samsung 录屏逐帧确认 Mac↔Windows 往返平滑、无回拽与闪回，附近卡片显示「连接新电脑」。
- **未验证**：离线电脑卡片与“没连上”文案的实机效果（当时两台都在线）、横屏、读屏。
- **仍在**：Mac 卡片偶尔显示「配对已失效」——手机存的逐手机凭据 Mac 不认识，需重新配对（见上一条）。

## 2026-10-06 长条配色与 README 截图（最新状态）

- 长条“灰掉”根因：成功闪烁在按钮仍忙碌时启动，按 45% 透明度收尾，按钮恢复后又被动画拉回灰色。改为先解除忙碌再闪，
  动画结束按当时状态复位；录音中长条红色（深色配色自动换深字）、共享中浅绿。已装 Samsung 实机确认。
- README 三张截图换成实机：待机、正在听写、共享中。为避免公开个人主机名，手机上把 1 号电脑显示名改为「MacBook Air」
  （只改手机显示名，留空可恢复）。
- **发现**：USB 连接时电脑卡片偶尔闪现「配对已失效 · 长按重新配对」，随后恢复“在线”，待查（疑为 Wi-Fi 凭据探测偶发 401）。

## 2026-10-06 首页底部「按住 说话」长条（最新状态）

- `RoundVoiceButton` 增加条形模式（话筒图形 + 文字居中）；`MainActivity` 对话白首页把原圆形话筒移到 footer 首位，
  下面是指令栏、说话方式；中部去掉话筒，声音条加宽为波形。长条文字随按住/点击/共享与状态变化。
- **验证**：Android 构建/单元测试/lint 通过；Samsung 安装 uiPreview（`.dialoguepreview`），点击/按住/共享三种待机外观正确，
  长条位于约 75%–81% 屏高。按住时 Mac 因辅助功能未授权拒绝开始，红色「松开 结束」录音态未能实机看到。
- **修复（同分支）**：Mac 接收端 150 ms 采集缓存不报样本年龄，开始确认后的首个快照仍是“未采集”，手机误判电脑已停止、
  0.3 s 内自行结束（实机日志）。手机 `RemoteStopPolicy` 开始确认后 300 ms 内不采信此类样本（已装机生效）；Mac 端改为会话变化即
  重采样并报 `ageMs`（只在源码，未重装，避免辅助功能需重新授权）。长条不再半透明“灰掉”，忙碌用文字表达。
- **实机验证**：用户在 Samsung + 本机 Mac（辅助功能已授权）测试点击/按住听写，确认不再自行停止、文字正常输入。
- **未验证**：横屏、深色及其他配色真机效果。README 截图仍是旧居中话筒，待更新。

## 2026-10-06 开源准备：README 重写与合入 main（最新状态）

- README 改为面向用户：一句话介绍、三张当前界面截图（模拟器演示数据）、准备清单、Windows/Mac/手机安装、真机验证表、隐私、
  常见问题、构建。原日期式开发记录不再放 README（历史在本文件和 git）。新增 `README.en.md`。`docs/release/KNOWN_ISSUES.md`
  按当前状态重写（16 项）。
- 17 个串联草稿 PR（#24→#41）整体经 #41 合入 main；`agent/phone-managed-desktop` 上未进入链条的 0a15ac8（旧状态窗配色）
  已被新墨白托盘取代，未合入。
- **待办**：Mac 辅助功能授权后跑通听写/翻译/问答；Windows 实机跑新托盘与附近连接；之后出预览版 Release（APK + Windows zip + Mac zip）。

## 2026-10-06 仓库整理（最新状态）

- **文档分类**：`docs/` 根目录只留 HANDOFF / ARCHITECTURE / BUILD_PIPELINE，其余移入 `guides/`（安装部署使用）、`design/`、
  `release/`、`archive/`（已取代的历史记录，含扫码配对指南），目录见 `docs/README.md`。仓库内全部引用（README、AGENTS、规格、
  contracts、脚本、源码注释）已同步，Markdown 相对链接检查 0 失效；`build-desktop.ps1` 复制路径已改。
- **删除**：`work/phone-deck` 根目录 8 张未被引用的 1.5.0 旧截图、`design/` 两张未用 aether 图标、`android/artwork` 旧
  PhoneDeck 图标；README 两张截图移到 `docs/images/`。死代码：Android `typelessModeLabel`、Mac `SendModifierOnly`、
  Windows `VoiceEngineSettings.Save` 与 `VoiceEngineConfigRequest`。
- **本地（不入 Git）**：清掉 bin/obj/Gradle 构建缓存；把旧 `outputs/*` 评审产物、`work/phone-deck/dist`、未用的 .NET 8 SDK、
  已解压的 JDK / cmdline-tools / scrcpy 安装包、Gradle 守护日志、旧 `work/tools/phonedeck-mac` 启动器移入废纸篓（约 3 GB，可恢复；
  含旧 `outputs/device-acceptance-20261004/data` 副本，现用数据在 `~/Library/Application Support/PhoneDeck`）。`outputs/` 只留
  `windows-receiver-20261006`（安装包）与 `android-home-cards`（截图）。
- **下线 Agent 指令同步**（用户确认）：删 Windows `/api/config/agent-shortcuts`、`AgentShortcutSettings` 及其测试，删手机端
  `applyAgentOverrides` 与同步记录；手机 Agent 按钮仍作为本地快捷键。另把 Android 模拟器、系统镜像和 PWA 测试浏览器移入废纸篓
  （约 4.4 GB），`work/tools` 现约 3.7 GB；Android 调试签名用 `~/.android/debug.keystore`，不受影响。
- **验证**：清缓存后全量重建。Android assembleDebug / 单元测试 / lint 通过；Mac 测试 48/48；Windows 测试 179/183（同 4 项 macOS
  基线失败）；ControlCenter 交叉编译 0 警告；`contracts/tools/validate.py` 全部通过。

## 2026-10-06 电脑端墨白界面（最新状态）

- 设计稿在 Android UI 设计画布最下两行（Windows 托盘与确认、Mac 本机状态页）；决策见规格顶部同日条目。
- **验证**：Mac 测试 48/48；Windows 179/183（同 4 项 macOS 基线失败）；Windows Server 与 ControlCenter 交叉编译 0 错误 0 警告；
  Android 构建/测试/lint 通过并安装到 Samsung。Mac 原生版实测：状态页深浅色与手机宽度排版、`/api/admin/presence` 识别
  `SM-G9880 · USB`、根路径跳转；连接请求卡用浏览器内模拟数据验证渲染与转义（未再触发真实请求，避免系统确认框被误点）。
- **发现**：用户 Typeless 麦克风原为“Auto-detect（MacBook Air 麦克风）”，状态页提示后已改为 BlackHole；辅助功能仍未授权。
- **未验证**：Windows 托盘新窗口在 Windows 实机的显示与 DPI 缩放、开机启动开关；`AXIsProcessTrustedWithOptions` 弹框效果
  （由 Claude 进程启动时归属不同）。ad-hoc 签名每次重建会改变 cdhash，辅助功能授权可能需要重新勾选。

## 2026-10-06 Mac 原生精简接收端（最新状态）

- 决策、范围与数据见规格顶部同日条目。新增文件：`shared/Receiver/ReceiverJsonContexts.cs`、`ReceiverApiModels.cs`、
  `macos/PhoneDeck.Receiver/MacJsonContexts.cs`；构建脚本加 `lite|full`。
- **验证**：Mac 测试 48/48（新增首次探测回归用例）；Windows 测试 179/183（同样 4 项 macOS 基线失败，另 2 项快照测试改为
  与生产相同的 Web 序列化）；Windows Server/ControlCenter 交叉编译 0 错误；Android 单元测试通过。原生版功能实测见规格。
- **本机部署**：`~/Applications/PhoneDeck Receiver.app`（ad-hoc 签名，Bundle ID `com.codex.phonedeck.receiver`）；接收端数据
  已复制到默认目录 `~/Library/Application Support/PhoneDeck`（原 `outputs/device-acceptance-20261004/data` 保留），电脑身份不变。
  当前由 Claude 进程直接运行，日志 `~/Library/Logs/PhoneDeckReceiver.log`；从 Claude 的 shell `open` 该 App 失败（-10810）。
- **待用户**：双击该 App 启动并在“辅助功能”授权（新二进制需重新授权，否则按键/输入法快捷键无效）。
- **未验证**：原生版真实听写/翻译/问答（需辅助功能授权）、mDNS、x64 原生构建、Windows 原生编译。

## 2026-10-06 电脑端资源占用（最新状态）

- 决策与数据见规格顶部同日条目。改动：`Receiver.Core.props` 运行时设置；Mac `MacPhoneAudioBridge`（按需预热、空闲回收、探测缓存）、
  `MacTypelessConfiguration`（按文件变化缓存）、`Program.cs`（前台头判定、采集状态缓存）、`UsbWatchdog`；Windows `PhoneAudioBridge`
  （按需预热、空闲回收，用 streamGate 判断无流）、`Program.cs`（前台头）、`UsbWatchdog`；Android 请求带 `X-PhoneDeck-Foreground`。
- **验证**：Android 构建/测试/lint 通过；Mac 接收端测试 47/47；Windows 测试 179/183（同样 4 项 macOS 基线失败）；Windows Server
  交叉编译 0 错误。本机 Mac 实测前台→后台→空闲 90 秒后日志出现“关闭常驻 BlackHole 输出”，重新打开 App 立即预热。
- **未验证**：Windows 实机资源占用与按需预热；按需预热后第一句话的启动延迟（输出已在前台预热，理论不变）未用秒表复测。

## 2026-10-06 同一 Wi-Fi 免扫码连接与手机端精简（最新状态）

- 同分支 `agent/android-home-cards`。协议与决策见规格顶部同日条目。
- **接收端（Receiver.Core）**：`PairingWindowManager.TryBeginNearbyRequest/FinishNearby/NearbyCheckCode`，
  `/api/lan/pair/request`；Windows/Mac `Program.cs` 鉴权旁路加入该路径；`MacNearbyPrompt` 弹系统确认框；
  Windows `ReceiverTray` 后台检查并弹框；管理页文案与转义。
- **Android**：删除 `QrPairingClient`、zxing、androidx 占位类；新增 `NearbyPairingClient`、`PhoneDeckHttp.fetchCertificateSha256`、
  `LanDiscoveryClient.queryHost` 与平台字段；首页附近卡片、添加电脑说明/输入地址、长按“重新配对”。
- **验证**：Android assemble + 单元测试 + lint 通过；Mac 接收端测试 47/47；Windows 测试 179/183，失败的 4 项
  （凭据文件只读与 rotate 限速）在未改动的基线提交上于 macOS 同样失败，属平台差异；Windows ControlCenter/Server
  以 `EnableWindowsTargeting` 交叉编译 0 错误。本机 Mac 接收端实测：curl 提交附近请求 → 系统确认框出现、管理页显示
  校验码（与手机公式对真实证书计算一致）→ 拒绝返回 403、对话框自动关闭。Samsung 实测：附近卡片显示同网段
  Windows 电脑「往里走的COMPUTE」（未点击连接）；APK 561 KB、PSS 约 83 MB；“配对已失效”误报修复后恢复为在线。
- **未验证**：手机点附近卡片到电脑点允许的完整闭环（手机与本机 Mac 不在同一网段，且那台 Windows 是旧接收端）；
  Windows 托盘弹框未在 Windows 实机运行；输入地址路径未实测。
- **本机环境**：Mac 接收端以本分支 Release 重启，数据目录 `outputs/device-acceptance-20261004/data`，已开 USB 恢复与
  局域网发现（原设置备份为 `server-settings.json.bak-20261006`）。由 Claude 进程启动时提示“辅助功能未授权”，
  键盘输入需用户在终端启动接收端或给对应进程授权。

## 2026-10-05 Android 首页：方案二电脑大卡轮播（最新状态）

- 分支 `agent/android-home-cards`（PR #41），基于 `agent/multi-pc`。先实现方向 A 卡片列表，随后按用户在设计画布确认的
  方案二重写默认首页（`center`），配色先用墨白。改动在 `MainActivity`（轮播、卡内模式、指令栏、“刚刚”、状态胶囊、
  竖横屏组合）与 `DeckIconView`（笔记本、加号、翻译、问答、斜杠图标）；其他布局、主题、协议与会话逻辑未改。决策见规格顶部。
- **修复 PR #40 的启动崩溃**：`TargetDeviceManager.get()` 递归，已在 `agent/multi-pc` 单独修复并合入。
- **验证**：Android assemble + 单元测试 + lint 通过（0 error）。模拟器（`yandu-phone-ui`，API 34）：浅色/深色、竖屏/横屏、
  共享模式、指令面板无崩溃。在线状态、卡内模式切换、滑动切换和说话中外观是在本地临时注入假在线状态后截图的，
  注入代码已删除、未提交。截图在 ignored `outputs/android-home-cards/`。期间修复：`lanTargets` 用空 ID 查询崩溃、
  方式切换条被裁。
- **扫码崩溃（既有问题）**：zxing-android-embedded 4.3.0 运行时调用 androidx `ContextCompat`/`ActivityCompat`，但 POM
  未声明依赖、本项目 `useAndroidX=false`，打开扫码页即崩溃。新增 `app/src/main/java/androidx/core/...` 两个转发类修复；
  以后若引入真正的 androidx.core 需删除它们。已在 Samsung 上确认扫码页能打开到相机权限弹窗。
- **共享麦克风空组**：共享只发给共享组，新配对不自动入组；组为空时开启会静默等待 15 秒后自动停止。现在开启时若组为空，
  先弹出勾选框（默认勾选当前电脑），确认后才入组并开启；共享模式下未入组的当前电脑卡片显示“加入共享组”按钮。
  已在 Samsung + 本机 Mac 接收端（USB）验证：确认后 Mac `audio.streaming=true, mode=shared` 持续 16 秒以上，手动停止后归零。
- **中部留白**：真机上“刚刚”在进程重启后清空，中部只剩话筒。新增“常用”4 键行（取快捷键配置顺序）、“刚刚”改为存入
  `PhoneDeckSettings.recent_actions`（仅名称/目标/时间）、高屏话筒 148dp。模拟器竖横屏已截图；真机已安装，锁屏未截图。
- **八套配色**：按用户要求删除旧四色主题，换成设计稿的 8 套（墨白/暖纸/松绿/淡紫/陶土/雾蓝/墨白深色/极夜），旧 ID 迁移到
  最接近的新配色，见 `docs/design/UI_REFRESH.md`。模拟器八套首页截图与 `ocean_light→mist` 迁移已检查。
- **真机**：`.dialoguepreview`（言渡·对话白，本机 `~/.android/debug.keystore` 签名）已覆盖安装到 Samsung，首页正常显示。
- **未验证**：真实在线电脑上的听写/翻译/问答启动与“刚刚”记录、真实切换确认、真机滑动手感、字体缩放与读屏顺序。
  测试时 Samsung 手机通过 USB 连着，未向其安装任何包。
- **待办**：真机安装需用户选择渠道（`.preview` 签名不在本机）；其他配色移植；方案二的启动中、电脑未确认、长按管理与
  指令面板样式细化。

## 2026-10-05 多电脑连接与 Receiver.Core

- 分支 `agent/multi-pc`，基于 `agent/voice-latency`（PR #39）。范围：一台手机多台电脑、多手机隔离、Mac 与 Windows 接收端能力对齐；
  版本号、发布清单与签名渠道未改。决策见规格顶部同日条目，结构见 ARCHITECTURE。
- **Android**：`ConnectionMonitor` 并行探测 + 单台退避（2/4/8/15 s）+ 共享发现 + 结果复用；`TargetDeviceManager` 单例、
  满员拒绝（10 台）、地址上限 6、最近在线刷新、本地重命名/排序；切换目标先实时确认；共享供音两帧一包、音量进程内回调、
  多电脑状态汇总；managed 会话用 `/api/events` 长轮询（404 回退）；配对失效提示优先扫码；删除未使用的
  `VoiceSessionCoordinator`、`AgentSyncManager`。
- **接收端**：新建 `work/phone-deck/shared/Receiver`（`Receiver.Core.props`），从 Windows 挪入 10 个共用文件并删除 Mac 的 3 个
  分叉副本；`NativePairingEndpoints`（含本机管理页 `/admin/pairing`）、`HealthEvents`（`healthEventsV1`）、
  `DesktopConfigurationCore` 为新增共用代码。Windows/Mac 停止听写校验所属手机，健康响应只向所属手机返回会话字段。
- **macOS 新增**：逐手机凭据与扫码配对、单台撤销即断流、旧令牌升级/应急撤销、mDNS、8765 来源防护、会话租约与墓碑、
  `phoneManagedSettingsV1`（输入法/快捷键热应用、USB 恢复与发现开关、LaunchAgent 登录启动）。Mac 锁文件新增 mDNS 依赖链（与 Windows 同版本）。
- **PWA**：网关快照附带各附加电脑的手机入口；主电脑离线 6 秒后提示并可打开备用入口（https、不同来源、固定 `/phone/`）。
- **验证（本机 macOS）**：
  - Android assemble + 单元测试 43/43（新增 `MultiComputerTest` 7 项）+ lint 0 error / 43 warning（与改动前相同）。
  - Windows Server Release 构建通过；测试（osx 运行时）174/178，失败的仍是改动前那 4 项（文件权限/计时宿主差异），新增 7 项通过；两个 lock 已还原未提交。
  - macOS Receiver 构建通过，测试 47/47（新增 8 项；新增 `TestDataDirectory` 让测试使用临时数据目录）。
  - Desktop 测试 64 通过 / 1 跳过（新增 1 项）；PWA `node --test` 54/54（新增 1 项）；`contracts/tools/validate.py` 全部通过；`git diff --check` 通过。
  - 测试过程中曾在 `~/Library/Application Support/PhoneDeck` 生成两个模板文件（该目录此前不存在），已删除并加隔离。
- **未在真实设备验证**：多台真实电脑并行探测与切换确认、5 台电脑共享供音、多手机互斥、Mac 扫码配对/撤销/集中设置/登录启动、
  mDNS 在 Mac 上的广播、`/api/events` 在真实网络中的长连接表现、PWA 备用入口跳转与再配对。
- **未完成 / 待办**：MainActivity 的语音会话状态尚未拆成独立控制器（风险较高，需真机回归后再做）；后台在线探测仍为 2 秒，
  未随事件通道放宽；Mac 不参与 `fleetUpdatesV1`（按 0.21 节）；在 Windows 复跑全部测试。

## 2026-10-05 语音传输延迟优化

- 分支 `agent/voice-latency`，基于 `codex/android-dialogue-ui`（`290690c`），开始时工作树干净。范围：语音延迟与流畅度，
  只改源码、测试、契约和文档；版本号、发布清单、签名渠道均未改，48 kHz / PCM16 / mono 基线不变。决策摘要见
  规格顶部同日条目，结构见 ARCHITECTURE。
- **接收端（Windows + Mac）**：放行 pre-roll 时裁掉开口前静音（保留 150 ms）；积压超过目标时只跳过静音块
  （共用 `shared/Audio/PcmLatency.cs`）；VB-CABLE / BlackHole 输出常驻（`PHONEDECK_WARM_AUDIO=0` 关闭），
  Windows 取消 250 ms 预热等待、Mac 引擎与音频建连并行；同一所有者的 shared 会话断线重连直接接管；
  WASAPI 缓冲 30 ms；GC `SustainedLowLatency`；Mac 渲染回调改为无锁环形缓冲；尾音时长可用
  `PHONEDECK_OUTPUT_TAIL_MS` 调整。
- **电脑端停止同步**：Windows 旧接收端新增 `phoneStopV1`（凭据按 ClientId 返回、60 秒、仅内存）；会话期间诊断
  250 ms 刷新并订阅 Core Audio 采集会话事件；连续两次未采集才写凭据；本机停止先写凭据再收尾。Mac 声明同一
  能力并在本机停止时写凭据。契约 `definitions`/`health` schema 与降级矩阵已登记，`contracts/tools/validate.py` 全部通过。
- **Android**：证书固定连接 `TCP_NODELAY`；采音/发送线程音频优先级；点击模式按下即预创建 AudioRecord
  （不录音、5 s 过期）并预热两条连接；managed 会话开始采音即提示“可以说话”；共享队列 240 ms 且优先丢静音。
- **PWA**：请求 48 kHz AudioContext；发送容忍 1 s 卡顿；启动缓存满时先丢静音（managed 仍取消、shared 丢最旧）。
- **测量工具**：`scripts/performance/voice-latency-report.py`（两端日志按 sessionId 汇总）、
  `voice-loopback-delay.py`（同一时钟回环测端到端延迟），两者 `--self-test` 通过。
- **验证（本机 macOS，仓库自带 .NET 10.0.400 / JDK 17）**：
  - Android `:app:assembleDebug :app:testDebugUnitTest :app:lintDebug` 通过；单元测试 36/36（新增 3）；lint 0 error / 43 warning（与改动前相同）。
  - Windows `PhoneDeck.Server` Release 构建通过（win-x64）。测试在 Mac 上用 `-p:RuntimeIdentifier=osx-arm64 -p:SelfContained=false`
    运行：167/171，失败 4 项 `RevokeWriteFailureKeepsInMemoryStateConsistent`、`AtomicWriteFailureLeavesPreviousFileIntact`、
    `AtomicPersistencePreservesOldFileWhenReplacementFails`、`RotateRateLimitEnforcesMinimumInterval` 在改动前同样失败
    （146/150 基线），与文件权限/计时的宿主差异有关，需在 Windows 上复跑确认。新增 21 项全部通过。该方式会改写两个
    `packages.lock.json`，已还原，未提交。
  - macOS `PhoneDeck.Receiver` 构建通过，测试 39/39（新增 8）。Desktop 测试 63 通过 / 1 跳过（与改动前一致）。
  - PWA `node --test` 53/53（新增 3；原“启动缓存溢出”用例改用语音帧，保持“managed 溢出取消”的原意）。
  - `git diff --check` 通过。
- **未在真实设备验证（不得声称已通过）**：真机延迟数值、Typeless 实际出字、常驻 WASAPI/AUHAL 长时间运行与设备
  热插拔恢复、Core Audio 会话事件在真实 Windows 上的触发、`TCP_NODELAY` 抓包效果、Wi-Fi 抖动下共享接管、
  静音阈值对轻声说话者的影响、AudioRecord 预创建在不同厂商机型上的行为、iPhone Safari 48 kHz AudioContext。
- **待办**：在 Windows 复跑 `dotnet test`；用回环脚本在 Windows 与 Mac 各测一组改动前后延迟并记录；按实测调
  `PHONEDECK_OUTPUT_TAIL_MS` 与 VB-CABLE 内部缓冲；若轻声开头被裁，调高 `PcmLatency.LeadInMs` 或降低阈值；
  Opus 编码协商与“开始指令合并进音频请求”仍未实施，需先有实测数据。

## 2026-10-05 Android APK 已同步一套对话白

- 用户要求把新界面同步一套到 APK。独立分支 `codex/android-dialogue-ui` 基于 `7083d9b` / PR #37；开始工作树干净，fetch main 后没有待合入新提交。仅修改 Android 原生 UI 和预览构建入口，Java、音频/会话协议及电脑 Typeless 路线不变，不下载模型、不创建正式 Release。
- 将 `center` 首页更新为「对话白」，`native_light` 更新为纯白/黑色/中性灰。竖屏状态区留白，点击/按住/共享、160dp 大话筒和 Goal/退格/回车固定在底部；短屏缩小话筒、状态区可滚动，横屏保持双栏。动态引擎模式、全部快捷键和设置收进右上角菜单，电脑入口仍显示实际连接状态。使用原生矢量图标、原有动画和系统触感逻辑；其余布局及偏好 ID 兼容。
- **构建**：Debug、默认 uiPreview 的 assemble/lint 和 Debug 单元测试通过，33/33，无跳过；lint 分别为 0 error / 43 warning、0 error / 41 warning。独立包重新 assemble/lint 通过，0 error / 41 warning，`git diff --check` 通过。UI 候选为 `1.6.0-dev.21-ui-preview.2` / versionCode 28，正式基线及 `.desktoppreview` 版本未改。
- **安装渠道**：Samsung 原 `.preview` 的签名在本机不可用，没有卸载、清数据或强行覆盖；原两份 APK 和配置保留。使用显式 `-PphoneDeckIsolatedUiPreview` 构建并排 `.dialoguepreview`，桌面名「言渡·对话白」，本机 debug 签名。新包经原有 USB 配对连接当前 Mac，未复制旧包私有数据、未执行独立凭据升级。正式分发仍需原所有者签名。
- **已交付 APK**：ignored `outputs/android-dialogue-ui/Yandu-dialogue-native-code28.apk`，SHA-256 `050e5eb8855ebb8e5f04af82adf336862ec91d7a112704134a71affd91584474`；从手机读回 APK 与候选逐字节哈希一致。签名、版本、构建报告和来源记录在同目录 `build-verification.json`；原 APK/私有配置备份只在本机受限目录，不能提交或上传。
- **Samsung 实机 UI**：SM-G9880 / Android 12 上检查竖屏、横屏、三种触发方式选择、动态 Typeless 子菜单、翻译选项保存，以及旧底座布局切换后返回对话白。底部主要操作可见；最后恢复竖屏、对话白、点击听写并保持连接。截图包括 `native-idle.png`、`native-modes.png`、`native-shared.png`、`native-landscape.png`、`native-final.png`。
- **普通听写回归通过**：复用原 Mac 接收端 `4373995`、Typeless 2.8.1 与 BlackHole。新 APK 启动会话 `cd1db888-103c-4e45-82cb-fbc1fcbdc1ec` 后，`audio.streaming`、`dictation.active`、`typeless.capturing` 全为 true；电脑本机停止后全部为 false，手机显示「电脑端已停止，手机已同步停止」，Android RECORD_AUDIO 有结束时长且不再 running。状态与截图在 `native-session.jsonl` / `native-desktop-stop.png`，未保存音频。
- **待办与边界**：本轮只同步对话白，极夜黑/常青绿尚未移植。最终落字、Goal/退格/回车实际输入、按住录音、触感手感、翻译/问答和多电脑共享仍待分别验收；一次翻译启动显示电脑未确认，不能把菜单切换通过记为翻译录音通过。iPhone 真机仍未验收。下次获取原签名后再选择是否覆盖旧渠道，不能把新 debug 包当成正式升级包。
- **资源**：本轮临时手机镜像及电脑停止控制页已正常关闭；现有接收端、8765/8768 ADB 通道保留供用户使用。新 APK 留在手机前台且已停止采音。

## 2026-10-05 Samsung APK 真机验收与入口纠正（上一轮）

- 用户明确纠正本次应测试 Android APK。Android 继续以原生 APK 为主；iPhone 网页适配不能替代 Android APK 交付。最近的对话白/极夜黑/常青绿三套新 UI 仅在 PWA，**尚未同步到 APK，不能报告手机 UI 已全部交付**。
- 现场 Samsung SM-G9880 / Android 12 装有两份包：`com.codex.phonedeck.preview` 为 `1.6.0-dev.21-ui-preview`（桌面名「言渡 UI 预览」）；`com.codex.phonedeck.desktoppreview` 为 `2.0.0-alpha.1` / versionCode 5（桌面名「言渡」）。后者属于之前独立识别实验路线且禁用旧 USB 自动接入，本轮未卸载或替换任一包。
- 复用正在运行的 Mac `2.0.0-dev.3` 接收端候选 `4373995`，Typeless 2.8.1 已在真实设置中选中「PhoneDeck Mic - BlackHole 2ch」。恢复 APK 的 `adb reverse tcp:8765 tcp:8765`；在原生 preview 包选择已配对 Mac，显示 Wi-Fi 在线和 Typeless 听写/翻译/问答。保留现有配对，未执行独立凭据升级。
- **APK 实机通过**：从原生大话筒启动后，Mac 同一会话 `audio.streaming`、`dictation.active`、`typeless.capturing` 均为 true；电脑本机停止后均为 false，APK 显示「电脑端已完成，手机已同步停止」，Android RECORD_AUDIO 操作已有结束时长、没有 running。此轮证明原生开始/停止和电脑停止同步，未证明最终文字插入、首尾音、按住、基础三键或多电脑共享。
- 此前误用 Samsung Internet PWA 的测试单独记录：HTTPS/配对/真实麦克风/Typeless 识别已发生，电脑停止后网页显示「电脑已停止」且麦克风指示熄灭；专用 TextEdit 文稿未出现转写，输入焦点仍待定位，不能把 PWA 的识别结果记作 APK 出字通过。
- **待办**：统一 Android APK 的正确兼容入口、补齐原生三套 UI；在明确前台输入目标上完成 APK → Typeless 出字、Goal/退格/回车、按住和共享实测。iPhone 真机仍待验收。不下载识别模型。
- 本轮仅实机验收及交接记录，未修改产品代码、构建/安装新 APK 或正式发布。证据位于 ignored `outputs/device-acceptance-20261005`（状态事件、原生采集中/停止截图、资源记录），不保存手机音频或提交个人配置。临时手机镜像和临时电脑控制页测试后正常关闭；接收端与原有 8768、新恢复 8765 通道保留供用户继续连接。

## 2026-10-04 Typeless 收尾与会话恢复（最新状态）

- 用户在架构复核后要求开始后续开发。本轮独立分支 `codex/typeless-session-reliability` 基于 `101a789` / PR #36；开始工作树干净，fetch main 后没有待合入新提交。维护原 Windows/Mac 与共用 PWA 候选，不下载模型、不调整 UI 布局或发布版本。
- Mac 修复 EOF 立即 Dispose/清空 AUHAL 环形缓冲导致截尾：排空最多 3 秒 + 400 ms 静音尾部，设备与会话所有权保留到结束；未放行 pre-roll 丢弃，已经播放的 PCM 在取消接收后仍有界排空。失败释放资源并返回错误，受管 stop 检查实际排空结果，原电脑停止后不补发启动 toggle 的规则保留。
- PWA 停止预算统一为音频响应 8 秒 + 引擎请求 6 秒，目标总预算 15 秒、浏览器 ACK 16 秒。手机先关麦，心跳继续；收尾失败不再被吞掉后回成功 ACK，页面展示错误并断开不确定会话。重复 stop 加入原收尾任务，排空期间禁止新流抢占；音频响应失败仍尽力停止 managed 引擎，shared 从不代按外部输入法快捷键。Service Worker 升为 `yandu-phone-typeless-v3`。
- Windows 修复前置检查/按键失败留下租约、同会话重试假成功，以及音频结束后旧租约阻塞下一段的问题；失败先停止对应音频再放开重试，重复 start 等真实确认，预热/确认阶段检查停止意图，AudioEnded 终结旧会话且保留迟到 start 防护。
- 验证：先用新增用例复现 Mac 3 项、网页会话 1 项、WebPhone 后端 4 项、Windows 启动恢复 3 项旧行为失败，再修复。最终本地 Mac Release 31/31，Desktop Release 63 passed / 1 skipped（Windows 原生项），Node 50/50；Windows Release 构建通过，Windows 会话/租约专项用无 RID 托管模式在 Mac 33/33。已有证书 obsolete / 测试可空性警告未扩大处理。完整 Windows 实际 OS 检查以本轮 PR CI 为准。
- 浏览器联调使用独立生成音频、测试引擎和 18765/18766/18768：17 个检查点通过，20 次电脑停止到网页清理的中位数 99.97 ms、P95 101.78 ms。覆盖点击/按住、共享单机停后继续供音、权限拒绝与重试、断线、离页、离线重开及主屏幕配对；这些数字不代表真实 Typeless 延迟。脚本支持单独证据目录，本轮在 ignored `outputs/typeless-session-reliability/browser`，结束正常关闭隔离浏览器与接收端。
- 待办：真实 Samsung/iPhone → Typeless 出字、真实首尾音、电脑停止时手机释放麦克风，以及两 Windows/一 Mac 的共享联合验收。当前 Mac Typeless 仍选择自动麦克风，尚未选择已有的「PhoneDeck Mic - BlackHole 2ch」；本轮自动化不替代该实机步骤。继续保留原测试接收端/ADB 通道供验收，进程信息以 ignored `outputs/device-acceptance-20261004/connection-status.json` 为准。


## 2026-10-04 手机网页接回 Typeless（最新状态）

- 用户明确纠正：只更新手机 UI，继续使用 Typeless；项目保留兼容/二开入口，不把本地识别模型作为必需项。分支 `codex/pwa-typeless-compat` 基于 UI PR #35，开始已 fetch main，原分支干净。Windows `1.6.0-dev.16` / Mac `2.0.0-dev.3` 源码候选，不正式发布、不修改签名三产物清单或原生 Android 包。
- 原 Windows/Mac 接收端复用完整 PWA，回环首页改为外部输入法连接页。共用资源清单 `shared/PhoneWeb/PhoneWeb.props`；`WebPhoneGateway` 改为本机 target 工厂，与模型/识别实现解耦。只通过固定 127.0.0.1:8765 业务 API 连接原音频桥和引擎档案，没有额外识别进程、模型下载或任意代理入口。三款 UI、方式、基础三键保留。
- 外部目标不再要求 builtInSpeechV1；保留私网 IP、逐设备 Bearer、TLS pin 与 target ID。managed 只消费开始确认后、会话一致、非 stale/unknown 的采集停止；已排空且无替代会话也可确认停止。新旧会话隔离、每会话引擎模式固定，shared 不因单机停止而中断，也不在关供音时替第三方按快捷键。页面取消承诺改为先在电脑结束再关供音。
- 修复 Mac 普通结束收到迟到手机 stop 时重复 toggle 导致重启听写；hold 键在结束与断流清理时尽力释放。新增回归覆盖真实 TLS 外部引擎状态适配、两个共享目标、陈旧/未知/其他会话、已排空停止、迟到 stop、冻结模式与本机管理 Origin/端口保护。
- 本地验证：Desktop Release 测试 59 passed / 1 skipped（Windows 原生项），Mac Release 测试 25/25，Windows Release 构建通过，Node PCM/会话 49/49。Windows 测试在 Mac 使用 osx-arm64 托管运行 141 passed / 4 failed；四项均是 Windows 文件锁失败注入的既有用例。后续 PR #36 的 PhoneDeck CI `37258262335` 与 Desktop Preview `37258262128` 已全部通过，Windows 实际 OS 回归通过；Whisper 打包按要求跳过。原 Mac 证书构造器 obsolete 警告未扩大处理。证据保留在 ignored `outputs/typeless-compat/tests` 和 `final-ci.json`。
- 已在当前真实 Mac 启动原接收端开发进程；BlackHole 2ch 与 CGEvent 辅助功能就绪，确认已安装 Typeless。10 项 HTTPS 静态资源、受保护 API、本机管理跨站与端口隔离检查通过。刚才错误路线下载的模型已删除（190085487 字节），模型目录为空。复用测试数据中的已导出 CA，仅保留公开证书的手机安装，不自动修改信任。
- 真机待办：当前手机为 USB Samsung SM-G9880 / Android 12，浏览器 Samsung Internet 30.1.0.67；尚未完成网页配对或手机录音。用户找不到 Typeless 麦克风入口，已打开其设置里的麦克风列表，需选择「PhoneDeck Mic - BlackHole 2ch」。**不能报告手机→Typeless转写、电脑停手机停、Goal/退格/回车或 iPhone 已实测成功。** 接收端/ADB/8768 USB 反向通道仅保留供本次用户测试，PID/用途记在 `outputs/device-acceptance-20261004/connection-status.json`，清理时先核对归属。
- 边界：旧 Mac 没有网页 peer 所需的一次性 QR/逐手机 Bearer；可作为主电脑，但多 Mac 附加电脑需独立安全迁移。Windows 安全扫码 peer 已适配，仍待联合实机。草稿 PR #36；后续输入 requestId 按网页手机身份稳定派生，既保留重试去重，也避免不同网页手机相同请求编号互相吞键。使用说明以 TYPELESS_PWA 为当前入口；独立 Whisper 实验路线保留供二开，PR CI 不自动下载模型，打包改为显式手动运行。

## 2026-10-03 手机 PWA 参考 App 重设计（最新状态）

- 用户否定上一轮配色，明确要求删除并按 Grok、ChatGPT、星巴克手机 App 的 UI 重做。独立分支 `codex/pwa-reference-redesign` 基于 `6f95dae`；开始 fetch 最新 main 后确认没有待合入提交。继续 Desktop `2.0.0-alpha.1` 手机网页外观范围，原生 Android、电脑控制页、旧接收端和版本号均未改。
- **删除旧方案**：移除十二色色板、旧主题色值、渐变圆钮与装饰环，改成三套完整构图。对话白为开放白底及底部集中操作；极夜黑为黑白画布、左标题与底部左右操作；常青绿为白底、深绿主卡与功能分区。三款使用自己的名称、原有图标和真实状态，没有品牌标志、假聊天记录或与语音无关的功能。
- **兼容迁移**：`center/dock/panel` 仍作为样式 ID，派生 `chat/grok/green`。新增 `yandu.phone.style`，优先新偏好，否则迁移合法旧 layout，再回退对话白；旧 theme 不再生效，旧键保留供回退。会话进行中禁止换整套风格，麦克风和三键 DOM 不重建；配对、设备与方式偏好不受影响。
- **视觉修正**：常规白/黑话筒为 160px、绿色 140px，窄屏、短屏和共享按空间调整。补充按钮显式文字色以修复 WebKit 切换风格后部分 SVG 图标沿用旧颜色的问题；绿色三键用短直线分隔。按压、收尾状态、系统减弱动画与浏览器支持时的触感保留。
- **浏览器检查**：Chromium / WebKit 共 72 组布局/状态与 14 项新旧偏好迁移通过；方式/三键/按住事件及忙碌时换风格保护通过。398 项启用元素对比度检查通过，文字最低 5.28:1、图标最低 7.43:1；320px / 200% 字号允许纵向滚动。390×844 加顶部 47px / 底部 34px 安全区时，三款共享状态的主操作仍在底部安全线之上，绿色末尾前台说明允许轻微纵向滚动。页面脚本异常与功能失败为零；兼容与截图工具日志保留分类。另执行 `node --check ui.js`、`git diff --check` 通过。
- **交付证据**：ignored `outputs/pwa-reference-redesign` 保存当前源码实际渲染的三款对照图、绑定契约、迁移/布局/交互检查及来源摘要。本分支 PR 和 `verification.json` 记录最终 CI 与四系统预览包核验。上轮十二色方案不再作为待发布界面。
- **待办**：浏览器截图使用明确的 UI 夹具，不代表真实电脑连接；未替用户安装或修改证书信任。真实 iPhone / 安卓上的主屏幕、系统栏、触感、麦克风及多电脑联动仍按 IPHONE_PWA / DESKTOP_ACCEPTANCE 验收。app.js 的会话/输入逻辑未改，自动化与真实设备证据分开记录。

## 2026-10-03 手机 PWA 十二套配色（已被用户否定，历史记录）

- 用户要求更多配色。独立分支 `codex/pwa-colorways` 基于 `54fa6bd` / PR #33；开始已 fetch 最新 main，确认没有待合入的新提交。继续 Desktop `2.0.0-alpha.1` 手机网页范围，原生 Android 与电脑控制页主题维持原状。
- 新增樱粉、奶油、薄荷、靛蓝、深海、暮紫，与原六款合计十二套；三种布局均可独立搭配。首页、弹层、方式和基础按键共用主题语义色，旧配色 ID 与 `yandu.phone.theme` 保存格式保持兼容。
- 深色方案由各主题自身声明，浏览器主题色和主屏幕状态栏声明随选择更新，支持重新打开后恢复。加深原浅色款的录音/错误文字，提高实际状态文字辨识度；声音、会话、停止同步和多电脑共享逻辑未修改。
- **浏览器验证**：Chromium / WebKit 的 48 项主题点击及重载检查通过；三布局 × 十二色在两个浏览器中完成 72 张截图。320px / 200% 字号下十二项可达；4,752 项启用元素对比检查通过（文字最低 4.51:1，图标最低 4.30:1，阈值分别为 4.5 与 3）；禁用项单独记录。功能断言和页面脚本异常均为零，浏览器兼容/截图诊断原文及分类保留在 `results.json`。另执行 `node --check ui.js`、`git diff --check` 通过。
- **交付**：本轮 ignored `outputs/pwa-colorways` 保留浏览器报告、三布局十二色截图、新六款/原六款两张对照图，以及从当前源码 CI 构建并核对来源的预览包。构建与包校验以本分支 PR、工件 `verification.json` 为准；不是正式发布，也未替用户安装。
- **待办**：本次浏览器检查使用隔离 UI 夹具，截图中的电脑名称/连接状态不是实机证据。实际 iPhone / 安卓的证书、系统栏、主屏幕、触感、采音及电脑联动仍按 IPHONE_PWA / DESKTOP_ACCEPTANCE 真机验收。

## 2026-10-03 手机 PWA 界面细节优化（上一轮状态）

- 用户要求继续优化手机 UI。独立分支 `codex/pwa-ui-polish` 基于 PWA `2d40eca` / PR #32；开始已 fetch 最新 main，确认没有待合入的新提交。继续 Desktop `2.0.0-alpha.1` 的手机网页界面范围，不改协议、配置格式或发布版本。
- **三款构图**：居中款保留一个大话筒和单细环；底座款用连续底部操作区容纳方式、话筒和三键；面板款把方式切换收进同一操作卡，减少卡片与控件之间的空白。选中方式改为浅色按钮，字体、圆角、图标和按压反馈统一，六套主题继续工作。
- **文字与共享**：缩短待机提示，移除下方重复电脑名和静止音量条；实际音量、连接错误、准备模型及供音说明仍按真实状态显示。三台共享卡的字号增大、重复说明精简，正在转写的电脑用边框与文字标识；名称最多显示两行，DOM和title保留完整名称。方式按钮补完整无障碍名称，减弱动态效果继续生效。
- **验证**：Node对app.js/ui.js语法检查与git diff --check通过。Chromium/WebKit各45个尺寸/布局/状态场景通过，包括六主题、横屏、外观切换、录音期间禁止切款式、配对表单、三方式/三基础键事件和话筒pointerdown/up；另24个390×844共享场景及12个320×568/100%与200%字号场景通过。模拟顶部47px/底部34px安全区时三布局的基础键与方式切换都在可视区，小屏和大字号可纵向滚动，无横向溢出或脚本错误。证据在 ignored `outputs/pwa-ui-polish`；这是浏览器界面夹具，不是真机或语音识别验收。
- **交付与待办**：按当前源码触发新Desktop云端构建与浏览器联调，最终结果和包来源记在本分支PR及本轮verification文件。旧PWA候选包保留，不能把旧安装包当作已含此次界面优化。真实iPhone/Android的触感、VoiceOver/TalkBack、刘海/手势区及语音仍按 [IPHONE_PWA](guides/IPHONE_PWA.md) 验收；本轮未安装到用户设备或正式发行。

## 2026-10-03 iPhone / Android 网页 PWA（功能基线）

- 用户明确选择网页/PWA、不上 App Store，优先 UI、按住/点击/三电脑共享、双端停止及流畅度。分支 `codex/iphone-pwa` 基于 `b196611` / PR #31；开始已 fetch main 并确认祖先关系。仍为新 Desktop `2.0.0-alpha.1` 预览，原生 Android dev.21 与旧接收端不改版本。本轮不覆盖既有候选包、不做正式发布。
- **手机 UI**：极简居中、单手底座、紧凑面板三布局；暖纸/墨色/松绿/淡紫/陶土/雾蓝六主题，大话筒、点击/按住/共享、Goal/退格/回车、按压动画、受支持浏览器的振动及确认反馈。iPhone 不支持网页振动时显示说明。录音时不换方式/布局/目标；真实状态、离线未知、无障碍、200%字号、安全区及横屏均处理。电脑列表只在状态变化时更新节点，避免健康轮询打断手势/焦点。
- **连接**：主电脑新增独立 HTTPS 8768，仅提供 `/phone`；原生 8765回环/8766固定证书保持。浏览器私有根CA/服务器证书分离，公开根证书通过本机页面导出、由用户手工在手机信任，程序不改系统证书库。地址变动不生成超出已有SAN的新链接，提示重启更新服务器证书。一次性fragment材料取用即清；电脑确认后发放独立Secure/HttpOnly/Strict cookie，精确Origin/Host校验，不能借cookie访问原生或本机API。主屏幕存储与Safari不同时，可在主屏幕App内粘贴新链接完成配对。
- **多电脑与会话**：网关向最多四个额外电脑做独立凭据/证书固定连接，仅私网IP及固定端点。选择目标必须得到实际健康确认。按住松开/点击停止正常收尾；managed电脑停止立即推送手机，再清理慢端。共享电脑快捷键只结束自己的段，手机继续供音；手机关共享取消尚未完成的电脑段。新 `audioStopV1` `/api/audio/stop` 原子校验owner/session，迟到停止不影响新流；peer需builtInSpeechV1+phoneStopV1+audioStopV1。音频48k/PCM16/mono/20ms，启动缓存1秒、WS积压200ms，peer有界独立队列；音频不落盘，断线/中断不自动重新开麦。
- **本地构建/测试**：Desktop Release 编译与测试通过，54 passed / 1 skipped（仅Windows原生快捷键测试在macOS跳过）；其中包含真实Kestrel/TLS/WebSocket、三个独立TLS供音接收器、停止所有权、重配撤销、慢电脑隔离、消息碎片、受控按键、错误JSON及证书链/入口隔离。Node22音频DSP/生命周期/会话49/49通过。新PWA没有修改原生Android源码，本轮原生回归由CI单独执行。
- **浏览器 UI**：Chromium151与WebKit26.5各45组布局/尺寸/状态检查，另做三布局200%字号、软键盘收缩、对比度、列表节点/焦点、配对两形态和移除限制；辅助文字最低对比度4.51:1。三布局图与明细位于ignored `outputs/iphone-pwa/ui`，这些设备状态是明确UI夹具，不是真机连接证据。
- **真实浏览器联调**：隔离真实DesktopApp、Chromium生成音频、实际AudioWorklet/WebSocket，共17检查点通过，无意外页面/CSP错误。覆盖桌面批准配对、三模式、PCstop后track ended/AudioContext closed、尾帧、共享局部停止不关麦、权限拒绝后重试、断线未知状态/恢复、离开页面清理、离线冷启动自动恢复、无cookie主屏幕手动配对。Service Worker activated，仅缓存12个公开资源。连续20轮PCstop中位101.40ms/P95 102.30ms/max102.46ms，每轮资源/接收端均回到空闲；仅本机生成音频+测试引擎，不是iPhone/Wi-Fi/识别延迟。报告 `outputs/iphone-pwa/integration/results.json`，复跑入口 `desktop/tests-web/browser.integration.mjs`；临时证书/凭据已删除。
- **验证中修复**：首页尾斜杠重定向循环、缺失apple-touch图标阻止SW安装、迟到ACK/旧socket/启动取消、预录音突发撞发送积压限制、主屏幕独立授权、已消费二维码误显示等待、离线初开无恢复、共享断线显示旧供音及更新期间开麦竞态。新CI锁定Playwright1.62.1，包含Node单测和浏览器集成；四OS原生构建/识别样本/打包保持原流程。云端结果在后续验证记录追加，不能凭配置存在宣称通过。
- **云端验证**：源码 `269e29d` 的 [Desktop CI 37144944642](https://github.com/leolemon777/PhoneDeck/actions/runs/37144944642) 六作业全通过，Windows Desktop 55/55，Linux/Mac Intel/Mac ARM 各54 passed / 1 Windows-only skipped；四端均完成原生识别样本、打包和归档逐文件校验。新增浏览器作业的49单测及17检查点/20轮停止也通过。[原接收端回归37144944654](https://github.com/leolemon777/PhoneDeck/actions/runs/37144944654) 全通过：Windows144/144、Mac23/23及Android/B03。CI使用PR合并快照 `1c60cbac9be52d1f929bac2dab57a2beefaa5c41`，树 `8c6a9aecdae27281e7e94b0aeeeaff6959aa3b19` 与分支源码完全一致；不将CI识别样本当作手机实机语音验收。
- **共享布局收尾**：实测截图发现常规390×844共享页的底部键需要额外滚动；现压缩共享专属间距、电平区和话筒尺寸，保留三台状态与关闭共享说明。Chromium/WebKit的24组390×844检查中，基础键及方式切换底边常规在808px以内；加入顶部47px/底部34px模拟安全区后在778px以内。中心话筒常规176px、安全区场景144px。另12组320×568/100%和200%字号检查通过，无横向溢出，允许纵向滚动且不隐藏控件。后续CSS提交的最终CI与候选来源记录在 PR #32 和 ignored `outputs/iphone-pwa/verification.json`，下载包另逐一校验归档、来源树和哈希。
- **交付与待办**：代码见 [草稿 PR #32](https://github.com/leolemon777/PhoneDeck/pull/32)，依赖 #31。使用步骤及醒来后的设备清单见 [IPHONE_PWA](guides/IPHONE_PWA.md)，打包附该指南。用户允许无法自动验证时先交代码；真实iPhone/Android证书安装、麦克风权限、主屏幕运行、语音首尾/识别、触感、VoiceOver/TalkBack、实际按键输入、不同物理电脑及Wi-Fi性能仍需实测。PWA切后台/锁屏会停止，需要前台；网页暂不提供Android完整宏编辑、文字同步或电脑设置管理。主网关须持续运行。未公开正式发行、未自动安装根证书或替换使用中的接收端。

## 2026-10-02 电脑停止同步手机采音（最新状态）

- 用户要求电脑停止后手机也停止，并明确共享例外为「只停止该电脑转写，手机继续共享」。独立分支 `codex/desktop-stop-sync` 基于三款 UI 的 `180b82c`，保留 Android `1.6.0-dev.21` / 新 Desktop `2.0.0-alpha.1`；开始已拉取核对云端 main。本轮为会话修复，不作正式版本发布。
- **普通点击/按住**：新 Desktop 通过 `phoneStopV1` / `audio.stopRequestedSessionId` 返回本次 managed 会话停止凭据，按鉴权手机隔离、仅内存保留 60 秒。健康状态原子读取；电脑停止、取消及 managed 异常结束都能通知手机。共享电脑段落停止不产生该凭据，持续供音。
- **手机同步**：正在进行的 managed 会话每 500ms 独立检查当前目标，避免其他离线电脑的发现检查延迟停止；匹配凭据在开始响应返回前也生效。旧接收端兼容路径只接受开始确认后、明确且新鲜的停止状态；JSON null、旧探针、其他会话/电脑/传输均不误停。清理会话使迟到开始确认失效，后台音频停止带期望 sessionId，防止旧请求关掉下一段录音。继续原有 48 kHz / PCM16 / mono 和尾音路径。
- **构建与测试**：Android Debug/UI Preview、33 项单元测试、lint 全通过（0 error / 43 warning）；新 Desktop Release 编译和测试通过（31 passed / 1 skipped；跳过项为仅 Windows 的原生快捷键测试，在本次 macOS 环境不可执行）。旧 Windows/macOS 接收端源码未改。
- **模拟器联调**：Android 14 / API 34 + 真实本机 Kestrel 接收端，使用无输出测试语音引擎、关闭热键/自动输入；模拟器 `-no-audio`，无物理麦克风或真实识别。最终 APK 连续三次点击模式由电脑停止到手机流结束为 0.49 / 0.49 / 0.50 秒；按住时电脑停止在手指释放前结束采音，随后松手不复活会话。保留旧停止凭据时新会话仍正常。
- **边界验证**：延迟开始确认后电脑先停，手机同步停止且迟到确认不复活；代理旧协议的未知、缓存、其他会话状态均保留录音，新鲜同会话停止可生效。共享连续两次本机段落停止后，同一手机流保持运行，仅点击手机关闭共享才结束；截图确认共享状态。测试脚本改为先移除旧界面 XML 并核对导出成功，避免系统无障碍未空闲时误读旧快照。崩溃日志为空。
- **产物**：ignored `outputs/desktop-stop-sync/Yandu-desktop-stop-sync-ui-preview.apk`，仍为独立 `.preview` / dev.21-ui-preview / versionCode 27 / 本机调试签名，v2 校验通过；三款 UI 和基础按键保留。构建/测试日志、联调截图、哈希与来源记录同目录。新停止凭据须手机与新 Desktop 同时更新；未替换既有分发包或固定签名 `.desktoppreview` 渠道。
- **待办**：真实手机与电脑、真实识别/尾音、触感、不同物理电脑同时共享、锁屏及实际网络丢包仍需联合验收。约半秒停止仅为本轮新 Desktop 模拟器结果，旧 Windows 仍受约 3 秒诊断刷新周期影响。模拟器与本机测试引擎的结果不代表这些真机项目通过；原签名渠道升级仍需原密钥及递增版本号。

## 2026-10-02 三套可切换手机 UI（上一轮状态）

- 用户要求「多个款式」「多个 UI」。继续 Android `1.6.0-dev.21` UI 切片、分支 `codex/yandu-phone-workspace` / PR #30（依赖 PR #29）。开始时拉取并核对云端 main，已包含其最新提交。本轮提供三种实际布局，顶部「界面」打开带原生缩略图的选择面板。
- **极简居中**保留大话筒居中和底部三键；**单手底座**将话筒放入底部固定区，状态靠上；**紧凑面板**把状态、话筒和右侧竖排 Goal/退格/回车放入同一面板。三款均保留点击/按住/共享、完整快捷键、按压动画与系统触感，复用原动作与音频路径。窄屏内容可滚动、方式入口保持底部易触达；横屏使用双栏。
- 新手机偏好 `home_style_id` 与六套配色、语音方式、电脑配置独立；未知值回到默认居中。切换只重新绑定界面，不重建音频/连接所有者。语音启动、采集或收尾时拒绝打开款式选择；选中款式时再次检查，覆盖面板打开后才开始的会话。关闭面板、返回与旋转保留已选布局。
- **构建**：`:app:assembleDebug :app:assembleUiPreview :app:testDebugUnitTest :app:lintDebug` 通过；既有 27 项测试，0 失败/0 跳过，lint 0 error / 43 warning。未修改接收端、网络协议或音频参数。
- **模拟器**：Android 14 / API 34，三款的基础按键、三种语音方式、布局位置差异、配色/语音偏好保留与冷启动保存通过；暖白/深色、横屏、320×640dp / 150% 字体及共享方式均走查。短屏款式列表滚动可选到第三款；打开选择面板后旋转能关闭面板并保留选择。崩溃日志为空。结束恢复模拟器尺寸、字号、旋转设置与暖白居中首页。
- **产物**：ignored `outputs/yandu-multiple-ui`，`Yandu-multiple-ui-preview.apk` 为独立 `com.codex.phonedeck.preview` / `1.6.0-dev.21-ui-preview` / versionCode 27、本机调试签名。`ui-comparison.png` 从三张真实模拟器截图并排生成；构建日志、各布局/尺寸截图及 `verification.json`、`SHA256SUMS.txt` 同目录保留。此前产物保持原字节。
- **待办**：本轮没有连接真实手机或电脑；实际触感、在线采音/听写/共享、会话进行中的 UI 切换保护、真实按键发送、多电脑和锁屏仍需联合验收。既有固定签名 `.desktoppreview` 覆盖升级须使用原渠道签名及递增版本；本次仅提供开发预览，未正式发布。

## 2026-10-02 首页方式切换与触感反馈（上一轮状态）

- 用户追加「方式切换也得需要，然后点击特效触感都需要」。继续 Android `1.6.0-dev.21` UI 切片、分支 `codex/yandu-phone-workspace` / PR #30；云端 main 已同步核对，没有新提交需要引入。
- 首页底部改为「点击 / 按住 / 共享」单选条，背景短滑动，直接保存既有手机偏好并与设置页同步；选择共享仅改变方式，不启动麦克风。启动/采集/收尾期间拒绝切换并提示先结束当前语音；共享服务快照增加本地 `busy` 字段覆盖启动与尾音收尾，网络协议和音频参数不变。
- 话筒按下缩至 93%、普通按钮 95%，松手短回弹，原生涟漪保留；按住手势显式维护 pressed 状态，取消时释放且不额外点击。方式切换使用轻触感，实际发送确认/失败使用不同系统触感，失败配合短摇动；系统关闭触感或动画时遵从设置，不强制震动或做持续装饰动画。Goal/退格/回车及快捷面板均保留原动作路径。
- **构建**：Debug/UI Preview、27 项单元测试、lint 全通过；0 失败/0 跳过，lint 0 error / 43 warning。新增触摸监听只处理效果并返回 false，由原生按钮负责 performClick；方式选择在辅助功能树中具有单选和选中语义。
- **模拟器**：Android 14 / API 34 检查三种方式、唯一选中状态、冷启动保存、设置页同步、选择共享不启动服务；Goal 按下移出取消不发送、话筒按住与松开复位；暖白/深色、横屏、320×640dp / 150% 字体，以及关闭系统动画后的方式切换。未连接真实手机或电脑，没有把离线交互当作语音/按键发送验收。
- **产物**：ignored `outputs/yandu-phone-feedback`，独立 `.preview` / `1.6.0-dev.21-ui-preview` / versionCode 27、本机调试签名；APK 为 `Yandu-voice-feedback-ui-preview.apk`。构建日志、界面检查材料、录屏及来源/哈希随目录保存；此前极简版 APK 和截图保留原字节。
- **待办**：真实手机触感强度、系统关闭触感后的物理结果、实际听写/供音/收尾时切换保护、发送确认及长按释放仍需设备联合验收。固定签名 `.desktoppreview` 覆盖安装与正式发布仍需原渠道签名和递增版本。

## 2026-10-02 极简语音手机首页（上一轮状态）

- 用户否定第一版卡片工作台后，明确选择「极简语音：大话筒、少按钮」。继续分支 `codex/yandu-phone-workspace` 和 PR #30，基于云端 `agent/yandu-multi-theme-config` / `5a8da7b`（PR #29）。当前实现以本节为准；首轮工作台截图属于历史。
- 首页缩减为轻量连接行、184dp 圆形话筒（短屏/横屏 128dp）、真实状态/电平，以及底部模式入口和 Goal/退格/回车。用户确认回撤就是退格；Goal 读取原 `agentGoal` 配置，默认 `/goal`，沿用既有提交偏好，不额外追加回车。完整快捷键入口移到顶部。快捷网格移入底部面板；原有排序、编辑、发送与长按行为保留，关闭面板停止连发并退出编辑，结果反馈在面板中可见。仅多台已配对电脑时显示底部目标切换；连接行始终可以查看电脑。设置首页删除大引导卡。
- 圆形背景和图形缩放在空闲/启动/停止/共享状态保持一致。竖屏话筒区可滚动，模式和辅助操作固定；横屏为连接与语音双栏。六主题/偏好格式、会话所有权、语音手势、受控按键、采音和鉴权没有变更。
- **本机构建**：macOS ARM64 / JDK 17，执行 `:app:assembleDebug :app:assembleUiPreview :app:testDebugUnitTest :app:lintDebug` 全通过；27 项测试，0 失败/0 跳过；lint 0 error / 43 warning。
- **模拟器走查**：Android 14 / API 34。检查暖白/深色首页、设置、横屏、150% 字体、320×640dp 窄屏，点击/按住选择回显，快捷面板打开/编辑/关闭/重开及系统返回。截图均为真实运行的未配对状态，没有虚构在线电脑；该结果不代表录音或实际输入验收。
- **交付**：独立 `com.codex.phonedeck.preview` / `1.6.0-dev.21-ui-preview` / versionCode 27 的开发预览 APK：`outputs/yandu-phone-workspace/Yandu-minimal-voice-ui-preview.apk`。最新截图使用 `minimal-*` 名称，构建日志为 `minimal-build.log`，校验信息为 `minimal-verification.json`（均 ignored）。该包可调试、使用本机调试签名，不是固定签名 `.desktoppreview` code4 的覆盖升级；旧预览产物保留原字节。
- **待办**：当前没有连接真实手机；真实采音、点击/按住完整听写、已配对多电脑状态/切换、实机触感、快捷键连发释放和锁屏仍需手机与接收端联合验收。进入既有 `.desktoppreview` 渠道须使用该渠道原签名并递增版本，不能替换为本机调试签名。跨平台验收继续按 DESKTOP_ACCEPTANCE 执行。

## 2026-10-01 多主题与多电脑独立配置（当前）

- 用户明确要求「多主题，多电脑配置」。本轮分支 `agent/yandu-multi-theme-config` 基于 `agent/yandu-ink-ui`，保留言渡名称、黑白话筒图标和圆形入口，加入六套可持久化主题：墨水屏暖白/深色、森林松绿、瓷白淡紫、燕麦陶土、天空雾蓝。Android 页面、原生控件/弹窗和系统栏共用对应令牌；Desktop 浏览器独立保存主题，也可跟随系统。
- 「设置 → 多电脑配置」按已配对电脑管理，新接收端通过 `desktopSettingsV1` / `GET/POST /api/settings` 保存本机名称、识别语言、自动填入和点击/按住快捷键；远程需 settings scope、匹配 targetComputerId 和原 revision。供音/听写/识别期间拒绝保存；原子写和快捷键注册失败保留旧配置，恢复失败报告真实状态。Windows/X11 使用受控候选；Mac helper 接收固定候选 ID；Wayland 继续通过系统自定义快捷键。
- 手机外观与点击/按住偏好不随电脑切换，管理配置不切换输入目标。共享组仍同时用于供音和最终文字同步，开关保存在手机；修复 USB fallback 绕过共享组的问题。旧接收端的 `phoneManagedSettingsV1` 输入法配置保留。Desktop 控制页新增本机配置表单，轮询保留草稿、revision 冲突提示刷新、共享供音时暂停保存；错误忙状态不会被误判为配置冲突。
- **验证**：Android Debug/desktopPreview 构建与 lint 通过（各 0 error / 44 warning），现有测试 27/27；Desktop Release 编译 0 warning / 0 error，测试 28/28、无跳过，包括配置目录/重启隔离、scope/目标/revision/忙状态、原子写回滚、关闭自动填入仍发布结果，以及真实 Windows 热键冲突与恢复。六主题 108 组文字对比度最低 4.579:1，72 项 XML 色值与 token 一致。浏览器模拟覆盖六主题、存储不可用、草稿/冲突/供音竞态和 360px 布局；另对真实隔离接收端做只读表单联调。
- **Samsung**：已覆盖安装 code4 且保留应用数据，六主题逐一冷启动确认。独立 UI 预览渠道通过固定证书 TLS 读取两套本机接收端，从手机保存电脑1为日语后，电脑2仍为英语并保留不同快捷键，手机主题和默认电脑不变。测试凭据预置在独立预览渠道，不代表相机配对或两台物理电脑；原预览配置已恢复，测试进程和隧道已移除。证据在 ignored `outputs/yandu-multi-theme-config`。
- **交付**：Android 固定签名渠道 `.desktoppreview` 仍为 `2.0.0-alpha.1`，versionCode 4，文件 `Yandu-2.0.0-alpha.1-code4-multi-android.apk`；最终来源、安装读回哈希和签名记录在 ignored `outputs/preview-delivery/Yandu-2.0.0-alpha.1-code4-multi-20261001`。旧 code2/code3 及9月30日跨平台候选保持原字节，不覆盖历史来源。用户原工作树 `ReceiverStatusWindow.cs` WIP 未改。
- **边界**：每台电脑需使用包含新设置能力的 Desktop 构建；旧四 OS 候选不会自动获得新接口。Mac helper 本次变更仍需对应 OS CI 编译及真机，Linux 原生按键、实际麦克风识别、不同物理电脑、干净安装验收继续按 DESKTOP_ACCEPTANCE 执行。本轮没有公开正式 Release。

## 2026-10-01 墨水屏主题与圆形话筒已落实到手机（最新）

- 用户反馈主题配色没有进入手机，继续完成实际 UI。分支 `agent/yandu-ink-ui` 基于 `agent/yandu-brand` / PR #27；原工作树的用户 WIP 未改动。
- Android 沿用 `native_light/native_dark` 配置 ID，更新为暖纸/墨色及反转深色。首页、设置族、系统栏、原生弹窗/控件共用配色；卡片与快捷键采用细边框。品牌使用系统 serif，未引入下载字体或图片依赖。新 Desktop 控制页 CSS 同步使用相同配色，旧 Windows/Mac 接收端未改。
- 主操作为 112dp 圆形原生 Button，话筒单独居中绘制，文字状态独立在下方；开始/停止/取消的状态、点击/按住/共享模式及可访问描述继续使用原逻辑。启动/采音时用停止图形，减少依赖颜色辨认状态。横屏双栏和大字体滚动结构保留。
- 固定签名 `.desktoppreview` APK 为 `2.0.0-alpha.1` / **code3**，不可调试；同证书覆盖 code2，不卸载、不清除数据。已装到 Samsung SM-G9880，暖白首页及设置页确认生效，25 个原有快捷键仍在；主题选择通过冷启动验证。原自动旋转与 110% 字体已恢复，结束停留暖白首页。
- **验证**：Android Debug/desktopPreview 构建与 lint 通过（各 0 error / 44 warning），既有 Android 测试 27/27；Desktop Release 编译 0 warning / 0 error，浏览器核对浅/深背景和主按钮文字颜色通过。18 对主题文字/背景的最低对比度为 5.17:1。Samsung 已走查暖白首页/设置/主题选择、深色首页、横屏及 150% 字体，未见话筒和说明截断。证据在 ignored `outputs/yandu-ink-ui`。
- **交付**：新候选在 ignored `outputs/preview-delivery/Yandu-2.0.0-alpha.1-code3-ink-20261001`，旧 code2 图标包和 9 月 30 日跨平台候选保持原字节与来源。
- **待办**：这轮未重做在线语音、真实采音/识别及不同物理电脑同步，也未重新分发或安装四 OS 的新 Desktop 包；继续按 DESKTOP_ACCEPTANCE 验收。仅界面配色与入口外观落地，不将概念图中的最近文字布局或新导航当作已实现。

## 2026-10-01 言渡名称与黑白话筒 APK 图标（最新）

- 用户选定「言渡 · Yandu」，随后明确只要 Notion 风格的话筒 APK 图标。最终图标为原创暖白底、墨黑话筒与细框，无字母；墨水屏首页与圆形语音按钮仍是效果图，本轮未实施布局改版。
- 工作树继续使用 `PhoneDeck-cross-platform`，独立分支 `agent/yandu-brand` 基于 `agent/cross-platform-release`。Android launcher、首页名称与相关显示文案、新 Desktop 控制页和安装菜单改用新品牌；程序集、包名、协议、配置和证书身份保留兼容。原工作树中的用户 WIP 未修改。
- 图标母版 `design/yandu-icon.svg`，可选贡献者脚本 `scripts/branding/Build-YanduIcons.ps1`；提交五档日/夜 PNG、API 26 自适应与 API 33 单色图层，以及 1024 px 母版。Desktop favicon 直接嵌入同一 SVG。删除已无引用的旧大底板图片。
- 新固定签名 APK 为 `com.codex.phonedeck.desktoppreview`、`2.0.0-alpha.1` / versionCode **2**，显示名「言渡」，不可调试。`apksigner` 的 v2 校验通过，新旧 APK 的证书 SHA-256 同为 `3c3567f23b1754c881276595d67330afbd208ccd396302aba8875e78342c1a2b`；可覆盖同渠道 code1。签名私钥没有进入 Git 或交付包，旧三产物更新版本未变。
- **本地验证**：Android Debug 与 desktopPreview 构建、lint 通过，两个 lint 报告均为 0 error / 44 warning；既有 Android 单元测试 27/27，Desktop 测试 20/20，新 Desktop Release 编译 0 warning / 0 error。实际 APK 资源包含日/夜自适应、单色图层及新名称。
- **交付**：ignored `outputs/preview-delivery/Yandu-2.0.0-alpha.1-code2-20261001`，包含新 APK、图标与来源/哈希记录。9 月 30 日四 OS 候选及草稿 Release 保留原字节与来源；当前未替换已发布产物。
- **Samsung 安装**：用户要求将新图标实际装到手机后，已在 Samsung SM-G9880 用 `adb install -r` 将同渠道 code1 覆盖为 code2，首次安装时间未变，未卸载或清除数据。手机读回 APK 的 SHA-256 为 `595f3bfe4b66fbb9a54f9b38efa6c1862ab18d10f968c886788e939d7d8fc123`，与交付包完全一致，安装名称为「言渡」，MainActivity 已打开并处于前台。安装证据在 ignored `outputs/yandu-brand/device-install-20261001/installation.json`。默认 ADB 服务发生 connection reset，使用独立本地端口 15037 完成操作，未重启默认服务。
- **待办**：launcher 的实际裁切显示未单独走查。跨平台语音和输入的既有真机待办继续按 DESKTOP_ACCEPTANCE 执行，本轮品牌安装不替代这些验收。后续 UI 风格以用户最终选定方案另行实施。

## 2026-09-30 统一跨平台 Desktop alpha 与低配置候选（最新）

- 用户授权执行Windows/Mac/Linux、点击/按住/电脑快捷键、最终文字同步与可下载分发；随后确定内置开源识别、首次下载模型。新增独立Desktop `2.0.0-alpha.1`，源码在 `work/phone-deck/desktop`，不修改旧外部输入法链路及固定三产物更新协议。
- 工作树 `PhoneDeck-cross-platform`、分支 `agent/cross-platform-release`、[草稿PR #26](https://github.com/leolemon777/PhoneDeck/pull/26) 以 `agent/phone-managed-desktop` 为基线，依赖PR #24。原工作树状态窗口WIP未代提交。
- 复用v2 PCM48、稳定身份、逐手机Bearer凭据、TLS/证书固定、扫码+本机确认、发现；localhost控制页有限定Host/Origin/FetchSite。模型固定commit/大小/SHA256，音频和结果仅内存；共享供音与managed听写共用会话，取消/撤销/断流不发布迟到结果。
- 来源电脑仅在用户启动该段且输入焦点未变化时填入；其他电脑保留同步记录，不自动输入/回车。Android显式开启后通过手机中继同一resultId；每端最多100条/30分钟，重启清空，导入结果不回传。只保证仍运行且仍在保留窗口内的重试。
- 修复公开样本发现的Windows中文argv崩溃、stdin结果不输出、Mac证书加载flag、CI新版VS/Android旧tools包、预览渠道回环地址加载丢失。x64包携带通用与独立AVX2版本，由.NET检测完整CPU/OS特性再选择；ARM64走对应CPU后端。Windows无额外VC++/.NET安装需求；Mac ad-hoc签名；Linux deb声明系统依赖。
- **验证**：新Desktop20/20（四OS runner均过，含真实Kestrel HTTPS/权限/目标/撤销/结果隔离）、旧Windows144/144、旧Mac23/23、Android27单测+Debug/uiPreview构建/lint。四种Desktop包的[CI 36734226772](https://github.com/leolemon777/PhoneDeck/actions/runs/36734226772)全绿，公开JFK/中文路径/PCM stdin/stdout/无新增录音结果文件实测：Windows16.4s、Linux14.5s、Mac Intel17.5s、Mac ARM38.7s；这些是CI样本时间，不代表用户硬件延迟。
- **Samsung真实中继**：SM-G9880 + 同一台Windows上两个隔离接收端；公开样本生成6份结果，经真实手机固定TLS双向同步，结果编号/来源/会话/文字相同；无重复、无导入结果回传。验证managed协议、浏览器点击/指针按住/键盘按住、原生Ctrl+Alt+Space及Ctrl+Alt+V。测试用history-only、无麦克风，结束后恢复预览App配对/开关，只移除本轮adb反向端口。证据在ignored `outputs/cross-platform/relay-test`。
- **Android可分发渠道**：新增不可调试、独立包名 `.desktoppreview`、alpha1/versionCode1、名称Luma Preview；使用新渠道固定RSA3072签名，不沿用CI临时debug签名。本地固定密钥及配置保留在两个工作树的ignored `work/phone-deck/signing/desktop-preview`，原本工作树的副本为长期保管位置；原发布密钥未更换。不得提交/上传私钥，所有者需离机备份并持续复用。通过 `PHONEDECK_SIGNING_PROPERTIES` 指定配置，无配置打包失败。
- 新渠道首次启动已在Samsung安装检查；默认扫码/TLS、不自动接入旧USB或弹蓝牙授权，未连接时指引扫码并显示“内置识别”，麦克风仅在用户开始时请求权限。原Luma及uiPreview保留旧USB/蓝牙路径。许可文本随新APK打包。
- 尝试专用FocusSink窗口的实桌面自动填入验收：本机执行会话未获得测试窗口前台焦点，前置断言即停止，未启动该次听写、未向其他窗口输入；两个测试窗口均关闭。因此不计为Windows焦点填入实测通过，仍按DESKTOP_ACCEPTANCE人工验收。
- Mac快捷键改由自带原生helper在OS主线程运行Cocoa应用循环接收Carbon热键；.NET仅接收固定toggle/start/stop，不再在后台线程调用无应用队列的CFRunLoop。64位SDK不提供旧RunApplicationEventLoop，使用NSApplication.run。helper退出/接收端退出释放快捷键，父进程异常结束时helper自行退出。Mac CI会验证初始化及事件循环不立即结束；物理键、权限和焦点输入仍待所有者验收。包外build.json记录Mac签名后的最终文件哈希，避免签名与包内清单自引用。
- 下载产物校验实际读取ZIP/tar，对比签名后完整清单、每文件大小/哈希、Unix可执行位及外部归档校验值；Mac清单包含隐藏资源，归档禁止额外合成AppleDouble元数据。安装EXE/deb的整体哈希也覆盖，首次安装行为仍需真机验收。
- 最后补充自动听写保护：Whisper分段换行/制表及Unicode段落分隔统一成空格后再发布，保证所有电脑收到同一段最终文字；自动填入额外拒绝控制字符。Windows/Mac/X11均检查用户仍按着的组合键，X11先初始化线程锁并用独立XQueryPointer连接检查状态，查询失败只保留记录供复制；Mac文本事件显式清空修饰标志。覆盖多分段、异常控制字符和X11状态掩码的四项测试，避免Linux字符模拟把换行变成回车或把普通文字变成快捷键。已从e46ca69重新构建并核对候选。
- **最终候选验证**：[Desktop CI 36752538026](https://github.com/leolemon777/PhoneDeck/actions/runs/36752538026)五作业全绿，四OS均完成公开音频识别和下载包校验，两个Mac原生热键helper初始化/循环存活为ready；[既有回归36752538028](https://github.com/leolemon777/PhoneDeck/actions/runs/36752538028)全绿。本地Windows公开样本加速版5.6s、完整模型包逐文件校验通过；APK使用固定证书完成v2验证，最后候选已更新到Samsung，保留旧App数据。
- **候选交付**：`outputs/preview-delivery/PhoneDeck-2.0.0-alpha.1-safe-voice-20260930`，维护者[发布草稿](https://github.com/leolemon777/PhoneDeck/releases/tag/untagged-80a4da2346374cad39ce)，尚未公开。评审源码e46ca69；本地包及APK从该head构建。CI真实来源23dfa4a是PR临时合并提交，Git源码树27587fc1经GitHub API核对与e46ca69一致，四CI包的manifest保留合并SHA。汇总19个文件加SHA256SUMS，含四OS轻量包、Windows完整模型包、固定签名APK与操作文档；无用户data/录音/私钥。来源详情见CROSS_PLATFORM_EXECUTION和工件verification.json。
- **待办**：用户澄清没有当前可接入Mac，会回Mac自行操作，见 [DESKTOP_ACCEPTANCE.md](release/DESKTOP_ACCEPTANCE.md)。Linux SSH说明已读，但本机缺 `linux2` 别名/密钥，未连接；没有改网络/代理/SSH配置。仍需干净安装、真实中文麦克风、相机扫码/实网发现、不同物理电脑、焦点自动填入、Mac权限/快捷键、Linux X11/Wayland。不能把CI或两个同机进程写成上述真机验收。
- 工件只作为alpha候选；Windows发布者签名、Mac Developer ID/notarization及最终公开Release仍未完成。构建、快速开始及可追溯验证分别见 BUILD_PIPELINE、DESKTOP_QUICK_START、CROSS_PLATFORM_EXECUTION。

## 2026-09-30 UI P2 双主题走查全绿 + 预览渠道直启基建（最新）

- 核实设置族六个 Activity 早已全部使用 Console v2 令牌（零硬编码色），文档中
  "仍是旧令牌形态"的旧表述已纠正。
- **走查基建**（真机限制倒逼）：该 Samsung 的 `input tap` 触摸注入被系统阻断
  （keyevent 正常）；uiautomator dump 因搜狗无障碍服务常失败且返回旧文件假象。
  解决：`app/src/uiPreview/AndroidManifest.xml`（manifest 覆盖，tools:replace 六页
  exported=true，仅预览渠道）+ `SettingsActivity` 的 `phonedeck_page` 子页直启钩子，
  全页面可 `am start` 直启自动化。
- **多 agent 工作流验收**（dwfrun-82b83b2f）：深色九页采集（采集员）、四个 gradle
  门（assembleDebug/assembleUiPreview/testDebugUnitTest/lintDebug 全过）、三组视觉
  验收 + 每问题独立复核 + 报告独立通读。结果：**浅色 9/9、深色 9/9 通过**。
- 唯一报告项（深色快捷列表副标题对比度约 4:1）复核未确认，代码核查销案：
  副标题即 `theme.muted` #A7B0C0、卡片 `theme.surface` #1B1E24，WCAG 实算 7.64:1。
- 走查后手机主题已恢复浅色。剩余 UI 欠账：语音各状态、按压/键盘弹出交互态、
  横屏与其他机型（见 KNOWN_ISSUES #5）。

## 2026-09-30 UI P1 深色主题真机走查通过（最新）

- 手机仍跨网段（192.168.0.195），但深色走查不需要同网段：preview 包为 debug 签名，
  经 `run-as` 直接改主题 SharedPreferences（theme_id→native_dark）零代码改动完成。
- **视觉模型验收 5/5 通过**：深色三层结构（背景约 #0D1117/卡片 #1C2128/文字 #E6EDF3）、
  饱和蓝主按钮 #5B8DEF 配深色文字（非旧淡蓝胶囊）、状态 chip 深色下可辨识（灰点=
  离线语义正确）、快捷网格文字可读、无截断重叠；底部"输入到"chip 排列正常。
- 截图证据 `outputs/ui-redesign/console-v2-dark-walkthrough.png`（ignored 目录）；
  走查后已恢复浅色设置并清理临时文件。
- 残留（记入 KNOWN_ISSUES #5）：深色在线绿点态建议复验、各语音状态（启动中/采音中/
  失败/共享）走查仍待做（需要真机交互或网络）、设置页 P2 未迁移。
- 另：补交 A4 漏提交的 CredentialUpgraderTest.java（7 用例，c05c521）。

## 2026-09-30 SEC-02 修复：8765 回环 Host/Origin 防护上线（最新）

- 用户不在线（决策问答未获回复），手机仍跨网段——转做已量化在案的纯软件安全差距：
- **LoopbackOriginGuard**（新中间件 + 4 组单测矩阵）：8765 上非 GET 请求强制
  Host 字面回环（127.0.0.1/localhost/[::1]:8765，拒 DNS 重绑定与端口伪装）+
  Origin/Referer 同源校验（拒跨站/null origin/沙箱 iframe）。
- **真实服务器实测**（隔离数据目录、临时停/恢复生产托盘）：恶意 Origin=**403**、
  原生无 Origin=200、同源=200；生产恢复后 health 200。
- Windows **144/144**；KNOWN_ISSUES #3、SECURITY.md 残留声明、V13 测试差距注释
  三处同步翻转。
- D01/D04–D11 与 B03 打包决策已通过问答提交用户（未获回复，保持待决）。

## 2026-09-30 R0 六小项 + V11/V13 台架化完成（最新）

- 授权执行 R0 前置纯软件项，全部落地：
  1. **SECURITY.md**（根目录）：漏洞报告入口（私密渠道）、S0-S2 处理目标（建议值非
     SLA）、安全设计边界与如实声明的残留（8765 Host/Origin 差距）。
  2. **README 隐私说明**：语音去向（局域网 PCM→自装引擎）、默认不落盘、服务端只存
     哈希、无遥测无云识别、第三方引擎自理。
  3. **git 全历史秘密扫描**：自研脚本扫全部 2200 个 blob（gitleaks 核心模式子集：
     PEM/JKS/AWS AKID/GitHub/Google/Slack token/硬编码长密钥），**零命中**；
     二进制（PNG/JPEG）跳过。
  4. **docs/release/KNOWN_ISSUES.md**：真机欠账、CI 假绿历史、8765 Host/Origin 差距、预览
     签名、UI P2 未竟、Keystore 降级路径、迁移窗口开放态、跨网段限制，分级列出。
  5. **docs/archive/PAIRING_GUIDE.md**：扫码配对/共享组/凭据升级的图文流程（含校验码核对
     防抢配、120s/5 次/15s 窗口语义、常见问题表）。
  6. **docs/release/SUPPORT_MATRIX.md v0**：四端×网络×输入法×虚拟麦克风盘点，大部分组合
     如实标"待验证"，实测设备唯一真机 SM-G9880。
- **V11/V13 台架化**（Windows **140/140**，新增 4 用例）：
  - V11 补时钟回拨用例：待确认态回拨不受影响；材料已消费后回拨不复活（消费判定
    与时间无关）。
  - V13 三用例：8766 无/错令牌/伪造 Bearer 全拒且不回退旧头；8765 回环语义+Host/
    Origin 差距在案（注释记录，修复后补正向断言）；撤销 A 不影响 legacy 共享令牌
    （身份隔离）+ 未知/已撤销令牌一律 null（抗枚举）。
- R0 剩余（不可软件消除）：B03 打包候选（需发布序号决策）、V02 外部测试者、
  最终放行决定。R0_GATE_CHECKLIST 对应行可据此更新。

## 2026-09-30 R0 发布门自查清单（最新）

- 手机仍跨网段（192.168.0.195），真机欠账搁置；用户不在线，选择纯软件核对项：
  新建 [R0_GATE_CHECKLIST.md](release/R0_GATE_CHECKLIST.md)——按规格 §2.3 R0 行与 §20.2
  七条硬检查逐条对照实际仓库状态（含本轮实查：当前树无明文密钥、signing/ 被
  ignore、tracked 截图为自有 UI 截图、Issue 模板存在、Release QUICKSTART 在
  v1.6.0-beta.1 时点）。
- 结论：R0 距离 = 6 个文档/扫描小项（SECURITY.md、隐私说明、历史秘密扫描、
  KNOWN_ISSUES.md、新能力用户文档、支持矩阵 v0）+ B03 打包候选 + V02 外部测试
  + V11/V13 安全负例台架化 + 用户放行决定。前 6 项与安全负例可纯软件授权完成。
- 本文档为核对产物，不构成放行。等用户决策。

## 2026-09-30 B01/B02 维护项：第三方声明基线 + 版本核对 + 规格进度快照（最新）

- 手机仍跨网段（192.168.0.195），真机欠账继续搁置，本轮完成维护项：
  - **docs/release/THIRD_PARTY_NOTICES.md 建立**（DOC-04/REL-11 人工基线）：NAudio 2.2.1/MIT、
    Makaretu.Dns 2.0.1 + Multicast 0.27.0/MIT、QRCoder 1.6.0/MIT、
    zxing-android-embedded 4.3.0/Apache-2.0（含 zxing core 3.4.1）全登记，
    附维护规则（新增依赖同步清单、许可兼容性、发布包附带）。
  - **版本一致性核对**：Test-ReleaseVersions.puredata 套件通过；M0/M1 系列提交
    未动发布序号（dev.21/27、dev.16/28 维持）——发布序号只在 B03 打包批次推进
    （REL-02 纪律）。
  - **spec plan 第 0 章**新增"M0/M1 执行进度快照"节：八行对账表（M0 两批到
    B01/B02）+ 协议影响对账（M1-A 落地附件 NET-01…07 目标形态、Bearer 头默认、
    迁移窗口共存），满足 AGENTS 规则 5 的长期规格同步义务。
- SBOM 自动化（REL-11）仍留 B03 批次。真机欠账不变（V09/V17/V10/V21 完整形态）。

## 2026-09-30 M1-B 收尾：会话状态机×租约登记集成台架（最新）

- 新增 `SessionManagerLeaseIntegrationTests`（5 用例，**136/136 通过**）：把第一片的
  SessionLeaseRegistry 真正挂上 DictationSessionManager（注入假引擎/假音频）走完整时序——
  - V25/R1：Stop 后同 sessionId 迟到 start 在引擎触碰前被拒（ToggleCount 零增长）；
  - V25/R2：旧会话迟到 stop 不清新会话（B 保持 Active）；
  - V25/T03→T09：失败启动同 sessionId 可重试成功（Abandon 无墓碑接线验证）；
  - V20/DEV-04：ACTIVE 态第二会话被拒不抢占；STARTING 态（StartGate 阻塞模拟慢引擎）
    第二会话同样被拒；停旧后新会话可启动（目标切换先停语义）。
- M1-B 台架覆盖至此：租约/墓碑/代次（孤立+集成）、V47 冲突、V21 零目标窗口、
  V22 L1 部分。真机欠账不变（手机仍在 192.168.0.x 跨网段；V09/V17/V10/V21 完整形态
  等待同网段）。

## 2026-09-30 M1-B 第二片：共享组显式集合（DEV-03）+ V21/V22 台架（最新）

- **共享组语义**（手机端）：Device 增 `sharedGroup`（加密持久化，穿透全部重建点：
  upsert/saveLanPairing/recordLastGood/mergeDiscovered/saveQrPairing/applyCredentialUpgrade）；
  **迁移策略**——存量已配对设备首次加载默认入组（不破坏升级前共享使用），**新增配对
  （扫码/USB/rotate）默认不入组**（DEV-03"新增配对不自动收到音频"）；`setSharedGroup`
  即时持久化；切普通输入目标不改组（无代码路径触碰，天然成立）。
- **PhoneAudioService**：LAN 目标循环按 `sharedGroup` 过滤（移除即停发该流——
  updateTargets 增量语义）；**零目标 15s 停采窗口**（MIC-10 提案：`SharedAudioPolicies
  .shouldStopForZeroTargets`，elapsedRealtime 单调时钟；用户主动停止即时生效不受影响；
  USB 直连电脑保持旧兼容路径）。
- **UI**：设备列表条目「· 共享组」标记 + "⚙ 管理共享组"多选对话框（显式勾选集合）。
- **台架用例**：SharedGroupPolicyTest（V21 断言：零目标窗口 14.9s/15s/超窗三态）；
  ConcurrentClientInputTests（V22 L1 可测部分：双客户端并发调用安全无丢失 + requestId
  按 clientId 分区约定；组合键物理不交错由 SyncRoot 串行保证，真实 SendInput 无法单测
  注入，属 L3/V27-V28）。
- 验证：Windows **131/131**、Android 单测 20/20 + assembleDebug + lintDebug 0 error。
- 边界：V21 完整形态（逐接收端字节计数与麦克风释放时刻）、V41 多机共享压力需真机/
  多接收端；旧 shared.requested 联动开启保持兼容（D11 窗口内未动）。
- 真机欠账不变：V09/V17/V10（手机仍在 192.168.0.x 跨网段，192.168.10.x 不可达）。

## 2026-09-30 M1-B 第一片：会话租约/墓碑/代次 + V47 配置冲突

- 按 contracts/session-states.json（M0 冻结夹具）实现 **SessionLeaseRegistry**（新文件）：
  代次递增（迟到 start 不复活已取消代次，R1）、租约用 **Stopwatch 单调时钟**
  （墙上时间回拨免疫，PRO-03）、墓碑保留期（60s 提案）内拒绝同 sessionId 复用、
  保留期后复用为合法新代次、**失败启动清理不写墓碑**（T03→T09，同会话重试合法——
  与停止墓簿严格区分）、重连窗口（RC1/RC2 15s，MIC-10 提案）、过期租约后台回收。
- 接线：DictationSessionManager.Start 前置裁决（Idempotent/RejectedTombstoned/
  RejectedOwned → 对应用户文案）；Stop **先写墓碑再拆引擎**（停止优先）；AudioEnded/
  Dispose 终结；/api/dictation/start 传 clientId（逐手机会话归属）。
- **V47（L1 部分）**：ConfigConflictTests 三用例——voice/connection 双修订流独立
  （内容哈希、同内容幂等）、过期修订显式冲突不自动合并、WriteAtomic 写失败
  （目标被锁 → UnauthorizedAccessException，端点映射 500）原文件不变。
- 验证：Windows **129/129**（新增 6 会话用例含 **V25 有界随机竞态矩阵 500 轮×40 步**
  不变量保持；满额 1000 轮属 L2 台架项）；Server Release 0 警告 0 错误。
- 边界：租约续期尚未挂到音频流心跳（当前租约为孤儿会话后备，30s 后允许接管——
  正常会话由 Stop/AudioEnded 即时清理，不依赖租约过期）；重连窗口 CanResume 尚无
  消费方（RC 续接随 V38/V41 实装）；V47 手机端草稿保留属 L3；共享组（DEV-03/R2）
  未动。M1-B 剩余：目标隔离强化、共享组、V19–V28/V32–V40 相关实装。
- 真机欠账不变：V09/V17/V10 待手机与 PC 同网段。

## 2026-09-30 M1-A A5 mDNS 发现层——M1-A 全部完成

- **服务端**（新 `MdnsAdvertiser.cs`，依赖 Makaretu.Dns 2.0.1 + Makaretu.Dns.Multicast
  0.27.0，均 MIT）：发布 `_phonedeck._tcp`，TXT 字段与 UDP 应答严格同集
  （computerId/displayName/platform/port/capabilities），**无令牌无指纹**（NET-01/V10）；
  多播不可用网络优雅降级（Running=false、UDP 8767 回退）；与"局域网发现"开关联动；
  health 增加 mdnsRunning 字段；启动横幅同步。
- **Android**（`LanDiscoveryClient`）：`discover()` 并行 UDP 广播与系统 NSD
  （`_phonedeck._tcp.`），按 computerId 合并去重；`getTxtRecord()` 已在 API 33 移除，
  走 `getAttributes()` + 纯函数 `decodeAttribute`（可单测）；地址仍过安全过滤；
  候选一律须经 HTTPS 8766 钉扎+令牌校验。
- **契约**：`pairing-and-identity.json` 的 futureMdns → **implemented**（库冻结、
  TXT 字段集、UDP 回退与钉扎规则）；validate.py 通过。
- **验证**：Windows **120/120**（新增 MdnsAdvertiserTests 三用例：字段同集/无敏感键/
  无指纹形态值、空平台回退、DNS 标签约束）；Android 三门（新增 decodeAttribute 用例）。
- **CI 修复**（同日早些）：D12 后未提交的 net8 lock 导致 PR #24 云端 NU1004 变红；
  已提交 net10 lock 刷新（7628390），**全部检查真实通过**（含 B03 组装作业 2m12s，
  为 CI 假绿修复后首次真实运行验证）。
- **M1-A 里程碑**：A1 凭据/撤销 → A2 配对窗口/本机确认 → A3 扫码/Keystore 存储 →
  A4 rotate/共存窗口/应急撤销 → **A5 mDNS 双通道发现**，配对与授权全链闭环。
  遗留真机项：V09 真 Wi-Fi/相机扫码、V17 rotate 真机迁移、V10 mDNS 真机互通
  （均待手机与 PC 同网段；代码路径已就绪零改动）。
- 下一步：M1-B（会话与配置：停止优先、租约、目标隔离、共享组、V47 配置冲突）。

## 2026-09-30 M1-A A4 凭据轮换 + legacy 应急撤销

按 [M1A_PAIRING_DESIGN.md](design/M1A_PAIRING_DESIGN.md) §5/§9-A4 落地三端，并处置独立复核
（approved=false，4 问题）。

**做了什么**

- **契约**（contracts/ 三改三增，validate.py 全过）：
  - `pairing.schema.json` 新增 `credentialRotateRequest`（仅 clientId GUID，
    additionalProperties:false）与 `credentialRotateResponse`（oneOf 两形态：
    issued 8 字段**无 ok**；already-upgraded 仅 {ok,status,clientId} 绝无令牌字段）。
  - `samples/valid` 新增 pairing-rotate-request / -issued / -already-upgraded
    三样本并登记 manifest；`pairing-and-identity.json` migration 段补 rotate 三语义
    （already-upgraded 无令牌=G-1 永不重发；Bearer 调用者 403 仅旧头鉴权升级；
    legacy revoke 先原子持久化再生效=M-2）。
- **Windows 服务端**（PhoneDeck.Server + Tests 共 5 文件）：
  - `POST /api/lan/credential/rotate`（Program.cs:550）：仅旧共享令牌头鉴权，
    Bearer 调用者 403（LanRequestAuthenticator）；同 clientId **单次签发**、重放回
    already-upgraded（绝无令牌）；per-clientId 3s 限速（单调时钟，内存态）；
    issued 响应逐字对齐冻结契约、无 ok 字段。
  - `POST /api/admin/legacy/revoke`（Program.cs:673）：先持久化 revokedAt/墓碑
    再生效；撤销后旧头一律 401、逐手机凭据不受影响（含重启语义）。
  - `ClientCredentials.cs`：rotate 签发/撤销/legacy 撤销逐条追加 clients-audit.log
    （脱敏、500 行轮转）；裸数组旧 clients.json 自动升级为信封格式。
  - `RotateLegacyTests.cs` 新建 9 用例（单次签发/重放无令牌/撤销后拒绝/Bearer 403
    判定链/legacy 撤销后旧头全 401 且逐手机凭据不受影响含重启语义/审计脱敏/限速/
    裸数组升级信封/审计 500 行轮转）。
- **Android 手机端**：
  - 新增 `CredentialUpgrader`：rotate 走旧共享令牌头+钉扎 TLS；因冻结契约 issued
    形态不带 ok，不走强制 ok=true 的 PhoneDeckHttp.readResponse，按 HTTP 状态判定。
  - `MainActivity.runCredentialUpgrade`：per-computerId 持久化**稳定升级 clientId**
    （`credential_upgrade_client_id_<computerId>`，读-缺-生成-存），重试沿用同一
    GUID——服务端只回 already-upgraded，消除孤儿全作用域凭据累积与限速绕过
    （复核问题 3 修复）；注释写明凭据丢失找回仍走重新扫码配对（G-1/G-2）。
  - `TargetDeviceManager.applyCredentialUpgrade` 先验证新凭据后替换，旧共享令牌
    保留到验证成功；`CredentialUpgraderTest` 7 用例。

**复核 4 问题处置**

- 问题 1（issued 带 ok 违冻结契约）：服务端已去 ok（重验 Program.cs:597-610 issued
  仅 8 冻结字段）；手机端解析本就容忍多余字段，两形态均兼容，无需改动。
- 问题 3（孤儿凭据累积）：手机端稳定 GUID 修复（见上）。
- 问题 4（仓库垃圾文件 %TEMP%vtiers.txt、根 nul、android/app/src/nul）：
  经核实均不在当前工作树（交接员本轮实查 `find . -name nul -o -name *vtiers*`
  无结果、git porcelain 无 TEMP/nul 匹配）。
- 问题 2（§5.4 窗口关闭 + UI 消费）**未落地，留待主流程决策**：legacy 共存窗口
  目前无限期开放直至手工 POST 127.0.0.1:8765/api/admin/legacy/revoke；该端点与
  /api/admin/clients 的 legacy 条目在 windows 树无 UI 消费（ReceiverStatusWindow.cs
  为他人未提交 WIP、禁改）。需把分期决策记入 spec plan/HANDOFF 或另立 UI/版本边界任务。

**验证命令与逐门结果**（门由脚本统一执行，均 0 轮重试通过）

| 门 | 命令 | 结果 |
| --- | --- | --- |
| Windows 构建+测试 | `dotnet build work\phone-deck\windows\PhoneDeck.Server\PhoneDeck.Server.csproj -c Release` + `dotnet test work\phone-deck\windows\PhoneDeck.Server.Tests\PhoneDeck.Server.Tests.csproj -c Release` | 通过（含 rotate 新用例） |
| Android 单测+组装+lint | `gradlew :app:testDebugUnitTest` + `:app:assembleDebug` + `:app:lintDebug` | 通过 |
| 契约 | `python contracts/tools/validate.py` | 通过 |

- 契约门交接员本轮**实跑**复核：exit 0，C1–C7 全 PASS（36 合法样本，含 3 个
  rotate 新样本）。
- 复核者另跑 `dotnet test PhoneDeck.Server.Tests -c Release` = 117/117（复核时点
  代码；其后服务端最终改动仅删 issued 响应 ok 一个字段，不在存储层测试覆盖内，
  最终代码由上表脚本门重验）。
- 手机端 Agent 另做手工等价验证（非 gradle 门）：javac（JDK17 + android-35 +
  zxing 4.3.0/3.4.1 + R 桩）编译全部 35 个 main 源文件 OK；JUnitCore 纯 JVM 跑
  CredentialUpgraderTest + ContractsConformanceTest = 11 tests OK。

**边界（如实区分代码级与真机）**

- **rotate 的手机端真机升级走查（V17 L3）未做**——需要真机连上接收端实测
  「旧共享令牌 → rotate 签发 → 新凭据验证 → 替换 → already-upgraded 重放」全链路；
  当前结论基于代码走读 + 单测，不能替代真机验证。
- **legacy 撤销为代码级验证**（单测含重启语义），未在真机托盘/管理 UI 操作验证。
- manifest 中 3 个 rotate 样本仍标【目标，A4 设计形态】；端点现已落地
  （Program.cs:550），后续宜改为实现形态并附源码行号（A2 样本先例）。
- 设计 §5.1「旧头不能 rotate」与 §5.2「rotate 旧 token 鉴权」文字矛盾（复核
  非阻断备注 1）：实现与契约均按 §5.2 执行（rotate 仅旧头可调、新头 403），
  判定正确，建议后续在 §5.1 括注澄清语义。
- 限速/审计已知残余（复核非阻断备注 2，窗口内可接受）：legacy 持有者可用随机
  GUID 连续触发签发（限速不跨 clientId）、对既有 clientId 反刷 already-upgraded
  在限速前返回；如需收紧可加全局签发限速。
- 工作树仍有其他 Agent 未提交改动（Android 其余文件、ReceiverStatusWindow.cs、
  packages.lock.json 等），提交前需主流程核查未跟踪文件归属，防误产物混入。
- 下一步：§5.4 分期决策记录、A5（mDNS 等）按主流程安排；V17 L3 真机验收排队。

## 2026-09-29 M1-A A3 Android 扫码配对 + 首次真机协议闭环（最新）

- 按 [M1A_PAIRING_DESIGN.md](design/M1A_PAIRING_DESIGN.md) §9-A3 落地 Android 端：
  - 新依赖 `com.journeyapps:zxing-android-embedded:4.3.0`（Apache-2.0；注意
    IntentIntegrator 实际包名是 `com.google.zxing.integration.android`）。
  - 新增 `QrPairingClient`（QR 载荷严格校验：版本/指纹 64hex/GUID/材料 ≥32；
    提交挂起 40s；401/403/404/408/429 用户文案；发现层 computerId 匹配）与
    `KeystoreCipher`（AndroidKeyStore AES-256-GCM，IV‖密文，Keystore 不可导出）。
  - `TargetDeviceManager`：设备记录新增 clientId 字段；存储整体迁
    `known_devices_enc`（Keystore 封装，旧明文键读取时自动迁移；Keystore 异常
    回退明文并告警）；新增 `saveQrPairing`；uiPreview 验收通道允许存 adb 反向的
    回环地址（包名 .preview 门控，生产包保持严格过滤）。
  - `PhoneDeckEndpoint/PhoneDeckHttp`：clientId 非空时改发 `Authorization: Bearer`
    + `X-PhoneDeck-Client`（旧共享令牌头不变）；`MainActivity`：设备列表新增
    "扫码配对"入口、扫码结果处理、发现→手动地址兜底、配对等待/确认/验证流程；
    uiPreview 专用测试注入钩子（`phonedeck_qr_test_b64` extra，冷启动/复用两路径）。
  - 三门通过：`testDebugUnitTest` 18/18 + `assembleDebug` + `lintDebug` 0 error。
- **首次真机配对协议闭环（V09 通道证据，USB 隧道形态）**：开发版服务端+托盘在本机
  运行，QR 载荷注入预览包 → TLS 钉扎（真证书）→ 材料提交 → 待确认（SM-G9880）→
  本机确认 → **签发落库**（clients.json：clientId 9f9d55e3…、四作用域、仅 TokenHash）→
  手机 Keystore 保存 → Bearer 凭据 health 验证 → 主界面显示已配对在线（截图
  `outputs/ui-redesign/qr-pairing-after.png`）。测试期间生产托盘/服务端暂停，已恢复
  并验证 health 200。
- **V09 完整 L3（真 Wi-Fi + 真相机）待环境**：手机（192.168.0.x）与 PC（192.168.10.x）
  跨网段且 ping/TCP 均不通，无法直连；相机对准屏幕需人工。补全方式：把手机接入
  PC 同网段 Wi-Fi 后，托盘"配对新手机…"→ 手机扫码 → 点确认，即完成 V09 L3（全部
  真实代码路径，无需任何改动）。
- 下一步 A4：rotate（不重发语义）+ 手机迁移流程 + 共存窗口 + legacy 应急撤销。

## 2026-09-29 M1-A A2 扫码配对窗口实现（最新）

- 按 [M1A_PAIRING_DESIGN.md](design/M1A_PAIRING_DESIGN.md) §9-A2 落地 Windows 端配对闭环：
  - **服务端**（新增 `PairingWindow.cs`）：窗口 120s 单调时钟、材料 32 字符 base32（160bit）
    常量时间比对、单次使用、失败 5 次关窗、未知 pairingId=404 不计数（防 LAN 关窗 DoS）；
    `POST /api/lan/pair/qr` 挂起等待本机确认（30s，单次往返免轮询鉴权），确认后经
    A1 的 ClientCredentialsStore 签发四作用域凭据（支持手机自带 GUID clientId，冲突重生）；
    回环 8765 新增 begin/cancel/confirm/deny/status 五个管理端点（配对窗口只经本地 UI）。
    鉴权中间间对 pair/qr 显式豁免（TLS+材料即授权证明）。
  - **ControlCenter**（新增 `PairingForm.cs`，新依赖 QRCoder 1.6.0/MIT）：QR 渲染 +
    手工码 + 材料校验码 + 倒计时 + 确认/拒绝/重新生成；托盘菜单新增"配对新手机…"入口
    （ReceiverTray.cs，未触碰他人 WIP 的 ReceiverStatusWindow.cs）；窗口关闭自动 cancel。
  - **契约**：pairing.schema.json 新增 `qrPairRequest`/`qrCredentialsResponse` 定义，
    两个样本入 manifest，validate.py 全过。
  - **验收**：`PairingWindowTests` 5 用例（V11：单调时钟过期/单次/5 次关窗/未知
    pairingId 不计数；V09：确认→签发→可认证、拒绝、取消收束、快照不含凭据字段）；
    **108/108** 通过、Server 与 ControlCenter 构建 0 警告 0 错误。
- 验证边界：pair/qr 的 HTTP 端到端（挂起/超时/429 状态码）与托盘确认卡为代码级实现，
  真机闭环待 A3 手机端就绪后按 V09（L3）执行；QRCoder 依赖已入 ControlCenter
  packages.lock.json（该 lock 按既定约定未提交，随 lock 批量决策处理）。
- 下一步 A3：Android 扫码（zxing-android-embedded）+ 配对 UI + Keystore 封装存储。

## 2026-09-29 D03 部分冻结 + M1-A A1 实现（最新）

- **D03 冻结**（随 M1-A 设计评审，回写契约并通过 validate.py）：撤销生效 ≤1s、
  键释放预算 ≤2s（进行中单个按键事件 ≤500ms 自然完成）、去重 TTL 30s（覆盖最长
  合法重试预算，本为源码实证值）；租约/墓碑/宏总时长仍待冻结（规格 §22 D03 行已注）。
- **M1-A A1 落地**（Windows 接收端，设计 §9 第 A1 步）：
  - 新增 `ClientCredentials.cs`（clients.json：原子写 temp+Replace、损坏备份、
    **只存令牌 SHA-256 哈希**、签发/认证/撤销；撤销**先持久化再生效**，写盘失败
    内存回滚可安全重试）与 `ClientSessionRegistry.cs`（逐 clientId CTS，撤销即
    Cancel 长流令牌）。
  - `LanRequestAuthenticator.Resolve`：8766 双凭据——`Authorization: Bearer`（返回
    clientId）或旧 `X-PhoneDeck-Token`（映射 legacy-shared）；无效 bearer 不回退旧头。
  - Program.cs：中间件改用 Resolve 并写入 `HttpContext.Items["ClientId"]`；
    `/api/input` 传递 clientId 归因；`/api/audio/stream` 链接"请求取消+客户端撤销令牌"；
    回环 8765 新增 `GET /api/admin/clients`（脱敏列表）与 `POST /api/admin/clients/revoke`
    （撤销编排：先持久化→Cancel 长流→中止当前宏）；KeyboardInput 增加执行归属追踪与
    `RevokeClientInput`，宏步骤间检查撤销标记并中止（组合键在自身 finally 反向释放）。
  - 验证：`ClientCredentialsTests` 7 用例（签发/认证/撤销往返含重启重载、令牌不落盘、
    损坏备份、写盘失败一致性、Resolve 六态、**V12 子集 L2 假流：撤销 ≤1s 生效且
    另一手机零影响**）；Server Release 0 警告 0 错误、**103/103** 通过、契约 validate exit 0。
- 验证边界：宏撤销中止的按键释放依赖既有 SendChordSafely finally（单测无法注入真实
  SendInput，留 V12 L3 真机）；管理端点未做 HTTP 集成测试（组件级 L1 覆盖，端到端随
  A2/A4）；蓝牙输入路径维持无 clientId 归因（现状）；A2（QR 配对窗口）未开始。
- 改动未含 lock 文件与他人 WIP。

## 2026-09-29 M1-A 配对与授权安全设计定稿（最新）

- 按 D02 已确认方向（成熟加密实现+本机确认+逐手机凭据）完成
  [M1A_PAIRING_DESIGN.md](design/M1A_PAIRING_DESIGN.md) **v1.0**，并经全新上下文独立评审
  （17 项意见：高 2/中 6/低 6）全部处置后定稿，结论"修改后可进入实现"。
- 核心设计：钉扎 TLS 承担全部机密性（无自创密码协议）；QR 配对（120s 单调时钟窗口、
  一次性材料 ≥32 字符/128bit、5 次失败关窗、托盘本机确认+材料校验码、手工码同源同熵）；
  clientId+作用域 bearer（control/audio/settings/update-request），**服务端只存令牌哈希、
  rotate 永不重发**（评审 G-1/G-2 修复：防旧共享令牌持有者冒领）；撤销先持久化后生效、
  关闭音频长流并反向释放持有键；旧 shared token 迁移窗口含 legacy 应急撤销；
  USB pair 端点窗口关闭后停发 legacy 凭据。
- 已知残留：data 克隆冲突检测交 V14；V13 回环 Origin/Host 加固另立任务；mDNS 留 A5。
- 实现切分 A1–A5 与各步契约任务已定（设计 §9）；A1（Windows 端 clientId/存储/撤销）
  为下一步，开工前须确认 D03 冻结项（≤1s、键释放预算、去重 TTL）。
- 本轮无代码改动；设计文档为唯一新增。

## 2026-09-29 D12 执行：.NET 8→10 迁移（最新）

- 用户批准 D12 立项并当日执行：`global.json` 钉 SDK 8.0.425→**10.0.400**（CI 经
  `global-json-file` 自动跟随）；六个活项目 TargetFramework 迁 **net10.0**
  （Server、Server.Tests、ControlCenter、Receiver、Receiver.Tests、FocusSink）；
  artiacts/dist 历史打包副本未动。`X509Certificate2` 构造器过时（SYSLIB0057）三处
  迁移 `X509CertificateLoader.LoadPkcs12 / LoadPkcs12FromFile`（Windows 两处、Mac 一处）。
- 重验结果：仓库内直接 dotnet 构建恢复（无需 C:\\ 绕行）；Windows Server Release
  **0 警告 0 错误、97/97 测试**；Receiver 编译 + **23/23 测试**；ControlCenter 与
  FocusSink 构建通过。自包含 win-x64 发布还原成功（运行时包可用）。
- 未免除项：最低 OS 实机矩阵、正式发布打包（自包含/裁剪产物验证）、真机 NAudio
  回归仍属 R1 候选前必做（规格 §22 D12 行已记录）。
- 同轮获用户批准：四笔提交已推送并入 PR #24（含本 D12 提交共五笔）；D02 方向确认为
  “成熟加密实现+本机确认+逐手机凭据”（M1-A 设计据此推进）；UI 预览包安装走查已授权。

## 2026-09-29 M0-B 契约双端消费 + UI 重设计 P1（最新）

- **M0-B 收尾（跨语言消费）**：contracts/ 样本接入两端测试工程并通过构建门。
  - Windows：新增 `PhoneDeck.Server.Tests/ContractsConformanceTests.cs`（MSTest，6 用例）——
    全样本严格 JSON 解析；合法请求样本经真实 `TargetEnvelopeValidator.Validate` 通过；
    4 个非法信封样本被拒绝；宏样本经真实 `KeyboardInput.ValidateMacroSteps`（1 合法通过 +
    4 非法拒绝）；音频流头样本走与 Program.cs 端点一致的校验链（协议头 0 的
    “记录在案契约收紧差异”用合法/非 GUID/协议 0 三态固化）。合计 **97/97 通过**。
  - Android：新增 `app/src/test/.../ContractsConformanceTest.java`（JUnit4，4 用例，内置
    零依赖 MiniJson 解析器，避开单测环境无 org.json 实现）——全样本解析、v2 信封不变量
    （含 legacy paste 仅 requestId 的遗留路径）、动作拼写与 `ShortcutButtonConfig` 常量逐字
    对齐、组合键边界（1–4 键/无重复/holdMs 20–500）接受合法并拒绝 6 个越界样本。
    `testDebugUnitTest` 18/18 + `assembleDebug` + `lintDebug` 0 error。
  - 跨语言发现并固化：宏步骤 type 大小写不敏感（接收端 `ToLowerInvariant` 归一），
    样本 "keychord" 拼写与产品常量 "keyChord" 的差异被确认为合法而非缺陷。
- **UI 重设计 P1**（用户另行授权“重新设计整个界面”，方案见 [UI_REDESIGN.md](archive/UI_REDESIGN.md)）：
  `PhoneDeckTheme` 重写 733→约 280 行（令牌 v2：live/onLive 录音红、三组语义容器、
  primaryContainer 选中、9 套遗留主题实现与 FrostedBackdropView 删除、历史 ID 迁移保留）；
  深色主按钮改饱和蓝；`VoiceLevelView`（ACTIVE→live、CONNECTING→warning）、
  `ShortcutKeyView`、`styles.xml` 浅色状态栏残留修正；主控台状态 chip 化、语音主钮 72dp、
  目标 chip 容器选中态。两轮 `assembleDebug`+`lintDebug` 通过。真机视觉走查待用户同意
  安装 UI 预览包（独立包名，不动原应用）。
- 验证边界：以上为代码通过构建/单测；无任何真机输入/音频/走查验收；改动全部未提交。
- 待办：D01–D12 决策清单与提交切分方案已提交用户待拍板；根目录 `nul` 与
  `%TEMP%vtiers.txt` 待清理授权；M0-C（需真机 Mac）与 M1 起阶段未开始。

## 2026-09-29 按规格执行·M0 第一批

- 用户授权按 [开源发布规格 1.1](release/OPEN_SOURCE_RELEASE_SPEC.md) 执行 M0 第一批，基线 HEAD a5ade04。
  本轮六个子任务：现场盘点、规格修订 1.1、文档同步、CI 假绿修复、契约测试台、USB 只读冒烟。
  全部改动均未提交（已核 `git status`：仅 M/??，无暂存）。
- 现场盘点（全程只读）：README/HANDOFF/spec plan 三处 diff 为上一轮规格文档遗留，可继续编辑；
  `ReceiverStatusWindow.cs` 与三个 `packages.lock.json`（ILLink.Tasks 8.0.31→8.0.30，疑 restore
  环境差异自动产生，已核 diff）为他人源码 WIP，本轮全程 off-limits 未触碰。
- 规格修订：OPEN_SOURCE_RELEASE_SPEC.md 升 1.1（:3），六项评审结论落档——REVIEW-001/002/003/004/005
  采纳（§22 新增 D12 .NET 8→10 迁移决策含 2026-09-29 工具链复现事实 :609；§1 行内数值明确为提案值、
  以 D03/D04 冻结为准；D10 补外测招募；§3.3 补 PhoneDeckDataDirectory.cs；§5 明确 N/A 审批角色），
  REVIEW-006 部分采纳仅入 §26 修订记录（:671），待 §17/§19 落实，事项仍开放。
- 文档同步：按规格 §3.2 清理 README/ARCHITECTURE/PROJECT_HANDOVER 共 15 处过时描述
  （WPF→WinForms 轻量托盘、九主题→浅/深两套、“Mac 未真机”→2026-09-14 两轮真实 Wi-Fi 听写闭环
  但不等于全场景通过、“缺 LICENSE”→根目录 MIT LICENSE），README 新增「数据目录说明」小节（:145）。
  发现未改：README.md:59 仍写“蓝紫渐变麦克风”图标（实为 Luma 暖白环体）、PROJECT_HANDOVER/
  ARCHITECTURE 多处版本号漂移、AGENTS.md 同类过时描述，超出本轮范围可另行安排。
- CI 修复：ci.yml 消除 B03 假绿——断言步骤移除 continue-on-error，任一上游工件下载失败时降级必写
  `$GITHUB_STEP_SUMMARY`『B03 SKIPPED (DEGRADED)』并发 `::warning::`（ci.yml:214-241），不再静默通过；
  其余 11 处 continue-on-error 逐一确认（9 处上传告警 + 2 处下载降级入口）。静态复核通过，
  未在云端触发实际运行验证。
- 契约测试台：新增未跟踪 `contracts/`（8 域策略契约、schema、合法/非法样本、tools/validate.py），
  补齐评审缺口 §16.2 全部 8 行；`X-PhoneDeck-Protocol` 头 `^[1-2]$` 标为契约收紧目标态，
  description 写明接收端现状（仅拒 >2），新增非法样本固化差异。
- USB 冒烟：PHONE-A（SM-G9880 / Android 12 / SDK 31）只读 ADB 检查，未安装、卸载或清理任何包；
  设备现装 `com.codex.phonedeck.preview` 1.6.0-dev.18-ui-preview (versionCode 24)，正式包
  `com.codex.phonedeck` 未安装。报告 `release-evidence/usb-smoke-2026-09-29/phone-a-report.md`。
  8 项 NOT_RUN：USB 音频实测、输入注入、配对/授权/撤销、安装/渠道迁移、运行态 dumpsys、
  蓝牙/LAN 8766/mDNS、Typeless 与三输入法矩阵、锁屏/TLS/iOS。
- 验证门（各子任务执行并报告，均通过、0 轮返工）：
  `.\gradlew.bat :app:assembleDebug`；`.\gradlew.bat :app:lintDebug`；
  `dotnet build work\phone-deck\windows\PhoneDeck.Server\PhoneDeck.Server.csproj -c Release`；
  `dotnet test work\phone-deck\windows\PhoneDeck.Server.Tests\PhoneDeck.Server.Tests.csproj -c Release`（91 项）；
  `dotnet build work\phone-deck\macos\PhoneDeck.Receiver\PhoneDeck.Receiver.csproj -c Release`（跨平台编译）；
  `dotnet test work\phone-deck\macos\PhoneDeck.Receiver.Tests\PhoneDeck.Receiver.Tests.csproj -c Release`（跨平台）。
  以上仅代表“代码通过构建/测试”；USB 冒烟为只读检查，未安装任何包，渠道迁移决策 D05 未决，
  两者均不构成 60 组验证中的真机/外部验收。
- 交接撰写轮亲自复跑：`python tools/validate.py`（contracts/ 下）exit 0——101 个 JSON、31 合法/
  47 非法样本、24 转移、7+2 规则、16 轨迹全部通过；`dotnet --list-sdks` 仅 9.0.311 / 10.0.400。
  注：契约子任务汇总字段 `validateExit:2` 与其摘要文字 exit 0 矛盾，以本轮复跑 exit 0 为准，
  字段疑为中间值笔误；6 组变异测试为子任务报告，本轮未复跑。
- 环境事实：global.json 钉死 SDK 8.0.425 且 rollForward=disable（global.json:3-4），本机仅存
  9.0.311/10.0.400，仓库内直接 `dotnet` 构建不可用，本轮以 SDK 10 从 C:\ 目录构建 net8.0 通过；
  Android 构建须 `JAVA_HOME=E:\Android\Jdk17\jdk-17.0.20.1+1`（见 HANDOFF:972 既有记录）。
  根目录异常未跟踪文件（仅记录未删，均不应入库）：`nul`（现 51 字节、09-29 13:01，较盘点时的
  0 字节 12:15 有变化，疑又一 stray 重定向写入；cmd 下 `del nul` 命中设备，清理须用
  `del \\?\E:\...\nul` 并经用户确认）、`%TEMP%vtiers.txt`（669 字节，规格编写草稿遗留）。
- 未做与待办：M0-B 剩余消费端接线；M0-C 及 M1 起各阶段；60 组验证中的真机/外部验收（L3/L4）；
  D01–D12 决策待用户拍板（D05 手机正式安装通道直接阻塞 Samsung 迁移）；REVIEW-006 在 §17/§19 落实；
  云端 CI 实跑验证 B03 修复；README:59 等遗留过时文案清理；`contracts/`、`docs/release/OPEN_SOURCE_RELEASE_SPEC.md`、
  `release-evidence/` 及本轮全部改动入库（提交时须一并纳入，避免规格链接悬空）。
  会话开始前已存在的未跟踪 `docs/archive/UI_REDESIGN.md` 非本轮产物，未触碰。

## 2026-09-29 开源可用性与全端兼容规格（最新文档）

- 用户要求完整 spec，加入各方面验证，供其他模型审查；本轮仅文档，无产品实现/安装/发布。
- 新增 [开源可用性、全端兼容与发布验收规格 1.0](release/OPEN_SOURCE_RELEASE_SPEC.md)：
  当前事实与证据边界、R0–R3 分档、完整需求、60 组验证及高风险详细步骤、证据模板、
  放行标准、实施依赖、待决策和独立模型评审提示。新增设计/性能参数待评审，不冒充批准方案。
- 基线 HEAD a5ade04；读取时 Windows ReceiverStatusWindow.cs 与 packages.lock.json 已有未提交修改，
  本轮保留。文档同时说明托盘/直接启动服务的数据目录差异及 B03 CI continue-on-error 的发布门风险。
- 同步长期规格入口，纠正旧“Mac 未真机/缺 LICENSE/WPF/九主题”摘要的使用边界，保留历史记录。
- 验证：文档结构校验识别 26 章、80 项唯一需求、60 组完整测试编号；需求均有用例引用，
  附件本地链接、表格列数、代码围栏、示例 JSON 和空白检查通过，git diff --check 通过。
  本轮未重跑产品构建、硬件、签名或云端 CI；文档覆盖率不等于产品验证通过率。
- 待办：其他模型按附件第 24 节独立评审；处理评审意见并冻结 D01–D11 中对应阶段所需决策，
  再按用户选择的任务实施。手机正式渠道迁移与其他真机验收继续保持原未完成状态。

## 2026-09-21 UI 升级

- 用户追加要求升级 UI，继续沿用 `agent/phone-managed-desktop`；Windows dev.16 / sequence 28，Android dev.21 / code 27。
- 手机电脑设置加入设备卡片、输入法/连接分页与固定保存，切页保留草稿，离开/刷新提醒；
  保存仅更新本组 revision，防止另一组远端修改被悄悄覆盖。横屏压缩摘要，保留电脑名称和操作。
- Windows 原生状态面板采用 Luma 图标、浅/深色卡片和明确状态层级，保持按需创建/关闭释放，不增加常驻渲染器。
- 最终 Windows 发布、91 项测试与 Android Debug/Preview 构建、14 项测试通过；lint 0 error / 44 warning。
  Windows 四种状态/主题在 150% DPI 下无文字越界，10 次关闭释放验证通过。
- Samsung 独立临时包真机验证浅/深色、横屏、150% 字体、读取错误和两组草稿保留；
  受控接口验证保存一组后另一组仍携带旧 revision，409 时不丢草稿。示例设备明确标注，未读写用户配对。
  临时包 `com.codex.phonedeck.uireview`、专用 8878 反向端口、测试服务已清理，系统字体保持原 1.1。
  最终 APK 包名与版本正确，不含验收类。手机正式安装仍因原 Mac 预览证书不可用而待用户选择，不视为完成迁移。
- 本机 Windows 经签名包 28 更新成功，状态 completed，版本/序号/稳定 computerId 和两份 EXE 哈希匹配。
  窗口关闭后 12 次只读样本：托盘私有提交 13.96–14.20 MiB，工作集 57.29–58.33 MiB；
  接收服务另为 25.14–26.03 MiB / 81.01–82.20 MiB。这是现场观测，不是严格同负载性能基准。
- 产物/证据：ignored `outputs/ui-upgrade/PhoneDeck-28.zip`、`final/memory.json`、
  `desktop/layout-report.json` 与 `android/verified-final`。截图含示例标记，不冒充真实在线设备。
- 待办：选择手机正式安装通道并保留五台配对，验收真实配置读写/听写/长时共享/断线；多屏 DPI 切换和其他电脑继续验收。
  详细界面规则见 [UI 翻新](design/UI_REFRESH.md)，配置协议仍见 [手机统一设置](guides/PHONE_MANAGED_DESKTOP.md)。

## 2026-09-21 手机统一设置与精简桌面

- 用户确认手机集中配置、桌面只负责显示和重连；在 `agent/phone-managed-desktop` 实现。
  Windows dev.15 / sequence 27，Android dev.20 / code 26。此次实现取代上轮 WPF 优化方案。
- 新手机「电脑与输入法」逐台管理引擎、键位、USB 恢复、LAN 发现和登录启动。接收端校验目标、revision、忙碌状态与白名单，原子保存并热应用，不重启。
- WPF 设置/主题/Agent 编辑器及桌面录音热键移除，改为 WinForms 小窗口与托盘；关闭窗口释放控件。保留程序旁 data 默认目录和显式环境变量，避免重启后丢失原电脑身份。
- 手机布局不再自动接受电脑覆盖；共享麦克风从手机主动启停，不跟随遗留 shared.requested。手机可导入并验证签名更新 ZIP。
- Windows 构建/发布与 91 项测试通过；Android Debug/Preview、14 项单测与 lint 通过（45 warning、0 error）。配置 API 实测热切换/恢复及无效请求拒绝通过，10 次窗口释放探针通过。
- Windows 已通过签名更新流程安装，固定产物版本/哈希与身份检查通过。输入法恢复 Typeless，原配对令牌与手机备份一致。
  私有提交现场观察：旧 UI 185.7 MiB → 新托盘约 13–14 MiB；服务另约 27–29 MiB。工作集和自包含体积另计，不把短时采样当严格性能保证。
- 手机尚未安装：当前 Samsung 预览包由 Mac 证书签名，本机 Windows 证书不能覆盖。
  当前 APK、设置和 5 台电脑已备份在 ignored outputs/phone-managed/backup；没有卸载或清理手机数据。
  已询问用户选择迁回原通道并保留配置，或等待 Mac 原签名。须取得选择再继续迁移和新页面实机走查。
- 待办：完成手机安装通道选择与迁移；实测手机设置读写、离线/旧 Mac 提示、保存时忙碌保护；真实听写/共享音频/断线/跨 DPI 验收。Mac/iOS 配置接口尚未实现。
- 具体协议、测量口径与产物路径见 [手机统一设置与精简桌面](guides/PHONE_MANAGED_DESKTOP.md)。


## 2026-09-21 Windows 控制台内存优化

- 用户要求降低约 200 MB 的后台占用，同时保持性能；本轮仅修改 Windows 控制台，
  沿用 1.6 开发线，不修改音频、手机端、协议或发布序号。
- 排查发现大面积卡片阴影和整窗透明合成占用显著；改用已有细边框与 Windows 11 DWM 圆角，
  合并重复主题资源。托盘/最小化暂停界面刷新，恢复按原 2.5 秒新鲜度立即补读；网卡枚举移出 UI 线程。
  热键改为读取实时服务状态，防止后台停止轮询后缓存失效。关闭日志撤销历史、释放资源流/进程/托盘句柄，
  移除只改变驻留统计的 EmptyWorkingSet。
- 同机探针对比：旧版隐藏私有提交 210–231 MiB，新版 108.8 MiB；反复恢复后 98.6 MiB。
  显示工作集 171–178 → 150 MiB；首帧约 730–736 → 584 ms，恢复均值约 8 ms。
  不把私有提交和任务管理器私有工作集混为同一口径，EXE 体积仍约 154 MiB。
- 验证：Windows 接收端 Release 构建、86/86 既有测试通过；控制台单文件发布通过。
  隔离桌面探针已通过隐藏/恢复/最小化、内存 HTTP 热键用例、500 条日志限额和页面/编辑器走查。
  测试入口不进入普通发行产物；当前安装进程未替换，未触发真实录音或改变配对数据。
- 待办：长时驻留、多屏/DPI/旧 Windows 与真实手机听写回归；正式发版需递增版本并走既有发行流程。
  原始数据、复现脚本和限制见 [Windows 内存优化记录](archive/WINDOWS_MEMORY_OPTIMIZATION.md)。

## 2026-09-14 Luma 图标白底确认

- 用户对比实机后明确选择之前的白色背景。日/夜自适应图标统一改为白底，保留暖白环体、
  12% 前景内边距和 Luma 显示名；透明母版不变。下方透明背景探索记录是历史过程。
- Debug/Preview 构建与 Lint 通过，Samsung 覆盖安装成功；桌面实图已确认白底生效，
  截图 outputs/icon-review/luma-white-installed.png。未修改或清理用户数据。

## 2026-09-14 暖白环体启动图标

- 用户选定暖白陶瓷环体，要求无背景并授权重新生成替换。使用 GPT 内置 Image（imagegen）重新生成；
  前两次背景移除得到不含 alpha 的棋盘格图，未采用。新生成文件已检查 hasAlpha=yes。
- 新图替换 android/artwork/phonedeck-app-icon-1024.png 与日/夜五种 mipmap 密度，
  不添加彩色底板、不修改包名或用户配置。原图可从 Git 历史恢复。
- 提示词方向：单个暖白陶瓷扭转环体，保留大镂空与柔和自阴影，透明背景，
  无地面/外部投影/文字/麦克风，完整主体居中留白。标准尺寸资源由生成图缩放得到。
- 用户追加 3–5 字母显示名，采用 Luma，桌面标签和首页读同一 app_name；包名与 computerId 不变。
  透明通道像素检查：图像左上角和环体中心 alpha 均为 0。Android 26+ 使用透明背景自适应图标，
  前景留 12% 内边距，避免 Samsung 为旧式 PNG 自动套白底；日夜资源均提供。
- 最终 Debug/Preview 构建、14 项单测、Lint 通过，Samsung 安装成功；桌面名称 Luma 与环体已实机确认。
  注意 Samsung 实际将透明自适应背景显示为黑色底板（此前旧式 PNG 会套白底）；素材是真透明，
  但桌面完全无底板尚未达成，不可把文件 alpha 验证等同于 Launcher 展示。截图 outputs/icon-review/luma-installed.png。

## 2026-09-14 第二轮控制台视觉

- 用户确认按推荐参考方向实现并看真机效果。轻量页头/无边框状态行、紧凑快捷卡片、
  减少模式与语音区重复框线，五台电脑以编号/状态两行等分同屏显示；六台以上保留横向滚动。
- 浅深新版已构建安装并截图复查，保留五台原设备，未触发真实录音或外部按键。
- 字体重建真机测试发现 RejectedExecutionException：旧 Activity 探测循环遇到已关闭的线程池。
  增加取消检查及关闭竞态处理，不吞掉非关闭状态的拒绝错误，不修改网络鉴权与配对协议。
  修复后重新构建/安装，150% 字体及恢复 110% 后页面存活、五目标可见，未新增崩溃记录。
  Debug/Preview 构建、14 项单测、Lint 通过；截图为 outputs/ui-refresh/refined-light.png、
  refined-dark.png、refined-large-font-fixed.png。手机留在深色首页，原系统字号已恢复。

## 2026-09-14 主题收敛与下一版视觉调研

- 用户明确要求删除旧主题，主题选项收敛为简洁浅/深两套，历史浅/深选择迁到对应新主题，不影响设备配置。
- 查阅 Raycast iOS 与 Elgato Stream Deck Mobile 官方产品页，下一轮建议压缩页头、减少重复卡片边框、
  强化快捷键与语音主次层级。此方向仍待用户看参考后确认，不声称已完成新一轮整体重设计。

## 2026-09-14 UI 追加反馈与设备配置迁移

- 用户要求去掉快捷卡片右上角彩色圆点、恢复其他电脑入口并移除旧版 App。
  已移除装饰点；修正健康状态从离线更新为在线后语音模式出现时，底部区域未重新布局的问题。
- 空闲状态下通过已授权 ADB/run-as 备份原版与预览版私有配置到外置盘 ignored outputs/ui-refresh，
  备份目录仅当前用户可读。迁入设备、快捷键、使用设置及快捷键同步记录，四份文件 SHA256 一致；
  不迁移更新任务缓存，未输出配对令牌。主题手动切回简洁浅色。
- 新版真机设备列表包含全部 5 个原条目，4 号 Mac 在线且切换确认成功；其他离线条目不删除。
  这证明配置迁移与当前 Mac 切换，不代表其他 Windows 电脑真实听写已验收。
- 最新 Debug/Preview 构建、14 项单测与 Lint 通过；重装后无圆点首页及完整底部区域已真机截图复查。
  原包按用户要求保留数据卸载（package uninstall -k），应用列表仅剩预览包；原 APK 与配置备份可恢复。
  预览包仍不是原签名发行渠道，后续 fleet 更新必须先处理包名/签名迁回，不能直接当正式版本分发。


## 2026-09-14 Android UI 原生翻新（开发与真机预览阶段）

- 用户选定“简洁精致、接近原生、浅色/深色、少装饰”。独立分支
  `codex/native-ui-refresh` 基于 Mac 实机修复分支，不改音频或桌面接收端。
- 新增简洁浅/深主题（保留原九主题及配置）；首页固定电脑状态/设置，网格与语音区分离布局；
  原创线性设置图形、分组导航、全电脑列表、48dp 触摸入口、原生深色对话框及空值摘要修复。
- 主题切换重绑视图而非 recreate，保留会话所有者；大字体和横屏使用自适应布局。
  具体范围、设计令牌和后续桌面切片见 [UI_REFRESH.md](design/UI_REFRESH.md)。
- Mac 未携带 Samsung 原开发签名（实际证书 SHA256 前缀 `653884d0`）。新增独立
  `uiPreview` 构建类型，包名 `.preview`、独立数据，不能用作 fleet 载荷，不覆盖原应用。
- 工具链安装于忽略的外置盘 `work/tools`；JDK 17、SDK 35 和 Gradle 缓存均在此。
  正式 Gradle assembleDebug、assembleUiPreview、testDebugUnitTest、lintDebug 均通过；
  14 项单测通过，Lint 0 错误 / 33 警告。预览版已与原版并存安装到 Samsung Android 12。
- 实机复查浅/深首页、设置根页、主题、语音设置、快捷键列表、设备列表、150% 字体和横屏。
  修正快捷操作编辑入口对齐、引擎摘要刷新、设置子页背景穿透，以及横屏六列过窄问题；
  最新 APK 已重新安装，背景覆盖和横屏三列已截图复查。手机字体/旋转恢复原值。
  实际 Mac 连接显示在线；本轮未启动录音，不把连接或 UI 走查作为听写验收。
  截图保存在忽略的 outputs/ui-refresh，PR 为 #13（叠加在 Mac 修复分支）。

待办：编辑器/按键选择/更新页完整交互、离线与空态、多设备切换，以及真实点击/按住听写、
连续会话仍需验收；原渠道覆盖安装需原签名。Windows/macOS 界面尚未翻新，不能报告全端完成。

## 2026-09-14 macOS dev.3：Samsung → Mac → Typeless 真实听写闭环通过

- 在 Apple Silicon Mac（macOS 26.3.1）从源码构建并运行
  `PhoneDeck Receiver.app`；Samsung SM-G9880（Android 12，PhoneDeck
  1.6.0-dev.18/code 24）通过已配对的 HTTPS/Wi-Fi 通道控制 Mac。`PROBE` 本机
  CGEvent 与手机 `/plan` 都进入真实前台输入框，证明受控文字/快捷键路径可用。
- 修复真实 Mac 首启时的证书导入崩溃：macOS 不支持带私钥 PFX 的
  `EphemeralKeySet`，`LanIdentity` 改用 `DefaultKeySet`，并增加在隔离目录创建、
  重载证书且保持指纹/令牌稳定的回归测试。
- 修复 Typeless 的单独 `Fn` 触发：修饰键 key-up 事件现在先清除自身 flag，避免
  Typeless 把轻触误判为持续按住并弹出“Typeless 快捷键”说明。
- 修复 Electron 多进程录音探针：不再只检查第一个名字包含 `Typeless` 的进程；
  主进程、Renderer 与独立音频服务全部纳入，任一进程持有 Core Audio 输入流即确认采集。
- BlackHole 2ch 0.7.1 保持 48 kHz。Typeless 2.6.0 不列出名称含 `Virtual` 的原始
  BlackHole 设备，本机建立仅包含 BlackHole 2ch 的 2 入/2 出聚合设备
  `PhoneDeck Mic - BlackHole 2ch`，Typeless 已选择该设备。合成 800 Hz PCM 流使
  Typeless 输入电平表真实响应；手机真实语音未由 PhoneDeck 落盘。
- 用户完成两轮真实“开始 → 说话 → 停止”，并确认转写成功。手机日志记录首包约
  84–89 ms、启动确认约 257–385 ms、停止确认约 139–234 ms；最终 health 为
  `audio.streaming=false`、`dictation.active=false`、`typeless.capturing=false`，
  无残留会话。
- 自动化验证：macOS Release 构建 0 警告/0 错误，23/23 测试通过；arm64
  self-contained App 已通过 ad-hoc `codesign --verify --deep --strict`。本机按用户要求
  将 SDK、platform-tools、App 与 PhoneDeck 运行数据留在外置盘。ad-hoc 包每次重建会
  改变 CDHash，辅助功能列表必须移除旧记录、重新添加新 App 并重启接收端；正式分发仍需
  Developer ID 签名和公证。最终包已完成权限刷新并以 launchd 独立进程重开，health
  再次确认输入、音频和 Typeless 配置可用；本机首次加载 102 MB 单文件包约两分钟，
  需在更多外置盘环境判断是否为一次性安全扫描。
- 本轮只确认 Samsung + Mac 的 Wi-Fi 听写最小闭环。翻译/问答、按住模式、USB 断线恢复、
  IP 变化、睡眠/重启、20 轮与三机共享压力、Intel 包、蓝牙和 iOS 仍待验收。手机连接卡
  目前会显示尾随的字面量 `null`，属于独立的 Android 展示缺陷，本轮未夹带修复。

下一步：优先验收翻译/问答和连续断线，再推进三机共享与 iOS 原型；另需复测后续启动
耗时，避免把本次约两分钟的首次单文件加载直接当成稳定性能。下方较早记录中的
“Mac 尚未真机”是当时状态，不应覆盖本节的新证据。

## 序号24：本机Windows与Samsung实际更新成功

61dc5ea本地统一All构建通过，Windows86/Android12测试及lint通过。固定候选8e0b617149254c50ac79a4d783b37b10用原渠道生成五文件签名ZIP，独立核验签名/版本/哈希，并通过现有设备实际校验。手机协调本机Windows更新至dev.12/seq24，系统安装器将手机覆盖更新至dev.18/code24；安装后两个EXE/base.apk字节哈希与候选一致，Windows身份不变。重开手机共享，本机streaming=true，手机显示2台供音。

另一台旧Windows明确提示需要首次接入；3号失效条目保留，未删除。真人尾音、旧电脑安装与后续批量升级仍未完成，不能报告Windows/Android全项收尾。操作及证据边界见WINDOWS_ANDROID_DELIVERY.md。本轮本地签名脚本/记录位于ignored outputs，通用S4b保护入口及云端证明并未因此完成。

## 本机同渠道更新候选 sequence 24

用户明确授权本机使用原签名材料；Codex直接执行，不再调度CLI或定时任务。已核对Samsung安装版本dev.17/code23及实际APK证书，和本机debug keystore公开证书一致；更新清单私钥导出的公钥与源码信任根一致。未输出或上传私钥，不切换到历史release.jks渠道。

候选版本提升为Windows 1.6.0-dev.12 / Android 1.6.0-dev.18，两端序号24；由release-versions.json同步。此提交仅准备可追溯的构建版本；构建、签名包和设备安装结果仍待后续记录，不能标为已安装或正式开源发行。

## 2026-09-11 Windows/Android交付整理

eb1e052的运行34564477049全部通过：Windows、Android、macOS及B03 staging/transaction作业。事务131项、本轮S1/S2/S3检查均在该云端入口内运行并归档。未合并主分支、未签正式包、未做本轮设备覆盖安装。

用户要求先完成Windows/Android，再携带干净项目到Mac。已确认并备份移除scratch、根test.ps1/test2.ps1及旧implementation-notes流水笔记，正式源码测试保留；本地备份在ignored outputs/cleanup-backup中，不进入源码交付。工作副本outputs工具链与历史产物不随源码包携带，不触碰正在运行的控制台目录或其data。Mac操作入口见MAC_HANDOVER.md。

本轮只读设备检查：本机Windows dev.11/sequence23在线，VB-CABLE可用，共享音频正在传输；ADB设备列表为空。此健康检查不是尾音/升级验收。安卓实机、另一台Windows的接入/升级、与既有设备相同的APK签名渠道及更新清单签名仍需完成。

## 最新接手状态：2026-09-11 S4a

用户已取消外部CLI及定时跟踪，后续由Codex直接编码、审查、测试和交付。分支agent/b03-release-transaction基于PR10已全云端通过的0445662。

追加审查修正：历史追加保留顶层及已有版本的嵌套元数据/显式null，序列化超深时失败而不静默截断。Codex复测131通过/0失败，夹具outputs/release-transaction-tests/0449368d8b7740b6b6d75f4ec70ad357。PR11已建立，最新云端结果仍需核查。

新增内部ReleaseTransaction库：独占历史锁、pending/committed/aborted日志、原子历史追加和保守中断恢复；Commit/Abort要求有效锁与当前日志身份匹配，旧句柄不能覆盖新事务，已提交历史不会因Abort回退。库仅允许outputs夹具路径，所有结果releasable=false，不是签名发行入口。

Codex独立复核后修正Begin序号参数隐式转换，拒绝小数/字符串/布尔/非正整数，验证拒绝时历史字节不变且不创建journal。最终独立测试128通过/0失败，夹具outputs/release-transaction-tests/7d9e77e92ad44534b5a519075207e042保留；含实际子进程锁竞争、旧句柄、日志冲突与中断恢复。事务测试及单独日志归档已接入B03 CI，云端结果待新提交验证。

下一项为S4b：现有五文件ZIP的签名与可信来源验证，随后设备安装/接入/更新验收。本轮未读取现有签名私钥，未安装重启设备。历史临时笔记/scratch不提交。

更新时间：2026-09-10
当前分支：`agent/b03-release-policy`（独立工作副本 PhoneDeck-agy-delivery，基于 B03-S1 / d1c089c）
当前源码：Android 1.6.0-dev.17（versionCode 23）/ Windows 1.6.0-dev.11（发布序号 23），保留尾音修复并增加统一更新；macOS 接收端预览仍为 2.0.0-dev.3，本轮未修改
上一实机稳定基线：PhoneDeck 1.4.0
规格基线：v0.6（第 0 章为当前总体规划，其余为历史规格）
Android 配置版本：`schemaVersion=1`
通信协议：v2，并兼容 1.4.0 固定动作

## 2026-09-11 B03-S2 只读发行预检查

### B03 CI接入本地验收（后续提交）

最终云端证据：提交04456625050eeeb6aabcfb98c611a3b3d170daeb的PR运行34560740475 completed/success。Windows、Android、macOS和新增B03 staging release tests均通过；两个B03归档上传成功（candidate JSON 1119字节、报告及两ZIP归档222392084字节）。push34560739291正确去重。S1现在8场景（新增Git来源回归），S2 79断言、S3 9场景；已验证开发包组装链路，不等于签名发布或设备安装成功。下一项S4签名事务基础与来源证明，仍不读取现有私钥或运行安装器。

云端d376940运行34558957807三平台与S2 79通过，但S1在干净git status无输出时Trim空值失败，B03作业未通过。修正AutomationNull归一化后，Codex独立S1测试8通过/0失败/0跳过（新增clean/dirty/nongit来源回归，nongit使用临时Git搜索边界并恢复环境）。此次修正待新云端运行验证，不能沿用本地成功声明云端已通过。

新增依赖同轮Windows/Android产物的Windows作业，保留三平台并行与push去重。Codex独立运行Invoke-B03ReleaseTests.ps1：S2 79、S1 7、S3 9全部通过，报告outputs/ci-b03-reports/76d03b723f91460a9b8a1fbda5df294d。独立核对归档只有本轮目录，S3候选runId=f761b4d03bfa416f83b8315470a0518c一致，无裸EXE/APK或PEM/密钥文件混入归档；两个明确STAGING ZIP按预期保留。另独立验证缺输入exit1且summary.ok=false/error保留。子suite失败后的finally快照已静态核查，Grok隔离夹具验证exit7与JSON归档；该隔离证据不冒充Codex实际suite失败测试。云端新增作业仍待提交后验证，不沿用旧三平台绿灯。

- S2提交6e99881的PR10云端运行34555158882与push34555090971全部通过（Windows/Android/macOS及前置作业）。以下S3后续提交需重新核查CI，不能沿用此结果。

- 新增渠道指纹、历史序号、候选哈希与实际APK证书的只读预检查。示例渠道默认关闭且指纹为空；即使eligible=true仍releasable=false，不签名、不占用历史序号。
- Codex独立执行Test-ReleasePolicy.ps1：79断言通过、0失败，含131072字节stderr管道阻塞回归（20秒超时保护）。策略正向采用临时测试公钥和stub apksigner，不冒充真实发行批准。
- 另用JDK17/apksigner35读取真实B02 debug APK证书成功，SHA256为653884d083fef50df1a57d74ca85b1d66904b43e8886bb2cf1f35933224847ef；真实release unsigned APK被拒绝exit1。该开发证书仅观察记录，未自动写入批准策略。
- S3两类开发ZIP仍在独立审查；正式签名事务、干净提交的构建来源证明、实际设备安装/更新仍未验收。S2测试尚未接入CI，本轮没有安装或重启设备。

## 2026-09-11 B03-S3 开发ZIP组装

- 新增New-LocalCandidatePackages.ps1，输入真实S1候选并再验包内版本，输出独立GUID目录、两种STAGING ZIP及原子packages.json；完整状态仍releasable=false。
- Codex独立执行Test-LocalCandidatePackages.ps1：9场景通过，真实解压核对固定条目、三份载荷与两份接入脚本SHA256、启动器内容；第二次运行前后重新读取同一旧报告与ZIP路径验证未变。缺失/篡改/重复条目/状态/错误布尔类型/输出越界均被拒绝。
- 本次复用S1真实候选outputs/b03-review/804c5b8301a04f33a93208366762adb1及SDK35真实aapt2；未执行包内启动器或安装脚本。开发ZIP不是正式签名更新包，不证明设备安装、配置迁移或回退成功；未随包安装VB-CABLE、输入法、ADB。
- 下一项接入S1/S2/S3云端测试，随后推进签名发布事务和逐设备验收；测试通过前不作正式发行声明。

## 2026-09-11 B03-S1 开发候选目录

- 新增scripts/release/New-CandidateRun.ps1与路径/原子报告helper，复用B02验证真实暂存副本，报告三份文件的大小/SHA256、描述快照及PE版本。始终mode=staging、releasable=false，不签名、不打正式更新ZIP、不安装。
- Codex真实生成outputs/b03-review/804c5b8301a04f33a93208366762adb1，独立比对三文件哈希/大小全部一致。
- Codex独立测试7项通过、0失败0跳过：正向、重复隔离、越界、outputs根、junction祖先、缺aapt2、交换EXE。测试命令为scripts/release/tests/Test-CandidateRun.ps1，显式传入真实Server/ControlCenter/Apk/Aapt2Path。
- S1只解决开发候选与审计报告；渠道/历史序号、首次安装/旧版接入、正式签名及设备验收尚未完成。工作树commit与PE内嵌commit在报告中分别记录，不把二者混称构建来源证明。

## 2026-09-11 B02 本地与云端独立验收

- release-versions.json 为唯一版本描述；显式 Sync 同步源码/程序集属性，构建与打包默认只校验。保留各端当前版本及 Mac 历史映射。
- SDK8.0.425、六项目NuGet锁和Gradle8.9校验值已加入；统一入口强制锁还原，CI按global.json安装SDK。
- Codex独立通过：版本60断言、构建控制流8项、打包13项、六项目锁还原。最终Windows统一入口86测试/两份单文件发布通过：outputs/b02-final-windows/20260911T005424Z-b5e2f900。
- 最终Android统一入口12测试、debug/release assemble、lint通过（0错误33警告）：outputs/b02-final-android/20260911T005445Z-c3eab806。实际EXE和debug APK再经包内版本校验通过；未签统一更新包，未安装设备，release APK unsigned。
- CI新增版本、控制流、打包回归，保留三个平台。[PR8](https://github.com/leolemon777/PhoneDeck/pull/8)在提交6dd4e76的[运行34548668020](https://github.com/leolemon777/PhoneDeck/actions/runs/34548668020)全部通过，包含三个平台及前置作业，产物/报告归档通过。Mac尚未真机验收；PR未合并。B03分工见B03_IMPLEMENTATION.md，先实现不可发布的Staging报告，再补发行序号/渠道与安装候选。
- scratch/、test.ps1、test2.ps1为旧代理临时文件，保留但不提交。开发工具和构建产物位于ignored outputs。

## 2026-09-10 B01 独立审查与修正

- 编码由 Grok（构建/CI）与 agy（隔离测试）按文件分工；Codex 独立审查、运行验证和整合。
- 改为独立 run 目录、manifest/latest 状态；普通构建不递归删除历史输出。`-Clean` 为兼容提示，`-SkipTests` 为 unverified。脚本拒绝越界/祖先链接路径，失败保留阶段退出码。
- CI 调统一入口并按本次 run 归档；支持叠加 PR、同仓 head 去重与 API 失败继续构建；Mac 只归档实际 App 的 tar。
- Codex 独立通过：7 项 Windows mock 控制流测试（无 skip）、8 项 CI pure-data 检查、AST/前置探针。真实 Windows 86 项接收端测试通过，两项目编译和带原生依赖的单文件 publish/检查通过。
- Windows 成功 run：`outputs/codex-b01-validation/20260910T105926Z-87d4f353`。先前 `20260910T105004Z-74888adf` 因接收端散落 IIS DLL 被正确标为 failed；修正 publish 参数后通过。
- Android 首次验证遇到 GradleWorkerMain 类加载失败（GRADLE_USER_HOME 位于中文目录）；改用标准用户缓存后，12 项单测、Debug/Release assemble 与 lint 通过（0 errors、33 warnings）。成功 run 为 `outputs/codex-b01-android/20260910T110236Z-9c633c81`，Release 产物为 unsigned，不可交付安装。
- [PR #7](https://github.com/leolemon777/PhoneDeck/pull/7) 的[云端运行34469445810](https://github.com/leolemon777/PhoneDeck/actions/runs/34469445810)在提交a954ab1全部通过：Windows、Android、macOS、去重前置检查。真实 Mac 待验证。没有安装、重启或更新使用中的设备，不能将构建报告当作产品真机验收。
- 待办：按 [B02 实施约定](archive/B02_IMPLEMENTATION.md) 完成版本描述、源码/二进制校验和依赖锁，再推进B03候选包。下方原始 B01 声明为历史记录，以独立证据为准。

## 2026-09-10 B01 原始实现记录（审查前，状态以以上为准）

- **统一开发构建入口**：新增 `scripts/build.ps1`、`scripts/build.sh` 以及根目录便捷入口 `build.ps1` 与 `build.sh`。
  - **路径可移植**：通过脚本定位计算仓库根目录，杜绝任何开发机绝对路径硬编码；自动探测 JDK 17（JAVA_HOME / PATH / local.properties）与 Android SDK。
  - **失败即停（Fail Fast）**：启用严格模式与错误即停，任一编译、测试、单文件校验步骤失败立即以非零状态码退出，不产生伪成功产物。
  - **参数化与产物输出**：支持 `-Platform All/Windows/Android/MacOS`、`-Configuration`、`-OutputDir`（默认 `outputs/build-review`）、`-Clean` 与 `-SkipTests`。
- **Windows 控制台单文件发布及原生依赖**：
  - `PhoneDeck.ControlCenter.csproj` 增加 `<IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>` 作为默认配置。
  - 统一入口与 CI 显式发布单文件并执行**原生依赖严格检查**：验证控制台输出目录仅存在单文件 `PhoneDeck.ControlCenter.exe`，且不存在散落的 WPF 原生 DLL（如 `wpfgfx_cor3.dll` 等）。
- **Android 单元测试与报告归档**：
  - 构建任务补齐 `:app:testDebugUnitTest`（与 `:app:assembleDebug`、`:app:lintDebug`、`:app:assembleRelease` 并行）。
  - 自动归档测试报告（`testDebugUnitTest/index.html`）和 Lint 报告到输出目录 `reports/android/`。
- **CI 完善与重复 CI 处理**：
  - 更新 `.github/workflows/ci.yml`，补齐 Windows 控制台单文件发布与原生库内嵌校验、Android 单元测试与报告归档、Windows/macOS TRX 测试报告上传和二进制 Artifact 归档。
  - 添加 `concurrency: group: ${{ github.workflow }}-${{ github.ref }} cancel-in-progress: true`，并将 PR 触发目标限定在 main，消除 agent 分支提交 PR 时的双重重复运行并自动取消过期构建。
- **保留三平台检查与完整验证**：
  - Windows：86 项单元测试全部通过；Server 与 ControlCenter 单文件发布校验通过。
  - Android：12 项单元测试全绿，Lint 无错误（保留既有警告），Debug/Release APK 生成正常。
  - macOS：20 项单元测试全部通过，跨平台编译通过。
  - 故障注入验证：故意注入单测失败，脚本以 exit code 1 立即终止，输出目录无伪成功二进制产物。
- **约束遵守**：本次仅完成 B01，未安装或重启设备，未修改系统键盘设置，未读取签名私钥，未接触运行中进程。
- **待办**：接下来进入 B02（统一版本与依赖约束）和 B03（候选打包与正式发布流程）；另一台 Windows dev.6 一次性接入、T02 会话契约和 Mac/iOS 真机缺口继续保留。

## 2026-09-10 构建与发布计划梳理（文档）

- 新增 [BUILD_PIPELINE.md](./BUILD_PIPELINE.md)：开发构建、候选包、正式发布、设备更新四阶段，含现有命令、版本来源、四类签名、包类型、CI 覆盖和放行证据。
- 总计划 0.21 增加 B01–B06 及依赖；接下来先统一构建入口，再做版本校验与候选发布。产品 M0–M5 继续有效。
- 核对发现 CI 缺少 Windows 控制台、Android 单元测试、产物归档、版本/签名组合校验；Mac 仅构建运行器架构。PR #5 的六项已有检查均成功（push/PR 各三项），不代表缺失检查已通过。
- 修正 SETUP 中“无 Mac 接收端”、旧签名渠道及旧共享模式描述；README 补控制台原生依赖发布参数与最新顺序。
- 验证范围：源码/脚本/CI 对照；六份文档的 22 个本地链接、构建项目/脚本路径、代码围栏和 `git diff --check` 均通过。本轮没有重新编译、安装、录音、重启服务或发布软件。新构建入口和 Release workflow 均尚未实现。
- 待办：B01 起步；另一台 Windows dev.6 一次性接入、T02 会话契约和 Mac/iOS 真机缺口仍保留。

## 2026-09-10 一端发起的设备统一更新：Android dev.17 / Windows dev.11

- 用户要求在一端更新所有设备。本轮实现 Windows x64 接收端、控制台和 Android；旧电脑首次需本地接入，Mac/iOS 安装不在已实现范围。
- 电脑「设备 → 更新所有设备」打开本地导包/请求页面；手机「设置 → 设备更新」协调分发。手机前台观察请求，缓存并独立验证签名包，先结束听写/暂停共享，再更新电脑，手机最后交给系统安装。
- 发布清单 RSA/SHA-256 签名与每文件哈希校验；固定三个产物，拒绝多余/重复/越界路径和降级。LAN 保留 token/TLS/证书固定，所有写入增加 computerId 目标与自定义请求头。更新器只执行固定本机安装流程，不提供远程命令能力。
- Windows 使用请求与安装共用准入锁；有活跃音频或听写时 waiting-idle。独立工作进程备份/替换接收端和控制台，检查新版本、发布序号、computerId；失败恢复原文件。data 不参与替换。离线补更队列保存在手机，在主页前台、目标重连后再协调；取消可停止后续安装。
- 自动化：Windows Release、自包含 server/control-center publish、86 项测试通过；Android assembleDebug/assembleRelease、lintDebug、12 项测试通过。保留既有 lint warning，无错误。补测了签名与内容篡改、路径/重复条目、部分替换失败回滚、身份保留、并发音频准入和大小上限。
- 本机实测：先本地接入 dev.10/sequence 22。使用签名但故意错误健康版本的测试包，确实启动检查失败并恢复 dev.10；随后正常包自动更新到 dev.11/sequence 23。共享流活跃时使用未来序号测试包得到 waiting-idle，未重启。测试包仅在 outputs，不能交付安装。
- 手机发起电脑更新实测：在受控 dev.10 基线下，dev.17 手机通过已配对 LAN 下载、校验并回传约 111 MB 更新包，调用安装接口；本机接收端和控制台重启到 dev.11，手机逐设备结果确认为「更新完成」。原电脑 ID 与发布 EXE 哈希保持预期；运行目录两个 EXE 与最终构建完全相同。
- 安卓实测：USB 首次接入 dev.16，随后通过产品下载/签名校验/UpdateApkProvider 和系统安装界面更新到 dev.17，不是用 adb 安装冒充自更新。已允许 PhoneDeck 的安装权限并点击系统更新确认。versionCode 23、firstInstallTime 仍为 2026-09-07 14:23:14，最终拉取已安装 APK 哈希与构建一致。主题、共享语音模式、25 个按键和原配对记录保留。
- 设备结果：手机实际 1号「往里走的COMPUTE」仍为 dev.6，LAN 在线但没有更新 API，尚未部署；本机为手机 2号，dev.11 已完成；手机 3号为旧的同名离线/配对失效记录，保留并如实显示，不擅自删除。旧文档的电脑编号与手机槽位有差异，以 computerId 为准。
- 交付：outputs/fleet-updates/PhoneDeck-统一更新-23.zip（后续从一个入口分发的签名包）；PhoneDeck-首次接入统一更新.zip（旧电脑一次性本地接入）；运行目录另存 PhoneDeck手机端-dev.17-统一更新.apk。首次接入不会搬移或覆盖 data；本地脚本经语法检查，未在另一台电脑执行。
- 开发更新私钥位于 Git 忽略的 signing 目录；APK 使用与现有手机相同的开发证书，未把 unsigned release APK 当作可安装包。未发布正式 GitHub Release。使用/发布协议详见 FLEET_UPDATES.md。
- 仍待真实多设备验收：另一台首次接入后的整批更新、离线设备恢复后的自动补更、不同 Android 厂商的安装/后台限制、断电恢复。已有单机与手机闭环不等于这些场景全部通过。
- 测试结束后回到手机主页，恢复原有共享麦克风供音；本机 health 再次确认 shared/streaming=true、dictation.active=false。未操作输入法的真实转写触发键。

## 2026-09-10 停止后丢最后几个字：Android dev.15 / Windows dev.9

- 用户反馈：说完后不到一秒停止，最后几个字缺失；本轮只处理音频截尾。
- 确认的源码缺陷：AudioStreamer.stop 直接 disconnect，未发送 HTTP chunked EOF；
  SharedAudioBroadcaster.stop 中断发送线程，丢弃尚未消费的队列；Windows ReadAsync
  取消/IOException 跳过正常排空；听写只等 2 秒而音频最多排空 3 秒；
  Provider 为空后立即停 WASAPI，忽略重采样/设备仍持有的尾帧。
- Android：立即停止 AudioRecord，但已读 PCM 继续发送；关闭请求输出以发送 EOF，
  读取电脑响应后断开。共享队列可 finish，先消费队列再返回 EOF；各目标并行收尾、
  最长 8 秒看门狗；前台服务与 CPU/Wi-Fi 锁保留至收尾完成。启动/停止锁避免停止后再次开录。
- Windows：正常 EOF、取消和网络断开均排空已收到且已放行的 PCM；Provider 排空后
  继续供静音 400ms，再停输出/回调听写结束；managed 停止等待预算统一为 4900ms，
  超时仍安全清理但不报告尾音完整。Android stop 请求读取预算为 12 秒。
- 共享模式：手机队列从 500ms 收至 120ms，Windows 共享缓冲最多保留最近 120ms；
  网络突发积压时淘汰旧帧，避免长期落后及溢出时丢最新词尾。managed pre-roll 不受此限制。
  这不是网络丢包修复，严重拥塞仍可能损失旧音频；原生输入法停止也无法补收停止后的声音。
- 新增可替换播放后端，回归测试用延迟设备模拟 Provider 已空但尾帧尚未输出；
  同时覆盖 managed/shared × EOF/IOException/取消、未确认启动不放行、
  排空失败、引擎等待顺序、共享缓冲保留最新帧、HTTP EOF/响应与发送队列结束。
- 验证：Windows Release 构建/自包含 publish 通过；74 项测试全部通过。
  Android assembleDebug、assembleRelease、testDebugUnitTest（10 项）及 lintDebug 通过；
  lint 无错误，仍有既有 warning。release 未配项目签名，交付使用已验证的 debug 签名 APK。
- 本机已备份 dev.8 并部署 dev.9，health 确认版本且手机共享流自动重连；
  部署保留原 data/电脑身份/配对资料，发布 EXE 哈希一致。
  备份：outputs/audio-tail-fix/backup-20260910-023548。
- 手机包：运行目录 PhoneDeck手机端-dev.15-尾音修复.apk，versionCode=21。
  用户接入 USB 后，拉取当前安装 base.apk 并核对签名：与修复包一致（653884d0…），
  不是历史文档 df327953… 那把长期证书。adb install -r 成功，dev.14→dev.15；
  firstInstallTime 保持 2026-09-07 14:23:14，未卸载/清数据；重建 reverse，App 冷启动无崩溃。
- 真机共享闭环：手机开启共享后本机 health 为 shared/streaming=true，引擎 capturing=false；
  点击停止后 health 在本轮轮询约 579ms 内变 false，日志 drained→sessionStopped 间隔约 411ms，
  没有 uploadCancelled/断开异常；AppOps 确认 RECORD_AUDIO 不再 running。
  本次流 received=2484480 bytes，droppedStaleBytes=10560（共享低延迟策略的旧帧舍弃，不能宣称零丢帧）。
  随后再次开启共享成功，恢复用户原本的供音状态；未替用户启动或停止 Typeless。
- 交付包：outputs/audio-tail-fix/PhoneDeck-尾音修复升级包.zip（手机 APK、Windows 单文件 EXE、
  UPDATE.md、SHA256SUMS.txt）。其余电脑尚未部署，需按说明保留各自 data 进行更新。
- 待完成：真实说话末尾数字/短句的两模式识别完整率、其他电脑升级与回归。
  本轮没有将用户音频落盘，也没有把自动化尾帧或真机供音测试写成输入法识别 PASS。

## 2026-09-10 面向开源发布的总体规划 v0.6

- 用户确认长期方向：Android/iOS 手机任意搭配多台 Windows/macOS，适配 Typeless、
  微信输入法、豆包输入法、千问输入法等，支持共享麦克风、点击/按住/电脑触发与多个主题。
- 已将完整总规划写入 [spec plan.markdown](../spec%20plan.markdown) 第 0 章：
  当前能力/缺口、平台矩阵、推荐架构、动态设备目录、扫码与逐手机授权、会话和状态、
  引擎分级、iOS 原型、安装/虚拟音频、主题/无障碍、配置升级、开源维护、
  M0–M5 路线、量化验收、资源与工期、风险退路及 T01–T08 首批任务。
- 首轮容量建议为一台手机连接五台电脑，10 台只作探索；不写死三台，也不承诺无限并发。
  快捷键目标与共享音频接收组独立；多手机首版按每接收端单音频源所有权管理。
- 技术方案/排期是建议，方向是用户已确认；没有修改源码、协议版本或配置 schema。
  旧规格保留并标记为历史，其旧 90–150 小时总估算不适用于现在的四端范围。
- 发现源码的电脑持久化 shared 请求可触发手机采音，与旧“重启不恢复/仅手动”规格有差异；
  新规划建议明确授权、请求有效期、停止优先和会话代次，尚未实施行为修复。
- 官方资料核实：iOS/Android 后台开麦与持续录音约束、Bonjour 本地网络权限、Apple
  外设/审核边界、.NET 8 支持结束日期；来源和核实限制集中在规格 0.20。
- 同步 README、AGENTS、ARCHITECTURE 和 PROJECT_HANDOVER 的版本/规划入口；
  历史部署证据保留，不把过去测试当成本轮测试。
- 本轮验证：git fetch 后本地基线与 origin/main 一致；只读核对源码版本、CI、
  LanIdentity 与 MainActivity 共享请求行为；文档 diff/链接/章节检查。
  本轮没有执行构建、手机安装、真机录音、服务重启或发布。
- 下一步：T01/T02 当前基线与契约；按硬件条件开展 T03 Mac 与 T04 iOS 原型；
  T05 无 USB 配对设计、T06 引擎产品核实。公开发布前需所有者确定许可证和分发资源。

## 2026-09-10 1号电脑接收端部署 dev.8 + 启动脚本防身份漂移修复

- 1号电脑运行目录 `PhoneDeck.Server.exe` 从 dev.6（9月4日）升级为 **1.6.0-dev.8**
  （61 项测试全绿后 dotnet publish 单文件替换，旧 exe 备份 `.bak-dev6`，data 未动）。
  手机配对身份 31dc403f 保持、LAN 令牌有效、共享音频流自动重连、
  `/api/health` 出现 voiceEngine 块、`/api/config/voice-engines` 正常返回
  （typeless 激活，含 doubao/wetype 实验档案）。2号电脑（.100）仍为 dev.6 待升级。
- **发现并修复部署陷阱**：`StartOrRepairPhoneDeck.ps1` 不设 `PHONEDECK_DATA_DIR`，
  服务端会回退 `%LOCALAPPDATA%\PhoneDeck` 生成新身份（9月9日晚测试控制台时已生成过一个
  ee03b436 幽灵身份），导致手机 LAN 配对失效。修复：脚本内固定
  `$env:PHONEDECK_DATA_DIR = $PSScriptRoot\data`；两个 ps1 补 UTF-8 BOM 修复
  Windows PowerShell 5.1 按 ANSI 解析中文注释的报错；仓库 scripts/windows 同步（7c7e4e6）。
- 注册了缺失的登录自启计划任务 "PhoneDeck Receiver Auto Start"（此前服务端一直靠手工启动，
  重启即失联）。运行目录与仓库脚本均已带补丁。
- 顺带结案（另见记忆）：PC2 401 之谜 = 排查时 curl 用 `Authorization: Bearer`，服务端只认
  `X-PhoneDeck-Token`；PC2 接收端 dev.6 在 .100 一切正常。

## 2026-09-09 dev.14：设置页模块化——根列表 + 三子页（1号电脑）

- 用户实测反馈：设置单页平铺（9 张主题卡占满一屏多），常用语音设置被压在
  底部，"要一直往下拉才能找到"。改为 iOS 式模块化导航。
- **根列表页**：一屏零滚动。三个入口行（图标磁贴 + 标题 + 当前值摘要 +
  "›"）——外观主题（当前主题名）/ 语音输入（"手机控制 · 点击说话"式摘要）/
  快捷键与布局（按钮数）；Wi-Fi 保活作为单一开关内联在根页，不再单独占节。
- **三个子页**：外观主题（原 9 张预览卡整体迁移）、语音输入（工作模式 +
  点击/按住；共享麦克风选中时"听写方式"整节收起 GONE，不再灰置占位）、
  快捷键与布局（编辑入口 + 导入/导出）。
- **实现**：单 Activity 内 FrameLayout 页面栈，子页右滑入/根页视差左移
  （230ms，Decelerate/Accelerate），返回键先退子页再退出；四页视图一次性
  预构建，切主题不再 recreate()，改为原地重载界面并直接停在主题子页；
  摘要在 popPage/onResume/导入成功后刷新。触感、无障碍播报、按压缩放
  反馈与原实现一致。
- 验证：本机 javac 全量自查通过（PyCharm JBR javac 21 -source 17 +
  robolectric android.jar，仅既有 deprecation 警告）；**assembleDebug、
  lint 与真机验收待 2 号电脑**（1 号机无 Android SDK）。行为无协议变更，
  仅 Activity 内部 UI 重排；所有 prefs 键与 ShortcutSettingsActivity、
  导入导出链路保持不变。
- 待办：2 号机构建 APK 后真机走查四个页面切换动画、共享模式收起、切主题
  原地刷新、返回键层级。

## 2026-09-08 Windows 控制台图标清晰度修复

- 本机控制台改用透明底蓝青色麦克风，替换缩小后难辨认的深色立体图标；窗口、托盘和 EXE 共用清晰配色，兼容现有深浅主题资源路径。
- 矢量母版：`design/phonedeck-console-icon.xaml`；运行 `powershell -NoProfile -STA -File scripts/windows/Build-ControlCenterIcons.ps1` 可重建 PNG 与包含 16/20/24/32/40/48/64/128/256 px 的 ICO。
- 验证：控制台 Release 自包含 publish 成功；Windows 接收端 Release 构建零警告/错误；现有 61 项测试全部通过；16 px ICO 解码及透明角检查通过。
- 已部署至本机 `PhoneDeck电脑控制台/PhoneDeck.ControlCenter.exe`，校验发布文件哈希并重新打开；接收端原进程持续运行。旧控制台备份在本地忽略目录 `outputs/console-icon-backup`。
- 待办：其他电脑在下次更新控制台时同步图标；此前音频、多机及 Mac 验收待办继续保留。

## 2026-09-07 dev.13/Windows dev.8/macOS dev.3：语音引擎档案化——开源多引擎适配（1号电脑）

- 目标：开源发布后用户不一定用 Typeless。把“手机控制听写”链路改为
  **引擎档案（Engine Profile）驱动**，三端一致：Windows / macOS / Android。
- **档案系统**（Windows `VoiceEngineProfile/Catalog/Settings`，macOS
  `MacVoiceEngine*`）：JSON 描述每个语音软件的进程名（录音探测，包含匹配）、
  各模式快捷键与触发方式；内置 `typeless`（配置自动读取，唯一已验证）、
  `doubao`（实验，Ctrl+D toggle）、`wetype`（实验，无默认快捷键、必须手动
  配置、hold 触发）。用户在 data 目录 voice-engines 子目录的 JSON 档案中按 id 覆盖/新增，
  零代码二开；`voice-engine-settings.json` 选激活引擎 + 最高优先级快捷键覆盖。
- **hold（按住说话）语义**：微信输入法等按住式引擎，开始=按下保持、结束=释放。
  Windows `KeyboardInput` 新增 ChordDown/Up 原语（部分失败即释放），控制器
  `BeginOnce/End` 统一 toggle/hold；任何异常路径（探针失败、断流、退出）都
  释放按键；重复 End 幂等（重复 keyup 安全空操作）。macOS 对等
  （`MacChordHold` + `SendChordDown/ReleaseChord`）。
- **接口重构**：`ITypelessController` → `IVoiceEngineController`
  （macOS `IMacVoiceEngineController`），`DictationSessionManager` 面向新接口；
  麦克风虚拟声卡校验三态化（null=无法校验不阻断，仅 typeless 可硬校验）；
  遗留 `action:"typeless"` 路由到当前激活引擎。
- **健康协议**：`/api/health` 保留旧 `typeless` 块（从当前引擎映射，旧手机
  兼容）+ 新增 `voiceEngine` 块（id/displayName/experimental/capturing/
  virtualCableSelected 可空/modes[]含 trigger 与 configured）。Android 优先
  读新块、回退旧块；模式 chips 从 `modes[]` 动态渲染（含引擎名标签），prefs
  `voice_typeless_mode` 迁移为 `voice_engine_mode`。
- **控制台**：设置页新增“语音引擎”卡片（引擎 chips + 每模式快捷键覆盖，
  随“保存并应用”一起保存并重启接收端）；新端点 `GET/POST
  /api/config/voice-engines`；概览拓扑节点与音频状态标签动态显示引擎名。
- **验证**：Windows 61 项单测全绿（新增档案解析/合并/校验、hold 语义、
  覆盖优先级 13 项）；macOS 交叉编译通过 + 20 项测试全绿；Android javac
  全量 26 文件自查通过。**豆包/微信输入法未实装真机验收**（用户决定暂不
  安装），档案标注 experimental，核对清单见 docs/guides/VOICE_ENGINES.md；
  Typeless 回归待下次实机使用时观察。共享麦克风（shared）模式零改动。
- 文档：新增 `docs/guides/VOICE_ENGINES.md`（Schema、示例档案：千问/微信客户端/
  doubao-murmur、核对清单）；README/SETUP/MACOS_SETUP/ARCHITECTURE/AGENTS
  措辞引擎无关化。

## 2026-09-07 dev.11：主题改为九套——保留冰川玻璃与纸卡，新增四款设计稿风格（1号电脑）

- 应用户提供的四份设计稿（瑞士黑白 / 纯黑终端 / 克莱因蓝 / 包豪斯沙橙）重排
  主题：保留冰川玻璃（默认）与纸卡系列 4 套，删除 dev.10 的
  ChatGPT/Claude/Grok 三族，新增四款风格皮肤：
  - 瑞士黑白：白底黑字、细边近直角（圆角压到 4dp、卡面 1dp 细边）；
  - 克莱因蓝：蓝白科技底、主按钮深蓝三段渐变（#1E3A8A→#2563EB）、16dp 圆角；
  - 工业沙橙：暖沙底 + 碳黑细边 + 工业橙（#EA580C）主操作、近直角；
  - 极简单色：纯黑终端、白色主按钮、分类色统一灰阶、发丝边（12dp 圆角）。
- 架构回到平铺单级 `theme_id`（dev.10 的 brand×mode 两级废弃）；设置页恢复
  预览卡列表（9 项）；`save()` 顺手清理 legacy 键防迁移分支反复触发。
- 迁移：dev.10 品牌（glass→frost；gpt/claude/grok 浅→瑞士黑白、深→极简单色）、
  dev.8/9 单级 id（纸卡/soft→ivory；浅色系→swiss；深色系→mono；其余→frost）。
- 保留的渲染资产：冰川玻璃极光背景与玻璃渐变原样；纸卡 shortcutColor→surface
  逻辑恢复；Ripple pressable、防闪白 applyWindow 保留。
- 验证：1号机 javac + android-all 35 jar 全量 26 个源文件编译通过；
  **assembleDebug/lintDebug 与真机验收未执行**（1号机无 Android SDK，待 2 号
  电脑补做）。versionCode 17 / 1.6.0-dev.11。同日 1号机已留存 dev.9 真机
  UI 截图集：`PhoneDeck开发工作区/artifacts/ui-screenshots/`。

## 2026-09-06 dev.10：主题收拢为品牌族×深浅（1号电脑）

- 应用户要求收拢主题：只保留冰川玻璃（默认）与 2026-09-02 做的
  ChatGPT / Claude / Grok 三套 AI 产品风格（原提交 97cc210 在
  `agent/multi-pc-1.6.0` 分支，一直未合入 main）；删除 dev.8/9 的软色纸卡
  4 套与历史配色 9 套，以及 Gemini/Hermes/豆包三族。
- PhoneDeckTheme 重构为"品牌族 × 深浅模式"两级存储
  （`theme_brand` + `theme_mode`：auto/light/dark）；旧 `theme_id` 首次加载
  一次性迁移（soft→玻璃+auto、深色系→玻璃+dark、gpt/claude/grok 实例→
  对应族，其余→玻璃浅色）。
- 冰川玻璃沿用 main 的 frost 渲染原样（极光背景、玻璃渐变、玻璃语音坞）；
  GPT/Claude/Grok 调色板与 Grok 灰阶单色皮肤从 97cc210 原样移植；
  pressable 换回原生 RippleDrawable 手感；深色主题 applyWindow 预刷窗口
  底色防启动闪白。
- 设置页外观区改为：深浅三选（跟随系统/浅色/深色）+ 4 张品牌卡
  （上浅下深双半预览），点按即存即 recreate。
- 适配：MainActivity `pressableRoundRect` 返回类型放宽为 Drawable。
- 验证：1号机无 Android SDK，用 PyCharm JBR javac + android-all
  framework jar 对 app 全部 26 个源文件编译通过；**assembleDebug/lintDebug
  与真机验收尚未执行**，待 2 号电脑或后续补做。versionCode 16 /
  1.6.0-dev.10。

## 2026-09-05 Windows 内存优化：接收端工作站 GC + 控制台托盘裁剪（1号电脑）

- 背景：Server 吃满 Server GC 每核建堆（20 逻辑核实测 Private 提交 515.6MB /
  60 线程，实际存活对象仅几 MB）；ControlCenter 托盘常驻 WS ~270MB，属
  WPF+WinForms 框架基线（日志已有 180 条上限，代码无泄漏）。
- Server csproj 显式 `ServerGarbageCollection=false`；实测 Private 515.6→
  48.4MB（-91%）。ControlCenter 隐藏到托盘时 `EmptyWorkingSet` 并把状态刷新
  2.5s→10s（恢复窗口还原，刷新仅更新窗口 UI，不影响热键/托盘菜单）；托盘
  WS 307→36MB，稳态 50~80MB；任务管理器口径两进程合计 ≈82MB。
- 验证：`PhoneDeck.Server.Tests` 48/48、Release 构建零警告；实机健康检查 200、
  computerId 不变（配对身份保留）、VB-CABLE/USB 看门狗正常；托盘恢复路径仅
  代码走查未界面实测。未在长时间真实 Typeless 会话下复测内存峰值。
- 部署（1号电脑运行目录）：Server/ControlCenter 新 exe 已上线，回滚包
  `rollback/20260905-before-gcworkstation/`、`rollback/20260905-cc-tray-trim/`。
  注意 `control-center-publish/` 内无 Server exe，从那里启动会用空 data 目录
  重新生成身份，维持“Server 从部署根目录启动、数据走 %LOCALAPPDATA%\PhoneDeck”。
- 分支 `agent/memory-optimization` → PR #3。Typeless 本体 10 进程 ~1.1GB，
  为语音链路最大内存项，第三方不可优化。

## 2026-09-05 dev.9：主题选择器全量恢复（2号电脑）

- 用户要求恢复全部历史配色并把参考图 4 配色做成可选主题。PhoneDeckTheme
  重构为主题仓库：`soft` 自动档（默认，深浅跟随系统）+ 纸卡 4 套
  （奶油/云白浅色、暖黑/暖灰深色）+ 历史 9 套（冰川玻璃/柔和浅色/深海蓝/
  OLED 黑/极简墨白/极简纯黑/黄金靛蓝/黄金琥珀/黄金松绿），
  调色板与专属渲染（玻璃渐变、极光背景、单色映射、染色卡片）从 0e15bd7
  原样恢复；isFrost()/isMonochrome() 恢复真实语义。
- 设置页恢复外观主题选择器（14 项，themeOption/selectTheme 原逻辑）；
  主界面 onResume 主题 id 变化自动 recreate。
- 真机验证：主题列表正确标选（修复过自动档误显示两个选中与软色主题
  染色卡片两个 bug）、冰川玻璃切回后极光+玻璃渐变完好、软色纸卡白卡
  正常、Wi-Fi 配对在线。assembleDebug/lintDebug 通过，versionCode 15。

## 2026-09-05 dev.8：软色纸卡 UI（2号电脑）

- 应用户提供的参考图（8 屏 soft-neo 风格）整体重做手机端视觉：暖奶油/暖黑双调、
  纯色大圆角卡片（快捷键 20/连接卡 24/语音坞 28）、胶囊按钮与芯片、柔投影，
  去除冰川玻璃渐变与 FrostedBackdropView 极光背景；深浅色跟随系统昼夜
  （象牙浅色 / 浓缩咖啡深色，深色主按钮为白色胶囊+深色图标，同参考图深色 FAB）。
- PhoneDeckTheme 重写为单 id "soft" 双调色板；快捷键卡片回归白卡，预设色仅用于
  chord 点缀；设置页"外观"改为跟随系统说明，不再列主题。
- 版本 versionCode 14 / 1.6.0-dev.8。手机为外部签名(6538…)与 2号机密钥
  (DF:32…)均不一致，已卸载重装（一次性重置手机端数据），USB 插线即自动
  重新配对成功（连接卡显示"往里走的COMPUTE · Wi-Fi"）；assembleDebug/
  lintDebug 通过，真机截图验证浅色/深色两套。
- 2号机 ControlCenter 小屏三补丁（窗口钳制/数据目录/概览滚动）已提交 main
  （9e83aae，2026-09-04）。

## 2026-09-04 dev.7：配对失效可视化、USB 自愈与设备删除

- 背景：实机排查"共享麦克风只有 1号电脑能用"。根因是 2号电脑（往里走的COMPUTE）
  的配对令牌与服务端不一致（手机侧令牌被 401 拒绝或健康检查不过关），而旧 UI 把
  401 与"网络不通"都显示成"离线"，用户无从知道"插一次 USB 即可自动重新配对"。
- `PhoneDeckLanClient.probe` 改为返回 `ProbeOutcome`（在线结果 + `pairingRejected`
  标志）：任一候选地址返回 401/403，或证书指纹校验失败（含被 SSL 包装的
  `CertificateException`），即判定"需要重新配对"；新增纯逻辑单测
  `LanPairingRejectionTest`。
- 展示层：共享麦克风服务的设备状态新增"需要重新配对"；主界面 managed 模式下
  目标切换芯片显示"N号 · 需重新配对"，无障碍文案带修复指引；点击被拒设备与
  managed 听写入口的失败提示都区分"配对已失效（插 USB 自动修复）"与"当前未连接"。
- USB 自愈（既有机制，本轮确认有效）：手机 USB 直连某电脑且该电脑不在 LAN 在线
  集合时，健康轮询自动调用 `/api/lan/pair` 原位刷新令牌/证书/地址（槽位不变）。
  手机插入 2号电脑一次即可自动修复令牌失配，无需手动操作。
- 设备删除：目标切换芯片支持长按删除（确认对话框；共享麦克风运行中或语音进行中
  拒绝删除），`TargetDeviceManager.remove` 原位移除并在删除当前目标时自动切换；
  新增 `reload()`，共享麦克风服务每轮探测前重读磁盘，主界面删除/重新配对立即生效。
- 版本：`1.6.0-dev.7`（versionCode 13），debug 签名覆盖安装。
- 验证：`assembleDebug`/`lintDebug` 通过，单测 5/5（扇出策略 2 + 配对判定 3）；
  真机（Samsung SM-G9880）实测：3号幽灵槽位芯片显示"需重新配对"+ 无障碍修复指引，
  1号回归正常；经本机 `/api/shared/request` 联动开启共享后 1号
  `audio.streaming=true mode=shared`（LAN 双连接含音频流），关闭后约 3 秒停止。
- 遗留待办：① 2号电脑仍收不到共享音频——其健康探测通过但未建音频 sink，指向
  该机接收端版本过旧（无 `sharedMicrophone` 能力）或缺 VB-CABLE，需在该机控制台
  确认并升级到 dev.6+ 后复测；② 2号电脑（192.168.1.103）上部署的接收端行为与仓库
  源码不一致（同一令牌手机可达、本机 curl 401，证书指纹却匹配手机配对记录），
  需要在该机上核对实际部署版本与 data 目录；③ 3号幽灵条目（本机旧 computerId
  82f731d3 的重复配对）可在手机上长按其芯片删除；④ 共享期间用户同时开 managed
  听写会在电脑端 409 单流闸门上互抢，属已知设计边界（单手机单流），后续多手机
  并发供音需重设计 `PhoneAudioBridge.streamGate`。

## 2026-09-04 共享麦克风电脑端联动（dev.6）+ 控制台圆角

- 电脑成为共享麦克风的主开关：接收端新增 `sharedRequested` 状态并持久化到
  `server-settings.json`，`/api/health` 上报 `shared.requested`；新端点
  `POST /api/shared/request` 切换（loopback 8765 免令牌，HTTPS 8766 仍需令牌）。
  控制台概览页"连接设置"上方新增"共享麦克风联动"开关卡（Checked/Unchecked 事件，
  兼容 UI 自动化），并注册全局热键 Ctrl+Alt+M（暂不可改键）。
- Android `MainActivity` 在 USB/LAN 健康轮询里观察到任一已配对电脑 `shared.requested=true`
  即自动走共享启动路径（沿用权限检查；managed 听写进行中跳过、下轮重试）；手机上手动停止
  会抑制联动自动重启，直到电脑取消请求后解除。
- `PhoneAudioService` 通过 `EXTRA_LINKED` 区分联动/手动开启；只有联动开启的会话在所有
  在线电脑都取消请求后自动停止（"电脑已关闭共享，自动停止"），全部电脑离线时保持等待，
  手动开启的会话绝不被联动停止。
- WPF 控制台主窗口与 Agent 编辑器窗口四角改为 20px 圆角（透明窗口 + 圆角 Border + 裁剪，
  最大化自动收回圆角与边框）。
- 验证：Windows 测试 48/48、ControlCenter 与 Android assembleDebug/lint 全部通过；dev.6
  已部署本机运行目录并覆盖安装 Samsung（versionCode 12）。真机闭环：API / 控制台开关 /
  Ctrl+Alt+M 三个入口开启后约 3 秒 `audio.streaming=true, mode=shared`（前台服务+通知在录），
  关闭后约 3 秒停止且 `PhoneAudioService` 销毁；`server-settings.json` 已持久化该开关
  （跨重启自动恢复逻辑未实测）。已知边界：联动只在手机 App 存活时生效（熄屏可能延迟数秒）。

## 2026-09-03 双语音模式与“一发三收”

- Android 新增顶层 `managed/shared` 工作方式，默认仍为原来的手机控制听写；共享模式每次
  App 进程/手机启动后必须手动开启，不持久化运行状态。
- `PhoneAudioService` 以 `microphone` 前台服务持有单个 48 kHz PCM16 mono
  `AudioRecord`、Wi-Fi 锁和 CPU 锁；常驻通知与主按钮均可停止，使用 `START_NOT_STICKY`。
- `SharedAudioBroadcaster` 用同一 UUID `sessionId` 向所有合格电脑扇出。LAN 优先、当前
  USB 回退、蓝牙不传音频；每台电脑 500 ms 有界队列、丢旧帧、独立线程和 500 ms–30 s
  重连退避，单台慢速/断开不阻塞其他接收端。
- Windows `PhoneAudioBridge` 新增 `managed/shared`：managed 保留 pre-roll 与 Typeless
  状态机；shared 在 WASAPI 就绪后立即供音且不触发、停止或复位 Typeless。健康接口增加
  `audio.mode`，能力增加 `sharedMicrophone`，旧请求缺省为 managed，冲突返回 409。
- macOS 2.0.0-dev.2 新增 AUHAL 定向 BlackHole 输出、mono→stereo、有界环形缓冲、
  Typeless 配置自动查找与显式覆盖、14.2+ `AudioHardwareProcess/isRunningInput` 探针，
  以及 managed/shared 会话端点。探针不可用时只拒绝 managed，shared 仍可工作。
- 保留并合并了本工作树原有的 WPF Aether 控制台改动；控制台状态新增当前音频模式。
- 自动验证：Android assemble/lint 与 2 项扇出策略测试通过；Windows 48/48 测试与 WPF
  Release build 通过；macOS 20/20 测试与 Release build 通过。尚未执行真实三机、Mac
  Core Audio、通知锁屏、20 轮切换或两小时压力测试，不能标记为实机稳定版。

### 2026-09-03 Samsung + 单台 Windows 实机验证

- Samsung SM-G9880（Android 12）和本机 Windows 接收端均已升级到 `1.6.0-dev.5`；手机
  原有设备、快捷键和设置已通过 `run-as` 备份/恢复，电脑沿用原 `data` 目录与 computerId。
- 手机真实开启 shared 后，Android `PhoneAudioService` 为 microphone 前台服务且
  `RECORD_AUDIO` 持续 running；Windows 健康状态为 `streaming=true/mode=shared`，同时
  `dictation.active=false`、`typeless.capturing=false`，证明共享本身不控制 Typeless。
- 熄屏 12 秒后音频仍保持同一个 sessionId；执行通知使用的 STOP action 后手机录音和
  Windows 音频流均释放。再次 force-stop/启动 App 后没有自动恢复采音，符合
  `START_NOT_STICKY` 与运行状态不持久化要求。
- 在 shared 持续供音期间，经 Windows 本机 SendInput 路径发送当前 Typeless 快捷键后，
  `typeless.capturing` 可独立变为 true；再次发送后恢复 false，而 shared 的 sessionId
  始终不变，PhoneDeck managed 状态始终为 false。
- Windows 实测缺省 `X-PhoneDeck-Audio-Mode` 时健康状态为 managed；shared 占用期间
  第二条 managed 流返回 409，首流中断后状态清理完成。
- 本轮未确认最终识别文字，也未在解锁状态点击通知/主按钮做视觉验收；三电脑扇出、真实
  Mac、20 轮切换与两小时锁屏仍未测试。
- 部署注意：长期签名的 JKS 仍在，但 `signing.properties` 及独立签名备份缺失。本轮 dev.5
  APK 使用了与手机原 dev.4 不同的开发签名，因此通过可恢复的数据迁移完成安装；后续正式
  发布前必须找回长期签名参数，或再次迁移到确定的新正式签名，不能把当前开发签名当正式包。

## 2026-09-03 WPF 控制台重构（Aether）

- 用户决定停止 WinForms 视觉层，改用 `<开发工作区>\Web2WPF\05-Aether` 的 Apple 式磨砂玻璃设计系统重建控制台。
- `PhoneDeck.ControlCenter.csproj` 已启用 WPF；旧 `Program.cs`、`ControlCenterForm.cs` 与 `AgentShortcutEditorForm.cs` 保留作迁移参考但从编译排除。
- 新增模块化 `Themes/Colors.xaml`、`Fonts.xaml`、`Icons.xaml`、`Styles.xaml`、`Generic.xaml`，以及 `App.xaml`、`MainWindow.xaml` 和 WPF Agent 快捷操作编辑器。
- WPF 主窗口已实现 Aether 悬浮胶囊导航、磨砂玻璃状态卡、连接拓扑、设置开关、日志页、连接页、设备页、自定义窗口按钮和托盘常驻；原有健康检查、启停/重启、LAN 发现、USB 看门狗、开机启动、ADB 路径及 Agent 配置行为已迁移。
- Release 构建 0 警告、0 错误，服务端测试 45/45 通过；WPF 自包含发布包及其原生渲染 DLL 已更新到 `PhoneDeck电脑控制台` 并启动核对。导航切换和 Agent 编辑器打开/关闭已通过 UI Automation 验证。
- 早期 Open Design HTML 原型仍保存在 `design/phonedeck-control-center.html` 作为设计参考，不再作为实际控制台实现。

## 2026-08-31 规格升级 v0.4 与 Windows/Android 完善

- **规格文档全面升级至 v0.4**：`spec plan.markdown` 全量载入 ControlCenter 控制台、便携数据架构、Agent 增量同步、并行低延迟语音启动、Core Audio 双向状态核对与冷启动预算修复等全部技术规格；功能状态总表（F-01~F-30）完成同步。
- **Windows 服务端与控制台健壮性增强**：
  - Kestrel 服务启动增加 `SocketException` / `IOException` 异常捕获与诊断高亮，防端口冲突崩溃；
  - `TypelessStateProbe` 增加 250ms 最大耗时熔断保护，防止声卡驱动异常卡死；
  - `PhoneDeck.ControlCenter` 新增系统托盘 `NotifyIcon` 与右键菜单，关闭窗口默认最小化常驻后台。
- **Android 客户端模块化重构**：
  - 新增 `AgentSyncManager.java` 独立管理 Agent 按钮的增量网络同步与合并；
  - 新增 `VoiceSessionCoordinator.java` 集中管理会话 ID、目标电脑校验与看门狗；
  - 精简 `MainActivity.java`，所有 UI 视觉、长按退格全选删除、固定底部面板交互 100% 保持兼容。
- **自动化验证**：Windows 测试 45/45 通过、macOS 测试 10/10 通过、ControlCenter Release 构建成功、Android `assembleDebug` 与 `lintDebug` 全部通过。

## 2026-08-31 macOS 2.0.0-dev.1 预览

- 用户确认下一步转向第三台 Mac 适配；新增 `work/phone-deck/macos/PhoneDeck.Receiver`，
  同一源码可发布 `osx-arm64` 与 `osx-x64` 自包含应用。
- Mac 接收端复用 8765/8766/8767、稳定电脑 ID、USB 安全配对、证书固定、访问令牌、
  `targetComputerId` 校验和请求去重；健康检查返回 `platform=macos`。
- 新增 CGEvent 输入后端：受控键位、Unicode 文字、1–8 步受限宏、20–500 ms 按键时长，
  任一步异常时反向释放所有可能已按下的键。
- 为当前 Android 默认布局加入 Mac 兼容映射：Ctrl/Win/Alt → Command/Command/Option；
  Win+Shift+S → Command+Shift+4；Alt+Tab → Command+Tab；Win+Space → Control+Space。
- 新增 macOS ADB reverse 看门狗、`.app` Info.plist、Apple Silicon/Intel 构建脚本和
  `docs/guides/MACOS_SETUP.md` 权限/配对/验收说明。
- Windows 上 `PhoneDeck.Receiver` Release 构建成功，macOS 测试 10/10 通过；尚未在真实
  Mac 上执行构建、辅助功能授权、CGEvent、USB/Wi-Fi 或三机验收。
- 本阶段明确不声明 `phoneAudio` / `managedDictation`，`audio.available=false`；Core Audio、
  BlackHole 2ch、Typeless 会话、蓝牙、Developer ID 签名与公证仍待下一阶段。

## 2026-08-31 dev.4 新增与验证

- 新增 .NET 8 WinForms `PhoneDeck.ControlCenter`：显示接收端、Wi-Fi、VB-CABLE/Typeless、
  USB 状态，支持启动/停止/重启、LAN 发现、USB 看门狗、开机启动和 ADB 路径设置。
- 新增 Agent 操作编辑器，可替换 `agentPlan`、`agentGoal`、`agentCompact`、`agentClear`
  的名称、文本、自动回车和显示状态；接收端通过 `/api/config/agent-shortcuts` 发布，手机
  只从当前选中的电脑增量同步这四项，不覆盖普通按键和宏。
- 接收端增加 `PHONEDECK_DATA_DIR`：本机运行包与配对数据已迁到
  `<开发工作区>\PhoneDeck电脑控制台`，原
  `%LOCALAPPDATA%\PhoneDeck` 已移除，电脑身份、证书和令牌保持不变。
- Windows 测试 42/42、ControlCenter Release 构建、Android `assembleDebug` 与
  `lintDebug` 通过；`1.6.0-dev.4` 接收端、Agent 配置接口和 UDP 8767 已在本机验证。
- 新 APK 已生成到控制台运行目录，但 Samsung 当前未出现在 ADB 列表，仍需覆盖安装一次
  才能在手机端启用 Agent 自动同步。

## 给下一台电脑和下一位 Agent 的一句话

1.5.0 的源码、长期签名、Samsung 安装和一轮真实 ADB 服务断开/恢复已经完成。本轮
1.6.0-dev.2 已把目标电脑 ID 贯穿到听写、PCM 音频和快捷键，加入手机端设备切换条，并
完成独立 HTTPS Wi-Fi 通道。2026-08-30 的 dev.3 在此基础上加入候选地址并行探测、受限
UDP 自动发现、音频 pre-roll 和实验性多步宏；dev.4 再将手机录音、音频建连与 Typeless
唤醒改为并行启动，缩短按下语音键到浮窗出现的时间。2026-08-28 会话还完成：Typeless 三模式（听写/
翻译/问答）、USB 看门狗常连、Wi-Fi 保活、统一冰川玻璃主题、横竖屏
双栏、主界面编辑模式与退格连发、AI 黄金位预设、前台应用回传和配置
导入导出，均已在 Samsung SM-G9880 真机验证。双语音模式与 Mac 手机音频源码现已接入；
下一步是在第三台 Mac 验收 CGEvent、AUHAL/BlackHole 与 Typeless，再完成三机共享压力测试。

## 2026-08-30 dev.4 低延迟语音启动

- Android 升级为 `versionCode=10` / `versionName=1.6.0-dev.4`。
- 协议 v2 点击语音后立即并行启动 AudioRecord、音频 HTTPS/WASAPI 和 Typeless 快捷键，
  不再先等音频输出流建立后才发送听写开始请求。
- Windows 先请求 Typeless 浮窗并确认采集，再等待同一 `sessionId` 的音频会话；音频未能
  建立时自动关闭已唤醒的 Typeless，手机端与服务端 pre-roll 继续保护首音节。
- 退格键从 150ms 连发中分离：短按仍发送单次 `BACKSPACE`，长按则发送受控的
  `Ctrl+A` → 40ms → `BACKSPACE` 宏；方向键与 Delete 的连发行为不变。
- 语音面板主按钮下恢复固定“退格 / 回车”双按钮（回车在右）；它们不进入可编辑快捷键网格，退格仍为
  短按删除一个、长按执行一次全选删除。
- Android 健康轮询现在反向核对当前 managedDictation 的 `sessionId`、`dictation.active`
  和 `typeless.capturing`；确认会话曾稳定采集后，电脑端手动完成会在下一次可靠快照中让手机自动停止录音/PCM、清理会话并
  显示“电脑端已完成，手机已同步停止”。电脑独立启动 Typeless 不会反向触发手机录音。
- 2026-08-31 现场复现手机长期停在“正在唤醒 Typeless”：日志证明 AudioRecord 与音频流
  已在约 0.1 秒建立，但 Typeless 确认任务没有完成回调。Android 现将语音控制从普通
  快捷键单线程队列中分离，并加入 6 秒启动看门狗；超时会停止录音、清空本地会话、提示
  重试并尽力复位电脑端会话。新增 `PhoneDeckVoice` 队列/执行/确认/失败/看门狗时序日志
  与 `PhoneDeckNet` 端点失败耗时日志。
- 真机时序进一步定位到 Windows 冷启动竞态：第一次请求在约 1.6 秒后返回“音频会话不
  存在或已断开”，Android 又用同一请求 ID 重试，随后得到“Typeless 未确认开始听写”。
  Windows 的 Typeless 确认预算已由 1.2 秒增至 2 秒，音频会话预算由 1.2 秒增至 3 秒；
  正常路径一旦就绪仍立即返回，不额外等待。Android 对听写端点使用 7 秒读取预算，并且
  仅对网络传输失败重试，不再重发接收端已经明确拒绝的请求。
- 竞态修复已通过 Windows 测试 41/41、Android Debug/Release 构建和 Lint；长期签名
  Release 在保留 `firstInstallTime` 的情况下覆盖安装到 Samsung，二号 Windows 接收端也
  已替换并健康运行。修复后首轮真实“开始 → 停止”通过：启动确认约 319 ms，停止确认约
  239 ms，结束时手机录音、服务端音频、听写和 Typeless 采集均无残留。
- 随后由 ADB 从真实手机界面连续触发二号三轮，三轮均完成启动、停止并恢复空闲：首轮
  冷启动确认 2659 ms，后两轮分别为 1309 ms、1209 ms，停止确认为 276 ms、253 ms、
  271 ms；没有出现永久“正在唤醒”。再切换一号完成一轮，启动确认 443 ms、停止确认
  177 ms，最后已把手机默认目标恢复为二号。该结果证明当前手机可对两台在线电脑切换并
  完成语音启停；一号尚未替换本轮 Windows 冷启动预算修复，若要让两端二进制完全一致，
  仍需在一号部署 `artifacts/PhoneDeck-Windows-WiFi-1.6.0-dev.4`。

## 2026-08-30 dev.3 新增与验证

- Android 升级为 `versionCode=9` / `versionName=1.6.0-dev.3`。
- LAN 候选地址并行探测、最近成功地址缓存、网络恢复回调、离线宽限与退避；缓存地址全部
  失败时使用 UDP 8767 发现同一 `computerId` 的接收端，再通过原 HTTPS 密钥和证书固定验证。
- 音频改用 20 ms PCM 分块，TLS 建连期间最多缓存 1 秒 pre-roll，并记录点击、首帧、建连、
  灌入和停止时序，降低首音节丢失风险。
- 快捷按钮编辑器增加文本/按键/多步宏动作类型；宏限制 1–8 个受控步骤和 0–2000 ms
  单步前置延迟。新建 Agent 文本指令默认开启自动回车，用户可关闭。
- Android `assembleDebug`、`assembleRelease`、`lintDebug` 全部通过；Windows 接收端测试
  38/38 通过。Samsung SM-G9880 已覆盖安装并验证纯文字 Agent 卡片、自定义文本指令入口。
- 本机完成 4 秒真实按住说话验证：期间 `audio.streaming`、`dictation.active`、
  `typeless.capturing` 均为 true，松开后三项均复位为 false；未核对最终识别文本。

## 2026-08-28 会话新增（均已真机验证）

- **Typeless 三模式**：电脑端从 `app-settings.json` 动态读 `dictationMode` /
  `translationMode` / `askAnythingMode` 快捷键，经 `/api/health.typeless.shortcuts`
  上报；手机语音面板显示 模式：听写/翻译/问答 chips，`/api/dictation/start|stop`
  增加可选 `mode` 字段，停止沿用启动时的模式键。旧接收端自动只显示听写。
- **USB 看门狗**（`UsbWatchdog.cs`，默认开启）：每 2 秒检测 adb reverse，丢失自动
  重建并唤醒 App；`%LOCALAPPDATA%\PhoneDeck\server-settings.json` 可配 `usbWatchdog`
  与 `adbPath`；health 上报 `usbWatchdog` 状态。真实验证 `adb kill-server` 后自动恢复。
- **手机 Wi-Fi 保活**：设置新增开关（默认开），持 `WIFI_MODE_FULL_LOW_LATENCY` 锁。
- **主题系统**：历史版本曾提供 9 套主题；2026-08-31 按项目所有者要求收敛为唯一的
  “冰川玻璃”。设置页只显示这一项，旧配置保存的任何其他主题 ID 都会自动回退为 frost。
- **横竖屏**：主界面横屏双栏（网格 6 列 + 右侧语音面板），旋转不重建 Activity，
  听写中旋转会话不断；编辑页/键位选择器旋转保留草稿与选择。
- **主界面编辑模式**：右上角 编辑/完成 切换；编辑模式点击改按钮、长按拖动换位
  （持久化），平时长按退格/Delete/方向键连续发送（约 150ms/次），单击发一次。
- **说完自动回车（已下线）**：曾作为设置开关（默认开）在停止听写约 0.8 秒后
  补发 Enter，2026-08-28 按用户要求整体移除（`scheduleAutoEnter`、
  `auto_enter_after_dictation` 及设置项 UI 均已删除），听写停止后不再自动回车，
  需要回车时用网格里的 回车 按钮。
- **AI 黄金位预设**：合并新增 打断(Esc)、新会话(/clear+回车)、接受全部(Ctrl+Enter)、
  拒绝全部(Ctrl+Backspace)。
- **前台应用回传**：health 新增 `foregroundApp`（仅进程名，不读窗口标题），手机
  连接卡显示目标电脑当前前台应用。
- **配置导入导出**：设置页 SAF 导出/导入 `phonedeck-shortcuts.json`；导入前完整
  校验，失败不改现有配置。真机完成导出→导入闭环。
- **FocusSink**：无操作自动关闭延长到 10 分钟，便于人工验证。

## 待办（下一步严格顺序）

1. 在真实 Mac 运行 `scripts/macos/Build-PhoneDeckReceiver.sh`，固定安装到 `/Applications`，
   授予辅助功能和本地网络权限。
2. 在 TextEdit 验证文字、Command+C/V/Z、Command+Shift+4、Command+Tab、Control+Space，
   并确认没有修饰键残留。
3. 用 Samsung 与 Mac 做 USB 初配、拔线 Wi-Fi 输入、IP 变化恢复和 20 轮目标切换。
4. 与两台 Windows 做混合三机目标隔离：手机只把文字/快捷键发到当前电脑。
5. 在三台电脑开启共享后锁屏手机，分别/同时触发本机 Typeless，并验证断网、睡眠、重启自动恢复。
6. 连续切换 managed/shared 20 轮并完成至少两小时锁屏共享，检查会话、线程和缓冲无增长。
7. 回归 Windows 拔 USB 后真实 Wi-Fi 语音文字、快捷键编辑/隐藏/排序/重启持久化和蓝牙。
8. 标准 mDNS/Bonjour、凭据撤销/重配；自定义 UDP 地址发现已完成。
9. 调研报告 `outputs/PhoneDeck开发工具调研-2026-08-28.md`：第一档四项已完成；
   第二档中的受限多步宏已进入实验实现；焦点保障、按前台应用自动切配置、分页仍待完成。

## 构建环境注意（本机）

`E:\Android\...` 路径在本机不存在；构建用项目自带工具链：
`work\tools\java\jdk-17.0.20.1+1`、`work\tools\android-sdk`、`work\tools\gradle-cache`，
TEMP 指向 `work\tools\temp`。本机 adb 偶发卡死时 `taskkill /IM adb.exe /F` 后重启即可。


## Wi-Fi MVP 使用方式

1. 手机和电脑连接同一个 Wi-Fi；音频只在局域网内传输，不消耗手机流量。
2. 每台 Windows 以管理员身份运行一次 `scripts/windows/Enable-PhoneDeckLan.ps1`。
3. 每台电脑运行匹配的 1.6.0-dev.5（Mac 为 2.0.0-dev.2）接收端，首次用 USB 连接手机并建立 `adb reverse tcp:8765`。
4. App 自动读取该电脑的证书指纹、随机密钥和 LAN 地址；顶部出现“Wi-Fi 在线”后可移除
   ADB reverse 或拔掉 USB。
5. 对第二、第三台电脑重复一次；之后三台接收端同时运行，手机切换目标即可。

控制台运行包通过 `PHONEDECK_DATA_DIR` 把当前配对凭据保存在相邻 `data` 文件夹；未设置
该环境变量的传统接收端仍回退 `%LOCALAPPDATA%\PhoneDeck`。凭据不得提交到 Git。电脑
IP 变化后，手机会先使用受限 UDP 发现刷新候选地址；受限网络禁用广播时，重新连接 USB
仍可刷新无线配对资料。后续标准 mDNS/Bonjour 可作为补充发现方式。

## 本轮方案审核结论

- USB 只能连当前一台主机；普通 Hub/Y 线不可能提供三台主机并联。
- 当前蓝牙只保持一个 RFCOMM 电脑连接，且不传语音，所以不能承诺蓝牙三机语音。
- 手机端设备列表现在只把健康检查或蓝牙 `hello` 确认过的电脑记为已知设备；离线设备不可
  误选，蓝牙-only 目标会明确提示语音需要 USB 或后续局域网通道。
- 局域网必须使用独立端口、配对、消息认证和心跳，不能把 localhost 无鉴权 API 直接暴露。

## 1.6.0-dev.1 本轮代码变更

- `TargetEnvelopeValidator.cs` 统一校验 protocol v2 的 request/session/target，快捷键和
  听写入口共用同一规则；PCM 流通过 `X-PhoneDeck-Protocol` 与
  `X-PhoneDeck-Computer-Id` 请求头校验。
- Android `AudioStreamer`、听写 start/stop 均携带会话目标 ID；同一听写会话不会因目标
  状态变化而把停止命令发给另一台电脑。
- `TargetDeviceManager.java` 持久化已确认电脑的编号、名称、平台和最近在线时间；主界面
  增加目标切换条。切换只允许在线 USB/蓝牙设备，语音对蓝牙-only 目标会明确提示尚需
  USB 或局域网通道。
- 蓝牙 hello 现在回传电脑显示名，便于手机建立可读的设备卡片。

验证：Windows Release build、11 项单元测试、Android `assembleDebug` 和 `lintDebug`
均通过；尚未进行真实多电脑或局域网验收。

## 本轮完成的代码

### UI、UX 与多主题

- 历史阶段曾新增冰川玻璃、深海蓝、OLED 黑和柔和浅色四套持久化主题；当前版本已按
  项目所有者要求删除其他主题入口，仅保留冰川玻璃。
- 冰川玻璃使用原生 Canvas 绘制静态柔光背景，并以半透明渐变、白色描边和轻量阴影构成玻璃卡片；不依赖在线资源或实时模糊。
- 主界面连接卡片增加当前电脑、USB/蓝牙状态、重新检测提示和设置入口。
- 快捷卡片已改为“名称 + 组合键/文本指令”纯文字布局，移除图标块与 Emoji，保留发送中、成功和失败反馈。
- 默认第一排新增“规划 `/plan`、目标 `/goal`、压缩上下文 `/compact`”，使用已鉴权 `text` 动作并默认回车执行。
- 底部语音区加入原生麦克风图形、渐变主按钮和连续波形；输入目标编号改到面板右下方。
- 设置、快捷键管理、按钮编辑和组合键选择页统一使用主题背景与玻璃表面。
- 组合键选择器改为分组键盘网格，主动限制最多 3 个修饰键加 1 个基础键。
- 颜色选择触控面积提高到 48 dp 并加入内容描述；排序图标点击可选择上移/下移，继续保留长按拖动。
- 修正已移除箭头后仍提示“使用上下箭头”的旧文案。

本轮真机预览使用独立 Debug 包名与正式版并排安装，未卸载或覆盖正式 PhoneDeck；源码交付前已移除临时包名后缀。

### USB/ADB、音频和 Typeless 稳定性

- Android 每次听写生成独立 `sessionId`，音频流通过 `X-PhoneDeck-Session` 传递。
- Android 每 2 秒健康检查 USB；断开时立即释放 `AudioRecord`、HTTP 连接和手机本地状态。
- 停止 Typeless 请求失败时，手机仍会强制停止录音，不再让 UI 卡在听写状态。
- Windows 音频桥记录当前会话，可按 `sessionId` 主动取消并释放 WASAPI 流锁。
- 新增幂等 `/api/dictation/start` 与 `/api/dictation/stop`。
- 音频异常断流时，Windows 对本会话执行一次尽力而为的 Typeless 复位。
- 服务器退出时也会尝试清理当前 PhoneDeck Typeless 会话。
- 点击说话模式已改为单主按钮交互：同一个大按钮在空闲、启动中和听写中分别显示“开始说话”、“取消启动”和“停止说话”；用户确认移除独立“暂停/继续”。
- 停止会先立即停止手机录音，再异步等待电脑端完成 Typeless 和文字收尾。

对应提交：

- `eaa6291 Fix USB dictation session cleanup`

### PR 复审后的会话与测试通道修复

- `/dictation/start` 的重复 `requestId` 仍必须重新核对真实录音状态，不能跳过确认后假报成功。
- Typeless 状态探针不可用时启动会明确失败；停止会尽力发送一次切换，但不会在未确认时返回成功。
- 停止或断流清理失败后仍释放服务内部会话所有权，避免陈旧 `sessionId` 永久阻塞后续听写。
- 第二次停止切换前立即重读 Core Audio 状态，避免 Typeless 刚停止又被切换回开启。
- Android 音频 POST 与 `/dictation/start` 并发时，Windows 会在 1.2 秒内等待真实 WASAPI 会话登记，避免把正常的几十毫秒竞态误报成 USB 断线。
- 旧音频流先释放设备与流闸门，再触发 `AudioEnded` 回调，避免快速“停止 → 重新开始”时形成锁等待。
- 快捷键编辑页“发送测试”现在先用 USB，USB 不可用时复用主界面的蓝牙连接；USB 请求可能已执行时，只允许向相同 `computerId` 的蓝牙连接补收确认。
- USB 听写中断后重新连接时，Android 会把红色旧提示替换为“USB 已恢复，可以继续使用”，并把麦克风状态复位为已停止。
- 新增 6 个 Windows 状态机单元测试和 GitHub Actions，持续构建 Android、Windows、发布包并运行测试。

### PhoneDeck 1.5.0 可编程快捷键

- Android 应用显示名升级为“PhoneDeck 手机控制台”，版本为 `1.5.0` / `versionCode 6`。
- 主界面改为由手机本地配置动态渲染的 3 列快捷键网格；底部语音区保持固定。
- 支持编辑和新增按钮、隐藏内置按钮、删除自定义按钮。
- 支持长按拖动排序，并提供“上移/下移”无障碍替代操作。
- 支持修改名称、预设颜色、组合键或 Agent 文本指令；快捷卡片不再提供图标编辑入口。
- 支持 A–Z、0–9、F1–F24、修饰键、导航键、系统键和媒体键。
- 组合键最多 4 键，且只能包含 1 个普通键；测试动作不会自动保存。
- 支持单按钮恢复和二次确认后的全部恢复；全部恢复不修改语音模式。
- 离开编辑页时提示保存、放弃或继续编辑。
- 配置保存在应用私有 `shortcut-config.json`，使用 `AtomicFile` 原子写入。
- 配置损坏或未来版本不兼容时先保留 `.corrupt-<timestamp>.json`，再加载默认布局并提示。
- Windows 健康检查返回稳定 `computerId`、平台、架构、协议版本和能力。
- 协议 v2 `keyChord` 必须携带有效 `requestId`、`sessionId` 和匹配的 `targetComputerId`。
- 电脑端使用受控键位白名单，拒绝任意脚本、命令行、未知键、重复键和超界 `holdMs`。
- 组合键异常时逐键尽力释放已按下的键。
- 蓝牙连接新增 v2 `hello`，返回电脑 ID 与能力；旧固定动作仍兼容。

对应提交：

- `a859825 Implement PhoneDeck 1.5 programmable shortcuts`

## 本轮实际执行的验证

### 已验证

1.6.0-dev.2 安全 Wi-Fi MVP：

- Windows Release 构建成功，0 个警告、0 个错误；单元测试 14/14 通过，
  包括 LAN 密钥缺失、错误和正确三种情况。
- Android `assembleDebug`、`assembleRelease` 和 `lintDebug` 全部成功；当前 Release
  因修复工作树无 `signing.properties` 而未签名。
- Samsung `SM-G9880` 已安装 `com.codex.phonedeck` 1.6.0-dev.2 Debug。
- 底部目标切换改版的 `assembleDebug` 与 `lintDebug` 成功，已覆盖安装并完成截图核对：“1号/2号”位于语音面板右下方，顶部旧目标区与暂停按钮均已移除。
- Agent 快捷操作改版的 `assembleDebug` 与 `lintDebug` 成功，已覆盖安装并完成真机截图核对：已有 18 个按键自动迁移为纯文字，三个 Agent 指令置顶，配置中非空 `icon` 数量为 0。
- 已通过 USB loopback 自动配对；移除 `adb reverse tcp:8765` 后，手机界面仍显示
  `DESKTOP-74F6FT5 · Wi-Fi 在线`。
- 实际 HTTPS 健康检查已确认：不带配对密钥返回 401，携带正确密钥返回
  1.6.0-dev.2 和稳定电脑 ID。
- 本机防火墙已启用仅限 `LocalSubnet` 的 TCP 8766 入站规则，当前接收端
  同时监听 loopback HTTP 8765 与 HTTPS 8766。

UI 主题（Samsung SM-G9880 / Android 12，独立 Preview 包）：

- `assembleDebug` 与 `lintDebug` 成功；
- 冰川玻璃主界面、主题选择页和快捷键管理页完成截图核对；
- 主界面空闲状态与一次真实“开始听写 → 显示手机麦克风波形 → 停止”完成现场预览，未出现崩溃；
- 冰川主题下连接卡、3 列快捷键、固定语音区、浅色系统栏和设置页文字可读；
- 正式包未因本轮视觉验收被卸载或覆盖，长期签名包仍需完成最终覆盖验收。

Windows：

```powershell
& 'C:\Program Files\dotnet\dotnet.exe' build `
  work\phone-deck\windows\PhoneDeck.Server\PhoneDeck.Server.csproj -c Release
```

结果：成功，0 个警告，0 个错误。

PR 复审新增状态机测试：

```powershell
dotnet test work\phone-deck\windows\PhoneDeck.Server.Tests\PhoneDeck.Server.Tests.csproj -c Release
```

结果：6/6 通过，覆盖失败启动的同请求重试、音频登记并发等待、探针不可用、停止失败释放所有权、断流失败释放所有权和第二次切换前重读状态。Windows 自包含 publish 也已成功。

Android（长期签名已接入 Debug/Release）：

```powershell
$env:JAVA_HOME = 'E:\Android\Jdk17\jdk-17.0.20.1+1'
$env:ANDROID_HOME = 'E:\Android\Sdk'
$env:GRADLE_USER_HOME = 'E:\Android\GradleCache'
$env:TEMP = 'E:\Android\Temp'
$env:TMP = 'E:\Android\Temp'
cd work\phone-deck\android
.\gradlew.bat clean :app:assembleDebug :app:assembleRelease :app:lintDebug --no-daemon
```

结果：三项均成功；lint 为 0 error，仍有既有/非阻塞的方向锁定、硬编码界面文字和
触摸可访问性 warning。

本机 PATH 先命中 `C:\Program Files (x86)\dotnet\dotnet.exe`，该宿主没有 SDK，因此
Windows 构建必须显式调用上面的 x64 `dotnet.exe`。本机 Java/Gradle 若继承默认临时目录
会出现 `Unable to establish loopback connection`，将本轮 `TEMP/TMP` 指向
`E:\Android\Temp` 后构建正常；没有修改系统全局环境变量。

APK 元数据已用 `aapt2 dump badging` 验证：

- 包名：`com.codex.phonedeck`；
- `versionCode=6`；
- `versionName=1.5.0`；
- `minSdk=26`；
- `targetSdk=35`；
- 应用名：`PhoneDeck 手机控制台`。

长期签名：

- 主密钥：`work/phone-deck/signing/phonedeck-release.jks`，已被 Git 忽略；
- 本机独立备份：`E:\Desktop\PhoneDeck-Signing-Backup`；
- Debug 与 Release APK 的证书 SHA-256 均为
  `df32795309ee01996ccfb21804a37f558a8a095c901d850f991d0d52ea6b1d9f`；
- 两个 APK 均通过 APK Signature Scheme v2 验证；
- 密钥和密码没有提交到 Git，也不得写入 Issue、PR 或聊天。

本地服务器接口验证未发送任何真实快捷键，确认：

- 健康检查返回 1.5.0 / protocol v2 / 稳定电脑 ID；
- 缺协议的 `keyChord` 返回 400；
- 缺少或错误 `targetComputerId` 返回 400；
- 未知键、重复键、仅修饰键返回 400；
- `holdMs=19` 返回 400；
- `protocolVersion=3` 返回 400；
- 大于 64 KB 的普通 JSON 请求返回 413；
- 无音频会话时启动 Typeless 返回 409；
- 重复停止听写为幂等 200；
- 旧协议未知固定动作仍返回 400。

Samsung 真机：

- 设备：Samsung `SM-G9880`，Android 12，ADB 已授权；
- 手机原有 1.4.0 使用已经遗失的 `PhoneDeck Local` 私钥，无法无损覆盖；
- 经项目所有者明确同意，执行一次性卸载 1.4.0，并安装长期签名的 1.5.0 Release；
- 1.5.0 冷启动成功，主界面显示 18 个默认快捷键、语音区和连接状态；
- 建立 `adb reverse tcp:8765 tcp:8765` 后，手机显示绿色“USB 已连接”；
- 执行一次真实 `adb kill-server` 后，手机自动回到等待连接状态；重启 ADB 并恢复
  reverse 后，手机自动回到“USB 已连接”；
- 用同一长期签名再次执行 `adb install -r` 成功，`firstInstallTime` 保持不变，证明
  后续同签名 APK 可以覆盖升级。
- 历史版本曾把原独立“停止”控制合并到大号语音主按钮，并保留“暂停/继续”；当前版已按用户决定移除该辅助入口。
- 单主按钮版的 `assembleDebug`、`assembleRelease` 和 `lintDebug` 全部成功，并已用同一长期签名 Release 覆盖安装到该 Samsung 手机。
- 上述“开始 → 停止”真机试验只证明 Android 录音已停和服务内部标志已清，不能证明 Typeless 真实停止。项目所有者随后实测发现 Typeless 仍在电脑端录音，该结论已撤回。
- 根因已确认：当前 Windows 没有 VB-CABLE，Typeless 还选择 `Auto-detect (麦克风阵列)`；旧服务在 WASAPI 初始化完成前提前公布会话，导致 Typeless 启动后又立即收到停止切换键，Electron 可能漏处理第二次按键。
- 修复后，WASAPI 成功启动前不再公布音频会话；启动前强制检查 VB-CABLE 和 Typeless 选中麦克风；停止后通过 Windows Core Audio 会话核对 Typeless 进程是否仍在录音，仅在确认仍为 Active 时重试一次停止键。
- 修复版 Windows Release 构建 0 警告/0 错误；Android Debug、Release 和 Lint 成功，同签名 Release 已覆盖安装。当前环境点击语音后手机直接显示“缺少 VB-CABLE，未启动 Typeless”；Android AppOps 未出现新录音，Typeless `Recordings` 目录没有新文件，健康状态为 `capturing=false`。
- 项目所有者提供的 `ChatGPT Image 2026年8月26日 11_11_07.png` 已作为 Android 应用图标；原图未重绘，1024 px 母版保存为 `android/artwork/phonedeck-app-icon-1024.png`，并生成 mdpi、hdpi、xhdpi、xxhdpi、xxxhdpi 五档 `mipmap` PNG。
- 图标版 `assembleDebug`、`assembleRelease` 和 `lintDebug` 全部成功；APK 资源清单确认 160–640 dpi 图标均已打包，长期签名 SHA-256 仍为 `df32795309ee01996ccfb21804a37f558a8a095c901d850f991d0d52ea6b1d9f`，同签名 Release 覆盖安装成功，Samsung “应用程序信息”页已显示新的蓝紫麦克风图标。
- 在没有键盘注入能力的本地安全模拟接收器上完成“开始 → 暂停 → 继续 → 停止”：
  开始后 Android AppOps 显示麦克风 `running`；暂停后不再 `running`、HTTP 会话保持；
  继续后重新 `running`；停止后模拟端音频和听写状态均为 false。
- 真机执行“开始后约 180 ms 立即取消”，Android 记录采集约 233 ms 后停止，正式
  Windows 健康检查确认 `audio.streaming=false`、`dictation.active=false`，应用无崩溃。
- 当前 Samsung + VB-CABLE + Typeless 真实链路已完成“开始 → 暂停 → 继续 → 停止”：开始时服务端三项状态均为 true；暂停时手机 AudioRecord 为 inactive、电脑音频和 Typeless 会话保持；继续后 AudioRecord 恢复 active；停止后三项状态均为 false。
- 连续 20 轮真实开始/停止全部通过；每轮均确认音频、听写与 Typeless 状态，结束后无残留会话。
- 听写中执行真实 `adb kill-server` 后，Windows 自动复位 Typeless 并清除音频/听写状态；ADB 与 `tcp:8765` reverse 已恢复，手机顶部重新显示绿色“USB 已连接”。
- 压力测试发现并修复两个额外竞态：音频登记晚于 start 请求，以及旧流回调阻塞下一条流闸门。
- 本轮 Android 源码与 APK 构建通过，但当前修复工作树没有签名属性文件，因此没有卸载或覆盖手机上已有的 1.5.0；新增的“USB 已恢复”反馈仍需用长期签名包做一次屏幕验收。

### 尚未验证，不得写成 PASS

- 尚未在拔掉 USB 后执行真实 Wi-Fi 语音启动/停止并核对 Typeless 文字。
- 尚未在第二、第三台 Windows 电脑进行同时在线与语音目标切换验收。
- 已实现受限 UDP 地址发现；尚未实现标准 mDNS/Bonjour、手动撤销/重配凭据和 macOS 接收端。
- 未在真实手机上验证动态网格、编辑页、长按不误触、拖动排序和字体放大。
- 因 1.4.0 原签名私钥遗失，本次只能一次性清除旧版数据，不能声称旧版配置迁移通过。
- 同签名重复安装已确认不重新安装包，但尚未用自定义配置证明文件级持久化。
- 当前电脑已经安装并启用 VB-CABLE，Typeless 也已选中 `CABLE Output`；历史版的暂停/继续状态曾通过验证，但尚未由用户对着手机说一段固定文本并核对最终识别文字。
- 未进行连续 20 次 USB 拔插/切换；本轮只完成 1 次听写中 ADB 通道中断与恢复。
- 未验证断线发生在“音频已连接但 Typeless 尚未确认”等竞态点。
- 未验证蓝牙 v2 `hello`、自定义快捷键和 ACK 的真实连接。
- 未测试 Windows UIPI、高权限目标软件、F1–F24 和媒体键的真实输入效果。
- Windows 自包含 publish 已验证；尚未替换正式发布包、创建 Git 标签或 GitHub Release。

## 下一步严格顺序

1. 拔掉 USB，由用户说一段固定文本，验收 Wi-Fi 音频、单键开始/停止和最终 Typeless 文字。
2. 在听写启动中、正在听写和停止中分别断开 Wi-Fi，确认三端都能复位。
3. 在第二、第三台 Windows 重复安装、防火墙开启和 USB 自动配对。
4. 验收三台接收端同时在线、手机切换和音频只进入当前目标。
5. 增加标准 mDNS/Bonjour、凭据撤销/重配和设备删除交互。
6. 回归快捷键编辑、隐藏、排序、新增、删除和重启持久化。
7. 在 FocusSink 验证 F1、Ctrl+C、Ctrl+Shift+S、Win+D、Alt+Tab。
8. 使用长期签名属性构建并覆盖安装正式候选版。

## 安全和范围边界

- 不加入任意 PowerShell、CMD、shell 或脚本执行。
- 不把当前 localhost 无鉴权入口开放到局域网。
- 不提交签名密钥、ADB 私钥、Typeless 个人配置、录音或发布缓存。
- 标准 mDNS/Bonjour、macOS 和 1.7.0 多配置仍不进入本轮候选版；dev.3 的受限实验宏不得
  在完成焦点、失败处理和真机输入验收前标记为稳定。
- 构建通过不能替代真实手机、音频、Typeless、蓝牙和现场验收。
