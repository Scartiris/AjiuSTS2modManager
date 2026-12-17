# 连接管理器本体更新

[返回项目首页](../README.md) · [查看最新发行版](https://github.com/Scartiris/AjiuSTS2modManager/releases/latest)

## 新用户

完整解压发行页的 **Starter** ZIP。将中文名程序和 `SpireModDesk.channel` 保存在同一文件夹，首次启动时管理器会校验文件并识别更新源。已有其他更新源或主动断开过连接时，请按下方步骤手动连接。

## 已经装过管理器的用户

1. 复制下面代码框里的完整内容，包含开头的 `SMD1-`。它用于连接更新源，与 `ST2-` 联机码用途不同。
2. 打开「设置 → 管理器更新 → 连接更新源」，粘贴后点「验证更新码」。已绑定其他源时可在管理器更新页更换。
3. 核对地址为 **https://github.com/Scartiris/AjiuSTS2modManager**，公钥指纹为 `3DECD4BF5AF41298`，再确认连接。
4. 点「检查更新」。默认在启动时检查并提醒，想要自动安装，可改为「自动下载，下次启动安装」。

```text
SMD1-eyJib2R5Ijoie1wicHJvZHVjdFwiOlwiU3BpcmVNb2REZXNrLndpbmRvd3MteDY0LzFcIixcInNvdXJjZVwiOlwiaHR0cHM6Ly9naXRodWIuY29tL1NjYXJ0aXJpcy9Baml1U1RTMm1vZE1hbmFnZXJcIixcIm1pcnJvclwiOlwiXCJ9Iiwic2lnbmF0dXJlIjoiRExFUHZ1eFI2M2ZVQi9UV2JSOVlvejlVelRmN1RETjRQN1RCQmFJTGVFTFNkZFl6NkdJV2pjR2FMWTh5ejB2eVV0cjVUUHpmSERsWjdyTnZxNG5ZNEx2WHUxcDBZTEZJUms0bW5BZHhCVTFnMUw3WWtxLy9Rajh5VEZ6VjhzZ0tUY0dKWGRxSkxuNVBnR0lhVkxmSlFxdG4zTDUvUzZUS1dOMTI2b094aU1tNVhyb1pYalpCK3VWYy92NXRTQy9YTGdmdDBjUzJ4bDhOR2NpZ3VNd05pY1pCLytCYmtYams4YkF6SXJNMnF4d1BpQjBEOVhTYXJpWE81OVc4THg0c1NMdEpLUTkyNXNXS0cwMm1BMWpBUWxLRi84QU5HcG85RnpKM0hUNUtta3dMV2Y2MkFCRi9Peklka3hHZWlWMUx5bmRqb1BSUzd3YlhuTU53S3dkK0tuN3lUQjEySitEcGUvdFFMdUtwdXJkL2tEMUR5RWxXTDdOQ1dHb2NJRDR6VkU4c1RQdC8xQ3pzdFgycmRYaUtRekREcmN1U2oyaXUyRForY09UQWJmOThTQUF5Y1dOL0FOTVl6anJxSWZYTTh5TTkydlRITlUwMnVPWjNFV2oydUhtVWpPM0M2VHFFZG9rUFFJYWJtVDVIQzdYMmdnaTJ0d3NzLzdhWUh4RWsifQ
```

更新码只包含公开仓库地址、产品标识和签名，无须填写 GitHub 密码或访问令牌。可从 [v1.0.10 发行页](https://github.com/Scartiris/AjiuSTS2modManager/releases/tag/v1.0.10)下载同一份 [更新码文本](https://github.com/Scartiris/AjiuSTS2modManager/releases/download/v1.0.10/SpireModDesk-update-code.txt)。

## 常见问题

- **找不到更新入口**　请使用标准玩家版。专门用于排查的本地模式会暂停联网功能。
- **未收到新版**　确认能正常访问 GitHub Releases，管理器使用正式发行版，草稿或预发布版不会被选中。
- **不知道该下载哪个附件**　首次使用选 Starter。签名清单、完整包和增量包供更新器自动读取。发行页底部的 Source code 是源码快照。
- **升级前**　保存正在编辑的播放集，关闭游戏，并确认文件夹可写。保持两个文件在同一目录。Windows 可能会提示未知发布者，发行页提供下载文件的 SHA-256 校验值。
- **工坊 MOD 更新**　Steam 工坊订阅和管理器本体为两套更新流程。订阅内容由 Steam 负责下载。
