# ShutdownTimer · 时序（正式版）

MEIMAO-A 组织维护的 ShutdownTimer 正式版。自 `v2.3.0.0` 起，原先独立维护的 FolderGuard 已完整内置到本程序：**文件夹保护不再需要另行安装 FolderGuard，也不再保留独立的功能版本**。

- 当前正式版：`v2.3.0.0`
- 仓库：<https://github.com/MEIMAO-A/ShutdownTimer>
- 更新渠道：`Official`
- 原仓库 `MEIMAOA/ShutdownTimer` 的源码、标签和全部 33 个历史 Release（35 个资产）已迁移到本仓库；原仓库已取消归档并同步接收本版本的提交、标签与 Release，两处均可获取并构建最新正式版。

## 三种版本与内置文件夹保护

| 仓库 | 版本 | 内置文件夹保护 | 其他差异 |
| --- | --- | --- | --- |
| `MEIMAO-A/ShutdownTimer`（本仓库） | `v2.3.0.0` | 完整内置 | 正式版 |
| `MEIMAO-A/ShutdownTimer-Edu` | `v1.3.0.0` | 完整内置 | 教育分支功能 |
| `MEIMAO-A/ShutdownTimer-Custom` | `v1.3.0.0` | 完整内置 | 定制分支功能 |

三个版本使用同一套保护引擎与设置页面。启动 ShutdownTimer 后，在左侧导航进入 **文件夹保护** 即可管理：

- 访问密码（ML-KEM-768 后量子密钥封装 + AES-256-GCM 加密保存 PBKDF2 验证数据；PBKDF2-HMAC-SHA256 校验）；
- 受保护文件夹，以及受保护文件夹下再嵌套受保护子文件夹的分级保护；
- 每个文件夹的单独密码（未设置时使用全局访问密码）；
- Windows EFS 加密 + NTFS ACL 收紧的增强保护（可按文件夹启用/解除）；
- 在资源管理器打开受保护文件夹时显示全屏密码遮罩，密码错误或取消会返回上一级；
- 检测 OBS、Bandicam、ShareX 等常见录屏软件；检测到后保护范围扩大到受保护文件夹的上一级目录，并显示顶部提示；
- 保护状态、立即重新锁定，以及访问密码修改。

首次进入「文件夹保护」需要设置访问密码；已设置密码后再次进入管理界面需验证密码。使用说明与安全边界也显示在该页面中。

### 与旧 FolderGuard 配置兼容

内置引擎仍使用原 FolderGuard 的受保护配置位置与格式：`%ProgramData%\FolderGuard\config.json`（AES-256-GCM 加密、主文件/备份/10 个随机冗余副本）。因此升级后可直接沿用旧 FolderGuard 已设置的访问密码、受保护文件夹、单独密码、EFS+ACL 选择等，无需重新录入。

> 保护是资源管理器界面层的访问限制，不是内核级或管理员不可绕过的安全边界；第三方文件管理器、命令行等不在遮罩覆盖范围内。EFS 密钥丢失将无法恢复加密文件，启用前请确认当前 Windows 账户的 EFS 证书/密钥可用。

## FolderGuard 的新定位

`MEIMAO-A/FolderGuard` 从 `v3.0.0` 起只保留 ShutdownTimer 跳转入口：

1. 启动时检测是否已安装或运行 ShutdownTimer / ShutdownTimer-Edu / ShutdownTimer-Custom 任一版本；
2. 已安装则提示将 ShutdownTimer 更新到内置 FolderGuard 的新版本，并打开它；
3. 未安装则默认下载并安装 **正式版 ShutdownTimer**，然后打开；
4. 不再提供独立的文件夹保护、独立更新、独立托盘守护或开机自启；旧版留下的 FolderGuard 计划任务 / 启动项会由跳转版清理。

## 从源码构建（正式版）

要求：Windows 10 1809+ / Windows 11 x64、.NET SDK 8.0、可还原项目使用的 NuGet 包。

```powershell
# 在仓库根目录
dotnet build Updater\Updater.csproj -c Release -p:Platform=x64
dotnet publish ShutdownTimer\ShutdownTimer.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o publish\official
```

正式版默认配置为 `Official`；Edu / Custom 仓库分别在 `ShutdownTimer.csproj` 中把 `EducationBuild` / `CustomBuild` 默认为 `true`（也可在构建时显式传入）。

发布包为 `publish\official` 目录下的全部文件（保留根目录结构后压缩为 `ShutdownTimer-v2.3.0.0-win-x64.zip`），其中包含 `ShutdownTimer.exe` 与 `Updater\ShutdownTimer.Updater.exe`。

## 更新

程序内的检查更新、关于页与资讯均指向 `MEIMAO-A` 下的三个 ShutdownTimer 仓库；更新通过自带的 Updater 完成。`news.json` 由 `.github/workflows/update-news.yml` 每日根据 `MEIMAO-A/ShutdownTimer`、`MEIMAO-A/ShutdownTimer-Edu`、`MEIMAO-A/ShutdownTimer-Custom` 等仓库的 Release 生成。
