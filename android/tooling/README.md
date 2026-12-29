# 在 Windows 上构建安卓触控版

[应用与使用说明](../README.md) · [图标来源和校验](../art/README.md) · [桌面版构建](../../docs/开发/构建与复测.md)

从仓库根目录操作。安卓与 Windows 共用 `engine/source`、`core` 和部分示例。只下载 `android` 文件夹无法完成构建。

准备 64 位 Windows、PowerShell 7.4 或更高版本、Node.js 24、Go 1.27.5、完整 JDK、Android SDK Platform 35、Build Tools 34.0.0 或更高版本，以及含 Windows LLVM 工具链的 Android NDK。需要使用 Windows 自带的 tar。首次构建会下载并校验 esbuild 和所需的 Go 依赖。

```powershell
pwsh -NoProfile -File ./android/build.ps1
```

也可以显式指定 `-Sdk`、`-Jdk` 和 `-Ndk` 目录。构建脚本用 aapt2 编译资源，用 javac 和 D8 编译应用，打包 arm64-v8a 和 x86_64 两份模拟引擎，再对齐、签名和校验内容。第一次完整构建后，若只更新 Java、界面资源和脚本，可使用 `-ScriptsOnly` 复用已有的引擎。改动 Go 代码后要重新执行完整构建。

安装包位于 `android/out/RotationLab-test.apk`，同目录有摘要和签名校验报告。默认没有图标缓存时使用文字与类别标识。若要在本地准备离线图标，请在打包前按[清单说明](../art/README.md)操作，确认你拥有相应的使用权限。图标不在开源代码许可范围内。

### 自行签名和设备升级

首次编译会在 `android/out/signing` 创建本机测试签名。请私下备份这份目录，不要分享、提交或清理后重建。设备已安装的应用只能用同一签名更新。仓库不包含发布用私钥。若你的设备已经安装其他签名的版本，先在应用内导出需要保留的资料。

### 离线手册

在仓库根目录执行 `node android/tooling/guide.cjs android/out/mobile-guide.html`，可将手机使用说明及配图合成一份离线 HTML。先创建输出目录，并为每次导出指定尚不存在的文件名。
