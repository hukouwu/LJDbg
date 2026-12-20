using Community.VisualStudio.Toolkit;
using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.Diagnostics;
using Task = System.Threading.Tasks.Task;

namespace LJDbg
{
    internal sealed class LJEntry
    {
        public const int CommandId = 0x0100;
        public static readonly Guid CommandSet = new Guid("337ce270-2416-4c64-a26f-2c38ae5cb0d9");
        public static readonly Guid ToolWindowGuid = new Guid("18e7f4bb-dc25-4478-b61c-5d264bf9d80c");
        private readonly AsyncPackage package;
        public static DTE2 _dte;
        private static EnvDTE.DebuggerEvents _debuggerEvents;
        private ToolWindowPane _memoryWindow;
        private static int _windowInstanceCount = 0;

        public event EventHandler LJMemUpdated;

        private LJEntry(AsyncPackage package, OleMenuCommandService commandService)
        {
            this.package = package ?? throw new ArgumentNullException(nameof(package));
            commandService = commandService ?? throw new ArgumentNullException(nameof(commandService));

            var menuCommandID = new CommandID(CommandSet, CommandId);
            var menuItem = new MenuCommand(this.Execute, menuCommandID);
            commandService.AddCommand(menuItem);
        }

        public static LJEntry Instance
        {
            get;
            private set;
        }

        private Microsoft.VisualStudio.Shell.IAsyncServiceProvider ServiceProvider
        {
            get
            {
                return this.package;
            }
        }

        public static async Task InitializeAsync(AsyncPackage package)
        {
            Debug.WriteLine(">>> LJEntry InitializeAsync");
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(package.DisposalToken);

            OleMenuCommandService commandService = await package.GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
            Instance = new LJEntry(package, commandService);

            _dte = await VS.GetServiceAsync<DTE, DTE2>();
            if (_dte != null)
            {
                Debug.WriteLine(">>> DTE acquired successfully.");
                _debuggerEvents = _dte.Events.DebuggerEvents;
                _debuggerEvents.OnEnterBreakMode += DebuggerEvents_OnEnterBreakMode;
                Debug.WriteLine(">>> [LJEntry] Debugger event subscribed.");
            }
            else
            {
                Debug.WriteLine(">>> Failed to acquire DTE.");
            }
        }
        public void RequestMemoryRead(ulong begAddress, int length, int size, Action<List<KeyValuePair<string, string>>> callback)
        {
            Task.Run(() =>
            {
                List<KeyValuePair<string, string>> dataList = ReadMemoryInternal(begAddress, length, size);
                callback?.Invoke(dataList);
            });
        }
        private static List<KeyValuePair<string, string>> ReadMemoryInternal(ulong begAddress, int length, int size)
        {
            uint currentProcessId = 0;
            if (_dte?.Debugger?.CurrentProcess != null)
            {
                currentProcessId = (uint)_dte.Debugger.CurrentProcess.ProcessID;
            }
            else
            {
                return new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("err", "未检测到正在调试的进程。请先在实验性实例中启动调试并命中断点。") };
            }

            IntPtr hProcess = NativeMethods.OpenProcess(
                NativeMethods.PROCESS_VM_READ | NativeMethods.PROCESS_QUERY_INFORMATION,
                false,
                currentProcessId);

            if (hProcess == IntPtr.Zero)
            {
                return new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("err", "无法打开进程。权限不足或进程已退出。" ) };
            }

            try
            {
                List<KeyValuePair<string, string>> dataList = new List<KeyValuePair<string, string>>();

                byte[] buffer = new byte[length];
                IntPtr bytesReadPtr;
                bool success = NativeMethods.ReadProcessMemory(
                    hProcess,
                    (IntPtr)begAddress,
                    buffer,
                    (uint)length,
                    out bytesReadPtr);

                int bytesReadLen = bytesReadPtr.ToInt32();

                if (success && bytesReadLen > 0)
                {
                    dataList.Add(new KeyValuePair<string, string>("beg", $"0x{begAddress:X}"));
                    
                    int bytesPerLine = size;
                    for (int i = 0; i < bytesReadLen; i += bytesPerLine)
                    {
                        // 计算当前行的起始地址
                        ulong currentAddr = begAddress + (ulong)i;

                        // 获取地址的低 4 位十六进制 (例如 0xF8C8)
                        string addrSuffix = $"{currentAddr & 0xFFFF:X4}";

                        string hexBytes = "";
                        for (int j = 0; j < bytesPerLine; j++)
                        {
                            if (i + j < bytesReadLen)
                            {
                                hexBytes += $"{buffer[i + j]:X2}";
                            }
                            else
                            {
                                hexBytes += "  "; // 填充空格以保持对齐
                            }
                        }

                        // 格式: 地址后4位 + 空格 + 字节内容
                        dataList.Add(new KeyValuePair<string, string>($"{addrSuffix}", $"{hexBytes.Trim()}"));
                    }

                    return dataList;
                }
                else
                {
                    return new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("err", "读取内存失败。地址可能无效或不可访问。" ) };
                }
            }
            finally
            {
                NativeMethods.CloseHandle(hProcess);
            }
        }

        private static void DebuggerEvents_OnEnterBreakMode(dbgEventReason Reason, ref dbgExecutionAction ExecutionAction)
        {
            uint currentProcessId = 0;
            Debug.WriteLine(">>> Break Mode Entered!");
            if (_dte?.Debugger?.CurrentProcess != null)
            {
                currentProcessId = (uint)_dte.Debugger.CurrentProcess.ProcessID;
            }
            else
            {
                return;
            }

            Instance?.LJMemUpdated?.Invoke(Instance, EventArgs.Empty);
        }

        private void Execute(object sender, EventArgs e)
        {
            Debug.WriteLine(">>> LJEntry Execute!");
            ThreadHelper.ThrowIfNotOnUIThread();
            int instanceId = 0;

            // 显示工具窗口
            var window = package.FindToolWindow(typeof(MemoryWindowPane), instanceId, true);
            if ((null == window) || (null == window.Frame))
            {
                throw new NotSupportedException("Cannot create tool window");
            }

            IVsWindowFrame windowFrame = (IVsWindowFrame)window.Frame;
            Microsoft.VisualStudio.ErrorHandler.ThrowOnFailure(windowFrame.Show());
        }
    }
}
