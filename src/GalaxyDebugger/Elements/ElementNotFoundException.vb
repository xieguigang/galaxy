Namespace Elements

    ''' <summary>
    ''' 控件未找到（或控件类型不支持某个操作）时抛出的异常。
    ''' <para>
    ''' 错误消息里会附带当前窗体上可用的控件路径清单，便于脚本作者
    ''' （尤其是 LLM Agent）在下一轮迭代中直接修正选择器。
    ''' </para>
    ''' </summary>
    Public Class ElementNotFoundException
        Inherits Exception

        ''' <summary>脚本里给出的名称路径</summary>
        Public ReadOnly Property ElementPath As String
        ''' <summary>当前可用的控件路径（最多 40 条）</summary>
        Public ReadOnly Property AvailablePaths As String()

        Public Sub New(elementPath As String, availablePaths As String(), Optional detail As String = Nothing)
            MyBase.New(BuildMessage(elementPath, availablePaths, detail))
            Me.ElementPath = elementPath
            Me.AvailablePaths = If(availablePaths, New String() {})
        End Sub

        Private Shared Function BuildMessage(elementPath As String, availablePaths As String(), detail As String) As String
            Dim sb As New System.Text.StringBuilder()

            Call sb.AppendLine($"未找到控件 '{elementPath}'。")

            If Not String.IsNullOrEmpty(detail) Then
                Call sb.AppendLine(detail)
            End If

            Call sb.AppendLine("当前窗体上可用的控件路径：")

            If availablePaths Is Nothing OrElse availablePaths.Length = 0 Then
                Call sb.AppendLine("  <无>")
            Else
                For Each line As String In availablePaths
                    Call sb.AppendLine("  " & line)
                Next
            End If

            Return sb.ToString().TrimEnd()
        End Function

    End Class

    ''' <summary>
    ''' 控件类型不支持指定操作时抛出的异常（与“找不到控件”区分开，
    ''' 便于脚本作者判断是选择器写错还是控件类型用错）。
    ''' </summary>
    Public Class UnsupportedControlException
        Inherits Exception

        Public ReadOnly Property ControlType As Type

        Public Sub New(target As Control, operation As String, Optional supported As String = Nothing)
            MyBase.New(BuildMessage(target, operation, supported))
            Me.ControlType = If(target Is Nothing, Nothing, target.GetType())
        End Sub

        Private Shared Function BuildMessage(target As Control, operation As String, supported As String) As String
            Dim typeName = If(target Is Nothing, "<null>", target.GetType().FullName)
            Dim path = If(target Is Nothing, "<null>", ControlLocator.PathOf(target))
            Dim hint = If(String.IsNullOrEmpty(supported), "", " 支持的控件类型：" & supported)

            Return $"控件 '{path}' ({typeName}) 不支持操作 '{operation}'。{hint}"
        End Function

    End Class

End Namespace
