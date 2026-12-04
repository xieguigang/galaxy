---
name: winform-llm-agent-test-framework
overview: 在 GalaxyDebugger 项目中构建面向 LLM Agent 的 WinForms 自动化测试框架：增强控件操作封装、以 LiteJs 作为脚本引擎暴露独立测试门面（TestApi）、截图落盘、HTML 测试报告，并提供示例测试宿主与可视化调试器窗体。
design:
  styleKeywords:
    - 开发者控制台
    - 深色分层
    - 高对比状态色
    - 等宽代码排版
    - 紧凑专业
  fontSystem:
    fontFamily: Segoe UI
    heading:
      size: 15px
      weight: 600
    subheading:
      size: 13px
      weight: 600
    body:
      size: 12px
      weight: 400
  colorSystem:
    primary:
      - "#6C5CE7"
      - "#00B8D9"
      - "#2D2B55"
    background:
      - "#14141F"
      - "#1E1E2E"
      - "#252538"
    text:
      - "#E6E6F0"
      - "#A0A0B8"
      - "#FFFFFF"
    functional:
      - "#2ECC71"
      - "#FF5C5C"
      - "#F1C40F"
todos:
  - id: harden-usercontrol
    content: 新增 ControlLocator 并重构 UserControl：修复路径查找、UI 线程封送与重绘、扩展交互与 PNG 截图保存，使用 [skill:lsp-code-analysis] 校验既有 API 引用面
    status: completed
  - id: build-report-session
    content: 实现 TestReport 与 HtmlReportWriter，新增 TestSession 负责截图目录、DebugAudit 记录、report.html/report.json 落盘与事件回调
    status: completed
    dependencies:
      - harden-usercontrol
  - id: script-host-dsl
    content: 实现 TestApi DSL 与 TestScriptHost/ScriptLogIO：注入 test/ui/assert/step/log/shot，语法与运行时错误统一转为报告失败项
    status: completed
    dependencies:
      - build-report-session
  - id: sample-script-form
    content: 新增 DemoForm 示例被测窗体、demo.js 示例脚本与 SampleScripts 资源读取，并在 vbproj 登记 EmbeddedResource
    status: completed
    dependencies:
      - script-host-dsl
  - id: debugger-window
    content: 实现 FormDebugger 调试器窗体：脚本编辑器、运行、日志、截图预览与打开报告，接入 TestSession 事件并防重入
    status: completed
    dependencies:
      - sample-script-form
  - id: console-demo-host
    content: 使用 [skill:scibasic-cli-framework] 新增 GalaxyDebugger.Demo 控制台项目与 Program.vb，按 DebugAudit 输出报告与退出码，并加入 Galaxy-UI.sln
    status: completed
    dependencies:
      - sample-script-form
  - id: docs-readme
    content: 编写 GalaxyDebugger/README.md：DSL API 表、报告结构、运行方式、已知限制与 .d.ts 生成提示
    status: completed
    dependencies:
      - debugger-window
      - console-demo-host
---

## 用户需求

在 `G:\galaxy\src\GalaxyDebugger\GalaxyDebugger.vbproj`（Galaxy.Debugger，.NET 10 WinForms 类库）中构建一套**面向 LLM Agent 的 WinForms 自动化测试框架**：把窗体控件操作封装为脚本化 API，脚本经 `LiteJs`（`G:\GCModeller\src\runtime\sciBASIC#\vs_solutions\JavaScript\LiteJs.vbproj`）解释执行，操作完成后还能对控件/窗体截图，让具备视觉能力的 LLM 通过"脚本 + 截图 + 报告"迭代验证界面行为。

## 产品概述

框架向 LLM 暴露一个简洁的测试 DSL 对象（`test`），脚本可查找控件、点击、输入、选择、勾选、等待、断言、截图与分步标记；每次执行都会把操作、断言结果与 PNG 截图汇总为一份可直接浏览的 HTML 测试报告，Agent 读报告 + 看图即可判断是否通过。同时提供可视化调试器窗体（人/Agent 交互运行脚本）与可直接跑通的示例测试程序。

## 核心功能

- **控件操作层**：按名称路径（如 `panel1.txtName`）查找控件，支持路径逐级匹配、全树按名/通配搜索；未命中时抛出包含"可用控件路径清单"的错误，便于 Agent 自我纠正。
- **交互能力**：点击（Button/CheckBox/RadioButton/LinkLabel 等）、文本输入与清空、下拉/列表/选项卡选择、勾选切换、聚焦、按控件读取文本与可见性、等待控件出现（超时）与等待界面刷新。
- **截图**：`shot(name?)` 截取目标控件或整窗体，保存为 PNG 并返回文件路径，供视觉 LLM 直接读取；同名自动编号避免覆盖。
- **测试门面 DSL（与底层解耦）**：`test.click / type / select / check / uncheck / expect / expectText / step / screenshot / log / wait / waitFor / exists / text`，并额外注入全局 `assert(...)`、`step(...)`、`log(...)`、`shot(...)` 简写。
- **测试报告**：每步记录时间、标题、状态、消息与截图，输出 `report/report.html`（含截图引用或内嵌图）与 `report/report.json`（调试审计事件），含通过/失败/耗时汇总，失败项高亮。
- **调试器窗体**：左侧脚本编辑器 + 运行按钮，下方实时日志，右侧截图预览与截图列表，可一键打开 HTML 报告；运行期间防重复触发。
- **示例与验证**：内置示例被测窗体（按钮/文本框/下拉框/复选框/列表/选项卡）与示例 `.js` 脚本，控制台测试程序可直接运行并按 `DebugAudit` 规则记录与生成报告，退出码反映失败数。
- **使用文档**：`README.md` 说明 DSL、报告结构、三种运行方式与已知限制（无事件循环、需可见窗体才能截图等）。

## 技术栈

- 语言/运行时：VB.NET，`net10.0-windows`，WinForms（沿用现有 SDK 风格项目设置）
- 脚本引擎：既有 `LiteJs` 引用（`Microsoft.VisualBasic.ApplicationServices.VM.JavaScript`），走 `Interpreter` + `DefineGlobal` 的 CLR 反射桥接
- 测试记录：`Microsoft.VisualBasic.ApplicationServices.Debugging.DebugAudit`（Core 项目，已在引用内）
- 报告：手写 HTML + `DebugAudit.SaveReport` 的 JSON，无额外模板/前端依赖
- 截图：`Control.DrawToBitmap` + `Bitmap.Save(path, ImageFormat.Png)`

## 实现方案

### 分层设计

```mermaid
graph TD
    A["JS 测试脚本 (demo.js)"] --> B["TestScriptHost<br/>LiteJs Interpreter + ScriptIO"]
    B --> C["TestApi (测试门面 DSL)"]
    C --> D["UserControl (控件操作层)"]
    D --> E["ControlLocator<br/>路径解析 / 全树搜索"]
    C --> F["TestSession"]
    F --> G["TestReport / HtmlReportWriter"]
    F --> H["DebugAudit (审计事件 + JSON)"]
    F --> I["screenshot/*.png"]
    J["FormDebugger (调试器窗体)"] --> F
    K["GalaxyDebugger.Demo (控制台宿主)"] --> F
```

- **底层 `UserControl`**：仍是"操作控件"的唯一实现处（点击/文本/选择/截图），补充 UI 线程封送与重绘泵、更多控件类型、截图保存重载；保留原有 `Capture() As Image` 签名不破坏兼容。
- **`ControlLocator`**：独立承担路径解析与搜索，修复现有 `FindElement` 的路径语义缺陷（首段与根名比对的错误逻辑、无越界保护），并提供 `AvailablePaths()` 供错误信息与 Agent 自省使用。
- **`TestApi`**：面向脚本的门面，方法名/参数保持 camelCase 的 DSL 语义，内部全部委托给 `UserControl`/`ControlLocator`，同时把每步动作、断言写入 `TestReport` 与 `DebugAudit`。与 `UserControl` 解耦：Agent 只面对稳定 DSL，底层可独立演进。
- **`TestScriptHost`**：`Interpreter` 生命周期与全局注入（`test`、`ui`、`assert`、`step`、`log`、`shot`），统一捕获 `ParseException`（语法错误，含行列）与 `JsRuntimeException`（`.Stack` 取 JS 帧）并转为报告中的失败项，而不是抛给 UI。
- **`TestSession`**：总装入口，`Attach(form)` + 输出目录 + 截图编号 + 事件（`LogWritten`/`Captured`/`Finished`），一次 `RunScript/RunFile` 结束后统一 `Flush()` 生成 HTML 与 JSON 报告。

### 关键技术决策与权衡

1. **独立门面而非直接暴露 `UserControl`**（用户已选）：Agent 看到的是 `test.click('panel1.btnOk')` 这类无歧义 DSL；反射桥接按精确成员名匹配，门面可用 camelCase 命名而不污染底层。代价是多一层转发（纯内存调用，可忽略）。
2. **截图返回 PNG 路径**（用户已选）：`Image` 在 JS 侧只是代理对象，无法被视觉模型读取；落盘路径既能给 LLM 直接读图，又能被 HTML 报告引用。`UserControl.Capture` 保留 `As Image`，另加 `SaveCapture(name, path) As String`。
3. **报告手写 HTML**：不引入模板引擎，`StringBuilder` 单次拼接，复杂度 O(步数)；默认 `src="screenshot/xxx.png"` 相对引用（轻量、目录内即可看图），提供 `embedImages` 选项改为 base64 内嵌（单文件可分享）。
4. **审计走 `DebugAudit` 的 `Test/Mark/Snapshot`**：注意 `DebugAudit.Check` 带 `<Conditional("DEBUG")>`，Release 下会被编译器消除，因此断言统一用非条件化的 `Test(...)`；`Check` 仅用于示例宿主的开发期自检。
5. **UI 线程亲和**：所有控件读写与截图经 `InvokeRequired → Invoke` 封送；每次变更后 `Invalidate()/Update()` 并泵消息，`wait(ms)` 以 25~50ms 分片 `Application.DoEvents()` + `Thread.Sleep`，保证异步回调与重绘完成后截图才有效。
6. **示例宿主独立成项目**：`GalaxyDebugger.vbproj` 是 `OutputType=Library`（且 `StartupObject=Sub Main`），自身无法启动；新建控制台 Exe 项目引用它，既保留类库语义，又满足"console 测试程序用 DebugAudit 出报告"的规则。
7. **错误信息面向 Agent**：控件未找到、类型不支持操作、截图失败等异常消息统一附带"可用控件路径（最多 40 条）+ 期望路径"，让 LLM 在下一轮脚本中直接修正，这是 Agent 闭环迭代的关键。
8. **可选 `.d.ts` 提示**：文档说明可用 `njs --dts Galaxy.Debugger.dll` 生成 `test` 对象的 TypeScript 声明，作为 LLM 上下文的 API 说明，不新增构建步骤。

### 性能与可靠性

- 脚本在单线程串行执行（LiteJs 的 `JsRuntime.Io` 为模块级静态、引擎无锁），一次会话一个 `Interpreter`，不重复解析/加载。
- 截图开销 = 位图分配 O(宽×高)，仅由脚本显式 `shot()`/`screenshot()` 触发，步内不自动截图，避免循环中爆量。
- HTML/JSON 在会话结束时一次性写盘（`UTF-8`），失败不阻断脚本；写盘异常降级为日志事件。
- 防重入：`TestSession.IsRunning` + 调试器按钮禁用，避免 `Application.DoEvents` 嵌套消息循环导致重复执行。
- 已知限制（写入文档）：无事件循环/`setTimeout`；脚本死循环无法中断（仅 `wait` 内可检测可选超时）；隐藏或最小化的窗体 `DrawToBitmap` 为空白，示例宿主先 `Show()`。

## 实现注记

- `Galaxy.Debugger.UserControl` 与 `System.Windows.Forms.UserControl` 同名：新代码统一写 `Global.System.Windows.Forms.Control` 或以别名 `Imports WfControl = System.Windows.Forms.Control`，避免遮蔽歧义。
- LiteJs 注入 lambda 的坑：必须先把 lambda 赋给 `Func(Of Object(), Object)` 类型变量再 `DefineGlobal`，否则 VB 生成合成委托类型，LiteJs 的 `TypeOf ... Is Func(Of Object(), Object)` 判定失败（参考 `Physics\WorldPlayer\Scripting\ScriptHost.vb`）。
- 复用既有宿主范式：`ScriptHost.Load(source)` 的异常分类方式、`engine.SourceFile = scriptPath` 让 JS 栈帧指向真实脚本、`ProcessModule.SetContext` 用于脚本目录解析。
- 不修改 `GalaxyDebugger.vbproj` 的 `OutputType`/`StartupObject`；仅新增 `EmbeddedResource`（示例 `.js`）。
- 新项目需在同一提交中加入 `Galaxy-UI.sln`，保持解决方案可整体构建。

## 目录结构

```
g:\galaxy\src\
├── Galaxy-UI.sln                              # [MODIFY] 加入 GalaxyDebugger.Demo 项目条目
├── GalaxyDebugger\
│   ├── GalaxyDebugger.vbproj                  # [MODIFY] 新增 Samples\demo.js 的 EmbeddedResource 登记
│   ├── Elements\
│   │   ├── UserControl.vb                     # [MODIFY] 控件操作层：修复/扩展查找、UI 线程封送与重绘泵、
│   │   │                                      #   Click 支持 Button/CheckBox/RadioButton/LinkLabel、
│   │   │                                      #   SetText 支持 TextBox/RichTextBox/ComboBox/NumericUpDown、
│   │   │                                      #   SelectIndex 支持 ComboBox/ListBox/TabControl、新增 SetChecked/GetText/Exists/
│   │   │                                      #   Focus/WaitFor/SaveCapture(返回 PNG 路径)/CaptureForm，保留 Capture() As Image
│   │   └── ControlLocator.vb                  # [NEW] 名称路径解析（首段可选匹配根名、逐级下钻、越界保护）、
│   │                                          #   全树按名/通配搜索 FindAll、PathOf(control)、AvailablePaths(limit) 供错误提示
│   ├── Scripting\
│   │   ├── TestApi.vb                         # [NEW] 测试门面 DSL：click/rightClick/type/clear/select/selectText/check/uncheck/
│   │   │                                      #   focus/exists/text/visible/wait/waitFor/expect/expectText/expectVisible/
│   │   │                                      #   step/log/screenshot；所有动作与断言同步写入 TestReport + DebugAudit
│   │   ├── TestScriptHost.vb                  # [NEW] LiteJs 宿主：Parse→Interpreter→注入全局(test/ui/assert/step/log/shot)→Run，
│   │   │                                      #   分类捕获 ParseException/JsRuntimeException/宿主异常并落为失败项；
│   │   │                                      #   提供 RunSource/RunFile 与语法高亮无关的最小职责
│   │   └── ScriptLogIO.vb                     # [NEW] ScriptIO 子类：WriteLine/WriteMessage 转发到 LogWritten 事件 + 收集日志行
│   ├── Reporting\
│   │   ├── TestReport.vb                      # [NEW] 步骤/断言/截图记录模型（Index/Title/Kind/Message/Succeeded/Timestamp/
│   │   │                                      #   DurationMs/Screenshot）+ 汇总统计（总数/通过/失败/耗时）+ 会话元信息
│   │   └── HtmlReportWriter.vb                # [NEW] 渲染自包含 HTML：汇总卡片、步骤卡片、状态徽章、截图 img（相对路径或 base64），
│   │                                          #   HTML 转义、深色主题内联样式、Write(report, path, embedImages)
│   ├── TestSession.vb                         # [NEW] 会话总装：New(form, outputDir) / Api / ScriptHost / Report；
│   │                                          #   RunScript(source, name)/RunFile(path) 后自动 Flush；截图编号与目录约定；
│   │                                          #   事件 LogWritten/Captured/Finished；IsRunning 防重入
│   ├── FormDebugger.vb                        # [MODIFY] 调试器窗体（代码构建 UI）：顶部工具栏（脚本路径/运行/打开报告/截图目录）、
│   │                                          #   左脚本编辑器(RichTextBox 等宽)+下方日志、右截图预览(PictureBox)+截图列表、
│   │                                          #   底部状态栏；启动时以 Show() 打开 DemoForm 作为被测目标
│   ├── Samples\
│   │   ├── DemoForm.vb                        # [NEW] 示例被测窗体：代码构建 Panel/Button/TextBox/ComboBox/CheckBox/ListBox/TabControl，
│   │   │                                      #   按钮点击写入 Label/TextBox 结果，用于断言
│   │   ├── SampleScripts.vb                   # [NEW] 读取嵌入资源中的示例脚本文本（反射 Assembly.GetManifestResourceStream）
│   │   └── demo.js                            # [NEW] 示例脚本：step→click→type→select→check→expect/assert→shot，
│   │                                          #   演示查找、交互、等待与截图（作为 LLM few-shot 范本）
│   └── README.md                              # [NEW] JS DSL API 表、报告结构、三种运行方式、Known limitations、.d.ts 生成提示
└── GalaxyDebugger.Demo\
    ├── GalaxyDebugger.Demo.vbproj             # [NEW] OutputType=Exe、net10.0-windows、UseWindowsForms=true、
    │                                          #   ProjectReference → ..\GalaxyDebugger\GalaxyDebugger.vbproj
    └── Program.vb                             # [NEW] 控制台宿主：EnableVisualStyles → DemoForm.Show() → DoEvents →
                                               #   TestSession 运行参数脚本或内置 demo.js → 输出摘要与截图路径 →
                                               #   DebugAudit.Mark/Test/Snapshot + SaveReport → 以失败数作为退出码 → 关闭窗体
```

## 关键接口（脚本可见面）

```
Public Class TestApi
    Sub click(name As String)
    Sub rightClick(name As String)
    Sub type(text As String, Optional name As String = Nothing)
    Sub clear(Optional name As String = Nothing)
    Sub select(name As String, index As Integer)
    Sub selectText(name As String, text As String)
    Sub check(name As String, Optional checked As Boolean = True)
    Function exists(name As String) As Boolean
    Function text(name As String) As String
    Function visible(name As String) As Boolean
    Sub wait(milliseconds As Integer)
    Function waitFor(name As String, Optional timeoutMs As Integer = 3000) As Boolean
    Function expect(condition As Boolean, Optional message As String = Nothing) As Boolean
    Function expectText(name As String, expected As String) As Boolean
    Sub step(title As String)
    Sub log(message As String)
    Function screenshot(Optional name As String = Nothing, Optional fileName As String = Nothing) As String
End Class

Public Class TestSession
    Sub New(target As Form, outputDirectory As String)
    ReadOnly Property Api As TestApi
    ReadOnly Property Report As TestReport
    Event LogWritten As Action(Of String, String)      ' level, text
    Event Captured As Action(Of String)                ' png path
    Function RunScript(source As String, Optional scriptName As String = "inline.js") As Boolean
    Function RunFile(path As String) As Boolean
    Sub Flush()                                        ' report.html + report.json
End Class
```

## 设计风格

调试器窗体采用"现代开发者控制台"风格：深色分层界面、等宽代码字体、高对比状态色，接近 VS Code / DevTools 的观感，让脚本、日志与截图三者在同一视野内且一眼可读。

- **整体布局**：顶部工具栏（脚本选择、运行、打开报告、截图目录）；主体左右 `SplitContainer`（左：脚本编辑器 + 只读日志；右：截图预览 + 截图缩略列表）；底部状态栏显示"通过/失败/耗时"。
- **交互**：运行按钮带 hover/按下反馈与忙碌态（禁用 + 文字变为"运行中…"）；日志自动滚动到底部并按级别着色；点击缩略图切换预览，图片以 Zoom 自适应；双击截图用系统默认程序打开。
- **视觉细节**：深色面板 + 细边框分区、圆角按钮、状态徽章（通过=绿色圆点、失败=红色圆点）、编辑器行号栏与当前行高亮、空态提示（"尚未运行脚本"）。

## Agent Extensions

### Skill

- **scibasic-cli-framework**
- Purpose: 在实现 `GalaxyDebugger.Demo` 控制台宿主时，遵循 sciBASIC# / GCModeller 生态的 CLI 约定（入口模块、参数读取、帮助与退出码），避免自造参数解析风格。
- Expected outcome: 控制台宿主具备规范的 `Program.vb` 入口、参数/脚本路径处理、摘要与退出码输出，并与 `DebugAudit` 报告一致。
- **lsp-code-analysis**
- Purpose: 修改 `UserControl.FindElement`/`Capture` 等既有 API 前后，用语义分析确认全解决方案内的引用点与类型遮蔽（`Galaxy.Debugger.UserControl` vs `System.Windows.Forms.UserControl`）影响面。
- Expected outcome: 得到准确的引用清单与安全的重构边界，保证既有签名兼容、不产生意外编译错误。