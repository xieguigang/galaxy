Imports Microsoft.VisualBasic.ApplicationServices.VM.JavaScript.Runtime

Namespace Scripting

    ''' <summary>
    ''' LiteJs 的 <c>console.*</c> 输出接收器：把脚本日志转发给宿主（调试器日志面板 /
    ''' 控制台），同时按原文收集，便于测试断言与报告展示。
    ''' </summary>
    Public Class ScriptLogIO
        Inherits ScriptIO

        Private ReadOnly handler As Action(Of String, String)

        ''' <summary>按顺序收集的纯文本日志行。</summary>
        Public ReadOnly Property Lines As New List(Of String)
        ''' <summary>富文本消息（含 log level 与 CSS 片段），供需要样式的宿主使用。</summary>
        Public ReadOnly Property Messages As New List(Of ConsoleMessage)

        ''' <param name="handler">
        ''' 日志回调：(level, text)。level 取 <c>log / info / warn / error / debug</c> 等。
        ''' </param>
        Public Sub New(handler As Action(Of String, String))
            Me.handler = handler
        End Sub

        Public Overrides Sub WriteLine(text As String)
            Call Lines.Add(text)

            If handler IsNot Nothing Then
                handler("log", text)
            End If
        End Sub

        Public Overrides Sub WriteMessage(message As ConsoleMessage)
            If message Is Nothing Then
                Return
            End If

            Call Messages.Add(message)
            Call Lines.Add(message.PlainText)

            If handler IsNot Nothing Then
                Dim level = If(String.IsNullOrEmpty(message.Level), "log", message.Level)

                handler(level, message.PlainText)
            End If
        End Sub

        Public Overrides Sub Clear()
            Call Lines.Clear()
            Call Messages.Clear()
        End Sub

    End Class

End Namespace
