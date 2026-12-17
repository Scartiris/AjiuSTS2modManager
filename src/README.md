# 阿九的尖塔Mod管理器 v1.0.10

面向 Windows 10 / 11 x64 的《杀戮尖塔 2》Steam 版 MOD 管理器。桌面窗口使用 WinForms 和 WebView2，核心使用 .NET Framework 4.8。游戏读取目标为 v0.115.0，支持 Mod Launch Manager 的 v1 启动方案。角色、配色与书房封面按阿九提供的美术素材设计。

## 美术资源授权

源代码遵循仓库的 [MIT 许可证](../LICENSE)。角色图、头像、书房原画及相关美术的版权由阿九大魔王保留，详见[美术作品版权声明](../ARTWORK.md)。

## 此版本的行为

- 窗口底栏显示游戏分支与版本。工坊作品从 MOD 行、右键菜单、详情和联机缺失列表打开。程序没有内置工坊浏览窗口。Steam 客户端入口单独检查权限，网页入口失败时可以复制网址。
- GameRelease.cs 校验本机 Steam 清单的应用编号、安装目录和已挂载分支。SteamWorkshopCache.cs 按 Steam 库、工坊编号及已安装的 manifest 匹配工坊快照。Compatibility.js 区分明确的范围冲突、目标版本提示、作者说明和缺失信息。没有版本上限时，较低的最低版本本身不会触发过期标记。
- ModDrag.js 用指针事件实现两栏拖动。未启用栏的顺序保存在管理器偏好中，右栏顺序由当前草稿管理。应用更改才写入游戏。联机码沿用 ST2- 和 spire2/1 格式，已识别的常见分支以 [public] 或 [public-beta] 附在游戏版本字段内。旧码无分支时可继续导入。
- 代码签名与更新包签名是两套机制。随附的是本体更新用公钥，程序不含发版私钥或 Windows 签名证书。更换更新公钥会影响已安装版本对后续版本的验证。

## 编译

1. 将完整源码目录解压到本地短路径，使用 Windows PowerShell 或 PowerShell 7 打开此目录。
2. 运行 `& .\build.ps1`。可指定 `-OutFile "D:\目标目录\阿九的尖塔Mod管理器.exe"`，目录应已存在。系统需包含 .NET Framework 4.8 及其系统 C# 编译器。
3. 运行输出的单 EXE。客户端需安装 Microsoft Edge WebView2 Runtime。首次运行自动解出匹配的 x64 WebView2Loader.dll 到管理器的本机运行目录。

随包提供 Microsoft.Web.WebView2 1.0.2903.40 必要的三个组件与许可，完整目录可以离线编译。若移除整个 lib 目录，构建脚本会从 NuGet 获取相同版本并核对包的 SHA-256。程序不附带游戏 DLL 或 Steamworks SDK。账号相关工坊操作使用目标电脑安装的游戏所附的 Valve 组件，需要有效的 Steam 账号、对应权限和正常的客户端连接。

## 三个构建目标

在解压出来的 SpireModDesk 目录中运行以下 PowerShell 命令。不需要把源码放进游戏目录。请先创建目标目录。

```powershell
& .\build.ps1
& .\build.ps1 -LocalOnly
& .\publisher\build-publisher.ps1 -OutFile (Join-Path $PWD '阿九·管理器发版助手.exe')
```

标准版与本地版分别生成中文名 EXE 和 SpireModDesk-Local.exe。标准版还支持按次传入 `--local-only`。本地版使用独立产品标识，启动时关闭本体更新、Steam 操作和公共封面请求。

## 后续发版

源文件 version.txt 定义默认准确版本号。发布下一个修订版时应先递增，例如 `& .\build.ps1 -Version 1.0.11`，验证通过后锁定该可执行文件。旧版 C# 编译器重新构建后生成的程序字节可能不同。同一已签名版本号不能换成其他文件。

- 保留 SpireUpdateKey.xml 中原有的 RSA 公钥，以维持现有玩家的信任链。公开指纹为 3DECD4BF5AF41298。签名私钥由发版助手在原 Windows 用户下受保护地使用，源码中只有公钥。备份须由作者在自己的电脑中设置独立口令。请勿上传密钥或备份。
- 发布程序使用标准版。选择原来的发版目录，检查更新说明与公开地址。将结果页列出的附件上传到相同版本的正式发行版。使用 HTTPS 目录时最后替换 SpireModDesk.latest.json。
- 更新码以 SMD1- 开头，联机码以 ST2- 开头。标准版初始默认仅检查并提醒。GitHub Releases 中的 Starter 包提供签名更新源，已有版本可通过[更新码](../docs/updates.md)接入。
- 发版助手支持本地签名、增量和完整包、给新用户的 Starter 包及可选的 GitHub CLI 发行草稿。正式发布需要作者自行确认。工坊上传只使用管理器的创作中心。

## 代码索引

| 文件 | 用途 |
| --- | --- |
| Host.cs / Desk.cs | 单实例窗口、WebView2、资源、游戏发现和受限操作分派 |
| StartupStorage.cs / BrowserStartup.cs | 应用数据、组件校验和 WebView2 缓存备用目录 |
| SteamDiscovery.cs / SteamAccess.cs / StartupAudit.cs / StartupAudit.js | 从本机定位游戏、手动连接权限检查、启动诊断与本地版保护 |
| SteamWorkshopCache.cs / WorkshopMonitor.cs / WorkshopHost.cs / WorkshopSync.cs / WorkshopSync.js | 本机工坊记录、下载回执、退订状态、草稿与索引同步 |
| ManagerUpdate.cs / ManagerUpdate.js / UpdateFormat.cs / UpdateSource.cs / UpdateSwap.cs | 更新源、签名验证、差量加载、重启安装与失败回滚 |
| publisher/ | 发版助手、签发更新码、打包和 GitHub 草稿 |
| Scanner.cs / Audit.cs / Changes.cs | 本地包和工坊扫描、按 ID 分组、PCK 资源比较、日志和更新记录 |
| Duplicates.js | 本地与工坊相同 ID 标红、双栏筛选、主文件核对与启用来源切换 |
| Config.cs | 原生设置、启动方案、应用前备份、并发检查与回滚 |
| Workshop.cs / SteamBridge.cs | 工坊公开资料缓存、Steamworks 订阅和作品操作 |
| Local.cs / Folders.cs / Creator.cs | ZIP 预览、安装和移出、发布清单、图片处理与隔离暂存 |
| Publishing.cs | 官方上传工具工作目录、提交内容校验值和版本审核状态 |
| Share.cs / CoreFiles.cs | 联机码、列表校验码、逐项主文件哈希 |
| ui.html / style.css / Theme.css | 布局、图标、主题和窗口适配 |
| app.js / Tools.js / Workspace.js | 主列表、分类、冲突检查、右键菜单、显示排序 |
| Advanced.js / Profiles.js / Coop.js | 批量操作、二分排查、播放集管理、联机与组合 |
| Creator.js / Gallery.js | 创作中心、作者作品更新、草稿和提交记录、订阅信息、封面图库与后台刷新 |
| Language.js / locales.tsv | 简体中文、英语和日语资源，界面切换及系统消息翻译 |

## 工坊链接和发布状态

普通浏览从 Desk.Open 进入 WorkshopPage，只交给 Windows 处理由程序构造的官方 HTTPS 网址。链接打开失败时向界面返回可复制的地址。只有用户在右键菜单选择客户端打开工坊时，才会检查登录会话并尝试 Steam 协议。MOD 右键菜单、项目详情、图库、缺失项和 Shift + W 都使用这一默认行为。

SteamBridge.Publish 追踪 CreateItem 和 SubmitItemUpdate 的调用及回执。PublishIssue 的阶段和新编号经 Host.cs 返回界面。草稿只在本地保存，重新打开时需要核对封面。测试新建、更新、权限受限、创建编号后失败、回执丢失和重试时，使用隔离的模拟客户端，避免产生真实工坊条目。核对客户端会话的权限检查不改注册表。

## 数据与测试

启动时未选中 MOD，显示书房。单击 MOD 后，详情和缩略图使用同一张图片。按 Esc 取消选择。

普通扫描不会加载玩家 MOD 的程序集。默认在本机记录工坊封面、标签、变动日志和管理器偏好。首次在线查询只按工坊项目编号发送公开信息请求，设置中可关掉自动查询。按编号从 Steam 客户端补图需用户选择本次读取或允许以后自动补图。客户端可能短暂显示游戏运行中。客户端连接支持 SteamAPI_InitFlat 以及旧版初始化入口。

标准版在默认模式下读取 Steam 已写好的本机工坊清单。只有用户主动选择相应操作或启用主动请求更新时才建立实时 Steam 会话。切换有效游戏资料时单独记录订阅日期缓存。旧的无归属时间缓存需要重新获取。

管理器默认资料目录为 `%LOCALAPPDATA%\SpireModDesk`。语言选择存于 `language.txt`，封面缓存存于 `Workshop` 与 `CoverImages`。另有一份离线封面缓存位于游戏目录的 `.SpireModDesk\Workshop-2868840.covers`。各机的账号、订阅数据、封面库、发布草稿和回执不参与构建。

扫描按不区分大小写的清单 ID 对本地和工坊两种来源分组。单独一份启用时继续提示重复安装，切换副本只修改列表草稿。相同显示名和同一工坊项目的不同子 MOD 不会因此被合并。联机校验码和主文件 SHA-256 只用于比较，无法证明 MOD 安全或运行时兼容。

上传新作品默认仅自己可见。更新已有作品由 Steam 核对当前作者、目标游戏、作品编号和更新时间。使用官方 `megacrit/sts2-mod-uploader` v0.4.0 工作目录时，只读入分发源及所需元数据。发布前请确认文件列表与分发权。空壳测试包仅含清单与 PNG，源码和构建程序均不属于空壳内容。

对真实配置进行写入测试时，请使用单独的游戏与配置副本。发布、订阅、取消订阅和下载请求均有真实外部效果。不要把测试作品提交到其他人的账号。源码包不附带作者的订阅清单、个人账号、游戏配置、备份或存档。

第三方组件的许可见 THIRD-PARTY.txt 及 lib/WV 目录。角色图与书房原画由阿九提供，图中题字已栅格化。源码包未包含字体文件或他人工坊封面。
