Imports System.Runtime.InteropServices

Namespace Elements

    ''' <summary>
    ''' 原生鼠标消息模拟：当控件不是 <see cref="IButtonControl"/>（无法 <c>PerformClick</c>）时，
    ''' 直接向控件窗口发送鼠标按下/抬起消息，让自定义控件、面板、树节点等也能响应“点击”。
    ''' </summary>
    ''' <remarks>
    ''' 只做同步消息投递（<c>SendMessage</c>），因此事件处理会立即执行，
    ''' 不需要等待消息循环 —— 这与自动化测试希望的“点击后立刻断言”语义一致。
    ''' </remarks>
    Friend Module MouseSimulator

        Private Const WM_LBUTTONDOWN As Integer = &H201
        Private Const WM_LBUTTONUP As Integer = &H202
        Private Const WM_LBUTTONDBLCLK As Integer = &H203
        Private Const WM_RBUTTONDOWN As Integer = &H204
        Private Const WM_RBUTTONUP As Integer = &H205

        Private Const MK_LBUTTON As Integer = &H1
        Private Const MK_RBUTTON As Integer = &H2

        <DllImport("user32.dll", EntryPoint:="SendMessageW", CharSet:=CharSet.Unicode)>
        Private Function SendMessage(hWnd As IntPtr, msg As Integer, wParam As IntPtr, lParam As IntPtr) As IntPtr
        End Function

        ''' <summary>
        ''' 在控件客户区中心位置发送一次点击（默认左键单击）。
        ''' </summary>
        Friend Sub Click(target As Control, Optional isRightButton As Boolean = False, Optional doubleClick As Boolean = False)
            If target Is Nothing Then
                Return
            End If

            Dim handle As IntPtr = target.Handle

            If handle = IntPtr.Zero Then
                Return
            End If

            Dim point As New Point(
                Math.Max(0, target.ClientSize.Width \ 2),
                Math.Max(0, target.ClientSize.Height \ 2))
            Dim lParam = MakeLParam(point.X, point.Y)

            If isRightButton Then
                Call SendMessage(handle, WM_RBUTTONDOWN, CType(MK_RBUTTON, IntPtr), lParam)
                Call SendMessage(handle, WM_RBUTTONUP, IntPtr.Zero, lParam)
            ElseIf doubleClick Then
                Call SendMessage(handle, WM_LBUTTONDOWN, CType(MK_LBUTTON, IntPtr), lParam)
                Call SendMessage(handle, WM_LBUTTONUP, IntPtr.Zero, lParam)
                Call SendMessage(handle, WM_LBUTTONDBLCLK, CType(MK_LBUTTON, IntPtr), lParam)
                Call SendMessage(handle, WM_LBUTTONUP, IntPtr.Zero, lParam)
            Else
                Call SendMessage(handle, WM_LBUTTONDOWN, CType(MK_LBUTTON, IntPtr), lParam)
                Call SendMessage(handle, WM_LBUTTONUP, IntPtr.Zero, lParam)
            End If
        End Sub

        Private Function MakeLParam(x As Integer, y As Integer) As IntPtr
            Return CType((y << 16) Or (x And &HFFFF), IntPtr)
        End Function

    End Module

End Namespace
