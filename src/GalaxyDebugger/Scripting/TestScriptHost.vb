Imports Galaxy.Debugger.Elements
Imports Microsoft.VisualBasic.ApplicationServices.VM.JavaScript
Imports Microsoft.VisualBasic.ApplicationServices.VM.JavaScript.Runtime

Namespace Scripting

    ''' <summary>
    ''' LiteJs 脚本宿主：负责解析脚本、创建 <see cref="Interpreter"/>、注入测试门面与
    ''' 全局简写函数（<c>assert / step / log / shot / print</c>），并把脚本错误统一
    ''' 转换成报告里的失败项。
    ''' </summary>
    ''' <remarks>
    ''' 线程约定：LiteJs 的 <c>JsRuntime.Io</c> 是模块级静态状态、引擎本身无锁，
    ''' 因此同一个宿主实例上的脚本执行必须串行（<see cref="TestSession"/> 已经用
    ''' <c>IsRunning</c> 做了防重入）。
    ''' </remarks>
    Public Class TestScriptHost

        Private ReadOnly session As TestSession
        Private ReadOnly io As ScriptLogIO

        Public Sub New(session As TestSession)
            Me.session = session
            Me.io = New ScriptLogIO(AddressOf Me.ForwardLog)
        End Sub

        ''' <summary>脚本 <c>console.*</c> 输出接收器。</summary>
        Public ReadOnly Property Output As ScriptLogIO
            Get
                Return io
            End Get
        End Property

        ''' <summary>最近一次执行失败的原因；成功时为 <c>Nothing</c>。</summary>
        Public Property LastError As String

        ''' <summary>
        ''' 解析并执行一段脚本。任何错误（语法 / 运行时 / 断言 / 宿主异常）都会被记录为
        ''' 报告中的失败项并返回 <c>False</c>，不会抛给调用方。
        ''' </summary>
        Public Function RunScript(source As String, Optional scriptName As String = "inline.js") As Boolean
            LastError = Nothing
            session.Report.ScriptName = If(String.IsNullOrEmpty(scriptName), "inline.js", scriptName)

            ' 脚本里的相对路径 / import 以脚本所在目录为锚点
            Dim sourceFile = session.Report.ScriptName

            Try
                If System.IO.Path.IsPathRooted(sourceFile) Then
                    Call ProcessModule.SetContext(System.Environment.CurrentDirectory,
                                                  System.IO.Path.GetDirectoryName(sourceFile),
                                                  sourceFile,
                                                  New List(Of Object) From {"galaxy-debugger", sourceFile})
                End If

                Dim program = Parser.Parse(source)
                Dim engine As New Interpreter(io)

                engine.SourceFile = sourceFile

                Call InjectGlobals(engine)
                Call engine.Run(program)

                Call session.WriteLog("info", $"脚本 '{sourceFile}' 执行完成。")

                Return True
            Catch ex As ParseException
                Return Fail("语法错误", ex.Message & PositionOf(ex))
            Catch ex As JsRuntimeException
                Return Fail("运行时错误", If(String.IsNullOrEmpty(ex.Stack), ex.Message, ex.Stack))
            Catch ex As AssertionException
                Return Fail("断言失败", ex.Message)
            Catch ex As ElementNotFoundException
                Return Fail("控件未找到", ex.Message)
            Catch ex As UnsupportedControlException
                Return Fail("控件操作不支持", ex.Message)
            Catch ex As Exception
                Return Fail("宿主错误", ex.GetType().Name & ": " & ex.Message & System.Environment.NewLine & FirstFrame(ex))
            End Try
        End Function

        ' ======================================================================
        '  全局注入
        ' ======================================================================

        Private Sub InjectGlobals(engine As Interpreter)
            Dim api = session.Api

            Call engine.DefineGlobal("test", api)
            Call engine.DefineGlobal("ui", session.Target)

            ' 注意：必须先把 lambda 赋给 Func(Of Object(), Object) 类型的变量，
            ' 否则 VB 会生成合成委托类型，LiteJs 的函数判定会失败。
            Dim assertFn As Func(Of Object(), Object) =
                Function(args As Object()) As Object
                    Dim condition = args.Length > 0 AndAlso JsRuntime.JsTruthy(args(0))
                    Dim message = If(args.Length > 1, JsRuntime.JsStr(args(1)), Nothing)

                    Return api.Require(condition, message)
                End Function

            Dim stepFn As Func(Of Object(), Object) =
                Function(args As Object()) As Object
                    If args.Length > 0 Then
                        Call api.MarkStep(JsRuntime.JsStr(args(0)))
                    End If

                    Return JsRuntime.Undef
                End Function

            Dim logFn As Func(Of Object(), Object) =
                Function(args As Object()) As Object
                    Dim parts As New List(Of String)

                    For Each arg As Object In args
                        Call parts.Add(JsRuntime.JsStr(arg))
                    Next

                    Call api.Log(String.Join(" ", parts))

                    Return JsRuntime.Undef
                End Function

            Dim shotFn As Func(Of Object(), Object) =
                Function(args As Object()) As Object
                    Dim name = If(args.Length > 0 AndAlso args(0) IsNot Nothing,
                                  JsRuntime.JsStr(args(0)),
                                  Nothing)

                    Return api.Shot(name)
                End Function

            Call engine.DefineGlobal("assert", assertFn)
            Call engine.DefineGlobal("step", stepFn)
            Call engine.DefineGlobal("log", logFn)
            Call engine.DefineGlobal("print", logFn)
            Call engine.DefineGlobal("shot", shotFn)
        End Sub

        ' ======================================================================
        '  内部实现
        ' ======================================================================

        Private Sub ForwardLog(level As String, text As String)
            Call session.WriteLog(level, text)
        End Sub

        Private Function Fail(title As String, message As String) As Boolean
            LastError = title & ": " & message

            Call session.RecordError(title, message)
            Call session.WriteLog("error", LastError)

            Return False
        End Function

        Private Shared Function PositionOf(ex As ParseException) As String
            If ex.Line > 0 Then
                Return $" (line {ex.Line}, column {ex.Column})"
            Else
                Return ""
            End If
        End Function

        ''' <summary>取宿主异常堆栈里第一行有意义的帧，便于定位注入代码的问题。</summary>
        Private Shared Function FirstFrame(ex As Exception) As String
            If String.IsNullOrEmpty(ex.StackTrace) Then
                Return ""
            End If

            For Each line As String In ex.StackTrace.Split(ChrW(10))
                Dim frame = line.Trim()

                If frame.Length > 0 Then
                    Return frame
                End If
            Next

            Return ""
        End Function

    End Class

End Namespace
