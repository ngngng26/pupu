# GitHub 关键词速查 · 任务噗噗

面向 WPF / .NET Framework 4.7.2、零 NuGet 依赖（`libs\` 内置 DLL）的技术选型搜索。

---

## 0. 通用限定符

| 限定符 | 作用 | 常用写法 |
|---|---|---|
| `in:name` `in:description` `in:readme` `in:topics` | 限定匹配位置 | `file explorer in:name,description` |
| `language:C#` | 语言 | 必加 |
| `stars:>N` | 热度下限 | 过滤玩具项目 |
| `pushed:>2025-01-01` | 活跃度 | 比 star 更能反映可维护性 |
| `archived:false` | 排除归档 | 必加 |
| `license:mit` | 许可 | 决定能否 vendor |
| `topic:wpf` | 主题标签 | 比裸词准 |
| `fork:false` | 排除 fork | 降噪 |
| `size:<5000` | 仓库体积 KB | 小项目好读好抄 |
| `-word` | 排除 | `-winforms` |

组合规则：多词默认 **AND**；`OR` 必须大写；`"短语"` 精确匹配；`in:` 可多字段逗号分隔。

---

## 1. 拖动动画

| 意图 | 关键词 |
|---|---|
| 拖放框架 | `drag drop framework`、`drag adorner`、`drop target adorner` |
| 重排让位 | `drag animated panel`、`drag reorder`、`reorderable list`、`insert placeholder` |
| 视觉反馈 | `drag ghost`、`drag preview`、`drop shadow drag`、`snap animation` |
| 滚动容器 | `virtualizing panel`、`smooth scroll wpf` |
| Tab 撕裂 | `draggable tabs`、`tear out tabs`、`dockable tabs` |

可直接粘贴：

```
topic:wpf drag drop language:C#
drag animated panel language:C# in:name,description
reorderable list language:C# topic:wpf
```

---

## 2. 搜索

| 意图 | 关键词 |
|---|---|
| 模糊匹配 | `fuzzy matching`、`fuzzy search`、`levenshtein`、`jaro winkler` |
| 中文处理 | `pinyin`、`chinese segmentation`、`jieba`、`traditional simplified convert` |
| 索引 | `inverted index`、`full text search`、`search index` |
| 排序 | `relevance ranking`、`bm25`、`search scoring` |
| 高亮 | `text highlight`、`search highlight`、`run inline` |
| UI 性能 | `virtualized search results`、`debounce search` |

可直接粘贴：

```
fuzzy search language:C# in:name archived:false
pinyin language:C# in:name,description
inverted index language:C# stars:>50
```

---

## 3. 文件管理

| 意图 | 关键词 |
|---|---|
| 浏览界面 | `file browser`、`file explorer`、`file manager`、`folder tree`、`breadcrumb`、`miller columns` |
| 列表虚拟化 | `virtualizing panel`、`thumbnail grid`、`virtualizing wrap panel` |
| 选择器 | `folder picker`、`folder browser dialog`、`IFileOpenDialog`、`IFileDialog` |
| Shell 集成 | `IShellItemImageFactory`、`SHGetFileInfo`、`shell thumbnail`、`shell context menu` |
| 预览 | `file preview`、`pdf preview`、`hex viewer`、`syntax highlighting viewer` |
| 归档 | `archive library`、`zip extraction`、`7z reader` |

可直接粘贴：

```
file browser language:C# topic:wpf archived:false
virtualizing panel language:C# topic:wpf
IShellItemImageFactory language:C#
folder picker language:C# in:readme
```

**不用 `module`** —— 英文项目极少这么命名，改用 `control` / `library` / `panel` / `view`。

---

## 4. 创建项目库

| 零件 | 关键词 |
|---|---|
| 建库弹窗 | `new project dialog`、`create dialog`、`modal dialog validation` |
| 分步向导 | `wizard`、`stepper wizard`、`onboarding wizard` |
| 模板画廊 | `template gallery`、`starter template`、`preset picker`、`scaffold generator` |
| 预置数据 | `seed data`、`sample data factory`、`default preset` |
| 容器层级 | `workspace manager`、`collection management`、`library management`、`folder tree model`、`hierarchical list`、`nested items` |

可直接粘贴：

```
template gallery language:C# topic:wpf archived:false
new project dialog language:C# in:readme
folder tree language:C# topic:wpf stars:>30
"project template" language:C# in:name,description
wizard stepper language:C# wpf
```

---

## 5. 附件管理

| 零件 | 关键词 |
|---|---|
| 模型服务 | `attachment management`、`attachment service`、`attachment repository`、`attachment storage` |
| 添加交互 | `drag drop files`、`file drop target`、`drop zone`、`multi file select`、`clipboard file paste`、`import files` |
| 列表展示 | `attachment list`、`file list item`、`attachment card`、`file chip`、`thumbnail grid` |
| 生命周期 | `orphan file cleanup`、`file integrity check`、`content hash deduplication`、`relative path storage`、`file watcher missing file`、`storage quota` |

可直接粘贴：

```
attachment management language:C# in:readme archived:false
drag drop files language:C# topic:wpf
orphan file cleanup language:C#
content hash deduplication language:C# in:name
```

**不用 `upload`** —— 桌面端命中全是 Web 项目，改用 `add files` / `import files`。

---

## 6. 噪音词黑名单

| 词 | 会撞上什么 | 替代 |
|---|---|---|
| `file` | 几百万条 | 加 `in:name` 或修饰词 |
| `manager` | 包管理器、下载器 | 配 `file` |
| `explorer` | IE、无关项目 | `file explorer` |
| `attachment` | 邮件附件、心理学依恋理论 | 配 `management` / `storage` / `in:name` |
| `library` | 所有叫“库”的东西 | `library management` / `document library` |
| `template` | C++ 模板元编程 | 配 `language:C#` |
| `upload` | Web 上传组件 | `add files` |
| `module` | 几乎零命中 | `control` / `library` |
| 中文裸词 | 命中率极低 | 只在 `in:readme` 下用（`文件管理`、`附件管理`、`项目库`、`资料库`） |

---

## 7. 组合查询模板

```
# 找“能直接 vendor 的小库”
<关键词> language:C# topic:wpf stars:20..300 size:<3000 archived:false

# 找“还活着的成熟项目”
<关键词> language:C# stars:>500 pushed:>2025-01-01 archived:false

# 找“可直接抄的代码片段”（改用代码搜索）
<API 名> language:C#

# 找国内项目
<英文关键词> language:C# in:readme <中文词>
```

---

## 8. 评估清单（5 个硬指标）

1. **最近提交** —— 半年无更新直接跳过（`pushed:` 已筛）
2. **LICENSE** —— MIT / Apache-2.0 才敢 vendor；GPL 会污染发布
3. **TargetFramework** —— 打开 `.csproj`，`net472` 可用的前提是有 `netstandard2.0` 或 `net4x` 目标
4. **依赖数** —— `PackageReference` 超过两三个就别引（本项目 `NuGet.config` 清空了包源）
5. **Issue 健康度** —— 高 DPI、主题切换相关 issue 是否有人回应

落地方式：`libs\<名称>\` 放 DLL + `LICENSE` + `NOTICE.md`，csproj 用 `HintPath` 引用（与 `GongSolutions.WPF.DragDrop` 一致）。

---

## 附：本机环境限制

`C:\Windows\System32\drivers\etc\hosts` 中存在 40+ 条将 `github.com`、`api.github.com`、`raw.githubusercontent.com`、`*.github.io` 等指向 `127.0.0.1` 的记录（带 `#S302` 标记，会被某工具周期性重写）。因此：

- 浏览器与命令行均无法访问 GitHub；
- 可用替代：`www.nuget.org` / `nuget.azure.cn`（可访问，用于核对版本、TFM、许可）；
- 恢复方式：注释这些行（需管理员）并关闭写入它的工具，否则会被覆盖。
