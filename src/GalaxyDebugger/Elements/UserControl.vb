Public Class UserControl

    ReadOnly control As Control

    Sub New(control As Control)
        Me.control = control
    End Sub

    Public Sub Click(Optional name As String = Nothing)
        Dim target As Control = FindElement(name)

        ' trigger the click event on the target control
        ' click button
        If TypeOf target Is Button Then
            Call DirectCast(target, Button).PerformClick()
        ElseIf TypeOf target Is LinkLabel Then

        End If
    End Sub

    Public Function Capture(Optional name As String = Nothing) As Image
        Dim target As Control = FindElement(name)
        Dim rect As New Rectangle(New Point, target.Size)
        Dim bmp As New Bitmap(rect.Width, rect.Height)

        Call target.DrawToBitmap(bmp, rect)

        Return bmp
    End Function

    Public Function FindElement(Optional name As String = Nothing) As Control
        If name.StringEmpty Then
            Return control
        End If

        Return FindElement(control, name.Split("."), offset:=0)
    End Function

    Private Shared Function FindElement(control As Control, path As String(), offset As Integer) As Control
        If control.Name = path(offset) Then
            Return control
        ElseIf offset < path.Length Then
            For Each child As Control In control.Controls
                Dim result As Control = FindElement(child, path, offset + 1)

                If result IsNot Nothing Then
                    Return result
                End If
            Next
        End If

        Return Nothing
    End Function

End Class
