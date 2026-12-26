# EFT Trainer IL2CPP 1.20.1

本版本修复 1.20.0 启用无损修复后 SPT 服务端无法启动的问题。

## 根因与代码证据

1. `SPT.Server/Program.StartServer()` 在加载任何 SPT 模组前调用
   `DatabaseImporter.VerifyShippedFiles()`。
2. `DatabaseImporter.VerifyDatabaseHashes()` 用 `XxHash3` 计算每个
   `SPT_Data/database/**/*.json` 的原始字节哈希，并与经过 Base64 编码的
   `SPT_Data/checks.dat` 清单逐个比较；不一致就抛出 `ValidationErrorException`。
3. 1.20.0 的客户端插件直接解析并重写了 `globals.json` 和 `items.json`。
   除字段值变化外，`JsonNode.ToJsonString()` 还改变了整个文件的格式和字节
   哈希，所以 SPT 会拒绝启动。
4. SPT 的 `RepairHelper.UpdateItemDurability()` 实际读取的是已经加载到内存的
   `ArmorType.MinRepairDegradation / MaxRepairDegradation` 与
   `TemplateItemProperties.MinRepairDegradation / MaxRepairDegradation`。

## 修复方式

- 客户端插件不再修改 `globals.json`、`items.json` 或 `SPT_Data/checks.dat`。
- 客户端只写入开关文件：

  ```text
  SPT_Runtime\user\sptSettings\trainer-repair-config.json
  ```

- 下载器会安装服务端模组：

  ```text
  SPT_Runtime\user\mods\EFT-Trainer-Repair\EFT.Trainer.ServerRepair.dll
  ```

- SPT 先完成原始文件完整性校验并加载数据库，然后服务端模组在
  `IOnLoad.OnLoadAsync()` 中把内存对象的对应参数设为 `0`。
- 磁盘数据库与 `checks.dat` 始终保持 SPT 发布时的原始字节，不会再次触发
  文件验证失败。
- 开关修改后仍需重启 SPT 服务端才能在内存中生效。

## 旧版恢复

下载器 1.3.0 在安装新版本前会自动检查并恢复 1.20.0 留下的
`trainer-repair-originals.json`：

- 恢复 8 种护甲材质和 197 个枪械模板的原始字段值。
- 按 SPT 原始序列化格式恢复 LF 换行及 Unicode 输出，使文件恢复为 SPT
  发布时的原始字节哈希。
- 恢复完成后删除旧状态文件。
- 也可单独执行：

  ```powershell
  .\EFT-Trainer-Downloader.exe --recover-repair "E:\EFT"
  ```

## 验证

- 恢复后 `globals.json` 的 XxHash3 为 `A8F9DC606457C563`，与
  `checks.dat` 中的期望值一致。
- 恢复后 `items.json` 的 XxHash3 为 `135380C39A1E4088`，与
  `checks.dat` 中的期望值一致。
- SPT 服务端在开启护甲和枪械无损修复时正常启动。
- 服务端日志确认在内存中处理了 8 种护甲材质和 197 个枪械模板。
- 服务端启动后，磁盘上的 `globals.json` 和 `items.json` 哈希保持不变。

> 仅限离线 SPT 环境使用。不要在官方在线服务器使用修改后的客户端。
