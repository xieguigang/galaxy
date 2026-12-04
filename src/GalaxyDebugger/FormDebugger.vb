Imports System.Diagnostics
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.IO
Imports Galaxy.Debugger.Reporting
Imports Galaxy.Debugger.Samples

''' <summary>
''' 可视化调试器窗体：左边写 JS 测试脚本，点“运行脚本”即可驱动被测窗体
''' （默认是 <see cref="DemoForm"/>），右边实时预览截图，底部显示通过/失败统计；
''' 一键可以打开 HTML 报告。
''' <para>
''' 该窗体是“人 + LLM Agent”的交互入口：
''' Agent 负责写脚本，人负责点运行并看图，两者共用同一套 <see cref="TestSession"/>。
''' </para>
''' </summary>
Public Class FormDebugger
    Inherits Form

    ' ---------------- 配色（深色开发者控制台风格） ----------------
    Private Shared ReadOnly BgColor As Color = Color.FromArgb(20, 20, 31)
    Private Shared ReadOnly PanelColor As Color = Color.FromArgb(30, 30, 46)
    Private Shared ReadOnly PanelAltColor As Color = Color.FromArgb(37, 37, 56)
    Private Shared ReadOnly LineColor As Color = Color.FromArgb(47, 47, 69)
    Private Shared ReadOnly TextColor As Color = Color.FromArgb(230, 230, 240)
    Private Shared ReadOnly MutedColor As Color = Color.FromArgb(160, 160, 184)
    Private Shared ReadOnly PrimaryColor As Color = Color.FromArgb(108, 92, 231)
    Private Shared ReadOnly AccentColor As Color = Color.FromArgb(0, 184, 217)
    Private Shared ReadOnly SuccessColor As Color = Color.FromArgb(46, 204, 113)
    Private Shared ReadOnly ErrorColor As Color = Color.FromArgb(255, 92, 92)
    Private Shared ReadOnly WarnColor As Color = Color.FromArgb(241, 196, 15)

    Private editor As RichTextBox
    Private editorHost As Panel
    Private gutter As Panel
    Private logView As RichTextBox
    Private preview As PictureBox
    Private shots As ListView
    Private thumbnails As ImageList
    Private btnRun As Button
    Private btnLoadDemo As Button
    Private btnOpenReport As Button
    Private btnOpenShots As Button
    Private lblStatus As Label
    Private lblStats As Label
    Private lblOutput As Label

    Private mainSplit As SplitContainer
    Private codeSplit As SplitContainer

    Private session As TestSession
    Private target As DemoForm
    Private ReadOnly shotPaths As New List(Of String)

    Public Sub New()
        Call BuildUi()
        Call LoadDemoScript()
    End Sub

    ''' <summary>启动调试器窗体（供控制台宿主调用）。</summary>
    Public Shared Function Launch() As Integer
        Call Application.EnableVisualStyles()
        Call Application.SetCompatibleTextRenderingDefault(False)

        Try
            Call Application.SetHighDpiMode(HighDpiMode.SystemAware)
        Catch ex As Exception
            ' 老系统上不支持高 DPI 设置时忽略
        End Try

        Call Application.Run(New FormDebugger())

        Return 0
    End Function

    ' ======================================================================
    '  界面构建
    ' ======================================================================

    Private Sub BuildUi()
        Me.Name = "FormDebugger"
        Me.Text = "Galaxy.Debugger · WinForms UI Test Console"
        Me.ClientSize = New Size(1240, 780)
        Me.MinimumSize = New Size(980, 620)
        Me.StartPosition = FormStartPosition.CenterScreen
        Me.BackColor = BgColor
        Me.ForeColor = TextColor
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.DoubleBuffered = True

        ' ---------------- 工具栏 ----------------
        Dim toolbar As New TableLayoutPanel With {
            .Dock = DockStyle.Top,
            .Height = 56,
            .BackColor = PanelColor,
            .Padding = New Padding(16, 11, 16, 11),
            .ColumnCount = 3,
            .RowCount = 1
        }

        Call toolbar.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 190))
        Call toolbar.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        Call toolbar.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 260))

        Dim brand As New Label With {
            .Text = "GALAXY.DEBUGGER",
            .AutoSize = False,
            .Dock = DockStyle.Fill,
            .TextAlign = ContentAlignment.MiddleLeft,
            .Font = New Font("Segoe UI", 10.0F, FontStyle.Bold),
            .ForeColor = TextColor
        }

        Dim actions As New FlowLayoutPanel With {
            .Dock = DockStyle.Fill,
            .AutoSize = False,
            .WrapContents = False,
            .FlowDirection = FlowDirection.LeftToRight,
            .Padding = New Padding(0, 0, 0, 0),
            .Margin = New Padding(0),
            .BackColor = Color.Transparent
        }

        btnRun = CreateButton("▶  运行脚本", 140, PrimaryColor)
        btnLoadDemo = CreateButton("载入示例", 100, PanelAltColor)
        btnOpenReport = CreateButton("打开报告", 100, PanelAltColor)
        btnOpenShots = CreateButton("截图目录", 100, PanelAltColor)

        Call actions.Controls.Add(btnRun)
        Call actions.Controls.Add(btnLoadDemo)
        Call actions.Controls.Add(btnOpenReport)
        Call actions.Controls.Add(btnOpenShots)

        Dim hint As New Label With {
            .Text = "被测窗体：DemoForm（已自动打开）",
            .Dock = DockStyle.Fill,
            .AutoSize = False,
            .TextAlign = ContentAlignment.MiddleRight,
            .ForeColor = MutedColor
        }

        Call toolbar.Controls.Add(brand, 0, 0)
        Call toolbar.Controls.Add(actions, 1, 0)
        Call toolbar.Controls.Add(hint, 2, 0)

        ' ---------------- 状态栏 ----------------
        Dim statusBar As New TableLayoutPanel With {
            .Dock = DockStyle.Bottom,
            .Height = 30,
            .BackColor = PanelColor,
            .Padding = New Padding(16, 0, 16, 0),
            .ColumnCount = 3,
            .RowCount = 1
        }

        Call statusBar.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 110))
        Call statusBar.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        Call statusBar.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 330))

        lblStatus = New Label With {
            .Text = "READY",
            .Dock = DockStyle.Fill,
            .AutoSize = False,
            .TextAlign = ContentAlignment.MiddleLeft,
            .Font = New Font("Segoe UI", 8.5F, FontStyle.Bold),
            .ForeColor = AccentColor
        }

        lblOutput = New Label With {
            .Text = "",
            .Dock = DockStyle.Fill,
            .AutoSize = False,
            .TextAlign = ContentAlignment.MiddleLeft,
            .Padding = New Padding(16, 0, 0, 0),
            .ForeColor = MutedColor,
            .AutoEllipsis = True
        }

        lblStats = New Label With {
            .Text = "-",
            .Dock = DockStyle.Fill,
            .AutoSize = False,
            .TextAlign = ContentAlignment.MiddleRight,
            .ForeColor = MutedColor
        }

        Call statusBar.Controls.Add(lblStatus, 0, 0)
        Call statusBar.Controls.Add(lblOutput, 1, 0)
        Call statusBar.Controls.Add(lblStats, 2, 0)

        ' ---------------- 主体：左右分栏 ----------------
        ' 注意：SplitContainer 的 Panel1MinSize / Panel2MinSize 不能在控件还没拿到
        ' 实际尺寸时设置（默认宽度 150 会直接抛 InvalidOperationException），
        ' 因此这里先只建结构，等窗体显示后再在 ApplyLayout 里设置。
        Dim split As New SplitContainer With {
            .Dock = DockStyle.Fill,
            .Orientation = Orientation.Vertical,
            .SplitterWidth = 6,
            .BackColor = BgColor
        }

        Dim leftSplit As New SplitContainer With {
            .Dock = DockStyle.Fill,
            .Orientation = Orientation.Horizontal,
            .SplitterWidth = 6,
            .BackColor = BgColor
        }

        mainSplit = split
        codeSplit = leftSplit

        ' 脚本编辑区
        Dim editorHeader = CreateSectionHeader("SCRIPT · editor.js")
        editorHost = New Panel With {.Dock = DockStyle.Fill, .BackColor = PanelColor}

        gutter = New Panel With {
            .Dock = DockStyle.Left,
            .Width = 48,
            .BackColor = PanelColor
        }
        gutter.Font = New Font("Consolas", 8.5F)

        editor = New RichTextBox With {
            .Dock = DockStyle.Fill,
            .BorderStyle = BorderStyle.None,
            .BackColor = PanelAltColor,
            .ForeColor = TextColor,
            .Font = New Font("Consolas", 10.5F),
            .WordWrap = False,
            .AcceptsTab = True,
            .DetectUrls = False,
            .ScrollBars = RichTextBoxScrollBars.Both,
            .HideSelection = False,
            .Text = ""
        }

        Call editorHost.Controls.Add(editor)
        Call editorHost.Controls.Add(gutter)
        Call leftSplit.Panel1.Controls.Add(editorHost)
        Call leftSplit.Panel1.Controls.Add(editorHeader)

        ' 日志输出区
        Dim logHeader = CreateSectionHeader("OUTPUT")
        logView = New RichTextBox With {
            .Dock = DockStyle.Fill,
            .BorderStyle = BorderStyle.None,
            .BackColor = BgColor,
            .ForeColor = MutedColor,
            .Font = New Font("Consolas", 9.0F),
            .ReadOnly = True,
            .WordWrap = False,
            .ScrollBars = RichTextBoxScrollBars.Both,
            .DetectUrls = False
        }

        Call leftSplit.Panel2.Controls.Add(logView)
        Call leftSplit.Panel2.Controls.Add(logHeader)

        Call split.Panel1.Controls.Add(leftSplit)

        ' 截图预览区
        Dim shotHeader = CreateSectionHeader("SCREENSHOT")
        Dim previewHost As New Panel With {
            .Dock = DockStyle.Fill,
            .Padding = New Padding(12),
            .BackColor = PanelColor
        }

        preview = New PictureBox With {
            .Dock = DockStyle.Fill,
            .SizeMode = PictureBoxSizeMode.Zoom,
            .BackColor = Color.FromArgb(13, 13, 21)
        }

        Call previewHost.Controls.Add(preview)

        thumbnails = New ImageList With {
            .ImageSize = New Size(96, 72),
            .ColorDepth = ColorDepth.Depth24Bit
        }

        shots = New ListView With {
            .Dock = DockStyle.Bottom,
            .Height = 168,
            .View = View.LargeIcon,
            .LargeImageList = thumbnails,
            .BackColor = PanelAltColor,
            .ForeColor = TextColor,
            .BorderStyle = BorderStyle.None,
            .MultiSelect = False,
            .HideSelection = False,
            .ShowItemToolTips = True
        }

        Call split.Panel2.Controls.Add(previewHost)
        Call split.Panel2.Controls.Add(shots)
        Call split.Panel2.Controls.Add(shotHeader)

        Call Me.Controls.Add(split)
        Call Me.Controls.Add(statusBar)
        Call Me.Controls.Add(toolbar)

        ' ---------------- 事件 ----------------
        AddHandler btnRun.Click, AddressOf OnRun
        AddHandler btnLoadDemo.Click, AddressOf OnLoadDemo
        AddHandler btnOpenReport.Click, AddressOf OnOpenReport
        AddHandler btnOpenShots.Click, AddressOf OnOpenShots
        AddHandler editor.TextChanged, Sub() gutter.Invalidate()
        AddHandler editor.VScroll, Sub() gutter.Invalidate()
        AddHandler editor.Resize, Sub() gutter.Invalidate()
        AddHandler gutter.Paint, AddressOf RenderGutter
        AddHandler shots.SelectedIndexChanged, AddressOf OnShotSelected
        AddHandler shots.ItemActivate, AddressOf OnShotActivated
        AddHandler preview.DoubleClick, AddressOf OnPreviewDoubleClick
        AddHandler Me.Shown, AddressOf OnFormShown
    End Sub

    Private Function CreateSectionHeader(text As String) As Panel
        Dim header As New Panel With {
            .Dock = DockStyle.Top,
            .Height = 30,
            .BackColor = PanelColor,
            .Padding = New Padding(12, 0, 12, 0)
        }

        Dim label As New Label With {
            .Text = text,
            .Dock = DockStyle.Fill,
            .TextAlign = ContentAlignment.MiddleLeft,
            .ForeColor = MutedColor,
            .Font = New Font("Segoe UI", 8.0F, FontStyle.Bold)
        }

        Call header.Controls.Add(label)

        Return header
    End Function

    Private Function CreateButton(text As String, width As Integer, backColor As Color) As Button
        Dim button As New Button With {
            .Text = text,
            .Width = width,
            .Height = 34,
            .Margin = New Padding(0, 0, 8, 0),
            .FlatStyle = FlatStyle.Flat,
            .BackColor = backColor,
            .ForeColor = TextColor,
            .Font = New Font("Segoe UI", 9.0F, FontStyle.Bold),
            .Cursor = Cursors.Hand,
            .TextAlign = ContentAlignment.MiddleCenter
        }

        button.FlatAppearance.BorderSize = 0
        button.FlatAppearance.MouseOverBackColor = Lighten(backColor, 0.12F)
        button.FlatAppearance.MouseDownBackColor = Lighten(backColor, -0.12F)

        Return button
    End Function

    Private Shared Function Lighten(color As Color, factor As Single) As Color
        Dim adjust As Integer = CInt(255 * factor)
        Dim r = Math.Max(0, Math.Min(255, color.R + adjust))
        Dim g = Math.Max(0, Math.Min(255, color.G + adjust))
        Dim b = Math.Max(0, Math.Min(255, color.B + adjust))

        Return Color.FromArgb(color.A, r, g, b)
    End Function

    ' ======================================================================
    '  生命周期
    ' ======================================================================

    Private Sub OnFormShown(sender As Object, e As EventArgs)
        Call ApplyLayout()
        Call EnsureTarget()

        Call AppendLog("info", "调试器已就绪：被测窗体 DemoForm 已打开。")
        Call AppendLog("info", "编辑左侧脚本后点击左上角的运行按钮，截图会出现在右侧并写入 HTML 报告。")

        Call editor.Focus()
    End Sub

    ''' <summary>窗体尺寸确定之后再设置分栏最小尺寸与初始比例。</summary>
    Private Sub ApplyLayout()
        Try
            mainSplit.Panel1MinSize = 460
            mainSplit.Panel2MinSize = 340
            mainSplit.SplitterDistance = Math.Max(mainSplit.Panel1MinSize,
                                                  CInt(mainSplit.Width * 0.58))

            codeSplit.Panel1MinSize = 220
            codeSplit.Panel2MinSize = 140
            codeSplit.SplitterDistance = Math.Max(codeSplit.Panel1MinSize,
                                                  CInt(codeSplit.Height * 0.62))
        Catch ex As Exception
            ' 尺寸尚未就绪时保留默认布局
        End Try
    End Sub

    Private Sub EnsureTarget()
        If target IsNot Nothing AndAlso Not target.IsDisposed Then
            Return
        End If

        target = New DemoForm()
        Call target.Show()
        Call target.BringToFront()
        Call Application.DoEvents()
    End Sub

    Private Sub LoadDemoScript()
        Call editor.Clear()
        Call editor.AppendText(SampleScripts.DemoScript())

        editor.SelectionStart = 0
        editor.SelectionLength = 0
    End Sub

    Private Sub OnLoadDemo(sender As Object, e As EventArgs)
        Call LoadDemoScript()
        Call AppendLog("info", "已载入内置示例脚本 demo.js。")
    End Sub

    ' ======================================================================
    '  运行
    ' ======================================================================

    Private Sub OnRun(sender As Object, e As EventArgs)
        If session IsNot Nothing AndAlso session.IsRunning Then
            Return
        End If

        Try
            Call EnsureTarget()

            Dim outputDir = Path.Combine(AppContext.BaseDirectory,
                                         "galaxy-debugger-report",
                                         "ui_" & Date.Now.ToString("yyyyMMdd_HHmmss"))
            Dim newSession As New TestSession(target, outputDir)

            AddHandler newSession.LogWritten, AddressOf OnSessionLog
            AddHandler newSession.Captured, AddressOf OnSessionCaptured
            AddHandler newSession.Finished, AddressOf OnSessionFinished

            session = newSession

            Call shots.Items.Clear()
            Call thumbnails.Images.Clear()
            Call shotPaths.Clear()

            Dim old = preview.Image
            preview.Image = Nothing

            If old IsNot Nothing Then
                old.Dispose()
            End If

            Call logView.Clear()

            btnRun.Enabled = False
            btnRun.Text = "运行中…"
            lblStatus.Text = "RUNNING"
            lblStatus.ForeColor = WarnColor

            Call Application.DoEvents()

            Call AppendLog("info", $"开始执行脚本 · 输出目录：{outputDir}")

            Dim ok = session.RunScript(editor.Text, "editor.js")

            If ok Then
                Call AppendLog("info", "脚本执行完成。")
            Else
                Call AppendLog("error", "脚本执行结束于错误：" & If(session.ScriptHost.LastError, "未知错误"))
            End If
        Catch ex As Exception
            Call AppendLog("error", "运行脚本时发生宿主异常：" & ex.Message)
        Finally
            btnRun.Enabled = True
            btnRun.Text = "▶  运行脚本"
            Call UpdateStatus(If(session Is Nothing, Nothing, session.Report))
        End Try
    End Sub

    Private Sub OnSessionLog(level As String, text As String)
        Call AppendLog(level, text)
    End Sub

    Private Sub OnSessionFinished(report As TestReport)
        Call UpdateStatus(report)
    End Sub

    Private Sub UpdateStatus(report As TestReport)
        If report Is Nothing Then
            lblStatus.Text = "READY"
            lblStatus.ForeColor = AccentColor
            lblStats.Text = "-"
            Return
        End If

        lblStatus.Text = If(report.Succeeded, "PASSED", "FAILED")
        lblStatus.ForeColor = If(report.Succeeded, SuccessColor, ErrorColor)
        lblStats.Text = $"{report.Passed} / {report.Total} passed · {report.Failed} failed · {report.DurationText}"
        lblOutput.Text = report.OutputDirectory
    End Sub

    ' ======================================================================
    '  截图
    ' ======================================================================

    Private Sub OnSessionCaptured(filePath As String)
        If String.IsNullOrEmpty(filePath) OrElse Not File.Exists(filePath) Then
            Return
        End If

        Try
            Dim thumb = LoadThumbnail(filePath)

            Call thumbnails.Images.Add(thumb)
            shotPaths.Add(filePath)

            Dim item As New ListViewItem(Path.GetFileNameWithoutExtension(filePath), thumbnails.Images.Count - 1) With {
                .Tag = filePath,
                .ToolTipText = filePath
            }

            Call shots.Items.Add(item)

            If shots.Items.Count > 0 Then
                shots.Items(shots.Items.Count - 1).Selected = True
            End If

            Call ShowPreview(filePath)
        Catch ex As Exception
            Call AppendLog("warn", "截图预览失败：" & ex.Message)
        End Try
    End Sub

    Private Shared Function LoadThumbnail(filePath As String) As Image
        Using source = Image.FromStream(New MemoryStream(File.ReadAllBytes(filePath)))
            Dim thumb As New Bitmap(96, 72)

            Using g = Graphics.FromImage(thumb)
                Call g.Clear(Color.FromArgb(20, 20, 31))

                Dim scale = Math.Min(96.0R / source.Width, 72.0R / source.Height)
                Dim width = Math.Max(1, CInt(source.Width * scale))
                Dim height = Math.Max(1, CInt(source.Height * scale))

                g.InterpolationMode = InterpolationMode.HighQualityBicubic
                Call g.DrawImage(source, New Rectangle((96 - width) \ 2, (72 - height) \ 2, width, height))
            End Using

            Return thumb
        End Using
    End Function

    Private Sub ShowPreview(filePath As String)
        Try
            Using stream As New MemoryStream(File.ReadAllBytes(filePath))
                Dim bitmap As New Bitmap(Drawing.Image.FromStream(stream))
                Dim old = preview.Image

                preview.Image = bitmap

                If old IsNot Nothing Then
                    old.Dispose()
                End If
            End Using
        Catch ex As Exception
            Call AppendLog("warn", "载入截图失败：" & ex.Message)
        End Try
    End Sub

    Private Sub OnShotSelected(sender As Object, e As EventArgs)
        If shots.SelectedItems.Count = 0 Then
            Return
        End If

        Dim item = shots.SelectedItems(0)
        Dim filePath = TryCast(item.Tag, String)

        If Not String.IsNullOrEmpty(filePath) Then
            Call ShowPreview(filePath)
        End If
    End Sub

    Private Sub OnShotActivated(sender As Object, e As EventArgs)
        If shots.SelectedItems.Count = 0 Then
            Return
        End If

        Dim filePath = TryCast(shots.SelectedItems(0).Tag, String)

        If Not String.IsNullOrEmpty(filePath) Then
            Call OpenWithShell(filePath)
        End If
    End Sub

    Private Sub OnPreviewDoubleClick(sender As Object, e As EventArgs)
        If shots.SelectedItems.Count = 0 Then
            Return
        End If

        Dim filePath = TryCast(shots.SelectedItems(0).Tag, String)

        If Not String.IsNullOrEmpty(filePath) Then
            Call OpenWithShell(filePath)
        End If
    End Sub

    ' ======================================================================
    '  报告 / 目录
    ' ======================================================================

    Private Sub OnOpenReport(sender As Object, e As EventArgs)
        If session Is Nothing Then
            Call AppendLog("warn", "还没有运行过脚本，暂时没有报告。")
            Return
        End If

        If Not File.Exists(session.ReportPath) Then
            Call AppendLog("warn", "报告文件尚未生成：" & session.ReportPath)
            Return
        End If

        Call OpenWithShell(session.ReportPath)
    End Sub

    Private Sub OnOpenShots(sender As Object, e As EventArgs)
        If session Is Nothing Then
            Call AppendLog("warn", "还没有截图目录，请先运行一次脚本。")
            Return
        End If

        If Directory.Exists(session.ScreenshotDirectory) Then
            Call OpenWithShell(session.ScreenshotDirectory)
        Else
            Call AppendLog("warn", "截图目录不存在：" & session.ScreenshotDirectory)
        End If
    End Sub

    Private Shared Sub OpenWithShell(target As String)
        Try
            Call Process.Start(New ProcessStartInfo(target) With {.UseShellExecute = True})
        Catch ex As Exception
            ' 没有默认打开程序时静默失败
        End Try
    End Sub

    ' ======================================================================
    '  日志与行号
    ' ======================================================================

    Private Sub AppendLog(level As String, text As String)
        Dim color As Color

        Select Case If(level, "log").ToLowerInvariant()
            Case "error" : color = ErrorColor
            Case "warn", "warning" : color = WarnColor
            Case "info" : color = AccentColor
            Case Else : color = TextColor
        End Select

        logView.SelectionStart = logView.TextLength
        logView.SelectionLength = 0
        logView.SelectionColor = color
        Call logView.AppendText($"[{Date.Now.ToString("HH:mm:ss")}] {text}{Environment.NewLine}")
        logView.SelectionColor = TextColor
        Call logView.ScrollToCaret()
    End Sub

    Private Sub RenderGutter(sender As Object, e As PaintEventArgs)
        Dim g = e.Graphics

        Call g.Clear(PanelColor)

        If editor Is Nothing Then
            Return
        End If

        Dim firstIndex = editor.GetCharIndexFromPosition(New Point(0, 0))
        Dim firstLine = editor.GetLineFromCharIndex(firstIndex)
        Dim lineHeight = editor.Font.Height
        Dim y As Single = 2.0F
        Dim line = firstLine

        Using brush As New SolidBrush(Color.FromArgb(104, 104, 132))
            While y < gutter.Height
                Dim label = (line + 1).ToString()
                Dim size = g.MeasureString(label, gutter.Font)

                Call g.DrawString(label, gutter.Font, brush, gutter.Width - size.Width - 8, y)

                y += lineHeight
                line += 1
            End While
        End Using
    End Sub

End Class
