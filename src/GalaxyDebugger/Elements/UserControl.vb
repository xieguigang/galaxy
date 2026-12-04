Imports System.Drawing.Imaging
Imports System.Globalization
Imports Galaxy.Debugger.Elements

''' <summary>
''' 控件操作层：把 WinForms 控件的常见用户交互（点击、输入、选择、勾选、聚焦、等待、截图）
''' 封装成同步可调用的 API，供测试门面 <see cref="Scripting.TestApi"/> 与脚本引擎调用。
''' <para>
''' 设计约定：
''' <list type="bullet">
''' <item>所有操作都会自动封送到控件所属的 UI 线程（<c>InvokeRequired → Invoke</c>）；</item>
''' <item>操作完成后统一泵一次消息（<c>Invalidate/Update + Application.DoEvents</c>），
''' 保证截图看到的是操作之后界面，而不是旧画面；</item>
''' <item>查找控件失败 / 控件类型不支持时抛出带“可用控件路径清单”的异常，
''' 便于 LLM Agent 在下一轮脚本里自我修正。</item>
''' </list>
''' </para>
''' </summary>
''' <remarks>
''' 注意：本类型与 <c>System.Windows.Forms.UserControl</c> 同名（本命名空间内会遮蔽后者），
''' 因此本文件内部一律使用 <see cref="Control"/> / <see cref="Form"/> 表达基类。
''' </remarks>
Public Class UserControl

    ReadOnly control As Control

    Sub New(control As Control)
        If control Is Nothing Then
            Throw New ArgumentNullException(NameOf(control))
        End If

        Me.control = control
    End Sub

    Sub New(form As Form)
        Call Me.New(control:=DirectCast(form, Control))
    End Sub

    ''' <summary>被操作的根控件（通常是被测窗体）。</summary>
    Public ReadOnly Property Target As Control
        Get
            Return control
        End Get
    End Property

    ''' <summary>根控件所属的窗体；根控件本身就是窗体时直接返回它。</summary>
    Public ReadOnly Property Form As Form
        Get
            If control Is Nothing Then
                Return Nothing
            ElseIf TypeOf control Is Form Then
                Return DirectCast(control, Form)
            Else
                Return control.FindForm()
            End If
        End Get
    End Property

    ' ==========================================================================
    '  交互操作
    ' ==========================================================================

    ''' <summary>
    ''' 点击控件。优先使用 <see cref="IButtonControl.PerformClick"/>（Button / CheckBox /
    ''' RadioButton / LinkLabel），其余控件退化为发送原生鼠标消息。
    ''' </summary>
    Public Sub Click(Optional name As String = Nothing)
        Dim target = Require(name)

        Call OnUi(Sub()
                      If target.IsDisposed Then Return

                      Dim clickable = TryCast(target, IButtonControl)

                      If clickable IsNot Nothing Then
                          clickable.PerformClick()
                      Else
                          Call MouseSimulator.Click(target)
                      End If
                  End Sub)

        Call Pump()
    End Sub

    ''' <summary>双击控件（原生鼠标消息）。</summary>
    Public Sub DoubleClick(Optional name As String = Nothing)
        Dim target = Require(name)

        Call OnUi(Sub()
                      Call MouseSimulator.Click(target, doubleClick:=True)
                  End Sub)

        Call Pump()
    End Sub

    ''' <summary>右键点击控件（常用于触发右键菜单）。</summary>
    Public Sub RightClick(Optional name As String = Nothing)
        Dim target = Require(name)

        Call OnUi(Sub()
                      Call MouseSimulator.Click(target, isRightButton:=True)
                  End Sub)

        Call Pump()
    End Sub

    ''' <summary>
    ''' 设置控件文本。支持的控件：TextBox / RichTextBox / MaskedTextBox / ComboBox /
    ''' NumericUpDown / ListBox，其余控件回退到 <see cref="Control.Text"/>。
    ''' </summary>
    Public Sub SetText(text As String, Optional name As String = Nothing)
        Dim target = Require(name)

        Call OnUi(Sub()
                      Select Case True
                          Case TypeOf target Is TextBoxBase
                              DirectCast(target, TextBoxBase).Text = text
                          Case TypeOf target Is ComboBox
                              DirectCast(target, ComboBox).Text = text
                          Case TypeOf target Is NumericUpDown
                              Dim value As Decimal
                              Dim numeric = DirectCast(target, NumericUpDown)

                              If Not Decimal.TryParse(text, NumberStyles.Any, CultureInfo.CurrentCulture, value) Then
                                  Throw New UnsupportedControlException(target, "SetText",
                                                                        $"无法把 '{text}' 解析为数字（当前值 {numeric.Value}）")
                              End If

                              value = Math.Max(numeric.Minimum, Math.Min(numeric.Maximum, value))
                              numeric.Value = value
                          Case TypeOf target Is ListBox
                              DirectCast(target, ListBox).Text = text
                          Case Else
                              target.Text = text
                      End Select
                  End Sub)

        Call Pump()
    End Sub

    ''' <summary>清空控件文本。</summary>
    Public Sub Clear(Optional name As String = Nothing)
        Call SetText(text:="", name:=name)
    End Sub

    ''' <summary>读取控件文本（<see cref="Control.Text"/>）。</summary>
    Public Function GetText(Optional name As String = Nothing) As String
        Dim target = Require(name)

        Return OnUiThread(Function() As String
                              Return target.Text
                          End Function)
    End Function

    ''' <summary>
    ''' 按索引选择：ComboBox / ListBox / TabControl（以及 ListView 的选中项）。
    ''' </summary>
    Public Sub SelectIndex(index As Integer, Optional name As String = Nothing)
        Dim target = Require(name)

        Call OnUi(Sub()
                      Select Case True
                          Case TypeOf target Is ComboBox
                              Dim combo = DirectCast(target, ComboBox)
                              Call AssertIndexInRange(index, combo.Items.Count, name)
                              combo.SelectedIndex = index
                          Case TypeOf target Is ListBox
                              Dim listBox = DirectCast(target, ListBox)
                              Call AssertIndexInRange(index, listBox.Items.Count, name)
                              listBox.SelectedIndex = index
                          Case TypeOf target Is TabControl
                              Dim tabs = DirectCast(target, TabControl)
                              Call AssertIndexInRange(index, tabs.TabPages.Count, name)
                              tabs.SelectedIndex = index
                          Case TypeOf target Is ListView
                              Dim listView = DirectCast(target, ListView)
                              Call AssertIndexInRange(index, listView.Items.Count, name)
                              listView.Items(index).Selected = True
                              listView.Items(index).Focused = True
                              listView.EnsureVisible(index)
                          Case Else
                              Throw New UnsupportedControlException(target, "SelectIndex",
                                                                    "ComboBox / ListBox / TabControl / ListView")
                      End Select
                  End Sub)

        Call Pump()
    End Sub

    ''' <summary>
    ''' 按文本选择：ComboBox / ListBox / TabControl。找不到对应文本时抛出异常并列出可选项。
    ''' </summary>
    Public Sub SelectText(text As String, Optional name As String = Nothing)
        Dim target = Require(name)

        Call OnUi(Sub()
                      Select Case True
                          Case TypeOf target Is ComboBox
                              Dim combo = DirectCast(target, ComboBox)
                              Dim index = combo.FindStringExact(text)

                              If index < 0 Then
                                  Call ThrowMissingItem(target, text, combo.Items)
                              End If

                              combo.SelectedIndex = index
                          Case TypeOf target Is ListBox
                              Dim listBox = DirectCast(target, ListBox)
                              Dim index = listBox.FindStringExact(text)

                              If index < 0 Then
                                  Call ThrowMissingItem(target, text, listBox.Items)
                              End If

                              listBox.SelectedIndex = index
                          Case TypeOf target Is TabControl
                              Dim tabs = DirectCast(target, TabControl)

                              For Each page As TabPage In tabs.TabPages
                                  If String.Equals(page.Text, text, StringComparison.OrdinalIgnoreCase) Then
                                      tabs.SelectedTab = page
                                      Return
                                  End If
                              Next

                              Throw New UnsupportedControlException(
                                  target, $"SelectText('{text}')",
                                  "可选选项卡：" & JoinTabTitles(tabs))
                          Case Else
                              Throw New UnsupportedControlException(target, "SelectText",
                                                                    "ComboBox / ListBox / TabControl")
                      End Select
                  End Sub)

        Call Pump()
    End Sub

    ''' <summary>设置勾选状态（CheckBox / RadioButton）。</summary>
    Public Sub SetChecked(name As String, value As Boolean)
        Dim target = Require(name)

        Call OnUi(Sub()
                      Select Case True
                          Case TypeOf target Is CheckBox
                              DirectCast(target, CheckBox).Checked = value
                          Case TypeOf target Is RadioButton
                              DirectCast(target, RadioButton).Checked = value
                          Case Else
                              Throw New UnsupportedControlException(target, "SetChecked", "CheckBox / RadioButton")
                      End Select
                  End Sub)

        Call Pump()
    End Sub

    ''' <summary>勾选（CheckBox / RadioButton）。</summary>
    Public Sub Check(Optional name As String = Nothing)
        Call SetChecked(name, True)
    End Sub

    ''' <summary>取消勾选（CheckBox / RadioButton）。</summary>
    Public Sub Uncheck(Optional name As String = Nothing)
        Call SetChecked(name, False)
    End Sub

    ''' <summary>读取勾选状态（CheckBox / RadioButton）。</summary>
    Public Function GetChecked(Optional name As String = Nothing) As Boolean
        Dim target = Require(name)

        Return OnUiThread(Function() As Boolean
                              Select Case True
                                  Case TypeOf target Is CheckBox
                                      Return DirectCast(target, CheckBox).Checked
                                  Case TypeOf target Is RadioButton
                                      Return DirectCast(target, RadioButton).Checked
                                  Case Else
                                      Throw New UnsupportedControlException(target, "GetChecked", "CheckBox / RadioButton")
                              End Select
                          End Function)
    End Function

    ''' <summary>让控件获得焦点。</summary>
    Public Sub Focus(Optional name As String = Nothing)
        Dim target = Require(name)

        Call OnUi(Sub()
                      If target.CanFocus Then
                          Call target.Focus()
                      End If

                      target.Select()
                  End Sub)

        Call Pump()
    End Sub

    ''' <summary>控件是否存在（不抛异常，用于脚本中的条件分支）。</summary>
    Public Function Exists(Optional name As String = Nothing) As Boolean
        Return FindElement(name) IsNot Nothing
    End Function

    ''' <summary>控件当前是否可见（自身与所有父级都可见）。</summary>
    Public Function Visible(Optional name As String = Nothing) As Boolean
        Dim target = Require(name)

        Return OnUiThread(Function() As Boolean
                              Return target.Visible
                          End Function)
    End Function

    ''' <summary>控件是否可用（Enabled）。</summary>
    Public Function Enabled(Optional name As String = Nothing) As Boolean
        Dim target = Require(name)

        Return OnUiThread(Function() As Boolean
                              Return target.Enabled
                          End Function)
    End Function

    ''' <summary>
    ''' 等待控件出现：轮询查找并泵消息，超时后返回 <c>False</c>（不抛异常，
    ''' 方便脚本自行决定是失败还是继续）。
    ''' </summary>
    Public Function WaitFor(Optional name As String = Nothing, Optional timeoutMs As Integer = 3000) As Boolean
        If timeoutMs < 0 Then
            timeoutMs = 0
        End If

        Dim deadline = Date.UtcNow.AddMilliseconds(timeoutMs)

        Do
            If FindElement(name) IsNot Nothing Then
                Return True
            End If

            Call Wait(25)
        Loop While Date.UtcNow < deadline

        Return FindElement(name) IsNot Nothing
    End Function

    ''' <summary>等待若干毫秒，期间持续泵消息，让异步回调与重绘有机会完成。</summary>
    Public Sub Wait(Optional milliseconds As Integer = 100)
        Dim deadline = Date.UtcNow.AddMilliseconds(Math.Max(0, milliseconds))

        Do
            Call PumpMessages()

            If Date.UtcNow >= deadline Then
                Exit Do
            End If

            System.Threading.Thread.Sleep(15)
        Loop While True
    End Sub

    ''' <summary>强制重绘并泵一次消息。</summary>
    Public Sub Refresh()
        Call OnUi(Sub()
                      If control Is Nothing OrElse control.IsDisposed Then Return

                      control.Invalidate(True)
                      control.Update()

                      Dim form = Me.Form

                      If form IsNot Nothing AndAlso Not form.IsDisposed Then
                          form.Update()
                      End If
                  End Sub)

        Call PumpMessages()
    End Sub

    ' ==========================================================================
    '  查找
    ' ==========================================================================

    ''' <summary>
    ''' Find user control element by name path
    ''' </summary>
    ''' <param name="name">
    ''' the name reference path of the control, e.g. "Panel1.Button1"；也支持省略中间容器名的
    ''' 简写（如 "Button1"）以及通配符（如 "*.btn*"）
    ''' </param>
    ''' <returns>
    ''' this function will returns the root <see cref="control"/> object directly if the given name path is empty or null,
    ''' otherwise it will returns the control object that matches the given name path, or Nothing if not found.
    ''' </returns>
    Public Function FindElement(Optional name As String = Nothing) As Control
        If control Is Nothing OrElse control.IsDisposed Then
            Return Nothing
        End If

        Return OnUiThread(Function() As Control
                              Return ControlLocator.Find(control, name)
                          End Function)
    End Function

    ''' <summary>按名称路径/通配符查找全部匹配控件。</summary>
    Public Function FindElements(Optional pattern As String = Nothing) As Control()
        If control Is Nothing OrElse control.IsDisposed Then
            Return New Control() {}
        End If

        Return OnUiThread(Function() As Control()
                              Return ControlLocator.FindAll(control, pattern).ToArray()
                          End Function)
    End Function

    ''' <summary>
    ''' 与 <see cref="FindElement"/> 相同，但找不到控件时抛出带“可用控件路径清单”的异常。
    ''' </summary>
    Public Function Require(Optional name As String = Nothing) As Control
        Dim target = FindElement(name)

        If target Is Nothing Then
            Throw New ElementNotFoundException(If(name, "<root>"), Describe())
        End If

        Return target
    End Function

    ''' <summary>列出当前窗体上可用的控件路径（最多 40 条），用于错误信息与脚本自省。</summary>
    Public Function Describe() As String()
        If control Is Nothing OrElse control.IsDisposed Then
            Return New String() {}
        End If

        Return OnUiThread(Function() As String()
                              Return ControlLocator.AvailablePaths(control, 40)
                          End Function)
    End Function

    ' ==========================================================================
    '  截图
    ' ==========================================================================

    ''' <summary>
    ''' 截取目标控件（<paramref name="name"/> 为空时截取根控件）为位图。
    ''' <para>为了让截图反映最新界面，这里会先重绘并泵一次消息。</para>
    ''' </summary>
    Public Function Capture(Optional name As String = Nothing) As Image
        Dim target = Require(name)

        Call Refresh()

        Return OnUiThread(Function() As Image
                              Dim size As Size

                              If TypeOf target Is Form Then
                                  size = DirectCast(target, Form).ClientSize
                              Else
                                  size = target.Size
                              End If

                              If size.Width <= 0 OrElse size.Height <= 0 Then
                                  Throw New InvalidOperationException(
                                      $"控件 '{ControlLocator.PathOf(target)}' 的尺寸为 {size.Width}x{size.Height}，无法截图。" &
                                      "请先确保窗体已 Show() 且控件可见。")
                              End If

                              Dim bmp As New Bitmap(size.Width, size.Height)

                              Try
                                  target.DrawToBitmap(bmp, New Rectangle(New Point(0, 0), size))
                              Catch ex As Exception
                                  bmp.Dispose()
                                  Throw New InvalidOperationException(
                                      $"截取控件 '{ControlLocator.PathOf(target)}' 失败：{ex.Message}", ex)
                              End Try

                              Return bmp
                          End Function)
    End Function

    ''' <summary>
    ''' 截取目标控件并保存为 PNG 文件，返回保存后的绝对路径。
    ''' </summary>
    ''' <param name="name">控件名称路径，为空时截取根控件</param>
    ''' <param name="path">
    ''' 目标文件路径。为空时保存为当前目录下的 <c>capture.png</c>；
    ''' 若路径没有扩展名则视为目录，自动生成文件名。
    ''' </param>
    Public Function SaveCapture(Optional name As String = Nothing, Optional path As String = Nothing) As String
        Dim fileName = ResolveCapturePath(name, path)

        Using bmp = DirectCast(Capture(name), Bitmap)
            bmp.Save(fileName, ImageFormat.Png)
        End Using

        Return fileName
    End Function

    ''' <summary>截取整个窗体（含所有子控件），返回位图。</summary>
    Public Function CaptureForm() As Image
        Dim form = Me.Form

        If form Is Nothing Then
            Throw New InvalidOperationException("当前控件不属于任何窗体，无法截取整个窗体。")
        End If

        Return Capture(ControlLocator.PathOf(form, control))
    End Function

    ''' <summary>截取整个窗体并保存为 PNG 文件，返回绝对路径。</summary>
    Public Function SaveCaptureForm(Optional path As String = Nothing) As String
        Dim form = Me.Form

        If form Is Nothing Then
            Throw New InvalidOperationException("当前控件不属于任何窗体，无法截取整个窗体。")
        End If

        Return SaveCapture(ControlLocator.PathOf(form, control), path)
    End Function

    ' ==========================================================================
    '  内部实现
    ' ==========================================================================

    ''' <summary>保存截图的目标路径解析：目录 → 自动文件名，相对路径 → 绝对路径。</summary>
    Private Function ResolveCapturePath(name As String, path As String) As String
        Dim fileName As String = path

        If String.IsNullOrEmpty(fileName) Then
            fileName = "capture_" & SafeFileName(If(name, "form")) & ".png"
        ElseIf String.IsNullOrEmpty(System.IO.Path.GetExtension(fileName)) Then
            fileName = System.IO.Path.Combine(fileName, "capture_" & SafeFileName(If(name, "form")) & ".png")
        End If

        fileName = System.IO.Path.GetFullPath(fileName)

        Dim folder = System.IO.Path.GetDirectoryName(fileName)

        If Not String.IsNullOrEmpty(folder) AndAlso Not System.IO.Directory.Exists(folder) Then
            Call System.IO.Directory.CreateDirectory(folder)
        End If

        Return fileName
    End Function

    Private Shared Function SafeFileName(text As String) As String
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

        Dim result = sb.ToString()

        Return If(result.Length = 0, "form", result)
    End Function

    Private Shared Sub AssertIndexInRange(index As Integer, count As Integer, name As String)
        If index < 0 OrElse index >= count Then
            Throw New ArgumentOutOfRangeException(
                NameOf(index), index,
                $"控件 '{name}' 的可选索引范围是 0..{count - 1}，但收到了 {index}。")
        End If
    End Sub

    Private Shared Sub ThrowMissingItem(target As Control, text As String, items As IList)
        Dim options As New List(Of String)

        For Each item As Object In items
            Call options.Add(If(item Is Nothing, "<null>", item.ToString()))
        Next

        Throw New UnsupportedControlException(
            target, $"SelectText('{text}')",
            "可选项：" & String.Join(" / ", options))
    End Sub

    Private Shared Function JoinTabTitles(tabs As TabControl) As String
        Dim titles As New List(Of String)

        For Each page As TabPage In tabs.TabPages
            Call titles.Add(page.Text)
        Next

        Return String.Join(" / ", titles)
    End Function

    ''' <summary>把操作封送到控件所属 UI 线程并返回值。</summary>
    Private Function OnUiThread(Of T)(work As Func(Of T)) As T
        Dim target = Me.control

        If target Is Nothing Then
            Return work()
        ElseIf target.IsDisposed Then
            Throw New ObjectDisposedException(target.GetType().Name, "目标控件已经被释放，测试无法继续。")
        ElseIf target.InvokeRequired Then
            Return DirectCast(target.Invoke(work), T)
        Else
            Return work()
        End If
    End Function

    ''' <summary>把操作封送到控件所属 UI 线程（无返回值）。</summary>
    Private Sub OnUi(work As Action)
        Call OnUiThread(Of Boolean)(
            Function() As Boolean
                work()
                Return True
            End Function)
    End Sub

    ''' <summary>泵一次消息队列（不强制重绘）。</summary>
    Private Shared Sub PumpMessages()
        Try
            Call Application.DoEvents()
        Catch ex As Exception
            ' 消息泵失败不应该让测试脚本崩溃
        End Try
    End Sub

    ''' <summary>操作之后：重绘并泵消息，确保截图与断言看到的是操作后的界面。</summary>
    Private Sub Pump()
        Call OnUi(Sub()
                      If control Is Nothing OrElse control.IsDisposed Then Return

                      control.Invalidate(True)
                      control.Update()
                  End Sub)

        Call PumpMessages()
    End Sub

End Class
