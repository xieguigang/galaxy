Imports System.IO
Imports Galaxy.Debugger.Elements
Imports Galaxy.Debugger.Reporting
Imports Galaxy.Debugger.Scripting
Imports Microsoft.VisualBasic.ApplicationServices.Debugging

''' <summary>
''' 测试会话：把一个被测窗体 + 一个输出目录 + LiteJs 脚本引擎 + 测试报告组装在一起，
''' 是宿主（调试器窗体 / 控制台测试程序 / 其他 WinForms 应用）唯一需要使用的入口。
''' <para>
''' 典型用法：
''' <code>
''' Using session As New TestSession(myForm, ".\output")
'''     Dim passed = session.RunScript(File.ReadAllText("smoke.js"), "smoke.js")
''' End Using
''' ' 输出目录内会生成 report.html / report.json 与 screenshot\*.png
''' </code>
''' </para>
''' </summary>
Public Class TestSession

    ''' <summary>被测窗体（底层控件操作层）。</summary>
    Public ReadOnly Property Target As UserControl
    ''' <summary>暴露给脚本的测试门面。</summary>
    Public ReadOnly Property Api As TestApi
    ''' <summary>LiteJs 脚本宿主。</summary>
    Public ReadOnly Property ScriptHost As TestScriptHost
    ''' <summary>本次会话的测试报告。</summary>
    Public ReadOnly Property Report As TestReport

    ''' <summary>报告与截图的输出目录（绝对路径）。</summary>
    Public ReadOnly Property OutputDirectory As String
    ''' <summary>截图目录（<c>&lt;output&gt;\screenshot</c>）。</summary>
    Public ReadOnly Property ScreenshotDirectory As String
    ''' <summary>HTML 报告路径（<c>&lt;output&gt;\report.html</c>）。</summary>
    Public ReadOnly Property ReportPath As String
    ''' <summary>DebugAudit JSON 报告路径（<c>&lt;output&gt;\report.json</c>）。</summary>
    Public ReadOnly Property JsonReportPath As String

    ''' <summary>产生一条日志（level, text）。</summary>
    Public Event LogWritten As Action(Of String, String)
    ''' <summary>产生一张截图（png 绝对路径）。</summary>
    Public Event Captured As Action(Of String)
    ''' <summary>一次脚本执行结束（报告已写好）。</summary>
    Public Event Finished As Action(Of TestReport)

    ''' <summary>HTML 报告是否把截图内嵌为 base64（便于单文件分享给 LLM）。</summary>
    Public Property EmbedImages As Boolean = False
    ''' <summary>每次操作之后额外等待的毫秒数，用于等待界面动画/异步回调。</summary>
    Public Property AutoWaitMs As Integer = 0

    Private _screenshotIndex As Integer
    Private _running As Boolean

    ''' <summary>是否有脚本正在执行（防重入）。</summary>
    Public ReadOnly Property IsRunning As Boolean
        Get
            Return _running
        End Get
    End Property

    ''' <summary>已经产生的截图数量。</summary>
    Public ReadOnly Property ScreenshotCount As Integer
        Get
            Return _screenshotIndex
        End Get
    End Property

    Public Sub New(target As Form, Optional outputDirectory As String = Nothing)
        Call Me.New(DirectCast(target, Control), outputDirectory)
    End Sub

    Public Sub New(target As Control, Optional outputDirectory As String = Nothing)
        If target Is Nothing Then
            Throw New ArgumentNullException(NameOf(target))
        End If

        Dim folder = outputDirectory

        If String.IsNullOrEmpty(folder) Then
            folder = Path.Combine(System.Environment.CurrentDirectory,
                                  "galaxy-debugger-report",
                                  "run_" & Date.Now.ToString("yyyyMMdd_HHmmss"))
        End If

        folder = Path.GetFullPath(folder)

        Dim shotFolder = Path.Combine(folder, "screenshot")

        Call Directory.CreateDirectory(folder)
        Call Directory.CreateDirectory(shotFolder)

        Me.Target = New UserControl(target)
        Me.OutputDirectory = folder
        Me.ScreenshotDirectory = shotFolder
        Me.ReportPath = Path.Combine(folder, "report.html")
        Me.JsonReportPath = Path.Combine(folder, "report.json")

        Me.Report = New TestReport With {
            .Title = "WinForms UI Test",
            .TargetName = If(TypeOf target Is Form,
                             $"{DirectCast(target, Form).Name} ({DirectCast(target, Form).Text})",
                             $"{target.Name} ({target.GetType().Name})"),
            .OutputDirectory = folder,
            .ScreenshotDirectory = shotFolder,
            .StartedAt = Date.Now,
            .Environment = $".NET {System.Environment.Version} / {System.Environment.OSVersion}"
        }

        Me.Api = New TestApi(Me)
        Me.ScriptHost = New TestScriptHost(Me)
    End Sub

    ' ======================================================================
    '  执行
    ' ======================================================================

    ''' <summary>
    ''' 执行一段 JS 测试脚本。语法错误、运行时错误与宿主异常都会转成报告中的失败项，
    ''' 不会抛给调用方；返回值表示脚本是否顺利执行完毕。
    ''' </summary>
    Public Function RunScript(source As String, Optional scriptName As String = "inline.js") As Boolean
        If _running Then
            Call WriteLog("warn", "上一个测试脚本仍在执行，本次执行被忽略。")
            Return False
        End If

        _running = True
        _screenshotIndex = 0

        Call DebugAudit.Reset()

        Report.ScriptName = If(String.IsNullOrEmpty(scriptName), "inline.js", scriptName)
        Report.StartedAt = Date.Now
        Report.FinishedAt = Date.MinValue

        Try
            Return ScriptHost.RunScript(source, Report.ScriptName)
        Finally
            Report.FinishedAt = Date.Now
            _running = False

            Call Flush()
            RaiseEvent Finished(Me.Report)
        End Try
    End Function

    ''' <summary>执行一个 JS 脚本文件。</summary>
    Public Function RunFile(path As String) As Boolean
        If String.IsNullOrEmpty(path) OrElse Not File.Exists(path) Then
            Call WriteLog("error", "脚本文件不存在：" & If(path, "<null>"))
            Call Report.Failure("script", "脚本文件不存在：" & If(path, "<null>"))
            Return False
        End If

        Dim source As String

        Try
            source = File.ReadAllText(path)
        Catch ex As Exception
            Call WriteLog("error", "读取脚本文件失败：" & ex.Message)
            Call Report.Failure("script", "读取脚本文件失败：" & ex.Message)
            Return False
        End Try

        ' 让脚本里的 here('x') / import './m.js' 以脚本所在目录为锚点
        Try
            Dim fullPath = System.IO.Path.GetFullPath(path)

            Call Microsoft.VisualBasic.ApplicationServices.VM.JavaScript.Runtime.ProcessModule.SetContext(
                System.Environment.CurrentDirectory,
                System.IO.Path.GetDirectoryName(fullPath),
                fullPath,
                New List(Of Object) From {"galaxy-debugger", fullPath})
        Catch ex As Exception
            ' 上下文设置失败不影响脚本执行
        End Try

        Return RunScript(source, System.IO.Path.GetFileName(path))
    End Function

    ''' <summary>
    ''' 写出 HTML 报告与 DebugAudit JSON 报告。可以在脚本执行过程中反复调用，
    ''' 这样即使脚本死循环 / 卡住，也能拿到“到目前为止”的结果。
    ''' </summary>
    Public Sub Flush()
        Try
            If Report.FinishedAt = Date.MinValue Then
                Report.FinishedAt = Date.Now
            End If

            Call WriteLog("info", $"生成报告：{ReportPath}（{Report.Passed} passed / {Report.Failed} failed）")
            Call HtmlReportWriter.Write(Report, ReportPath, EmbedImages)
            Call DebugAudit.SaveReport(JsonReportPath)
        Catch ex As Exception
            RaiseEvent LogWritten("error", "生成测试报告失败：" & ex.Message)
        End Try
    End Sub

    ' ======================================================================
    '  记录（供 TestApi / TestScriptHost / ScriptLogIO 调用）
    ' ======================================================================

    ''' <summary>写一条日志：转发给宿主 UI，同时记录进报告。</summary>
    Public Sub WriteLog(level As String, text As String)
        Dim message = If(text, "")

        RaiseEvent LogWritten(If(String.IsNullOrEmpty(level), "log", level), message)
        Call Report.Log(level, message)
    End Sub

    ''' <summary>记录一次界面操作。</summary>
    Friend Sub RecordAction(title As String, succeeded As Boolean,
                            Optional message As String = Nothing,
                            Optional durationMs As Double = 0)
        Call Report.Action(title, message, succeeded, durationMs)

        If succeeded Then
            Call DebugAudit.Mark(title)
        Else
            Call DebugAudit.Test(False, title & " -> " & If(message, "failed"))
        End If
    End Sub

    ''' <summary>记录一次断言。</summary>
    Friend Sub RecordAssertion(title As String, succeeded As Boolean, Optional message As String = Nothing)
        Call Report.Assertion(title, succeeded, message)
        Call DebugAudit.Test(succeeded, If(message, title))
    End Sub

    ''' <summary>记录一个分步标记。</summary>
    Friend Sub RecordStep(title As String)
        Call Report.Mark(title)
        Call DebugAudit.Mark(title)
    End Sub

    ''' <summary>记录一条错误。</summary>
    Friend Sub RecordError(title As String, message As String)
        Call Report.Failure(title, message)
        Call DebugAudit.Test(False, title & " -> " & message)
    End Sub

    ''' <summary>
    ''' 截图并落盘：文件名自动编号，自动写入报告与 DebugAudit 快照，并通知宿主预览。
    ''' </summary>
    ''' <param name="name">控件名称路径；为空时截取整个窗体/根控件</param>
    ''' <param name="fileName">
    ''' 可选文件名。相对路径相对于 <see cref="OutputDirectory"/>；为 <c>Nothing</c> 时自动编号命名。
    ''' </param>
    ''' <returns>PNG 文件的绝对路径</returns>
    Friend Function CaptureScreenshot(Optional name As String = Nothing, Optional fileName As String = Nothing) As String
        _screenshotIndex += 1

        Dim file As String

        If String.IsNullOrEmpty(fileName) Then
            file = System.IO.Path.Combine(ScreenshotDirectory,
                                         $"{_screenshotIndex.ToString("000")}_{SafeName(If(name, "form"))}.png")
        ElseIf System.IO.Path.IsPathRooted(fileName) Then
            file = fileName
        Else
            file = System.IO.Path.Combine(ScreenshotDirectory, fileName)
        End If

        Dim imagePath = Target.SaveCapture(name, file)

        Call Report.Shot(imagePath, If(name, "<root>"))
        Call DebugAudit.Capture($"screenshot.{_screenshotIndex}", CObj(imagePath))
        RaiseEvent Captured(imagePath)

        Return imagePath
    End Function

    ''' <summary>每次操作之后的可选等待（由脚本里的 <c>test.setAutoWait(ms)</c> 控制）。</summary>
    Friend Sub ApplyAutoWait()
        If AutoWaitMs > 0 Then
            Target.Wait(AutoWaitMs)
        End If
    End Sub

    Private Shared Function SafeName(text As String) As String
        Dim sb As New System.Text.StringBuilder()

        For Each c As Char In If(text, "")
            If Char.IsLetterOrDigit(c) Then
                Call sb.Append(c)
            ElseIf c = "."c OrElse c = "_"c OrElse c = "-"c Then
                Call sb.Append(c)
            Else
                Call sb.Append("_"c)
            End If
        Next

        Return If(sb.Length = 0, "form", sb.ToString())
    End Function

End Class
