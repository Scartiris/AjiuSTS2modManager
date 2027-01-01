# 阿九的尖塔Mod管理器 v1.0.18

**[下载 Windows x64 完整版](https://github.com/Scartiris/AjiuSTS2modManager/releases/download/v1.0.18/SpireModDesk-Desktop-Starter-1.0.18.zip)**

## 创意工坊支持动态 GIF 封面

- 在「上传新 MOD」或「更新我的 MOD」中点「选择图片」，即可使用 GIF。编辑页和提交确认页都能预览动画并显示帧数。
- 符合限制的 GIF 原样上传。超过大小限制时，管理器会尝试将副本压缩到 1 MB 以下并核对帧数，原图保持不变。
- 使用工坊工作目录或 ZIP 时，把 `image.gif` 放在 `workshop.json` 旁。新建作品会优先使用它。更新已有作品默认保留原图，点「用随包图」或「选择图片」即可替换。

更新工坊作品时仍需选择完整 MOD 分发包。提交前请核对作品编号和文件列表。

## 如何更新管理器

已连接本仓库的完整版默认在启动时检查更新并提醒。选择「自动下载，下次启动安装」的用户会在下次打开管理器时安装已下载的更新。也可以在「设置 → 管理器更新」中点「检查更新」。

官方 v1.0.17 可使用约 351 KB 的增量包。更早的完整版会下载完整更新包，无需手动下载增量文件。

首次安装或从 .NET Framework 兼容版转用完整版，请退出旧程序，下载上方的 Desktop-Starter 压缩包，将 EXE 和 `SpireModDesk.channel` 一起解压到可写的独立文件夹。本次仅发布 Windows x64 完整版。

[接入自动更新](https://github.com/Scartiris/AjiuSTS2modManager/blob/v1.0.18/docs/updates.md) · [下载 SHA-256 校验值](https://github.com/Scartiris/AjiuSTS2modManager/releases/download/v1.0.18/SHA256SUMS.txt)

更新清单已签名。程序未附 Windows Authenticode 签名，Windows 可能提示「未知发布者」。
