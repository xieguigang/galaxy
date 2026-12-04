Imports System.ComponentModel
Imports System.IO
Imports Galaxy.Debugger
Imports Galaxy.Debugger.Reporting
Imports Galaxy.Debugger.Samples
Imports Microsoft.VisualBasic.ApplicationServices.Debugging
Imports Microsoft.VisualBasic.CommandLine
Imports Microsoft.VisualBasic.CommandLine.InteropService.SharedORM
Imports Microsoft.VisualBasic.CommandLine.Reflection

''' <summary>
''' 控制台测试宿主：打开示例被测窗体 <see cref="DemoForm"/>，执行 JS 测试脚本，
''' 生成 HTML + DebugAudit JSON 报告，并以“失败数”决定进程退出码。
''' <para>
''' 三种用法：
''' <code>
''' galaxy-debugger-demo                     ' 直接跑内置 demo.js
''' galaxy-debugger-demo path\to\script.js   ' 跑指定脚本
''' galaxy-debugger-demo /run /script x.js /out .\out
''' galaxy-debugger-demo /ui                 ' 打开可视化调试器窗体
''' </code>
''' </para>
''' </summary>
<CLI>
Public Module Program

    Public Function Main(argv As String()) As Integer
        Dim cli = App.CommandLine
        Dim first = cli.Name

        ' 第一个参数直接是脚本文件时按“脚本宿主”模式执行。
        ' 注意：这里刻意不走框架的 executeFile 钩子，因为该钩子会在新线程上运行，
        ' 而 WinForms 窗体必须运行在创建它的线程上并保持消息泵，否则截图会是空白。
        If Not String.IsNullOrEmpty(first) AndAlso
           first.EndsWith(".js", StringComparison.OrdinalIgnoreCase) Then

            If Not File.Exists(first) Then
                Call Console.Error.WriteLine($"脚本文件不存在: {first}")

                Return 2
            End If

            Return RunScript(first, cli("/out"))
        End If

        Return GetType(Program).RunCLI(args:=cli, executeEmpty:=AddressOf RunDemo)
    End Function

    ''' <summary>运行一个 JS 测试脚本（省略脚本时执行内置示例）。</summary>
    ''' <param name="script">JS 脚本路径；省略时使用内置 demo.js。</param>
    ''' <param name="out">输出目录（报告 + 截图）；省略时自动生成带时间戳的目录。</param>
    <ExportAPI("/run")>
    <Usage("/run [/script <file.js>] [/out <directory>]")>
    <Argument("/script", True, CLITypes.File, Description:="JS 测试脚本路径，省略时使用内置示例脚本。")>
    <Argument("/out", True, CLITypes.File, Description:="报告与截图的输出目录，省略时在程序目录下创建带时间戳的子目录。")>
    <Description("在示例被测窗体上执行一段 JS 自动化测试脚本，并生成 HTML / JSON 报告。")>
    Public Function Run(args As CommandLine) As Integer
        Dim scriptPath = args("/script")
        Dim outputDir = args("/out")

        If Not String.IsNullOrEmpty(scriptPath) AndAlso Not File.Exists(scriptPath) Then
            Call Console.Error.WriteLine($"脚本文件不存在: {scriptPath}")

            Return 2
        End If

        Return RunScript(If(String.IsNullOrEmpty(scriptPath), Nothing, scriptPath), outputDir)
    End Function

    ''' <summary>无参数启动时：直接跑内置示例脚本。</summary>
    Public Function RunDemo() As Integer
        Return RunScript(Nothing, Nothing)
    End Function

    ''' <summary>打开可视化调试器窗体（脚本编辑器 + 日志 + 截图预览）。</summary>
    <ExportAPI("/ui")>
    <Usage("/ui")>
    <Description("打开 WinForms 可视化调试器窗体，用于交互式地编写与运行测试脚本。")>
    Public Function LaunchUi() As Integer
        Return FormDebugger.Launch()
    End Function

    ' ======================================================================
    '  执行
    ' ======================================================================

    Private Function RunScript(scriptPath As String, outputDir As String) As Integer
        Call Application.EnableVisualStyles()
        Call Application.SetCompatibleTextRenderingDefault(False)

        Try
            Call Application.SetHighDpiMode(HighDpiMode.SystemAware)
        Catch ex As Exception
            ' 老系统不支持高 DPI 设置时忽略
        End Try

        Call WriteBanner(scriptPath)

        Dim target As New DemoForm()

        Try
            ' 截图要求窗体真实可见（隐藏 / 最小化时 DrawToBitmap 为空白）
            Call target.Show()
            Call Application.DoEvents()
            Call target.Activate()

            Dim folder = ResolveOutputDirectory(outputDir)
            Dim session As New TestSession(target, folder)

            AddHandler session.LogWritten, AddressOf OnSessionLog

            Dim ok As Boolean

            If scriptPath Is Nothing Then
                ok = session.RunScript(SampleScripts.DemoScript(), "demo.js")
            Else
                ok = session.RunFile(scriptPath)
            End If

            Call PrintSummary(session.Report)

            Return If(session.Report.Succeeded, 0, 1)
        Catch ex As Exception
            Call Console.Error.WriteLine()
            Call Console.Error.WriteLine("执行测试时发生宿主异常：" & ex.GetType().Name)
            Call Console.Error.WriteLine("  " & ex.Message)

            Return 1
        Finally
            Call target.Close()
            Call target.Dispose()
        End Try
    End Function

    Private Function ResolveOutputDirectory(outputDir As String) As String
        If String.IsNullOrEmpty(outputDir) Then
            outputDir = Path.Combine(AppContext.BaseDirectory,
                                     "galaxy-debugger-report",
                                     "cli_" & Date.Now.ToString("yyyyMMdd_HHmmss"))
        End If

        Return Path.GetFullPath(outputDir)
    End Function

    ' ======================================================================
    '  输出
    ' ======================================================================

    Private Sub WriteBanner(scriptPath As String)
        Call Console.WriteLine()
        Call Console.WriteLine("Galaxy.Debugger · WinForms UI Test Runner")
        Call Console.WriteLine("  script : " & If(scriptPath, "<built-in demo.js>"))
        Call Console.WriteLine("  target : DemoForm")
        Call Console.WriteLine()
    End Sub

    Private Sub OnSessionLog(level As String, text As String)
        Dim color As ConsoleColor?

        Select Case If(level, "log").ToLowerInvariant()
            Case "error" : color = ConsoleColor.Red
            Case "warn", "warning" : color = ConsoleColor.Yellow
            Case "info" : color = ConsoleColor.Cyan
            Case Else : color = Nothing
        End Select

        If color.HasValue Then
            Console.ForegroundColor = color.Value
        End If

        Call Console.WriteLine("  " & text)

        If color.HasValue Then
            Call Console.ResetColor()
        End If
    End Sub

    Private Sub PrintSummary(report As TestReport)
        Call Console.WriteLine()

        If report.Succeeded Then
            Console.ForegroundColor = ConsoleColor.Green
            Call Console.WriteLine("  PASSED  " & report.Passed & " / " & report.Total & " step(s) in " & report.DurationText)
        Else
            Console.ForegroundColor = ConsoleColor.Red
            Call Console.WriteLine("  FAILED  " & report.Failed & " / " & report.Total & " step(s) in " & report.DurationText)
        End If

        Call Console.ResetColor()

        Dim first = report.FirstFailure

        If first IsNot Nothing Then
            Call Console.WriteLine()
            Call Console.WriteLine("  第一个失败项：[" & first.KindName & "] " & first.Title)

            If Not String.IsNullOrEmpty(first.Message) Then
                Call Console.WriteLine("    " & first.Message.Replace(vbCrLf, " ").Trim())
            End If
        End If

        Call Console.WriteLine()
        Call Console.WriteLine("  timeline :")
        Call Console.WriteLine(Indent(report.ToText(includeMessages:=False), "    "))
        Call Console.WriteLine()
        Call Console.WriteLine("  report  : " & report.OutputDirectory)
        Call Console.WriteLine("  html    : " & Path.Combine(report.OutputDirectory, "report.html"))
        Call Console.WriteLine("  audit   : " & Path.Combine(report.OutputDirectory, "report.json") &
                                 $" (DebugAudit: {DebugAudit.Records.Length} record(s), {DebugAudit.FailureCount} failure(s))")
        Call Console.WriteLine("  shots   : " & report.Screenshots.Count & " file(s) -> " & report.ScreenshotDirectory)
        Call Console.WriteLine()
    End Sub

    Private Function Indent(text As String, prefix As String) As String
        Dim lines = If(text, "").Replace(vbCrLf, vbLf).Split(ChrW(10))
        Dim sb As New System.Text.StringBuilder()

        For Each line As String In lines
            Call sb.AppendLine(prefix & line)
        Next

        Return sb.ToString().TrimEnd()
    End Function

End Module
