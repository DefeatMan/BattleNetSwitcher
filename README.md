# BattleNetSwitcher

在 Windows 10 / 11 x64 上按区服切换战网账号。图形界面和命令行共用账号、设置及本地快照。图形界面还可让指定应用临时断网、静音。

[下载](https://github.com/DefeatMan/BattleNetSwitcher/releases/latest) · [官网](https://defeatman.github.io/BattleNetSwitcher/) · [反馈问题](https://github.com/DefeatMan/BattleNetSwitcher/issues)

## 选择下载文件

| 文件 | 适用场景 |
| --- | --- |
| `BattleNetSwitcher.exe` | 图形界面，双击运行 |
| `BattleNetSwitcher.Cli.exe` | 命令行和脚本 |
| `BattleNetSwitcher-fxdep.zip` | 同时使用两者，需安装 .NET 8 桌面运行时 |

两个独立 EXE 都自带运行时。当前发布流程未做代码签名。校验文件时，在 PowerShell 执行 `Get-FileHash .\BattleNetSwitcher.exe -Algorithm SHA256`，与同一发布页的 `SHA256SUMS.txt` 核对。若明确提示病毒，请暂停运行，反馈版本、告警名称和文件哈希。

## 切换账号

1. 在战网登录并勾选「记住密码」。账号列表为空时，工具会将战网已保存的邮箱导入当前区服。
2. 在「账号切换」页选区服，双击账号或点「切换」。切换立即开始，进度和结果显示在列表下方。工具会关闭战网、更新配置，默认自动重启战网。
3. 其他区服用「添加账号」补录。新账号可留空邮箱，点「启动战网并等待登录」，登录后确认自动填入的邮箱。

**快照按邮箱和区服分别保存。** 默认切换时更新原账号的快照，再尝试恢复目标快照。登录并完成验证后，也可点「更新当前快照」手动保存战网当前账号的状态。快照失效时仍需重新登录。

**移除前请留意**，图形界面的 `×` 会移除该区服的本地记录，并删除该邮箱在**所有区服**的快照。战网账号本身不受影响。

## 一键拔线

选择 EXE 或运行中的进程，设置断网时长（1–3600 秒，默认 3 秒），可勾选「同时静音」。到时自动恢复。

修改 Windows 防火墙需要管理员权限。取消授权或在「设置」中禁用一键拔线后，仍可切换账号。更改此设置后请重启工具。

## 命令行

```powershell
.\BattleNetSwitcher.Cli.exe list
.\BattleNetSwitcher.Cli.exe add player@example.com -r US
.\BattleNetSwitcher.Cli.exe switch player@example.com -r US
.\BattleNetSwitcher.Cli.exe snapshot list
.\BattleNetSwitcher.Cli.exe help
```

- `-r` 或 `--region` 指定区服，可用 `CN`、`US`、`EU`、`KR`、`TW`。同一邮箱有多个区服时须指定目标区服。
- `remove <邮箱> -r <区服>` 只移除该区服的记录，保留快照。`snapshot remove <邮箱>` 省略区服时会删除该邮箱的所有快照。
- `snapshot help` 列出快照命令。保存前确认已登录对应账号和区服，恢复前先手动关闭战网。

## 本地数据

- `%APPDATA%\BattleNetSwitcher\` 下的 `accounts.json`、`config.json`、`Snapshots\` 分别存放账号、设置和快照。快照含本地登录数据，请勿共享。
- 战网配置默认在 `%APPDATA%\Battle.net\Battle.net.config`。改写前会尝试创建 `.backup` 备份。便携版可在「设置」中指定程序、配置文件和快照路径。
- `HKCU\Software\BattleNetTool` 保存界面选项和断网设置。

## 从源码构建

安装 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) 和 GNU Make，在仓库根目录运行 `make`。默认目标为 `Release / win-x64`，输出到 `build/gui` 和 `build/cli`。

`make publish` 在 `build/publish` 下生成独立版和依赖运行时版。其他目标见 `make help`。项目版本由 [Version.txt](Version.txt) 指定，静态网站见 [Website](Website/README.md)。

[MIT 许可](LICENSE) · 本项目与 Blizzard Entertainment 无关联。Battle.net 和战网是其商标或注册商标。
