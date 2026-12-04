Imports System.IO
Imports System.Reflection
Imports System.Text

Namespace Samples

    ''' <summary>
    ''' 内置示例脚本的读取入口：示例 <c>demo.js</c> 以嵌入资源的形式随程序集发布，
    ''' 因此调试器窗体与控制台宿主都可以在没有任何外部文件的情况下跑通一次完整测试。
    ''' </summary>
    Public Module SampleScripts

        ''' <summary>示例脚本的资源名（在 vbproj 中用 LogicalName 固定）。</summary>
        Public Const DemoResource As String = "Galaxy.Debugger.Samples.demo.js"

        ''' <summary>读取内置 <c>demo.js</c> 的源码。</summary>
        Public Function DemoScript() As String
            Return ReadResource(DemoResource)
        End Function

        ''' <summary>读取任意嵌入资源为文本。</summary>
        Public Function ReadResource(resourceName As String) As String
            Dim assembly = GetType(SampleScripts).Assembly

            Using stream As Stream = assembly.GetManifestResourceStream(resourceName)
                If stream Is Nothing Then
                    Return ""
                End If

                Using reader As New StreamReader(stream, Encoding.UTF8)
                    Return reader.ReadToEnd()
                End Using
            End Using
        End Function

        ''' <summary>列出程序集内全部嵌入资源名（资源名对不上时用于排查）。</summary>
        Public Function ResourceNames() As String()
            Return GetType(SampleScripts).Assembly.GetManifestResourceNames()
        End Function

        ''' <summary>
        ''' 把内置示例脚本写到磁盘，返回文件路径；若目标目录已存在同名文件则覆盖。
        ''' </summary>
        Public Function SaveDemoScript(folder As String, Optional fileName As String = "demo.js") As String
            If String.IsNullOrEmpty(folder) Then
                Throw New ArgumentNullException(NameOf(folder))
            End If

            If Not Directory.Exists(folder) Then
                Call Directory.CreateDirectory(folder)
            End If

            Dim filePath = Path.Combine(folder, fileName)

            Call File.WriteAllText(filePath, DemoScript(), New UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))

            Return Path.GetFullPath(filePath)
        End Function

    End Module

End Namespace
