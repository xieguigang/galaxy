Namespace Scripting

    ''' <summary>
    ''' 脚本断言失败（fail-fast）：由 <c>test.require(...)</c> / 全局 <c>assert(...)</c> 抛出。
    ''' <para>
    ''' 该异常会终止当前脚本，但不会让宿主崩溃 —— <see cref="TestScriptHost"/> 会把它
    ''' 记录为报告中的失败项，并在结果里给出原因。
    ''' </para>
    ''' </summary>
    Public Class AssertionException
        Inherits Exception

        Public Sub New(message As String)
            MyBase.New(message)
        End Sub

    End Class

End Namespace
