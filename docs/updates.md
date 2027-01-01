# 连接管理器本体更新

[返回项目首页](../README.md) · [查看最新发行版](https://github.com/Scartiris/AjiuSTS2modManager/releases/latest)

## 新用户

下载并解压 **[Desktop-Starter 完整版](https://github.com/Scartiris/AjiuSTS2modManager/releases/download/v1.0.18/SpireModDesk-Desktop-Starter-1.0.18.zip)**。将中文名程序和 `SpireModDesk.channel` 保存在同一文件夹，首次启动时管理器会校验并识别更新源。完整版内置同一份签名配置。选择过其他更新源或主动断开后，请按下方步骤手动连接。

## 旧版如何升级

已连接本仓库的完整版用户可在「设置 → 管理器更新」中检查更新。官方 v1.0.17 匹配时优先下载约 351 KB 的增量包，其他旧版完整版或增量校验失败时会下载完整更新包。

v1.0.18 仅提供 Windows x64 完整版。v1.0.10 等 .NET Framework 兼容版的更新器只接受 48 MiB 以内的程序。想使用自带 .NET 10 的完整版，请关闭旧程序，完整解压 Desktop-Starter 到普通文件夹后启动。播放集等资料仍从当前 Windows 用户的管理器数据目录读取。两个版本不能同时运行。

| 使用场景 | 选择的文件 |
| --- | --- |
| 新用户、希望自带 .NET 10 | `SpireModDesk-Desktop-Starter-1.0.18.zip` |
| 保留旧的 .NET Framework 4.8 兼容版 | `SpireModDesk-Starter-1.0.13.zip` |
| 已连接更新源 | 在管理器里检查更新，程序自动选择匹配通道 |
| 开发与复核 | GitHub 的 Source code 或对应发布标签 |

## 已经装过管理器的用户

1. 复制下面代码框里的完整内容，包含开头的 `SMD1-`。它用于连接更新源，与 `ST2-` 联机码用途不同。
2. 打开「设置 → 管理器更新 → 连接更新源」，粘贴后点「验证更新码」。已绑定其他源时可在管理器更新页更换。
3. 核对地址为 **https://github.com/Scartiris/AjiuSTS2modManager**，公钥指纹为 `3DECD4BF5AF41298`，再确认连接。
4. 点「检查更新」。默认在启动时检查并提醒，想要自动安装，可改为「自动下载，下次启动安装」。

```text
SMD1-eyJib2R5Ijoie1wicHJvZHVjdFwiOlwiU3BpcmVNb2REZXNrLndpbmRvd3MteDY0LzFcIixcInNvdXJjZVwiOlwiaHR0cHM6Ly9naXRodWIuY29tL1NjYXJ0aXJpcy9Baml1U1RTMm1vZE1hbmFnZXJcIixcIm1pcnJvclwiOlwiXCJ9Iiwic2lnbmF0dXJlIjoiRExFUHZ1eFI2M2ZVQi9UV2JSOVlvejlVelRmN1RETjRQN1RCQmFJTGVFTFNkZFl6NkdJV2pjR2FMWTh5ejB2eVV0cjVUUHpmSERsWjdyTnZxNG5ZNEx2WHUxcDBZTEZJUms0bW5BZHhCVTFnMUw3WWtxLy9Rajh5VEZ6VjhzZ0tUY0dKWGRxSkxuNVBnR0lhVkxmSlFxdG4zTDUvUzZUS1dOMTI2b094aU1tNVhyb1pYalpCK3VWYy92NXRTQy9YTGdmdDBjUzJ4bDhOR2NpZ3VNd05pY1pCLytCYmtYams4YkF6SXJNMnF4d1BpQjBEOVhTYXJpWE81OVc4THg0c1NMdEpLUTkyNXNXS0cwMm1BMWpBUWxLRi84QU5HcG85RnpKM0hUNUtta3dMV2Y2MkFCRi9Peklka3hHZWlWMUx5bmRqb1BSUzd3YlhuTU53S3dkK0tuN3lUQjEySitEcGUvdFFMdUtwdXJkL2tEMUR5RWxXTDdOQ1dHb2NJRDR6VkU4c1RQdC8xQ3pzdFgycmRYaUtRekREcmN1U2oyaXUyRForY09UQWJmOThTQUF5Y1dOL0FOTVl6anJxSWZYTTh5TTkydlRITlUwMnVPWjNFV2oydUhtVWpPM0M2VHFFZG9rUFFJYWJtVDVIQzdYMmdnaTJ0d3NzLzdhWUh4RWsifQ
```

更新码只包含公开仓库地址、产品标识和签名，无须填写 GitHub 密码或访问令牌。可从 [v1.0.18 发行页](https://github.com/Scartiris/AjiuSTS2modManager/releases/tag/v1.0.18)下载同一份 [更新码文本](https://github.com/Scartiris/AjiuSTS2modManager/releases/download/v1.0.18/SpireModDesk-update-code.txt)。

## 常见问题

- **找不到更新入口**　请使用标准玩家版。专门用于排查的本地模式会暂停联网功能。
- **未收到新版**　确认能正常访问 GitHub Releases，管理器使用正式发行版，草稿或预发布版不会被选中。
- **不知道该下载哪个附件**　首次使用选 Desktop-Starter。签名清单、完整包和增量包供更新器自动读取。发行页底部的 Source code 是源码快照。
- **升级前**　保存正在编辑的播放集，关闭游戏，并确认文件夹可写。保持两个文件在同一目录。Windows 可能会提示未知发布者，发行页提供下载文件的 SHA-256 校验值。
- **安全位置**　管理器从工坊订阅或作者上传目录运行时不会自动改写本体。请解压到普通用户可写的独立目录。
- **工坊 MOD 更新**　Steam 工坊订阅和管理器本体为两套更新流程。订阅内容由 Steam 负责下载。
