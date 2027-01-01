# 阿九的尖塔Mod管理器

为《杀戮尖塔 2》Steam 版制作的 Windows 桌面工具。管理本地与创意工坊 MOD，保存多套播放集，和朋友同步联机顺序。

**[下载 v1.0.18 完整版 · Windows x64](https://github.com/Scartiris/AjiuSTS2modManager/releases/download/v1.0.18/SpireModDesk-Desktop-Starter-1.0.18.zip)**　·　[发行说明与校验文件](https://github.com/Scartiris/AjiuSTS2modManager/releases/tag/v1.0.18)　·　[旧版接入自动更新](docs/updates.md)　·　[从源码构建](src/README.md)

支持简体中文、English、日本語。完整版和兼容版均包含作者上传、更新作品和联机分享功能。按 `F1` 打开离线图解。

![阿九的尖塔Mod管理器主界面。示例播放集展示两栏、书房封面、拖动把手和版本提示](docs/images/overview.webp)

*截图使用示例 MOD，展示分支和版本提示。*

## 第一次使用

1. 首次使用请选 **Desktop-Starter** 压缩包。解压到当前用户可写的独立文件夹，例如「文档」下的新文件夹。将 `阿九的尖塔Mod管理器.exe` 和 `SpireModDesk.channel` 放在一起。
2. 双击中文名程序。如果未找到游戏，请先运行一次游戏并正常退出，再到「设置」核对游戏路径和对应账号的配置。管理器可独立放置，无需放入游戏的 Mods 目录。
3. 在顶部新建播放集，保留当前搭配。拖动 MOD 到右栏即可启用，拖回中栏可停用。右栏数字表示实际加载顺序。
4. 开关、排序和播放集默认自动应用并备份。启动游戏前会自动写入，设置中可以切回手动模式。

完整版在 Windows 10 / 11 x64 上运行，自带 .NET 10 桌面运行时，无需另装 .NET SDK。界面需要 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。完整版发现缺少 WebView2 时，会询问是否联网运行微软安装助手。遇到权限提示，请把程序移到普通用户可写的文件夹，避免从压缩包或受限的下载目录直接运行。

## 常用操作

| 需求 | 方法 |
| --- | --- |
| 调整顺序 | 拖动整行或六点把手，金线表示落点。用 `Ctrl` 多选、`Shift` 连选，`Ctrl+Z` 撤销、`Ctrl+Y` 重做。 |
| 管理搭配 | 保存、切换、对比和组合播放集，按依赖排序，检查前置缺失、同 ID 重复和资源覆盖。 |
| 好友联机 | 点「复制联机码」，发送完整的 `ST2-` 代码。好友可用 `Ctrl+V` 导入并对比版本、分支和顺序。短校验码仅用于比对。 |
| 查看工坊 | 右键订阅的 MOD 可打开对应作品页，或选中后按 `Shift+W`。在客户端打开、复制链接和订阅操作也在右键菜单中。 |
| 查看封面 | 单击 MOD 切换左侧封面，点大图放大。按 `Esc` 返回书房。可按来源和类型筛选。 |
| 查看新订阅 | 保持管理器打开，在工坊订阅。Steam 写入本机记录和文件后，默认会自动刷新。新订阅从未启用栏开始。 |
| 更新 MOD | 在「设置 → 工坊 MOD 更新」查看排队与安装状态。默认跟随 Steam 下载，主动请求更新可单独开启。 |
| 作者发布 | 在「上传 / 更新」中选择上传新 MOD 或更新自己的作品，主封面支持动态 GIF。更新作品时可选择「用随包图」或「选择图片」替换封面，未选择时保留原图。 |

### 刚订阅的 MOD 在哪里？

管理器会检查 Steam 的工坊记录并监听安装目录。没有订阅过任何 MOD 的新游戏库也可以在首次安装后自动识别。作者把多个清单放进同一个项目时，列表会分别展示。新项目不会自动启用，也不会改写你保存的播放集或游戏配置。

如果暂时没找到，请先检查 Steam 的下载队列和账号，清空搜索与筛选，退出游戏并关闭编辑对话框。拖动、编辑和游戏运行期间会暂缓自动刷新。选择了「仅手动检查」时可按 `F5`。如果清单损坏、改名或无法安全对应原顺序，先保存播放集，再重新扫描核对。

右键工坊项目可查询本版的游戏审核状态。查询使用工坊编号与本机计算的内容摘要。游戏审核与 Steam 提交回执分别显示。工坊作品应遵守 [Mega Crit 的 MOD 规则](https://megacrit.com/sts2-mod-rules/)。管理器是独立桌面程序，使用 GitHub Releases 分发，不能靠订阅说明条目安装。

## 游戏版本和分支

点击底栏的游戏版本，查看正式版、测试版、双分支、已过期及分支不符等分类。

- **红色版本提示**表示已安装的游戏分支或版本超出明确声明的范围。重复安装使用单独的红色标签。
- **金色提示**表示需要核对，例如作者列出的目标版本不同。星号表示线索来自作者说明。
- **分支未知**表示没有足够的声明。清单只写最低版本时，满足最低要求不会因版本较旧而标红。

<details>
<summary>查看版本检查示例</summary>

![示例 MOD 的游戏分支和版本报告](docs/images/versions.webp)

</details>

兼容性提示依据本机 Steam 记录、清单和工坊说明。静态检查无法覆盖所有运行时冲突，建议联机前核对双方实际加载顺序。

## 更新与校验

首次使用 Desktop-Starter 包时会识别随附的签名更新配置。完整版也内置同一份签名配置。本次发布仅更新 Windows x64 完整版。旧版 .NET Framework 用户可下载 Desktop-Starter 并在独立目录解压使用。默认自动检查并提醒，可在「设置 → 管理器更新」切换为「自动下载，下次启动安装」。已有用户可[复制作者更新码](docs/updates.md)连接本仓库。

发行页提供 SHA-256 校验值。程序使用发布公钥验证本体更新，公钥指纹为 `3DECD4BF5AF41298`。v1.0.18 未附 Windows Authenticode 签名，Windows 可能显示「未知发布者」。请从本仓库的 Releases 下载。

## 源码和美术版权

- 项目代码沿用 [MIT 许可证](LICENSE)。[构建指南](src/README.md)包含完整版、兼容版、本地模式和发版助手的编译方法。
- **角色图、头像、书房原画及相关美术由阿九大魔王保留版权，不适用 MIT 许可。** 详见[美术作品版权声明](ARTWORK.md)。
- [WebView2 和 PhotoSauce.MagicScaler](src/THIRD-PARTY.txt) 和 [.NET](src/lib/DotNet/) 按各自许可分发。本项目是玩家制作的非官方工具，与 Mega Crit 和 Valve 无隶属关系。

## English · 日本語

**English** — Download the **Desktop-Starter** ZIP from [Releases](https://github.com/Scartiris/AjiuSTS2modManager/releases/latest), extract both files together, then open the EXE. Use the globe icon to switch languages. The player build includes the Workshop upload and update tools. [Artwork rights](ARTWORK.md) are reserved separately from the MIT-licensed code.

**日本語** — [リリース](https://github.com/Scartiris/AjiuSTS2modManager/releases/latest)から **Desktop-Starter** の ZIP をダウンロードし、2 つのファイルを同じフォルダーに展開して EXE を起動します。右上の地球アイコンで日本語を選択できます。プレイヤー版にはワークショップへの投稿と更新機能も含まれます。イラスト等の権利については[美術作品の著作権表示](ARTWORK.md)をご覧ください。
