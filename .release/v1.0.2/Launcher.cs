using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("声轨工坊")]
[assembly: AssemblyDescription("本地音轨提取与 AI 人声分离")]
[assembly: AssemblyCompany("云汐予")]
[assembly: AssemblyProduct("声轨工坊")]
[assembly: AssemblyCopyright("© 2026 云汐予")]
[assembly: AssemblyVersion("1.0.2.0")]
[assembly: AssemblyFileVersion("1.0.2.0")]

static class Program
{
    private const string BuildTag = "88C4213E3D3CC1C8EBEA2EA817749E21D1E7CDDEC75B2F0577DA8B2DF374988E";
    private const string ResourceName = "StemStudioAppHtml";
    private const string AppFileName = "音频人声分离器.html";
    private const string DefaultGpuMode = "high-performance";
    private const string GpuModeFileName = "gpu-mode.txt";

    private static string gpuModePath;
    private static string pendingGpuMode;

    [STAThread]
    static int Main(string[] args)
    {
        Mutex instanceMutex = null;
        bool ownsMutex = false;
        LauncherServer server = null;
        Process edgeProcess = null;
        try
        {
            bool createdNew;
            instanceMutex = new Mutex(true, "Local\\StemStudioLauncher", out createdNew);
            ownsMutex = createdNew;
            if (!createdNew)
            {
                MessageBox.Show(
                    "声轨工坊已在运行。\r\n\r\nStem Studio is already running.",
                    "声轨工坊",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return 0;
            }

            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string root = Path.Combine(local, "StemStudio");
            string htmlPath = Path.Combine(root, AppFileName);
            string markerPath = htmlPath + ".build";
            Directory.CreateDirectory(root);
            EnsureHtml(htmlPath, markerPath);
            gpuModePath = Path.Combine(root, GpuModeFileName);

            string profile = Path.Combine(root, "EdgeProfile");
            Directory.CreateDirectory(profile);

            string edge = FindEdge();
            if (edge == null)
            {
                MessageBox.Show(
                    "没有找到 Microsoft Edge。\r\n\r\n请确认已安装 Microsoft Edge 后重试。",
                    "声轨工坊",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return 1;
            }

            string currentGpuMode = ReadGpuMode(gpuModePath);
            CloseExistingEdgeProfiles();
            server = new LauncherServer();
            server.GpuSwitchRequested += HandleGpuSwitchRequest;
            server.Start();

            edgeProcess = LaunchEdge(edge, htmlPath, profile, currentGpuMode, server.Port, server.Token);
            while (true)
            {
                string requested = Interlocked.Exchange(ref pendingGpuMode, null);
                if (requested != null && requested != currentGpuMode)
                {
                    try
                    {
                        if (edgeProcess != null && !edgeProcess.HasExited)
                        {
                            if (edgeProcess.CloseMainWindow())
                            {
                                edgeProcess.WaitForExit(5000);
                            }
                            if (!edgeProcess.HasExited)
                            {
                                edgeProcess.Kill();
                                edgeProcess.WaitForExit(5000);
                            }
                        }
                    }
                    catch
                    {
                        // Ignore a process that has already exited.
                    }
                    currentGpuMode = requested;
                    Thread.Sleep(300);
                    edgeProcess = LaunchEdge(edge, htmlPath, profile, currentGpuMode, server.Port, server.Token);
                    continue;
                }
                if (edgeProcess == null || edgeProcess.HasExited)
                {
                    break;
                }
                Thread.Sleep(180);
            }
            return 0;
        }
        catch (Exception error)
        {
            MessageBox.Show(
                "启动失败：\r\n" + error.Message,
                "声轨工坊",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }
        finally
        {
            if (server != null)
            {
                server.Dispose();
            }
            if (instanceMutex != null)
            {
                if (ownsMutex)
                {
                    try { instanceMutex.ReleaseMutex(); } catch { }
                }
                try { instanceMutex.Dispose(); } catch { }
            }
        }
    }

    private static void HandleGpuSwitchRequest(string mode)
    {
        if (!IsValidGpuMode(mode))
        {
            return;
        }
        try
        {
            File.WriteAllText(gpuModePath, mode);
        }
        catch
        {
            // A failed write still lets the current session switch GPUs.
        }
        Interlocked.Exchange(ref pendingGpuMode, mode);
    }

    private static string ReadGpuMode(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                string mode = File.ReadAllText(path).Trim().ToLowerInvariant();
                if (IsValidGpuMode(mode))
                {
                    return mode;
                }
            }
        }
        catch
        {
            // Fall through to the default.
        }
        return DefaultGpuMode;
    }

    private static bool IsValidGpuMode(string mode)
    {
        return mode == "high-performance" || mode == "auto" || mode == "low-power";
    }

    private static void CloseExistingEdgeProfiles()
    {
        try
        {
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                "SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name = 'msedge.exe'"))
            {
                foreach (ManagementBaseObject found in searcher.Get())
                {
                    string commandLine = found["CommandLine"] as string;
                    if (string.IsNullOrEmpty(commandLine))
                    {
                        continue;
                    }
                    if (commandLine.IndexOf("StemStudio\\EdgeProfile", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    if (commandLine.IndexOf("--type=", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        continue;
                    }
                    try
                    {
                        int processId = Convert.ToInt32(found["ProcessId"]);
                        Process existing = Process.GetProcessById(processId);
                        if (!existing.HasExited)
                        {
                            if (existing.CloseMainWindow())
                            {
                                existing.WaitForExit(3000);
                            }
                            if (!existing.HasExited)
                            {
                                existing.Kill();
                                existing.WaitForExit(3000);
                            }
                        }
                    }
                    catch
                    {
                        // Ignore a process that has already exited.
                    }
                }
            }
        }
        catch
        {
            // WMI is only used to clear an orphaned previous window.
        }
    }

    private static Process LaunchEdge(string edge, string htmlPath, string profile, string gpuMode, int port, string token)
    {
        string uri = new Uri(htmlPath).AbsoluteUri + "#desktop&gpu=" + gpuMode + "&port=" + port + "&token=" + token;
        List<string> arguments = new List<string>();
        if (gpuMode == "high-performance")
        {
            arguments.Add("--force_high_performance_gpu");
        }
        else if (gpuMode == "low-power")
        {
            arguments.Add("--force_low_power_gpu");
        }
        arguments.Add("--no-first-run");
        arguments.Add("--no-default-browser-check");
        arguments.Add("--disable-background-mode");
        arguments.Add("--start-maximized");
        arguments.Add("--user-data-dir=\"" + profile + "\"");
        arguments.Add("--app=\"" + uri + "\"");

        ProcessStartInfo startInfo = new ProcessStartInfo();
        startInfo.FileName = edge;
        startInfo.Arguments = string.Join(" ", arguments.ToArray());
        startInfo.UseShellExecute = false;
        Process process = Process.Start(startInfo);
        if (process == null)
        {
            throw new InvalidOperationException("无法启动 Microsoft Edge。");
        }
        return process;
    }

    static void EnsureHtml(string htmlPath, string markerPath)
    {
        if (File.Exists(htmlPath) && File.Exists(markerPath))
        {
            try
            {
                if (File.ReadAllText(markerPath).Trim() == BuildTag)
                {
                    return;
                }
            }
            catch
            {
                // Ignore a stale marker and rewrite the extracted page.
            }
        }

        Assembly assembly = Assembly.GetExecutingAssembly();
        using (Stream resource = assembly.GetManifestResourceStream(ResourceName))
        {
            if (resource == null)
            {
                throw new InvalidOperationException("内置页面资源缺失（" + ResourceName + "）。");
            }

            string temporaryPath = htmlPath + ".tmp";
            using (FileStream target = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                resource.CopyTo(target, 1024 * 1024);
            }

            if (File.Exists(htmlPath))
            {
                try { File.Delete(htmlPath); } catch { }
            }
            File.Move(temporaryPath, htmlPath);
        }

        File.WriteAllText(markerPath, BuildTag);
    }

    static string FindEdge()
    {
        string[] candidates = new string[] {
            @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
            @"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Edge\Application\msedge.exe")
        };
        foreach (string candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        string[] registryPaths = new string[] {
            @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe",
            @"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe",
            @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe"
        };
        foreach (string registryPath in registryPaths)
        {
            try
            {
                string registered = Registry.GetValue(registryPath, "", null) as string;
                if (!string.IsNullOrEmpty(registered))
                {
                    registered = registered.Trim().Trim('"');
                    if (File.Exists(registered))
                    {
                        return registered;
                    }
                }
            }
            catch
            {
                // Try the next registry view.
            }
        }

        return null;
    }

    private sealed class LauncherServer : IDisposable
    {
        private TcpListener listener;
        private Thread thread;
        private volatile bool running;

        public int Port { get; private set; }
        public string Token { get; private set; }
        public event Action<string> GpuSwitchRequested;

        public void Start()
        {
            listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            Token = Guid.NewGuid().ToString("N");
            running = true;
            thread = new Thread(AcceptLoop);
            thread.IsBackground = true;
            thread.Start();
        }

        public void Dispose()
        {
            running = false;
            if (listener != null)
            {
                try { listener.Stop(); } catch { }
            }
            if (thread != null)
            {
                try { thread.Join(500); } catch { }
            }
        }

        private void AcceptLoop()
        {
            while (running)
            {
                TcpClient client = null;
                try
                {
                    client = listener.AcceptTcpClient();
                }
                catch
                {
                    if (!running)
                    {
                        break;
                    }
                    continue;
                }
                try
                {
                    HandleRequest(client);
                }
                catch
                {
                    // A malformed or aborted request must not stop the launcher.
                }
                finally
                {
                    if (client != null)
                    {
                        try { client.Close(); } catch { }
                    }
                }
            }
        }

        private void HandleRequest(TcpClient client)
        {
            client.ReceiveTimeout = 3000;
            client.SendTimeout = 3000;
            NetworkStream stream = client.GetStream();
            StreamReader reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true);
            string requestLine = reader.ReadLine();
            if (string.IsNullOrEmpty(requestLine))
            {
                return;
            }
            string[] parts = requestLine.Split(' ');
            if (parts.Length < 2)
            {
                WriteResponse(stream, 400, "Bad Request");
                return;
            }
            if (parts[0] == "OPTIONS")
            {
                WriteResponse(stream, 200, "");
                return;
            }
            if (parts[0] != "GET")
            {
                WriteResponse(stream, 405, "Method Not Allowed");
                return;
            }

            string target = parts[1];
            int queryStart = target.IndexOf('?');
            string pathPart = queryStart >= 0 ? target.Substring(0, queryStart) : target;
            string query = queryStart >= 0 ? target.Substring(queryStart + 1) : "";
            if (pathPart != "/switch")
            {
                WriteResponse(stream, 404, "Not Found");
                return;
            }

            string mode = GetQueryValue(query, "gpu");
            string token = GetQueryValue(query, "token");
            if (string.IsNullOrEmpty(token) || token != Token)
            {
                WriteResponse(stream, 403, "Forbidden");
                return;
            }
            if (!IsValidGpuMode(mode))
            {
                WriteResponse(stream, 400, "Invalid GPU mode");
                return;
            }

            WriteResponse(stream, 200, "");
            Action<string> handler = GpuSwitchRequested;
            if (handler != null)
            {
                try { handler(mode); } catch { }
            }
        }

        private static void WriteResponse(NetworkStream stream, int statusCode, string body)
        {
            string reason = "OK";
            if (statusCode == 400) reason = "Bad Request";
            else if (statusCode == 403) reason = "Forbidden";
            else if (statusCode == 404) reason = "Not Found";
            else if (statusCode == 405) reason = "Method Not Allowed";

            byte[] bodyBytes = Encoding.UTF8.GetBytes(body ?? "");
            StringBuilder header = new StringBuilder();
            header.Append("HTTP/1.1 ").Append(statusCode).Append(' ').Append(reason).Append("\r\n");
            header.Append("Access-Control-Allow-Origin: *\r\n");
            header.Append("Access-Control-Allow-Methods: GET, OPTIONS\r\n");
            header.Append("Access-Control-Allow-Headers: Content-Type\r\n");
            header.Append("Cache-Control: no-store\r\n");
            header.Append("Content-Type: text/plain; charset=utf-8\r\n");
            header.Append("Content-Length: ").Append(bodyBytes.Length).Append("\r\n");
            header.Append("Connection: close\r\n\r\n");
            byte[] headerBytes = Encoding.ASCII.GetBytes(header.ToString());
            stream.Write(headerBytes, 0, headerBytes.Length);
            if (bodyBytes.Length > 0)
            {
                stream.Write(bodyBytes, 0, bodyBytes.Length);
            }
            stream.Flush();
        }

        private static string GetQueryValue(string query, string key)
        {
            if (string.IsNullOrEmpty(query))
            {
                return null;
            }
            string[] pairs = query.Split('&');
            foreach (string pair in pairs)
            {
                int equals = pair.IndexOf('=');
                string name = equals >= 0 ? pair.Substring(0, equals) : pair;
                if (name == key)
                {
                    string raw = equals >= 0 ? pair.Substring(equals + 1) : "";
                    try
                    {
                        return Uri.UnescapeDataString(raw.Replace("+", " "));
                    }
                    catch
                    {
                        return raw;
                    }
                }
            }
            return null;
        }
    }
}
