# BattleNetSwitcher 官网

[官网](https://defeatman.github.io/BattleNetSwitcher/) 使用静态 HTML 和 CSS，无需构建。修改文案和界面预览请编辑 [index.html](index.html)，样式见 [home.css](assets/home.css)。

在仓库根目录运行 `python3 -m http.server 8765 --bind 127.0.0.1 --directory Website`，打开 [本地预览](http://127.0.0.1:8765/)。

[Pages 工作流](../.github/workflows/pages.yml) 读取 [Version.txt](../Version.txt) 和 [Directory.Build.props](../Directory.Build.props)，更新版本与下载地址。推送 `v*` 标签、发布 Release 或手动运行工作流都会触发部署。
