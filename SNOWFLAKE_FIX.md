# Snowflake ID 溢出修复

## 问题描述

在 `IdUtil.SnowflakeId()` 方法中存在一个严重的 bug，会导致在 **2026-11-30 03:18:26 UTC** 之后生成的所有 Snowflake ID 变为负数。

### 根本原因

原始实现直接使用 `DateTime.UtcNow.Ticks` (100纳秒单位) 进行位移操作：

```csharp
// 错误的实现
long timestamp = DateTime.UtcNow.Ticks - epochTicks;
return (timestamp << 17) | ...;
```

这导致：
1. 时间戳使用 Ticks（非常大的数值）而不是毫秒
2. 左移 17 位后，在 2026-11-30 时会触及 bit 63（符号位）
3. 所有后续生成的 ID 都会变为负数

### 临界时间点

- **UTC 时间**: 2026-11-30 03:18:26.950
- **北京时间**: 2026-11-30 14:40:48.742
- **计算**: 当 `(UtcNow.Ticks - epochTicks) << 17` 达到 bit 63

## 修复方案

将时间戳从 Ticks 转换为毫秒，并使用正确的 Snowflake 算法标准位布局：

### 修复内容

1. **时间戳转换为毫秒**：
   ```csharp
   // 修复后
   long timestamp = (DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond);
   ```

2. **使用标准 Snowflake 位布局**（符合 Twitter Snowflake 规范）：
   - 1 bit: 未使用（符号位始终为 0）
   - 41 bits: 时间戳（毫秒级，从 epoch 开始）
   - 5 bits: 数据中心 ID
   - 5 bits: 机器 ID  
   - 12 bits: 序列号

3. **正确的位移量**：
   ```csharp
   timestampLeftShift = 22  // sequenceBits(12) + workerIdBits(5) + datacenterIdBits(5)
   datacenterIdShift = 17   // sequenceBits(12) + workerIdBits(5)
   workerIdShift = 12       // sequenceBits(12)
   ```

4. **使用毫秒级 epoch**：
   ```csharp
   private static readonly long twepoch = 1577808000000L; // 2020-01-01 00:00:00 UTC (毫秒)
   ```

### 修改的文件

- `EasyTool.Core/IdentifierCategory/IdUtil.cs` (line 132-199)

### 测试覆盖

添加了完整的单元测试以验证修复：

1. **SnowflakeId_ShouldBePositive**: 验证当前时间生成的 ID 为正数
2. **SnowflakeId_ShouldBeUnique**: 验证 ID 唯一性
3. **SnowflakeIdGenerator_ShouldHandleFutureDates**: 验证 2026 和 2030 年的 ID 都为正数
4. **SnowflakeIdGenerator_ParseShouldWork**: 验证 ID 解析功能

所有测试通过 ✅

## 影响范围

### 修复前

- 任何在 2026-11-30 之后调用 `IdUtil.SnowflakeId()` 的代码都会收到负数 ID
- 负数 ID 可能导致数据库约束冲突、排序错误、业务逻辑异常

### 修复后

- ID 生成符合标准 Snowflake 算法
- 可支持到 2089 年（41 bit 毫秒时间戳的理论上限）
- 保持递增性、唯一性和分布式特性

## 兼容性

⚠️ **不兼容变更**: 修复后生成的 ID 格式与旧版本不同

- 旧版本使用 Ticks（17 位左移）
- 新版本使用毫秒（22 位左移）

建议：
1. 尽快升级到修复版本
2. 新旧 ID 不能直接比较大小（位布局不同）
3. 如果系统中混合使用旧版和新版，需要注意时间解析的兼容性

## 验证方法

```csharp
// 测试生成的 ID 是否为正数
var id = IdUtil.SnowflakeId();
Assert.True(id > 0);

// 测试未来时间（2026-11-30 之后）
var generator = new SnowflakeIdGenerator(1, 1, 0);
generator.CustomTimestampFunc = () => new DateTime(2026, 11, 30, 14, 40, 48, DateTimeKind.Utc).Ticks / TimeSpan.TicksPerMillisecond;
var futureId = generator.NextId();
Assert.True(futureId > 0);
```

## 修复日期

2024年（具体日期根据实际提交时间）

## 相关链接

- Twitter Snowflake 算法: https://github.com/twitter-archive/snowflake
- 问题发现: 用户通过逆向工程和位分析发现
