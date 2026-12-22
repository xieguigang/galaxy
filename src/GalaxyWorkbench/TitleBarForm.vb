Imports System.ComponentModel
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Text
Imports System.Runtime.InteropServices
Imports System.Windows.Forms

''' <summary>
''' A WinForm base form with a custom-drawn title bar.
''' </summary>
''' <remarks>
''' Layout of the title bar (from left to right):
''' <list type="bullet">
''' <item><description>Window icon (click to open the system menu, double-click to close)</description></item>
''' <item><description>Window menu provided by <see cref="TitleMenu"/></description></item>
''' <item><description>Window title text (<see cref="Form.Text"/>) centered in the title bar</description></item>
''' <item><description>Caption buttons: minimize, maximize/restore, close</description></item>
''' </list>
''' Inherit from this form instead of <see cref="Form"/> to obtain this UI by default.
''' The standard <see cref="Form.ShowIcon"/>, <see cref="Form.ControlBox"/>,
''' <see cref="Form.MinimizeBox"/> and <see cref="Form.MaximizeBox"/> properties are respected.
''' </remarks>
Public Class TitleBarForm
    Inherits Form

#Region "Win32 constants and interop"

    Private Const WM_GETMINMAXINFO As Integer = &H24
    Private Const WM_NCCALCSIZE As Integer = &H83
    Private Const WM_NCHITTEST As Integer = &H84
    Private Const WM_NCLBUTTONDBLCLK As Integer = &HA3
    Private Const WM_NCLBUTTONDOWN As Integer = &HA1
    Private Const WM_SYSCOMMAND As Integer = &H112

    Private Const HTCLIENT As Integer = 1
    Private Const HTCAPTION As Integer = 2
    Private Const HTLEFT As Integer = 10
    Private Const HTRIGHT As Integer = 11
    Private Const HTTOP As Integer = 12
    Private Const HTTOPLEFT As Integer = 13
    Private Const HTTOPRIGHT As Integer = 14
    Private Const HTBOTTOM As Integer = 15
    Private Const HTBOTTOMLEFT As Integer = 16
    Private Const HTBOTTOMRIGHT As Integer = 17

    Private Const WS_THICKFRAME As Integer = &H40000
    Private Const WS_SYSMENU As Integer = &H80000
    Private Const WS_MINIMIZEBOX As Integer = &H20000
    Private Const WS_MAXIMIZEBOX As Integer = &H10000

    Private Const SC_SIZE As Integer = &HF000
    Private Const SC_MOVE As Integer = &HF010
    Private Const SC_MINIMIZE As Integer = &HF020
    Private Const SC_MAXIMIZE As Integer = &HF030
    Private Const SC_CLOSE As Integer = &HF060
    Private Const SC_RESTORE As Integer = &HF120

    <StructLayout(LayoutKind.Sequential)>
    Private Structure Win32Point
        Public X As Integer
        Public Y As Integer

        Public Sub New(x As Integer, y As Integer)
            Me.X = x
            Me.Y = y
        End Sub
    End Structure

    <StructLayout(LayoutKind.Sequential)>
    Private Structure MINMAXINFO
        Public ptReserved As Win32Point
        Public ptMaxSize As Win32Point
        Public ptMaxPosition As Win32Point
        Public ptMinTrackSize As Win32Point
        Public ptMaxTrackSize As Win32Point
    End Structure

    <StructLayout(LayoutKind.Sequential)>
    Private Structure Margins
        Public LeftWidth As Integer
        Public RightWidth As Integer
        Public TopHeight As Integer
        Public BottomHeight As Integer
    End Structure

    <DllImport("user32.dll", SetLastError:=True)>
    Private Shared Function PostMessage(hWnd As IntPtr, msg As UInteger, wParam As IntPtr, lParam As IntPtr) As Boolean
    End Function

    <DllImport("dwmapi.dll")>
    Private Shared Function DwmExtendFrameIntoClientArea(hWnd As IntPtr, ByRef margins As Margins) As Integer
    End Function

#End Region

#Region "Fields"

    Private ReadOnly _titleMenu As MenuStrip
    Private ReadOnly btnMinimize As CaptionButton
    Private ReadOnly btnMaximize As CaptionButton
    Private ReadOnly btnClose As CaptionButton
    Private ReadOnly systemMenu As ContextMenuStrip
    Private ReadOnly mnuRestore As ToolStripMenuItem
    Private ReadOnly mnuMove As ToolStripMenuItem
    Private ReadOnly mnuSize As ToolStripMenuItem
    Private ReadOnly mnuMinimize As ToolStripMenuItem
    Private ReadOnly mnuMaximize As ToolStripMenuItem
    Private ReadOnly mnuClose As ToolStripMenuItem

    Private _titleBarHeight As Integer
    Private _captionButtonWidth As Integer
    Private _borderThickness As Integer
    Private _titleBarBackColor As Color
    Private _titleBarInactiveBackColor As Color
    Private _titleTextColor As Color
    Private _titleTextInactiveColor As Color
    Private _captionButtonHoverColor As Color
    Private _captionButtonPressedColor As Color
    Private _closeHoverColor As Color
    Private _closePressedColor As Color
    Private _captionForegroundColor As Color

    Private _iconHitRect As Rectangle = Rectangle.Empty
    Private _updatingLayout As Boolean = False
    Private _isActive As Boolean = True

#End Region

#Region "Constructors"

    Public Sub New()
        MyBase.New()

        _titleBarHeight = LogicalToDeviceUnits(36)
        _captionButtonWidth = LogicalToDeviceUnits(46)
        _borderThickness = LogicalToDeviceUnits(6)

        _titleBarBackColor = Color.FromArgb(248, 249, 250)
        _titleBarInactiveBackColor = Color.FromArgb(240, 240, 240)
        _titleTextColor = Color.FromArgb(32, 32, 32)
        _titleTextInactiveColor = Color.FromArgb(120, 120, 120)
        _captionButtonHoverColor = Color.FromArgb(229, 231, 233)
        _captionButtonPressedColor = Color.FromArgb(211, 214, 218)
        _closeHoverColor = Color.FromArgb(232, 17, 35)
        _closePressedColor = Color.FromArgb(196, 12, 28)
        _captionForegroundColor = Color.FromArgb(60, 60, 60)

        ' 保留标准窗框样式（WS_CAPTION / WS_THICKFRAME / WS_SYSMENU）：
        ' WS_CAPTION 是 DWM 执行最小化/还原动画的必要条件。
        ' 原生标题栏由 WM_NCCALCSIZE + DwmExtendFrameIntoClientArea 隐藏，
        ' 标题栏改由本类自绘，系统阴影与缩放边框仍然存在。
        FormBorderStyle = FormBorderStyle.Sizable
        DoubleBuffered = True
        SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.UserPaint Or ControlStyles.ResizeRedraw, True)

        _titleMenu = New MenuStrip() With {
            .Dock = DockStyle.None,
            .AutoSize = False,
            .GripStyle = ToolStripGripStyle.Hidden,
            .BackColor = Color.Transparent,
            .Margin = Padding.Empty,
            .ShowItemToolTips = True,
            .TabStop = False
        }
        _titleMenu.Renderer = New TitleBarMenuRenderer(Me)
        MainMenuStrip = _titleMenu
        _titleMenu.Dock = DockStyle.None

        btnMinimize = New CaptionButton(Me, CaptionButtonKind.Minimize)
        btnMaximize = New CaptionButton(Me, CaptionButtonKind.Maximize)
        btnClose = New CaptionButton(Me, CaptionButtonKind.Close)

        AddHandler btnMinimize.Click, Sub() WindowState = FormWindowState.Minimized
        AddHandler btnMaximize.Click, Sub() Call ToggleMaximize()
        AddHandler btnClose.Click, Sub() Close()

        mnuRestore = New ToolStripMenuItem("还原(&R)")
        mnuMove = New ToolStripMenuItem("移动(&M)")
        mnuSize = New ToolStripMenuItem("大小(&S)")
        mnuMinimize = New ToolStripMenuItem("最小化(&N)")
        mnuMaximize = New ToolStripMenuItem("最大化(&X)")
        mnuClose = New ToolStripMenuItem("关闭(&C)")

        AddHandler mnuRestore.Click, Sub() Call PostSystemCommand(SC_RESTORE)
        AddHandler mnuMove.Click, Sub() Call PostSystemCommand(SC_MOVE)
        AddHandler mnuSize.Click, Sub() Call PostSystemCommand(SC_SIZE)
        AddHandler mnuMinimize.Click, Sub() Call PostSystemCommand(SC_MINIMIZE)
        AddHandler mnuMaximize.Click, Sub() Call PostSystemCommand(SC_MAXIMIZE)
        AddHandler mnuClose.Click, Sub() Call PostSystemCommand(SC_CLOSE)

        systemMenu = New ContextMenuStrip()
        systemMenu.Items.AddRange(New ToolStripItem() {
            mnuRestore, mnuMove, mnuSize,
            New ToolStripSeparator(),
            mnuMinimize, mnuMaximize,
            New ToolStripSeparator(),
            mnuClose
        })

        Controls.Add(_titleMenu)
        Controls.AddRange(New Control() {btnMinimize, btnMaximize, btnClose})
        ' 让 Dock=Fill / Dock=Bottom 等子控件排在自定义标题栏下方
        Padding = New Padding(0, _titleBarHeight, 0, 0)
    End Sub

#End Region

#Region "Properties"

    ''' <summary>
    ''' The menu strip displayed in the title bar, immediately to the right of the window icon.
    ''' Add <see cref="ToolStripMenuItem"/> objects to <c>TitleMenu.Items</c> in derived forms.
    ''' </summary>
    <Browsable(False)>
    <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
    Public ReadOnly Property TitleMenu As MenuStrip
        Get
            Return _titleMenu
        End Get
    End Property

    <Browsable(True)>
    <Category("Appearance")>
    <Description("Height of the custom title bar in pixels.")>
    Public Property TitleBarHeight As Integer
        Get
            Return _titleBarHeight
        End Get
        Set(value As Integer)
            value = Math.Max(LogicalToDeviceUnits(24), value)
            If _titleBarHeight <> value Then
                _titleBarHeight = value
                Call UpdateTitleBarLayout()
                Call InvalidateTitleBar()
            End If
        End Set
    End Property

    <Browsable(True)>
    <Category("Appearance")>
    <Description("Width of each caption button in pixels.")>
    Public Property CaptionButtonWidth As Integer
        Get
            Return _captionButtonWidth
        End Get
        Set(value As Integer)
            value = Math.Max(LogicalToDeviceUnits(28), value)
            If _captionButtonWidth <> value Then
                _captionButtonWidth = value
                Call UpdateTitleBarLayout()
                Call InvalidateTitleBar()
            End If
        End Set
    End Property

    <Browsable(True)>
    <Category("Appearance")>
    <Description("Thickness of the resizable border in pixels.")>
    Public Property ResizeBorderThickness As Integer
        Get
            Return _borderThickness
        End Get
        Set(value As Integer)
            _borderThickness = Math.Max(LogicalToDeviceUnits(3), value)
        End Set
    End Property

    <Browsable(True)>
    <Category("Appearance")>
    <Description("Background color of the title bar when the form is active.")>
    Public Property TitleBarBackColor As Color
        Get
            Return _titleBarBackColor
        End Get
        Set(value As Color)
            _titleBarBackColor = value
            Call InvalidateTitleBar()
        End Set
    End Property

    <Browsable(True)>
    <Category("Appearance")>
    <Description("Background color of the title bar when the form is inactive.")>
    Public Property TitleBarInactiveBackColor As Color
        Get
            Return _titleBarInactiveBackColor
        End Get
        Set(value As Color)
            _titleBarInactiveBackColor = value
            Call InvalidateTitleBar()
        End Set
    End Property

    <Browsable(True)>
    <Category("Appearance")>
    <Description("Color of the centered title text when the form is active.")>
    Public Property TitleTextColor As Color
        Get
            Return _titleTextColor
        End Get
        Set(value As Color)
            _titleTextColor = value
            Call InvalidateTitleBar()
        End Set
    End Property

    <Browsable(True)>
    <Category("Appearance")>
    <Description("Color of the centered title text when the form is inactive.")>
    Public Property TitleTextInactiveColor As Color
        Get
            Return _titleTextInactiveColor
        End Get
        Set(value As Color)
            _titleTextInactiveColor = value
            Call InvalidateTitleBar()
        End Set
    End Property

    <Browsable(True)>
    <Category("Appearance")>
    <Description("Hover background color of the minimize and maximize buttons.")>
    Public Property CaptionButtonHoverColor As Color
        Get
            Return _captionButtonHoverColor
        End Get
        Set(value As Color)
            _captionButtonHoverColor = value
        End Set
    End Property

    <Browsable(True)>
    <Category("Appearance")>
    <Description("Pressed background color of the minimize and maximize buttons.")>
    Public Property CaptionButtonPressedColor As Color
        Get
            Return _captionButtonPressedColor
        End Get
        Set(value As Color)
            _captionButtonPressedColor = value
        End Set
    End Property

    <Browsable(True)>
    <Category("Appearance")>
    <Description("Hover background color of the close button.")>
    Public Property CloseButtonHoverColor As Color
        Get
            Return _closeHoverColor
        End Get
        Set(value As Color)
            _closeHoverColor = value
        End Set
    End Property

    <Browsable(True)>
    <Category("Appearance")>
    <Description("Pressed background color of the close button.")>
    Public Property CloseButtonPressedColor As Color
        Get
            Return _closePressedColor
        End Get
        Set(value As Color)
            _closePressedColor = value
        End Set
    End Property

    <Browsable(True)>
    <Category("Appearance")>
    <Description("Foreground color of the caption button glyphs.")>
    Public Property CaptionForegroundColor As Color
        Get
            Return _captionForegroundColor
        End Get
        Set(value As Color)
            _captionForegroundColor = value
            btnMinimize.Invalidate()
            btnMaximize.Invalidate()
            btnClose.Invalidate()
        End Set
    End Property

    Friend ReadOnly Property IsTitleBarActive As Boolean
        Get
            Return _isActive
        End Get
    End Property

#End Region

#Region "Layout and painting"

    Public Sub InvalidateTitleBar()
        If IsHandleCreated AndAlso Not IsDisposed AndAlso ClientSize.Width > 0 Then
            Call Invalidate(New Rectangle(0, 0, ClientSize.Width, Math.Min(TitleBarHeight, ClientSize.Height)), False)
        End If

        ' 子控件拥有独立 HWND，必须单独刷新才能与标题栏激活/失焦配色保持同步
        If btnMinimize IsNot Nothing Then
            btnMinimize.Invalidate()
            btnMaximize.Invalidate()
            btnClose.Invalidate()
            _titleMenu.Invalidate()
        End If
    End Sub

    Private Sub UpdateTitleBarLayout()
        If _updatingLayout OrElse IsDisposed OrElse _titleMenu Is Nothing Then Return

        _updatingLayout = True
        Try
            ' 让 Dock=Fill / Dock=Bottom 等子控件排在自定义标题栏下方，而不覆盖标题栏
            If Padding.Top <> TitleBarHeight Then
                Padding = New Padding(Padding.Left, TitleBarHeight, Padding.Right, Padding.Bottom)
            End If

            Dim width As Integer = ClientSize.Width
            Dim hasIcon As Boolean = ShowIcon AndAlso Icon IsNot Nothing
            Dim iconSize As Integer = LogicalToDeviceUnits(16)
            Dim iconPadding As Integer = LogicalToDeviceUnits(10)
            Dim iconLeft As Integer = If(hasIcon, iconPadding, 0)

            Dim hasMenu As Boolean = _titleMenu.Items.Count > 0
            _titleMenu.Visible = hasMenu

            If hasMenu Then
                Dim itemHeight As Integer = 0
                For Each item As ToolStripItem In _titleMenu.Items
                    itemHeight = Math.Max(itemHeight, item.Height)
                Next
                If itemHeight <= 0 Then itemHeight = LogicalToDeviceUnits(22)
                _titleMenu.Padding = New Padding(0, Math.Max(0, (TitleBarHeight - itemHeight) \ 2), 0, 0)

                Dim preferred As Size = _titleMenu.GetPreferredSize(New Size(Math.Max(1, width), TitleBarHeight))
                Dim menuLeft As Integer = iconLeft + If(hasIcon, iconSize + iconPadding, iconPadding)
                Dim maxMenuWidth As Integer = Math.Max(0, width - CaptionButtonsWidth - menuLeft - LogicalToDeviceUnits(4))
                _titleMenu.SetBounds(menuLeft,
                                    0,
                                    Math.Min(preferred.Width, maxMenuWidth),
                                    TitleBarHeight)
            End If

            Dim buttons As New List(Of CaptionButton)()
            If ControlBox Then
                If MinimizeBox Then buttons.Add(btnMinimize)
                If MaximizeBox Then buttons.Add(btnMaximize)
                buttons.Add(btnClose)
            End If

            btnMinimize.Visible = buttons.Contains(btnMinimize)
            btnMaximize.Visible = buttons.Contains(btnMaximize)
            btnClose.Visible = buttons.Contains(btnClose)

            Dim x As Integer = width - buttons.Count * CaptionButtonWidth
            For Each btn As CaptionButton In buttons
                btn.SetBounds(x, 0, CaptionButtonWidth, TitleBarHeight)
                x += CaptionButtonWidth
            Next
        Finally
            _updatingLayout = False
        End Try
    End Sub

    Private ReadOnly Property CaptionButtonsWidth As Integer
        Get
            If Not ControlBox Then Return 0

            Dim count As Integer = 1
            If MinimizeBox Then count += 1
            If MaximizeBox Then count += 1
            Return count * CaptionButtonWidth
        End Get
    End Property

    Protected Overrides Sub OnLayout(e As LayoutEventArgs)
        Call UpdateTitleBarLayout()
        MyBase.OnLayout(e)
    End Sub

    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)

        ' 把 DWM 窗框延伸 1px 进入客户区：原生标题栏不再绘制，
        ' 但系统阴影、圆角与最小化/还原动画继续由系统提供
        Dim frame As New Margins With {
            .LeftWidth = 1, .RightWidth = 1, .TopHeight = 1, .BottomHeight = 1
        }
        Call DwmExtendFrameIntoClientArea(Handle, frame)

        Call UpdateTitleBarLayout()
        Call InvalidateTitleBar()
    End Sub

    Protected Overrides Sub OnTextChanged(e As EventArgs)
        MyBase.OnTextChanged(e)
        Call InvalidateTitleBar()
    End Sub

    Protected Overrides Sub OnActivated(e As EventArgs)
        _isActive = True
        MyBase.OnActivated(e)
        Call InvalidateTitleBar()
    End Sub

    Protected Overrides Sub OnDeactivate(e As EventArgs)
        _isActive = False
        MyBase.OnDeactivate(e)
        Call InvalidateTitleBar()
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.SmoothingMode = SmoothingMode.AntiAlias
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit

        Dim barHeight As Integer = Math.Min(TitleBarHeight, ClientSize.Height)
        Dim active As Boolean = IsTitleBarActive

        Using brush As New SolidBrush(If(active, TitleBarBackColor, TitleBarInactiveBackColor))
            g.FillRectangle(brush, New Rectangle(0, 0, ClientSize.Width, barHeight))
        End Using

        Using pen As New Pen(If(active, Color.FromArgb(220, 224, 228), Color.FromArgb(210, 210, 210)))
            g.DrawLine(pen, 0, barHeight - 1, ClientSize.Width, barHeight - 1)
        End Using

        Dim iconSize As Integer = LogicalToDeviceUnits(16)
        Dim iconPadding As Integer = LogicalToDeviceUnits(10)
        Dim hasIcon As Boolean = ShowIcon AndAlso Icon IsNot Nothing

        If hasIcon Then
            _iconHitRect = New Rectangle(iconPadding, (barHeight - iconSize) \ 2, iconSize, iconSize)
            Using bmp As Bitmap = Icon.ToBitmap()
                g.DrawImage(bmp, _iconHitRect)
            End Using
        Else
            _iconHitRect = Rectangle.Empty
        End If

        Dim menuRight As Integer = If(_titleMenu.Visible, _titleMenu.Right,
                                      If(hasIcon, _iconHitRect.Right + iconPadding, iconPadding))
        Dim buttonsLeft As Integer = ClientSize.Width - CaptionButtonsWidth
        Dim availableWidth As Integer = Math.Max(0, buttonsLeft - menuRight)

        If availableWidth > LogicalToDeviceUnits(16) AndAlso Not String.IsNullOrEmpty(Text) Then
            Dim captionFont As Font = SystemFonts.CaptionFont
            Dim fitted As String = FitText(g, Text, captionFont, availableWidth)
            Dim textWidth As Integer = TextRenderer.MeasureText(g, fitted, captionFont,
                                                                New Size(Integer.MaxValue, Integer.MaxValue),
                                                                TextFormatFlags.NoPadding).Width
            Dim centeredX As Integer = ClientSize.Width \ 2 - textWidth \ 2
            Dim textX As Integer = Math.Max(menuRight, Math.Min(centeredX, buttonsLeft - textWidth))
            If textX < menuRight Then textX = menuRight

            TextRenderer.DrawText(g, fitted, captionFont,
                                  New Rectangle(textX, 0, textWidth, barHeight),
                                  If(active, TitleTextColor, TitleTextInactiveColor),
                                  TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
        End If

        MyBase.OnPaint(e)
    End Sub

    Private Shared Function FitText(g As Graphics, text As String, font As Font, maxWidth As Integer) As String
        Dim flags As TextFormatFlags = TextFormatFlags.NoPadding
        If TextRenderer.MeasureText(g, text, font, New Size(Integer.MaxValue, Integer.MaxValue), flags).Width <= maxWidth Then
            Return text
        End If

        Dim ellipsis As String = "…"
        Dim candidate As String = text
        While candidate.Length > 1 AndAlso
              TextRenderer.MeasureText(g, candidate & ellipsis, font, New Size(Integer.MaxValue, Integer.MaxValue), flags).Width > maxWidth
            candidate = candidate.Substring(0, candidate.Length - 1)
        End While

        Return candidate & ellipsis
    End Function

#End Region

#Region "Window behavior"

    Protected Overrides ReadOnly Property CreateParams As CreateParams
        Get
            Dim cp As CreateParams = MyBase.CreateParams
            cp.Style = cp.Style Or WS_THICKFRAME

            If ControlBox Then
                cp.Style = cp.Style Or WS_SYSMENU

                If MinimizeBox Then cp.Style = cp.Style Or WS_MINIMIZEBOX
                If MaximizeBox Then cp.Style = cp.Style Or WS_MAXIMIZEBOX
            End If

            Return cp
        End Get
    End Property

    Protected Overrides Sub WndProc(ByRef m As Message)
        Select Case m.Msg
            Case WM_NCCALCSIZE
                If m.WParam <> IntPtr.Zero Then
                    ' 客户区覆盖整个窗口（含原标题栏区域），原生标题栏不再显示
                    m.Result = IntPtr.Zero
                    Return
                End If

            Case WM_NCHITTEST
                m.Result = New IntPtr(HitTest(GetMessageScreenPoint(m.LParam)))
                Return

            Case WM_NCLBUTTONDOWN
                If m.WParam.ToInt32() = HTCAPTION AndAlso _iconHitRect.Contains(PointToClient(GetMessageScreenPoint(m.LParam))) Then
                    Call ShowSystemMenu(PointToScreen(New Point(_iconHitRect.Left, _iconHitRect.Bottom)))
                    m.Result = IntPtr.Zero
                    Return
                End If

            Case WM_NCLBUTTONDBLCLK
                If m.WParam.ToInt32() = HTCAPTION Then
                    Dim local As Point = PointToClient(GetMessageScreenPoint(m.LParam))
                    If _iconHitRect.Contains(local) Then
                        Close()
                    ElseIf MaximizeBox AndAlso local.Y < TitleBarHeight Then
                        Call ToggleMaximize()
                    End If
                    m.Result = IntPtr.Zero
                    Return
                End If

            Case WM_GETMINMAXINFO
                Dim mmi As MINMAXINFO = DirectCast(Marshal.PtrToStructure(m.LParam, GetType(MINMAXINFO)), MINMAXINFO)
                Dim workArea As Rectangle = Screen.FromHandle(Handle).WorkingArea
                mmi.ptMaxPosition = New Win32Point(workArea.Left, workArea.Top)
                mmi.ptMaxSize = New Win32Point(workArea.Width, workArea.Height)
                mmi.ptMinTrackSize = New Win32Point(LogicalToDeviceUnits(200), TitleBarHeight + LogicalToDeviceUnits(60))
                Marshal.StructureToPtr(mmi, m.LParam, True)
                m.Result = IntPtr.Zero
                Return
        End Select

        MyBase.WndProc(m)
    End Sub

    Private Function HitTest(screenPoint As Point) As Integer
        Dim local As Point = PointToClient(screenPoint)
        Dim b As Integer = Math.Max(LogicalToDeviceUnits(8), ResizeBorderThickness)
        Dim w As Integer = ClientSize.Width
        Dim h As Integer = ClientSize.Height

        If WindowState <> FormWindowState.Maximized Then
            If local.X < b AndAlso local.Y < b Then Return HTTOPLEFT
            If local.X >= w - b AndAlso local.Y < b Then Return HTTOPRIGHT
            If local.X < b AndAlso local.Y >= h - b Then Return HTBOTTOMLEFT
            If local.X >= w - b AndAlso local.Y >= h - b Then Return HTBOTTOMRIGHT
            If local.Y < b Then Return HTTOP
            If local.Y >= h - b Then Return HTBOTTOM
            If local.X < b Then Return HTLEFT
            If local.X >= w - b Then Return HTRIGHT
        End If

        If local.Y >= 0 AndAlso local.Y < TitleBarHeight AndAlso Not IsOverTitleControl(local) Then
            Return HTCAPTION
        End If

        Return HTCLIENT
    End Function

    Private Function IsOverTitleControl(local As Point) As Boolean
        If _titleMenu.Visible AndAlso _titleMenu.Bounds.Contains(local) Then Return True
        If btnMinimize.Visible AndAlso btnMinimize.Bounds.Contains(local) Then Return True
        If btnMaximize.Visible AndAlso btnMaximize.Bounds.Contains(local) Then Return True
        If btnClose.Visible AndAlso btnClose.Bounds.Contains(local) Then Return True
        Return False
    End Function

    Private Shared Function GetMessageScreenPoint(lParam As IntPtr) As Point
        Dim raw As Integer = lParam.ToInt32()
        Dim x As Integer = raw And &HFFFF
        Dim y As Integer = raw >> 16
        If x > &H7FFF Then x -= &H10000
        Return New Point(x, y)
    End Function

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        If (keyData And Keys.Alt) = Keys.Alt AndAlso (keyData And Keys.KeyCode) = Keys.Space Then
            Dim pos As Point = If(_iconHitRect.IsEmpty,
                                  PointToScreen(New Point(LogicalToDeviceUnits(10), TitleBarHeight)),
                                  PointToScreen(New Point(_iconHitRect.Left, _iconHitRect.Bottom)))
            Call ShowSystemMenu(pos)
            Return True
        End If

        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    Private Sub ToggleMaximize()
        If Not MaximizeBox Then Return
        WindowState = If(WindowState = FormWindowState.Maximized, FormWindowState.Normal, FormWindowState.Maximized)
    End Sub

    Private Sub ShowSystemMenu(position As Point)
        mnuRestore.Enabled = WindowState <> FormWindowState.Normal
        mnuMove.Enabled = WindowState = FormWindowState.Normal
        mnuSize.Enabled = WindowState = FormWindowState.Normal
        mnuMinimize.Enabled = MinimizeBox AndAlso WindowState <> FormWindowState.Minimized
        mnuMaximize.Enabled = MaximizeBox AndAlso WindowState <> FormWindowState.Maximized
        systemMenu.Show(position)
    End Sub

    Private Sub PostSystemCommand(cmd As Integer)
        If Not IsDisposed Then
            Call PostMessage(Handle, WM_SYSCOMMAND, New IntPtr(cmd), IntPtr.Zero)
        End If
    End Sub

#End Region

#Region "CaptionButton"

    Private Enum CaptionButtonKind
        Minimize
        Maximize
        Close
    End Enum

    Private NotInheritable Class CaptionButton
        Inherits Control

        Private ReadOnly owner As TitleBarForm
        Private ReadOnly kind As CaptionButtonKind
        Private hovered As Boolean
        Private pressed As Boolean

        Public Sub New(owner As TitleBarForm, kind As CaptionButtonKind)
            Me.owner = owner
            Me.kind = kind
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.UserPaint Or ControlStyles.OptimizedDoubleBuffer, True)
            SetStyle(ControlStyles.SupportsTransparentBackColor, True)
            SetStyle(ControlStyles.Selectable, False)
            BackColor = Color.Transparent
            TabStop = False
        End Sub

        Private ReadOnly Property IsCloseButton As Boolean
            Get
                Return kind = CaptionButtonKind.Close
            End Get
        End Property

        Protected Overrides Sub OnPaintBackground(e As PaintEventArgs)
            ' 禁止控件默认背景色覆盖标题栏；背景由 OnPaint 按激活状态绘制
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g As Graphics = e.Graphics
            g.SmoothingMode = SmoothingMode.AntiAlias

            Dim hoverColor As Color = If(IsCloseButton, owner.CloseButtonHoverColor, owner.CaptionButtonHoverColor)
            Dim pressColor As Color = If(IsCloseButton, owner.CloseButtonPressedColor, owner.CaptionButtonPressedColor)
            Dim baseColor As Color = If(owner.IsTitleBarActive, owner.TitleBarBackColor, owner.TitleBarInactiveBackColor)
            Dim bg As Color = If(pressed, pressColor, If(hovered, hoverColor, baseColor))
            Dim fore As Color = If(IsCloseButton AndAlso (hovered OrElse pressed), Color.White, owner.CaptionForegroundColor)

            Using brush As New SolidBrush(bg)
                g.FillRectangle(brush, ClientRectangle)
            End Using

            Dim cx As Single = Width / 2.0F
            Dim cy As Single = Height / 2.0F
            Dim size As Single = owner.LogicalToDeviceUnits(10)
            Dim stroke As Single = Math.Max(1.0F, owner.LogicalToDeviceUnits(1))

            Using pen As New Pen(fore, stroke)
                Select Case kind
                    Case CaptionButtonKind.Minimize
                        g.DrawLine(pen, cx - size / 2.0F, cy + size / 2.0F, cx + size / 2.0F, cy + size / 2.0F)

                    Case CaptionButtonKind.Maximize
                        Dim s As Single = size * 0.9F
                        If owner.WindowState = FormWindowState.Maximized Then
                            Dim back As New RectangleF(cx - s / 2.0F - 2.0F, cy - s / 2.0F - 2.0F, s, s)
                            Dim front As New RectangleF(cx - s / 2.0F + 2.0F, cy - s / 2.0F + 2.0F, s, s)
                            g.DrawRectangle(pen, back.X, back.Y, back.Width, back.Height)
                            g.DrawRectangle(pen, front.X, front.Y, front.Width, front.Height)
                        Else
                            g.DrawRectangle(pen, cx - s / 2.0F, cy - s / 2.0F, s, s)
                            Using thickPen As New Pen(fore, stroke * 2.0F)
                                g.DrawLine(thickPen, cx - s / 2.0F, cy - s / 2.0F, cx + s / 2.0F, cy - s / 2.0F)
                            End Using
                        End If

                    Case CaptionButtonKind.Close
                        g.DrawLine(pen, cx - size / 2.0F, cy - size / 2.0F, cx + size / 2.0F, cy + size / 2.0F)
                        g.DrawLine(pen, cx + size / 2.0F, cy - size / 2.0F, cx - size / 2.0F, cy + size / 2.0F)
                End Select
            End Using
        End Sub

        Protected Overrides Sub OnMouseEnter(e As EventArgs)
            hovered = True
            Call Invalidate()
            MyBase.OnMouseEnter(e)
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            hovered = False
            pressed = False
            Call Invalidate()
            MyBase.OnMouseLeave(e)
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            If e.Button = MouseButtons.Left Then
                pressed = True
                Call Invalidate()
            End If
            MyBase.OnMouseDown(e)
        End Sub

        Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
            pressed = False
            Call Invalidate()
            MyBase.OnMouseUp(e)
        End Sub
    End Class

#End Region

#Region "TitleBarMenuRenderer"

    Private NotInheritable Class TitleBarMenuRenderer
        Inherits ToolStripProfessionalRenderer

        Private ReadOnly owner As TitleBarForm

        Public Sub New(owner As TitleBarForm)
            Me.owner = owner
        End Sub

        Protected Overrides Sub OnRenderToolStripBackground(e As ToolStripRenderEventArgs)
            If TypeOf e.ToolStrip Is MenuStrip Then Return
            MyBase.OnRenderToolStripBackground(e)
        End Sub

        Protected Overrides Sub OnRenderToolStripBorder(e As ToolStripRenderEventArgs)
            If TypeOf e.ToolStrip Is MenuStrip Then Return
            MyBase.OnRenderToolStripBorder(e)
        End Sub

        Protected Overrides Sub OnRenderMenuItemBackground(e As ToolStripItemRenderEventArgs)
            If TypeOf e.Item.Owner Is MenuStrip Then
                Dim rect As New Rectangle(Point.Empty, e.Item.Size)
                If e.Item.Pressed Then
                    Using brush As New SolidBrush(owner.CaptionButtonPressedColor)
                        e.Graphics.FillRectangle(brush, rect)
                    End Using
                ElseIf e.Item.Selected Then
                    Using brush As New SolidBrush(owner.CaptionButtonHoverColor)
                        e.Graphics.FillRectangle(brush, rect)
                    End Using
                End If
                Return
            End If

            MyBase.OnRenderMenuItemBackground(e)
        End Sub

        Protected Overrides Sub OnRenderItemText(e As ToolStripItemTextRenderEventArgs)
            If TypeOf e.Item.Owner Is MenuStrip Then
                Dim color As Color = If(owner.IsTitleBarActive, owner.TitleTextColor, owner.TitleTextInactiveColor)
                If Not e.Item.Enabled Then color = Color.Gray
                TextRenderer.DrawText(e.Graphics, e.Text, e.Item.Font, e.TextRectangle, color, e.TextFormat)
                Return
            End If

            MyBase.OnRenderItemText(e)
        End Sub
    End Class

#End Region

End Class
