# EFT Trainer IL2CPP 1.20.0

> 注意：1.20.0 在启用无损修复时会直接重写受 SPT 完整性保护的
> `globals.json` / `items.json`，导致服务端启动时报
> “验证文件：database/globals.json失败”。请升级到
> [1.20.1](RELEASE-1.20.1.md)。新版不再修改原始数据库或 `checks.dat`，
> 而是在服务端通过校验后仅在内存中覆盖维修降级参数。

本版本基于 EFT `1.3.5.48982` / SPT `5.0.0 RELEASE` 的正式版 Interop 编译，
目标运行时为 .NET 10。

## 面板与显示调整

- 有依赖关系的设置项改为缩进的二级条目。
- 删除无用的“战斗预设 / 任务预设 / 潜行预设”按钮、方法和控制台命令。
- 任务跳过按钮改为仅在按住 `Ctrl` 时显示，松开后隐藏。
- 负面状态分类标题和选项改为明确的“禁用 …”表述。

## 战利品与任务标记

- 战利品标记只使用青色。
- 普通任务标记只使用黄色，覆盖任务地点、任务物品、放置目标和任务目标。
- 剧情任务标记只使用紫色，覆盖相同范围。
- 战利品、普通任务、剧情任务使用独立开关；删除原来的任务地点总开关。
- 快捷键仍可同时开关普通任务和剧情任务标记。

## 生存与锁血

- 锁血 Harmony 钩子常驻，不再随开关反复挂载或卸载。
- 完全锁血、阈值锁血以及启用 / 关闭状态在每个伤害调用中实时判断，在主菜单
  或任何战局中切换都会立即生效。
- 阈值滑条上限改为当前角色对应身体部位的实际最大生命值，并在进入战局或
  切换角色后刷新。

## 商人维修无损修复

### 护甲

修改文件：

```text
SPT_Runtime\SPT_Data\database\globals.json
```

修改字段：

```text
config.ArmorMaterials.<材质>.MinRepairDegradation
config.ArmorMaterials.<材质>.MaxRepairDegradation
```

当前版本共有 8 种护甲材质。开启后上述两个字段写为 `0`，使商人在维修护甲时
不降低装备的耐久上限。

### 枪械

修改文件：

```text
SPT_Runtime\SPT_Data\database\templates\items.json
```

修改字段：

```text
<枪械模板>._props.MinRepairDegradation
<枪械模板>._props.MaxRepairDegradation
```

插件以 `_props.weapFireType` 识别枪械模板。当前版本共有 197 个枪械模板，全部
包含上述两个字段。开启后字段写为 `0`，使商人维修枪械时不降低耐久上限。

### 行为说明

- 这两项功能只改变商人维修后的**耐久上限损耗**，不会直接把当前耐久补满。
- 不会修改 `*RepairKitDegradation` 等维修包自身参数。
- 原始值保存在：

  ```text
  SPT_Runtime\user\sptSettings\trainer-repair-originals.json
  ```

- 关闭开关后，插件会按保存的原始值恢复对应文件。
- SPT 服务端只在启动时加载数据库；开启或关闭后都需要重启 SPT 服务端生效。

## 验证

- 使用 EFT 1.3.5.48982 正式版 Interop 编译通过，0 警告、0 错误。
- 使用真实数据库副本完成开启 / 关闭往返验证：
  - 护甲 8 种材质的两个字段被清零，关闭后完整还原。
  - 枪械 197 个模板的两个字段被清零，关闭后完整还原。
  - 两项同时关闭后，`globals.json` 与 `items.json` 的 JSON 内容均与原文件
    语义完全一致，状态文件自动删除。
- 本版本不写入 `lib_burst_generated.dll`，不包含任何固定原生地址补丁。

> 仅限离线 SPT 环境使用。不要在官方在线服务器使用修改后的客户端。
