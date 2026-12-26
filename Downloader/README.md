# EFT Trainer Downloader

Windows x64 单文件下载器（1.3.0）。它会：

- 读取 `EscapeFromTarkov.exe` 的文件版本。
- 从本仓库最新 Release 下载与当前游戏版本匹配的 `EFT-Trainer-<版本>.zip`。
- 读取包内 `release.json`，校验 `TrainerIL2CPP.dll` 的 SHA-256。
- 检查所选目录包含 `EscapeFromTarkov.exe`、BepInEx IL2CPP 核心及首次运行生成的 Interop 程序集。
- 检查 EFT、SPT 服务端和启动器均已退出。
- 备份已有 `TrainerIL2CPP.dll`。
- 将新 DLL 安装到 `BepInEx\plugins\TrainerIL2CPP`。
- 将无损修复服务端模组安装到 `SPT_Runtime\user\mods\EFT-Trainer-Repair`。
- 安装前自动恢复 1.20.0 直接改写过的数据库文件及原始字节格式。

## 推荐使用流程

1. 下载并安装匹配版本的离线 EFT / SPT。
2. 通过 SPT 启动器首次进入游戏一次，等待 BepInEx 生成 Interop 后完全退出游戏、服务端和启动器。
3. 运行 `EFT-Trainer-Downloader.exe`。
4. 下载器自动找到 EFT 目录后会立即下载并安装最新版；未自动找到时点击“浏览”选择根目录。

## 构建

```powershell
dotnet publish .\Downloader\EFT-Trainer-Downloader.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true
```

输出位于：

```text
Downloader\bin\Release\net8.0-windows\win-x64\publish\EFT-Trainer-Downloader.exe
```

无界面安装：

```powershell
.\EFT-Trainer-Downloader.exe --install "E:\EFT"
```

仅恢复 1.20.0 改坏的数据库文件：

```powershell
.\EFT-Trainer-Downloader.exe --recover-repair "E:\EFT"
```

下载器不会下载或分发 EFT 游戏本体、BepInEx Interop 程序集、游戏源码或玩家配置。
