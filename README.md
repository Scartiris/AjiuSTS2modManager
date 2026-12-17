# 阿九的尖塔Mod管理器

为《杀戮尖塔 2》Steam 版制作的 Windows 桌面工具。管理本地与创意工坊 MOD，保存多套播放集，和朋友同步联机顺序。

**[下载 v1.0.10 玩家版 · Windows x64](https://github.com/Scartiris/AjiuSTS2modManager/releases/download/v1.0.10/SpireModDesk-Starter-1.0.10.zip)**　·　[最新发行版](https://github.com/Scartiris/AjiuSTS2modManager/releases/latest)　·　[旧版接入自动更新](docs/updates.md)　·　[从源码构建](src/README.md)

支持简体中文、English、日本語。玩家版包含 MOD 作者使用的「上传 / 更新」功能。

![阿九的尖塔Mod管理器主界面。示例播放集展示两栏、书房封面、拖动把手和版本提示](docs/images/overview.webp)

*截图使用示例 MOD，展示分支和版本提示。*

## 第一次使用

1. 下载上方的 **Starter** 压缩包。解压到当前用户可写的独立文件夹，例如「文档」下的新文件夹。将 `阿九的尖塔Mod管理器.exe` 和 `SpireModDesk.channel` 放在一起。
2. 双击中文名程序。如果未找到游戏，请先运行一次游戏并正常退出，再到「设置」核对游戏路径和对应账号的配置。管理器可独立放置，无需放入游戏的 Mods 目录。
3. 在顶部新建播放集，保留当前搭配。拖动 MOD 到右栏即可启用，拖回中栏可停用。右栏数字表示实际加载顺序。
4. 退出游戏，检查冲突并确认「应用更改」。保存播放集只会记录搭配，应用时才会备份并写入游戏配置。

运行环境为 Windows 10 / 11 x64、.NET Framework 4.8 和 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。如提示运行位置权限受限，请移到普通用户目录，避免从压缩包或受限的下载目录直接运行。

## 常用操作

| 需求 | 方法 |
| --- | --- |
| 调整顺序 | 拖动整行或六点把手，金线表示落点。用 `Ctrl` 多选、`Shift` 连选，`Ctrl+Z` 撤销、`Ctrl+Y` 重做。 |
| 管理搭配 | 保存、切换、对比和组合播放集，按依赖排序，检查前置缺失、同 ID 重复和资源覆盖。 |
| 好友联机 | 点「复制联机码」，发送完整的 `ST2-` 代码。好友可用 `Ctrl+V` 导入并对比版本、分支和顺序。短校验码仅用于比对。 |
| 查看工坊 | 右键订阅的 MOD 可打开对应作品页，或选中后按 `Shift+W`。在客户端打开、复制链接和订阅操作也在右键菜单中。 |
| 查看封面 | 单击 MOD 切换左侧封面，点大图放大。按 `Esc` 返回书房。可按来源和类型筛选。 |
| 更新 MOD | 默认跟随 Steam 处理工坊下载。管理器读取本机更新记录，下载完成后刷新。 |
| 作者发布 | 在「上传 / 更新」中选择上传新 MOD 或更新自己的作品，核对内容、预览、可见性和作品编号后再提交。 |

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

首次使用 Starter 包时会识别随附的签名更新配置。默认自动检查并提醒，可在「设置 → 管理器更新」切换为「自动下载，下次启动安装」。已有用户可[复制作者更新码](docs/updates.md)连接本仓库。

发行页提供 SHA-256 校验值。程序使用发布公钥验证本体更新，公钥指纹为 `3DECD4BF5AF41298`。v1.0.10 未附 Windows Authenticode 签名，Windows 可能显示「未知发布者」。请从本仓库的 Releases 下载。

## 源码和美术版权

- 项目代码沿用 [MIT 许可证](LICENSE)。[构建指南](src/README.md)包含标准版、本地版和发版助手的编译方法。
- **角色图、头像、书房原画及相关美术由阿九大魔王保留版权，不适用 MIT 许可。** 详见[美术作品版权声明](ARTWORK.md)。
- 第三方组件按[各自的许可](src/THIRD-PARTY.txt)分发。本项目是玩家制作的非官方工具，与 Mega Crit 和 Valve 无隶属关系。

## English · 日本語

**English** — Download the **Starter** ZIP from [Releases](https://github.com/Scartiris/AjiuSTS2modManager/releases/latest), extract both files together, then open the EXE. Use the globe icon to switch languages. The player build includes the Workshop upload and update tools. [Artwork rights](ARTWORK.md) are reserved separately from the MIT-licensed code.

**日本語** — [リリース](https://github.com/Scartiris/AjiuSTS2modManager/releases/latest)から **Starter** の ZIP をダウンロードし、2 つのファイルを同じフォルダーに展開して EXE を起動します。右上の地球アイコンで日本語を選択できます。プレイヤー版にはワークショップへの投稿と更新機能も含まれます。イラスト等の権利については[美術作品の著作権表示](ARTWORK.md)をご覧ください。

