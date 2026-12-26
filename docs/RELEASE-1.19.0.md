# EFT Trainer IL2CPP 1.19.0

本版本针对 **EFT 1.3.5.48982 / SPT 5.0.0 RELEASE** 重新编译，目标运行时为 .NET 10。

## 正式版适配

- 使用正式版生成的 `BepInEx\interop\Assembly-CSharp.dll` 重新编译。
- 移除旧测试版专用的 `SpatialAudioCrashGuard`。
- 不再改写 `lib_burst_generated.dll` 的固定 RVA，也不执行任何原生机器码补丁。
- 保留任务目标跳过、Get Item、锁血、ESP、全屏地图和中文面板等功能。

旧测试版的 `lib_burst_generated.dll` SHA-256 为
`D9680179B1C43BD51B3A2BEE07BB55C53972E7EA69632B5A797C92CED84E92BD`；
正式版为 `EC64D9C3A602508B6AB9836F49EBCC6E00BF614FE966D68DB952FA879CE0D69F`。
两者二进制不同，旧补丁不可复用。

## 新手安装

1. 安装 EFT 1.3.5.48982 / SPT 5.0.0 RELEASE。
2. 通过 SPT 启动器第一次进入游戏，等待 BepInEx 生成 Interop。
3. 完全退出游戏、SPT 服务端和启动器。
4. 下载并运行 `EFT-Trainer-Downloader.exe`。
5. 下载器读取游戏文件版本并自动下载 `EFT-Trainer-1.3.5.48982.zip`，校验后安装。
6. 重新启动游戏，按 `Right Alt` 打开面板。

下载器安装的是按游戏版本准备的预编译包，不会在用户电脑上现场编译。

> 仅限离线 SPT 环境使用。不要在官方在线服务器使用修改后的客户端。
