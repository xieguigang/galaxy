Namespace Samples

    ''' <summary>
    ''' 示例被测窗体：完全用代码构建（不依赖 Designer / resx），包含按钮、文本框、
    ''' 下拉框、复选框、列表、选项卡等常见控件，供示例 JS 脚本演示查找、交互、
    ''' 断言与截图。
    ''' <para>
    ''' 控件命名保持稳定（<c>txtName</c> / <c>btnSubmit</c> / <c>lblResult</c> ...），
    ''' 脚本里可以直接按名称路径定位。
    ''' </para>
    ''' </summary>
    Public Class DemoForm
        Inherits Form

        ' 主题色（与测试报告保持一致的深色开发者风格）
        Private Shared ReadOnly BackgroundColor As Color = Color.FromArgb(30, 30, 46)
        Private Shared ReadOnly PanelColor As Color = Color.FromArgb(37, 37, 56)
        Private Shared ReadOnly BorderColor As Color = Color.FromArgb(47, 47, 69)
        Private Shared ReadOnly TextColor As Color = Color.FromArgb(230, 230, 240)
        Private Shared ReadOnly MutedColor As Color = Color.FromArgb(160, 160, 184)
        Private Shared ReadOnly PrimaryColor As Color = Color.FromArgb(108, 92, 231)
        Private Shared ReadOnly SuccessColor As Color = Color.FromArgb(46, 204, 113)
        Private Shared ReadOnly ErrorColor As Color = Color.FromArgb(255, 92, 92)

        Private txtName As TextBox
        Private cboType As ComboBox
        Private chkUrgent As CheckBox
        Private btnSubmit As Button
        Private btnReset As Button
        Private lblResult As Label
        Private listLog As ListBox
        Private tabInfo As TabControl
        Private lblSummary As Label
        Private lblDetail As Label
        Private lblFooter As Label

        Public Sub New()
            Call InitializeComponent()

            ' 代码构建的界面里控件树已经就绪，这里再挂接事件
            AddHandler btnSubmit.Click, AddressOf OnSubmit
            AddHandler btnReset.Click, AddressOf OnReset
        End Sub

        Private Sub InitializeComponent()
            Call Me.SuspendLayout()

            Me.Name = "DemoForm"
            Me.Text = "Galaxy.Debugger · Demo Target"
            Me.ClientSize = New Size(760, 480)
            Me.StartPosition = FormStartPosition.CenterScreen
            Me.BackColor = BackgroundColor
            Me.ForeColor = TextColor
            Me.Font = New Font("Segoe UI", 9.0F)
            Me.FormBorderStyle = FormBorderStyle.FixedSingle
            Me.MaximizeBox = False
            Me.DoubleBuffered = True

            Dim lblTitle As New Label With {
                .Name = "lblTitle",
                .Text = "Galaxy.Debugger · Demo Target",
                .Location = New Point(24, 18),
                .AutoSize = True,
                .Font = New Font("Segoe UI", 15.0F, FontStyle.Bold),
                .ForeColor = TextColor
            }

            Dim lblSubtitle As New Label With {
                .Name = "lblSubtitle",
                .Text = "用于演示 LLM Agent 的 WinForms 自动化测试",
                .Location = New Point(26, 52),
                .AutoSize = True,
                .ForeColor = MutedColor
            }

            ' ---------------- 左侧：输入区 ----------------
            Dim panel1 As New Panel With {
                .Name = "panel1",
                .Location = New Point(24, 86),
                .Size = New Size(340, 300),
                .BackColor = PanelColor,
                .BorderStyle = BorderStyle.FixedSingle
            }

            Dim lblName As New Label With {
                .Name = "lblName",
                .Text = "姓名",
                .Location = New Point(16, 16),
                .AutoSize = True,
                .ForeColor = MutedColor
            }

            txtName = New TextBox With {
                .Name = "txtName",
                .Location = New Point(16, 38),
                .Size = New Size(300, 24),
                .BackColor = Color.FromArgb(20, 20, 31),
                .ForeColor = TextColor,
                .BorderStyle = BorderStyle.FixedSingle,
                .Text = ""
            }

            Dim lblType As New Label With {
                .Name = "lblType",
                .Text = "类型",
                .Location = New Point(16, 76),
                .AutoSize = True,
                .ForeColor = MutedColor
            }

            cboType = New ComboBox With {
                .Name = "cboType",
                .Location = New Point(16, 98),
                .Size = New Size(300, 24),
                .DropDownStyle = ComboBoxStyle.DropDownList,
                .BackColor = Color.FromArgb(20, 20, 31),
                .ForeColor = TextColor,
                .FlatStyle = FlatStyle.Flat
            }

            Call cboType.Items.AddRange(New Object() {"标准", "加急", "内部"})
            cboType.SelectedIndex = 0

            chkUrgent = New CheckBox With {
                .Name = "chkUrgent",
                .Text = "加急处理",
                .Location = New Point(16, 138),
                .AutoSize = True,
                .ForeColor = TextColor
            }

            btnSubmit = New Button With {
                .Name = "btnSubmit",
                .Text = "提交",
                .Location = New Point(16, 176),
                .Size = New Size(140, 34),
                .BackColor = PrimaryColor,
                .ForeColor = Color.White,
                .FlatStyle = FlatStyle.Flat
            }

            btnSubmit.FlatAppearance.BorderSize = 0

            btnReset = New Button With {
                .Name = "btnReset",
                .Text = "重置",
                .Location = New Point(176, 176),
                .Size = New Size(140, 34),
                .BackColor = Color.FromArgb(47, 47, 69),
                .ForeColor = TextColor,
                .FlatStyle = FlatStyle.Flat
            }

            btnReset.FlatAppearance.BorderSize = 0

            lblResult = New Label With {
                .Name = "lblResult",
                .Text = "",
                .Location = New Point(16, 226),
                .Size = New Size(300, 54),
                .ForeColor = SuccessColor,
                .Font = New Font("Segoe UI", 9.5F, FontStyle.Bold)
            }

            Call panel1.Controls.Add(lblName)
            Call panel1.Controls.Add(txtName)
            Call panel1.Controls.Add(lblType)
            Call panel1.Controls.Add(cboType)
            Call panel1.Controls.Add(chkUrgent)
            Call panel1.Controls.Add(btnSubmit)
            Call panel1.Controls.Add(btnReset)
            Call panel1.Controls.Add(lblResult)

            ' ---------------- 右侧：结果区 ----------------
            Dim panel2 As New Panel With {
                .Name = "panel2",
                .Location = New Point(384, 86),
                .Size = New Size(352, 300),
                .BackColor = PanelColor,
                .BorderStyle = BorderStyle.FixedSingle
            }

            Dim lblLog As New Label With {
                .Name = "lblLog",
                .Text = "操作日志",
                .Location = New Point(16, 16),
                .AutoSize = True,
                .ForeColor = MutedColor
            }

            listLog = New ListBox With {
                .Name = "listLog",
                .Location = New Point(16, 38),
                .Size = New Size(316, 130),
                .BackColor = Color.FromArgb(20, 20, 31),
                .ForeColor = TextColor,
                .BorderStyle = BorderStyle.FixedSingle,
                .IntegralHeight = False
            }

            tabInfo = New TabControl With {
                .Name = "tabInfo",
                .Location = New Point(16, 182),
                .Size = New Size(316, 100)
            }

            Dim pageSummary As New TabPage("摘要")
            Dim pageDetail As New TabPage("详细")

            pageSummary.Name = "pageSummary"
            pageSummary.BackColor = PanelColor
            pageDetail.Name = "pageDetail"
            pageDetail.BackColor = PanelColor

            lblSummary = New Label With {
                .Name = "lblSummary",
                .Text = "等待提交…",
                .Location = New Point(12, 14),
                .Size = New Size(280, 40),
                .ForeColor = TextColor
            }

            lblDetail = New Label With {
                .Name = "lblDetail",
                .Text = "提交后这里会显示详细说明。",
                .Location = New Point(12, 14),
                .Size = New Size(280, 40),
                .ForeColor = MutedColor
            }

            Call pageSummary.Controls.Add(lblSummary)
            Call pageDetail.Controls.Add(lblDetail)
            Call tabInfo.TabPages.Add(pageSummary)
            Call tabInfo.TabPages.Add(pageDetail)

            Call panel2.Controls.Add(lblLog)
            Call panel2.Controls.Add(listLog)
            Call panel2.Controls.Add(tabInfo)

            lblFooter = New Label With {
                .Name = "lblFooter",
                .Text = "提交次数：0",
                .Location = New Point(26, 400),
                .AutoSize = True,
                .ForeColor = MutedColor
            }

            Call Me.Controls.Add(lblTitle)
            Call Me.Controls.Add(lblSubtitle)
            Call Me.Controls.Add(panel1)
            Call Me.Controls.Add(panel2)
            Call Me.Controls.Add(lblFooter)

            Call Me.ResumeLayout(performLayout:=False)
        End Sub

        ' ======================================================================
        '  行为
        ' ======================================================================

        Private Sub OnSubmit(sender As Object, e As EventArgs)
            Dim name = txtName.Text.Trim()

            If name.Length = 0 Then
                lblResult.ForeColor = ErrorColor
                lblResult.Text = "错误：请填写姓名"
                Return
            End If

            Dim urgent = If(chkUrgent.Checked, "加急", "普通")
            Dim kind = If(cboType.SelectedIndex >= 0, cboType.Text, "未选择")

            lblResult.ForeColor = SuccessColor
            lblResult.Text = $"提交成功：{name} / {urgent}"
            lblSummary.Text = $"姓名：{name}{vbCrLf}类型：{kind} / {urgent}"
            lblDetail.Text = $"提交时间：{Date.Now.ToString("yyyy-MM-dd HH:mm:ss")}"

            Call listLog.Items.Add($"[{Date.Now.ToString("HH:mm:ss")}] {name}（{kind}，{urgent}）")
            lblFooter.Text = $"提交次数：{listLog.Items.Count}"
        End Sub

        Private Sub OnReset(sender As Object, e As EventArgs)
            txtName.Clear()
            cboType.SelectedIndex = 0
            chkUrgent.Checked = False
            lblResult.Text = ""
            lblSummary.Text = "等待提交…"
            lblDetail.Text = "提交后这里会显示详细说明。"
            listLog.Items.Clear()
            lblFooter.Text = "提交次数：0"
        End Sub

    End Class

End Namespace
