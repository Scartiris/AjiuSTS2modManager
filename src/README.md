# 阿九的尖塔Mod管理器 v1.0.18

面向 Windows 10 / 11 x64 的《杀戮尖塔 2》Steam 版 MOD 管理器。桌面窗口使用 WinForms 和 WebView2，完整版使用自包含的 .NET 10，兼容版使用 .NET Framework 4.8。游戏读取目标为 v0.115.0，支持 Mod Launch Manager 的 v1 启动方案。角色、配色与书房封面按阿九提供的美术素材设计。

## 美术资源授权

源代码遵循仓库的 [MIT 许可证](../LICENSE)。角色图、头像、书房原画及相关美术的版权由阿九大魔王保留，详见[美术作品版权声明](../ARTWORK.md)。

## 此版本的行为

- 窗口底栏显示游戏分支与版本。工坊作品从 MOD 行、右键菜单、详情和联机缺失列表打开。程序没有内置工坊浏览窗口。Steam 客户端入口单独检查权限，网页入口失败时可以复制网址。
- GameRelease.cs 校验本机 Steam 清单的应用编号、安装目录和已挂载分支。SteamWorkshopCache.cs 按 Steam 库、工坊编号及已安装的 manifest 匹配工坊快照。Compatibility.js 区分明确的范围冲突、目标版本提示、作者说明和缺失信息。没有版本上限时，较低的最低版本本身不会触发过期标记。
- ModDrag.js 用指针事件实现两栏拖动。未启用栏的顺序保存在管理器偏好中，右栏顺序由当前草稿管理。应用更改才写入游戏。联机码沿用 ST2- 和 spire2/1 格式，已识别的常见分支以 [public] 或 [public-beta] 附在游戏版本字段内。旧码无分支时可继续导入。
- 代码签名与更新包签名是两套机制。随附的是本体更新用公钥，程序不含发版私钥或 Windows 签名证书。更换更新公钥会影响已安装版本对后续版本的验证。

## 工坊动态封面

在「上传新 MOD」或「更新我的 MOD」的「工坊主封面」处选择 GIF。编辑页和核对页均可预览动画。新建时会尝试读取随包图，更新时默认保留原图，需要替换时点「选择图片」或「用随包图」。

使用 `workshop.json` 工作目录或 ZIP 时，把 `image.gif` 放在 `workshop.json` 旁，与 `content` 文件夹同级。若同时有 `image.png`，优先读取 GIF。普通 MOD 目录也可在主清单旁放 `image.gif`、`preview.gif` 或 `cover.gif`，目录内的文件会随 MOD 内容一起分发。

[Steamworks 工坊主封面](https://partner.steamgames.com/doc/api/ISteamUGC#SetItemPreview)支持 GIF、JPG 和 PNG。符合限制的 GIF 保留原字节。完整版使用 PhotoSauce.MagicScaler 0.15.0 在本机尝试把超限 GIF 缩成小于 1 MB 的副本，并检查帧数。处理失败会提示另选图片。兼容版需自行准备小于 1 MB 的 GIF。上传流程不会改写原图。

## 编译

建议在 Windows x64 上用 PowerShell 7 打开解压后的 `src` 目录。源码包含 Microsoft.Web.WebView2 1.0.2903.40 的必要组件及许可，不包含游戏 DLL、Steamworks SDK、.NET SDK 或个人数据。

### 自包含完整版

安装 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)。v1.0.13 正式版使用 10.0.405 构建，运行时版本为 10.0.16。首次还原需要 NuGet 访问，已有离线包时可传 `-PackageSource`。脚本验证 WebView2 组件及三语图解资源，生成 win-x64 单文件程序。

```powershell
& .\Build-Desktop.ps1 -OutDir .\bin\Desktop
& .\Build-Desktop.ps1 -LocalOnly -OutDir .\bin\DesktopLocal
```

默认构建不嵌入安装助手。正式构建另传 `-WebViewBootstrapper`，指定从微软取得的 Evergreen Bootstrapper EXE。脚本校验微软签名，项目校验固定 SHA-256。微软更新安装助手时需先核对来源和签名，再同步调整项目文件和 Host.cs 的摘要。安装助手本身不能离线提供完整 WebView2。

### 兼容版和本体发版助手

需要 .NET Framework 4.8 与 Windows 自带的 64 位 C# 编译器。源目录中的依赖齐全时，这两个目标可以离线编译。

```powershell
& .\build.ps1
& .\build.ps1 -LocalOnly
& .\publisher\build-publisher.ps1 -OutFile (Join-Path $PWD '阿九·管理器发版助手.exe')
```

普通构建支持命令行参数 `--local-only`。以本地模式启动时会关闭本体更新、Steam 联网操作与公共封面请求。客户端使用系统的 Microsoft Edge WebView2 Runtime，启动时会校验并解出匹配的 x64 WebView2Loader.dll。账号相关工坊操作需要已安装正版游戏、有效的 Steam 登录和相应作品权限。

## 后续发版

1. 递增 `version.txt` 并同步桌面清单里的版本。以同一版本号编译和验收两种程序，分别保存。旧版 C# 编译器重新构建可能产生不同的文件，同一通道的同一已签版本不能换成另一份程序。
2. 保留 `SpireUpdateKey.xml` 中的 RSA 公钥，公开指纹为 `3DECD4BF5AF41298`。公开仓库只包含公钥和签名的更新地址。签名由发版助手使用作者 Windows 账号下受保护的私钥完成。密钥及加密备份不得放入发行目录或仓库。
3. 分别选择完整版和兼容版程序。使用相同的版本号、主站与备用地址，生成到同一发行目录。每个通道只和自己的历史版本计算差量。首次发布该通道时旧版栏留空。助手会校验并汇总同版本的另一组文件。
4. 将两组附件加入同一 GitHub 正式发行版。完整版使用 `SpireModDesk.desktop.json`，兼容版使用 `SpireModDesk.latest.json`。上传完成并校验之前保持草稿状态。自有 HTTPS 目录先上传压缩包和补丁，最后更新签名清单。两个站点的文件应完全相同。
5. 发版助手可使用已登录的 GitHub CLI 创建草稿。工坊作品由创作中心独立提交。更新码以 `SMD1-` 开头，联机码以 `ST2-` 开头。参见[更新说明](../docs/updates.md)。

## 可重复的检查

从仓库根目录运行。第一个命令用临时游戏库模拟订阅、写入延迟、下载中、重复项和退订清理，并检查新建与更新时的 GIF 暂存、压缩与保留原图。第二个命令需要 PowerShell 7.2 或更高版本，在本地核对两种安装包、更新包、增量文件、更新源及 RSA 签名。请把 `-Folder` 指向已下载全部发行附件的目录。两个测试都不连接 Steam。

```powershell
dotnet run --project .\tests\WorkshopChecks.csproj -c Release
& .\tests\Test-Release.ps1 -Folder .\release
```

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
| Guide.js / Guide.css / lib/Guide | F1 离线图解，中英日各七页，截图使用示例数据 |
| DesktopJson.cs / SpireModDesk.csproj | 自包含版 JSON 兼容和 Windows x64 单文件发布 |
| Language.js / locales.tsv | 简体中文、英语和日语资源，界面切换及系统消息翻译 |

## 工坊链接和发布状态

普通浏览从 Desk.Open 进入 WorkshopPage，只交给 Windows 处理由程序构造的官方 HTTPS 网址。链接打开失败时向界面返回可复制的地址。只有用户在右键菜单选择客户端打开工坊时，才会检查登录会话并尝试 Steam 协议。MOD 右键菜单、项目详情、图库、缺失项和 Shift + W 都使用这一默认行为。

SteamBridge.Publish 追踪 CreateItem 和 SubmitItemUpdate 的调用及回执。PublishIssue 的阶段和新编号经 Host.cs 返回界面。草稿只在本地保存，重新打开时需要核对封面。测试新建、更新、权限受限、创建编号后失败、回执丢失和重试时，使用隔离的模拟客户端，避免产生真实工坊条目。核对客户端会话的权限检查不改注册表。

## 数据与测试

启动时未选中 MOD，显示书房。单击 MOD 后，详情和缩略图使用同一张图片。按 Esc 取消选择。

默认用文件系统事件跟踪工坊子目录，同时轮询 Steam 工坊安装记录及子目录状态。程序等待文件稳定后扫描，先准备并核对完整索引映射，再用新索引重建当前顺序、选中项与撤销记录。未完成的下载不进入可用列表。遇到改名、映射冲突或不完整的删除记录时保留原草稿并提示核对。

普通扫描不会加载玩家 MOD 的程序集。默认在本机记录工坊封面、标签、变动日志和管理器偏好。首次在线查询只按工坊项目编号发送公开信息请求，设置中可关掉自动查询。按编号从 Steam 客户端补图需用户选择本次读取或允许以后自动补图。客户端可能短暂显示游戏运行中。客户端连接支持 SteamAPI_InitFlat 以及旧版初始化入口。

标准版在默认模式下读取 Steam 已写好的本机工坊清单。只有用户主动选择相应操作或启用主动请求更新时才建立实时 Steam 会话。切换有效游戏资料时单独记录订阅日期缓存。旧的无归属时间缓存需要重新获取。

管理器默认资料目录为 `%LOCALAPPDATA%\SpireModDesk`。语言选择存于 `language.txt`，封面缓存存于 `Workshop` 与 `CoverImages`。另有一份离线封面缓存位于游戏目录的 `.SpireModDesk\Workshop-2868840.covers`。各机的账号、订阅数据、封面库、发布草稿和回执不参与构建。

扫描按不区分大小写的清单 ID 对本地和工坊两种来源分组。单独一份启用时继续提示重复安装，切换副本只修改列表草稿。相同显示名和同一工坊项目的不同子 MOD 不会因此被合并。联机校验码和主文件 SHA-256 只用于比较，无法证明 MOD 安全或运行时兼容。

上传新作品默认仅自己可见。更新已有作品由 Steam 核对当前作者、目标游戏、作品编号和更新时间。使用官方 `megacrit/sts2-mod-uploader` v0.4.0 工作目录时，只读入分发源及所需元数据。发布前请确认文件列表与分发权。空壳测试包仅含清单与 PNG，源码和构建程序均不属于空壳内容。

对真实配置进行写入测试时，请使用单独的游戏与配置副本。发布、订阅、取消订阅和下载请求均有真实外部效果。不要把测试作品提交到其他人的账号。源码包不附带作者的订阅清单、个人账号、游戏配置、备份或存档。

第三方组件的许可见 THIRD-PARTY.txt、lib/WV 及 lib/DotNet 目录。角色图与书房原画由阿九提供，图中题字已栅格化。源码包未包含字体文件或他人工坊封面。
