# Galaxy.Debugger · 面向 LLM Agent 的 WinForms 自动化测试框架

把 WinForms 窗体的控件操作封装成脚本化 API，用 [LiteJs](../../../GCModeller/src/runtime/sciBASIC%23/vs_solutions/JavaScript/LiteJs.vbproj) 解释执行 LLM Agent 编写的 JavaScript 测试脚本；每一步操作、断言与截图都会汇总成一份可视化 HTML 报告，让**具备视觉能力的 LLM** 通过“脚本 + 截图 + 报告”自我迭代。

```
JS 测试脚本 (demo.js)
   │
   ├──> TestScriptHost   LiteJs Interpreter + 全局注入(test / ui / assert / step / log / shot)
   │        │
   │        └──> TestApi         测试门面 DSL（click / type / expect / screenshot ...）
   │                 │
   │                 └──> UserControl      控件操作层（UI 线程封送 + 重绘泵）
   │                          │
   │                          └──> ControlLocator   名称路径解析 / 通配符搜索
   │
   └──> TestSession
            ├──> TestReport + HtmlReportWriter   report.html
            ├──> DebugAudit                      report.json
            └──> screenshot/*.png
```

## 目录结构

| 路径 | 作用 |
|---|---|
| `Elements/UserControl.vb` | 控件操作层：点击/输入/选择/勾选/聚焦/等待/截图，全部自动封送到 UI 线程并在操作后重绘 + 泵消息 |
| `Elements/ControlLocator.vb` | 名称路径解析（逐级下钻、后缀匹配、`*`/`?` 通配符）、控件路径枚举 |
| `Elements/ElementNotFoundException.vb` | 控件未找到 / 类型不支持操作时抛出，消息里附带可用控件路径清单 |
| `Scripting/TestApi.vb` | 暴露给脚本的测试门面（camelCase DSL），每一步都写入报告与 `DebugAudit` |
| `Scripting/TestScriptHost.vb` | LiteJs 宿主：解析 → 注入全局 → 执行；语法/运行时/断言/宿主错误统一转为报告失败项 |
| `Scripting/ScriptLogIO.vb` | `console.*` 输出接收器（转发到宿主日志面板 / 控制台） |
| `Reporting/TestReport.vb` | 步骤时间线模型 + 汇总统计 + 纯文本渲染 |
| `Reporting/HtmlReportWriter.vb` | 深色主题 HTML 报告（汇总卡片、步骤卡片、截图引用或 base64 内嵌） |
| `TestSession.vb` | 会话总装：被测窗体 + 输出目录 + 脚本宿主 + 报告 + 事件 |
| `FormDebugger.vb` | 可视化调试器窗体：脚本编辑器、运行、日志、截图预览、打开报告 |
| `Samples/DemoForm.vb` | 示例被测窗体（按钮/文本框/下拉框/复选框/列表/选项卡） |
| `Samples/demo.js` | 示例测试脚本（作为 LLM few-shot 范本） |
| `GalaxyDebugger.Demo/Program.vb` | 控制台测试宿主（CLI） |

## 快速开始

```powershell
# 1) 直接跑内置示例（示例窗体 + 内置 demo.js + 报告）
dotnet run --project G:\galaxy\src\GalaxyDebugger.Demo

# 2) 跑指定脚本
dotnet run --project G:\galaxy\src\GalaxyDebugger.Demo -- .\my-test.js

# 3) 指定输出目录
dotnet run --project G:\galaxy\src\GalaxyDebugger.Demo -- /run /script .\my-test.js /out .\out

# 4) 打开可视化调试器窗体
dotnet run --project G:\galaxy\src\GalaxyDebugger.Demo -- /ui
```

进程退出码：`0` 全部通过、`1` 存在失败项、`2` 脚本文件不存在。

嵌入到已有的 WinForms 应用中：

```vb
Using target As New MyMainForm()
    target.Show()
    Application.DoEvents()

    Dim session As New TestSession(target, ".\galaxy-debugger-report\run1")

    AddHandler session.LogWritten, Sub(level, text) Console.WriteLine($"[{level}] {text}")
    AddHandler session.Captured, Sub(png) Console.WriteLine("shot: " & png)
    AddHandler session.Finished, Sub(report) Console.WriteLine(report.ToString())

    Dim passed = session.RunScript(IO.File.ReadAllText("smoke.js"), "smoke.js")
    ' 输出目录内生成 report.html / report.json / screenshot\*.png
End Using
```

## 脚本 DSL

脚本里可直接使用全局对象 `test`（测试门面）与 `ui`（底层控件操作层）。`test` 的方法名是 **camelCase**，并且每个动作/断言都会写入报告。

### 交互

| 方法 | 说明 |
|---|---|
| `test.click(name)` | 点击控件；`Button/CheckBox/RadioButton/LinkLabel` 走 `PerformClick`，其它控件发送原生鼠标消息 |
| `test.doubleClick(name)` / `test.rightClick(name)` | 双击 / 右键（常用于触发右键菜单） |
| `test.type(text, name?)` / `test.setText(text, name?)` | 写入文本（TextBox / RichTextBox / MaskedTextBox / ComboBox / NumericUpDown / ListBox） |
| `test.clear(name?)` | 清空文本 |
| `test.select(name, index)` | 按索引选择 ComboBox / ListBox / TabControl / ListView |
| `test.selectText(name, text)` | 按文本选择 ComboBox / ListBox / TabControl（找不到时会列出可选项） |
| `test.check(name, checked?)` / `test.uncheck(name)` | 勾选 / 取消勾选 CheckBox、RadioButton |
| `test.focus(name)` | 聚焦 |
| `test.wait(ms)` | 等待并持续泵消息（让异步回调 / 重绘完成） |
| `test.waitFor(name, timeoutMs?)` | 等待控件出现，超时返回 `false`（不中断脚本） |
| `test.setAutoWait(ms)` | 设置每次操作后自动等待的毫秒数（弱网/动画场景） |

### 查询

| 方法 | 说明 |
|---|---|
| `test.exists(name)` | 控件是否存在 |
| `test.text(name)` | 控件文本 |
| `test.visible(name)` / `test.enabled(name)` / `test.checked(name)` | 可见 / 可用 / 勾选状态 |
| `test.elements()` | 返回当前窗体全部可用控件路径（Agent 自省用） |
| `test.outputDir()` | 本次报告输出目录 |

### 断言

| 方法 | 说明 |
|---|---|
| `test.expect(condition, message?)` | 断言成立；**不中断**脚本，返回布尔值 |
| `test.expectText(name, expected)` | 断言文本精确匹配，失败时带上实际值 |
| `test.expectVisible(name, expected?)` / `test.expectEnabled(name, expected?)` | 断言可见性 / 可用性 |
| `test.require(condition, message?)` | 断言成立；**失败即中断**（fail-fast） |
| `test.fail(message?)` | 主动失败并中断 |

### 记录与截图

| 方法 | 说明 |
|---|---|
| `test.step(title)` | 标记业务步骤，报告按步骤分组 |
| `test.log(message)` | 写日志（同时进报告与控制台） |
| `test.screenshot(name?, fileName?)` | 截取控件（`name` 为空时截整个窗体），保存 PNG 并返回绝对路径 |
| `test.shot(name?)` | `screenshot` 简写，自动编号命名 |

### 全局简写

| 全局 | 等价于 |
|---|---|
| `assert(cond, msg?)` | `test.require` |
| `step(title)` | `test.step` |
| `log(msg)` / `print(msg)` / `console.log` | `test.log` |
| `shot(name?)` | `test.shot` |

## 控件路径语法

`name` 是**相对根控件的路径后缀**，大小写不敏感，支持 `*` / `?` 通配符：

```js
test.click('btnSubmit');              // 全树按名搜索，命中层级最浅的那个
test.click('panel1.btnSubmit');       // 逐级下钻
test.click('*.btn*');                 // 通配符
test.expect(test.exists('pageDetail.lblDetail'));   // 中间容器名可以省略
```

找不到控件时的错误信息会附带当前窗体可用的控件路径（最多 40 条），LLM 可以直接据此修正脚本：

```
未找到控件 'btnDoesNotExist'。
当前窗体上可用的控件路径：
  DemoForm  [DemoForm]
  DemoForm.panel1  [Panel]
  DemoForm.panel1.btnSubmit  [Button]
  ...
```

## 输出产物

```
<output>/
├── report.html          深色主题报告：通过/失败汇总 + 步骤时间线 + 截图
├── report.json          DebugAudit 审计事件（JSON）
└── screenshot/
    ├── 001_panel1.png   自动编号截图
    └── step2_form_filled.png   脚本指定文件名的截图
```

- 报告里的截图默认用相对路径引用；`TestSession.EmbedImages = True` 可改为 base64 内嵌（单文件分享）。
- `report.json` 由 `DebugAudit` 生成，包含 `captures` / `records` / `failureCount`，便于程序化断言。
- 断言同时写入 `DebugAudit`（非条件编译版本 `Test`，Release 下依然生效）。

## 已知限制

- **窗体必须可见**：`DrawToBitmap` 对隐藏/最小化窗体输出空白，宿主会先 `Show()` 再执行脚本。
- **无事件循环**：LiteJs 的 Promise 同步结算，没有 `setTimeout`；需要等待时用 `test.wait(ms)` / `test.waitFor(...)`。
- **单线程串行**：脚本引擎的 `JsRuntime.Io` 是模块级静态状态，`TestSession.IsRunning` 负责防重入，不要让两个脚本并发执行。
- **脚本死循环无法中断**：`wait` 内部会泵消息，但纯 `while(true){}` 会一直占用 UI 线程。
- **控件类型覆盖**：文本类 / 选择类 / 勾选类 / 按钮类已覆盖；`DataGridView` 单元格、`TreeView` 节点、第三方控件需要扩展 `UserControl`。
- **截图内容**：部分自绘控件（如 WebView、硬件加速渲染）可能截取为空白。

## 为 LLM 生成 API 提示（可选）

可以用 LiteJs 的 `.d.ts` 生成器为 `Galaxy.Debugger.dll` 生成 TypeScript 声明，作为 Agent 的上下文：

```powershell
dotnet run --project G:\GCModeller\src\runtime\sciBASIC#\vs_solutions\NJS -- --dts G:\galaxy\src\GalaxyDebugger.Demo\bin\Debug\net10.0-windows\Galaxy.Debugger.dll
```

## 可视化调试器

`/ui` 打开的窗体包含：脚本编辑器（行号栏）、运行按钮、实时日志、截图预览与缩略图列表、一键打开 HTML 报告。运行期间按钮禁用，避免 `Application.DoEvents` 嵌套导致重复执行；被测窗体 `DemoForm` 会自动打开并置顶。
