Namespace Elements

    ''' <summary>
    ''' 控件定位器：负责把“名称路径”解析为窗体控件树中的具体控件。
    ''' <para>
    ''' 路径语法（不区分大小写，支持 <c>*</c> / <c>?</c> 通配符）：
    ''' <code>
    ''' txtName                  ' 全树按名搜索（最深不超过一层前缀时取最浅匹配）
    ''' panel1.txtName           ' 逐级下钻
    ''' *.btn*                   ' 任意容器下的 btn 开头控件
    ''' OrderPanel.ListBox1     ' 容器名 + 控件名
    ''' </code>
    ''' 路径是“相对根控件的路径后缀”，因此省略中间容器名同样可以命中，
    ''' 这对于脚本作者（尤其是 LLM Agent）来说更容易写对。
    ''' </para>
    ''' </summary>
    ''' <remarks>
    ''' 之所以独立成一个模块而不是继续放在 <see cref="UserControl"/> 里：
    ''' 查找/路径语义是最容易出错、最需要单点维护的部分，独立之后
    ''' <see cref="UserControl"/> 只负责“操作”，不负责“找”。
    ''' </remarks>
    Public NotInheritable Class ControlLocator

        ''' <summary>名称路径的分隔符</summary>
        Public Const PathSeparator As Char = "."c

        Private Sub New()
        End Sub

        ''' <summary>一个候选控件及其相对路径信息</summary>
        Private NotInheritable Class Candidate
            Public Property Control As Control
            Public Property Segments As String()
            Public Property Depth As Integer
            Public Property Order As Integer
        End Class

        ''' <summary>
        ''' 按名称路径查找控件，找不到的时候返回 <c>Nothing</c>。
        ''' </summary>
        ''' <param name="root">搜索的根控件，通常是被测窗体</param>
        ''' <param name="name">
        ''' 名称路径；为空/空白时直接返回 <paramref name="root"/>
        ''' </param>
        Public Shared Function Find(root As Control, name As String) As Control
            Dim matches = FindAll(root, name)

            If matches.Count = 0 Then
                Return Nothing
            Else
                Return matches(0)
            End If
        End Function

        ''' <summary>
        ''' 按名称路径查找全部匹配的控件，按“层级由浅到深、同级按控件树顺序”排序。
        ''' </summary>
        Public Shared Function FindAll(root As Control, name As String) As List(Of Control)
            Dim result As New List(Of Control)

            If root Is Nothing Then
                Return result
            End If

            Dim segments = ParsePath(name)

            If segments.Length = 0 Then
                Call result.Add(root)
                Return result
            End If

            Dim all As New List(Of Candidate)
            Dim order As Integer = 0

            Call Collect(root, New String() {}, 0, all, order)

            Dim matched As New List(Of Candidate)

            For Each item As Candidate In all
                If MatchesSuffix(item.Segments, segments) Then
                    Call matched.Add(item)
                End If
            Next

            ' 稳定排序：先层级，再控件树顺序
            Call matched.Sort(Function(a As Candidate, b As Candidate) As Integer
                                  Dim c = a.Depth.CompareTo(b.Depth)

                                  If c <> 0 Then Return c

                                  Return a.Order.CompareTo(b.Order)
                              End Function)

            For Each item As Candidate In matched
                Call result.Add(item.Control)
            Next

            Return result
        End Function

        ''' <summary>
        ''' 构造一个控件相对于根控件的名称路径，例如 <c>panel1.btnOk</c>。
        ''' </summary>
        Public Shared Function PathOf(control As Control, Optional root As Control = Nothing) As String
            If control Is Nothing Then
                Return ""
            End If

            Dim parts As New List(Of String)
            Dim current As Control = control

            Do While current IsNot Nothing
                If Not String.IsNullOrEmpty(current.Name) Then
                    Call parts.Insert(0, current.Name)
                End If

                If current Is root Then
                    Exit Do
                End If

                current = current.Parent
            Loop

            Return String.Join(PathSeparator.ToString(), parts)
        End Function

        ''' <summary>
        ''' 列出控件树中可用的控件路径，用于错误信息与 Agent 自省。
        ''' </summary>
        ''' <param name="root">根控件</param>
        ''' <param name="limit">最多返回多少条（0 或负数表示不限制）</param>
        Public Shared Function AvailablePaths(root As Control, Optional limit As Integer = 40) As String()
            If root Is Nothing Then
                Return New String() {}
            End If

            Dim all As New List(Of Candidate)
            Dim order As Integer = 0

            Call Collect(root, New String() {}, 0, all, order)

            Dim lines As New List(Of String)

            For Each item As Candidate In all
                If limit > 0 AndAlso lines.Count >= limit Then
                    Call lines.Add($"... ({all.Count - limit} more)")
                    Exit For
                End If

                Dim path = String.Join(PathSeparator.ToString(), item.Segments)
                Dim title = If(String.IsNullOrEmpty(path), "<root>", path)

                Call lines.Add($"{title}  [{item.Control.GetType().Name}]")
            Next

            Return lines.ToArray()
        End Function

        ''' <summary>
        ''' 把名称路径拆分为非空片段；返回空数组表示“根控件”。
        ''' </summary>
        Public Shared Function ParsePath(name As String) As String()
            If String.IsNullOrEmpty(name) OrElse name.Trim().Length = 0 Then
                Return New String() {}
            End If

            Dim parts = name.Trim().Split(PathSeparator)
            Dim list As New List(Of String)

            For Each part As String In parts
                Dim token = part.Trim()

                If token.Length > 0 Then
                    Call list.Add(token)
                End If
            Next

            Return list.ToArray()
        End Function

        ''' <summary>
        ''' 通配符匹配（<c>*</c> 任意长度、<c>?</c> 单个字符），大小写不敏感。
        ''' </summary>
        Public Shared Function Matches(text As String, pattern As String) As Boolean
            If pattern Is Nothing Then
                Return text Is Nothing
            End If

            If text Is Nothing Then
                text = ""
            End If

            If pattern.IndexOfAny(New Char() {"*"c, "?"c}) < 0 Then
                Return String.Equals(text, pattern, StringComparison.OrdinalIgnoreCase)
            End If

            Return WildcardMatch(text, pattern, 0, 0)
        End Function

        Private Shared Function WildcardMatch(text As String, pattern As String, ti As Integer, pi As Integer) As Boolean
            Do While pi < pattern.Length
                Dim p = pattern(pi)

                If p = "*"c Then
                    pi += 1

                    ' 连续的 * 等价于一个 *
                    Do While pi < pattern.Length AndAlso pattern(pi) = "*"c
                        pi += 1
                    Loop

                    If pi = pattern.Length Then
                        Return True
                    End If

                    For i As Integer = ti To text.Length
                        If WildcardMatch(text, pattern, i, pi) Then
                            Return True
                        End If
                    Next

                    Return False
                ElseIf ti >= text.Length Then
                    Return False
                ElseIf p = "?"c Then
                    pi += 1
                    ti += 1
                ElseIf Char.ToUpperInvariant(p) = Char.ToUpperInvariant(text(ti)) Then
                    pi += 1
                    ti += 1
                Else
                    Return False
                End If
            Loop

            Return ti = text.Length
        End Function

        Private Shared Sub Collect(control As Control, parentPath As String(), depth As Integer,
                                   output As List(Of Candidate), ByRef order As Integer)
            Dim segments As String()

            If String.IsNullOrEmpty(control.Name) Then
                segments = parentPath
            Else
                segments = New String(parentPath.Length) {}

                For i As Integer = 0 To parentPath.Length - 1
                    segments(i) = parentPath(i)
                Next

                segments(parentPath.Length) = control.Name
            End If

            Call output.Add(New Candidate With {
                .Control = control,
                .Segments = segments,
                .Depth = segments.Length,
                .Order = order
            })

            order += 1

            For Each child As Control In control.Controls
                Call Collect(child, segments, depth + 1, output, order)
            Next
        End Sub

        Private Shared Function MatchesSuffix(path As String(), suffix As String()) As Boolean
            If suffix.Length = 0 Then
                Return True
            ElseIf suffix.Length > path.Length Then
                Return False
            End If

            Dim offset As Integer = path.Length - suffix.Length

            For i As Integer = 0 To suffix.Length - 1
                If Not Matches(path(offset + i), suffix(i)) Then
                    Return False
                End If
            Next

            Return True
        End Function

    End Class

End Namespace
