
## 项目概述

AutoCAD 2023 测绘插件，C# .NET Framework 4.8 类库项目，编译为 DLL 后通过 AutoCAD 的 `NETLOAD` 命令加载运行。Visual Studio 2022 解决方案。

## 构建与调试

在 AutoCAD 中用 `NETLOAD` 命令加载该 DLL。

## 命令速查表

| 命令 | 文件 | 功能 |
|------|------|------|
| ZGCD | 展点.cs | 从DAT文件导入高程点（圆+十字+点号） |
| ImportPoints | 展点.cs | 从DAT文件导入 |
| ExportPoints | 展点.cs | 导出选中点到DAT文件 |
| LabelCoord | 基础命令.cs | 坐标标注 |
| Azimuth | 基础命令.cs | 方位角计算 |
| AreaCalc | 基础命令.cs | 面积标注 |
| Slope | 基础命令.cs | 坡度计算 |
| SPX1 | 绘示坡线.cs | 按数量绘制示坡线（长短交替） |
| SPX2 | 绘示坡线.cs | 按比例尺绘制示坡线（长短交替） |
| SPXSETTING | 绘示坡线.cs | 设置示坡线绘图参数 |
| DMT | 绘制断面图.cs | 横断面图：沿中心线按间距做垂直截面，与地形线求交绘制断面 |
| DMTSETTING | 绘制断面图.cs | 绘制断面图参数设置 |
| VOLCLC | 绘制断面图.cs | 统计断面 |
| Cooradj | 坐标改正.cs | 四参数坐标改正（支持圆/块/点/文字） |
| QTABLE | CreateTable.cs | 快速表格 |
| ADDTEXT | CreateTable.cs | 表格中添加文字 |
| 创建工具条 | toolbar.cs | 创建工具条 |
| 创建选项卡 | toolbar.cs | 创建选项卡 |


## 代码架构

所有类位于命名空间 `测绘插件`，通过 `[CommandMethod("命令名")]` 注册可被 AutoCAD 调用的命令。


## 图层规范

| 图层名 | 颜色索引 | 用途 |
|--------|---------|------|
| GCD | 3 (绿) | 高程点标记+高程注记 |
| ZDH | 5 (蓝) | 点号注记 |
| DMZJ | 2 (黄) | 注记文字/断面图 |
| DMTZ | 默认 | 坡线/示坡线 |


## 坐标系统

DAT 数据格式为大地坐标系（北X东Y），导入时自动转换为 CAD 坐标系：`CadX=DatY, CadY=DatX`。高程（H）保持不变。导出时反向转换。
