# 安卓离线图标

先在仓库根目录准备本机构建所需的图标，再执行常规打包。

```powershell
python -B android/tooling/prepare_art.py --fetch
python -B android/tooling/prepare_art.py
pwsh -NoProfile -File android/build.ps1
```

只有第一条命令会联网。第二条离线核对格式、尺寸与 SHA-256。下载中断可再次运行第一条。缓存放在忽略的 `android/out/artbuild/incoming` 下。没有缓存目录时仍可构建，界面用文字或部位标识代替图片。已经创建目录但素材不完整或校验不一致时，构建会指出问题文件，避免把残缺素材包当作完整版。

## 映射与来源

`catalog.tsv` 的三列依次为本地目录键、文件名（无后缀）和原始 PNG 摘要。当前 1,124 个键共用 965 张图片。角色和技能按角色编号查找，武器按武器编号查找，圣遗物同时匹配套装与部位。散件、未收录或玩家自制的对象保留文字。元素配色独立于图片加载。

| 键 | 项数 | 说明 |
| --- | ---: | --- |
| p | 138 | 角色头像，旅行者按性别共用头像 |
| t | 414 | 普通攻击、元素战技、元素爆发，旅行者按元素区分技能 |
| w | 256 | 武器 |
| r | 309 | 65 个套装，从 0 到 4 依次为花、羽、沙、杯、冠，单件套仅有冠 |
| e | 7 | 元素标识 |

标识和元素图片参考 [genshin-db 的图像索引](https://github.com/theBowja/genshin-db/tree/e6c893cb33a7bcdc827b4ac8aec499ba6292b08e/src/data/image)，其余图标按 [Enka.Network 图标说明](https://github.com/EnkaNetwork/API-docs/blob/master/api.md#icons-and-images) 核对。素材权利归其权利人，见 [随包说明](notice.txt)。仓库只保存清单和校验工具，代码许可不包含这些图像。

## 运行时

应用只从安装包内的清单读取图标。导入文件中的名称不能作为文件路径或网络地址。后台按所需尺寸解码并限制缓存大小，复用或移出屏幕的卡片会放弃过期请求。无图也能选角色、换配装和编辑动作。无需网络权限。
