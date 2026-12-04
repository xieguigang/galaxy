Imports System.Diagnostics
Imports Galaxy.Debugger.Elements
Imports Microsoft.VisualBasic.ApplicationServices.VM.JavaScript.Runtime

Namespace Scripting

    ''' <summary>
    ''' 面向测试脚本（以及 LLM Agent）的测试门面 DSL。
    ''' <para>
    ''' 脚本里通过全局对象 <c>test</c> 使用它，例如：
    ''' <code>
    ''' test.step('提交订单');
    ''' test.type('张三', 'txtName');
    ''' test.select('cboType', 1);
    ''' test.click('btnSubmit');
    ''' test.expectText('lblResult', '提交成功');
    ''' test.shot('lblResult');
    ''' </code>
    ''' </para>
    ''' <para>
    ''' 设计要点：
    ''' <list type="bullet">
    ''' <item>方法名通过 <see cref="JsNameAttribute"/> 暴露为 camelCase，脚本侧写法稳定；</item>
    ''' <item>所有交互都委托给底层 <see cref="UserControl"/>，本类型不直接碰控件属性；</item>
    ''' <item>每个动作 / 断言都会写入 <see cref="Reporting.TestReport"/> 与 <c>DebugAudit</c>，
    ''' 因此脚本失败时报告里能精确定位到是哪一步出问题；</item>
    ''' <item><c>expect*</c> 系列返回布尔值、不中断脚本；<c>require</c>/<c>assert</c> 失败即中断。</item>
    ''' </list>
    ''' </para>
    ''' </summary>
    Public Class TestApi

        Private ReadOnly session As TestSession

        Friend Sub New(session As TestSession)
            Me.session = session
        End Sub

        ''' <summary>被测窗体的底层操作对象（高级用法：直接调用 <c>UserControl</c> 的方法）。</summary>
        Public ReadOnly Property target As UserControl
            Get
                Return session.Target
            End Get
        End Property

        ''' <summary>本次测试的输出目录（报告与截图的落盘位置）。</summary>
        <JsName("outputDir")>
        Public Function GetOutputDirectory() As String
            Return session.OutputDirectory
        End Function

        ' ======================================================================
        '  交互
        ' ======================================================================

        ''' <summary>点击控件（Button / CheckBox / RadioButton / LinkLabel 以及任意可点击控件）。</summary>
        <JsName("click")>
        Public Sub Click(name As String)
            Call TimedAction($"click('{name}')",
                             Sub() session.Target.Click(name))
        End Sub

        ''' <summary>双击控件。</summary>
        <JsName("doubleClick")>
        Public Sub DoubleClick(name As String)
            Call TimedAction($"doubleClick('{name}')",
                             Sub() session.Target.DoubleClick(name))
        End Sub

        ''' <summary>右键点击控件（常用于打开右键菜单）。</summary>
        <JsName("rightClick")>
        Public Sub RightClick(name As String)
            Call TimedAction($"rightClick('{name}')",
                             Sub() session.Target.RightClick(name))
        End Sub

        ''' <summary>向输入框写入文本（<c>test.type(text, name)</c>）。</summary>
        <JsName("type")>
        Public Sub TypeText(text As String, Optional name As String = Nothing)
            Call TimedAction($"type('{Shorten(text)}', '{If(name, "<root>")}')",
                             Sub() session.Target.SetText(text, name))
        End Sub

        ''' <summary>设置控件文本（与 <c>type</c> 等价，语义更明确）。</summary>
        <JsName("setText")>
        Public Sub SetText(text As String, Optional name As String = Nothing)
            Call TimedAction($"setText('{Shorten(text)}', '{If(name, "<root>")}')",
                             Sub() session.Target.SetText(text, name))
        End Sub

        ''' <summary>清空输入框。</summary>
        <JsName("clear")>
        Public Sub Clear(Optional name As String = Nothing)
            Call TimedAction($"clear('{If(name, "<root>")}')",
                             Sub() session.Target.Clear(name))
        End Sub

        ''' <summary>按索引选择下拉框 / 列表 / 选项卡。</summary>
        <JsName("select")>
        Public Sub SelectIndex(name As String, index As Integer)
            Call TimedAction($"select('{name}', {index})",
                             Sub() session.Target.SelectIndex(index, name))
        End Sub

        ''' <summary>按文本选择下拉框 / 列表 / 选项卡。</summary>
        <JsName("selectText")>
        Public Sub SelectByText(name As String, text As String)
            Call TimedAction($"selectText('{name}', '{Shorten(text)}')",
                             Sub() session.Target.SelectText(text, name))
        End Sub

        ''' <summary>设置勾选状态（默认勾选）。</summary>
        <JsName("check")>
        Public Sub Check(name As String, Optional isChecked As Boolean = True)
            Call TimedAction($"check('{name}', {isChecked.ToString().ToLowerInvariant()})",
                             Sub() session.Target.SetChecked(name, isChecked))
        End Sub

        ''' <summary>取消勾选。</summary>
        <JsName("uncheck")>
        Public Sub Uncheck(name As String)
            Call TimedAction($"uncheck('{name}')",
                             Sub() session.Target.SetChecked(name, False))
        End Sub

        ''' <summary>让控件获得焦点。</summary>
        <JsName("focus")>
        Public Sub Focus(name As String)
            Call TimedAction($"focus('{name}')",
                             Sub() session.Target.Focus(name))
        End Sub

        ''' <summary>等待若干毫秒（期间持续泵消息，等待异步回调与重绘）。</summary>
        <JsName("wait")>
        Public Sub Wait(milliseconds As Integer)
            Call TimedAction($"wait({milliseconds})",
                             Sub() session.Target.Wait(milliseconds))
        End Sub

        ''' <summary>
        ''' 等待控件出现，超时返回 <c>False</c>（不中断脚本，便于脚本自行处理）。
        ''' </summary>
        <JsName("waitFor")>
        Public Function WaitFor(name As String, Optional timeoutMs As Integer = 3000) As Boolean
            Dim found = Timed(Of Boolean)($"waitFor('{name}', {timeoutMs})",
                                          Function() As Boolean
                                              Return session.Target.WaitFor(name, timeoutMs)
                                          End Function)

            Return found
        End Function

        ''' <summary>设置每次操作之后自动等待的毫秒数（0 表示关闭）。</summary>
        <JsName("setAutoWait")>
        Public Sub SetAutoWait(milliseconds As Integer)
            session.AutoWaitMs = Math.Max(0, milliseconds)
            Call session.RecordAction($"setAutoWait({session.AutoWaitMs})", True)
        End Sub

        ' ======================================================================
        '  查询
        ' ======================================================================

        ''' <summary>控件是否存在（不抛异常）。</summary>
        <JsName("exists")>
        Public Function Exists(name As String) As Boolean
            Return session.Target.Exists(name)
        End Function

        ''' <summary>读取控件文本。</summary>
        <JsName("text")>
        Public Function GetText(name As String) As String
            Return session.Target.GetText(name)
        End Function

        ''' <summary>读取控件当前是否可见。</summary>
        <JsName("visible")>
        Public Function IsVisible(name As String) As Boolean
            Return session.Target.Visible(name)
        End Function

        ''' <summary>读取控件当前是否可用。</summary>
        <JsName("enabled")>
        Public Function IsEnabled(name As String) As Boolean
            Return session.Target.Enabled(name)
        End Function

        ''' <summary>读取勾选状态。</summary>
        <JsName("checked")>
        Public Function GetChecked(name As String) As Boolean
            Return session.Target.GetChecked(name)
        End Function

        ''' <summary>
        ''' 列出当前窗体上可用的控件路径（含类型），用于脚本自省与错误修正。
        ''' </summary>
        <JsName("elements")>
        Public Function GetElements() As String()
            Return session.Target.Describe()
        End Function

        ' ======================================================================
        '  断言
        ' ======================================================================

        ''' <summary>
        ''' 断言一个条件成立；失败只记录、不中断脚本，返回条件结果。
        ''' </summary>
        <JsName("expect")>
        Public Function Expect(condition As Boolean, Optional message As String = Nothing) As Boolean
            Dim title = If(String.IsNullOrEmpty(message), "expect(condition)", message)
            Dim detail = If(condition, Nothing, "条件不成立")

            Call session.RecordAssertion(title, condition, detail)

            Return condition
        End Function

        ''' <summary>断言控件文本等于期望值（精确匹配）。</summary>
        <JsName("expectText")>
        Public Function ExpectText(name As String, expected As String) As Boolean
            Dim actual As String

            Try
                actual = session.Target.GetText(name)
            Catch ex As Exception
                Call session.RecordAssertion($"text('{name}') == '{Shorten(expected)}'", False, ex.Message)
                Return False
            End Try

            Dim ok = String.Equals(actual, expected, StringComparison.Ordinal)
            Dim detail = If(ok, Nothing, $"实际值：'{actual}'，期望值：'{expected}'")

            Call session.RecordAssertion($"text('{name}') == '{Shorten(expected)}'", ok, detail)

            Return ok
        End Function

        ''' <summary>断言控件可见性。</summary>
        <JsName("expectVisible")>
        Public Function ExpectVisible(name As String, Optional expected As Boolean = True) As Boolean
            Dim actual As Boolean

            Try
                actual = session.Target.Visible(name)
            Catch ex As Exception
                Call session.RecordAssertion($"visible('{name}') == {expected}", False, ex.Message)
                Return False
            End Try

            Dim ok = actual = expected
            Dim detail = If(ok, Nothing, $"实际值为 {actual}，期望值为 {expected}")

            Call session.RecordAssertion($"visible('{name}') == {expected}", ok, detail)

            Return ok
        End Function

        ''' <summary>断言控件可用性。</summary>
        <JsName("expectEnabled")>
        Public Function ExpectEnabled(name As String, Optional expected As Boolean = True) As Boolean
            Dim actual = session.Target.Enabled(name)
            Dim ok = actual = expected

            Call session.RecordAssertion($"enabled('{name}') == {expected}", ok,
                                         If(ok, Nothing, $"实际值为 {actual}，期望值为 {expected}"))

            Return ok
        End Function

        ''' <summary>
        ''' 强制要求条件成立：失败时记录断言并立即中断脚本（fail-fast）。
        ''' </summary>
        <JsName("require")>
        Public Function Require(condition As Boolean, Optional message As String = Nothing) As Boolean
            If condition Then
                Call session.RecordAssertion(If(String.IsNullOrEmpty(message), "require(condition)", message), True)
                Return True
            End If

            Dim reason = If(String.IsNullOrEmpty(message), "断言失败：条件不成立", message)

            Call session.RecordAssertion(reason, False, reason)
            Throw New AssertionException(reason)
        End Function

        ''' <summary>断言失败并立即中断脚本（用于“走到这里就是错误”的场景）。</summary>
        <JsName("fail")>
        Public Sub Fail(Optional message As String = Nothing)
            Dim reason = If(String.IsNullOrEmpty(message), "脚本主动调用 fail()", message)

            Call session.RecordAssertion(reason, False, reason)
            Throw New AssertionException(reason)
        End Sub

        ' ======================================================================
        '  记录与截图
        ' ======================================================================

        ''' <summary>标记一个新步骤的开始，让报告按业务步骤分组。</summary>
        <JsName("step")>
        Public Sub MarkStep(title As String)
            Call session.RecordStep(title)
        End Sub

        ''' <summary>输出一条日志（同时进入报告与控制台）。</summary>
        <JsName("log")>
        Public Sub Log(message As String)
            Call session.WriteLog("log", message)
        End Sub

        ''' <summary>
        ''' 截图：控件名称为空时截取整个窗体；<paramref name="fileName"/> 为空时自动编号命名。
        ''' 返回 PNG 文件的绝对路径。
        ''' </summary>
        <JsName("screenshot")>
        Public Function Screenshot(Optional name As String = Nothing, Optional fileName As String = Nothing) As String
            Try
                ' 成功截图由 TestSession 直接写入报告（SHOT 记录），这里只负责失败路径
                Return session.CaptureScreenshot(name, fileName)
            Catch ex As Exception
                Call session.RecordAction($"screenshot('{If(name, "<root>")}')", False, ex.Message)
                Throw
            End Try
        End Function

        ''' <summary>截图简写，总是自动编号命名。</summary>
        <JsName("shot")>
        Public Function Shot(Optional name As String = Nothing) As String
            Return Screenshot(name, Nothing)
        End Function

        ' ======================================================================
        '  内部实现
        ' ======================================================================

        ''' <summary>执行一次界面操作并计时；成功/失败都会写入报告。</summary>
        Private Sub TimedAction(title As String, work As Action)
            Call Timed(Of Boolean)(title,
                                   Function() As Boolean
                                       work()
                                       Return True
                                   End Function)
        End Sub

        Private Function Timed(Of T)(title As String, work As Func(Of T)) As T
            Dim sw = Stopwatch.StartNew()

            Try
                Dim result = work()

                sw.Stop()
                Call session.RecordAction(title, True, Nothing, sw.Elapsed.TotalMilliseconds)
                Call session.ApplyAutoWait()

                Return result
            Catch ex As Exception
                sw.Stop()
                Call session.RecordAction(title, False, ex.Message, sw.Elapsed.TotalMilliseconds)
                Throw
            End Try
        End Function

        ''' <summary>报告里的参数展示截断，避免超长文本撑爆报告。</summary>
        Private Shared Function Shorten(text As String, Optional maxLength As Integer = 40) As String
            If String.IsNullOrEmpty(text) Then
                Return ""
            ElseIf text.Length <= maxLength Then
                Return text
            Else
                Return text.Substring(0, maxLength) & "..."
            End If
        End Function

    End Class

End Namespace
