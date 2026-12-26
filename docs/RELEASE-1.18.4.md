# EFT Trainer IL2CPP 1.18.4

本版本更新了任务目标跳过逻辑、Arena 专用任务过滤，以及 `Get Item` 数量选项：

```text
1 / 3 / 5 / 10 / 250 / 100000 / 1000000
```

## 新手安装

1. 下载并安装匹配版本的离线 EFT / SPT。
2. 通过 SPT 启动器第一次进入游戏，等待 BepInEx 生成 Interop 程序集。
3. 完全退出游戏、SPT 服务端和启动器。
4. 下载并运行 Release 附件 `EFT-Trainer-Downloader.exe`。
5. 下载器检测到 EFT 目录后会自动下载、校验 SHA-256、备份旧 DLL，并安装最新版修改器。
6. 重新通过 SPT 启动器进入游戏，按 `Right Alt` 打开面板。

如果下载器没有自动找到游戏目录，点击“浏览”，选择包含
`EscapeFromTarkov.exe` 与 `BepInEx` 的根目录即可。

> 仅限离线 SPT 环境使用，不要用于官方在线服务器。

发布包同时提供：

- `EFT-Trainer-Downloader.exe`：带界面的自动下载安装器。
- `EFT-Trainer-Latest.zip`：下载器使用的稳定下载地址。
- `TrainerIL2CPP-1.18.4.zip`：手动安装包。

修改器配置与玩家存档不会被下载器修改。
