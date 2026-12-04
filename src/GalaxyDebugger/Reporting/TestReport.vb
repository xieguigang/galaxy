Namespace Reporting

    ''' <summary>测试步骤的种类，决定报告里的图标与配色。</summary>
    Public Enum TestStepKind
        ''' <summary>用户脚本里的分步标记（<c>test.step(...)</c>）</summary>
        StepGroup = 0
        ''' <summary>一次界面交互（点击/输入/选择/勾选/等待）</summary>
        Action = 1
        ''' <summary>一次断言</summary>
        Assertion = 2
        ''' <summary>脚本输出（<c>console.log</c> / <c>test.log</c>）</summary>
        Log = 3
        ''' <summary>一次截图</summary>
        Screenshot = 4
        ''' <summary>脚本错误（语法错误、运行时错误、宿主异常）</summary>
        [Error] = 5
    End Enum

    ''' <summary>
    ''' 一条测试记录：动作、断言、日志或截图，附带时间戳、耗时与截图路径。
    ''' </summary>
    Public Class TestStep

        ''' <summary>从 1 开始的序号（由 <see cref="TestReport"/> 分配）</summary>
        Public Property Index As Integer
        ''' <summary>步骤标题（脚本里的描述，或自动生成的“click 'panel1.btnOk'”）</summary>
        Public Property Title As String
        Public Property Kind As TestStepKind
        ''' <summary>附加信息：断言的实际值/期望值、错误堆栈、日志正文等</summary>
        Public Property Message As String
        Public Property Succeeded As Boolean
        Public Property Timestamp As Date
        ''' <summary>该步骤的耗时（毫秒）</summary>
        Public Property DurationMs As Double
        ''' <summary>该步骤关联的截图文件（绝对路径），没有截图时为 <c>Nothing</c></summary>
        Public Property Screenshot As String

        ''' <summary>报告里展示的种类名称。</summary>
        Public ReadOnly Property KindName As String
            Get
                Select Case Kind
                    Case TestStepKind.StepGroup : Return "STEP"
                    Case TestStepKind.Action : Return "ACTION"
                    Case TestStepKind.Assertion : Return "ASSERT"
                    Case TestStepKind.Log : Return "LOG"
                    Case TestStepKind.Screenshot : Return "SHOT"
                    Case Else : Return "ERROR"
                End Select
            End Get
        End Property

        ''' <summary>耗时文本（毫秒，保留一位小数）。</summary>
        Public ReadOnly Property DurationText As String
            Get
                Return DurationMs.ToString("0.0", Globalization.CultureInfo.InvariantCulture) & " ms"
            End Get
        End Property

        Public Overrides Function ToString() As String
            Dim status = If(Succeeded, "ok", "failed")

            Return $"[{KindName}] {Title} ({status}, {DurationText})"
        End Function

    End Class

    ''' <summary>
    ''' 一次测试会话的完整记录：元信息 + 步骤时间线 + 汇总统计。
    ''' <para>
    ''' 该对象只负责“记录”，渲染交给 <see cref="HtmlReportWriter"/>，
    ''' 写盘的失败不会影响脚本本身继续执行。
    ''' </para>
    ''' </summary>
    Public Class TestReport

        Public Property Title As String = "WinForms UI Test"
        Public Property ScriptName As String = "inline.js"
        Public Property TargetName As String = "<unknown>"
        Public Property OutputDirectory As String = ""
        Public Property ScreenshotDirectory As String = ""
        Public Property StartedAt As Date = Date.Now
        Public Property FinishedAt As Date
        ''' <summary>宿主环境说明（.NET 版本 / OS），写入报告头部。</summary>
        Public Property Environment As String = ""

        Public ReadOnly Property Steps As New List(Of TestStep)
        ''' <summary>本次会话产生的全部截图（绝对路径，按产生顺序）。</summary>
        Public ReadOnly Property Screenshots As New List(Of String)

        ' ---------------- 统计 ----------------

        Public ReadOnly Property Total As Integer
            Get
                Return Steps.Count
            End Get
        End Property

        Public ReadOnly Property Passed As Integer
            Get
                Return Steps.FindAll(Function(s) s.Succeeded).Count
            End Get
        End Property

        Public ReadOnly Property Failed As Integer
            Get
                Return Total - Passed
            End Get
        End Property

        Public ReadOnly Property AssertionCount As Integer
            Get
                Return Steps.FindAll(Function(s) s.Kind = TestStepKind.Assertion).Count
            End Get
        End Property

        Public ReadOnly Property AssertionFailures As Integer
            Get
                Return Steps.FindAll(Function(s) s.Kind = TestStepKind.Assertion AndAlso Not s.Succeeded).Count
            End Get
        End Property

        ''' <summary>从会话开始到结束（未结束时到当前）的耗时。</summary>
        Public ReadOnly Property Duration As TimeSpan
            Get
                Dim [end] = If(FinishedAt = Date.MinValue, Date.Now, FinishedAt)

                Return [end] - StartedAt
            End Get
        End Property

        Public ReadOnly Property DurationText As String
            Get
                Return Duration.TotalSeconds.ToString("0.00", Globalization.CultureInfo.InvariantCulture) & " s"
            End Get
        End Property

        ''' <summary>整体是否通过：没有任何失败步骤。</summary>
        Public ReadOnly Property Succeeded As Boolean
            Get
                Return Failed = 0
            End Get
        End Property

        ' ---------------- 记录 ----------------

        ''' <summary>追加一条记录，自动分配序号与时间戳。</summary>
        Public Function Add(kind As TestStepKind, title As String,
                            Optional message As String = Nothing,
                            Optional succeeded As Boolean = True,
                            Optional durationMs As Double = 0,
                            Optional screenshot As String = Nothing) As TestStep

            Dim item As New TestStep With {
                .Index = Steps.Count + 1,
                .Kind = kind,
                .Title = title,
                .Message = message,
                .Succeeded = succeeded,
                .Timestamp = Date.Now,
                .DurationMs = durationMs,
                .Screenshot = screenshot
            }

            Call Steps.Add(item)

            If Not String.IsNullOrEmpty(screenshot) AndAlso Not Screenshots.Contains(screenshot) Then
                Call Screenshots.Add(screenshot)
            End If

            Return item
        End Function

        ''' <summary>记录一个分步标题。</summary>
        Public Function Mark(title As String) As TestStep
            Return Add(TestStepKind.StepGroup, title)
        End Function

        ''' <summary>记录一次操作（成功/失败由调用方决定）。</summary>
        Public Function Action(title As String, Optional message As String = Nothing,
                               Optional succeeded As Boolean = True,
                               Optional durationMs As Double = 0,
                               Optional screenshot As String = Nothing) As TestStep
            Return Add(TestStepKind.Action, title, message, succeeded, durationMs, screenshot)
        End Function

        ''' <summary>记录一次断言。</summary>
        Public Function Assertion(title As String, succeeded As Boolean, Optional message As String = Nothing) As TestStep
            Return Add(TestStepKind.Assertion, title, message, succeeded)
        End Function

        ''' <summary>记录一条日志（<paramref name="level"/> 为 error/warn 时标记为失败）。</summary>
        Public Function Log(level As String, message As String) As TestStep
            Dim failed = String.Equals(level, "error", StringComparison.OrdinalIgnoreCase)

            Return Add(TestStepKind.Log, If(failed, "console.error", "console.log"),
                       message, succeeded:=Not failed)
        End Function

        ''' <summary>记录一次错误（脚本异常 / 语法错误 / 宿主异常）。</summary>
        Public Function Failure(title As String, message As String) As TestStep
            Return Add(TestStepKind.[Error], title, message, succeeded:=False)
        End Function

        ''' <summary>记录一次截图。</summary>
        Public Function Shot(screenshot As String, Optional message As String = Nothing) As TestStep
            Return Add(TestStepKind.Screenshot, "screenshot", message, True, 0, screenshot)
        End Function

        ''' <summary>
        ''' 第一条（也是最重要的一条）失败记录，用于控制台摘要；全部通过时返回 <c>Nothing</c>。
        ''' </summary>
        Public ReadOnly Property FirstFailure As TestStep
            Get
                Return Steps.Find(Function(s) Not s.Succeeded)
            End Get
        End Property

        ''' <summary>把步骤时间线渲染为纯文本（控制台宿主使用）。</summary>
        Public Function ToText(Optional includeMessages As Boolean = True) As String
            Dim sb As New System.Text.StringBuilder()

            For Each item As TestStep In Steps
                Dim mark = If(item.Succeeded, "  ok  ", " FAIL ")

                Call sb.AppendLine($"[{mark}] {CStr(item.Index).PadLeft(3)} {item.KindName,-7} {item.Title}")

                If includeMessages AndAlso Not String.IsNullOrEmpty(item.Message) Then
                    For Each line As String In item.Message.Replace(vbCrLf, vbLf).Split(ChrW(10))
                        Call sb.AppendLine("            " & line)
                    Next
                End If

                If Not String.IsNullOrEmpty(item.Screenshot) Then
                    Call sb.AppendLine("            screenshot: " & item.Screenshot)
                End If
            Next

            Return sb.ToString().TrimEnd()
        End Function

        Public Overrides Function ToString() As String
            Return $"{Title} ({ScriptName}): {Total} step(s), {Passed} passed, {Failed} failed, {DurationText}"
        End Function

    End Class

End Namespace
