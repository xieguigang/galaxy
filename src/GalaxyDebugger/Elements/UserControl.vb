Public Class UserControl

    ReadOnly control As Control

    Sub New(control As Control)
        Me.control = control
    End Sub

    Sub New(form As Form)
        Call Me.New(control:=DirectCast(form, Control))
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

    Public Sub SetText(text As String, Optional name As String = Nothing)
        Dim target As Control = FindElement(name)

        If TypeOf target Is TextBox Then
            DirectCast(target, TextBox).Text = text
        ElseIf TypeOf target Is RichTextBox Then
            DirectCast(target, RichTextBox).Text = text
        End If
    End Sub

    Public Sub SelectIndex(index As Integer, Optional name As String = Nothing)
        Dim target As Control = FindElement(name)

        If TypeOf target Is ComboBox Then
            DirectCast(target, ComboBox).SelectedIndex = index
        End If
    End Sub

    Public Function Capture(Optional name As String = Nothing) As Image
        Dim target As Control = FindElement(name)
        Dim rect As New Rectangle(New Point, target.Size)
        Dim bmp As New Bitmap(rect.Width, rect.Height)

        Call target.DrawToBitmap(bmp, rect)

        Return bmp
    End Function

    ''' <summary>
    ''' Find user control element by name path
    ''' </summary>
    ''' <param name="name">
    ''' the name reference path of the control, e.g. "Panel1.Button1"
    ''' </param>
    ''' <returns>
    ''' this function will returns the root <see cref="control"/> object directly if the given name path is empty or null, otherwise it will returns the control object that matches the given name path, or null if not found.
    ''' </returns>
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
